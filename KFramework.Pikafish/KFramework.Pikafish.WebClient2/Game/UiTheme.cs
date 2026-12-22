using KFramework.MonoGame;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2
{
    /// <summary>
    /// 按 pikafish-js/apps/demo/src/styles.css 复刻的视觉主题与绘制原语。
    /// 渐变、阴影、木纹、棋子立体高光均由程序化纹理生成，底层仍是 KFramework.MonoGame 的 SpriteBatch。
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

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D Cached(GraphicsDevice gd, string key, int w, int h, Func<byte[]> build)
        {
            if (Cache.TryGetValue(key, out Texture2D? existing) && existing.Width == w && existing.Height == h)
                return existing;
            Texture2D tex = gd.CreateTexture(w, h, build());
            Cache[key] = tex;
            return tex;
        }

        // ---------- 基础绘制 ----------

        public static void Rect(SpriteBatch batch, Texture2D white, Rectangle rect, Color color)
        {
            batch.Draw(white, rect, null, color);
        }

        public static void Border(SpriteBatch batch, Texture2D white, Rectangle rect, Color color, int thickness = 1)
        {
            Rect(batch, white, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            Rect(batch, white, new Rectangle(rect.X, rect.Y + rect.Height - thickness, rect.Width, thickness), color);
            Rect(batch, white, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            Rect(batch, white, new Rectangle(rect.X + rect.Width - thickness, rect.Y, thickness, rect.Height), color);
        }

        public static void DrawLine(SpriteBatch batch, Texture2D white, Vector2 p1, Vector2 p2, Color color, float thickness = 1f)
        {
            float dx = p2.X - p1.X;
            float dy = p2.Y - p1.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) return;
            batch.Draw(white, p1, MathF.Atan2(dy, dx), new Vector2(len, thickness), color);
        }

        public static void Circle(SpriteBatch batch, Texture2D white, Vector2 center, float radius, Color color, float thickness = 1.5f)
        {
            const int segments = 36;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathF.PI * 2f / segments;
                float a1 = (i + 1) * MathF.PI * 2f / segments;
                DrawLine(batch, white,
                    new Vector2(center.X + MathF.Cos(a0) * radius, center.Y + MathF.Sin(a0) * radius),
                    new Vector2(center.X + MathF.Cos(a1) * radius, center.Y + MathF.Sin(a1) * radius),
                    color, thickness);
            }
        }

        public static void DrawText(SpriteBatch batch, IFont font, string text, float x, float y, Color? color = null)
        {
            batch.DrawString(font, text, new Vector2(x, y), color ?? Text);
        }

        public static void DrawTextRight(SpriteBatch batch, IFont font, string text, float right, float y, Color? color = null)
        {
            Vector2 size = font.MeasureString(text);
            batch.DrawString(font, text, new Vector2(right - size.X, y), color ?? Text);
        }

        public static void DrawTextCenter(SpriteBatch batch, IFont font, string text, float centerX, float y, Color? color = null)
        {
            Vector2 size = font.MeasureString(text);
            batch.DrawString(font, text, new Vector2(centerX - size.X / 2f, y), color ?? Text);
        }

        /// <summary>带浅色文字阴影的棋子汉字，模拟 CSS .piece 的 text-shadow。</summary>
        public static void DrawPieceGlyph(SpriteBatch batch, IFont font, string glyph, Vector2 center, Color color)
        {
            Vector2 size = font.MeasureString(glyph);
            Vector2 pos = new Vector2(center.X - size.X / 2f, center.Y - size.Y / 2f - 1f);
            batch.DrawString(font, glyph, pos + new Vector2(0, 1), new Color(255, 255, 255, 140));
            batch.DrawString(font, glyph, pos, color);
        }

        // ---------- CSS 渐变 / 阴影纹理 ----------

        public static void DrawBackground(GraphicsDevice gd, SpriteBatch batch, int w, int h)
        {
            Texture2D tex = Cached(gd, $"bg:{w}x{h}", w, h, () => BuildBackground(w, h));
            batch.Draw(tex, new Rectangle(0, 0, w, h), null, Color.White);
        }

        public static void DrawPanel(GraphicsDevice gd, SpriteBatch batch, Rectangle rect, int radius = 18)
        {
            int tw = rect.Width + ShadowPadX * 2;
            int th = rect.Height + ShadowPadTop + ShadowPadBottom;
            Texture2D tex = Cached(gd, $"panel:{rect.Width}x{rect.Height}:{radius}", tw, th,
                () => BuildPanel(tw, th, rect.Width, rect.Height, radius));
            batch.Draw(tex, new Rectangle(rect.X - ShadowPadX, rect.Y - ShadowPadTop, tw, th), null, Color.White);
        }

        public static void DrawRound(GraphicsDevice gd, SpriteBatch batch, Rectangle rect, int radius,
            Color fill, Color border, bool shadow = false)
        {
            int padX = shadow ? 20 : 0;
            int padTop = shadow ? 8 : 0;
            int padBot = shadow ? 26 : 0;
            int tw = rect.Width + padX * 2;
            int th = rect.Height + padTop + padBot;
            string key = $"round:{rect.Width}x{rect.Height}:{radius}:{fill}:{border}:{shadow}";
            Texture2D tex = Cached(gd, key, tw, th,
                () => BuildRound(tw, th, rect.Width, rect.Height, radius, padX, padTop, fill, border, shadow));
            batch.Draw(tex, new Rectangle(rect.X - padX, rect.Y - padTop, tw, th), null, Color.White);
        }

        public static void DrawBoardFrame(GraphicsDevice gd, SpriteBatch batch, Rectangle frame, int inset = 10)
        {
            int tw = frame.Width + ShadowPadX * 2;
            int th = frame.Height + ShadowPadTop + ShadowPadBottom;
            Texture2D tex = Cached(gd, $"board:{frame.Width}x{frame.Height}:{inset}", tw, th,
                () => BuildBoardFrame(tw, th, frame.Width, frame.Height, inset, ShadowPadX, ShadowPadTop));
            batch.Draw(tex, new Rectangle(frame.X - ShadowPadX, frame.Y - ShadowPadTop, tw, th), null, Color.White);
        }

        public static void DrawPiece(GraphicsDevice gd, SpriteBatch batch, Vector2 center, float diameter)
        {
            int size = Math.Max(16, (int)MathF.Round(diameter));
            int pad = (int)MathF.Ceiling(size * 0.3f) + 8;
            int tw = size + pad * 2;
            Texture2D tex = Cached(gd, $"piece:{size}", tw, tw, () => BuildPiece(tw, size, pad));
            batch.Draw(tex, new Rectangle((int)(center.X - pad - size / 2f), (int)(center.Y - pad - size / 2f), tw, tw),
                null, Color.White);
        }

        public static void DrawSeal(GraphicsDevice gd, SpriteBatch batch, Rectangle rect, int radius = 12)
        {
            int padX = 12, padTop = 6, padBot = 26;
            int tw = rect.Width + padX * 2;
            int th = rect.Height + padTop + padBot;
            Texture2D tex = Cached(gd, $"seal:{rect.Width}x{rect.Height}:{radius}", tw, th,
                () => BuildGradientRect(tw, th, rect.Width, rect.Height, radius, padX, padTop,
                    (183, 58, 44), (127, 31, 25), (112, 35, 26), 0.28f, 8f, 18f, 14f,
                    new Color(255, 235, 203, 90)));
            batch.Draw(tex, new Rectangle(rect.X - padX, rect.Y - padTop, tw, th), null, Color.White);
        }

        public static void DrawPrimaryButton(GraphicsDevice gd, SpriteBatch batch, Rectangle rect)
        {
            int padX = 12, padTop = 6, padBot = 26;
            int tw = rect.Width + padX * 2;
            int th = rect.Height + padTop + padBot;
            Texture2D tex = Cached(gd, $"primary:{rect.Width}x{rect.Height}", tw, th,
                () => BuildGradientRect(tw, th, rect.Width, rect.Height, 11, padX, padTop,
                    (181, 58, 45), (134, 35, 28), (126, 36, 28), 0.22f, 8f, 18f, 14f,
                    new Color(255, 224, 190, 72)));
            batch.Draw(tex, new Rectangle(rect.X - padX, rect.Y - padTop, tw, th), null, Color.White);
        }

        public static void DrawProgress(GraphicsDevice gd, SpriteBatch batch, Rectangle track, float progress)
        {
            Texture2D tex = Cached(gd, $"progress:{track.Width}x{track.Height}", track.Width, track.Height, () =>
            {
                byte[] p = new byte[track.Width * track.Height * 4];
                for (int x = 0; x < track.Width; x++)
                {
                    float t = x / (float)MathF.Max(1, track.Width - 1);
                    byte r = (byte)MathF.Round(Lerp(168, 169, t));
                    byte g = (byte)MathF.Round(Lerp(117, 46, t));
                    byte b = (byte)MathF.Round(Lerp(60, 36, t));
                    for (int y = 0; y < track.Height; y++)
                    {
                        float d = RoundRectSdf(x + 0.5f, y + 0.5f, track.Width / 2f, track.Height / 2f,
                            track.Width / 2f, track.Height / 2f, track.Height / 2f);
                        int idx = (y * track.Width + x) * 4;
                        byte a = (byte)MathF.Round(Clamp01(0.5f - d) * 255);
                        p[idx] = r; p[idx + 1] = g; p[idx + 2] = b; p[idx + 3] = a;
                    }
                }
                return p;
            });
            int w = Math.Max(0, (int)MathF.Round(track.Width * Clamp01(progress)));
            if (w > 0) batch.Draw(tex, new Rectangle(track.X, track.Y, w, track.Height),
                new Rectangle(0, 0, w, track.Height), Color.White);
        }

        public static Texture2D DiscTexture(GraphicsDevice gd)
        {
            return Cached(gd, "disc:64", 64, 64, () =>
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

        public static void Disc(SpriteBatch batch, Texture2D disc, Vector2 center, float radius, Color color)
        {
            int size = Math.Max(1, (int)MathF.Round(radius * 2));
            batch.Draw(disc, new Rectangle((int)(center.X - radius), (int)(center.Y - radius), size, size), null, color);
        }

        /// <summary>生成带柔和外发光的光晕纹理，用于将军高亮与状态点光环。</summary>
        public static Texture2D GlowTexture(GraphicsDevice gd)
        {
            return Cached(gd, "glow:96", 96, 96, () =>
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

        public static void Glow(SpriteBatch batch, Texture2D glow, Vector2 center, float radius, Color color)
        {
            int size = Math.Max(1, (int)MathF.Round(radius * 2));
            batch.Draw(glow, new Rectangle((int)(center.X - radius), (int)(center.Y - radius), size, size), null, color);
        }

        public static Texture2D CreateRoundTexture(GraphicsDevice gd, int size, int radius)
        {
            return Cached(gd, $"legacy-round:{size}:{radius}", size, size, () =>
            {
                byte[] pixels = new byte[size * size * 4];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = RoundRectSdf(x + 0.5f, y + 0.5f, size / 2f, size / 2f, size / 2f, size / 2f, radius);
                        int idx = (y * size + x) * 4;
                        pixels[idx] = 255; pixels[idx + 1] = 255; pixels[idx + 2] = 255;
                        pixels[idx + 3] = (byte)MathF.Round(Clamp01(0.5f - d) * 255);
                    }
                return pixels;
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

        private static byte[] BuildBoardFrame(int tw, int th, int w, int h, int inset, int padX, int padTop)
        {
            byte[] p = new byte[tw * th * 4];
            float bw = w - inset * 2, bh = h - inset * 2;
            float gdx = MathF.Sin(145f * MathF.PI / 180f), gdy = -MathF.Cos(145f * MathF.PI / 180f);
            float gden = MathF.Max(1f, w * gdx + h * gdy);
            float wdx = MathF.Sin(135f * MathF.PI / 180f), wdy = -MathF.Cos(135f * MathF.PI / 180f);
            float wden = MathF.Max(1f, bw * wdx + bh * wdy);
            float hlX = bw * 0.18f, hlY = bh * 0.12f;
            float hlR = MathF.Sqrt((bw - hlX) * (bw - hlX) + (bh - hlY) * (bh - hlY));

            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    int idx = (y * tw + x) * 4;
                    float px = x + 0.5f - padX;
                    float py = y + 0.5f - padTop;

                    float ds = RoundRectSdf(x + 0.5f, y + 0.5f, padX + w / 2f, padTop + 18f + h / 2f,
                        w / 2f, h / 2f, 14f);
                    float sa = ds <= 0 ? 1f : MathF.Exp(-ds * ds / (2f * 18f * 18f));
                    Over(p, idx, 78, 53, 28, 0.18f * sa);

                    float df = RoundRectSdf(px, py, w / 2f, h / 2f, w / 2f, h / 2f, 14f);
                    float fcov = Clamp01(0.5f - df);
                    if (fcov > 0)
                    {
                        float ft = Clamp01((px * gdx + py * gdy) / gden);
                        byte fr = (byte)MathF.Round(Lerp(242, 223, ft));
                        byte fg = (byte)MathF.Round(Lerp(217, 183, ft));
                        byte fb = (byte)MathF.Round(Lerp(169, 123, ft));
                        Over(p, idx, fr, fg, fb, fcov);

                        if (py < 2f) Over(p, idx, 255, 248, 230, 0.7f * fcov * Clamp01(2f - py));
                        float bottom = Clamp01((py - (h - 10f)) / 10f);
                        if (bottom > 0) Over(p, idx, 114, 70, 30, 0.18f * bottom * fcov);
                    }
                    float frameBorder = Clamp01(1f - MathF.Abs(df + 0.5f));
                    if (frameBorder > 0) Over(p, idx, 94, 58, 28, 0.34f * frameBorder);

                    float bx = px - inset, by = py - inset;
                    float db = RoundRectSdf(bx, by, bw / 2f, bh / 2f, bw / 2f, bh / 2f, 8f);
                    float bcov = Clamp01(0.5f - db);
                    if (bcov > 0)
                    {
                        float wt = Clamp01((bx * wdx + by * wdy) / wden);
                        float wr, wg, wb;
                        if (wt < 0.54f)
                        {
                            float k = wt / 0.54f;
                            wr = Lerp(240, 231, k); wg = Lerp(213, 197, k); wb = Lerp(162, 141, k);
                        }
                        else
                        {
                            float k = (wt - 0.54f) / 0.46f;
                            wr = Lerp(231, 220, k); wg = Lerp(197, 178, k); wb = Lerp(141, 116, k);
                        }
                        Over(p, idx, wr, wg, wb, bcov);

                        float stripe = (bx * 0.998f + by * 0.070f) % 9f;
                        if (stripe < 2f) Over(p, idx, 126, 81, 38, 0.04f * bcov);

                        float dh = MathF.Sqrt((bx - hlX) * (bx - hlX) + (by - hlY) * (by - hlY));
                        Over(p, idx, 255, 250, 230, 0.52f * (1f - Clamp01(dh / hlR)) * bcov);
                    }
                }
            }
            return p;
        }

        private static byte[] BuildPiece(int tw, int size, int pad)
        {
            byte[] p = new byte[tw * tw * 4];
            float cx = pad + size / 2f, cy = pad + size / 2f;
            float r = size / 2f - 1f;
            float scale = size / 80f;

            for (int y = 0; y < tw; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    int idx = (y * tw + x) * 4;
                    float px = x + 0.5f, py = y + 0.5f;

                    float sd = MathF.Sqrt((px - cx) * (px - cx) + (py - cy - 7f * scale) * (py - cy - 7f * scale)) - r;
                    float sigma = 6f * scale;
                    float sa = sd <= 0 ? 1f : MathF.Exp(-sd * sd / (2f * sigma * sigma));
                    Over(p, idx, 91, 55, 22, 0.28f * sa);

                    float d = MathF.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    float cov = Clamp01(r - d + 0.5f);
                    if (cov <= 0) continue;

                    float hx = cx - 0.32f * r, hy = cy - 0.48f * r;
                    float hd = MathF.Sqrt((px - hx) * (px - hx) + (py - hy) * (py - hy)) / (r * 2f);
                    float t = Clamp01(hd);
                    float cr, cg, cb;
                    if (t < 0.42f)
                    {
                        float k = t / 0.42f;
                        cr = Lerp(255, 240, k); cg = Lerp(250, 223, k); cb = Lerp(240, 192, k);
                    }
                    else if (t < 0.78f)
                    {
                        float k = (t - 0.42f) / 0.36f;
                        cr = Lerp(240, 217, k); cg = Lerp(223, 189, k); cb = Lerp(192, 142, k);
                    }
                    else
                    {
                        float k = (t - 0.78f) / 0.22f;
                        cr = Lerp(217, 195, k); cg = Lerp(189, 160, k); cb = Lerp(142, 107, k);
                    }
                    Over(p, idx, cr, cg, cb, cov);

                    if (d >= r - 4.5f * scale && d < r - 2.2f * scale)
                        Over(p, idx, 255, 250, 236, 0.5f * cov);

                    if (d >= r - 2f * scale)
                        Over(p, idx, 130, 82, 37, 0.35f * cov);

                    if (py > cy + r - 3.5f * scale && d >= r - 2.5f * scale)
                        Over(p, idx, 130, 82, 37, 0.4f * cov);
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

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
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
