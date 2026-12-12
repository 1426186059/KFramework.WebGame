using Client.MirGraphics;
using Client.MirScenes;
using KFramework.MonoGame;
using WebGame.Mir2.MonoGame.Client;   // CMain

namespace Client.MirObjects
{
    /// <summary>
    /// 原始传奇数据驱动特效：服务端只下发技能 id，客户端按 5config.skillEffects（经 2config.skills_condition
    /// 的 effLevelID）查 effect，再用 ExcelTableMgr.TryGetEffect（5config.effect）取 CDN 模型帧，
    /// 经 Mir2OriginObjectLibrary 渲染。继承 Effect 以复用 MapControl 的 Process/Draw 生命周期，不依赖已废弃的 .Lib 图集。
    /// </summary>
    public sealed class OriginEffect : Effect
    {
        /// <summary>调试开关：在特效锚点画一个青色十字，用于核对子弹终点/命中特效落点是否重合。</summary>
        public static bool DebugDrawAnchor = false;

        /// <summary>调试开关：输出每个 OriginEffect 的 effect/model/资源就绪状态，用于排查"特效看不到"。</summary>
        public static bool DebugLogSpawn = false;

        private int _model;
        private int _action;
        private int _direction;   // 逻辑朝向（front 前移、镜像判断用）
        private int _loadDir;     // 该模型 modelInfo.totaldir 映射后的取图方向（5 向模型 5/6/7 → 3/2/1）
        private int _drawDir;     // 实际优先绘制的真帧方向（5 向模型左半边绘制时 = 8 - _loadDir）
        private bool _flip;       // 5 向模型左半边：真帧已就绪时用 8-loadDir 真帧，未就绪才按 loadDir 镜像翻转
        private int _intval;
        private int _startFrame;  // 从图集第几帧开始播（战士随攻击刀光跳过起手共用的碎块帧，见 SlashStartFrame）
        private bool _addBlend;
        private int _xOffset;     // skillEffects.x：相对目标/施法者的屏幕 X 像素偏移
        private int _yOffset;     // 向上为正；skillEffects.y(向下为正)取反，或子弹终点补偿
        private float _scale;     // 原始传奇 action show/100 缩放；<=0 表示不缩放
        private int _frontSteps;  // skillEffects.front：>0 时把特效锚点沿施法方向前移的格数

        /// <param name="direction">施法者逻辑方向（MirDirection 的 int）；-1 表示用 effect 配置的固定 dir（不跟随朝向）。</param>
        /// <param name="pos">skillEffects.pos：原始 JS addEffect 的 layer 参数（1→layer5 画在实体之上，否则→layer3 画在实体之下）。
        /// 用 Effect.DrawBehind 还原：pos=1 → DrawBehind=false，pos=0 → DrawBehind=true。</param>
        /// <param name="startFrame">起始帧：0 表示从图集第一帧播；战士随攻击刀光传 SlashStartFrame(effectId)。</param>
        public OriginEffect(int effectId, MapObject owner, long starttime = 0,
                            int xOffset = 0, int yOffset = 0, float scale = 1f,
                            int direction = -1, int front = 0, int pos = 1, int startFrame = 0)
            : base(0, 1, 0, owner, starttime)
        {
            InitEffect(effectId, scale, direction, front, pos, xOffset, yOffset, startFrame);
        }

        /// <summary>
        /// 地图场景特效（0config.stageeffect）：无 owner + 格坐标 source，无限循环，画在实体之下（layer3）。
        /// 原版 JS：SceneEffectManager.addEffect(eid, null, x*格宽, y*格高, 3, -1, ...)。
        /// </summary>
        public OriginEffect(int effectId, Point source, long starttime = 0, float scale = 1f,
                            int xOffset = 0, int yOffset = 0, int direction = -1)
            : base(0, 1, 0, source, starttime)
        {
            InitEffect(effectId, scale, direction, 0, 0, xOffset, yOffset, 0);   // pos=0 → DrawBehind=true（layer3）
            Repeat = true;      // 原版 loop=-1：永久循环
            RepeatUntil = 0;
        }

