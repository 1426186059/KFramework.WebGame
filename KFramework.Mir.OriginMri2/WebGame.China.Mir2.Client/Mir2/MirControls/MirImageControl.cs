using System;
using System.Threading;
using System.Threading.Tasks;
using Client.MirGraphics;
using Client.MirObjects;
using KFramework.MonoGameExtend;   // Mir2OriginResource / DXManager 等

namespace Client.MirControls
{
    // 填充裁剪起点：Top/Bottom=竖直（从上/下开始），Left/Right=水平。
    public enum MirFillOrigin { Left, Right, Top, Bottom }

    // 绘制模式：Normal=整图缩放；NineGrid=九宫格（保留四角四边厚度，仅中间随 Size 拉伸）。
    public enum MirImageDrawMode { Normal, NineGrid }

    public partial class MirImageControl : MirControl
    {
        // 经典 .Lib 图集已彻底移除，偏移统一由布局/图集分支处理。
        public override Point DisplayLocation { get { return base.DisplayLocation; } }
        public Point DisplayLocationWithoutOffSet { get { return base.DisplayLocation; } }

        // 绘制/布局缩放向量（原 AtlasFrameScale 与 SizeScale 合并，且支持非等比）。
        // X/Y 分别作用于绘制尺寸与 Size（布局/命中），默认 (1,1) = 原尺寸。
        // 对齐原始传奇 scaleX/scaleY 不一致的特效时直接给不同分量，如 (0.75f, 0.8f)。
        public KFramework.MonoGame.Vector2 SizeScale { get; set; } = new KFramework.MonoGame.Vector2(1f, 1f);

        // 用 DXManager.UISampler（线性）采样绘制本控件图像，供放大的 UI 小图（角色立绘）平滑显示。
        // 默认 false：全局保持 Point 最近邻，文字/精灵锐利；仅立绘这类被放大的小图控件置 true。
        public bool UseUISampler { get; set; } = false;

        // 自定义材质（如 Mask.Alpha 遮罩）：非 null 时本控件图像用它绘制；null = 默认行为。
        public KFramework.MonoGame.Material Material { get; set; }

        // 填充裁剪（类似 Unity Image.fillAmount）：FillAmount<1 时只绘制图像的指定比例部分，不拉伸图像。
        // 用于固定形状（如半月血条）按比例显隐，避免改 Size 把形状压变形。
        public float FillAmount { get; set; } = 1f;
        // 填充起点（默认竖直：从顶部开始向下减少）。
        public MirFillOrigin FillOrigin { get; set; } = MirFillOrigin.Top;

        // 九宫格边框厚度（像素，基于源图）。四边任一 >0 且 DrawMode=NineGrid 时生效：
        // 四角原尺寸保留、四边单轴拉伸、中心双轴拉伸，UI 面板/边框随 Size 缩放不变形。
        public int BorderLeft { get; set; } = 0;
        public int BorderTop { get; set; } = 0;
        public int BorderRight { get; set; } = 0;
        public int BorderBottom { get; set; } = 0;
        // 绘制模式：默认 Normal（整图缩放）。NineGrid 时按上方四个边框做九宫格。
        public MirImageDrawMode DrawMode { get; set; } = MirImageDrawMode.Normal;

        // 翻转:FlipX=左右镜像, FlipY=上下镜像(作用于 AtlasFrame 绘制,Normal 模式;九宫格模式不翻转)。
        public bool FlipX { get; set; } = false;
        public bool FlipY { get; set; } = false;
        private KFramework.MonoGame.SpriteEffects FlipEffects
        {
            get
            {
                var e = KFramework.MonoGame.SpriteEffects.None;
                if (FlipX) e |= KFramework.MonoGame.SpriteEffects.FlipHorizontally;
                if (FlipY) e |= KFramework.MonoGame.SpriteEffects.FlipVertically;
                return e;
            }
        }

        private bool _autoSize;
        public bool AutoSize
        {
            get { return _autoSize; }
            set
            {
                if (_autoSize == value)
                    return;
                _autoSize = value;
                OnAutoSizeChanged(EventArgs.Empty);
            }
        }
        public event EventHandler AutoSizeChanged;
        private void OnAutoSizeChanged(EventArgs e)
        {
            TextureValid = false;
            if (AutoSizeChanged != null)
                AutoSizeChanged.Invoke(this, e);
        }

