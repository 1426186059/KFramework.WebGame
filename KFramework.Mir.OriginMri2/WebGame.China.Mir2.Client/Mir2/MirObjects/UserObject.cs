using Client.MirScenes;
using Client.MirScenes.Dialogs;
using WebGame.Mir2.MonoGame.Client;
namespace Client.MirObjects
{
    public partial class UserObject : PlayerObject
    {
        // 数据库角色 ID（服务端 RealId = 角色表 Index，即该角色在库里的主键；不是地图对象 ObjectID）
        public uint Id;

        // 当前血量、当前蓝量（服务端同步）
        public int HP, MP;

        // 攻击间隔(毫秒)，由等级与装备计算
        public int AttackSpeed;

        // 最终属性表（攻防/魔法/道术/准确/敏捷等）
        public Stats Stats;

        // 当前经验、升到下一级所需经验
        public long Experience, MaxExperience;
        // 10倍经验点剩余数量
        public uint SExp;

        // 交易是否已点确定锁定
        public bool TradeLocked;
        // 交易窗口中放入的金币数
        public uint TradeGoldAmount;
        // 是否允许交易（历史字段，当前客户端未使用）
        public bool AllowTrade;

        // 租赁界面金币是否已锁定
        public bool RentalGoldLocked;
        // 租赁界面物品是否已锁定
        public bool RentalItemLocked;
        // 租赁押金金币数量
        public uint RentalGoldAmount;

        // 当前生效的特殊道具效果（麻痹/传送/护身等位标志）
        public SpecialItemMode ItemMode;

        // 服务端下发的基础属性与各项属性上限（Caps）
        public global::Web_Mir2.Shared.Protocol.PBaseStats CoreStats = new global::Web_Mir2.Shared.Protocol.PBaseStats
        {
            Caps = new global::Web_Mir2.Shared.Protocol.PStats()
        };

        // 当前场景的 Buff 面板
        public virtual BuffDialog GetBuffDialog => GameScene.Scene.BuffsDialog;

        // 背包 / 装备 / 交易 / 任务物品 的槽位数组
        public UserItem[] Inventory = new UserItem[InventoryLayout.InitialSlots], Equipment = new UserItem[Enum.GetNames(typeof(EquipmentSlot)).Length], Trade = new UserItem[10], QuestInventory = new UserItem[40];
        // 快捷栏(腰带)在背包数组中的起始下标
        public int BeltIdx = InventoryLayout.BeltSlots;
        // 仓库是否已扩容
        public bool HasExpandedStorage = false;
        // 是否已设置仓库密码
        public bool HasStoragePassword = false;
        // 打开仓库是否必须输入密码
        public bool RequireStoragePassword = true;
        // 仓库密码最后设置时间
        public DateTime StoragePasswordLastSet;
        // 仓库扩容到期时间
        public DateTime ExpandedStorageExpiryTime;

        // 已学技能列表
        public List<ClientMagic> Magics = new List<ClientMagic>();
        // 当前装备凑出的套装统计（部位类型 + 数量）
        public List<ItemSets> ItemSets = new List<ItemSets>();
        // 当前已装备的部位集合（全套/套装属性判定用）
        public List<EquipmentSlot> MirSet = new List<EquipmentSlot>();

        // 已拥有的灵兽列表
        public List<ClientIntelligentCreature> IntelligentCreatures = new List<ClientIntelligentCreature>();
        // 当前出战的灵兽类型
        public IntelligentCreatureType SummonedCreatureType = IntelligentCreatureType.None;
        // 灵兽是否已召唤出场
        public bool CreatureSummoned;
        // 灵兽系统的珍珠数量
        public int PearlCount = 0;

        // 已接任务列表（协议对象 + 本地表查表）
        public UserQuestModel CurrentQuests = new UserQuestModel();
        // 已完成任务 ID 列表
        public List<int> CompletedQuests = new List<int>();
        // 登录时服务端会发一次全量 CompletedList 初始化列表；那不是"新完成任务"，不能播完成特效，
        // 否则历史所有已完成任务都会被当成新增、一次排队弹几十个特效。收到第一包后置 true。
        public bool CompletedListInitialized;
        // 已开放（未接取）任务：左上角显示“寻找 NPC”，玩家前往后才正式接取。
        public UserQuestModel OfferedQuests = new UserQuestModel();
        // 邮件列表
        public List<ClientMail> Mail = new List<ClientMail>();

        // 近战技能开关（sc_SpellToggle 下发）：攻杀、刺杀、半月、双半月、连击、双龙、烈火
        public bool Slaying, Thrusting, HalfMoon, CrossHalfMoon, DoubleSlash, TwinDrakeBlade, FlamingSword;
        // 待施放的技能（按键后由 CheckInput 消费）
        public ClientMagic NextMagic;
        // 该技能的目标格子
        public Point NextMagicLocation;
        // 该技能的施法朝向
        public MirDirection NextMagicDirection;
        // 玩家待执行的下一步动作（走/跑/攻击/施法）
        public QueuedAction QueuedAction;

        /// <summary>
        /// 原始传奇 arpgNextSkill：按下的"下一击技能"挂到下一次挥刀，出手那一刻才消费（clearNextSkill）。
        /// 不能用时间窗口：攻击节奏 attIntval 最低 1 秒，加上走位/公共CD 很容易超过窗口，
        /// 窗口一过技能就被静默丢掉，表现就是"按了技能却只出普攻、技能放不出来"。
        /// </summary>
        public Spell PendingNextAttackSpell = Spell.无;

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



