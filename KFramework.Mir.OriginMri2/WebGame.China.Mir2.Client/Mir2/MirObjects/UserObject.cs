using Client.MirScenes;
using Client.MirScenes.Dialogs;
using WebGame.Mir2.MonoGame.Client;
namespace Client.MirObjects
{
    public partial class UserObject : PlayerObject
    {
        public uint Id;

        public int HP, MP;

        public int AttackSpeed;

        public Stats Stats;

        public long Experience, MaxExperience;
        public uint SExp; // 10倍经验点剩余数量

        public bool TradeLocked;
        public uint TradeGoldAmount;
        public bool AllowTrade;

        public bool RentalGoldLocked;
        public bool RentalItemLocked;
        public uint RentalGoldAmount;

        public SpecialItemMode ItemMode;

        public global::Web_Mir2.Shared.Protocol.PBaseStats CoreStats = new global::Web_Mir2.Shared.Protocol.PBaseStats
        {
            Caps = new global::Web_Mir2.Shared.Protocol.PStats()
        };

        public virtual BuffDialog GetBuffDialog => GameScene.Scene.BuffsDialog;

        public UserItem[] Inventory = new UserItem[InventoryLayout.InitialSlots], Equipment = new UserItem[Enum.GetNames(typeof(EquipmentSlot)).Length], Trade = new UserItem[10], QuestInventory = new UserItem[40];
        public int BeltIdx = InventoryLayout.BeltSlots;
        public bool HasExpandedStorage = false;
        public bool HasStoragePassword = false;
        public bool RequireStoragePassword = true;
        public DateTime StoragePasswordLastSet;
        public DateTime ExpandedStorageExpiryTime;

        public List<ClientMagic> Magics = new List<ClientMagic>();
        public List<ItemSets> ItemSets = new List<ItemSets>();
        public List<EquipmentSlot> MirSet = new List<EquipmentSlot>();

        public List<ClientIntelligentCreature> IntelligentCreatures = new List<ClientIntelligentCreature>();
        public IntelligentCreatureType SummonedCreatureType = IntelligentCreatureType.None;
        public bool CreatureSummoned;
        public int PearlCount = 0;

        public List<ClientQuestProgress> CurrentQuests = new List<ClientQuestProgress>();
        public List<int> CompletedQuests = new List<int>();
        // 登录时服务端会发一次全量 CompletedList 初始化列表；那不是"新完成任务"，不能播完成特效，
        // 否则历史所有已完成任务都会被当成新增、一次排队弹几十个特效。收到第一包后置 true。
        public bool CompletedListInitialized;
        // 已开放（未接取）任务：左上角显示“寻找 NPC”，玩家前往后才正式接取。
        public List<ClientQuestProgress> OfferedQuests = new List<ClientQuestProgress>();
        public List<ClientMail> Mail = new List<ClientMail>();

        public bool Slaying, Thrusting, HalfMoon, CrossHalfMoon, DoubleSlash, TwinDrakeBlade, FlamingSword;
        public ClientMagic NextMagic;
        public Point NextMagicLocation;
        public MirDirection NextMagicDirection;
        public QueuedAction QueuedAction;

        /// <summary>按技能后，第一下普攻借用该技能表现的有效窗口（毫秒）。</summary>
        public const long LastAttackSkillWindow = 1000;
        /// <summary>最近一次按下的技能（原始 id 即 Spell 值）；仅影响窗口内的第一下普攻。</summary>
        public Spell LastUsedSpell = Spell.无;
        /// <summary>最近一次按下技能的时间戳（CMain.Time 基准）。</summary>
        public long LastUsedSpellTime;

        public UserObject() { }
        public UserObject(uint objectID) : base(objectID)
        {
            Stats = new Stats();
        }

        public virtual void Load(global::Web_Mir2.Shared.Protocol.sc_UserInformation info)
        {
            Id = info.RealId;
            Name = info.Name;
            NameColour = KFramework.MonoGame.Color.FromArgb(info.NameColour);
            GuildName = info.GuildName;
            GuildRankName = info.GuildRank;
            Class = (MirClass)(info.Class);
            Gender = (MirGender)(info.Gender);
            Level = (ushort)(info.Level);

            // 纯线上：本地玩家也必须从 Equipment 反推并设置 origin 分层模型号，否则 _originModel=0 会跳过整个 origin 绘制分支（整人黑屏）。
            SetUserOriginModels(ProtoConv.UserItemArray(info.Equipment, info.EquipmentLength));

            CurrentLocation = (info.Location).ToDrawingPoint();
            MapLocation = (info.Location).ToDrawingPoint();
            GameScene.Scene.MapControl.AddObject(this);

            Direction = (MirDirection)(info.Direction);
            Hair = (byte)(info.Hair);

            HP = info.HP;
            MP = info.MP;

            Experience = info.Experience;
            MaxExperience = info.MaxExperience;
            SExp = info.SExp;

            LevelEffects = (LevelEffects)(info.LevelEffects);

            Inventory = ProtoConv.UserItemArray(info.Inventory, info.InventoryLength);
            Equipment = ProtoConv.UserItemArray(info.Equipment, info.EquipmentLength);
            QuestInventory = ProtoConv.UserItemArray(info.QuestInventory, info.QuestInventoryLength);

            HasExpandedStorage = info.HasExpandedStorage;
            HasStoragePassword = info.HasStoragePassword;
            RequireStoragePassword = info.RequireStoragePassword;
            StoragePasswordLastSet = System.DateTime.FromBinary(info.StoragePasswordLastSet);
            ExpandedStorageExpiryTime = System.DateTime.FromBinary(info.ExpandedStorageExpiryTime);

            Magics = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(info.Magics, ProtoBridge.FromProtoClientMagic));
            for (int i = 0; i < Magics.Count; i++ )
            {
                Magics[i].CastTime += CMain.Time;
            }

