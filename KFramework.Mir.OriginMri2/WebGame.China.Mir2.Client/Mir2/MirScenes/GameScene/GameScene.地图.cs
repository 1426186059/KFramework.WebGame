using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirScenes.Dialogs;
using Client.MirSounds;
using SlimDX;
using WebGame.Mir2.MonoGame.Client;
using Effect = Client.MirObjects.Effect;
namespace Client.MirScenes
{
    public sealed partial class GameScene : MirScene
    {
        private void KeepAlive(global::Web_Mir2.Shared.Protocol.sc_KeepAlive p)
        {
            if (p.Time == 0) return;
            CMain.PingTime = (CMain.Time - p.Time);
        }

        private void WorldMapSetup(global::Web_Mir2.Shared.Protocol.sc_WorldMapSetupInfo info)
        {
            TeleportToNPCCost = info.TeleportToNPCCost;
        }

        private void NewMapInfo(global::Web_Mir2.Shared.Protocol.sc_NewMapInfo info)
        {
            BigMapRecord newRecord = new BigMapRecord() { Index = info.MapIndex, MapInfo = ProtoBridge.FromProtoClientMapInfo(info.Info )};
            CreateBigMapButtons(newRecord);
            MapInfoList.Add(info.MapIndex, newRecord);
        }

        private void CreateBigMapButtons(BigMapRecord record)
        {
            record.MovementButtons.Clear();

            foreach (ClientMovementInfo mInfo in record.MapInfo.Movements)
            {
                // 地名图标改为不可点击的文字标签：去掉图标与点击音效，仅以文字标明地点名
                MirLabel label = new MirLabel()
                {
                    Text = mInfo.Title,
                    Parent = BigMapDialog.ViewPort,
                    AutoSize = true,
                    ForeColour = CommonColor.Gold,
                    OutLine = true,
                    Visible = false,
                    NotControl = true,
                };
                record.MovementButtons.Add(mInfo, label);
            }
        }

        private void RecreateBigMapButtons()
        {
            foreach (var record in MapInfoList.Values)
                CreateBigMapButtons(record);
        }

        private void SearchMapResult(global::Web_Mir2.Shared.Protocol.sc_SearchMapResult info)
        {
        }
        private void UserInformation(global::Web_Mir2.Shared.Protocol.sc_UserInformation p)
        {
            User = new UserObject(p.ObjectID);
            User.Load(p);
            MainDialog.PModeLabel.Visible = User.Class == MirClass.Wizard || User.Class == MirClass.Taoist;
            Gold = p.Gold;
            Credit = p.Credit;
            LegendCoin = p.LegendCoin;

            CharacterDialog = new CharacterDialog(MirGridType.Equipment, User) { Parent = this, Visible = false };
            CharacterSkillDialog = new CharacterSkillDialog { Parent = this, Visible = false };
            InventoryDialog.RefreshInventory();
            SkillBarDialogs.UpdateUI();
            AllowObserve = p.AllowObserve;
            Observing = p.Observer;
        }
        private void UserSlotsRefresh(global::Web_Mir2.Shared.Protocol.sc_UserSlotsRefresh p)
        {
            User.SetSlots(p);
        }