        /// <summary>
        /// 战士随攻击刀光的起始帧。
        /// 5config.effect 601(刺杀)/602(半月)/603(攻杀) 分别指向 model 11001/11002/11003，这三个图集
        /// 在全部方向上的第 0/1/2 帧像素完全相同（同一批起手小碎块/光条），第 3 帧起才是各自的刀光。
        /// 从第 0 帧照播时，画面上先出现一小团与刀光分离的碎块，看起来像"附带了一个其他特效"，
        /// 因此起手刀光从刀光首帧(第 3 帧)开始播。其余特效（含命中 type=1）仍从第 0 帧播。
        /// </summary>
        public static int SlashStartFrame(int effectId)
        {
            switch (effectId)
            {
                case 601:
                case 602:
                case 603:
                    return 3;
                default:
                    return 0;
            }
        }

        private void InitEffect(int effectId, float scale, int direction, int front, int pos, int xOffset, int yOffset, int startFrame)
        {
            _startFrame = startFrame > 0 ? startFrame : 0;
            // 原始 JS addEffect(..., layer, ...)：layer = 1==pos ? 5 : 3。
            // layer3 在实体之下（被遮挡），layer5 在实体之上。
            DrawBehind = pos != 1;
            _xOffset = xOffset;
            _yOffset = yOffset;
            _frontSteps = front > 0 ? front : 0;
            if (!ExcelTableMgr.TryGetEffect(effectId, out var effect))
            {
                _model = 0;
                return;
            }

            _model = effect.model;
            _action = effect.action > 0 ? effect.action : 1;
            // 原始 JS NormalEffect.start：totaldir<=1 用配置 dir，否则用传入的施法方向（无偏移/取反）。
            _direction = effect.totaldir <= 1 ? effect.dir : (direction >= 0 ? direction : effect.dir);
            // 逐帧毫秒只来自 2config.modelInfo[model][action].intval（JS AnimationLoader：
            // clip.interval = getModelConfig(model)[action].intval）；5config.effect.intval 在 JS 里
            // 没有任何播放用途（NormalEffect.init 根本不读它）。
            // 之前用 effect.intval 导致半月(602)/刺杀(601)/攻杀(603) 的 intval=15 被当成 15ms/帧，
            // 比原版 75ms/帧 快 5 倍，刀光一闪而过。modelInfo 查不到时才回落 effect.intval。
            //
            // 方向映射/帧数/帧间隔统一走 Mir2OriginObjectLibrary.TryGetAnimInfo（与玩家/怪物同一出口，
            // 见其注释）：刀光模型(11001/11002/11003/11006) 在 2config.modelInfo 里 totaldir=5。
            //
            // 原版 AnimationPlayerDataSet.getDataAndTurn(action, dir) 的真实规则（main10.25487.1.min.js）：
            //   ① 该方向图集已加载（_actions[action][dir] 存在）→ turn=1，直接用 CDN 上的真帧；
            //   ② 未加载 → totaldir==5 && dir>=5 时 turn=-1，取 EIGHT_MIRROR_DIRS[dir](5→3/6→2/7→1) 水平翻转；
            //   ③ totaldir==1 → dir 折叠到 NONE(4)；totaldir==2 同理镜像。
            // 即原版是「有真帧就用真帧，没加载过才临时镜像」，并不是「从不使用 5/6/7」。
            // 因此这里与玩家/怪物保持同一口径（DrawAnchored 默认真帧优先），玩家身体朝左时是 6 向真帧，
            // 刀光也用 6 向真帧，两者姿势一致；强制镜像反而会与身体差约 10°，表现为"刀光偏左/歪"。
            Mir2OriginObjectLibrary.TryGetAnimInfo(_model, _action, _direction,
                                                   out _, out int interval, out _loadDir, out _flip, fallbackTotalDir: 8);
            _intval = interval > 0 ? interval : (effect.intval > 0 ? effect.intval : 50);
            _addBlend = effect.blendmode == "add";
            _scale = scale > 0 ? scale : 1f;

            // 预取"真正要画的方向"：5 向模型左半边绘制时会改用 8-loadDir 的真帧，先把真帧请求掉，
            // 首帧就不会因为只请求了镜像方向而空白；镜像方向同时请求，作为真帧缺失时的后备。
            int drawDir = _flip ? 8 - _loadDir : _loadDir;
            _drawDir = drawDir;
            Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, _model, _action, drawDir,
                                            EResLoadPriority.Visible);
            if (_flip)
            {
                Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, _model, _action, _loadDir,
                                                EResLoadPriority.Visible);
            }

