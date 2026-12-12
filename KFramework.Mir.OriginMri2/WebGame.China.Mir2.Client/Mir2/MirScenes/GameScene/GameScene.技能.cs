using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirScenes.Dialogs;
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;
using Effect = Client.MirObjects.Effect;
namespace Client.MirScenes
{
    public sealed partial class GameScene : MirScene
    {
        private void NewMagic(global::Web_Mir2.Shared.Protocol.sc_NewMagic p)
        {
            ClientMagic magic = ProtoBridge.FromProtoClientMagic(p.Magic);

            UserObject actor = User;

            ClientMagic existing = actor.Magics.Find(m => m.Spell == magic.Spell);
            if (existing != null)
            {
                existing.Level = magic.Level;
                existing.MaxLevel = magic.MaxLevel;
            }
            else
            {
                actor.Magics.Add(magic);
            }

            actor.RefreshStats();
            if (actor == User)
            {
                User.PreLoadMagicEffects(existing ?? magic);
            }
            SkillBarDialogs.UpdateUI();
        }

        private void RemoveMagic(global::Web_Mir2.Shared.Protocol.sc_RemoveMagic p)
        {
            User.Magics.RemoveAt(p.PlaceId);
            User.RefreshStats();
            SkillBarDialogs.UpdateUI();
        }

        private void MagicLeveled(global::Web_Mir2.Shared.Protocol.sc_MagicLeveled p)
        {
            UserObject actor = User;

            for (int i = 0; i < actor.Magics.Count; i++)
            {
                ClientMagic magic = actor.Magics[i];
                if (magic.Spell != (Spell)p.Spell) continue;

                if (magic.Level != p.Level)
                {
                    magic.Level = (byte)(p.Level);
                    actor.RefreshStats();
                    if (actor == User)
                    {
                        User.PreLoadMagicEffects(magic);
                    }
                }

                magic.Experience = (ushort)(p.Experience);
                break;
            }
        }
        private void Magic(global::Web_Mir2.Shared.Protocol.sc_Magic p)
        {
            User.Spell = (Spell)(p.Spell);
            User.Cast = p.Cast;
            User.TargetID = p.TargetID;
            User.TargetPoint = (p.Target).ToDrawingPoint();
            User.SpellLevel = (byte)(p.Level);
            User.SecondaryTargetIDs = System.Linq.Enumerable.ToList(p.SecondaryTargetIDs);

            // CD 起点由服务端施法成功回包驱动：只有 cast=true 才记 CastTime（与经典引擎一致）。
            // 技能因目标非法/未带符等原因未真正放出时（cast=false）不进 CD，玩家可立即重试，
            // 不会误弹"X秒内无法释放"；全局施法锁 SpellTime 仍会静默限制连发。
            if (!p.Cast) return;

            ClientMagic magic = User.GetMagic((Spell)(p.Spell));
            if (magic != null)
                magic.CastTime = CMain.Time;
        }

        private void MagicDelay(global::Web_Mir2.Shared.Protocol.sc_MagicDelay p)
        {
            ClientMagic magic = User.GetMagic((Spell)(p.Spell));
            magic.Delay = p.Delay;
        }

        private void MagicCast(global::Web_Mir2.Shared.Protocol.sc_MagicCast p)
        {
            ClientMagic magic = User.GetMagic((Spell)(p.Spell));
            if (magic != null)
            {
                magic.CastTime = CMain.Time;
            }
        }

        private void ObjectMagic(global::Web_Mir2.Shared.Protocol.sc_ObjectMagic p)
        {
            if (p.SelfBroadcast == false && p.ObjectID == User.ObjectID && !Observing) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                QueuedAction action = new QueuedAction {
                    Action = MirAction.Spell, 
                    Direction = (MirDirection)(p.Direction), 
                    Location = (p.Location).ToDrawingPoint(), 
                    Params = new List<object>() 
                };
                action.Params.Add((Spell)p.Spell);
                action.Params.Add(p.TargetID);
                action.Params.Add(p.Target.ToDrawingPoint());
                action.Params.Add(p.Cast);
                action.Params.Add((byte)p.Level);
                action.Params.Add(System.Linq.Enumerable.ToList(p.SecondaryTargetIDs));
                ob.ActionFeed.Add(action);
            }
        }

