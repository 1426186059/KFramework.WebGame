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
        private void GainedQuestItem(global::Web_Mir2.Shared.Protocol.sc_GainedQuestItem p)
        {
            UserItem item = ProtoBridge.FromProtoUserItem(p.Item);
            Bind(item);
            AddQuestItem(item);
        }

        private void GainedGold(global::Web_Mir2.Shared.Protocol.sc_GainedGold p)
        {
            if (p.Gold == 0) return;

            Gold += p.Gold;
            SoundManager.PlaySound(SoundList.Gold);
            OutputMessage($"<color={CommonColor.LimeGreenHex}>获得</color> 金币 x{p.Gold}");
        }
        private void LoseGold(global::Web_Mir2.Shared.Protocol.sc_LoseGold p)
        {
            Gold -= p.Gold;
            SoundManager.PlaySound(SoundList.Gold);
        }
        private void GainedCredit(global::Web_Mir2.Shared.Protocol.sc_GainedCredit p)
        {
            if (p.Credit == 0) return;

            Credit += p.Credit;
            SoundManager.PlaySound(SoundList.Gold);
            OutputMessage($"<color={CommonColor.LimeGreenHex}>获得</color> 元宝 x{p.Credit}");
        }
        private void LoseCredit(global::Web_Mir2.Shared.Protocol.sc_LoseCredit p)
        {
            Credit -= p.Credit;
            SoundManager.PlaySound(SoundList.Gold);
        }
        private void GainedLegendCoin(global::Web_Mir2.Shared.Protocol.sc_GainedLegendCoin p)
        {
            if (p.LegendCoin == 0) return;

            LegendCoin += p.LegendCoin;
            SoundManager.PlaySound(SoundList.Gold);
            OutputMessage($"<color={CommonColor.LimeGreenHex}>获得</color> 传奇币 x{p.LegendCoin}");
        }
        private void LoseLegendCoin(global::Web_Mir2.Shared.Protocol.sc_LoseLegendCoin p)
        {
            LegendCoin -= p.LegendCoin;
            SoundManager.PlaySound(SoundList.Gold);
        }
        private void ObjectMonster(global::Web_Mir2.Shared.Protocol.sc_ObjectMonster p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob) && ob is MonsterObject mob)
            {
                PrintTool.Log($"DBG:ObjectMonster id={p.ObjectID} p.Dead={p.Dead} p.Skel={p.Skeleton} mob.Dead={mob.Dead}");
                // 已死亡的尸体不被“还活着”的刷新包复活：否则会被重新 Load，Dead 被覆盖回 false，
                // SetAction() 把怪物重置成 Standing→尸体站起来播待机。仅当刷新包也确认死亡/化为骸骨时才允许更新
                //（尸体→骸骨是合法转换）。
                if (mob.Dead && !p.Dead && !p.Skeleton)
                    return;
                mob.Load(p, true);
                return;
            }

            mob = new MonsterObject(p.ObjectID);
            PrintTool.Log($"DBG:ObjectMonster-SPAWN id={p.ObjectID} p.Dead={p.Dead} p.Skel={p.Skeleton} tableId={p.TableID}");
            mob.Load(p, false);
        }

        private void ObjectAttack(global::Web_Mir2.Shared.Protocol.sc_ObjectAttack p)
        {
            if (p.ObjectID == User.ObjectID && !Observing) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var atkOb) && atkOb.Race == ObjectType.Monster)
                PrintTool.Log($"DBG:ObjectAttack id={p.ObjectID} type={p.Type}");

            QueuedAction action = null;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                if (ob.Race == ObjectType.Player)
                {
                    action = new QueuedAction { Action = MirAction.Attack1, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() };
                }
                else
                {
                    switch (p.Type)
                    {
                        default:
                            {
                                action = new QueuedAction { Action = MirAction.Attack1, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() };
                                break;
                            }
                        case 1:
                            {
                                action = new QueuedAction { Action = MirAction.Attack2, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() };
                                break;
                            }
                        case 2:
                            {
                                action = new QueuedAction { Action = MirAction.Attack3, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() };
                                break;
                            }
                        case 3:
                            {
                                action = new QueuedAction { Action = MirAction.Attack4, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() };
                                break;
                            }
                        case 4:
                            {
                                action = new QueuedAction { Action = MirAction.Attack5, Direction = (MirDirection)(p.Direction), Location = (p.Location).ToDrawingPoint(), Params = new List<object>() };
                                break;
                            }
                    }
                }
                action.Params.Add((Spell)p.Spell);
                action.Params.Add((byte)p.Level);
                ob.ActionFeed.Add(action);
            }
        }
        /// <summary>
        /// 玩家是否正处于施法流程：已按下还没真正出手（NextMagic）、已排队等施法动作（QueuedAction/NextAction），
        /// 或正在播施法动作（CurrentAction）。受击包在这几个阶段都不能顶掉施法。
        /// </summary>
        private static bool IsUserCasting()
        {
            if (User == null)
            {
                return false;
            }

            if (User.NextMagic != null)
            {
                return true;
            }

            if (User.QueuedAction != null && User.QueuedAction.Action == MirAction.Spell)
            {
                return true;
            }

            if (User.NextAction != null && User.NextAction.Action == MirAction.Spell)
            {
                return true;
            }

            return User.CurrentAction == MirAction.Spell;
        }

        private void Struck(global::Web_Mir2.Shared.Protocol.sc_Struck p)
        {
            LogTime = CMain.Time + Globals.LogDelay;

            NextRunTime = CMain.Time + 2500;
            User.BlizzardStopTime = 0;

            // 普通攻击（怪物平A命中）不能打断玩家施法：以前这里无条件 User.ClearMagic()，
            // 并且把 Struck 动作塞进 ActionFeed，怪物碰一下就把刚按下的冰咆哮/雷电术顶掉。
            // 特定技能的打断走服务端自己的通道（野蛮冲撞 Pushed、麻痹/冰冻等毒状态），不经这里。
            bool casting = IsUserCasting();
            if (!casting)
            {
                User.ClearMagic();
            }

            if (User.ReincarnationStopTime > CMain.Time)
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_CancelReincarnation { });

            MirDirection dir = User.Direction;
            Point location = User.CurrentLocation;

            for (int i = 0; i < User.ActionFeed.Count; i++)
                if (User.ActionFeed[i].Action == MirAction.Struck) return;


            if (User.ActionFeed.Count > 0)
            {
                dir = User.ActionFeed[User.ActionFeed.Count - 1].Direction;
                location = User.ActionFeed[User.ActionFeed.Count - 1].Location;
            }

            if (User.Buffs.Any(a => a == BuffType.EnergyShield))
            {
                for (int j = 0; j < User.Effects.Count; j++)
                {
                    BuffEffect effect = null;
                    effect = User.Effects[j] as BuffEffect;

                    if (effect != null && effect.BuffType == BuffType.EnergyShield)
                    {
                        effect.Clear();
                        effect.Remove();

                        User.Effects.Add(effect = new BuffEffect(Libraries.Magic2, 1890, 6, 600, User, true, BuffType.EnergyShield) { Repeat = false });
                        SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10 + 1);

                        effect.Complete += (o, e) =>
                        {
                            User.Effects.Add(new BuffEffect(Libraries.Magic2, 1900, 2, 800, User, true, BuffType.EnergyShield) { Repeat = true });
                        };


                        break;
                    }
                }
            }

            QueuedAction action = new QueuedAction
            {
                Action = MirAction.Struck,
                Direction = dir,
                Location = location,
                Params = new List<object>()
            };
            action.Params.Add(p.AttackerID);

            int weapon = -2;
            if (MapControl.Objects.TryGetValue(p.AttackerID, out MapObject attacker))
            {
                // 攻击到玩家的怪物进入交战状态：即使没被我打掉血，也要显示它的名字/血条。
                if (attacker is MonsterObject engagedMonster)
                {
                    engagedMonster.AttackUserTime = CMain.Time + 10000;
                }

                if (attacker.Race == ObjectType.Player)
                {
                    PlayerObject player = (PlayerObject)attacker;
                    weapon = player.Weapon;
                    if (player.Class == MirClass.Assassin && weapon > -1)
                        weapon = 1;
                }
            }
            action.Params.Add(weapon);

            // 施法过程中不塞受击动作：受击动作会顶掉正在播的施法动作，施法帧序列被打断后
            // 服务端也就收不到这一发。掉血/伤害数字仍由伤害包正常显示，不受影响。
            if (casting)
            {
                return;
            }

            User.ActionFeed.Add(action);

        }
        private void ObjectStruck(global::Web_Mir2.Shared.Protocol.sc_ObjectStruck p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                // 尸体不能再进受击动作，否则会在死亡末帧与站立受击帧之间来回闪。
                if (ob.Dead) return;

                // 原始 JS 用攻击者与目标的 X 坐标差决定 startarr/stoparr/endarr 的第几组。
                if (MapControl.Objects.TryGetValue(p.AttackerID, out MapObject damageAttacker))
                {
                    if (damageAttacker.CurrentLocation.X > p.Location.X)
                    {
                        ob.LastDamageSide = 1;
                    }
                    else if (damageAttacker.CurrentLocation.X < p.Location.X)
                    {
                        ob.LastDamageSide = 2;
                    }
                    else
                    {
                        ob.LastDamageSide = 0;
                    }
                }
                else
                {
                    ob.LastDamageSide = 0;
                }

                if (ob.Race == ObjectType.Monster)
                {
                    PrintTool.Log($"DBG:ObjectStruck id={p.ObjectID}");
                }

                if (ob.SkipFrames)
                {
                    return;
                }
                if (ob.ActionFeed.Count > 0 && ob.ActionFeed[ob.ActionFeed.Count - 1].Action == MirAction.Struck) return;

                if (ob.Race == ObjectType.Player)
                    ((PlayerObject)ob).BlizzardStopTime = 0;
                QueuedAction action = new QueuedAction
                {
                    Action = MirAction.Struck,
                    Direction = (MirDirection)(p.Direction),
                    Location = (p.Location).ToDrawingPoint(),
                    Params = new List<object>()
                };
                action.Params.Add(p.AttackerID);

                int weapon = -2;
                if (MapControl.Objects.TryGetValue(p.AttackerID, out MapObject attacker) &&
                    attacker.Race == ObjectType.Player)
                {
                    PlayerObject player = (PlayerObject)attacker;
                    weapon = player.Weapon;
                    if (player.Class == MirClass.Assassin && weapon > -1)
                        weapon = 1;
                }
                action.Params.Add(weapon);
                ob.ActionFeed.Add(action);

                if (ob.Buffs.Any(a => a == BuffType.EnergyShield))
                {
                    for (int j = 0; j < ob.Effects.Count; j++)
                    {
                        BuffEffect effect = null;
                        effect = ob.Effects[j] as BuffEffect;

                        if (effect != null && effect.BuffType == BuffType.EnergyShield)
                        {
                            effect.Clear();
                            effect.Remove();

                            ob.Effects.Add(effect = new BuffEffect(Libraries.Magic2, 1890, 6, 600, ob, true, BuffType.EnergyShield) { Repeat = false });
                            SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10 + 1);

                            effect.Complete += (o, e) =>
                            {
                                ob.Effects.Add(new BuffEffect(Libraries.Magic2, 1900, 2, 800, ob, true, BuffType.EnergyShield) { Repeat = true });
                            };

                            break;
                        }
                    }
                }
            }
        }

        private void DamageIndicator(global::Web_Mir2.Shared.Protocol.sc_DamageIndicator p)
        {
            if (Settings.DisplayDamage)
            {
                if (MapControl.Objects.TryGetValue(p.ObjectID, out var obj))
                {
                    if (obj.Damages.Count >= 10)
                    {
                        return;
                    }

                    int side = obj.LastDamageSide;
                    int Piaozi_DamageId = p.DamageId;
                    switch (p.Type)
                    {
                        case (int)DamageType.Hit: // 服务端下发技能 Piaozi_DamageId；0 表示原始传奇默认 damage id=0)
                            obj.Damages.Add(new OriginMir2Damage(p.Damage.ToString(), 1000,
                                obj.Race == ObjectType.Player ? CommonColor.Red : CommonColor.White,
                                Piaozi_DamageId > 0 ? Piaozi_DamageId : OriginMir2Damage.DefaultHitPiaozi_DamageId, side));
                            break;
                        case (int)DamageType.Miss: // 原始传奇 damage id=7：只画 plus_36“闪避”图标，不画小字)
                            obj.Damages.Add(new OriginMir2Damage(string.Empty, 1200,
                                obj.Race == ObjectType.Player ? CommonColor.LightCoral : CommonColor.LightGray,
                                OriginMir2Damage.DefaultMissPiaozi_DamageId, side));
                            break;
                        case (int)DamageType.Critical: // 服务端固定下发 damage id=1（number=1 + title=31“致命”图标）)
                            obj.Damages.Add(new OriginMir2Damage(p.Damage.ToString(), 1000,
                                CommonColor.DarkRed, Piaozi_DamageId > 0 ? Piaozi_DamageId : OriginMir2Damage.DefaultCritPiaozi_DamageId, side) { Offset = 15 });
                            break;
                    }
                }
            }
        }

        private void DuraChanged(global::Web_Mir2.Shared.Protocol.sc_DuraChanged p)
        {
            UserItem item = null;
            for (int i = 0; i < User.Inventory.Length; i++)
                if (User.Inventory[i] != null && User.Inventory[i].UniqueID == p.UniqueID)
                {
                    item = User.Inventory[i];
                    break;
                }


            if (item == null)
                for (int i = 0; i < User.Equipment.Length; i++)
                {
                    if (User.Equipment[i] != null && User.Equipment[i].UniqueID == p.UniqueID)
                    {
                        item = User.Equipment[i];
                        break;
                    }
                    if (User.Equipment[i] != null && User.Equipment[i].Slots != null)
                    {
                        for (int j = 0; j < User.Equipment[i].Slots.Length; j++)
                        {
                            if (User.Equipment[i].Slots[j] != null && User.Equipment[i].Slots[j].UniqueID == p.UniqueID)
                            {
                                item = User.Equipment[i].Slots[j];
                                break;
                            }
                        }

                        if (item != null) break;
                    }
                }

            if (item == null) return;

            item.CurrentDura = (ushort)(p.CurrentDura);

            if (item.CurrentDura == 0)
            {
                User.RefreshStats();
                switch (item.Info.Type)
                {
                    case ItemType.Mount:
                        ChatDialog.ReceiveChat(LanguageMgr.Get("FriendlyNoLongerLoyal", item.Info.FriendlyName), ChatType.System);
                        break;
                    default:
                        ChatDialog.ReceiveChat(LanguageMgr.Get("FriendlyDuraDroppedToZero", item.Info.FriendlyName), ChatType.System);
                        break;
                }

            }

            if (HoverItem == item)
            {
                DisposeItemLabel();
                CreateItemLabel(item);
            }
        }
        private void HealthChanged(global::Web_Mir2.Shared.Protocol.sc_HealthChanged p)
        {
            User.HP = p.HP;
            User.MP = p.MP;
        }
        private void DeleteQuestItem(global::Web_Mir2.Shared.Protocol.sc_DeleteQuestItem p)
        {
            for (int i = 0; i < User.QuestInventory.Length; i++)
            {
                UserItem item = User.QuestInventory[i];

                if (item == null || item.UniqueID != p.UniqueID) continue;

                if (item.Count == p.Count)
                    User.QuestInventory[i] = null;
                else
                    item.Count -= (ushort)p.Count;
                break;
            }
        }

        private void DeleteItem(global::Web_Mir2.Shared.Protocol.sc_DeleteItem p)
        {
            UserObject actor = null;
            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (actor != null) break;
                UserItem item = User.Inventory[i];

                if (item != null && item.Slots.Length > 0)
                {
                    for (int j = 0; j < item.Slots.Length; j++)
                    {
                        UserItem slotItem = item.Slots[j];

                        if (slotItem == null || slotItem.UniqueID != p.UniqueID) continue;

                        if (slotItem.Count == p.Count)
                            item.Slots[j] = null;
                        else
                            slotItem.Count -= (ushort)p.Count;
                        actor = User;
                        break;
                    }
                }

                if (item == null || item.UniqueID != p.UniqueID) continue;

                if (item.Count == p.Count)
                    User.Inventory[i] = null;
                else
                    item.Count -= (ushort)p.Count;
                actor = User;
            }

            if (actor == null)
            {
                for (int i = 0; i < User.Equipment.Length; i++)
                {
                    if (actor != null) break;
                    UserItem item = User.Equipment[i];

                    if (item != null && item.Slots.Length > 0)
                    {
                        for (int j = 0; j < item.Slots.Length; j++)
                        {
                            UserItem slotItem = item.Slots[j];

                            if (slotItem == null || slotItem.UniqueID != p.UniqueID) continue;

                            if (slotItem.Count == p.Count)
                                item.Slots[j] = null;
                            else
                                slotItem.Count -= (ushort)p.Count;
                            actor = User;
                            break;
                        }
                    }

                    if (item == null || item.UniqueID != p.UniqueID) continue;

                    if (item.Count == p.Count)
                        User.Equipment[i] = null;
                    else
                        item.Count -= (ushort)p.Count;
                    actor = User;
                }
            }

            if (actor == null)
            {
                for (int i = 0; i < Storage.Length; i++)
                {
                    var item = Storage[i];
                    if (item == null || item.UniqueID != p.UniqueID) continue;

                    if (item.Count == p.Count)
                        Storage[i] = null;
                    else
                        item.Count -= (ushort)p.Count;
                    break;
                }
            }
            actor?.RefreshStats();
        }
        private void Death(global::Web_Mir2.Shared.Protocol.sc_Death p)
        {
            User.Dead = true;

            User.ActionFeed.Add(new QueuedAction { Action = MirAction.Die, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
            ShowReviveMessage = true;

            LogTime = 0;
        }
        private void ObjectDied(global::Web_Mir2.Shared.Protocol.sc_ObjectDied p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                switch (p.Type)
                {
                    default:
                        if (ob.Race == ObjectType.Monster) PrintTool.Log($"DBG:ObjectDied id={p.ObjectID} originModel={(ob is MonsterObject mo ? mo.OriginModel : 0)} name={ob.Name}");
                        // 清掉冲撞/受击残留动作，否则尸体态仍会继续播 Pushed/Struck，表现为反复抖动。
                        ob.ActionFeed.Clear();
                        ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Die, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
                        ob.Dead = true;
                        break;
                    case 1:
                        MapControl.Effects.Add(new Effect(Libraries.Magic2, 690, 10, 1000, ob.CurrentLocation));
                        ob.Remove();
                        break;
                    case 2:
                        SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10 + 1);
                        MapControl.Effects.Add(new Effect(Libraries.Magic2, 2600, 10, 1200, ob.CurrentLocation));
                        ob.Remove();
                        break;
                }
            }
        }
        private void ColourChanged(global::Web_Mir2.Shared.Protocol.sc_ColourChanged p)
        {
            User.NameColour = KFramework.MonoGame.Color.FromArgb(p.NameColour);
        }
        private void ObjectColourChanged(global::Web_Mir2.Shared.Protocol.sc_ObjectColourChanged p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (!MapControl.Objects.TryGetValue(p.ObjectID, out var ob)) return;

            var colour = KFramework.MonoGame.Color.FromArgb(p.NameColour);

            // 怪物基础名字颜色由客户端按本地配置表 Type/前缀算（见 MonsterObject.GetNameColour），
            // 服务端只在受击/狂暴/幻象等临时状态下发状态色，恢复后下发白名——
            // 此时按品质重算，否则状态结束后精英/首领会被刷成白名。召唤物保留服务端宠物档颜色。
            if (ob is MonsterObject monster && monster.MasterObjectId == 0 && colour == CommonColor.White)
            {
                colour = MonsterObject.GetNameColour(monster.MonsterConfig, monster.Name);
            }

            ob.NameColour = colour;
        }

        private void ObjectGuildNameChanged(global::Web_Mir2.Shared.Protocol.sc_ObjectGuildNameChanged p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob) && ob is PlayerObject obPlayer)
                obPlayer.GuildName = p.GuildName;
        }

        private void GainExperience(global::Web_Mir2.Shared.Protocol.sc_GainExperience p)
        {
            // 一句话显示：有 10倍经验点额外部分就一起带上，不拆两行刷屏。
            string text = p.ExtraExp > 0
                ? $"<color={CommonColor.LimeGreenHex}>获得</color> 经验 x{p.Amount}，额外经验 x{p.ExtraExp}"
                : $"<color={CommonColor.LimeGreenHex}>获得</color> 经验 x{p.Amount}";
            OutputMessage(text);
            MapObject.User.Experience += p.Amount + p.ExtraExp;
            MapObject.User.SExp = p.SExp;
        }

        private void LevelChanged(global::Web_Mir2.Shared.Protocol.sc_LevelChanged p)
        {
            User.Level = (ushort)(p.Level);
            User.Experience = p.Experience;
            User.MaxExperience = p.MaxExperience;
            User.RefreshStats();
            // 简短提示："恭喜 升级到N级"，开头动词加色，其余默认白色+描边。
            OutputMessage($"<color={CommonColor.LimeGreenHex}>恭喜</color> 升级到{p.Level}级");
            User.Effects.Add(new OriginLevelUpEffect(User));
            SoundManager.PlaySound(SoundList.LevelUp);
        }
        private void ObjectLeveled(global::Web_Mir2.Shared.Protocol.sc_ObjectLeveled p)
        {
            //其他玩家升级, 暂不处理  
        }

        private void ObjectHarvest(global::Web_Mir2.Shared.Protocol.sc_ObjectHarvest p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Harvest, Direction = ob.Direction, Location = ob.CurrentLocation });
        }

        private void ObjectHarvested(global::Web_Mir2.Shared.Protocol.sc_ObjectHarvested p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Skeleton, Direction = ob.Direction, Location = ob.CurrentLocation });
        }

    }
}