            // 起始帧特效：基类把 NextFrame 设成 Start，第一次 Process 立刻 ++ 会吃掉起始帧。
            // 这里把首次推进推迟一个帧间隔，保证起始帧（刀光首帧）完整显示 _intval 毫秒。
            if (_startFrame > 0)
            {
                NextFrame = Start + _intval;
            }
        }

        public override void Process()
        {
            if (_model <= 0) { Remove(); return; }
            if (CMain.Time < NextFrame) return;

            // 帧数按"实际绘制的图集"取（左半边优先真帧 _drawDir），真帧未就绪时回落镜像方向，
            // 否则会按镜像图集的帧数推进、而绘制用真帧，两边帧数不一致时会出现跳帧/卡帧。
            //
            // 帧数来自帧表 JSON（很小，通常几十毫秒就到），不再等 PNG 解码。
            // 连帧表都还没到时：一次性特效直接跳过（绝不挂起等待 —— 否则资源到位后会补播一次早已过期的特效，
            // 也不能拿假帧数推进，那会把技能特效的播放时长算错）；常驻循环特效则继续等资源。
            if ((!Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _model, _action, _drawDir, out int count) || count <= 0)
                && (!Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _model, _action, _loadDir, out count) || count <= 0))
            {
                if (!Repeat)
                {
                    Remove();
                    return;
                }

                NextFrame = CMain.Time + 100;   // 常驻特效：帧表尚未到达，稍后重试
                return;
            }

            CurrentFrame++;
            if (_startFrame + CurrentFrame >= count)
            {
                // 与基类 Effect.Process 一致：Repeat 也要受 RepeatUntil 时限约束，
                // 否则 buff 型循环特效（如狂雷紫电落雷 781）会永久挂在目标身上。
                if (Repeat && (RepeatUntil == 0 || CMain.Time < RepeatUntil))
                {
                    CurrentFrame = 0;
                }
                else
                {
                    Remove();
                    return;
                }
            }

            NextFrame = CMain.Time + _intval;
            GameScene.Scene.MapControl.TextureValid = false;
        }

        public override void Draw()
        {
            if (_model <= 0 || CMain.Time < Start) return;

            if (Owner != null)
            {
                DrawLocation = Owner.DrawLocation;
            }
            else
            {
                DrawLocation = new Point((Source.X - MapObject.User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth,
                                         (Source.Y - MapObject.User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);
                DrawLocation.Offset(DrawOffset);
                DrawLocation.Offset(MapObject.User.OffSetMove);
            }

            // 特效精灵是"虚拟大画布中的一帧"：必须用 model 的 standx/standy 枢轴 + 帧的 OffX/OffY
            // 来定位，这正是 DrawAnchored 做的事。之前用裁剪帧中心锚定是错的——丢了画布偏移和枢轴，
            // 导致雷电术起手/命中位置整体错乱，靠 yOffset 怎么补都不对。
            // 把 model 枢轴点对齐到 (目标脚底 + skillEffects 的 x/y 偏移 + 子弹终点补偿)，
            // 帧内容自然落在原始传奇 JS 中对应的位置（frame.y + h 恒定 = 脚底）。
            int screenX = DrawLocation.X + _xOffset;
            int screenY = DrawLocation.Y - _yOffset;

            // 战士刀光：front>0 时把锚点沿施法方向前移，避免被角色模型挡住（法师/道士 front 恒为 0）。
            if (_frontSteps > 0)
            {
                int stepX = 0, stepY = 0;
                switch (_direction)
                {
                    case 0: stepY = -1; break;
                    case 1: stepX = 1; stepY = -1; break;
                    case 2: stepX = 1; break;
                    case 3: stepX = 1; stepY = 1; break;
                    case 4: stepY = 1; break;
                    case 5: stepX = -1; stepY = 1; break;
                    case 6: stepX = -1; break;
                    case 7: stepX = -1; stepY = -1; break;
                }
                screenX += stepX * _frontSteps * MapControl.CellWidth;
                screenY += stepY * _frontSteps * MapControl.CellHeight;
            }
            // 起始帧偏移（战士随攻击刀光跳过起手碎块帧）；帧号越界时钳到最后一帧，避免画不出。
            int frame = _startFrame + CurrentFrame;
            if (_startFrame > 0
                && Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _model, _action, _drawDir, out int frameCount)
                && frameCount > 0 && frame >= frameCount)
            {
                frame = frameCount - 1;
            }

            Mir2OriginObjectLibrary.DrawAnchored(
                Mir2ObjectKind.Monster, _model, _action, _loadDir, frame,
                screenX, screenY, CommonColor.White,
                effects: _flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, scale: _scale,
                blend: _addBlend ? MirBlend.Additive : MirBlend.Normal);

            if (DebugDrawAnchor) DrawAnchorMark(screenX, screenY, new KFramework.MonoGame.Color(255, 60, 60));
        }

        /// <summary>调试：在锚点画一个 11x11 十字（红=命中特效锚点，青=子弹终点锚点）。</summary>
        internal static void DrawAnchorMark(int x, int y, KFramework.MonoGame.Color color)
        {
            var src = new KFramework.MonoGame.Rectangle(0, 0, 1, 1);
            DXManager.Draw(DXManager.WhitePixel, src,
                new RectangleF(x - 5, y, 11, 1), color);
            DXManager.Draw(DXManager.WhitePixel, src,
                new RectangleF(x, y - 5, 1, 11), color);
        }
    }

    /// <summary>
    /// 原始传奇升级特效：model 10038 / action 1 / dir 4（资源 model/10038/10038014.png，8 帧 × 100ms）。
    /// 枢轴/帧间隔取 2config.modelInfo[10038][1]（standx=112.5, standy=352.5, intval=100），
    /// 配置未就绪时回落到实测值；资源走 Mir2OriginObjectLibrary 的 CDN 图集链路，不依赖已废弃的 .Lib 图集。
    /// </summary>
    public sealed class OriginLevelUpEffect : Effect
    {
        private const int Model = 10038;
        private const int Action = 1;
        private const int Direction = 4;   // DirectionType.NONE；该模型 totaldir=1，固定此方向
        private const int FallbackIntval = 100;
        private const int FallbackStandX = 113;
        private const int FallbackStandY = 353;

        private readonly int _intval;
        private readonly int _standX;
        private readonly int _standY;
        private readonly int _xOffset;
        private readonly int _yOffset;
        private readonly float _scale;

        public OriginLevelUpEffect(MapObject owner, long starttime = 0,
                                   int xOffset = 0, int yOffset = 0, float scale = 1f)
            : base(0, 1, 0, owner, starttime)
        {
            _xOffset = xOffset;
            _yOffset = yOffset;
            _scale = scale > 0 ? scale : 1f;

            if (ExcelTableMgr.TryGetModelInfo(Model, Action, out var info))
            {
                _intval = info.intval > 0 ? info.intval : FallbackIntval;
                _standX = (int)System.Math.Round(info.standx);
                _standY = (int)System.Math.Round(info.standy);
            }
            else
            {
                _intval = FallbackIntval;
                _standX = FallbackStandX;
                _standY = FallbackStandY;
            }

            Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, Model, Action, Direction,
                                            EResLoadPriority.Visible);
        }

        public override void Process()
        {
            if (CMain.Time < NextFrame) return;

            // 帧表（JSON）还没到：这次升级特效直接跳过，不挂起等待、也不用假帧数凑时长。
            if (!Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, Model, Action, Direction, out int count) || count <= 0)
            {
                Remove();
                return;
            }

            CurrentFrame++;
            if (CurrentFrame >= count) { Remove(); return; }

            NextFrame = CMain.Time + _intval;
            GameScene.Scene.MapControl.TextureValid = false;
        }

        public override void Draw()
        {
            if (CMain.Time < Start) return;

            DrawLocation = Owner.DrawLocation;
            Mir2OriginObjectLibrary.DrawAnchored(
                Mir2ObjectKind.Monster, Model, Action, Direction, CurrentFrame,
                DrawLocation.X + _xOffset, DrawLocation.Y - _yOffset,
                CommonColor.White, scale: _scale, standX: _standX, standY: _standY,
                blend: MirBlend.Additive);
        }
    }

    /// <summary>
    /// 原始传奇数据驱动"飞行道具"特效：与 OriginEffect 同样读 5config.effect（model/action/dir/intval/blend），
    /// 但沿 Source→Destination 插值飞行（替代已移除的经典 .Lib Missile），抵达时触发 Complete 供命中特效挂载。
    /// 灵魂火符(Lv1 effect 653=model13003符纸 / Lv5 752=model13024) 用它画飞行符。
    /// </summary>
    public sealed class OriginMissile : Effect
    {
        private readonly int _model;
        private readonly int _action;
        private readonly int _direction;
        private readonly int _intval;
        private readonly bool _addBlend;
        private readonly Point _source;         // 构造时施法者格子坐标（仅估算飞行时长用）
        private readonly Point _screenStart;    // 构造时施法者屏幕坐标：弹道起点固定，避免施法者移动导致起点漂移
        private readonly int _flightDuration;   // 飞行总时长(ms)：0=按距离估算；>0=用配置 delaytime
        private readonly int _startYOffset;     // 起点/终点屏幕 Y 偏移（抬到手部）
        private int _totalFrames;
        private long _readyAt;   // CDN 帧首次就绪时刻；飞行计时以它为准，避免资源异步加载期间就被判定飞完

        public MapObject Target;
        public Point Destination;

        /// <param name="flightDuration">飞行时长(ms)。原始传奇 5config.skillEffects 里灵魂火符 type=2 子弹 delaytime=400。</param>
        /// <param name="startYOffset">起点/终点屏幕像素 Y 偏移（抬到手部）。默认取原始传奇 GameDefine.SKILL_HitTestY。</param>
        public OriginMissile(int effectId, MapObject owner, MapObject target, Point destination,
                             long duration = 500, int flightDuration = 0, int startYOffset = GameDefine.SKILL_HitTestY)
            : base(0, 1, (int)duration, owner)
        {
            Target = target;
            Destination = destination;
            _source = owner.CurrentLocation;
            _screenStart = owner != null ? owner.DrawLocation : _source;
            _flightDuration = flightDuration;
            _startYOffset = startYOffset;

            if (!ExcelTableMgr.TryGetEffect(effectId, out var effect))
            {
                _model = 0;
                return;
            }

            _model = effect.model;
            _action = effect.action > 0 ? effect.action : 1;
            _direction = effect.dir;
            _intval = effect.intval > 0 ? effect.intval : 50;
            _addBlend = effect.blendmode == "add";

            if (!Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _model, _action, _direction, out _totalFrames) || _totalFrames <= 0)
                _totalFrames = 1;

            Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, _model, _action, _direction,
                                            EResLoadPriority.Visible);

            // 基类把 NextFrame 初始化为 Start + Duration(默认500)，而飞行时长通常只有几十~几百毫秒，
            // 导致第一次 Process 就被判定飞完并 Remove，飞行帧从未绘制。这里让它立刻进入推进。
            NextFrame = Start;
        }

        public override void Process()
        {
            if (_model <= 0) { Remove(); return; }

            if (CMain.Time < NextFrame) return;

            // 帧表（JSON）还没到：按单帧继续飞。飞行时长只由 delaytime/距离决定（GetTravel），
            // 与帧数无关，所以命中/Complete 时机不变；这次只是画不出精灵而已。
            if (!Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _model, _action, _direction, out _totalFrames) || _totalFrames <= 0)
            {
                _totalFrames = 1;
            }
            if (_readyAt == 0) _readyAt = CMain.Time;

            if (Target != null) Destination = Target.CurrentLocation;

            CurrentFrame++;
            NextFrame = CMain.Time + _intval;
            GameScene.Scene.MapControl.TextureValid = false;

            if (CMain.Time >= _readyAt + GetTravel())
                Remove();
        }

        /// <summary>飞行总时长：优先用配置 delaytime（原始传奇 skillEffects.type=2），否则按距离估算。</summary>
        private int GetTravel()
        {
            if (_flightDuration > 0) return _flightDuration;
            return Math.Max(1, Functions.MaxDistance(_source, Destination) * 50);
        }

        public override void Draw()
        {
            if (_model <= 0 || _readyAt == 0) return;

            long elapsed = CMain.Time - _readyAt;
            float t = Math.Min(1f, elapsed / (float)GetTravel());

            // 直接用施法者/目标的 DrawLocation（屏幕坐标，含 Movement 平滑插值、OffSetMove、ManualLocationOffset），
            // 终点与命中特效(OriginEffect 用 Owner.DrawLocation)完全一致——之前用格子坐标 CurrentLocation 自己算，
            // 与目标的 DrawLocation 存在偏差，子弹停下后命中特效跳到另一位置，看起来像突然位移。
            Point startScreen = _screenStart;
            Point endScreen = Target != null ? Target.DrawLocation : Destination;
            int screenX = startScreen.X + (int)((endScreen.X - startScreen.X) * t);
            int screenY = startScreen.Y + (int)((endScreen.Y - startScreen.Y) * t);
            // 原始传奇 JS SkillBullet：起点(t.y-60)与终点(target.y-60)都抬 SKILL_HitTestY，
            // tween 在这两点间移动、rotation 用这两点算。起点终点同步抬保证弹道是两点直连、朝向一致。
            // 之前让终点不抬(lift=60*(1-t))，导致弹道与 rotation 基准不一致 → 弹道稍微歪。
            screenY -= _startYOffset;

            // 原始传奇 SkillBullet：用 effect.dir(4) 的精灵帧，靠 t.rotation=orientation-90 旋转朝向目标，
            // 位置由 tween 平滑驱动。这里完全照搬：固定用 dir=_direction 的帧，按 source→目标算旋转角。
            // 注意原始子弹动画是多帧（同一火球自转），这里按飞行进度推进帧，不是固定帧 0。
            int frame = CurrentFrame % _totalFrames;

            // 旋转角必须用屏幕坐标方向算：格子是 48x32 的菱形(非等比)，用格子 delta 算 atan2 会导致
            // 视觉弹道(屏幕 48:32)与精灵朝向(格子 1:1)不一致 → 看起来"45度歪"。
            // 精灵默认朝上(dir=4)，故屏幕方向角再减 π/2（MonoGame 弧度、y 轴向下与 egret 一致）。
            float rotation = 0f;
            {
                float dx = endScreen.X - startScreen.X;
                float dy = endScreen.Y - startScreen.Y;
                if (dx != 0 || dy != 0)
                    rotation = (float)Math.Atan2(dy, dx) - (float)(Math.PI / 2);
            }

            // 与灵魂火符同款锚定：各用自己 model 的 stand，不做覆盖。
            Mir2OriginObjectLibrary.DrawAnchored(
                Mir2ObjectKind.Monster, _model, _action, _direction, frame,
                screenX, screenY, CommonColor.White, scale: 1f,
                blend: _addBlend ? MirBlend.Additive : MirBlend.Normal, rotation: rotation);

            if (OriginEffect.DebugDrawAnchor)
                OriginEffect.DrawAnchorMark(screenX, screenY, new KFramework.MonoGame.Color(60, 220, 220));
        }
    }
}