        private void ObjectProjectile(global::Web_Mir2.Shared.Protocol.sc_ObjectProjectile p)
        {
            MapObject source = MapControl.GetObject(p.Source);

            if (source == null) return;

            // 原始传奇技能（值即 skillId）：飞行物回包驱动 CDN 特效（经典 .Lib Missile 已移除）。
            // 与经典 FireBounce 分支互斥——原始技能走这里，经典技能走下面 switch。
            // 自己施法的飞行物已由 PlayerObject.PlayOriginHitEffects 本地预测绘制（与原始传奇 JS 一致），
            // 这里跳过施法者自己的回包，避免双份子弹/命中；他人施法仍靠此回包绘制。
            if (source == User) return;

            int originId = (int)p.Spell;
            // ObjectProjectile 包不带技能等级，只能按配置 Lv1 取飞行物特效。
            if (originId > 218 && ExcelTableMgr.TryGetSkillEffectsByConfigLevel(originId, 1, out var steps))
            {
                SkillEffectTable flyStep = steps.FirstOrDefault(s => s.type == 2 && s.effect > 0);
                SkillEffectTable hitStep = steps.FirstOrDefault(s => s.type == 1 && s.effect > 0);
                MapObject target = MapControl.GetObject(p.Destination);

                if (flyStep != null)
                {
                    if (flyStep.sound > 0)
                        SoundManager.PlayOriginSound(flyStep.sound);
                    Point dest = target != null ? target.CurrentLocation : source.CurrentLocation;
                    // 飞行时长按经典 Missile.Process 口径：距离*50ms（与服务端 Fireball 的 delay 一致）。
                    // 不再读本地 skillEffects.delaytime——时序由经典逻辑决定，原始数据只用来选特效资源。
                    int flight = Math.Max(1, Functions.MaxDistance(source.CurrentLocation, dest) * 50);
                    // 与灵魂火符同款：子弹各用自己 model 的 stand，不做覆盖。
                    OriginMissile missile = new OriginMissile(flyStep.effect, source, target, dest,
                                                              flightDuration: flight);
                    if (target != null && hitStep != null)
                    {
                        int hitEffect = hitStep.effect, hitSound = hitStep.sound;
                        int hitX = hitStep.x, hitY = hitStep.y;
                        MapObject hitTarget = target;
                        missile.Complete += (o, e) =>
                        {
                            if (hitTarget.CurrentAction == MirAction.Dead) return;
                            // 与灵魂火符同款：命中特效不抬升(yOffset=0)，子弹终点已抬 60，两者错开才对。
                            hitTarget.Effects.Add(new OriginEffect(hitEffect, hitTarget,
                                xOffset: hitX, yOffset: -hitY));
                            if (hitSound > 0) SoundManager.PlaySound(hitSound);
                        };
                    }
                    source.Effects.Add(missile);
                }
                return;
            }
        }

        private void ObjectEffect(global::Web_Mir2.Shared.Protocol.sc_ObjectEffect p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                PlayerObject player;

                switch (p.Effect)
                {
                    case (int)SpellEffect.FurbolgWarriorCritical:
                        SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10);
                        break;
                    case (int)SpellEffect.FatalSword:
                        SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10);
                        break;
                    case (int)SpellEffect.StormEscape:
                        SoundManager.PlaySound(SoundList.Teleport);
                        break;
                    case (int)SpellEffect.Teleport:
                        SoundManager.PlaySound(SoundList.Teleport);
                        break;
                    case (int)SpellEffect.Healing:
                        SoundManager.PlaySound(20000 + (ushort)Spell.治愈术 * 10 + 1);
                        break;
                    case (int)SpellEffect.RedMoonEvil:
                        break;
                    case (int)SpellEffect.TwinDrakeBlade:
                        break;
                    case (int)SpellEffect.MPEater:
                        if (MapControl.Objects.TryGetValue(p.EffectType, out var ob2))

