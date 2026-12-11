using Client.MirGraphics;
using Client.MirScenes;
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;
namespace Client.MirObjects
{
    class SpellObject : MapObject
    {
        public override ObjectType Race
        {
            get { return ObjectType.Spell; }
        }

        public override bool Blocking
        {
            get { return false; }
        }

        public Spell Spell;
        public Point AnimationOffset = new(0, 0);
        public int FrameCount;
        // 法术对象有自己的一套单次动画时间线（由 FrameCount 驱动，不走 FrameSet/图集帧表），
        // 与 MapObject 的统一动画口径（ActionFrameCount / ApplyAtlasFrameInterval）无关，故显式遮蔽。
        public new int FrameInterval, FrameIndex;
        public bool Repeat, Ended;

        // 安全区边沿光柱：原始传奇 initSafeZone 对 safeArea 每格 addEffect(261)=model 11081。
        // 服务端 SafeZoneBorder 已把这些边框格下发为 Spell.困魔咒_13111 装饰，但经典 .Lib(1390) 已废弃；
        // 这里改走 CDN model 11081 的精灵帧，让现成的安全区边框逻辑重新可见。
        private int _originModel;          // >0 表示用 CDN 精灵绘制
        private int _originAction = 1;
        private int _originDir = 4;
        private int _originStandX = -1, _originStandY = -1;  // <0 表示用模型自身枢轴/画布中心
        private const int OriginIntval = 86;   // 5config.effect[261].intval
        private const int OriginDir = 4;       // effect[261].dir（totaldir=1）
        

        public SpellObject(uint objectID) : base(objectID)
        {
        }

        /// <summary>
        /// <summary>
        /// 地面持续技能原始数据驱动：按【efftype】选正确的特效表和播放方式：
        ///   efftype=0 skillEffects：施法一次性特效（addEffect loop=1），如流星火雨 type1 从天而降的火雨；
        ///   efftype=1 bufferEffects：buff 常驻特效（addEntityEffect loop=-1 循环），如火墙 buffeffect=3143
        ///     → effect646/model12036 地面燃烧火焰（不是 skillEffects 的 effect616 火环闪光！）。
        /// 返回 false 表示无原始数据，调用方回退旧 .Lib switch。
        /// </summary>
        private bool TryLoadOriginGroundEffect()
        {
            SkillEffectTable step;

            if (Spell == Spell.火墙)
            {
                // 火墙地面火焰走 bufferEffects（efftype=1）：buff 表按 buffName "火墙Lv1" 反查 buffeffect=3143。
                // skillEffects[1209101] 的 effect616 只是施法瞬间的火环闪光，由 PlayOriginCastEffects 一次性播放，
                // 不能拿来做地面常驻，否则就是"很多小特效一直循环"。
                if (!ExcelTableMgr.TryGetBuffEffectByBuffName("火墙Lv1", out int buffeffect)
                    || !ExcelTableMgr.TryGetBufferEffects(buffeffect, out var bufferSteps)
                    || bufferSteps == null)
                {
                    return false;
                }
                step = bufferSteps[0];
                Repeat = true;   // efftype=1 的 buffer 特效是 addEntityEffect loop=-1 无限循环
            }
            else
            {
                // 其它技能按等级从 skillEffects 取（流星火雨 Lv1~4/5/6/7 用完全不同的 effect/model）。
                int level = GameScene.User != null && GameScene.User.GetMagic(Spell) != null
                    ? GameScene.User.GetMagic(Spell).Level
                    : 0;
                if (!ExcelTableMgr.TryGetSkillEffects((int)Spell, level, out var steps) || steps == null) return false;

                // 流星火雨 type0 是地面魔法阵、type1 才是从天而降的火雨主体，取 type1。
                int wantedType = Spell == Spell.流星火雨 ? 1 : 0;
                step = steps.FirstOrDefault(s => s.type == wantedType && s.effect > 0)
                       ?? steps.FirstOrDefault(s => s.type == 0 && s.effect > 0);
                if (step == null) return false;
                Repeat = false;  // efftype=0 的一次性特效
            }

            if (!ExcelTableMgr.TryGetEffect(step.effect, out var effect) || effect.model <= 0)
                return false;

            _originModel = effect.model;
            _originAction = effect.action > 0 ? effect.action : 1;
            _originDir = effect.dir;
            FrameInterval = effect.intval > 0 ? effect.intval : 100;
            FrameCount = 1;  // Process 里按实际帧数刷新
            // 原始 JS：config.blendmode === egret.BlendMode.ADD（="add"）→ 加法混合，按配置还原。
            // （普通混合会让火雨精灵的黑色底透出来发黑，不能用。）
            Blend = effect.blendmode == "add";
            BodyLibrary = null;
            if (step.sound > 0) SoundManager.PlayOriginSound(step.sound);

            // bufferEffects.delaytime 是相对施法时刻，服务端 SpellObject 已延迟下发，
            // 这里再叠加会晚 1~2 秒才看到火焰。不设 NextMotion，让 Load() 末尾按 FrameInterval 初始化。

            Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, _originModel, _originAction, _originDir,
                                            EResLoadPriority.Visible);
            return true;
        }

