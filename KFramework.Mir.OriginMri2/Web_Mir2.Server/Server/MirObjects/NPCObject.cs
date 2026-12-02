using System.Drawing;
using Server.MirDatabase;
using Server.MirEnvir;
namespace Server.MirObjects
{
    public sealed class NPCObject : MapObject
    {
        public override ObjectType Race
        {
            get { return ObjectType.Merchant; }
        }

        public static NPCObject Get(uint objectID)
        {
            if (objectID == 0) return null;

            var obj = Envir.NPCs.SingleOrDefault(x => x.ObjectID == objectID);

            if (obj != null && obj is NPCObject)
            {
                return obj as NPCObject;
            }

            return null;
        }

        public int ScriptID { get; set; }

        public NPCInfoRunItem Info;
        private const long TurnDelay = 10000, SpeechDelay = 5000;
        public long TurnTime, UsedGoodsTime, VisTime, SpeechTime;
        public bool Visible = true;

        public readonly Dictionary<int, bool> VisibleLog = new Dictionary<int, bool>();
        public ConquestObject Conq;
        public readonly List<QuestInfoRunItem> Quests = new List<QuestInfoRunItem>();
        public readonly List<NPCSpeech> Speech = new List<NPCSpeech>();

        public readonly List<UserItem> UsedGoods = new List<UserItem>();
        public readonly Dictionary<string, List<UserItem>> BuyBack = new Dictionary<string, List<UserItem>>();

        public bool NeedSave;

        public NPCObject(NPCInfoRunItem info)
        {
            Info = info;
            NameColour = Color.Lime;

            Direction = (MirDirection)Envir.Random.Next(3);
            TurnTime = Envir.Time + Envir.Random.Next(100);

            Envir.NPCs.Add(this);

            Spawned();
            LoadScript();
        }

        private void LoadScript()
        {
            // 校验脚本文件能否解析到真实文件，而不是文件名等于 Name。
            // 生成器命名规范是 原始传奇/<名字>_<Index>.txt，且装饰类 NPC 故意留空 FileName，两者都不该报错。
            if (Info.OriginSettings == null && !string.IsNullOrWhiteSpace(Info.FileName))
            {
                string scriptPath = System.IO.Path.Combine(Settings.NPCPath, Info.FileName + ".txt");
                if (!System.IO.File.Exists(scriptPath))
                {
                    throw new System.InvalidOperationException($"[NPC脚本] 脚本文件不存在: NPC='{Info.Name}' 路径='{scriptPath}'");
                }
            }

            // 内嵌配置的 NPC 没有 [Quests] 脚本段，按 OriginSettings 的 fnpc/tnpc 直接绑定任务实例。
            if (Info.OriginSettings != null)
            {
                BindOriginQuests();
            }

            var script = NPCScript.GetOrAdd(ObjectID, Info.FileName, NPCScriptType.Normal);
            ScriptID = script.ScriptID;
        }

        private void BindOriginQuests()
        {
            foreach (QuestInfoRunItem quest in Envir.QuestInfoList)
            {
                if (string.IsNullOrEmpty(quest.source))
                {
                    continue;
                }

                if (quest.fnpc == Info.Index) //这是 任务开始 NPC
                {
                    quest.NpcObjectID = ObjectID;
                    quest.NpcInfo = Info;
                    if (!Quests.Contains(quest))
                    {
                        Quests.Add(quest);
                    }
                }

                if (quest.tnpc == Info.Index) //这是 任务完成 NPC
                {
                    quest.FinishNpcObjectID = ObjectID;
                }
            }
        }