        private bool _drawImage;
        public bool DrawImage
        {
            get { return _drawImage; }
            set
            {
                if (_drawImage == value)
                    return;
                _drawImage = value;
                OnDrawImageChanged();
            }
        }
        public event EventHandler DrawImageChanged;
        private void OnDrawImageChanged()
        {
            Redraw();
            if (DrawImageChanged != null)
                DrawImageChanged.Invoke(this, EventArgs.Empty);
        }

        private int _index;
        public virtual int Index
        {
            get { return _index; }
            set
            {
                if (_index == value)
                    return;
                _index = value;
                OnIndexChanged();
            }
        }
        public event EventHandler IndexChanged;
        protected void OnIndexChanged()
        {
            OnSizeChanged();
            if (IndexChanged != null)
                IndexChanged.Invoke(this, EventArgs.Empty);
        }

        // 逐像素命中：true 时点中透明像素不算命中（透明区穿透），false 时整框都算命中。
        // 静态 atlas 帧生效；public 以便对话框按需给单个控件开启。
        private bool _pixelDetect;
        public bool PixelDetect
        {
            get { return _pixelDetect; }
            set
            {
                if (_pixelDetect == value)
                    return;
                _pixelDetect = value;
                OnPixelDetectChanged();
            }
        }
        public event EventHandler PixelDetectChanged;
        private void OnPixelDetectChanged()
        {
            Redraw();
            if (PixelDetectChanged != null)
                PixelDetectChanged.Invoke(this, EventArgs.Empty);
        }

        private bool _useOffSet;
        public bool UseOffSet
        {
            protected get { return _useOffSet; }
            set
            {
                if (_useOffSet == value)
                    return;
                _useOffSet = value;
                OnUseOffSetChanged();
            }
        }
        public event EventHandler UseOffSetChanged;
        private void OnUseOffSetChanged()
        {
            OnLocationChanged();
            if (UseOffSetChanged != null)
                UseOffSetChanged.Invoke(this, EventArgs.Empty);
        }

        // 锚点（归一化 0~1，默认左上）：绘制时图像以自身该点对齐到布局框对应点，便于多帧动画尺寸不一致时统一对齐。
        private PointF _pivot = new PointF(0f, 0f);
        public PointF Pivot
        {
            get { return _pivot; }
            set { if (_pivot == value) return; _pivot = value; Redraw(); }
        }

        // 逐帧绘制偏移（白鹭 MovieClip 每帧 x/y）：默认无偏移；动画控件按当前帧覆盖，对齐原始 MovieClip 表现。
        protected virtual Point FrameDrawOffset => default;

        // MovieClip 路径：返回当前帧在【MovieClip 局部坐标系】的完整矩形 (x,y,w,h)，逻辑像素、未缩放。
        // 由 EgretMovieClip 原样取「mc.frames 的 x/y + res 子图 w/h」，与白鹭 offsetPoint 一致，
        // 脚底 (Y+Height) 由导出资源保证恒定。返回 true 时绘制侧只做一次整体缩放，不再拆偏移/尺寸换算。
        protected virtual bool TryGetMovieClipFrameRect(out KFramework.MonoGame.Rectangle rect)
        {
            rect = default;
            return false;
        }

        public override Size Size
        {
            set { base.Size = value; }
            get
            {
                Size result;
                if (AutoSize && Texture != null)
                    result = new Size(Texture.Width, Texture.Height);
                else if (AutoSize && AtlasSheet != null && !string.IsNullOrEmpty(AtlasFrame)
                    && AtlasSheet.Frames.TryGetValue(AtlasFrame, out var s))
                    result = new Size(s.SourceRectangle.Width, s.SourceRectangle.Height);
                else
                    result = base.Size;
                // 经典 .Lib 图集已移除：仍用 Index 的旧控件已经拿不到帧尺寸，
                // 这里给一个最小可点尺寸兜底，避免出现「看不见也点不到」的 0×0 控件。
                if ((result.Width <= 0 || result.Height <= 0) && _index >= 0)
                    result = new Size(32, 32);
                // SizeScale.X/Y 分别收进 Size：绘制/布局框/命中区同步缩放。
                if (SizeScale.X != 1f || SizeScale.Y != 1f)
                    result = new Size((int)(result.Width * SizeScale.X), (int)(result.Height * SizeScale.Y));
                return result;
            }
        }