            // 已学技能列表到这里才到位：SetUserOriginModels 在第 85 行先于 Magics 赋值执行，
            // 那次预载遍历的是空列表；这里补一次全量预载（高优先级、各方向），否则之后被去重逻辑跳过永不加载。
            PreLoadSelfMagicEffects();

            IntelligentCreatures = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(info.IntelligentCreatures, ProtoBridge.FromProtoClientIntelligentCreature));
            SummonedCreatureType = (IntelligentCreatureType)(info.SummonedCreatureType);
            CreatureSummoned = info.CreatureSummoned;

            BindAllItems();

            RefreshStats();

            SetAction();
        }

        public void SetSlots(global::Web_Mir2.Shared.Protocol.sc_UserSlotsRefresh p)
        {
            Inventory = ProtoConv.UserItemArray(p.Inventory, p.InventoryLength);
            Equipment = ProtoConv.UserItemArray(p.Equipment, p.EquipmentLength);

            BindAllItems();
            SetUserOriginModels(Equipment);   // 装备变化后刷新 origin 分层模型号（与 Load 保持一致）
            RefreshStats();
        }

        public override void SetLibraries()
        {
            base.SetLibraries();
        }

        public override void SetEffects()
        {
            base.SetEffects();
        }

        public override void SetAction()
        {
            if (QueuedAction != null && !GameScene.Observing)
            {
                // 野蛮冲撞必须能打断还在排队的 Running/Walking：跑动中按下技能时，
                // 旧逻辑只在 ActionFeed 为空时才入队，导致 Spell 被下一帧移动输入顶掉。
                if (MapControl.IsDashCollisionAction(QueuedAction))
                {
                    ActionFeed.Clear();
                    ActionFeed.Add(QueuedAction);
                    QueuedAction = null;
                }
                // 日志实测：冲撞后偶发回拉是客户端拿旧预测落点执行了 Running，
                // 而服务端刚刷出的怪挡住了路。入队前必须按当前场景重检整条落点。
                else if (!ValidateQueuedMove(QueuedAction))
                {
                    QueuedAction = null;
                }
                else if ((ActionFeed.Count == 0) || (ActionFeed.Count == 1 && NextAction.Action == MirAction.Stance))
                {
                    ActionFeed.Clear();
                    ActionFeed.Add(QueuedAction);
                    QueuedAction = null;
                }
            }

            base.SetAction();
        }

        private bool ValidateQueuedMove(QueuedAction action)
        {
            if (action == null) return true;

            bool isWalk = action.Action == MirAction.Walking || action.Action == MirAction.MountWalking || action.Action == MirAction.Sneek;
            bool isRun = action.Action == MirAction.Running || action.Action == MirAction.MountRunning;
            if (!isWalk && !isRun) return true;

            MapControl map = GameScene.Scene?.MapControl;
            if (map == null) return false;

            if (isWalk)
            {
                return map.EmptyCell(action.Location);
            }

            int distance = Math.Max(1, (int)Functions.MaxDistance(CurrentLocation, action.Location));
            for (int i = 1; i <= distance; i++)
            {
                if (!map.EmptyCell(Functions.PointMove(CurrentLocation, action.Direction, i)))
                {
                    return false;
                }
            }
            return map.EmptyCell(action.Location);
        }
        public override void ProcessFrames()
        {
            base.ProcessFrames();

            // 绝不能按 NextMotion 帧推进去清 QueuedAction：冲撞动画每推进一帧都会命中 clear，
            // 玩家在冲撞期间按下的下一次移动/技能输入会被直接丢掉，表现为冲撞后偶尔卡顿/按键没反应。
            // QueuedAction 只在 UserObject.SetAction 成功把它转进 ActionFeed 时才清空。
            if ((CurrentAction == MirAction.Standing || CurrentAction == MirAction.MountStanding || CurrentAction == MirAction.Stance || CurrentAction == MirAction.Stance2 || CurrentAction == MirAction.DashFail) && (QueuedAction != null || NextAction != null))
                SetAction();
        }

    }
}



