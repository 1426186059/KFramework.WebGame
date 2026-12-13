using Client.MirControls;
using Client.MirGraphics;
using Client.MirScenes;
using WebGame.Mir2.MonoGame.Client;
namespace Client.MirObjects
{
    partial class MonsterObject : MapObject
    {
        public override ObjectType Race
        {
            get { return ObjectType.Monster; }
        }

        public override bool Blocking
        {
            get { return AI == 64 || (AI == 81 && Direction == (MirDirection)6) ? false : !Dead; }
        }

        public Point ManualLocationOffset
        {
            get
            {
                switch (BaseImage)
                {
                    case Monster.EvilMir:
                        return new Point(-21, -15);
                    case Monster.PalaceWall2:
                    case Monster.PalaceWallLeft:
                    case Monster.PalaceWall1:
                    case Monster.GiGateSouth:
                    case Monster.GiGateWest:
                    case Monster.SSabukWall1:
                    case Monster.SSabukWall2:
                    case Monster.SSabukWall3:
                        return new Point(-10, 0);
                    case Monster.GiGateEast:
                        return new Point(-45, 7);
                    default:
                        return new Point(0, 0);
                }
            }
        }

        public Monster BaseImage;

        /// <summary>
        /// 非零 = 本怪走原始传奇 CDN 独立图集：值是服务器 MonsterInfo.Image（页游 model 号）。
        /// 该编号与 Crystal 的 Monster 枚举完全不同源，旧的 .Lib switch 分支必须整段跳过。
        /// </summary>
        private int _originModel;

        /// <summary>暴露给调试日志：本怪走 CDN 独立图集时的页游 model 号（服务器 MonsterInfo.Image）。</summary>
        public int OriginModel => _originModel;

        /// <summary>统一动画口径的模型来源（基类 ActionFrameCount / ApplyAtlasFrameInterval 使用）。</summary>
        protected override int AnimOriginModel => _originModel;

        /// <summary>
        /// 是否要补画独立椭圆阴影（当前只有鸡 model 4160）。由 MapControl 在实体绘制之前统一画一遍：
        /// 逐只画会与身体纹理交替，每只鸡都要切段/draw call；同纹理集中画则整层只占一段。
        /// </summary>
        public bool NeedsIndependentShadow => !Dead && OriginShadowRemover.ShouldDrawChickenEllipse(Mir2ObjectKind.Monster, _originModel);

        /// <summary>后台懒预取：把自己当前动作的各方向暖好，转身不跳帧（低优先级，空闲才下）。</summary>
        public byte Effect;
        public bool Skeleton;

        public FrameSet Frames = new FrameSet();

        public uint TargetID;

        /// <summary>最近一次攻击到玩家（本人收到 AttackerID 为此怪的受击包）的时间戳，用于交战判定。</summary>
        public long AttackUserTime;

        /// <summary>
        /// 本地配置表里是否为 type != 1 的特殊怪（精英/首领/大Boss/世界Boss/宝箱/灵宠…）；
        /// 原始传奇只有 type==1 的普通怪不显示名字。
        /// </summary>
        public bool IsPackSpecial => MonsterConfig != null && MonsterConfig.Type != 1;

        /// <summary>
        /// 名字自带 [xxx] 前缀的怪（[精]…/[首领]…/[世界]…），作为颜色判定之外的兜底。
        /// </summary>
        public bool IsNamedSpecial => !string.IsNullOrEmpty(Name) && Name[0] == '[';

        /// <summary>召唤物/宠物（服务端下发 MasterObjectId），名字带“(主人名)”，和特殊怪一样常驻显示，不按交战隐藏。</summary>
        public bool IsSummon => MasterObjectId != 0;

        /// <summary>头顶信息（名字/血条/血量）是否常驻：配置表 type!=1 的特殊怪 + 召唤物。</summary>
        public bool AlwaysShowInfo => IsSummon || IsPackSpecial || IsNamedSpecial;

        /// <summary>
        /// 是否处于“与玩家交战”状态：被玩家打到（HealthTime，服务端受击后按 Expire 保留）或主动攻击到玩家（AttackUserTime）。
        /// </summary>
        public bool IsEngaged => HealthTime > CMain.Time || AttackUserTime > CMain.Time;

        public bool Stoned;

        public Color OldNameColor;


        public uint MasterObjectId;

        /// <summary>召唤物名字里的“(主人名)”是否已补上（主人可能晚于召唤物进入视野，在 Process 里补一次）。</summary>
        private bool _masterNameApplied;

        public MonsterType Rarity;

        /// <summary>怪物配置表索引（服务端 sc_ObjectMonster.TableID，即 MonsterInfo.json 的 Index）。</summary>
        public int TableID;

        /// <summary>本地怪物配置行（ExcelConfig/MonsterInfo.json），按配置 ID 现查；老服务端没下发 ID 或表未加载时为空。</summary>
        public MonsterInfoTable MonsterConfig
        {
            get
            {
                return ExcelTableMgr.TryGetMonsterByIndex(TableID, out MonsterInfoTable config) ? config : null;
            }
        }

        // 原始传奇 4config.monster 的品质配色（按 4config 里各类怪的实际 color 归纳）：
        // [精]/[魔]/活动怪 = 黄 0xFFA500，[首领]/[世界] = 红 0xFF0000，[皇陵]/[凶]/大Boss = 橙红 0xFF4500，
        // [极品] = 0xD78B00，五行宝箱 = 0xF4C535。
        // 注意 FromArgb 的参数是 AARRGGBB，高字节就是 alpha：必须写满 0xFF，否则 A=0 全透明，
        // 名牌只剩黑色描边（看起来就是“精英怪名字是黑的”）。
        private static readonly Color EliteNameColour = KFramework.MonoGame.Color.FromArgb(0xFFFFA500);
        private static readonly Color LeaderNameColour = KFramework.MonoGame.Color.FromArgb(0xFFFF0000);
        private static readonly Color BossNameColour = KFramework.MonoGame.Color.FromArgb(0xFFFF4500);
        private static readonly Color PreciousNameColour = KFramework.MonoGame.Color.FromArgb(0xFFD78B00);
        private static readonly Color TreasureNameColour = KFramework.MonoGame.Color.FromArgb(0xFFF4C535);

        private static readonly string[] LeaderPrefixes = { "[首领]", "[世界]", "[远古]", "[禁地]", "[福利]", "[兽王]" };
        private static readonly string[] BossPrefixes = { "[皇陵]", "[凶]", "[洪荒]", "[生肖]", "[大陆]", "[圣域]", "[镇]", "[宝藏]", "[青龙]", "[白虎]", "[朱雀]", "[玄武]" };
        private static readonly string[] ElitePrefixes = { "[精]", "[魔]", "[魂]", "[星陨]", "[时空]", "[海]", "[节日]", "[金靴]", "[试炼]", "[魔教]", "[斗战]", "[斗茶]", "[坐骑]", "[喜]", "[怒]", "[哀]", "[惧]", "[爱]", "[恶]", "[福]" };
        private static readonly string[] PreciousPrefixes = { "[极品]" };
        private static readonly string[] TreasurePrefixes = { "[土]", "[火]", "[金]", "[木]", "[水]" };