                        SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10);
                        break;
                    case (int)SpellEffect.Bleeding:
                        break;
                    case (int)SpellEffect.Hemorrhage:
                        SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10);
                        break;
                    case (int)SpellEffect.MagicShieldUp:
                        if (ob.Race != ObjectType.Player)
                        {
                            return;
                        }
                        player = (PlayerObject)ob;
                        if (player.ShieldEffect != null)
                        {
                            // 原始 JS ARpgBuffManager.addBuff 用 e.hasEff(effectId) 去重：
                            // 同一 shield effect 已挂载就不重复创建（受击扣时长会再次广播 Up，不能重置盾特效）。
                            player.MagicShield = true;
                            return;
                        }
                        player.MagicShield = true;
                        player.Effects.Add(player.ShieldEffect = PlayerObject.CreateMagicShieldEffect(ob));
                        break;
                    case (int)SpellEffect.MagicShieldDown:
                        if (ob.Race != ObjectType.Player)
                        {
                            return;
                        }
                        player = (PlayerObject)ob;
                        if (player.ShieldEffect != null)
                        {
                            player.ShieldEffect.Clear();
                            player.ShieldEffect.Remove();
                        }
                        player.ShieldEffect = null;
                        player.MagicShield = false;
                        break;
                    case (int)SpellEffect.GreatFoxSpirit:
                        SoundManager.PlaySound(((ushort)Monster.GreatFoxSpirit * 10) + 5);
                        break;
                    case (int)SpellEffect.Entrapment:
                        break;
                    case (int)SpellEffect.Critical:
                        break;
                    case (int)SpellEffect.Reflect:
                        break;
                    case (int)SpellEffect.ElementalBarrierUp:
                        if (ob.Race != ObjectType.Player) return;
                        player = (PlayerObject)ob;
                        player.ElementalBarrier = true;
                        break;
                    case (int)SpellEffect.ElementalBarrierDown:
                        if (ob.Race != ObjectType.Player) return;
                        player = (PlayerObject)ob;
                        player.ElementalBarrier = false;
                        SoundManager.PlaySound(20000 + 131 * 10 + 5);
                        break;
                    case (int)SpellEffect.DelayedExplosion:
                        break;
                    case (int)SpellEffect.AwakeningSuccess:
                        // 旧 .Lib 觉醒特效已移除，仅保留动作结束标记。
                        MapControl.AwakeningAction = false;
                        break;
                    case (int)SpellEffect.AwakeningFail:
                        // 旧 .Lib 觉醒特效已移除，仅保留动作结束标记。
                        MapControl.AwakeningAction = false;
                        break;
                    case (int)SpellEffect.AwakeningHit:
                        break;
                    case (int)SpellEffect.AwakeningMiss:
                        break;
                    case (int)SpellEffect.TurtleKing:
                        break;
                    case (int)SpellEffect.Behemoth:
                        {
                        }
                        break;
                    case (int)SpellEffect.Stunned:
                        break;
                    case (int)SpellEffect.IcePillar:
                        break;
                    case (int)SpellEffect.KingGuard:
                        break;
                    case (int)SpellEffect.FlamingMutantWeb:
                        break;
                    case (int)SpellEffect.DeathCrawlerBreath:
                        break;
                    case (int)SpellEffect.MoonMist:
                        break;
                }
            }
        }

        private void RangeAttack(global::Web_Mir2.Shared.Protocol.sc_RangeAttack p)
        {
            User.TargetID = p.TargetID;
            User.TargetPoint = (p.Target).ToDrawingPoint();
            User.Spell = (Spell)(p.Spell);
        }

        private void Pushed(global::Web_Mir2.Shared.Protocol.sc_Pushed p)
        {
            User.ActionFeed.Add(new QueuedAction { Action = MirAction.Pushed, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void ObjectPushed(global::Web_Mir2.Shared.Protocol.sc_ObjectPushed p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                if (ob.Dead) return;

                // 野蛮冲撞逐格推怪，服务端会连发多个 ObjectPushed；合并成最后一个终点动作，
                // 与玩家一次 DashL 走完整段时间对齐，避免怪物一格一格挪、慢一拍。
                for (int i = ob.ActionFeed.Count - 1; i >= 0; i--)
                {
                    QueuedAction queued = ob.ActionFeed[i];
                    if (queued.Action == MirAction.Pushed)
                    {
                        queued.Direction = (MirDirection)(p.Direction);
                        queued.Location = (p.Location).ToDrawingPoint();
                        return;
                    }
                }

                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Pushed, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
            }
        }

        private void ObjectName(global::Web_Mir2.Shared.Protocol.sc_ObjectName p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.Name = p.Name;
        }

        private void UserStorage(global::Web_Mir2.Shared.Protocol.sc_UserStorage p)
        {
            Storage = ProtoConv.UserItemArray(p.Storage, p.StorageLength);

            for (int i = 0; i < Storage.Length; i++)
            {
                if (Storage[i] == null) continue;
                Bind(Storage[i]);
            }
        }
        private void SwitchGroup(global::Web_Mir2.Shared.Protocol.sc_SwitchGroup p)
        {
            GroupDialog.AllowGroup = p.AllowGroup;

            if (!p.AllowGroup && GroupDialog.GroupList.Count > 0)
                DeleteGroup();
        }

        private void DeleteGroup()
        {
            GroupDialog.GroupList.Clear();
            GroupDialog.GroupMembersMap.Clear();
            BigMapViewPort.PlayerLocations.Clear();
            ChatDialog.ReceiveChat(LanguageMgr.Get("YouHaveLeftGroup"), ChatType.Team);
        }

        private void DeleteMember(global::Web_Mir2.Shared.Protocol.sc_DeleteMember p)
        {
            GroupDialog.GroupList.Remove(p.Name);
            GroupDialog.GroupMembersMap.Remove(p.Name);
            BigMapViewPort.PlayerLocations.Remove(p.Name);
            ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerHasLeftGroup", p.Name), ChatType.Team);
        }

        private void GroupInvite(global::Web_Mir2.Shared.Protocol.sc_GroupInvite p)
        {
            MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("DoYouWantGroupWithPlayer", p.Name), MirMessageBoxButtons.YesNo);

            messageBox.YesButton.Click += (o, e) =>
            {
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_GroupInvite { AcceptInvite = true });
                GroupDialog.Show();
            };
            messageBox.NoButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_GroupInvite { AcceptInvite = false });
            messageBox.Show();
        }
        private void AddMember(global::Web_Mir2.Shared.Protocol.sc_AddMember p)
        {
            GroupDialog.GroupList.Add(p.Name);
            ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerHasJoinedGroup", p.Name), ChatType.Team);
        }
        private void GroupMembersMap(global::Web_Mir2.Shared.Protocol.sc_GroupMembersMap p)
        {
            if (!GroupDialog.GroupMembersMap.ContainsKey(p.PlayerName))
                GroupDialog.GroupMembersMap.Add(p.PlayerName, p.PlayerMap);
            else
            {
                GroupDialog.GroupMembersMap.Remove(p.PlayerName);
                GroupDialog.GroupMembersMap.Add(p.PlayerName, p.PlayerMap);
            }
        }
        private void SendMemberLocation(global::Web_Mir2.Shared.Protocol.sc_SendMemberLocation p)
        {
            if (!BigMapViewPort.PlayerLocations.ContainsKey(p.MemberName))
                BigMapViewPort.PlayerLocations.Add(p.MemberName, (p.MemberLocation).ToDrawingPoint());
            else
            {
                BigMapViewPort.PlayerLocations.Remove(p.MemberName);
                BigMapViewPort.PlayerLocations.Add(p.MemberName, (p.MemberLocation).ToDrawingPoint());
            }
        }
        private void Revived()
        {
            User.SetAction();
            User.Dead = false;
            SoundManager.PlaySound(SoundList.Revive);
        }
        private void ObjectRevived(global::Web_Mir2.Shared.Protocol.sc_ObjectRevived p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                if (p.Effect)
                {
                    SoundManager.PlaySound(SoundList.Revive);
                }
                ob.Dead = false;
                ob.ActionFeed.Clear();
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Revive, Direction = ob.Direction, Location = ob.CurrentLocation });
            }
        }
        private void SpellToggle(global::Web_Mir2.Shared.Protocol.sc_SpellToggle p)
        {
            UserObject actor = User;

            switch (p.Spell)
            {
                //Warrior
                case (int)Spell.攻杀剑术: // 攻杀剑术)
                    actor.Slaying = p.CanUse;
                    break;
                case (int)Spell.刺杀剑术: // 刺杀剑术)
                    actor.Thrusting = p.CanUse;
                    ChatDialog.ReceiveChat(
                        (actor.Thrusting ? LanguageMgr.Get("UseThrusting"): LanguageMgr.Get("DoNotUseThrusting")),
                        ChatType.System);
                    break;
                case (int)Spell.半月弯刀: // 半月弯刀)
                    actor.HalfMoon = p.CanUse;
                    ChatDialog.ReceiveChat(
                        (actor.HalfMoon ? LanguageMgr.Get("UseHalfMoon"): LanguageMgr.Get("DoNotUseHalfMoon")),
                        ChatType.System);
                    break;
                case (int)Spell.烈火剑法: // 烈火剑法)
                    actor.FlamingSword = p.CanUse;
                    if (actor.FlamingSword)
                        ChatDialog.ReceiveChat(LanguageMgr.Get("WeaponSpiritFire"), ChatType.System);
                    else
                        ChatDialog.ReceiveChat(LanguageMgr.Get("SpiritsFireDisappeared"), ChatType.System);
                    break;
            }
        }

        private void ObjectHealth(global::Web_Mir2.Shared.Protocol.sc_ObjectHealth p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                // 服务端在怪物进入视野时也会发一次满血数据（MonsterObject.SendHealth）用来初始化 HP/MaxHP，
                // 那不是受击：只在 HP/MaxHP 真的变化（掉血/回血）时才把 HealthTime 往后推，
                // 否则每只怪一进视野就会把名字/血条点亮 Expire 秒。
                if (ob.MaxHP != 0 && (ob.HP != p.HP || ob.MaxHP != p.MaxHP))
                {
                    ob.HealthTime = CMain.Time + p.Expire * 1000;
                }
                ob.HP = p.HP; ob.MaxHP = p.MaxHP;
            }
        }

        private void ObjectMana(global::Web_Mir2.Shared.Protocol.sc_ObjectMana p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.PercentMana = (byte)(p.Percent);
        }


        private void ObjectRangeAttack(global::Web_Mir2.Shared.Protocol.sc_ObjectRangeAttack p)
        {
            if (p.ObjectID == User.ObjectID && !Observing) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                QueuedAction action = null;
                if (ob.Race == ObjectType.Player)
                {
                    action = p.Type switch
                    {
                        _ => new QueuedAction { Action = MirAction.AttackRange1, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() }
                    };
                }
                else
                {
                    action = p.Type switch
                    {
                        1 => new QueuedAction { Action = MirAction.AttackRange2, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() },
                        2 => new QueuedAction { Action = MirAction.AttackRange3, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() },
                        _ => new QueuedAction { Action = MirAction.AttackRange1, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() }
                    };
                }

                action.Params.Add(p.TargetID);
                action.Params.Add(p.Target.ToDrawingPoint());
                action.Params.Add((Spell)p.Spell);
                action.Params.Add(new List<uint>());
                action.Params.Add((byte)p.Level);

                ob.ActionFeed.Add(action);
            }
        }

        private void AddBuff(global::Web_Mir2.Shared.Protocol.sc_AddBuff p)
        {
            ClientBuff buff = new ClientBuff(p.Buff);
            if (!buff.Paused)
            {
                buff.ExpireTime += CMain.Time;
            }

            if (buff.ObjectID == User.ObjectID)
            {
                for (int i = 0; i < BuffsDialog.Buffs.Count; i++)
                {
                    if (BuffsDialog.Buffs[i].Type != buff.Type) continue;

                    BuffsDialog.Buffs[i] = buff;
                    User.RefreshStats();
                    return;
                }

                BuffsDialog.Buffs.Add(buff);
                BuffsDialog.CreateBuff(buff);

                User.RefreshStats();
            }

            if (!buff.Visible || buff.ObjectID <= 0) return;

            if (MapControl.Objects.TryGetValue(buff.ObjectID, out var ob) && (ob is PlayerObject || ob is MonsterObject))
            {
                if (!ob.Buffs.Contains(buff.Type))
                    ob.Buffs.Add(buff.Type);

                // 只跳过该 buff 的特效表现，不能让整个收包流程因 IndexOutOfRange 崩掉。
                try
                {
                    ob.AddBuffEffect(buff.Type);
                }
                catch (Exception)
                {
                    //KFramework.MonoGame.PrintTool.Log("[Buff] 添加 buff 特效失败（资源缺失）: " + buff.Type + " -> " + ex.Message);
                }
            }
        }

        private void RemoveBuff(global::Web_Mir2.Shared.Protocol.sc_RemoveBuff p)
        {
            if (User.ObjectID == p.ObjectID)
            {
                for (int i = 0; i < BuffsDialog.Buffs.Count; i++)
                {
                    if (BuffsDialog.Buffs[i].Type != (BuffType)p.Type) continue;

                    switch (BuffsDialog.Buffs[i].Type)
                    {
                        case BuffType.SwiftFeet:
                            User.Sprint = false;
                            break;
                        case BuffType.Transform:
                            User.TransformType = -1;
                            break;
                    }

                    BuffsDialog.RemoveBuff(i);
                    BuffsDialog.Buffs.RemoveAt(i);
                }
                User.RefreshStats();
            }

            if (p.ObjectID <= 0) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                ob.Buffs.Remove((BuffType)(p.Type));
                ob.RemoveBuffEffect((BuffType)(p.Type));
            }
        }

        private void PauseBuff(global::Web_Mir2.Shared.Protocol.sc_PauseBuff p)
        {
            if (User.ObjectID == p.ObjectID)
            {
                for (int i = 0; i < BuffsDialog.Buffs.Count; i++)
                {
                    if (BuffsDialog.Buffs[i].Type != (BuffType)p.Type) continue;

                    User.RefreshStats();

                    if (BuffsDialog.Buffs[i].Paused == p.Paused) return;

                    BuffsDialog.Buffs[i].Paused = p.Paused;

                    if (p.Paused)
                    {
                        BuffsDialog.Buffs[i].ExpireTime -= CMain.Time;
                    }
                    else
                    {
                        BuffsDialog.Buffs[i].ExpireTime += CMain.Time;
                    }
                }
            }

        }

        private void ObjectHidden(global::Web_Mir2.Shared.Protocol.sc_ObjectHidden p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.Hidden = p.Hidden;
        }

        private void ObjectSneaking(global::Web_Mir2.Shared.Protocol.sc_ObjectSneaking p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                // ob.SneakingActive = p.SneakingActive;
            }
        }

        private void ObjectLevelEffects(global::Web_Mir2.Shared.Protocol.sc_ObjectLevelEffects p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob) && ob is PlayerObject player)
            {
                player.LevelEffects = (LevelEffects)(p.LevelEffects);
                player.SetEffects();
            }
        }

        private void RefreshItem(global::Web_Mir2.Shared.Protocol.sc_RefreshItem p)
        {
            UserItem item = ProtoBridge.FromProtoUserItem(p.Item);
            Bind(item);

            if (SelectedCell != null && SelectedCell.Item.UniqueID == p.Item.UniqueID)
                SelectedCell = null;

            if (HoverItem != null && HoverItem.UniqueID == p.Item.UniqueID)
            {
                DisposeItemLabel();
                CreateItemLabel(item);
            }

            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (User.Inventory[i] != null && User.Inventory[i].UniqueID == p.Item.UniqueID)
                {
                    User.Inventory[i] = item;
                    User.RefreshStats();
                    return;
                }
            }

            for (int i = 0; i < User.Equipment.Length; i++)
            {
                if (User.Equipment[i] != null && User.Equipment[i].UniqueID == p.Item.UniqueID)
                {
                    User.Equipment[i] = item;
                    User.RefreshStats();
                    return;
                }
            }

        }

        private void ObjectSpell(global::Web_Mir2.Shared.Protocol.sc_ObjectSpell p)
        {
            SpellObject ob = new SpellObject(p.ObjectID);
            ob.Load(p);
        }

        private void ObjectDeco(global::Web_Mir2.Shared.Protocol.sc_ObjectDeco p)
        {
            DecoObject ob = new DecoObject(p.ObjectID);
            ob.Load(p);
        }

        private void UserDash(global::Web_Mir2.Shared.Protocol.sc_UserDash p)
        {
            // 不能再用"位置+朝向相同"早退：服务端现在发的是终点包，
            // 心跳/位置同步可能已把 CurrentLocation 放到终点，早退会让冲撞动画不入队、直接瞬移。

            // 服务端整段冲撞只回一个终点包：一次 Dash 动作 + 一次 action4 动画走完全程。
            // 必须清掉 MapControl.NextAction：起手施法把它设成了未来时间点，SetAction 开头的
            // "CMain.Time < NextAction → return" 会把 Dash 动作卡在 ActionFeed 里不播放，
            // 位置却被同步到终点 = 瞬移。
            MapControl.NextAction = 0;
            GameScene.DashDebugUntil = CMain.Time + 2000;

            // 必须清掉冲撞前/起手期间残留的 Walking/Running：那些动作的 Location 是按冲撞前
            // CurrentLocation 预测的，DashL 播完后被消费会把玩家写回旧格，下一次走路就与服务端
            // 权威终点分叉，随后被 global::Web_Mir2.Shared.Protocol.sc_UserLocation 拉回。QueuedAction 同理要先清掉。
            User.QueuedAction = null;
            User.ActionFeed.Clear();

            // Params[0] 存冲撞起点（起手施法时记录的真实起点），供 SetAction/Process 按起点→终点距离插值。
            Point dashStart = User.DashStartLocation;
            User.ActionFeed.Add(new QueuedAction
            {
                Action = MirAction.DashL,
                Direction = (MirDirection)(p.Direction),
                Location = (p.Location).ToDrawingPoint(),
                Params = new List<object> { dashStart }
            });
        }

        private void UserDashFail(global::Web_Mir2.Shared.Protocol.sc_UserDashFail p)
        {
            MapControl.NextAction = 0;
            GameScene.DashDebugUntil = CMain.Time + 2000;
            User.QueuedAction = null;
            User.ActionFeed.Clear();
            User.ActionFeed.Add(new QueuedAction { Action = MirAction.DashFail, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void ObjectDash(global::Web_Mir2.Shared.Protocol.sc_ObjectDash p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                // 与 UserDash 一致：整段冲撞一个终点包、一个动作、一次动画。
                // 清掉旧行走/受击预测，避免Dash播完后被旧动作写回旧格。
                Point dashStart = ob.CurrentLocation;
                ob.ActionFeed.Clear();
                ob.ActionFeed.Add(new QueuedAction
                {
                    Action = MirAction.DashL,
                    Direction = (MirDirection)(p.Direction),
                    Location = (p.Location).ToDrawingPoint(),
                    Params = new List<object> { dashStart }
                });
            }

        }

        private void ObjectDashFail(global::Web_Mir2.Shared.Protocol.sc_ObjectDashFail p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.DashFail, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void UserBackStep(global::Web_Mir2.Shared.Protocol.sc_UserBackStep p)
        {
            if (User.Direction == (MirDirection)p.Direction && User.CurrentLocation == p.Location.ToDrawingPoint())
            {
                MapControl.NextAction = 0;
                return;
            }
            User.ActionFeed.Add(new QueuedAction { Action = MirAction.Jump, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void ObjectBackStep(global::Web_Mir2.Shared.Protocol.sc_ObjectBackStep p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                ob.JumpDistance = p.Distance;
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Jump, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
            }
        }

        private void UserDashAttack(global::Web_Mir2.Shared.Protocol.sc_UserDashAttack p)
        {
            if (User.Direction == (MirDirection)p.Direction && User.CurrentLocation == p.Location.ToDrawingPoint())
            {
                MapControl.NextAction = 0;
                return;
            }
            //User.JumpDistance = p.Distance;
            User.ActionFeed.Add(new QueuedAction { Action = MirAction.DashAttack, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void ObjectDashAttack(global::Web_Mir2.Shared.Protocol.sc_ObjectDashAttack p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                ob.JumpDistance = p.Distance;
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.DashAttack, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
            }
        }

        private void UserAttackMove(global::Web_Mir2.Shared.Protocol.sc_UserAttackMove p)//Warrior Skill - SlashingBurst
        {
            MapControl.NextAction = 0;
            if (User.CurrentLocation == p.Location.ToDrawingPoint() && User.Direction == (MirDirection)p.Direction) return;


            MapControl.RemoveObject(User);
            User.CurrentLocation = (p.Location).ToDrawingPoint();
            User.MapLocation = (p.Location).ToDrawingPoint();
            MapControl.AddObject(User);


            MapControl.FloorValid = false;
            MapControl.InputDelay = CMain.Time + 400;


            if (User.Dead) return;


            User.ClearMagic();
            User.QueuedAction = null;


            for (int i = User.ActionFeed.Count - 1; i >= 0; i--)
            {
                if (User.ActionFeed[i].Action == MirAction.Pushed) continue;
                User.ActionFeed.RemoveAt(i);
            }


            User.SetAction();

            User.ActionFeed.Add(new QueuedAction { Action = MirAction.Standing, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void SetConcentration(global::Web_Mir2.Shared.Protocol.sc_SetConcentration p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob) && ob.Race == ObjectType.Player)
            {
                var player = (PlayerObject)ob;
                player.Concentrating = p.Enabled;
                player.ConcentrateInterrupted = p.Interrupted;

                if (p.Enabled && !p.Interrupted)
                {
                    SoundManager.PlaySound(20000 + 129 * 10);
                }
            }
        }

        private void SetElemental(global::Web_Mir2.Shared.Protocol.sc_SetElemental p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob) && ob.Race == ObjectType.Player)
            {
                var player = (PlayerObject)ob;
                player.HasElements = p.Enabled;
                player.ElementCasted = p.Casted && User.ObjectID != p.ObjectID;
                player.ElementsLevel = (int)p.Value;

                if (p.Enabled && p.ElementType > 0)
                {
                    int elementType = (int)p.ElementType;
                    int maxExp = (int)p.ExpLast;
                }
            }
        }

        private void RemoveDelayedExplosion(global::Web_Mir2.Shared.Protocol.sc_RemoveDelayedExplosion p)
        {
            // 旧 .Lib 延时爆炸特效已随图集移除，包只用于驱动服务端状态。
        }
        private void SetBindingShot(global::Web_Mir2.Shared.Protocol.sc_SetBindingShot p)
        {
            // 旧 .Lib 蛛网束缚特效（飞行网/落地网）已随图集移除，包只用于驱动服务端状态。
        }


        /// <summary>
        /// 被动技能判定（权威来源：原始传奇 5config.skill 的 passive=1 字段）。
        /// 被动技能不能被自动选中施法，也不占技能快捷栏；玩家的攻杀是唯一"被动但随普攻触发"的例外，
        /// 由 ApplyAttackSpell 兜底处理，不进自动战斗的候选列表。
        /// magic.Spell 对 11xxx/10xxxx 等原始 id 就是配置表 id（<=218 是老枚举，无被动）。
        ///
        /// 下面的 handlerType 是 5config.skill 的"效果处理器类型"（JS 里按此分派结算），权威取值：
        ///   1=标准伤害(火球/雷电/冰咆哮/灵魂火符/半月/烈火/神龙)、3=自身状态/召唤(魔法盾/治愈/骷髅/神兽)、
        ///   4=持续区域(火墙/流星火雨)、5=冲撞位移(野蛮冲撞)、7=推开(抗拒火环)、8=突进斩(十步一杀)、
        ///   10=直线穿刺(刺杀剑术)、12=直线蓄力斩(开天斩/逐日/地狱火/疾光电影)、
        ///   13=纯被动属性(基本剑术/精神力战法/护体神盾)、14=普攻触发被动(攻杀剑术)。
        /// 注意：handlerType 描述"效果怎么结算"，与 passive(是否被动)、action(随攻击/独立施法) 是三个独立维度；
        ///       判定被动只看 passive，不要用 handlerType 推断。
        /// </summary>
        internal static bool IsPassiveMagic(ClientMagic magic)
        {
            if (magic == null) return false;
            int id = (int)magic.Spell;
            switch (id)
            {
                // 以下 id 在 5config.skill 里 passive=1：
                case 11011: // 基本剑术 (handlerType=13 纯被动属性，加命中)
                case 11021: // 攻杀剑术 (handlerType=14 普攻触发被动)
                case 11091: // 困龙诀 (handlerType=13)
                case 11101: // 狮子吼 (handlerType=13)
                case 12031: // 诱惑之光 (handlerType=13)
                case 13021: // 精神力战法 (handlerType=13)
                case 13101: // 心灵启示 (handlerType=13)
                case 13111: // 困魔咒 (handlerType=13)
                case 14011: // 护体神盾 (handlerType=13)
                case 1001:  // 内功护体 (handlerType=13)
                case 2001:  // 内功疗伤 (handlerType=13)
                case 3001:  // 内功强身 (handlerType=13)
                case 4001:  // 内功爆发 (handlerType=13)
                case 104000: // 铁布衫 (handlerType=13)
                case 108000: // 普通刀法 (handlerType=13)
                case 109000: // 铜皮铁骨 (handlerType=13)
                case 400001: // 护体神盾 (handlerType=13)
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 技能是否"可用"的统一口径：已解锁(MaxLevel>0) + CD 转好 + MP 足够。
        /// 自动战斗挑技能、手动普攻的攻杀兜底都走这里，避免两处判断漂移。
        /// Delay 是技能施法/CD 时长，CastTime 是上次按下/回包的时刻，二者相加为下次可用时刻。
        /// </summary>
        internal static bool IsMagicReady(ClientMagic magic, int mp)
        {
            if (magic == null || !magic.IsLearned()) return false;
            if (CMain.Time <= magic.CastTime + magic.Delay) return false;
            if (magic.BaseCost > mp) return false;
            return true;
        }

        /// <summary>
        /// "下一击技能"：按技能键只预备、不独立施放，等攻击那一刻由普攻 global::Web_Mir2.Shared.Protocol.cs_UseSkill 带 Spell 交给服务端结算。
        /// 与服务端 HumanObject.Attack(dir, spell) 的 switch case 一一对应。
        /// 战士没有独立施法动作（近身战斗），配置表 5config.skill 里这些技能 action=0（随攻击施放），
        /// 故开天斩(11071,handlerType=12)、逐日剑法(11081,handlerType=12)也走这条随攻击链路，
        /// 服务端在 Attack() 里按方向做直线群攻结算（见 HumanObject.Attack 的 case）。
        /// </summary>
        internal static bool IsNextAttackSpell(Spell spell)
        {
            switch (spell)
            {
                case Spell.攻杀剑术:
                case Spell.刺杀剑术:
                case Spell.烈火剑法:
                case Spell.半月弯刀:
                case Spell.开天斩:
                case Spell.逐日剑法:
                case Spell.十步一杀: // action=0，随攻击突进，不能走独立 MirAction.Spell
                    return true;
                default:
                    return false;
            }
        }

        public void UseSpell(int key, bool fromHold = false)
        {
            if (key > 0 && key < _holdSkillNextTry.Length)
            {
                _holdSkillNextTry[key] = CMain.Time + 100;
            }

            UserObject actor = User;

            if (actor.Dead || actor.RidingMount || actor.Fishing) return;

            if (!actor.HasClassWeapon && actor.Weapon >= 0)
            {
                ChatDialog.ReceiveChat(LanguageMgr.Get("MustWearSuitableWeapon"), ChatType.System);
                return;
            }

            if (CMain.Time < actor.BlizzardStopTime || CMain.Time < actor.ReincarnationStopTime) return;

            ClientMagic magic = null;

            for (int i = 0; i < actor.Magics.Count; i++)
            {
                if (actor.Magics[i].Key == key)
                {
                    magic = actor.Magics[i];
                    break;
                }
            }

            if (magic == null) return;

            // 原始 JS：手动释放 freeAutoSkills 里的技能会写入 freeAutoSkllID，自动战斗随后沿用。
            MapControl.RememberManualAutoSkill(magic.Spell);

            if (magic.Spell == Spell.野蛮冲撞)
            {
                GameScene.DashDebugUntil = CMain.Time + 2000;
            }

            // 214 条技能全部用原始 id：按效果 Spell 路由到已有的被动/开关分支。
            Spell effectSpell = SkillDescriptionHelper.EffectSpellOf(magic);
            if (effectSpell == Spell.无) effectSpell = magic.Spell;
            switch (effectSpell)
            {
                case Spell.基本剑术: // 纯被动，不发包
                case Spell.精神力战法: // 纯被动，不发包
                case Spell.攻杀剑术: // 随普攻由服务端掷骰授权，不接受按键直接施放
                    return;
                // 战士攻击技能一律即时释放：按技能栏直接走 default → NextMagic → global::Web_Mir2.Shared.Protocol.cs_UseSkill，
                // 不再是 SendSpellToggle 开关；服务端按 5config 的 handlerType/Aoe 结算。
                // handlerType 取值见本文件 IsPassiveMagic 上方注释（1=标准伤害/10=刺杀/12=开天逐日/13=纯被动/14=攻杀被动等）。
                default:
                    // "下一击技能"（刺杀/烈火/半月/开天/逐日/十步）：
                    // 配置表 passive=0、action=0（随攻击施放），按技能键只预备、不设 NextMagic ——
                    // 等攻击那一刻由 ApplyAttackSpell 塞进 global::Web_Mir2.Shared.Protocol.cs_UseSkill，服务端按 switch 真正结算。
                    // 必须在这里过 CD/MP：以前没判，逐日 CD 中按键仍会挂预备技能，
                    // 下一刀照发请求，服务端降级普攻，看起来就像技能没 CD。
                    if (IsNextAttackSpell(effectSpell))
                    {
                        if (!GameScene.IsMagicReady(magic, actor.MP))
                        {
                            break;
                        }

                        if (actor == User)
                        {
                            // 原始 arpgNextSkill：挂着等下一刀，不设时间窗口（出手那一刻由 ApplyAttackSpell 消费）。
                            User.PendingNextAttackSpell = magic.Spell;
                        }
                        break;
                    }
                    
                    actor.NextMagic = magic;
                    actor.NextMagicLocation = MapControl.MapLocation;
                    actor.NextMagicDirection = MapControl.MouseDirection();

                    // 玩家在这里立即进 UseMagic。原来只设 NextMagic 等 CheckInput
                    // 消费，但一直按着鼠标左键移动时移动输入会占住这一帧，技能表现为“松手才放得出来”。
                    // UseMagic 内部会 ClearMagic，所以不会重复施放。
                    if (actor == User)
                    {
                        MapControl.UseMagic(actor.NextMagic, actor);
                    }
                    break;
            }
        }
    }
}
