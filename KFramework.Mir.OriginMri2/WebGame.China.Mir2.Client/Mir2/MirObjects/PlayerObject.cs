using Client.MirGraphics;
using Client.MirScenes;
using Client.MirScenes.Dialogs;
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;
namespace Client.MirObjects
{
    public partial class PlayerObject : MapObject
    {
        public override ObjectType Race
        {
            get { return ObjectType.Player; }
        }

        public override bool Blocking
        {
            get { return !Dead; }
        }

        public MirGender Gender;
        public MirClass Class;
        public byte Hair;
        public ushort Level;

        protected int _originModel;

        /// <summary>统一动画口径的模型来源（基类 ActionFrameCount / ApplyAtlasFrameInterval 使用）。</summary>
        protected override int AnimOriginModel => _originModel;

        private long _originCastTime;
        private Spell _originCastSpell;

        // 野蛮冲撞整段格数：服务端一次回终点包，客户端用它在一次 action4 动画内从起点插值到终点。
        public int DashSteps;
        // 起手施法时的真实起点（服务端终点包到达前，CurrentLocation 可能已被心跳同步到终点）。
        public Point DashStartLocation;

        // 各层【页游 id】（服务端在 ObjectPlayer 下发）。0 = 走裸身/不绘制回退。
        // 身体/武器来自 cm.item[col17]；装扮类(装扮/幻武/足迹/称号/徽记/法阵/旋光)来自 cm.title[id].model。
        protected int _pgArmour, _pgWeapon, _pgWing, _pgMount;
        private int _pgZhuangBan, _pgHuanWu, _pgFoot, _pgTitle, _pgHuiJi, _pgZhenfa, _pgXuanGuang;
        // 页游装饰装备层（cm.item[type] 角色精灵）：斗笠/面纱/玉佩/勋章/护盾/护肩/披风/疗伤石。
        protected int _pgDouLi, _pgMianSha, _pgYuPei, _pgXunZhang, _pgHuDun, _pgHuJian, _pgPiFeng, _pgLiaoShang;
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte> _loggedBodyFallback = new();
        public int Armour, Weapon, WeaponEffect;

        public FrameSet Frames;
        public Frame WingFrame;
        public int SlowFrameIndex;
        public byte SkipFrameUpdate = 0;

        public bool HasClassWeapon
        {
            get
            {
                switch (Weapon / Globals.ClassWeaponCount)
                {
                    default:
                        return Class == MirClass.Wizard || Class == MirClass.Warrior || Class == MirClass.Taoist;
                    case 1:
                        return Class == MirClass.Assassin;
                    case 2:
                        return Class == MirClass.Archer;
                }
            }
        }

        public bool HasFishingRod
        {
            get
            {
                return Globals.FishingRodShapes.Contains(Weapon);
            }
        }

        public Spell Spell;
        public byte SpellLevel;
        public bool Cast;
        public uint TargetID;
        public List<uint> SecondaryTargetIDs;
        public Point TargetPoint;

        public bool MagicShield;
        public OriginEffect ShieldEffect;

        public bool ElementalBarrier;

        public byte WingEffect;
        private short StanceDelay = 2500;

        //ArcherSpells - Elemental system
        public bool ElementalBuff;
        public bool Concentrating;
        public bool ConcentrateInterrupted;
        public bool HasElements;
        public bool ElementCasted;
        public int ElementEffect;//hold orb count for player(object) load
        public int ElementsLevel;
        public int ElementOrbMax;
        //Elemental system END

        public SpellEffect CurrentEffect;

        public bool RidingMount, Sprint, FastRun, Fishing, FoundFish;
        public long StanceTime, MountTime, FishingTime;
        public long BlizzardStopTime, ReincarnationStopTime, SlashingBurstTime;

        public short MountType = -1, TransformType = -1;

        public string GuildName;
        public string GuildRankName;

        // 头顶称号/阵法名字（占位字段：服务端当前只下发 OriginTitleID/OriginZhenfaID 外观 ID，没有名字文本；
        // 后续接入时按 ID 查配置填入即可，本轮 DrawName 只画行会名+玩家名，不显示这两个）
        public string ChengHaoName;
        public string ZhenfaName;

        public Point FishingPoint;

        public LevelEffects LevelEffects;

        public PlayerObject() { }
        public PlayerObject(uint objectID) : base(objectID)
        {
            Frames = FrameSet.Player;
        }

