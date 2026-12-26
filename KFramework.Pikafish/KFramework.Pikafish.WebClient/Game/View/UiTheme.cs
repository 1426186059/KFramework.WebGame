using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System.Globalization;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 按 pikafish-js/apps/demo/src/styles.css 复刻的视觉主题与程序化纹理工厂。
    /// 渐变、阴影、木纹、光环、光束等均由程序化纹理生成，对外只提供 Texture2D 供 KImage / KButton 组件绘制。
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Bg = new Color(244, 234, 216);
        public static readonly Color BgDeep = new Color(234, 220, 196);
        public static readonly Color Panel = new Color(255, 251, 242, 199);
        public static readonly Color PanelSolid = new Color(255, 250, 240);
        public static readonly Color Text = new Color(46, 36, 27);
        public static readonly Color Muted = new Color(124, 106, 87);
        public static readonly Color Line = new Color(76, 52, 30, 41);
        public static readonly Color LineStrong = new Color(76, 52, 30, 77);
        public static readonly Color Red = new Color(169, 46, 36);
        public static readonly Color RedSoft = new Color(169, 46, 36, 31);
        public static readonly Color Ink = new Color(37, 32, 27);
        public static readonly Color Gold = new Color(168, 117, 60);
        public static readonly Color GoldBright = new Color(214, 164, 93);
        public static readonly Color Green = new Color(57, 116, 90);
        public static readonly Color BoardLine = new Color(96, 58, 25, 184);

        public const string BodyFont = "'Noto Sans SC', 'PingFang SC', 'Microsoft YaHei', system-ui, sans-serif";
        public const string DisplayFont = "'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif";
        public const string PieceFont = "'KaiTi', 'STKaiti', 'Noto Serif SC', 'Songti SC', serif";

        public const int ShadowPadX = 28;
        public const int ShadowPadTop = 16;
        public const int ShadowPadBottom = 56;

        private const int PanelBaseW = 640;
        private const int PanelBaseH = 520;
        private const int SealBase = 72;
        private const int RoundBaseW = 256;
        private const int RoundBaseH = 48;
        private const int RoundSquareBase = 64;

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, IFont> FontCache = new Dictionary<string, IFont>();
        private static readonly TextureImportSetting SmoothSetting =
            new TextureImportSetting { Sampler = SamplerState.Linear };

        /// <summary>共享字体实例：同字号/字族/粗细只建一次，避免每个界面层重复占一份字形图集。</summary>
        public static IFont Font(float size, string family, bool bold = false)
        {
            string key = size.ToString("R", CultureInfo.InvariantCulture) + "|" + family + "|" + (bold ? "b" : "r");
            if (FontCache.TryGetValue(key, out IFont? existing)) return existing;
            IFont font = new SpriteFont(size, family, bold: bold);
            FontCache[key] = font;
            return font;
        }

        /// <summary>纹理只创建一次：按 key 命中缓存直接复用，缩放由 KImage.Size 拉伸处理（线性采样）。</summary>
        private static Texture2D GetOrCreate(string key, int w, int h, Func<byte[]> build)
        {
            if (Cache.TryGetValue(key, out Texture2D? existing)) return existing;
            Texture2D tex = new Texture2D(KSceneMgr.Game.GraphicsDevice, w, h, SmoothSetting);
            tex.SetData(build());
            Cache[key] = tex;
            return tex;
        }

        public static Texture2D WhiteTexture()
        {
            return GetOrCreate("tex:white", 1, 1, () => new byte[] { 255, 255, 255, 255 });
        }

        public static Texture2D DiscTexture()
        {
            return GetOrCreate("tex:disc", 64, 64, () =>
            {
                byte[] p = new byte[64 * 64 * 4];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float d = MathF.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
                        byte a = (byte)MathF.Round(Clamp01(31.5f - d + 0.5f) * 255);
                        int idx = (y * 64 + x) * 4;
                        p[idx] = 255; p[idx + 1] = 255; p[idx + 2] = 255; p[idx + 3] = a;
                    }
                return p;
            });
        }

        /// <summary>生成带柔和外发光的光晕纹理，用于将军高亮与状态点光环。</summary>
        public static Texture2D GlowTexture()
        {
            return GetOrCreate("tex:glow", 96, 96, () =>
            {
                byte[] p = new byte[96 * 96 * 4];
                for (int y = 0; y < 96; y++)
                    for (int x = 0; x < 96; x++)
                    {
                        float d = MathF.Sqrt((x - 47.5f) * (x - 47.5f) + (y - 47.5f) * (y - 47.5f)) / 47.5f;
                        float a = MathF.Exp(-d * d * 3.2f) * (1f - Smooth(0.85f, 1f, d));
                        int idx = (y * 96 + x) * 4;
                        p[idx] = 255; p[idx + 1] = 255; p[idx + 2] = 255;
                        p[idx + 3] = (byte)MathF.Round(Clamp01(a) * 255);
                    }
                return p;
            });
        }

        // ---------- 供 KImage / KButton 组件复用的纹理出口 ----------

        /// <summary>面板纹理（固定基准尺寸烘焙一次，含阴影留白；缩放到目标矩形由 PlacePanel 映射）。</summary>
        public static Texture2D PanelTexture(int radius)
        {
            int tw = PanelBaseW + ShadowPadX * 2;
            int th = PanelBaseH + ShadowPadTop + ShadowPadBottom;
            return GetOrCreate("panel:" + radius, tw, th,
                () => BuildPanel(tw, th, PanelBaseW, PanelBaseH, radius));
        }

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        /// <summary>纹理不变时不重建 KSprite，避免每帧分配。</summary>
        private static void SetSprite(KImage img, Texture2D tex)
        {
            if (!ReferenceEquals(img.Sprite.Texture, tex)) img.Sprite = new KSprite(tex);
        }

        public static void PlacePanel(KImage img, float x, float y, int w, int h, int radius, Color? color = null)
        {
            Texture2D tex = PanelTexture(radius);
            float sx = w / (float)PanelBaseW;
            float sy = h / (float)PanelBaseH;
            float fw = tex.Width * sx, fh = tex.Height * sy;
            SetSprite(img, tex);
            img.Pivot = Half;
            img.Size = new Vector2(fw, fh);
            img.LocalPosition = new Vector2(x - ShadowPadX * sx + fw * 0.5f, y - ShadowPadTop * sy + fh * 0.5f);
            img.Color = color ?? Color.White;
            img.activeSelf = true;
        }

        /// <summary>
        /// 以父级中心锚点（Anchor = Pivot = 0.5）摆放面板：offset 是面板内容中心相对父级中心的偏移。
        /// 纹理自带的阴影留白（上 16 / 下 56）会自动补偿，使内容矩形中心落在 offset 上。
        /// </summary>
        public static void AnchorPanel(KImage img, Vector2 offset, int w, int h, int radius, Color? color = null)
        {
            Texture2D tex = PanelTexture(radius);
            float sx = w / (float)PanelBaseW;
            float sy = h / (float)PanelBaseH;
            float fw = tex.Width * sx, fh = tex.Height * sy;
            SetSprite(img, tex);
            img.Anchor = Half;
            img.Pivot = Half;
            img.Size = new Vector2(fw, fh);
            img.AnchorPosition = new Vector2(offset.X, offset.Y + (ShadowPadBottom - ShadowPadTop) * 0.5f * sy);
            img.Color = color ?? Color.White;
            img.activeSelf = true;
        }

        /// <summary>朱红印章纹理（固定基准尺寸烘焙一次，含阴影留白：左右 12、上 6、下 26）。</summary>
        public static Texture2D SealTexture(int radius)
        {
            const int padX = 12, padTop = 6, padBot = 26;
            int tw = SealBase + padX * 2;
            int th = SealBase + padTop + padBot;
            return GetOrCreate("seal:" + radius, tw, th,
                () => BuildGradientRect(tw, th, SealBase, SealBase, radius, padX, padTop,
                    (183, 58, 44), (127, 31, 25), (112, 35, 26), 0.28f, 8f, 18f, 14f,
                    new Color(255, 235, 203, 90)));
        }

        public static void PlaceSeal(KImage img, float x, float y, int w, int h, int radius, Color? color = null)
        {
            Texture2D tex = SealTexture(radius);
            float sx = w / (float)SealBase;
            float sy = h / (float)SealBase;
            float fw = tex.Width * sx, fh = tex.Height * sy;
            SetSprite(img, tex);
            img.Pivot = Half;
            img.Size = new Vector2(fw, fh);
            img.LocalPosition = new Vector2(x - 12f * sx + fw * 0.5f, y - 6f * sy + fh * 0.5f);
            img.Color = color ?? Color.White;
            img.activeSelf = true;
        }

        /// <summary>以父级中心锚点摆放印章：offset 是印章内容中心相对父级中心的偏移（阴影留白自动补偿）。</summary>
        public static void AnchorSeal(KImage img, Vector2 offset, int w, int h, int radius, Color? color = null)
        {
            Texture2D tex = SealTexture(radius);
            float sx = w / (float)SealBase;
            float sy = h / (float)SealBase;
            float fw = tex.Width * sx, fh = tex.Height * sy;
            SetSprite(img, tex);
            img.Anchor = Half;
            img.Pivot = Half;
            img.Size = new Vector2(fw, fh);
            img.AnchorPosition = new Vector2(offset.X, offset.Y + 10f * sy);
            img.Color = color ?? Color.White;
            img.activeSelf = true;
        }

        /// <summary>纯色圆角矩形纹理：按目标宽高比选用方形/横向基准纹理，每个样式只创建一次。</summary>
        public static Texture2D RoundTexture(int w, int h, int radius, Color fill, Color border)
        {
            bool square = w <= h * 1.5f && h <= w * 1.5f;
            int bw = square ? RoundSquareBase : RoundBaseW;
            int bh = square ? RoundSquareBase : RoundBaseH;
            return GetOrCreate($"round:{bw}x{bh}:{radius}:{fill}:{border}", bw, bh,
                () => BuildRound(bw, bh, bw, bh, radius, 0, 0, fill, border, false));
        }

        /// <summary>白色圆角遮罩纹理，配合 KImage.Color / KButton 四态染色即可得到任意配色按钮。</summary>
        public static Texture2D WhiteRoundTexture(int w, int h, int radius)
        {
            return RoundTexture(w, h, radius, new Color(255, 255, 255), new Color(255, 255, 255, 0));
        }

        /// <summary>朱红渐变主按钮纹理（每个圆角样式只创建一次）。</summary>
        public static Texture2D PrimaryButtonTexture(int radius)
        {
            int w = RoundBaseW, h = RoundBaseH;
            return GetOrCreate("primary:" + radius, w, h,
                () => BuildGradientRect(w, h, w, h, radius, 0, 0,
                    (181, 58, 45), (134, 35, 28), (0, 0, 0), 0f, 0f, 0f, 0f,
                    new Color(255, 224, 190, 72)));
        }

        /// <summary>页面背景纹理（只创建一次 256x256 暖色纸面，铺满视口时拉伸）。</summary>
        public static Texture2D BackgroundTexture()
        {
            return GetOrCreate("bg:paper", 256, 256, () => BuildBackground(256, 256));
        }

        /// <summary>仅投影的圆角矩形纹理（固定基准尺寸烘焙一次；缩放到目标矩形由 PlaceShadow 映射）。</summary>
        public static Texture2D ShadowTexture(int radius)
        {
            const int padX = 20, padTop = 8, padBot = 26;
            int tw = PanelBaseW + padX * 2;
            int th = PanelBaseH + padTop + padBot;
            Color clear = new Color(0, 0, 0, 0);
            return GetOrCreate("shadow:" + radius, tw, th,
                () => BuildRound(tw, th, PanelBaseW, PanelBaseH, radius, padX, padTop, clear, clear, true));
        }

        public static void PlaceShadow(KImage img, float x, float y, int w, int h, int radius, Color? color = null)
        {
            Texture2D tex = ShadowTexture(radius);
            float sx = w / (float)PanelBaseW;
            float sy = h / (float)PanelBaseH;
            float fw = tex.Width * sx, fh = tex.Height * sy;
            SetSprite(img, tex);
            img.Pivot = Half;
            img.Size = new Vector2(fw, fh);
            img.LocalPosition = new Vector2(x - 20f * sx + fw * 0.5f, y - 8f * sy + fh * 0.5f);
            img.Color = color ?? Color.White;
            img.activeSelf = true;
        }

        /// <summary>
        /// 上一步落点光环（对齐 xiangqiai lastMoveMarker=halo）：辉光环 + 135°/315° 两枚月牙 + 径向/切向四角星芒。
        /// 100×100 逻辑画布烘焙成 160×160 纹理，交给 KImage 绕中心旋转即可（不再逐线手绘）。
        /// </summary>
        public static Texture2D HaloTexture()
        {
            return GetOrCreate("tex:halo", 160, 160, () =>
            {
                const int n = 160;
                const float s = n / 100f;
                const float cx = 50f, cy = 50f;
                const float ringR = 36.8f;
                const float arcR = 35.8f;
                const float starR = 37.12f;
                byte[] p = new byte[n * n * 4];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / s - cx;
                        float dy = (y + 0.5f) / s - cy;
                        float dist = MathF.Sqrt(dx * dx + dy * dy);
                        float alpha = 0f;

                        // 径向辉光环：主环 + 外两层柔光 + 内高光
                        alpha = MathF.Max(alpha, 235f / 255f * Clamp01(1f - MathF.Abs(dist - ringR) / 1.45f));
                        alpha = MathF.Max(alpha, 115f / 255f * Clamp01(1f - MathF.Abs(dist - (ringR + 1.3f)) / 2.3f));
                        alpha = MathF.Max(alpha, 55f / 255f * Clamp01(1f - MathF.Abs(dist - (ringR + 5f)) / 3.5f));
                        alpha = MathF.Max(alpha, 190f / 255f * Clamp01(1f - MathF.Abs(dist - (ringR - 1f)) / 1.0f));

                        // 两枚月牙：以 45° / 225° 为中心、跨度 70°
                        float ang = MathF.Atan2(dy, dx) * 180f / MathF.PI;
                        for (int g = 0; g < 2; g++)
                        {
                            float delta = ang - (g == 0 ? 45f : 225f);
                            while (delta > 180f) delta -= 360f;
                            while (delta < -180f) delta += 360f;
                            if (MathF.Abs(delta) <= 35f)
                            {
                                alpha = MathF.Max(alpha, 90f / 255f * Clamp01(1f - MathF.Abs(dist - arcR) / 2.1f));
                                alpha = MathF.Max(alpha, 225f / 255f * Clamp01(1f - MathF.Abs(dist - arcR) / 0.95f));
                            }
                        }

                        // 月牙顶端 spark：柔光 + 亮核 + 径向/切向两枚细星芒
                        for (int g = 0; g < 2; g++)
                        {
                            float rad = (g == 0 ? 45f : 225f) * MathF.PI / 180f;
                            float ux = MathF.Cos(rad), uy = MathF.Sin(rad);
                            float sx = dx - ux * starR, sy = dy - uy * starR;
                            float sd = MathF.Sqrt(sx * sx + sy * sy);
                            alpha = MathF.Max(alpha, MathF.Exp(-(sd / 9f) * (sd / 9f)) * 165f / 255f);
                            alpha = MathF.Max(alpha, 240f / 255f * Clamp01(4.1f - sd));
                            float along = sx * ux + sy * uy;
                            float perp = -sx * uy + sy * ux;
                            const float halfW = 0.58f;
                            const float starLen = 7.5f;
                            alpha = MathF.Max(alpha, 245f / 255f * Clamp01(halfW - MathF.Abs(perp))
                                * Clamp01(starLen - MathF.Abs(along) + 0.2f));
                            alpha = MathF.Max(alpha, 245f / 255f * Clamp01(halfW - MathF.Abs(along))
                                * Clamp01(starLen - MathF.Abs(perp) + 0.2f));
                            alpha = MathF.Max(alpha, 250f / 255f * Clamp01(1.7f - sd));
                        }

                        int idx = (y * n + x) * 4;
                        p[idx] = 255;
                        p[idx + 1] = 255;
                        p[idx + 2] = 255;
                        p[idx + 3] = (byte)MathF.Round(Clamp01(alpha) * 255f);
                    }
                }
                return p;
            });
        }

        /// <summary>光束纹理：左端最亮、向右渐隐，纵向高斯收束；配合 KImage 旋转铺成放射光。</summary>
        public static Texture2D RayTexture()
        {
            return GetOrCreate("tex:ray", 128, 32, () =>
            {
                byte[] p = new byte[128 * 32 * 4];
                for (int y = 0; y < 32; y++)
                {
                    float fy = (y + 0.5f) / 32f * 2f - 1f;
                    float band = MathF.Exp(-fy * fy * 6f);
                    for (int x = 0; x < 128; x++)
                    {
                        float fx = (x + 0.5f) / 128f;
                        float along = (1f - fx) * (1f - fx);
                        int idx = (y * 128 + x) * 4;
                        p[idx] = 255;
                        p[idx + 1] = 255;
                        p[idx + 2] = 255;
                        p[idx + 3] = (byte)MathF.Round(Clamp01(along * band) * 255f);
                    }
                }
                return p;
            });
        }

        /// <summary>两端渐隐的细光带纹理（彩带/标题装饰线/闪光碎片通用）。</summary>
        public static Texture2D FadeLineTexture()
        {
            return GetOrCreate("tex:fade", 128, 8, () =>
            {
                byte[] p = new byte[128 * 8 * 4];
                for (int y = 0; y < 8; y++)
                {
                    float fy = (y + 0.5f) / 8f * 2f - 1f;
                    float band = MathF.Max(0f, 1f - fy * fy);
                    for (int x = 0; x < 128; x++)
                    {
                        float t = (x + 0.5f) / 128f;
                        float along = MathF.Pow(MathF.Sin(MathF.PI * t), 1.5f);
                        int idx = (y * 128 + x) * 4;
                        p[idx] = 255;
                        p[idx + 1] = 255;
                        p[idx + 2] = 255;
                        p[idx + 3] = (byte)MathF.Round(Clamp01(along * band) * 255f);
                    }
                }
                return p;
            });
        }

        /// <summary>白色环形光晕纹理（外圈半径约 0.93），供 KImage 缩放染色绘制冲击涟漪。</summary>
        public static Texture2D RingTexture()
        {
            return GetOrCreate("tex:ring", 128, 128, () =>
            {
                byte[] p = new byte[128 * 128 * 4];
                for (int y = 0; y < 128; y++)
                {
                    for (int x = 0; x < 128; x++)
                    {
                        float dx = x + 0.5f - 63.5f;
                        float dy = y + 0.5f - 63.5f;
                        float d = MathF.Sqrt(dx * dx + dy * dy) / 64f;
                        float dist = MathF.Abs(d - 0.93f);
                        float a = Clamp01(1f - dist / 0.055f);
                        a *= a;
                        int idx = (y * 128 + x) * 4;
                        p[idx] = 255;
                        p[idx + 1] = 255;
                        p[idx + 2] = 255;
                        p[idx + 3] = (byte)MathF.Round(a * 255f);
                    }
                }
                return p;
            });
        }

        // ---------- 纹理构建 ----------

        private static byte[] BuildBackground(int w, int h)
        {
            byte[] p = new byte[w * h * 4];
            float dx = MathF.Sin(160f * MathF.PI / 180f);
            float dy = -MathF.Cos(160f * MathF.PI / 180f);
            float denom = MathF.Max(1f, w * dx + h * dy);
            float rx1 = w * 0.08f, ry1 = 0f, r1 = 512f;
            float rx2 = w * 0.92f, ry2 = h * 0.12f, r2 = 448f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float t = Clamp01((x * dx + y * dy) / denom);
                    int idx = (y * w + x) * 4;
                    Over(p, idx, Lerp(244, 234, t), Lerp(234, 220, t), Lerp(216, 196, t), 1f);

                    float d1 = MathF.Sqrt((x - rx1) * (x - rx1) + (y - ry1) * (y - ry1));
                    Over(p, idx, 191, 143, 81, 0.18f * (1f - Clamp01(d1 / r1)));

                    float d2 = MathF.Sqrt((x - rx2) * (x - rx2) + (y - ry2) * (y - ry2));
                    Over(p, idx, 169, 46, 36, 0.10f * (1f - Clamp01(d2 / r2)));
                }
            }
            return p;
        }

        private static byte[] BuildPanel(int tw, int th, int w, int h, int radius)
        {
            byte[] p = new byte[tw * th * 4];
            float cx = ShadowPadX + w / 2f;
            float cy = ShadowPadTop + 24f + h / 2f;
            float hx = w / 2f, hy = h / 2f;
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    int idx = (y * tw + x) * 4;
                    float ds = RoundRectSdf(x + 0.5f, y + 0.5f, cx, cy, hx, hy, radius);
                    float sa = ds <= 0 ? 1f : MathF.Exp(-ds * ds / (2f * 24f * 24f));
                    Over(p, idx, 78, 53, 28, 0.12f * sa);

                    float px = x + 0.5f - ShadowPadX;
                    float py = y + 0.5f - ShadowPadTop;
                    float d = RoundRectSdf(px, py, w / 2f, h / 2f, hx, hy, radius);
                    float cov = Clamp01(0.5f - d);
                    if (cov > 0) Over(p, idx, 255, 251, 242, 0.78f * cov);
                    float border = Clamp01(1f - MathF.Abs(d + 0.5f));
                    if (border > 0) Over(p, idx, 76, 52, 30, 0.16f * border);
                }
            }
            return p;
        }

        private static byte[] BuildRound(int tw, int th, int w, int h, int radius, int padX, int padTop,
            Color fill, Color border, bool shadow)
        {
            byte[] p = new byte[tw * th * 4];
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    int idx = (y * tw + x) * 4;
                    if (shadow)
                    {
                        float ds = RoundRectSdf(x + 0.5f, y + 0.5f, padX + w / 2f, padTop + 4f + h / 2f,
                            w / 2f, h / 2f, radius);
                        float sa = ds <= 0 ? 1f : MathF.Exp(-ds * ds / (2f * 9f * 9f));
                        Over(p, idx, 65, 42, 19, 0.14f * sa);
                    }
                    float px = x + 0.5f - padX;
                    float py = y + 0.5f - padTop;
                    float d = RoundRectSdf(px, py, w / 2f, h / 2f, w / 2f, h / 2f, radius);
                    float cov = Clamp01(0.5f - d);
                    if (cov > 0 && fill.A > 0) Over(p, idx, fill.R, fill.G, fill.B, (fill.A / 255f) * cov);
                    float b = Clamp01(1f - MathF.Abs(d + 0.5f));
                    if (b > 0 && border.A > 0) Over(p, idx, border.R, border.G, border.B, (border.A / 255f) * b);
                }
            }
            return p;
        }

        private static byte[] BuildGradientRect(int tw, int th, int w, int h, int radius, int padX, int padTop,
            (float R, float G, float B) from, (float R, float G, float B) to,
            (float R, float G, float B) shadowColor, float shadowAlpha, float shadowY, float blur, float sigma,
            Color border)
        {
            byte[] p = new byte[tw * th * 4];
            float gdx = MathF.Sin(145f * MathF.PI / 180f), gdy = -MathF.Cos(145f * MathF.PI / 180f);
            float gden = MathF.Max(1f, w * gdx + h * gdy);
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    int idx = (y * tw + x) * 4;
                    float ds = RoundRectSdf(x + 0.5f, y + 0.5f, padX + w / 2f, padTop + shadowY + h / 2f,
                        w / 2f, h / 2f, radius);
                    float sa = ds <= 0 ? 1f : MathF.Exp(-ds * ds / (2f * sigma * sigma));
                    Over(p, idx, shadowColor.R, shadowColor.G, shadowColor.B, shadowAlpha * sa);

                    float px = x + 0.5f - padX, py = y + 0.5f - padTop;
                    float d = RoundRectSdf(px, py, w / 2f, h / 2f, w / 2f, h / 2f, radius);
                    float cov = Clamp01(0.5f - d);
                    if (cov > 0)
                    {
                        float t = Clamp01((px * gdx + py * gdy) / gden);
                        Over(p, idx, Lerp(from.R, to.R, t), Lerp(from.G, to.G, t), Lerp(from.B, to.B, t), cov);
                        if (py < 1.5f) Over(p, idx, border.R, border.G, border.B, (border.A / 255f) * cov);
                    }
                    float b = Clamp01(1f - MathF.Abs(d + 0.5f));
                    if (b > 0) Over(p, idx, 126, 36, 28, 0.4f * b);
                }
            }
            return p;
        }

        // ---------- 数学工具 ----------

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }
        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
        private static float Smooth(float a, float b, float v)
        {
            float t = Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float RoundRectSdf(float px, float py, float cx, float cy, float hx, float hy, float r)
        {
            float qx = MathF.Abs(px - cx) - (hx - r);
            float qy = MathF.Abs(py - cy) - (hy - r);
            return MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f))
                 + MathF.Min(MathF.Max(qx, qy), 0f) - r;
        }

        private static void Over(byte[] buf, int idx, float r, float g, float b, float a)
        {
            if (a <= 0f) return;
            float da = buf[idx + 3] / 255f;
            float oa = a + da * (1f - a);
            if (oa <= 0f) return;
            float inv = 1f / oa;
            buf[idx] = (byte)MathF.Round((r * a + buf[idx] * da * (1f - a)) * inv);
            buf[idx + 1] = (byte)MathF.Round((g * a + buf[idx + 1] * da * (1f - a)) * inv);
            buf[idx + 2] = (byte)MathF.Round((b * a + buf[idx + 2] * da * (1f - a)) * inv);
            buf[idx + 3] = (byte)MathF.Round(oa * 255f);
        }
    }
}