        public override Size TrueSize
        {
            get
            {
                if (AtlasSheet != null && !string.IsNullOrEmpty(AtlasFrame)
                    && AtlasSheet.Frames.TryGetValue(AtlasFrame, out var s))
                    return new Size(s.SourceRectangle.Width, s.SourceRectangle.Height);
                return base.TrueSize;
            }
        }


        public MirImageControl()
        {
            _drawImage = true;
            _index = -1;
            ForeColour = CommonColor.White;
            _autoSize = true;
        }

        /// <summary>直接渲染的纹理(引擎默认图,如 KDefaultRes.DefaultTexture2D 的 1×1 白纹理)。
        public KFramework.MonoGame.Texture2D Texture { get; set; }

        protected internal override void DrawControl()
        {
            base.DrawControl();
            if (!DrawImage) return;

            if (Texture != null)
            {
                Color drawColor = ForeColour;
                if (Opacity < 1f)
                {
                    drawColor = new Color(drawColor.R, drawColor.G, drawColor.B, (byte)(drawColor.A * Opacity));
                }

                Size drawSize = Size;
                int px = DisplayLocation.X - (int)(_pivot.X * drawSize.Width);
                int py = DisplayLocation.Y - (int)(_pivot.Y * drawSize.Height);
                var srcRect = new KFramework.MonoGame.Rectangle(0, 0, Texture.Width, Texture.Height);
                var dstRect = new KFramework.MonoGame.Rectangle(px, py, drawSize.Width, drawSize.Height);
                var drawBlend = Blending ? MirBlend.Additive : MirBlend.Normal;
                if (Material != null)
                {
                    DXManager.DrawWithMaterial(Texture, srcRect, dstRect, drawColor, Material, FlipEffects);
                }
                else if (UseUISampler)
                {
                    DXManager.DrawWithUISampler(Texture, srcRect, dstRect, drawColor, drawBlend, FlipEffects);
                }
                else
                {
                    DXManager.Draw(Texture, srcRect, dstRect, drawColor, drawBlend, FlipEffects);
                }
                return;
            }

            if (AtlasSheet != null && !string.IsNullOrEmpty(AtlasFrame)
                && AtlasSheet.Frames.TryGetValue(AtlasFrame, out var atlasSprite))
            {
                Color drawColor = ForeColour;
                if (Opacity < 1f)
                {
                    drawColor = new Color(drawColor.R, drawColor.G, drawColor.B, (byte)(drawColor.A * Opacity));
                }

                bool oldGray = DXManager.GrayScale;
                if (GrayScale)
                {
                    DXManager.SetGrayscale(true);
                }

                // 目标矩形按 Pivot（归一化锚点，默认左上）对齐：图像以自身 Pivot 点落在 DisplayLocation。
                // Size 已含 SizeScale（见 Size 重写），此处直接用 Size，避免重复乘。
                KFramework.MonoGame.Rectangle srcFull = atlasSprite.SourceRectangle;

                Size drawSize;
                int px, py;
                if (TryGetMovieClipFrameRect(out var clipRect))
                {
                    // MovieClip：整帧矩形 (x,y,w,h) 都在 MovieClip 局部原点下，x/y 是导出时的
                    // 透明边补偿偏移，直接乘缩放即可，不能再做归一化或逐帧比例换算。
                    // 用四条边各自缩放取整，而不是「top + Round(height)」——后者在
                    // 逐帧 w/h 不同时会因两次独立取整额外抖 1px。
                    // clipRect.Y + clipRect.Height 由资源保证恒定，所以 bottom 恒定，脚不会动。
                    // SizeScale.X/Y 分别缩放帧矩形；SizeScale 已计入 Size（布局/命中），这里同步用于绘制。
                    int left = DisplayLocation.X + (int)Math.Round(clipRect.X * SizeScale.X);
                    int right = DisplayLocation.X + (int)Math.Round((clipRect.X + clipRect.Width) * SizeScale.X);
                    int top = DisplayLocation.Y + (int)Math.Round(clipRect.Y * SizeScale.Y);
                    int bottom = DisplayLocation.Y + (int)Math.Round((clipRect.Y + clipRect.Height) * SizeScale.Y);
                    drawSize = new Size(right - left, bottom - top);
                    px = left - (int)(_pivot.X * drawSize.Width);
                    py = top - (int)(_pivot.Y * drawSize.Height);
                }
                else
                {
                    // 非 MovieClip 的普通图集帧：按 Size 绘制，沿用旧的比例换算与逐帧偏移。
                    drawSize = Size;
                    float offsetScaleX = srcFull.Width > 0 ? (float)drawSize.Width / srcFull.Width : 1f;
                    float offsetScaleY = srcFull.Height > 0 ? (float)drawSize.Height / srcFull.Height : 1f;
                    px = DisplayLocation.X - (int)(_pivot.X * drawSize.Width);
                    py = DisplayLocation.Y - (int)(_pivot.Y * drawSize.Height);

                    if (FrameDrawOffset.X != 0 || FrameDrawOffset.Y != 0)
                    {
                        px += (int)(FrameDrawOffset.X * offsetScaleX);
                        py += (int)(FrameDrawOffset.Y * offsetScaleY);
                    }
                }

                // 混合状态对齐原版 Crystal：用【控件自身的 Blending 属性】决定，而非全局 DXManager.Blending。
                var imgBlend = Blending
                    ? MirBlend.Additive
                    : MirBlend.Normal;

                // 九宫格：拆 9 块绘制，保留四角/四边厚度，仅中间随 Size 拉伸。
                int bordersAtlas = BorderLeft + BorderTop + BorderRight + BorderBottom;
                if (DrawMode == MirImageDrawMode.NineGrid && bordersAtlas > 0)
                {
                    ForEachNineGridRect(srcFull.Width, srcFull.Height, px, py, drawSize.Width, drawSize.Height,
                        BorderLeft, BorderTop, BorderRight, BorderBottom,
                        (src, dst) =>
                        {
                            var sR = new KFramework.MonoGame.Rectangle(srcFull.X + src.X, srcFull.Y + src.Y, src.Width, src.Height);
                            var dR = new KFramework.MonoGame.Rectangle((int)Math.Round(dst.X), (int)Math.Round(dst.Y), (int)Math.Round(dst.Width), (int)Math.Round(dst.Height));
                            if (Material != null)
                            {
                                DXManager.DrawWithMaterial(atlasSprite.Texture, sR, dR, drawColor, Material);
                            }
                            else
                            {
                                DXManager.Draw(atlasSprite.Texture, sR, dR, drawColor, imgBlend);
                            }
                        });
                    if (GrayScale) DXManager.SetGrayscale(oldGray);
                    return;
                }

                KFramework.MonoGame.Rectangle dstFull = new KFramework.MonoGame.Rectangle(px, py, drawSize.Width, drawSize.Height);
                Rectangle srcSD = new Rectangle(srcFull.X, srcFull.Y, srcFull.Width, srcFull.Height);
                Rectangle dstSD = new Rectangle(dstFull.X, dstFull.Y, dstFull.Width, dstFull.Height);
                ApplyFillClip(FillAmount, FillOrigin, ref srcSD, ref dstSD);
                KFramework.MonoGame.Rectangle srcRect = new KFramework.MonoGame.Rectangle(srcSD.X, srcSD.Y, srcSD.Width, srcSD.Height);
                KFramework.MonoGame.Rectangle dstRect = new KFramework.MonoGame.Rectangle(dstSD.X, dstSD.Y, dstSD.Width, dstSD.Height);
                // 走 DXManager.Draw 安全入口（BeginSprite 会按当前上下文自动 Begin）：
                // 主渲染 / 场景烘焙通用；直接调 SpriteBatch.DrawFrame 在烘焙时主批未 Begin 会抛异常。
                if (Material != null)
                {
                    DXManager.DrawWithMaterial(atlasSprite.Texture, srcRect, dstRect, drawColor, Material, FlipEffects);
                }
                else
                {
                    DXManager.Draw(atlasSprite.Texture, srcRect, dstRect, drawColor, imgBlend, FlipEffects);
                }

                if (GrayScale)
                {
                    DXManager.SetGrayscale(oldGray);
                }
                return;
            }

            // 经典 .Lib 图集已彻底移除：仍用 Index 但没有纹理/图集的旧控件，统一画一个占位底板，
            // 保证它在界面上可见、可点（命中区来自 Size），便于后续按窗口逐个迁移到 Atlas。
            // 纯装饰（Index < 0）与已迁移 Atlas/Texture 的控件都不受影响。
            if (DrawLegacyIndexPlaceholder && _index >= 0)
            {
                DrawLegacyIndexPlaceholderRect();
            }
        }