        public void Load(global::Web_Mir2.Shared.Protocol.sc_ObjectPlayer info)
        {
            Name = info.Name;
            NameColour = KFramework.MonoGame.Color.FromArgb(info.NameColour);
            GuildName = info.GuildName;
            GuildRankName = info.GuildRankName;
            Class = (MirClass)(info.Class);
            Gender = (MirGender)(info.Gender);
            _pgArmour = info.OriginArmourID;
            _pgWeapon = info.OriginWeaponID;
            _pgWing = info.OriginWingID;
            _pgMount = info.OriginMountID;
            _pgZhuangBan = info.OriginZhuangBanID;
            _pgHuanWu = info.OriginHuanWuID;
            _pgFoot = info.OriginFootID;
            _pgTitle = info.OriginTitleID;
            _pgHuiJi = info.OriginHuiJiID;
            _pgZhenfa = info.OriginZhenfaID;
            _pgXuanGuang = info.OriginXuanGuangID;
            _pgDouLi = info.OriginDouLiID;
            _pgMianSha = info.OriginMianShaID;
            _pgYuPei = info.OriginYuPeiID;
            _pgXunZhang = info.OriginXunZhangID;
            _pgHuDun = info.OriginHuDunID;
            _pgHuJian = info.OriginHuJianID;
            _pgPiFeng = info.OriginPiFengID;
            _pgLiaoShang = info.OriginLiaoShangID;
            _originModel = PlayerBodyModelResolved();
            Level = (ushort)(info.Level);

            CurrentLocation = (info.Location).ToDrawingPoint();
            MapLocation = (info.Location).ToDrawingPoint();
            GameScene.Scene.MapControl.AddObject(this);

            Direction = (MirDirection)(info.Direction);
            Hair = (byte)(info.Hair);

            Weapon = info.Weapon;
			WeaponEffect = info.WeaponEffect;
			Armour = info.Armour;
            Light = info.Light;

            Poison = (PoisonType)(info.Poison);

            Dead = info.Dead;
            Hidden = info.Hidden;

            WingEffect = (byte)(info.WingEffect);
            CurrentEffect = (SpellEffect)(info.Effect);

            MountType = (short)(info.MountType);
            RidingMount = info.RidingMount;

            Fishing = info.Fishing;

            TransformType = (short)(info.TransformType);

            if (Dead) ActionFeed.Add(new QueuedAction { Action = MirAction.Dead, Direction = Direction, Location = CurrentLocation });

            ElementEffect = (int)info.ElementOrbEffect;
            ElementsLevel = (int)info.ElementOrbLvl;
            ElementOrbMax = (int)info.ElementOrbMax;

            Buffs = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(info.Buffs, e => (BuffType)e));

            LevelEffects = (LevelEffects)(info.LevelEffects);

            ProcessBuffs();

            SetAction();

            SetEffects();
        }
        public void Update(global::Web_Mir2.Shared.Protocol.sc_PlayerUpdate info)
        {
            Weapon = info.Weapon;
			WeaponEffect = info.WeaponEffect;
			Armour = info.Armour;
            Light = info.Light;
            WingEffect = (byte)(info.WingEffect);

            SetEffects();
        }