        public void ProcessGoods(bool clear = false)
        {
            if (!Settings.GoodsOn) return;

            var script = NPCScript.Get(ScriptID);

            List<UserItem> deleteList = new List<UserItem>();
            List<string> emptyBuyBackKeys = null;

            foreach (var playerGoods in BuyBack)
            {
                List<UserItem> items = playerGoods.Value;
                deleteList.Clear();

                for (int i = 0; i < items.Count; i++)
                {
                    UserItem item = items[i];

                    if (DateTime.Compare(item.BuybackExpiryDate.AddMinutes(Settings.GoodsBuyBackTime), Envir.Now) <= 0 || clear)
                    {
                        deleteList.Add(item);

                        if (script.UsedTypes.Count != 0 && !script.UsedTypes.Contains(item.Info.Type))
                        {
                            continue;
                        }

                        var multiCount = UsedGoods.Count(x => x.Info.Index == item.Info.Index);

                        if (multiCount >= Settings.GoodsMaxStored)
                        {
                            UserItem nonAddedItem = UsedGoods.FirstOrDefault(e => e.IsAdded == false);

                            if (nonAddedItem != null)
                            {
                                UsedGoods.Remove(nonAddedItem);
                            }
                            else
                            {
                                UsedGoods.RemoveAt(0);
                            }
                        }

                        UsedGoods.Add(item);
                        NeedSave = true;
                    }
                }

                for (int i = 0; i < deleteList.Count; i++)
                {
                    items.Remove(deleteList[i]);
                }

                if (items.Count == 0)
                {
                    (emptyBuyBackKeys ??= new List<string>()).Add(playerGoods.Key);
                }
            }

            if (emptyBuyBackKeys != null)
            {
                for (int i = 0; i < emptyBuyBackKeys.Count; i++)
                {
                    BuyBack.Remove(emptyBuyBackKeys[i]);
                }
            }
        }

        public override void Process(DelayedAction action)
        {
            throw new NotSupportedException();
        }

        public override bool IsAttackTarget(HumanObject attacker)
        {
            return false;
        }
        public override bool IsFriendlyTarget(HumanObject ally)
        {
            throw new NotSupportedException();
        }
        public override bool IsFriendlyTarget(MonsterObject ally)
        {
            throw new NotSupportedException();
        }
        public override bool IsAttackTarget(MonsterObject attacker)
        {
            return false;
        }

        public override Buff AddBuff(BuffType type, MapObject owner, int duration, Stats stats, bool refreshStats = true, bool updateOnly = false, params int[] values)
        {
            throw new NotSupportedException();
        }

        public override int Attacked(HumanObject attacker, int damage, DefenceType type = DefenceType.ACAgility, bool damageWeapon = true)
        {
            throw new NotSupportedException();
        }

        public override int Attacked(MonsterObject attacker, int damage, DefenceType type = DefenceType.ACAgility)
        {
            throw new NotSupportedException();
        }

        public override int Struck(int damage, DefenceType type = DefenceType.ACAgility)
        {
            throw new NotSupportedException();
        }

        public override void SendHealth(HumanObject player)
        {
            throw new NotSupportedException();
        }

        public override void Die()
        {
            throw new NotSupportedException();
        }

        public override int Pushed(MapObject pusher, MirDirection dir, int distance)
        {
            throw new NotSupportedException();
        }

        public override ushort Level
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public override void ReceiveChat(string text, ChatType type)
        {
            throw new NotSupportedException();
        }