        /// <summary>缺图占位开关（Index 图集已移除），迁移完成某个窗口后可单独关掉或在 Settings 里整体关闭。</summary>
        public static bool DrawLegacyIndexPlaceholder = true;
        public static Color LegacyPlaceholderColour = new Color(26, 40, 56, 224);
        public static Color LegacyPlaceholderBorderColour = new Color(96, 128, 160, 255);

        private void DrawLegacyIndexPlaceholderRect()
        {
            Size s = Size;
            if (s.Width <= 0 || s.Height <= 0)
            {
                return;
            }

            var src = new KFramework.MonoGame.Rectangle(0, 0, 1, 1);
            var dst = new KFramework.MonoGame.Rectangle(DisplayLocation.X, DisplayLocation.Y, s.Width, s.Height);
            DXManager.Draw(DXManager.WhitePixel, src, dst, LegacyPlaceholderColour);

            // 1px 边框：右上左下四条，明确控件边界（尤其是看不见图标的旧按钮）。
            Color border = LegacyPlaceholderBorderColour;
            DXManager.Draw(DXManager.WhitePixel, src, new KFramework.MonoGame.Rectangle(dst.X, dst.Y, s.Width, 1), border);
            DXManager.Draw(DXManager.WhitePixel, src, new KFramework.MonoGame.Rectangle(dst.X, dst.Y + s.Height - 1, s.Width, 1), border);
            DXManager.Draw(DXManager.WhitePixel, src, new KFramework.MonoGame.Rectangle(dst.X, dst.Y, 1, s.Height), border);
            DXManager.Draw(DXManager.WhitePixel, src, new KFramework.MonoGame.Rectangle(dst.X + s.Width - 1, dst.Y, 1, s.Height), border);
        }