        private static bool HasAnyPrefix(string name, string[] prefixes)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            foreach (string prefix in prefixes)
            {
                if (name.StartsWith(prefix, System.StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 按品质返回名字颜色。本服配置表不搬 4config.monster.color，客户端照 4config 的
        /// type + 名字前缀自己还原原版配色：普通怪白名（只交战时显示），精英黄、首领/世界Boss 红、
        /// 大Boss 橙红、[极品] 暗金、五行宝箱金。
        /// </summary>
        public static Color GetNameColour(MonsterInfoTable config, string name)
        {
            if (config == null)
            {
                return CommonColor.White;
            }

            if (HasAnyPrefix(name, LeaderPrefixes))
            {
                return LeaderNameColour;
            }

            if (HasAnyPrefix(name, BossPrefixes))
            {
                return BossNameColour;
            }

            if (HasAnyPrefix(name, ElitePrefixes))
            {
                return EliteNameColour;
            }

            if (HasAnyPrefix(name, PreciousPrefixes))
            {
                return PreciousNameColour;
            }

            if (HasAnyPrefix(name, TreasurePrefixes))
            {
                return TreasureNameColour;
            }

            switch (config.Type)
            {
                case 3:
                    // 世界BOSS：红色
                    return LeaderNameColour;
                case 4:
                    // 无前缀的精英/首领/大Boss：原版多为橙红
                    return BossNameColour;
                case 7:
                    // 宝箱：金色
                    return TreasureNameColour;
                default:
                    // 普通怪（type 1）白名，原版从不在头顶显示，只有交战时才显示
                    return CommonColor.White;
            }
        }

        public MonsterObject(uint objectID) : base(objectID) { }

        /// <summary>
        /// 召唤物名字：服务端格式是 “配置名(主人名)”，配置名从本地表取，主人名按 MasterObjectId 在场景里补。
        /// 主人可能比召唤物晚进入视野，所以 Process 里会重试一次，成功后就置位不再重复拼接。
        /// </summary>
        private void TryAppendMasterName()
        {
            if (_masterNameApplied || string.IsNullOrEmpty(Name))
            {
                return;
            }

            if (!MapControl.Objects.TryGetValue(MasterObjectId, out MapObject master))
            {
                return;
            }

            Name = $"{Name}({master.Name})";
            _masterNameApplied = true;
        }

        public void Load(global::Web_Mir2.Shared.Protocol.sc_ObjectMonster info, bool update = false)
        {
            TableID = info.TableID;
            // 名字颜色不再随 ObjectMonster 下发：非召唤物按品质算，召唤物等 sc_ObjectColourChanged 同步宠物档颜色。
            NameColour = CommonColor.White;


            // 名字/外观模型/战斗参数都是 MonsterInfo.json 配置数据，按 TableID 查本地表，协议不再下发。
            MonsterInfoTable monsterConfig = MonsterConfig;
            if (monsterConfig == null)
            {
                Name = string.Empty;
                BaseImage = 0;
                _originModel = 0;
                Effect = 0;
                AI = 0;
                Light = 0;
            }
            else
            {
                Name = string.IsNullOrEmpty(monsterConfig.GameName) ? monsterConfig.Name : monsterConfig.GameName;
                BaseImage = (Monster)monsterConfig.Image;
                _originModel = monsterConfig.Image;
                Effect = monsterConfig.Effect;
                AI = monsterConfig.AI;
                Light = monsterConfig.Light;
            }

            // 配置表里的 Image 是原始传奇页游 model 号（1083~65535），不是 Crystal .Lib 图集编号。
            // 保留原值，改由 Mir2OriginObjectLibrary 按 model/动作/方向加载 CDN 独立图集；
            // 旧的 .Lib switch（含 Gates/Pets/Siege 等基于旧枚举的分支）整段跳过，避免误命中越界。
            Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, _originModel,
                                            Mir2OriginObjectLibrary.ActionStand, 0, EResLoadPriority.Visible);

            Mir2OriginObjectLibrary.PreLoadAction(Mir2ObjectKind.Monster, _originModel, Mir2OriginObjectLibrary.ActionDie, EResLoadPriority.User);
            Mir2OriginObjectLibrary.PreLoadAction(Mir2ObjectKind.Monster, _originModel, Mir2OriginObjectLibrary.ActionAttack, EResLoadPriority.Background);

            CurrentLocation = (info.Location).ToDrawingPoint();
            MapLocation = (info.Location).ToDrawingPoint();
            if (!update) GameScene.Scene.MapControl.AddObject(this);

            Direction = (MirDirection)(info.Direction);
            Dead = info.Dead;
            Poison = (PoisonType)(info.Poison);
            Skeleton = info.Skeleton;
            Hidden = info.Hidden;

            MasterObjectId = info.MasterObjectId;
            Rarity = (MonsterType)(info.Rarity);

            if (MasterObjectId != 0)
            {
                // 召唤物：服务端名字是 “配置名(主人名)”，主人名字是运行期数据，按 MasterObjectId 本地补。
                _masterNameApplied = false;
                TryAppendMasterName();
            }
            else
            {
                // 稀有度标签与怪物名同一行：用【】包住，且绝不引入 '_'。
                // DrawName 是按 '_' 拆行绘制的，之前拼成「非凡_雪域魔王」才会把标签单独画在上面一行。
                string configName = monsterConfig == null
                    ? Name
                    : (string.IsNullOrEmpty(monsterConfig.GameName) ? monsterConfig.Name : monsterConfig.GameName);

                Name = Rarity == MonsterType.Normal ? configName : $"【{Rarity.ToLocalizedString()}】{configName}";

                // 名字颜色必须按配置表原名判断（[首领]/[圣域] 等前缀是用 StartsWith 匹配的，
                // 稀有度标签顶在最前面会把原前缀挡住）。召唤物保留服务端下发的宠物档颜色，不覆盖。
                if (monsterConfig != null)
                {
                    NameColour = GetNameColour(monsterConfig, configName);
                }
            }
            OldNameColor = NameColour;
            Buffs = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(info.Buffs, e => (BuffType)e));

            if (Skeleton)
                ActionFeed.Add(new QueuedAction { Action = MirAction.Skeleton, Direction = Direction, Location = CurrentLocation });
            else if (Dead)
                ActionFeed.Add(new QueuedAction { Action = MirAction.Dead, Direction = Direction, Location = CurrentLocation });


            //Special Actions
            switch (BaseImage)
            {
                case Monster.BoneFamiliar:
                case Monster.Shinsu:
                case Monster.HolyDeva:
                case Monster.HellKnight1:
                case Monster.HellKnight2:
                case Monster.HellKnight3:
                case Monster.HellKnight4:
                case Monster.LightningBead:
                case Monster.HealingBead:
                case Monster.PowerUpBead:
                    if (!info.Extra) ActionFeed.Add(new QueuedAction { Action = MirAction.Appear, Direction = Direction, Location = CurrentLocation });
                    break;
                case Monster.FrostTiger:
                case Monster.FlameTiger:
                    SitDown = info.Extra;
                    break;
                case Monster.ZumaStatue:
                case Monster.ZumaGuardian:
                case Monster.FrozenZumaStatue:
                case Monster.FrozenZumaGuardian:
                case Monster.ZumaTaurus:
                case Monster.DemonGuard:
                case Monster.Turtlegrass:
                case Monster.ManTree:
                case Monster.EarthGolem:
                case Monster.AssassinScroll:
                case Monster.WarriorScroll:
                case Monster.TaoistScroll:
                case Monster.WizardScroll:
                case Monster.PurpleFaeFlower:
                    Stoned = info.Extra;
                    break;
            }

            //Frames
            Frames = FrameSet.DefaultMonster;

            SetAction();

            if (CurrentAction == MirAction.Standing)
            {
                if (Frame != null)
                {
                    FrameIndex = CMain.Random.Next(Frame.Count);
                }
            }

            NextMotion -= NextMotion % 100;


            ProcessBuffs();
        }

        public void ProcessBuffs()
        {
            for (int i = 0; i < Buffs.Count; i++)
            {
                AddBuffEffect(Buffs[i]);
            }
        }

        public override bool ShouldDrawHealth()
        {
            // 普通怪默认不显示血条，只有交战（被玩家攻击 / 攻击到玩家）时才显示；精英/首领/召唤物一直显示。
            if (AlwaysShowInfo || IsEngaged) return true;

            string name = string.Empty;
            if (Name.Contains("(")) name = Name.Substring(Name.IndexOf("(") + 1, Name.Length - Name.IndexOf("(") - 2);

            // 选中/悬停的怪物也常驻显示血条（原始传奇选中即显示），不必先打一下掉血才显示。
            if (SelectionTarget == this || MouseObject == this || MagicObject == this) return true;

            return Name.EndsWith(string.Format("({0})", User.Name)) || MirScenes.Dialogs.GroupDialog.GroupList.Contains(name);
        }

        public override void Process()
        {
            bool update = CMain.Time >= NextMotion || GameScene.CanMove;
            SkipFrames = ActionFeed.Count > 1;

            if (MasterObjectId != 0 && !_masterNameApplied)
            {
                TryAppendMasterName();
            }

            ProcessFrames();

            if (Frame == null)
            {
                DrawFrame = 0;
                DrawWingFrame = 0;
            }
            else
            {
                DrawFrame = Frame.Start + (Frame.OffSet * (byte)Direction) + FrameIndex;
                DrawWingFrame = Frame.EffectStart + (Frame.EffectOffSet * (byte)Direction) + EffectFrameIndex;
            }


            switch (CurrentAction)
            {
                case MirAction.Walking:
                case MirAction.Running:
                case MirAction.Pushed:
                case MirAction.Jump:
                case MirAction.DashL:
                case MirAction.DashR:
                case MirAction.DashAttack:
                    if (Frame == null)
                    {
                        OffSetMove = Point.Zero;
                        Movement = CurrentLocation;
                        break;
                    }
                    int i = CurrentAction == MirAction.Running ? 2 : 1;

                    if (CurrentAction == MirAction.Jump) i = -JumpDistance;
                    if (CurrentAction == MirAction.DashAttack) i = JumpDistance;

                    Movement = Functions.PointMove(CurrentLocation, Direction, CurrentAction == MirAction.Pushed ? 0 : -i);

                    int count = Frame.Count;
                    int index = FrameIndex;

                    if (CurrentAction == MirAction.DashR || CurrentAction == MirAction.DashL)
                    {
                        count = 3;
                        index %= 3;
                    }

                    switch (Direction)
                    {
                        case MirDirection.Up:
                            OffSetMove = new Point(0, (int)((MapControl.CellHeight * i / (float)(count)) * (index + 1)));
                            break;
                        case MirDirection.UpRight:
                            OffSetMove = new Point((int)((-MapControl.CellWidth * i / (float)(count)) * (index + 1)), (int)((MapControl.CellHeight * i / (float)(count)) * (index + 1)));
                            break;
                        case MirDirection.Right:
                            OffSetMove = new Point((int)((-MapControl.CellWidth * i / (float)(count)) * (index + 1)), 0);
                            break;
                        case MirDirection.DownRight:
                            OffSetMove = new Point((int)((-MapControl.CellWidth * i / (float)(count)) * (index + 1)), (int)((-MapControl.CellHeight * i / (float)(count)) * (index + 1)));
                            break;
                        case MirDirection.Down:
                            OffSetMove = new Point(0, (int)((-MapControl.CellHeight * i / (float)(count)) * (index + 1)));
                            break;
                        case MirDirection.DownLeft:
                            OffSetMove = new Point((int)((MapControl.CellWidth * i / (float)(count)) * (index + 1)), (int)((-MapControl.CellHeight * i / (float)(count)) * (index + 1)));
                            break;
                        case MirDirection.Left:
                            OffSetMove = new Point((int)((MapControl.CellWidth * i / (float)(count)) * (index + 1)), 0);
                            break;
                        case MirDirection.UpLeft:
                            OffSetMove = new Point((int)((MapControl.CellWidth * i / (float)(count)) * (index + 1)), (int)((MapControl.CellHeight * i / (float)(count)) * (index + 1)));
                            break;
                    }

                    OffSetMove = new Point(OffSetMove.X % 2 + OffSetMove.X, OffSetMove.Y % 2 + OffSetMove.Y);
                    break;
                default:
                    OffSetMove = Point.Zero;
                    Movement = CurrentLocation;
                    break;
            }


            DrawY = Movement.Y > CurrentLocation.Y ? Movement.Y : CurrentLocation.Y;

            DrawLocation = new Point((Movement.X - User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth, (Movement.Y - User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);
            DrawLocation.Offset(-OffSetMove.X, -OffSetMove.Y);
            DrawLocation.Offset(User.OffSetMove);
            DrawLocation = DrawLocation.Add(ManualLocationOffset);
            DrawLocation.Offset(GlobalDisplayLocationOffset);

            for (int i = 0; i < Effects.Count; i++)
                Effects[i].Process();

            Color newColour = Poison switch
            {
                _ when (Poison & PoisonType.DelayedExplosion) == PoisonType.DelayedExplosion => CommonColor.Orange,
                _ when (Poison & (PoisonType.Paralysis | PoisonType.LRParalysis)) != 0 => CommonColor.Gray,
                _ when (Poison & PoisonType.Frozen) == PoisonType.Frozen => CommonColor.Blue,
                _ when (Poison & PoisonType.Blindness) == PoisonType.Blindness => CommonColor.MediumVioletRed,
                _ when (Poison & (PoisonType.Stun | PoisonType.Dazed)) != 0 => CommonColor.Yellow,
                _ when (Poison & PoisonType.Slow) == PoisonType.Slow => CommonColor.Purple,
                _ when (Poison & PoisonType.Bleeding) == PoisonType.Bleeding => CommonColor.DarkRed,
                _ when (Poison & PoisonType.Red) == PoisonType.Red => CommonColor.Red,
                _ when (Poison & PoisonType.Green) == PoisonType.Green => CommonColor.Green,
                _ => CommonColor.White
            };

            if (newColour != DrawColour)
            {
                DrawColour = newColour;
                GameScene.Scene.MapControl.TextureValid = false;
            }
        }

        public bool SetAction()
        {
            if (NextAction != null && !GameScene.CanMove)
            {
                switch (NextAction.Action)
                {
                    case MirAction.Walking:
                    case MirAction.Running:
                    case MirAction.Pushed:
                        return false;
                }
            }

            //IntelligentCreature

            if (ActionFeed.Count == 0)
            {
                if (Dead)
                {
                    // 死亡怪物保持尸体态(Dead)，绝不再回落 Standing。
                    // 原版 Mir2 靠 Draw 里 if(Dead) 画尸体帧兜底，所以 CurrentAction 被改回 Standing 也无碍；
                    // 但 origin 移植后绘制按 CurrentAction 选帧（Draw/EnsureCdnFrame 都用 MapAction(CurrentAction)），
                    // 回落 Standing 会把死鹿画成“站起来”——即用户看到的“死亡→待机、卡在待机”。
                    // 保持 Dead 后，下面那行 FrameIndex=Frame.Count-1 才会生效，尸体停在倒地末帧。
                    CurrentAction = MirAction.Dead;
                }
                else
                {
                    CurrentAction = Stoned ? MirAction.Stoned : MirAction.Standing;
                    if (CurrentAction == MirAction.Standing) CurrentAction = SitDown ? MirAction.SitDown : MirAction.Standing;
                    if (Dead && CurrentAction == MirAction.Standing) PrintTool.Log($"DBG:BUG-DeadToStanding id={ObjectID}");
                }
                if (Dead) PrintTool.Log($"DBG:SetAction-EmptyFeed-Dead id={ObjectID} -> {CurrentAction}");

                Frames.TryGetValue(CurrentAction, out Frame);

                if (MapLocation != CurrentLocation)
                {
                    GameScene.Scene.MapControl.RemoveObject(this);
                    MapLocation = CurrentLocation;
                    GameScene.Scene.MapControl.AddObject(this);
                }

                FrameIndex = 0;

                EnsureCdnFrame();

                if (Frame == null) return false;

                ApplyAtlasFrameInterval();

                if ((CurrentAction == MirAction.Dead || CurrentAction == MirAction.Skeleton) && Frame.Count > 0)
                    FrameIndex = Frame.Count - 1;
            }
            else
            {
                QueuedAction action = ActionFeed[0];
                ActionFeed.RemoveAt(0);

                CurrentActionLevel = 0;
                CurrentAction = action.Action;
                if (Dead && action.Action != MirAction.Dead && action.Action != MirAction.Skeleton && action.Action != MirAction.Revive)
                    PrintTool.Log($"DBG:SetAction-Dead->{action.Action} id={ObjectID}");
                CurrentLocation = action.Location;
                Direction = action.Direction;

                Point temp;
                switch (CurrentAction)
                {
                    case MirAction.Walking:
                    case MirAction.Running:
                    case MirAction.Pushed:
                        int i = CurrentAction == MirAction.Running ? 2 : 1;
                        temp = Functions.PointMove(CurrentLocation, Direction, CurrentAction == MirAction.Pushed ? 0 : -i);
                        break;
                    case MirAction.Jump:
                    case MirAction.DashAttack:
                        temp = Functions.PointMove(CurrentLocation, Direction, JumpDistance);
                        break;
                    default:
                        temp = CurrentLocation;
                        break;
                }

                temp = new Point(action.Location.X, temp.Y > CurrentLocation.Y ? temp.Y : CurrentLocation.Y);

                if (MapLocation != temp)
                {
                    GameScene.Scene.MapControl.RemoveObject(this);
                    MapLocation = temp;
                    GameScene.Scene.MapControl.AddObject(this);
                }


                switch (CurrentAction)
                {
                    case MirAction.Pushed:
                        Frames.TryGetValue(MirAction.Walking, out Frame);
                        break;
                    case MirAction.Jump:
                        Frames.TryGetValue(MirAction.Jump, out Frame);
                        break;
                    case MirAction.DashAttack:
                        Frames.TryGetValue(MirAction.DashAttack, out Frame);
                        break;
                    case MirAction.AttackRange1:
                        if (!Frames.TryGetValue(CurrentAction, out Frame))
                            Frames.TryGetValue(MirAction.Attack1, out Frame);
                        break;
                    case MirAction.AttackRange2:
                        if (!Frames.TryGetValue(CurrentAction, out Frame))
                            Frames.TryGetValue(MirAction.Attack2, out Frame);
                        break;
                    case MirAction.AttackRange3:
                        if (!Frames.TryGetValue(CurrentAction, out Frame))
                            Frames.TryGetValue(MirAction.Attack3, out Frame);
                        break;
                    case MirAction.Special:
                        if (!Frames.TryGetValue(CurrentAction, out Frame))
                            Frames.TryGetValue(MirAction.Attack1, out Frame);
                        break;
                    case MirAction.Skeleton:
                        if (!Frames.TryGetValue(CurrentAction, out Frame))
                            Frames.TryGetValue(MirAction.Dead, out Frame);
                        break;
                    case MirAction.Hide:
                        switch (BaseImage)
                        {
                            case Monster.Shinsu1:
                                BaseImage = Monster.Shinsu;
                                Frames = FrameSet.DefaultMonster;
                                Frames.TryGetValue(CurrentAction, out Frame);
                                break;
                            default:
                                Frames.TryGetValue(CurrentAction, out Frame);
                                break;
                        }
                        break;
                    case MirAction.Dead:
                        switch (BaseImage)
                        {
                            case Monster.Shinsu:
                            case Monster.Shinsu1:
                            case Monster.HolyDeva:
                            case Monster.GuardianRock:
                            case Monster.CharmedSnake://SummonSnakes
                            case Monster.HellKnight1:
                            case Monster.HellKnight2:
                            case Monster.HellKnight3:
                            case Monster.HellKnight4:
                            case Monster.HellBomb1:
                            case Monster.HellBomb2:
                            case Monster.HellBomb3:
                                Remove();
                                return false;
                            default:
                                Frames.TryGetValue(CurrentAction, out Frame);
                                break;
                        }
                        break;
                    default:
                        Frames.TryGetValue(CurrentAction, out Frame);
                        break;

                }

                FrameIndex = 0;

                EnsureCdnFrame();

                if (Frame == null) return false;

                ApplyAtlasFrameInterval();

                // 尸体(Dead)与死亡动画共用同一张图集(action=10)，倒地姿势就是死亡动画的最后一帧；
                // SetAction 把 FrameIndex 重置为 0 会画到第 0 帧(刚倒下/站立起始)，故尸体态强制停在最后一帧。
                if ((CurrentAction == MirAction.Dead || CurrentAction == MirAction.Skeleton) && Frame.Count > 0)
                    FrameIndex = Frame.Count - 1;

                Point front = Functions.PointMove(CurrentLocation, Direction, 1);

                switch (CurrentAction)
                {
                    case MirAction.Appear:
                        break;
                    case MirAction.Pushed:
                        FrameIndex = Frame.Count - 1;
                        GameScene.Scene.Redraw();
                        break;
                    case MirAction.Jump:
                        break;
                    case MirAction.Walking:
                        GameScene.Scene.Redraw();
                        break;
                    case MirAction.Running:
                        GameScene.Scene.Redraw();
                        break;
                    case MirAction.Attack1:
                        CurrentActionLevel = (byte)action.Params[1];
                        switch (BaseImage)
                        {
                            case Monster.FlamingWooma:
                                break;
                            case Monster.ZumaTaurus:
                                break;
                            case Monster.MinotaurKing:
                                break;
                            case Monster.FlamingMutant:
                                break;
                            case Monster.DemonWolf:
                                break;
                            case Monster.AncientBringer:
                                break;
                            case Monster.Manticore:
                                break;
                            case Monster.YinDevilNode:
                                break;
                            case Monster.YangDevilNode:
                                break;
                            case Monster.GreatFoxSpirit:
                                break;
                            case Monster.EvilMir:
                                byte random = (byte)CMain.Random.Next(7);
                                for (int i = 0; i <= 7 + random; i++)
                                {
                                    Point source = new Point(User.CurrentLocation.X + CMain.Random.Next(-7, 7), User.CurrentLocation.Y + CMain.Random.Next(-7, 7));

                                }
                                break;
                            case Monster.CrawlerLave:
                                break;
                            case Monster.HellKeeper:
                                break;
                            case Monster.IcePillar:
                                break;
                            case Monster.TrollKing:
                                break;
                            case Monster.HellBomb1:
                                break;
                            case Monster.HellBomb2:
                                break;
                            case Monster.HellBomb3:
                                break;
                            case Monster.WitchDoctor:
                                break;
                            case Monster.SeedingsGeneral:
                                break;
                            case Monster.RestlessJar:
                                break;
                            case Monster.AssassinBird:
                                break;
                            case Monster.Nadz:
                                break;
                            case Monster.AvengingWarrior:
                                break;
                            case Monster.FlyingStatue:
                                break;
                            case Monster.HoodedSummoner:
                                break;
                        }
                        break;
                    case MirAction.Attack2:
                        CurrentActionLevel = (byte)action.Params[1];

                        break;
                    case MirAction.Attack3:
                        CurrentActionLevel = (byte)action.Params[1];
                        break;
                    case MirAction.Attack4:
                        CurrentActionLevel = (byte)action.Params[1];
                        break;
                    case MirAction.Attack5:
                        CurrentActionLevel = (byte)action.Params[1];
                        break;
                    case MirAction.AttackRange1:
                        TargetID = (uint)action.Params[0];
                        CurrentActionLevel = (byte)action.Params[4];
                        switch (BaseImage)
                        {
                            case Monster.KingScorpion:
                                break;
                            case Monster.DarkDevil:
                                break;
                            case Monster.ShamanZombie:
                                break;
                            case Monster.GuardianRock:
                                break;
                            case Monster.GreatFoxSpirit:
                                byte random = (byte)CMain.Random.Next(4);
                                for (int i = 0; i <= 4 + random; i++)
                                {
                                    Point source = new Point(User.CurrentLocation.X + CMain.Random.Next(-7, 7), User.CurrentLocation.Y + CMain.Random.Next(-7, 7));

                                }
                                break;
                            case Monster.EvilMir:
                                break;
                            case Monster.DragonStatue:
                                break;
                            case Monster.TurtleKing:
                                break;
                            case Monster.HellBolt:
                                break;
                            case Monster.WitchDoctor:
                                break;
                            case Monster.FlyingStatue:
                                break;
                            case Monster.ManectricKing:
                                break;
                            case Monster.IcePillar:
                                break;
                            case Monster.ElementGuard:
                                break;
                            case Monster.KingGuard:
                                break;
                            case Monster.CatShaman:
                                break;
                            case Monster.SeedingsGeneral:
                                break;
                            case Monster.RestlessJar:
                                break;
                            case Monster.AvengingSpirit:
                                break;
                            case Monster.ClawBeast:
                                break;
                            case Monster.DarkCaptain:
                                break;
                            case Monster.FloatingRock:
                                break;
                            case Monster.FrozenKnight:
                                break;
                            case Monster.IcePhantom:
                                break;
                            case Monster.BlackTortoise:
                                break;
                            case Monster.AssassinScroll:
                                break;
                            case Monster.PurpleFaeFlower:
                                break;
                            case Monster.WarriorScroll:
                                break;
                            case Monster.WizardScroll:
                                break;
                        }
                        break;
                    case MirAction.AttackRange2:
                        TargetID = (uint)action.Params[0];
                        CurrentActionLevel = (byte)action.Params[4];
                        switch (BaseImage)
                        {
                            case Monster.TurtleKing:
                                break;
                            case Monster.SeedingsGeneral:
                                break;
                            case Monster.PeacockSpider: //BROKEN
                                break;
                            case Monster.DarkCaptain:
                                break;
                            case Monster.IcePhantom:
                                break;
                        }
                        break;
                    case MirAction.AttackRange3:
                        TargetID = (uint)action.Params[0];
                        CurrentActionLevel = (byte)action.Params[4];
                        break;
                    case MirAction.Struck:
                        uint attackerID = (uint)action.Params[0];
                        StruckWeapon = -2;
                        if (action.Params.Count > 1)
                        {
                            StruckWeapon = (int)action.Params[1];
                        }
                        else if (MapControl.Objects.TryGetValue(attackerID, out MapObject ob))
                        {
                            if (ob.Race == ObjectType.Player)
                            {
                                PlayerObject player = (PlayerObject)ob;
                                StruckWeapon = player.Weapon;
                                if (player.Class == MirClass.Assassin && StruckWeapon > -1)
                                    StruckWeapon = 1;
                            }
                        }

                        break;
                    case MirAction.Die:
                        break;
                    case MirAction.Dead:
                        GameScene.Scene.Redraw();
                        GameScene.Scene.MapControl.SortObject(this);
                        if (MouseObject == this) MouseObjectID = 0;
                        if (SelectionTarget == this || TargetObject == this || MagicObject == this)
                            SelectTarget(null);

                        for (int i = 0; i < Effects.Count; i++)
                            Effects[i].Remove();

                        DeadTime = CMain.Time;

                        break;
                }

            }

            GameScene.Scene.MapControl.TextureValid = false;

            NextMotion = CMain.Time + FrameInterval;

            return true;
        }


        /// <summary>
        /// 原始传奇 CDN 怪物（_originModel&gt;0）没有 .Lib 帧表，Load() 里 Frames 回落成占位 FrameSet.DefaultMonster，
        /// 其 Standing/Die/... 是写死的假帧数/间隔（如 Die=10帧@100ms）。若直接用那些值，死亡会被截断/提速。
        /// 这里对 CDN 怪物【始终】用 CDN 图集真实帧数 + intval 覆盖合成 Frame，让 ProcessFrames 按真实节奏推进动画。
        /// 图集未就绪时回落 1 帧（死亡帧已在出场时预载，开始时通常已就绪）。
        /// 非 CDN 怪物（_originModel&lt;=0）不动：它们的帧表只剩 FrameSet.DefaultMonster 占位值。
        /// </summary>
        private void EnsureCdnFrame()
        {
            if (_originModel <= 0) return;
            int action = Mir2OriginObjectLibrary.MapAction(CurrentAction);
            // 统一动画口径：帧数 + 逐帧毫秒一次取齐（2config.modelInfo 的 totaldir/intval + 该方向图集真实帧数），
            // 与 Draw/DrawAnchored 用同一套方向映射，不再单独算 drawDir。
            if (TryGetOriginAnim(out int count, out int interval, out _, out _) && count > 0)
            {
                Frame = new Frame(0, count, 0, interval > 0 ? interval : 120);
                return;
            }
            // 图集未就绪：保留 Frames.TryGetValue 已设好的占位 DefaultMonster[action]（如 Standing=4 帧/Walking=6 帧），
            // 避免被算成 1 帧导致动画卡死；图集加载后、下次换动作（含待机自循环）会自然取到真实帧数。
            if (Frame == null)
            {
                int dir = Mir2OriginObjectLibrary.GetDir(Mir2OriginObjectLibrary.DefaultTotalDir, (int)Direction);
                int drawDir = (int)Direction >= 5 ? (8 - dir) : dir;
                if (Mir2OriginObjectLibrary.IsMissing(Mir2ObjectKind.Monster, _originModel, action, drawDir)
                    || Mir2OriginObjectLibrary.IsMissing(Mir2ObjectKind.Monster, _originModel, action, 0))
                {
                    PrintTool.Log($"DBG:EnsureCdnFrame-空动画 id={ObjectID} model={_originModel} 切到 [{Mir2OriginObjectLibrary.ActionName(action)}] 但图集已缺失");
                }
                Frame = new Frame(0, 1, 0, 120);
            }
        }

        private void ProcessFrames()
        {
            if (Frame == null) return;

            switch (CurrentAction)
            {
                case MirAction.Walking:
                    if (!GameScene.CanMove) return;

                    GameScene.Scene.MapControl.TextureValid = false;

                    if (SkipFrames) UpdateFrame();

                    if (UpdateFrame() >= Frame.Count)
                    {
                        FrameIndex = Frame.Count - 1;
                        SetAction();
                    }
                    break;
                case MirAction.Running:
                    if (!GameScene.CanMove) return;

                    GameScene.Scene.MapControl.TextureValid = false;

                    if (SkipFrames) UpdateFrame();

                    if (UpdateFrame() >= Frame.Count)
                    {
                        FrameIndex = Frame.Count - 1;
                        SetAction();
                    }
                    break;
                case MirAction.Pushed:
                    if (!GameScene.CanMove) return;

                    GameScene.Scene.MapControl.TextureValid = false;

                    FrameIndex -= 2;

                    if (FrameIndex < 0)
                    {
                        FrameIndex = 0;
                        SetAction();
                    }
                    break;
                case MirAction.Jump:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.DashAttack:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            switch (FrameIndex)
                            {
                                case 4:
                                    {
                                    }
                                    break;
                            }
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Show:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            switch (BaseImage)
                            {
                                case Monster.ZumaStatue:
                                case Monster.ZumaGuardian:
                                case Monster.RedThunderZuma:
                                case Monster.FrozenRedZuma:
                                case Monster.FrozenZumaStatue:
                                case Monster.FrozenZumaGuardian:
                                case Monster.ZumaTaurus:
                                case Monster.DemonGuard:
                                case Monster.EarthGolem:
                                case Monster.Turtlegrass:
                                case Monster.ManTree:
                                case Monster.AssassinScroll:
                                case Monster.WarriorScroll:
                                case Monster.TaoistScroll:
                                case Monster.WizardScroll:
                                case Monster.PurpleFaeFlower:
                                    Stoned = false;
                                    break;
                                case Monster.Shinsu:
                                    BaseImage = Monster.Shinsu1;
                                    Frames = FrameSet.DefaultMonster;
                                    break;
                            }

                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            switch (FrameIndex)
                            {
                                case 1:
                                    {
                                        break;
                                    }
                            }

                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Hide:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            switch (BaseImage)
                            {
                                case Monster.CannibalPlant:
                                case Monster.WaterDragon:
                                case Monster.CreeperPlant:
                                case Monster.EvilCentipede:
                                case Monster.DigOutZombie:
                                case Monster.Armadillo:
                                case Monster.ArmadilloElder:
                                    Remove();
                                    return;
                                case Monster.ZumaStatue:
                                case Monster.ZumaGuardian:
                                case Monster.RedThunderZuma:
                                case Monster.FrozenRedZuma:
                                case Monster.FrozenZumaStatue:
                                case Monster.FrozenZumaGuardian:
                                case Monster.ZumaTaurus:
                                case Monster.DemonGuard:
                                case Monster.EarthGolem:
                                case Monster.Turtlegrass:
                                case Monster.ManTree:
                                case Monster.AssassinScroll:
                                case Monster.WarriorScroll:
                                case Monster.TaoistScroll:
                                case Monster.WizardScroll:
                                case Monster.PurpleFaeFlower:
                                    Stoned = true;
                                    return;
                            }


                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Appear:
                case MirAction.Standing:
                case MirAction.Stoned:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            if (CurrentAction == MirAction.Standing)
                            {
                                switch (BaseImage)
                                {
                                    case Monster.SnakeTotem://SummonSnakes Totem
                                        break;
                                    case Monster.PalaceWall1:
                                        break;
                                }
                            }

                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Attack1:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        Point front = Functions.PointMove(CurrentLocation, Direction, 1);

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            // 与 Crystal 原版同口径：近战攻击播完立刻回落 Standing。
                            // 这里曾漏掉 SetAction()（清理旧 .Lib 特效时把 if (SetAction()) 外壳一起删了），
                            // 导致怪物打完一下后永远停在攻击末帧（如雪域魔王），只能等下一次攻击才重新播放。
                            SetAction();
                        }
                        else
                        {
                            switch (FrameIndex)
                            {
                                case 1:
                                    {
                                        break;
                                    }
                                case 2:
                                    {
                                        switch (BaseImage)
                                        {
                                            // Sanjian
                                            case Monster.FurbolgCommander:
                                                break;


                                            case Monster.StainHammerCat:
                                                break;
                                            case Monster.HornedWarrior:
                                                break;
                                            case Monster.FrozenFighter:
                                                break;
                                            case Monster.PurpleFaeFlower: // Slash effect on mob
                                                break;
                                        }
                                    }
                                    break;
                                case 3:
                                    {
                                        break;
                                    }
                                case 4:
                                    {
                                        switch (BaseImage)
                                        {
                                            case Monster.GeneralMeowMeow:
                                                break;
                                            case Monster.Armadillo:
                                                break;
                                            case Monster.StainHammerCat:
                                                break;
                                            case Monster.StrayCat:
                                                break;
                                            case Monster.OmaSlasher:
                                                break;
                                            case Monster.AvengerPlant:
                                                break;
                                            case Monster.ManTree:
                                                break;
                                            case Monster.HornedMage:
                                                break;
                                            case Monster.DarkWraith:
                                                break;
                                            case Monster.FightingCat:
                                                break;
                                            case Monster.FlamingMutant:
                                                break;
                                            case Monster.DarkOmaKing:
                                                break;
                                            case Monster.WaterDragon:
                                                break;
                                            case Monster.PurpleFaeFlower: // Animation on the target.
                                                break;
                                        }
                                    }
                                    break;
                                case 5:
                                    {
                                        break;
                                    }
                                case 6:
                                    {
                                        break;
                                    }
                                case 7:
                                    {
                                        switch (BaseImage)
                                        {
                                            case Monster.AxePlant:
                                                break;
                                            case Monster.TreeQueen://Fire Bombardment
                                                break;
                                            case Monster.HornedCommander:
                                                break;
                                        }
                                        break;
                                    }
                                case 8:
                                    {
                                        MapObject ob = MapControl.GetObject(TargetID);

                                        break;
                                    }
                                case 9:
                                    {
                                        break;
                                    }
                            }
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.SitDown:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Attack2:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        Point front = Functions.PointMove(CurrentLocation, Direction, 1);

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            switch (FrameIndex)
                            {
                                case 1:
                                    {
                                    }
                                    break;
                                case 2:
                                    {
                                    }
                                    break;
                                case 3:
                                    {
                                    }
                                    break;
                                case 4:
                                    {
                                        break;
                                    }
                                case 5:
                                    {
                                        break;

                                    }
                                case 6:
                                    {
                                    }
                                    break;
                                case 7:
                                    {
                                    }
                                    break;
                                case 8:
                                    {
                                    }
                                    break;
                                case 9:
                                    {
                                    }
                                    break;
                                case 10:
                                    {
                                    }
                                    break;
                                case 11:
                                    {
                                    }
                                    break;
                                case 19:
                                    {
                                    }
                                    break;
                            }
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Attack3:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            switch (FrameIndex)
                            {
                                case 1:
                                    switch (BaseImage)
                                    {
                                        case Monster.OlympicFlame:
                                            break;
                                        case Monster.GasToad:
                                            break;
                                        case Monster.HornedCommander:
                                            {
                                                //Spin
                                                int loops = CurrentActionLevel;
                                                int duration = 7 * FrameInterval;
                                                int totalDuration = loops * duration;


                                                LoopFrame(FrameIndex, 3, FrameInterval, totalDuration);

                                            }
                                            break;
                                        case Monster.SnowWolfKing:
                                            break;
                                    }
                                    break;
                                case 2:
                                    break;
                                case 3:
                                    {
                                        switch (BaseImage)
                                        {
                                            case Monster.WingedTigerLord:
                                                break;
                                            case Monster.DarkWraith:
                                                break;
                                            case Monster.HornedSorceror:
                                                {
                                                    int loops = CurrentActionLevel;
                                                    int duration = 5 * FrameInterval;
                                                    int totalDuration = loops * duration;


                                                    LoopFrame(FrameIndex, 1, FrameInterval, totalDuration);
                                                }
                                                break;
                                        }
                                    }
                                    break;
                                case 4:
                                    break;
                                case 5:
                                    break;
                                case 6:
                                    break;
                                case 10:
                                    break;
                            }

                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Attack4:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {

                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            switch (FrameIndex)
                            {
                                case 1:
                                    switch (BaseImage)
                                    {
                                        case Monster.HornedCommander:
                                            {
                                                //Rockfall
                                                int loops = CurrentActionLevel;
                                                int duration = 5 * FrameInterval;
                                                int totalDuration = loops * duration;


                                                LoopFrame(FrameIndex, 3, FrameInterval, totalDuration);
                                            }
                                            break;
                                    }
                                    break;
                                case 3:
                                    break;
                                case 5:
                                    break;
                            }

                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Attack5:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            switch (FrameIndex)
                            {
                                case 4:
                                    {
                                        switch (BaseImage)
                                        {
                                            case Monster.HornedCommander:
                                                LoopFrame(FrameIndex, 2, FrameInterval, CurrentActionLevel * 1000);
                                                break;
                                        }
                                        break;
                                    }
                            }

                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.AttackRange1:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.AttackRange2:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.AttackRange3:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Struck:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;

                case MirAction.Die:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            ActionFeed.Clear();
                            ActionFeed.Add(new QueuedAction { Action = MirAction.Dead, Direction = Direction, Location = CurrentLocation });
                            PrintTool.Log($"DBG:DIE-COMPLETE id={ObjectID} Dead={Dead}");
                            SetAction();
                        }
                        else
                        {

                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Revive:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            ActionFeed.Clear();
                            ActionFeed.Add(new QueuedAction { Action = MirAction.Standing, Direction = Direction, Location = CurrentLocation });
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }
                    break;
                case MirAction.Skeleton:
                case MirAction.Dead:
                    break;

            }

            if ((CurrentAction == MirAction.Standing || CurrentAction == MirAction.SitDown) && NextAction != null)
                SetAction();
            else if ((CurrentAction == MirAction.Dead || CurrentAction == MirAction.Skeleton) && NextAction != null &&
                     (NextAction.Action == MirAction.Die || NextAction.Action == MirAction.Dead ||
                      NextAction.Action == MirAction.Skeleton || NextAction.Action == MirAction.Revive))
                SetAction();
        }

        public int UpdateFrame()
        {
            if (Frame == null) return 0;

            if (FrameLoop != null)
            {
                if (FrameLoop.CurrentCount > FrameLoop.Loops)
                {
                    FrameLoop = null;
                }
                else if (FrameIndex >= FrameLoop.End)
                {
                    FrameIndex = FrameLoop.Start - 1;
                    FrameLoop.CurrentCount++;
                }
            }

            if (Frame.Reverse) return Math.Abs(--FrameIndex);

            return ++FrameIndex;
        }

        // 怪物一律静音：攻击、被攻击、死亡、走路、捡取都不出声。
        // 做法是直接删掉 MonsterObject 内所有发声调用及只用于发声的方法，而不是保留空方法。

        public override void Draw()
        {
            DrawBehindEffects(Settings.Effect);

            float oldOpacity = DXManager.Opacity;
            if (Hidden && !DXManager.Blending)
            {
                DXManager.SetOpacity(0.5F);
            }

            bool oldGrayScale = DXManager.GrayScale;
            Color drawColour = ApplyDrawColour();

            // 原始传奇 CDN 独立图集：model 号直接来自服务器 MonsterInfo.Image，
            // 动作/方向按 2config.modelInfo + DirectionType 映射。纯线上：origin 未就绪/缺失时不再回落 .Lib，直接不绘制。
            if (_originModel > 0)
            {
                int action = Mir2OriginObjectLibrary.MapAction(CurrentAction);
                int dir = Mir2OriginObjectLibrary.GetDir(Mir2OriginObjectLibrary.DefaultTotalDir, (int)Direction);
                // 原始传奇 5 方向精灵：逻辑方向 5/6/7（左下/左/左上）复用右侧真帧 3/2/1，绘制时需水平翻转。
                // 缺翻转会让"向左走"显示成"向右的姿势"，左右移动本就是侧面帧，表现为"横着走且朝向反"。
                bool mirror = (int)Direction >= 5;
                KFramework.MonoGame.SpriteEffects fx = mirror ? KFramework.MonoGame.SpriteEffects.FlipHorizontally : KFramework.MonoGame.SpriteEffects.None;

                // 画面层兜底：只要 Dead 且死亡动画已播完，一律按 action=10 时间线末帧绘制。
                // 状态机若被任何路径改回 Standing/Appear，MapAction 会落到待机图集(action=1)，
                // 尸体就会"站起来"并卡住；这里不信任 CurrentAction，直接锁死死亡图集与末帧。
                if (Dead && CurrentAction != MirAction.Die)
                {
                    action = Mir2OriginObjectLibrary.ActionDie;
                    if (Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _originModel,
                            action, dir, out int corpseFrames) && corpseFrames > 0)
                        FrameIndex = corpseFrames - 1;
                }

                // 自定义阴影（Custom 档）：怪物半透明贴地阴影，在身体层之前画；尸体不画。
                if (OriginShadowRemover.ShouldDrawCustom && !Dead)
                {
                    Mir2OriginObjectLibrary.DrawCustomShadow(
                        Mir2ObjectKind.Monster, _originModel, action, dir, FrameIndex,
                        DrawLocation.X, DrawLocation.Y, effects: fx);
                }

                // 鸡（model 4160）的独立椭圆阴影不在这里画：由 MapControl.DrawObjects 在所有实体之前
                // 按同纹理集中绘制一遍（逐只穿插画会与身体纹理交替，每只鸡都多一次切段）。

                if (Mir2OriginObjectLibrary.DrawAnchored(Mir2ObjectKind.Monster, _originModel, action, dir,
                                                         FrameIndex, DrawLocation.X, DrawLocation.Y, drawColour, fx))
                {
                    if (Mir2OriginObjectLibrary.TryGetDrawRect(Mir2ObjectKind.Monster, _originModel, action, dir, FrameIndex,
                            DrawLocation.X, DrawLocation.Y, out var mrect, mirror: (int)Direction >= 5))
                    {
                        DisplayRectangle = new Rectangle(mrect.X, mrect.Y, mrect.Width, mrect.Height);
                        DrawRectangleMarker(DisplayRectangle);
                    }

                    DrawLocationMarker(DrawLocation);
                    DXManager.SetGrayscale(oldGrayScale);
                    DXManager.SetOpacity(oldOpacity);
                    return;
                }
            }

            DXManager.SetGrayscale(oldGrayScale);
            DXManager.SetOpacity(oldOpacity);
        }


        public override bool MouseOver(Point p)
        {
            if (_originModel > 0)
            {
                // origin CDN 模型：用与 Draw 完全相同的参数（同 action / 同方向 / 同帧 / 同镜像，含死亡锁定）
                // 算实际绘制矩形做精确命中（与 Draw 用同一套参数）。
                int action = Mir2OriginObjectLibrary.MapAction(CurrentAction);
                int dir = Mir2OriginObjectLibrary.GetDir(Mir2OriginObjectLibrary.DefaultTotalDir, (int)Direction);
                int fi = FrameIndex;
                if (Dead && CurrentAction != MirAction.Die)
                {
                    action = Mir2OriginObjectLibrary.ActionDie;
                    if (Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _originModel, action, dir, out int corpseFrames) && corpseFrames > 0)
                        fi = corpseFrames - 1;
                }
                if (Mir2OriginObjectLibrary.TryGetDrawRect(Mir2ObjectKind.Monster, _originModel, action, dir, fi,
                                                          DrawLocation.X, DrawLocation.Y, out KFramework.MonoGame.Rectangle krect, 1f,
                                                          mirror: (int)Direction >= 5))
                    return krect.Contains(p.X, p.Y);
                return MapControl.MapLocation == CurrentLocation; // 精灵未就绪时回落格子命中
            }
            return MapControl.MapLocation == CurrentLocation;
        }

        public override void DrawBehindEffects(bool effectsEnabled)
        {
            for (int i = 0; i < Effects.Count; i++)
            {
                if (!Effects[i].DrawBehind) continue;
                Effects[i].Draw();
            }
        }

        public override void DrawEffects(bool effectsEnabled)
        {
            if (!effectsEnabled) return;

            for (int i = 0; i < Effects.Count; i++)
            {
                if (Effects[i].DrawBehind) continue;
                Effects[i].Draw();
            }

            switch (BaseImage)
            {
                case Monster.Scarecrow:
                    switch (CurrentAction)
                    {
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.CaveMaggot:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.Skeleton:
                case Monster.BoneFighter:
                case Monster.AxeSkeleton:
                case Monster.BoneWarrior:
                case Monster.BoneElite:
                case Monster.BoneWhoo:
                    switch (CurrentAction)
                    {
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.WoomaTaurus:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.Dung:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.WedgeMoth:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.RedThunderZuma:
                case Monster.FrozenRedZuma:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                        case MirAction.Pushed:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.AttackRange1:
                            break;
                    }
                    break;
                case Monster.KingHog:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.DarkDevil:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.BoneLord:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                        case MirAction.Pushed:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.HolyDeva:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                        case MirAction.Pushed:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.Appear:
                            break;
                    }
                    break;
                case Monster.YinDevilNode:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                    }
                    break;
                case Monster.YangDevilNode:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                    }
                    break;
                case Monster.OmaKing:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.BlackFoxman:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;

                case Monster.ManectricKing:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.Struck:
                            break;
                    }
                    break;
                case Monster.ManectricStaff:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.ManectricBlest:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                        case MirAction.Attack3:
                            break;
                    }
                    break;
                case Monster.KingGuard:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.Pushed:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.AttackRange2:
                            break;
                    }
                    break;
                case Monster.Jar2:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.SeedingsGeneral:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.Dead:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.AttackRange2:
                            break;
                    }
                    break;

                case Monster.HellSlasher:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;

                case Monster.HellPirate:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;

                case Monster.HellCannibal:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;

                case Monster.HellKeeper:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.Manticore:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.GuardianRock:
                    switch (CurrentAction)
                    {
                        case MirAction.AttackRange1:
                            break;
                    }
                    break;
                case Monster.ThunderElement:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                        case MirAction.Pushed:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.CloudElement:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                        case MirAction.Pushed:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.GreatFoxSpirit:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Attack1:
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.TaoistGuard:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.CyanoGhast: //mob glow effect
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                        case MirAction.Revive:
                            break;
                    }
                    break;
                case Monster.MutatedManworm:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.CrazyManworm:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;

                case Monster.Behemoth:
                    switch (CurrentAction)
                    {
                        case MirAction.Walking:
                        case MirAction.Struck:
                            break;
                        case MirAction.Standing:
                        case MirAction.Revive:
                            break;
                        case MirAction.Attack2:
                        case MirAction.Attack3:
                        case MirAction.AttackRange1:
                        case MirAction.AttackRange2:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Die:
                            break;
                    }

                    break;

                case Monster.DarkDevourer:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                        case MirAction.Revive:
                            break;
                    }
                    break;

                case Monster.DreamDevourer:
                    switch (CurrentAction)
                    {
                        case MirAction.AttackRange1:
                            break;
                    }
                    break;

                case Monster.TurtleKing:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                        case MirAction.Revive:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.AttackRange2:
                            break;
                        case MirAction.AttackRange3:
                            break;
                    }
                    break;

                case Monster.WingedTigerLord:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.StoningStatue:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.FlameSpear:
                case Monster.FlameMage:
                case Monster.FlameScythe:
                case Monster.FlameAssassin:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.AttackRange1:
                            break;
                    }
                    break;
                case Monster.FlameQueen:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.AttackRange1:
                            break;
                    }
                    break;
                case Monster.HellKnight1:
                case Monster.HellKnight2:
                case Monster.HellKnight3:
                case Monster.HellKnight4:
                    switch (CurrentAction)
                    {
                        case MirAction.Appear:
                            break;
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.HellLord:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                        case MirAction.Attack1:
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.Dead:
                            break;
                    }
                    break;
                case Monster.WaterGuard:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.HardenRhino:
                    switch (CurrentAction)
                    {
                        case MirAction.Running:
                            break;
                    }
                    break;
                case Monster.AncientBringer:
                    switch (CurrentAction)
                    {
                        case MirAction.AttackRange1:
                            break; //on mob
                        case MirAction.AttackRange2:
                            break; //on mob
                    }
                    break;
                case Monster.BurningZombie:
                    switch (CurrentAction)
                    {
                        case MirAction.AttackRange1:
                            break;
                    }
                    break;
                case Monster.MudZombie:
                    switch (CurrentAction)
                    {
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.BlackHammerCat:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.StrayCat:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack3:
                            break;
                    }
                    break;
                case Monster.CatShaman:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.AttackRange2:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.TucsonGeneral:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.RhinoWarrior:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack1:
                            break;
                    }
                    break;
                case Monster.TreeGuardian:
                    switch (CurrentAction)
                    {
                        case MirAction.Attack2:
                            break;
                    }
                    break;
                case Monster.OmaWitchDoctor:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.AttackRange2:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.PlagueCrab:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.ClawBeast:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.DarkCaptain:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.AttackRange2:
                            break;
                        case MirAction.Attack3:
                            break;
                        case MirAction.AttackRange3:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.FrozenGolem:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.IcePhantom:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.AttackRange2:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;

                case Monster.HornedMage:
                    {
                        switch (CurrentAction)
                        {
                            case MirAction.Standing:
                                break;
                            case MirAction.Walking:
                                break;
                            case MirAction.Attack1:
                                break;
                            case MirAction.AttackRange1:
                                break;
                            case MirAction.AttackRange2:
                                break;
                            case MirAction.Struck:
                                break;
                            case MirAction.Die:
                                break;
                        }
                    }
                    break;
                case Monster.Kirin:
                    {
                        switch (CurrentAction)
                        {
                            case MirAction.Standing:
                                break;
                            case MirAction.Walking:
                                break;
                            case MirAction.Attack1:
                                break;
                            case MirAction.Attack2:
                                break;
                            case MirAction.Attack3:
                                break;
                            case MirAction.Struck:
                                break;
                            case MirAction.Die:
                                break;
                        }
                    }
                    break;
                case Monster.DarkWraith:
                    {
                        switch (CurrentAction)
                        {
                            case MirAction.Standing:
                                break;
                            case MirAction.Walking:
                                break;
                            case MirAction.Attack1:
                                break;
                            case MirAction.Attack2:
                                break;
                            case MirAction.Attack3:
                                break;
                            case MirAction.Struck:
                                break;
                            case MirAction.Die:
                                break;
                        }
                        break;
                    }
                case Monster.DarkSpirit:
                    {
                        switch (CurrentAction)
                        {
                            case MirAction.Standing:
                                break;
                            case MirAction.Walking:
                                break;
                            case MirAction.AttackRange1:
                                break;
                            case MirAction.Struck:
                                break;
                            case MirAction.Die:
                                break;
                        }
                        break;
                    }
                case Monster.LightningBead:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.Appear:
                            break;
                    }
                    break;
                case Monster.HealingBead:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.Appear:
                            break;
                    }
                    break;
                case Monster.PowerUpBead:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                        case MirAction.Appear:
                            break;
                    }
                    break;
                case Monster.DarkOmaKing:
                    switch (CurrentAction)
                    {
                        case MirAction.Standing:
                            break;
                        case MirAction.Walking:
                            break;
                        case MirAction.Attack1:
                            break;
                        case MirAction.Attack2:
                            break;
                        case MirAction.Attack3:
                            break;
                        case MirAction.Attack4:
                            break;
                        case MirAction.AttackRange1:
                            break;
                        case MirAction.Struck:
                            break;
                        case MirAction.Die:
                            break;
                    }
                    break;
                case Monster.HornedWarrior:
                    {
                        switch (CurrentAction)
                        {
                            case MirAction.Standing:
                                break;
                            case MirAction.Walking:
                                break;
                            case MirAction.Attack1:
                                break;
                            case MirAction.Attack2:
                                break;
                            case MirAction.Attack3:
                                break;
                            case MirAction.Struck:
                                break;
                            case MirAction.Die:
                                break;
                        }
                        break;
                    }
                case Monster.FloatingRock:
                    {
                        switch (CurrentAction)
                        {
                            case MirAction.AttackRange1:
                                break;
                        }
                        break;
                    }
                case Monster.FrostTiger:
                    {
                        if (Effect == 1)
                            switch (CurrentAction)
                            {
                                case MirAction.Standing:
                                    break;
                                case MirAction.Walking:
                                    break;
                                case MirAction.Attack1:
                                    break;
                                case MirAction.Struck:
                                    break;
                                case MirAction.Die:
                                    break;
                                case MirAction.AttackRange1:
                                    break;
                                case MirAction.SitDown:
                                    break;
                            }
                        break;
                    }
                case Monster.WaterDragon:
                    {
                        switch (CurrentAction)
                        {
                            case MirAction.Show:
                                break;
                            case MirAction.Standing:
                                break;
                            case MirAction.AttackRange1:
                                break;
                            case MirAction.Attack1:
                                break;
                            case MirAction.Struck:
                                break;
                            case MirAction.Die:
                                break;
                            case MirAction.Hide:
                                break;
                        }
                        break;
                    }

            } //END OF DRAW EFFECTS
        }

        public override void DrawName()
        {
            // 名字与血条/血量数值必须同进同退：判定条件直接复用 ShouldDrawHealth()（常驻怪、交战中、
            // 选中/悬停/施法目标、宠物/组队成员），三者永远同时出现、同时消失。
            if (!ShouldDrawHealth()) return;

            if (!Name.Contains("_"))
            {
                base.DrawName();
                return;
            }

            string[] splitName = Name.Split('_');

            //IntelligentCreature
            int yOffset = 0;
            switch (BaseImage)
            {
                case Monster.Chick:
                    yOffset = -10;
                    break;
                case Monster.BabyPig:
                case Monster.Kitten:
                case Monster.BabySkeleton:
                case Monster.Baekdon:
                case Monster.Wimaen:
                case Monster.BlackKitten:
                case Monster.BabyDragon:
                case Monster.OlympicFlame:
                case Monster.BabySnowMan:
                case Monster.Frog:
                case Monster.BabyMonkey:
                case Monster.AngryBird:
                case Monster.Foxey:
                case Monster.MedicalRat:
                    yOffset = -20;
                    break;
            }

            // 名字中心 = 脚底 - NameYOffset（身体中段），多行以中心为基准上下排开；yOffset 供小体型怪微调。
            int nameCenterY = DrawLocation.Y - NameYOffset + (Dead ? 35 : 0);

            for (int s = 0; s < splitName.Count(); s++)
            {
                CreateMonsterLabel(splitName[s], s);

                //TempLabel.Text = splitName[s];//When CreateLabel() is called, the name is already determined, so there's no need to assign it every time in DrawName.
                TempLabel.Location = new Point(DrawLocation.X - TempLabel.Size.Width / 2, nameCenterY - TempLabel.Size.Height / 2 - (((splitName.Count() - 1) * 10) / 2) + (s * 12) + yOffset);
                TempLabel.Draw();
            }
        }

        public void CreateMonsterLabel(string word, int wordOrder)
        {
            TempLabel = null;

            for (int i = 0; i < LabelList.Count; i++)
            {
                if (LabelList[i].Text != word) continue;
                TempLabel = LabelList[i];
                break;
            }

            if (TempLabel != null && !TempLabel.IsDisposed && NameColour == OldNameColor) return;

            OldNameColor = NameColour;

            TempLabel = new MirLabel
            {
                AutoSize = true,
                BackColour = CommonColor.Transparent,
                ForeColour = NameColour,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                Text = word,
            };

            TempLabel.Disposing += (o, e) => LabelList.Remove(TempLabel);
            LabelList.Add(TempLabel);
        }

    }
}