        private void UserLocation(global::Web_Mir2.Shared.Protocol.sc_UserLocation p)
        {
            // 移动锁已在 SetAction 发起走/跑时按服务端 MoveDelay(600ms) 起算，
            // 这里不能再用回包时刻二次延长，否则每次都会多锁一个网络往返（日志里 17~67ms 空档）。
            // 只有转向回包才需要立刻解锁，避免 Standing 的 2.5s 锁拖住后续移动。
            if (User.CurrentAction == MirAction.Standing || User.CurrentAction == MirAction.MountStanding ||
                User.CurrentAction == MirAction.Stance || User.CurrentAction == MirAction.Stance2)
            {
                MapControl.NextAction = 0;
            }

            // 冲撞终点包与位置校正包可能先后到达；这时不要把冲撞动画或玩家在冲撞期间按下的
            // 下一次移动输入清掉，也不要加 400ms 输入延迟，否则冲撞结束后会感觉“顿一下”。
            bool dashRecent = CMain.Time < GameScene.DashDebugUntil;
            bool locationSame = User.CurrentLocation == p.Location.ToDrawingPoint();
            bool dashPending = User.CurrentAction == MirAction.DashL || User.CurrentAction == MirAction.DashAttack;
            for (int i = 0; i < User.ActionFeed.Count; i++)
            {
                MirAction queued = User.ActionFeed[i].Action;
                if (queued == MirAction.DashL || queued == MirAction.DashAttack || queued == MirAction.DashFail)
                {
                    dashPending = true;
                    break;
                }
            }

            GameScene.DashDebug($"UserLocation 本地={User.CurrentLocation} 服务端={p.Location} 动作={User.CurrentAction} dashPending={dashPending} 本地朝向={User.Direction} 服务端朝向={p.Direction}");

            // 服务端每一刀普攻都会回一个同位置/同朝向的 UserLocation。原版客户端在这里直接清
            // NextAction；否则 Attack1 设的 2500ms 移动锁会把下一刀也挡住，表现为普攻一顿一顿。
            // 只在攻击动作的同位置回包上清，不影响走路/跑步自己的移动节奏锁。
            bool attackActionNow = User.CurrentAction == MirAction.Attack1 || User.CurrentAction == MirAction.MountAttack;
            if (attackActionNow && locationSame && User.Direction == (MirDirection)p.Direction)
            {
                MapControl.NextAction = 0;
            }

            if (locationSame && User.Direction == (MirDirection)p.Direction) return;

            // 临时诊断：自动战斗跑动被服务端校正时，打印本地预测位置 vs 服务端位置。
            if (GameScene.Scene != null && GameScene.Scene.MapControl != null && GameScene.Scene.MapControl.AutoFight)
                PrintTool.Log($"DBG:AutoFight校正 本地预测={User.CurrentLocation} 服务端={p.Location} 动作={User.CurrentAction} 本地朝向={User.Direction} 服务端朝向={p.Direction}");

            MapControl.RemoveObject(User);
            User.CurrentLocation = (p.Location).ToDrawingPoint();
            User.MapLocation = (p.Location).ToDrawingPoint();
            MapControl.AddObject(User);

            MapControl.FloorValid = false;

            // 随攻击位移技能（十步一杀）服务端位置校正到达时，本地 Attack1 刚把 NextAction
            // 锁到 +2500ms。若不在这里解锁，SetAction() 会被移动锁挡掉，角色帧停在攻击最后一帧。
            // 逐日剑法已改为原地释放剑气，正常只收到同位置回包，不会走这里。
            bool attackAction = User.CurrentAction == MirAction.Attack1 || User.CurrentAction == MirAction.MountAttack;
            if (attackAction && CMain.Time < MapControl.NextAction)
            {
                PrintTool.Log($"[位移技能诊断] 服务端位置校正解锁 动作={User.CurrentAction} 本地={User.CurrentLocation} 服务端={p.Location} NextAction剩余={MapControl.NextAction - CMain.Time}ms");
                MapControl.NextAction = 0;
            }

            // 冲撞刚结束时服务端仍可能因 ActionTime 未到拒绝一步行走，只是回了个朝向校正；
            // 位置没变就不要惩罚输入，否则表现为冲撞后偶发顿 400ms。
            MapControl.InputDelay = dashPending || (dashRecent && locationSame) ? 0 : CMain.Time + 400;

            if (User.Dead) return;

            User.ClearMagic();
            if (!dashPending && !(dashRecent && locationSame))
            {
                User.QueuedAction = null;
            }

            for (int i = User.ActionFeed.Count - 1; i >= 0; i--)
            {
                MirAction action = User.ActionFeed[i].Action;
                // 冲撞终点包与位置校正包可能先后到达；不能把服务端终点包排好的 Dash 动画清掉，
                // 否则位置被校正到终点但动画直接瞬移。
                if (action == MirAction.Pushed || action == MirAction.DashL || action == MirAction.DashAttack) continue;
                User.ActionFeed.RemoveAt(i);
            }

            User.SetAction();
        }
        private void ReceiveChat(global::Web_Mir2.Shared.Protocol.sc_Chat p)
        {
            ChatDialog.ReceiveChat(p.Message, (ChatType)(p.Type));
        }
        private void ObjectPlayer(global::Web_Mir2.Shared.Protocol.sc_ObjectPlayer p)
        {
            PlayerObject player = new PlayerObject(p.ObjectID);
            player.Load(p);
        }

