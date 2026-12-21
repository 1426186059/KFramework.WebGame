using KFramework.MonoGame;
using System;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// pikafish-js demo 的视觉主题与绘制原语（按 apps/demo/src/styles.css 的浅色配色重画）。
    /// 所有控件都由 MonoGameExtend 的 SpriteBatch 绘制，不依赖 DOM / CSS。
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Bg = new Color(244, 234, 216);
        public static readonly Color BgDeep = new Color(234, 220, 196);
        public static readonly Color Panel = new Color(255, 250, 240, 232);
        public static readonly Color PanelSolid = new Color(255, 250, 240);
        public static readonly Color Text = new Color(46, 36, 27);
        public static readonly Color Muted = new Color(124, 106, 87);
        public static readonly Color Line = new Color(76, 52, 30, 42);
        public static readonly Color Red = new Color(169, 46, 36);
        public static readonly Color RedSoft = new Color(169, 46, 36, 32);
        public static readonly Color Ink = new Color(37, 32, 27);
        public static readonly Color Gold = new Color(168, 117, 60);
        public static readonly Color Green = new Color(57, 116, 90);
        public static readonly Color BoardWood = new Color(240, 213, 162);
        public static readonly Color BoardFrame = new Color(226, 189, 132);
        public static readonly Color BoardLine = new Color(96, 58, 25, 190);

        public static void Rect(SpriteBatch batch, Texture2D white, Rectangle rect, Color color)
        {
            batch.Draw(white, rect, null, color);
        }

        public static void RoundRect(SpriteBatch batch, Texture2D round, Rectangle rect, Color color)
        {
            batch.Draw(round, rect, null, color);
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
            const int segments = 28;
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

        public static bool Button(SpriteBatch batch, Texture2D round, Texture2D white, Rectangle rect,
            string text, IFont font, bool enabled = true, bool active = false, Color? background = null)
        {
            Color bg = !enabled ? new Color(220, 212, 198, 140)
                : active ? (background ?? new Color(255, 250, 240))
                : background ?? new Color(255, 250, 240, 0);
            if (bg.A > 0) RoundRect(batch, round, rect, bg);
            Border(batch, white, rect, Line);
            DrawTextCenter(batch, font, text, rect.X + rect.Width / 2f,
                rect.Y + (rect.Height - font.LineSpacing) / 2f, enabled ? Text : Muted);
            return enabled;
        }

        public static Texture2D CreateRoundTexture(GraphicsDevice gd, int size, int radius)
        {
            byte[] pixels = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int cx = x < radius ? radius : x >= size - radius ? size - radius - 1 : x;
                    int cy = y < radius ? radius : y >= size - radius ? size - radius - 1 : y;
                    int dx = x - cx;
                    int dy = y - cy;
                    bool inside = dx * dx + dy * dy <= radius * radius;
                    int idx = (y * size + x) * 4;
                    pixels[idx] = 255;
                    pixels[idx + 1] = 255;
                    pixels[idx + 2] = 255;
                    pixels[idx + 3] = inside ? (byte)255 : (byte)0;
                }
            }
            return gd.CreateTexture(size, size, pixels);
        }

        public static Texture2D CreatePieceTexture(GraphicsDevice gd, int size)
        {
            byte[] pixels = new byte[size * size * 4];
            float center = (size - 1) / 2f;
            float radius = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    int idx = (y * size + x) * 4;
                    Color c;
                    if (dist > radius) c = new Color(0, 0, 0, 0);
                    else if (dist >= radius - 1.5f) c = new Color(130, 82, 37, 110);
                    else if (dist >= radius - 4f) c = new Color(255, 250, 236);
                    else c = new Color(255, 250, 240);
                    pixels[idx] = c.R;
                    pixels[idx + 1] = c.G;
                    pixels[idx + 2] = c.B;
                    pixels[idx + 3] = c.A;
                }
            }
            return gd.CreateTexture(size, size, pixels);
        }
    }
}