        // 按 FillAmount / FillOrigin 把整图源/目标矩形裁剪为可见部分（不拉伸图像，仅按比例显隐）。
        private static void ApplyFillClip(float fillAmount, MirFillOrigin origin, ref Rectangle src, ref Rectangle dst)
        {
            float fa = fillAmount < 0f ? 0f : (fillAmount > 1f ? 1f : fillAmount);
            if (fa >= 1f) return;
            int fsw = src.Width, fsh = src.Height, fdw = dst.Width, fdh = dst.Height;
            int vsw = (int)(fsw * fa), vsh = (int)(fsh * fa);
            int vdw = (int)(fdw * fa), vdh = (int)(fdh * fa);
            switch (origin)
            {
                case MirFillOrigin.Left:
                    src.Width = vsw; dst.Width = vdw; break;
                case MirFillOrigin.Right:
                    src.X += fsw - vsw; src.Width = vsw;
                    dst.X += fdw - vdw; dst.Width = vdw; break;
                case MirFillOrigin.Top:
                    src.Height = vsh; dst.Height = vdh; break;
                case MirFillOrigin.Bottom:
                    src.Y += fsh - vsh; src.Height = vsh;
                    dst.Y += fdh - vdh; dst.Height = vdh; break;
            }
        }

        // 九宫格分块：把 (sw,sh) 源图与 (dx,dy,dw,dh) 目标矩形各切成 9 块（四角/四边/中心），
        // 对每块回调 (源矩形, 目标矩形)。边框会按目标尺寸减半钳制，避免目标过小时各块重叠。
        internal static void ForEachNineGridRect(int sw, int sh, int dx, int dy, int dw, int dh,
            int l, int t, int r, int b, Action<Rectangle, RectangleF> draw)
        {
            l = Math.Min(l, dw / 2); r = Math.Min(r, dw / 2);
            t = Math.Min(t, dh / 2); b = Math.Min(b, dh / 2);
            int mw = Math.Max(0, dw - l - r);
            int mh = Math.Max(0, dh - t - b);
            int smw = Math.Max(0, sw - l - r);
            int smh = Math.Max(0, sh - t - b);

            void Emit(int sx, int sy, int sww, int shh, int dxx, int dyy, int dww, int dhh)
            {
                if (sww <= 0 || shh <= 0 || dww <= 0 || dhh <= 0) return;
                draw(new Rectangle(sx, sy, sww, shh), new RectangleF(dxx, dyy, dww, dhh));
            }

            // 上行
            Emit(0, 0, l, t, dx, dy, l, t);
            Emit(l, 0, smw, t, dx + l, dy, mw, t);
            Emit(sw - r, 0, r, t, dx + l + mw, dy, r, t);
            // 中行
            Emit(0, t, l, smh, dx, dy + t, l, mh);
            Emit(l, t, smw, smh, dx + l, dy + t, mw, mh);
            Emit(sw - r, t, r, smh, dx + l + mw, dy + t, r, mh);
            // 下行
            Emit(0, sh - b, l, b, dx, dy + t + mh, l, b);
            Emit(l, sh - b, smw, b, dx + l, dy + t + mh, mw, b);
            Emit(sw - r, sh - b, r, b, dx + l + mw, dy + t + mh, r, b);
        }