        public override bool ShouldDrawHealth()
        {
            if (GroupDialog.GroupList.Contains(Name) || this == User)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        public void ProcessBuffs()
        {
            for (int i = 0; i < Buffs.Count; i++)
            {
                AddBuffEffect(Buffs[i]);
            }
        }

        public void MountUpdate(global::Web_Mir2.Shared.Protocol.sc_MountUpdate info)
        {
            MountType = (short)(info.MountType);
            RidingMount = info.RidingMount;

            QueuedAction action = new QueuedAction { Action = MirAction.Standing, Direction = Direction, Location = CurrentLocation };
            ActionFeed.Insert(0, action);

            MountTime = CMain.Time;

            if (MountType < 0)
                GameScene.Scene.MountDialog.Hide();

            SetEffects();

            PlayMountSound();
        }

        public void FishingUpdate(global::Web_Mir2.Shared.Protocol.sc_FishingUpdate p)
        {
            if (Fishing != p.Fishing)
            {
                MirDirection dir = Functions.DirectionFromPoint(CurrentLocation, (p.FishingPoint).ToDrawingPoint());

                if (p.Fishing)
                {        
                    QueuedAction action = new QueuedAction { Action = MirAction.FishingCast, Direction = dir, Location = CurrentLocation };
                    ActionFeed.Add(action);
                }
                else
                {
                    QueuedAction action = new QueuedAction { Action = MirAction.FishingReel, Direction = dir, Location = CurrentLocation };
                    ActionFeed.Add(action);
                }

                Fishing = p.Fishing;
            }

            if (!HasFishingRod)
            {
                GameScene.Scene.FishingDialog.Hide();
            }          

            FishingPoint = (p.FishingPoint).ToDrawingPoint();
            FoundFish = p.FoundFish;
        }

        /// <summary>
        /// 魔法盾持续特效（efftype=1 的 buff 链路）：原版 addBuff 用 cm.bufferEffects[buff.buffeffect]
        /// 挂 addEntityEffect(...,-1) 无限循环，buff 移除时销毁。
        /// 与 efftype=0 的施法链路是两条独立链路：
        ///   skillEffects[1212101/1212105] 的 type=1 effect=622/772 是施法瞬间的一次性闪光；
        ///   bufferEffects[1212101/1212105] 的 type=1 effect=623/773 才是盾持续期间的循环特效。
        /// 持续盾 effect：Lv1~4=623(model12013) / Lv5~8=773(model12068)。
        /// </summary>
        public static OriginEffect CreateMagicShieldEffect(MapObject owner)
        {
            int level = 0;
            if (owner is UserObject user)
            {
                for (int i = 0; i < user.Magics.Count; i++)
                {
                    if (user.Magics[i].Spell != Spell.魔法盾) continue;
                    level = user.Magics[i].Level;
                    break;
                }
            }

            // buff 表按 icon=12121 + name 末尾等级查到 buffeffect（1212101/1212105），再取其 bufferEffects。
            if (!ExcelTableMgr.TryGetBuffEffectBySkillIconAndLevel(12121, level, out int buffeffect)
                || !ExcelTableMgr.TryGetBufferEffects(buffeffect, out var steps))
            {
                throw new System.InvalidOperationException($"[魔法盾] 技能等级 {level} 没有配置 bufferEffects，无法创建持续护盾特效");
            }

            // bufferEffects.delaytime 是相对【施法时刻】的延迟，不是 buff 到达时刻。
            // 服务端加 buff 本身已经延迟 500ms（HumanObject 500ms 后广播 MagicShieldUp），
            // 这里再叠加 delaytime 就变成 1~2 秒才播盾。buff 到达即立即挂循环盾特效。
            var step = steps[0];
            return new OriginEffect(step.effect, owner) { Repeat = true };
        }

        public virtual void SetEffects()
        {
            if (RidingMount) return;

            if (CurrentEffect == SpellEffect.MagicShieldUp)
            {
                // 与 JS hasEff 一致：已有盾特效就不重复挂。
                if (ShieldEffect != null)
                {
                    MagicShield = true;
                }
                else
                {
                    MagicShield = true;
                    Effects.Add(ShieldEffect = CreateMagicShieldEffect(this));
                }
            }
        }

        /// <summary>野蛮冲撞当前帧相对起点的像素位移（正向=角色前进方向）。</summary>
        private bool TryGetDashPixelOffset(out Point offset)
        {
            offset = Point.Zero;
            if (CurrentAction != MirAction.DashL && CurrentAction != MirAction.DashR)
            {
                return false;
            }

            Point dashStart = DashStartLocation;
            if ((dashStart.X == 0 && dashStart.Y == 0) || dashStart == CurrentLocation)
            {
                dashStart = Functions.PointMove(CurrentLocation, Direction, -DashSteps);
            }

            float progress = (FrameIndex + 1f) / Math.Max(1, Frame == null ? 1 : Frame.Count);
            if (progress > 1f)
            {
                progress = 1f;
            }

            offset = new Point(
                (int)((CurrentLocation.X - dashStart.X) * MapControl.CellWidth * progress),
                (int)((CurrentLocation.Y - dashStart.Y) * MapControl.CellHeight * progress));
            return true;
        }

        public override void Process()
        {
            if (this == User)
            {
                if (CMain.Time - GameScene.LastRunTime > 899)
                    GameScene.CanRun = false;
            }

            SkipFrames = this != User && ActionFeed.Count > 0;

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
                case MirAction.MountWalking:
                case MirAction.MountRunning:
                case MirAction.Pushed:
                case MirAction.DashL:
                case MirAction.DashR:
                case MirAction.Sneek:
                case MirAction.Jump:
                case MirAction.DashAttack:
                    if (Frame == null)
                    {
                        OffSetMove = Point.Zero;
                        Movement = CurrentLocation;
                        break;
                    }

                    var i = 0;
                    if (CurrentAction == MirAction.MountRunning) i = 3;
                    else if (CurrentAction == MirAction.Running) 
                        i = (Sprint && !Sneaking ? 3 : 2);
                    else i = 1;

                    if (CurrentAction == MirAction.Jump) i = -JumpDistance;
                    if (CurrentAction == MirAction.DashAttack) i = JumpDistance;

                    // 野蛮冲撞：一次动画走完整段，Movement 回退 DashSteps 格到冲撞起点。
                    if (CurrentAction == MirAction.DashL || CurrentAction == MirAction.DashR)
                    {
                        i = DashSteps;
                    }

                    Movement = Functions.PointMove(CurrentLocation, Direction, CurrentAction == MirAction.Pushed ? 0 : -i);

                    int count = Frame.Count;
                    int index = FrameIndex;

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
                    if ((CurrentAction == MirAction.DashL || CurrentAction == MirAction.DashR)
                        && TryGetDashPixelOffset(out Point dashOffset))
                    {
                        // 玩家本体保持屏幕中心，地图/其它实体按相反方向滚动，跟普通走路一致。
                        OffSetMove = new Point(-dashOffset.X, -dashOffset.Y);
                    }
                    break;
                default:
                    OffSetMove = Point.Zero;
                    Movement = CurrentLocation;
                    break;
            }



            DrawY = Movement.Y > CurrentLocation.Y ? Movement.Y : CurrentLocation.Y;

            DrawLocation = new Point((Movement.X - User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth, (Movement.Y - User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);
            DrawLocation.Offset(GlobalDisplayLocationOffset);

            if (this != User)
            {
                DrawLocation.Offset(User.OffSetMove);
                DrawLocation.Offset(-OffSetMove.X, -OffSetMove.Y);
            }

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

    }


    public class QueuedAction
    {
        public MirAction Action;
        public Point Location;
        public MirDirection Direction;
        public List<object> Params;
    }

}