        private void ObjectRemove(global::Web_Mir2.Shared.Protocol.sc_ObjectRemove p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob))
            {
                if (ob.Race == ObjectType.Monster) PrintTool.Log($"DBG:ObjectRemove id={p.ObjectID}");
                ob.Remove();
            }
        }
        private void ObjectTurn(global::Web_Mir2.Shared.Protocol.sc_ObjectTurn p)
        {
            if (p.ObjectID == User.ObjectID && !Observing) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Standing, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void ObjectWalk(global::Web_Mir2.Shared.Protocol.sc_ObjectWalk p)
        {
            if (p.ObjectID == User.ObjectID && !Observing) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Walking, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void ObjectRun(global::Web_Mir2.Shared.Protocol.sc_ObjectRun p)
        {
            if (p.ObjectID == User.ObjectID && !Observing) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Running, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
        }

        private void ObjectChat(global::Web_Mir2.Shared.Protocol.sc_ObjectChat p)
        {
            // 说话都进聊天窗口；头顶气泡只给玩家，怪物/NPC 不显示。
            ChatDialog.ReceiveChat(p.Text, (ChatType)(p.Type));

            if (!MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob)) return;
            if (!(ob is PlayerObject)) return;

            ob.Chat(RegexFunctions.CleanChatString(p.Text));
        }

        private void MapChanged(global::Web_Mir2.Shared.Protocol.sc_MapChanged p)
        {
            var isCurrentMap = (MapControl.Index == p.MapIndex);

            if (isCurrentMap)
                MapControl.ResetMap(false);
            else
            {
                MapControl.Index = p.MapIndex;
                MapControl.FileName = Path.Combine(Settings.MapPath, p.FileName + ".map");
                MapControl.Title = p.Title;
                MapControl.MiniMap = (ushort)(p.MiniMap);
                MapControl.BigMap = (ushort)(p.BigMap);
                MapControl.Music = (ushort)(p.Music);
                MapLoadStart = DateTime.Now;   // 采样：整条地图加载链路的起点
                //KFramework.MonoGame.PrintTool.Log($"[Map] 收到 MapChanged: {p.FileName}(Index={p.MapIndex})  切到={Path.GetFileNameWithoutExtension(MapControl.FileName)}  时刻={DateTime.Now:HH:mm:ss.fff}");
                _ = MapControl.LoadMapAsync();
            }

            MapControl.NextAction = 0;
            Scene.MapControl.AutoPath = false;
            User.CurrentLocation = (p.Location).ToDrawingPoint();
            User.MapLocation = (p.Location).ToDrawingPoint();
            MapControl.AddObject(User);

            User.Direction = (MirDirection)(p.Direction);

            User.QueuedAction = null;
            User.ActionFeed.Clear();
            User.ClearMagic();
            User.SetAction();

            GameScene.CanRun = false;

            MapControl.FloorValid = false;
            MapControl.InputDelay = CMain.Time + 400;
        }

        private void MapInformation(global::Web_Mir2.Shared.Protocol.sc_MapInformation p)
        {
            if (MapControl != null && !MapControl.IsDisposed)
                MapControl.Dispose();
            MapControl = new MapControl
            {
                Index = p.MapIndex,
                FileName = Path.Combine(Settings.MapPath, p.FileName + ".map"),
                Title = p.Title,
                MiniMap = (ushort)(p.MiniMap),
                BigMap = (ushort)(p.BigMap),
                Lightning = p.Lightning,
                Fire = p.Fire,
                Music = (ushort)(p.Music)
            };
            // 登录进游戏的第一张地图（服务器按角色存档下发），随后可能紧跟一个 MapChanged 纠正到实际所在图。
            MapLoadStart = DateTime.Now;   // 采样：整条地图加载链路的起点
            //KFramework.MonoGame.PrintTool.Log($"[Map] 收到 MapInformation: {p.FileName}(Index={p.MapIndex})  时刻={DateTime.Now:HH:mm:ss.fff}");
            _ = MapControl.LoadMapAsync();
            InsertControl(0, MapControl);
        }

        private void TeleportIn()
        {
            User.Effects.Add(new Effect(Libraries.Magic, 260, 10, 500, User));
            SoundManager.PlaySound(SoundList.Teleport);
        }

        private void MapEffect(global::Web_Mir2.Shared.Protocol.sc_MapEffect p)
        {
            switch (p.Effect)
            {
                case (int)SpellEffect.Mine:
                    SoundManager.PlaySound(10091);
                    Effect HitWall = new Effect(Libraries.Effect, 8 * p.Value, 3, 240, p.Location.ToDrawingPoint()) { Light = 0 };
                    MapControl.Effects.Add(HitWall);
                    break;
                case (int)SpellEffect.Tester:
                    Effect eff = new Effect(Libraries.Effect, 328, 10, 500, p.Location.ToDrawingPoint()) { Light = 0 };
                    MapControl.Effects.Add(eff);
                    break;
            }
        }

    }
}