        public override bool IsMouseOver(Point p)
        {
            if (!base.IsMouseOver(p)) return false;
            if (!_pixelDetect) return true;
            // 静态图集帧：把鼠标点按 DrawControl 相同的缩放/偏移/翻转数学映射回帧内像素，读 alpha。
            // 仅覆盖普通 atlas 帧；MovieClip / 九宫格 / 填充裁剪的坐标换算较复杂，退回包围盒命中（保持旧行为）。
            if (AtlasSheet != null && !AtlasSheet.IsMovieClip && !string.IsNullOrEmpty(AtlasFrame)
                && DrawMode != MirImageDrawMode.NineGrid
                && FillAmount >= 1f
                && AtlasSheet.Frames.TryGetValue(AtlasFrame, out var atlasSprite))
            {
                var src = atlasSprite.SourceRectangle;
                if (src.Width > 0 && src.Height > 0)
                {
                    Size drawSize = Size;
                    float offsetScaleX = src.Width > 0 ? (float)drawSize.Width / src.Width : 0f;
                    float offsetScaleY = src.Height > 0 ? (float)drawSize.Height / src.Height : 0f;

                    int px = DisplayLocation.X - (int)(_pivot.X * drawSize.Width);
                    int py = DisplayLocation.Y - (int)(_pivot.Y * drawSize.Height);
                    if (FrameDrawOffset.X != 0 || FrameDrawOffset.Y != 0)
                    {
                        px += (int)(FrameDrawOffset.X * offsetScaleX);
                        py += (int)(FrameDrawOffset.Y * offsetScaleY);
                    }

                    // PixelDetect 开启就必须逐像素检测：贴图不可读（无 CPU 副本）直接抛异常，
                    // 不静默退回包围盒——否则命中检测失效却没有任何日志，表现为"点击区域不对"。
                    var hitTexture = AtlasSheet.Texture;
                    if (hitTexture == null || !hitTexture.IsReadable)
                    {
                        throw new InvalidOperationException(
                            $"[MirImageControl] PixelDetect 已开启但图集贴图不可读，无法逐像素命中。" +
                            $"AtlasNameKey={_atlasNameKey}，AtlasFrame={AtlasFrame}。" +
                            $"请把该图集名加入 MirTextureSettings.AtlasHitTestSheetKeywords，使加载时保留 CPU 像素副本。");
                    }

                    int localX = offsetScaleX > 0 ? (int)((p.X - px) / offsetScaleX) : 0;
                    int localY = offsetScaleY > 0 ? (int)((p.Y - py) / offsetScaleY) : 0;
                    // DXManager.Draw 的翻转在采样阶段生效，映射回源像素要取反。
                    if (FlipX) localX = src.Width - 1 - localX;
                    if (FlipY) localY = src.Height - 1 - localY;

                    return AtlasSheet.IsPixelOpaque(AtlasFrame, localX, localY) || Moving;
                }
            }
            return true;
        }



        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            
            if (!disposing) return;

            DrawImageChanged = null;
            _drawImage = false;

            IndexChanged = null;
            _index = 0;

            PixelDetectChanged = null;
            _pixelDetect = false;

            UseOffSetChanged = null;
            _useOffSet = false;
        }

        
    }
}