        public void Load(global::Web_Mir2.Shared.Protocol.sc_ObjectSpell info)
        {
            CurrentLocation = (info.Location).ToDrawingPoint();
            MapLocation = (info.Location).ToDrawingPoint();
            GameScene.Scene.MapControl.AddObject(this);
            Spell = (Spell)(info.Spell);
            Direction = (MirDirection)(info.Direction);
            Repeat = false;
            Ended = false;

            // 服务端 global::Web_Mir2.Shared.Protocol.sc_ObjectSpell.Param = Show：流星火雨 5x5=25 格只有中心格 Show=true。
            // 火雨精灵(12033)本身是覆盖整片区域的大图，25 格各画一张会叠 25 次。
            // 其余格只保留对象做伤害判定，不画特效。
            if (Spell == Spell.流星火雨 && !info.Param)
            {
                return;
            }

            // 原始传奇数据驱动：地面持续技能（火墙/毒云/暴风雪/流星火雨等）用 skillEffects type=0 的
            // effect→model 走 CDN 精灵循环渲染，替代已移除的 Libraries.Magic* 旧帧。
            // TrapHexagon 是安全区光柱(effect261)，已有专用的 model 11081 + 枢轴，跳过通用逻辑。
            if (Spell != Spell.困魔咒_13111 && TryLoadOriginGroundEffect())
            {
                return;
            }

            switch (Spell)
            {
                case Spell.困魔咒_13111: // 困魔咒
                    // 安全区边沿光柱：用原始传奇 CDN model 11081（effect 261），不再用废弃的 Libraries.Magic 1390。
                    _originModel = 11081;
                    FrameInterval = OriginIntval;
                    FrameCount = 8;
                    // 原始传奇 effect[261] 无 blendmode 字段，addEffect(261,null,x,y,3,-1) 走默认 normal 混合。
                    // 之前写死 Additive 会让光柱过分发白，按配置还原为普通混合。
                    Blend = false;
                    Repeat = true;   // 安全区光柱是持续装饰，不是一次性技能特效
                    Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, _originModel, 1, OriginDir,
                                                    EResLoadPriority.Visible);
                    break;
                case Spell.火墙: // 火墙
                    BodyLibrary = Libraries.Magic;
                    DrawFrame = 1630;
                    FrameInterval = 120;
                    FrameCount = 6;
                    Light = 3;
                    Blend = true;
                    break;
                case Spell.玄冰刃: // 陷阱
                    BodyLibrary = Libraries.Magic2;
                    DrawFrame = 2360;
                    FrameInterval = 100;
                    FrameCount = 8;
                    Blend = true;
                    break;
            }

            NextMotion = CMain.Time + FrameInterval;
            NextMotion -= NextMotion % 100;
        }

        public override void Process()
        {
            // 火雨非中心格（Param=false）早退未初始化，只做伤害判定不画特效，不推进帧。
            if (Spell == Spell.流星火雨 && _originModel <= 0) return;

            // CDN 精灵的安全区光柱：资源就绪后按实际帧数循环（model 11081 单动作多帧）
            if (_originModel > 0 &&
                Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _originModel, _originAction, _originDir, out int originFrames) &&
                originFrames > 0)
                FrameCount = originFrames;

            if (CMain.Time >= NextMotion)
            {
                FrameIndex++;
                if (FrameIndex >= FrameCount)
                {
                    if (Repeat)
                    {
                        FrameIndex %= FrameCount;
                        Ended = true;
                    }
                    else
                    {
                        FrameIndex = FrameCount - 1;
                    }
                }

                NextMotion = CMain.Time + FrameInterval;

                switch (Spell)
                {
                }
            }

            DrawLocation = new Point((CurrentLocation.X - User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth, (CurrentLocation.Y - User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);
            DrawLocation.Offset(GlobalDisplayLocationOffset);
            DrawLocation.Offset(User.OffSetMove);
        }

        public override void Draw()
        {
            if (FrameIndex >= FrameCount && !Repeat) return;

            // 安全区边沿光柱：走 CDN model 11081 精灵帧（替代废弃的 Libraries.Magic）。
            // 用 DrawAnchored 按 modelInfo 枢轴(standx=30/standy=165)把脚底钉在格子点上——
            // 它每帧按各自宽高算偏移但基准点固定，不会像手算矩形那样因帧尺寸变化而脚底乱跳。
            if (_originModel > 0)
            {
                int? sx = _originStandX >= 0 ? _originStandX : null;
                int? sy = _originStandY >= 0 ? _originStandY : null;
                Mir2OriginObjectLibrary.DrawAnchored(Mir2ObjectKind.Monster, _originModel, _originAction, _originDir,
                                                     FrameIndex, DrawLocation.X, DrawLocation.Y, CommonColor.White,
                                                     standX: sx, standY: sy,
                                                     blend: Blend ? MirBlend.Additive : MirBlend.Normal);
                return;
            }

            if (BodyLibrary == null) return;

            if (Blend)
            {
                BodyLibrary.DrawBlend(
                    DrawFrame + FrameIndex,
                    AnimationOffset == default ? DrawLocation : GetDrawWithOffset(),
                    DrawColour, true,
                    0.8F);
            }
            else
            {
                BodyLibrary.Draw(DrawFrame + FrameIndex,
                    AnimationOffset == default ? DrawLocation : GetDrawWithOffset(),
                    DrawColour,
                    true);
            }
        }

        public override bool MouseOver(Point p)
        {
            return false;
        }

        public override void DrawBehindEffects(bool effectsEnabled)
        {
        }

        public override void DrawEffects(bool effectsEnabled)
        { 
        }

        private Point GetDrawWithOffset()
        {
            Point newDrawLocation = new (
                (CurrentLocation.X + AnimationOffset.X - User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth,
                (CurrentLocation.Y + AnimationOffset.Y - User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);

            newDrawLocation.Offset(GlobalDisplayLocationOffset);
            newDrawLocation.Offset(User.OffSetMove);

            return newDrawLocation;
        }
    }
}