        public void Turn(MirDirection dir)
        {
            Direction = dir;

            Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectTurn { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation )});
        }

        public override void Process()
        {
            base.Process();

            if (Envir.Time > TurnTime)
            {
                TurnTime = Envir.Time + TurnDelay;
                Turn((MirDirection)Envir.Random.Next(3));
            }

            if (Envir.Time > UsedGoodsTime)
            {
                UsedGoodsTime = Envir.Time + (Settings.Minute * Settings.GoodsBuyBackTime);
                ProcessGoods();
            }

            if (Envir.Time > VisTime)
            {
                VisTime = Envir.Time + (Settings.Minute);

                if (Info.DayofWeek != "" && Info.DayofWeek != Envir.Now.DayOfWeek.ToString())
                {
                    if (Visible) Hide();
                }
                else
                {
                    int StartTime = ((Info.HourStart * 60) + Info.MinuteStart);
                    int FinishTime = ((Info.HourEnd * 60) + Info.MinuteEnd);
                    int CurrentTime = ((Envir.Now.Hour * 60) + Envir.Now.Minute);

                    if (Info.TimeVisible)
                    {
                        if (StartTime > CurrentTime || FinishTime <= CurrentTime)
                        {
                            if (Visible) Hide();
                        }
                        else if (StartTime <= CurrentTime && FinishTime > CurrentTime)
                        {
                            if (!Visible) Show();
                        }
                    }
                }
            }

            if (Speech.Count > 0 && Envir.Time > SpeechTime)
            {
                var nearby = FindNearby(4);

                SpeechTime = Envir.Time + (SpeechDelay * (nearby ? Envir.Random.Next(1, 13) : 1));

                if (nearby)
                {
                    var maxWeight = Speech.Max(x => x.Weight);

                    var speech = Speech.OrderBy(x => x.GetWeight(Envir.Random, maxWeight)).Last();

                    Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectChat { ObjectID = this.ObjectID, Text = $"{Info.Name.Split('_')[0]}:{speech.Message}", Type = (int)(ChatType.Nearby )});
                }
            }
        }

        public override void SetOperateTime()
        {
            long time = Envir.Time + 2000;

            if (TurnTime < time && TurnTime > Envir.Time)
                time = TurnTime;

            if (OwnerTime < time && OwnerTime > Envir.Time)
                time = OwnerTime;

            if (ExpireTime < time && ExpireTime > Envir.Time)
                time = ExpireTime;

            if (PKPointTime < time && PKPointTime > Envir.Time)
                time = PKPointTime;

            if (LastHitTime < time && LastHitTime > Envir.Time)
                time = LastHitTime;

            if (EXPOwnerTime < time && EXPOwnerTime > Envir.Time)
                time = EXPOwnerTime;

            if (BrownTime < time && BrownTime > Envir.Time)
                time = BrownTime;

            for (int i = 0; i < ActionList.Count; i++)
            {
                if (ActionList[i].Time >= time && ActionList[i].Time > Envir.Time) continue;
                time = ActionList[i].Time;
            }

            for (int i = 0; i < PoisonList.Count; i++)
            {
                if (PoisonList[i].TickTime >= time && PoisonList[i].TickTime > Envir.Time) continue;
                time = PoisonList[i].TickTime;
            }

            for (int i = 0; i < Buffs.Count; i++)
            {
                if (Buffs[i].NextTime >= time && Buffs[i].NextTime > Envir.Time) continue;
                time = Buffs[i].NextTime;
            }

            if (OperateTime <= Envir.Time || time < OperateTime)
                OperateTime = time;
        }

        public void Hide()
        {
            CurrentMap.Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectRemove { ObjectID = ObjectID }, CurrentLocation);
            Visible = false;
        }

        public void Show()
        {
            Visible = true;
            for (int i = CurrentMap.Players.Count - 1; i >= 0; i--)
            {
                PlayerObject player = CurrentMap.Players[i];

                if (Functions.InRange(CurrentLocation, player.CurrentLocation, Globals.DataRange))
                {
                    CheckVisible(player, true);
                    if (player.CheckStacked())
                    {
                        player.StackingTime = Envir.Time + 1000;
                        player.Stacking = true;
                    }
                }
            }
        }

        public bool FindNearby(int distance)
        {
            for (int d = 0; d <= distance; d++)
            {
                for (int y = CurrentLocation.Y - d; y <= CurrentLocation.Y + d; y++)
                {
                    if (y < 0) continue;
                    if (y >= CurrentMap.Height) break;

                    for (int x = CurrentLocation.X - d; x <= CurrentLocation.X + d; x += Math.Abs(y - CurrentLocation.Y) == d ? 1 : d * 2)
                    {
                        if (x < 0) continue;
                        if (x >= CurrentMap.Width) break;
                        if (!CurrentMap.ValidPoint(x, y)) continue;
                        Cell cell = CurrentMap.GetCell(x, y);
                        if (cell.Objects == null) continue;

                        for (int i = 0; i < cell.Objects.Count; i++)
                        {
                            MapObject ob = cell.Objects[i];
                            switch (ob.Race)
                            {
                                case ObjectType.Player:
                                    if (ob == this || ob.Dead) continue;
                                    return true;
                                default:
                                    continue;
                            }
                        }
                    }
                }
            }

            return false;
        }

        public override Packet GetInfo()
        {
            global::Web_Mir2.Shared.Protocol.sc_ObjectNPC packet = new global::Web_Mir2.Shared.Protocol.sc_ObjectNPC
            {
                ObjectID = ObjectID,
                Name = Name,
                NameUI = Info.NameUI,
                NameColour = (uint)NameColour.ToArgb(),
                Image = Info.Image,
                Colour = (uint)Info.Colour.ToArgb(),
                Location = ProtoConv.PPoint(CurrentLocation),
                Direction = (int)Direction,
                ConfigIndex = Info.Index,
                // 原始页游 NPC 显示缩放：OriginSettings.ScalePercent 是百分比（如 40/90）。
                Scale = Info.OriginSettings != null ? Info.OriginSettings.ScalePercent / 100f : 1f
            };
            packet.QuestIDs.Clear();
            foreach (var quest in Quests)
            {
                packet.QuestIDs.Add(quest.Index);
            }
            return packet;
        }

        public Packet GetUpdateInfo()
        {
            return new global::Web_Mir2.Shared.Protocol.sc_NPCImageUpdate
            {
                ObjectID = ObjectID,
                Image = Info.Image,
                Colour = (uint)(Info.Colour.ToArgb())
            };
        }

        public override void ApplyPoison(Poison p, MapObject Caster = null, bool NoResist = false, bool ignoreDefence = true)
        {
            throw new NotSupportedException();
        }

        public override string Name
        {
            get { return Info.Name; }
            set { throw new NotSupportedException(); }
        }

        public override bool Blocking
        {
            get { return Visible; }
        }


        public void CheckVisible(PlayerObject Player, bool Force = false)
        {
            VisibleLog.TryGetValue(Player.Info.Index, out bool canSee);

            if (Conq != null &&
                Conq.WarIsOn &&
                !Info.ConquestVisible)
            {
                if (canSee) CurrentMap.Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectRemove { ObjectID = ObjectID }, CurrentLocation, Player);
                VisibleLog[Player.Info.Index] = false;
                return;
            }

            if (Info.FlagNeeded != 0 && !Player.Info.Flags[Info.FlagNeeded])
            {
                if (canSee) CurrentMap.Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectRemove { ObjectID = ObjectID }, CurrentLocation, Player);
                VisibleLog[Player.Info.Index] = false;
                return;
            }

            if (Info.MinLev != 0 && Player.Level < Info.MinLev || Info.MaxLev != 0 && Player.Level > Info.MaxLev)
            {
                if (canSee) CurrentMap.Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectRemove { ObjectID = ObjectID }, CurrentLocation, Player);
                VisibleLog[Player.Info.Index] = false;
                return;
            }

            if (Info.ClassRequired != "" && Player.Class.ToString() != Info.ClassRequired)
            {
                if (canSee) CurrentMap.Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectRemove { ObjectID = ObjectID }, CurrentLocation, Player);
                VisibleLog[Player.Info.Index] = false;
                return;
            }

            if (Visible && !canSee) CurrentMap.Broadcast(GetInfo(), CurrentLocation, Player);
            else if (Force && Visible) CurrentMap.Broadcast(GetInfo(), CurrentLocation, Player);

            VisibleLog[Player.Info.Index] = true;
        }

        public override int CurrentMapIndex { get; set; }

        public override Point CurrentLocation
        {
            get { return Info.Location; }
            set { throw new NotSupportedException(); }
        }

        public override MirDirection Direction { get; set; }

        public override int Health
        {
            get { throw new NotSupportedException(); }
        }

        public override int MaxHealth
        {
            get { throw new NotSupportedException(); }
        }

    }

    public class NPCSpeech
    {
        public int Weight { get; set; }
        public string Message { get; set; }

        public int GetWeight(RandomProvider rnd, int max)
        {
            return rnd.Next(Weight, max + 100);
        }
    }
}
