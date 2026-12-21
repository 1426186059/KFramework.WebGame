using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 象棋主场景：由 <see cref="KSceneMgr"/> 驱动 Update/Draw，负责棋盘与对局呈现。
    /// 当前为场景骨架（绘制标准 9×10 棋盘、九宫斜线与楚河汉界），后续接入棋子、着法与 NNUE 评估。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        private const int Cols = 9;      // 竖线数
        private const int Rows = 10;     // 横线数
        private const int Cell = 64;     // 交叉点间距（像素）
        private const float LineWidth = 1.5f;

        private Texture2D _white = null!;
        private IFont _font = null!;

        public override async Task LoadContentAsync()
        {
            await Task.CompletedTask;
            // 1×1 白纹理：拉伸即画线段 / 纯色矩形，不依赖图片资源。
            _white = KSceneMgr.Game.GraphicsDevice.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _font = KDefaultRes.DefaultSpriteFont;
        }

        public override void Draw()
        {
            SpriteBatch batch = KSceneMgr.SpriteBatch;
            int vw = KSceneMgr.Game.GraphicsDevice.Viewport.Width;
            int vh = KSceneMgr.Game.GraphicsDevice.Viewport.Height;

            int boardW = (Cols - 1) * Cell;
            int boardH = (Rows - 1) * Cell;
            int pad = 44;
            int originX = (vw - boardW) / 2;
            int originY = (vh - boardH) / 2;

            Color lineColor = new Color(96, 66, 38);
            Color bgColor = new Color(12, 14, 24);
            Color boardColor = new Color(226, 186, 122);

            batch.Begin();
            batch.Draw(_white, new Rectangle(0, 0, vw, vh), null, bgColor);
            batch.Draw(_white, new Rectangle(originX - pad, originY - pad, boardW + pad * 2, boardH + pad * 2), null, boardColor);
            batch.DrawString(_font, "KFramework.Pikafish", new Vector2(originX - pad, originY - pad - 34f), new Color(126, 200, 255));

            Vector2 At(int c, int r)
            {
                return new Vector2(originX + c * Cell, originY + r * Cell);
            }

            // 10 条横线贯通
            for (int r = 0; r < Rows; r++)
            {
                DrawLine(batch, At(0, r), At(Cols - 1, r), lineColor);
            }

            // 9 条竖线：中间 7 条在楚河汉界处断开
            for (int c = 0; c < Cols; c++)
            {
                if (c == 0 || c == Cols - 1)
                {
                    DrawLine(batch, At(c, 0), At(c, Rows - 1), lineColor);
                }
                else
                {
                    DrawLine(batch, At(c, 0), At(c, 4), lineColor);
                    DrawLine(batch, At(c, 5), At(c, Rows - 1), lineColor);
                }
            }

            // 上下九宫斜线
            DrawLine(batch, At(3, 0), At(5, 2), lineColor);
            DrawLine(batch, At(5, 0), At(3, 2), lineColor);
            DrawLine(batch, At(3, 7), At(5, 9), lineColor);
            DrawLine(batch, At(5, 7), At(3, 9), lineColor);

            batch.DrawString(_font, "楚 河", new Vector2(originX + Cell * 1.6f, originY + Cell * 4.2f), lineColor);
            batch.DrawString(_font, "汉 界", new Vector2(originX + Cell * 5.4f, originY + Cell * 4.2f), lineColor);
            batch.End();

            base.Draw();
        }

        // 用 1×1 白纹理按长度/粗细拉伸画线段（横线、竖线、斜线通用）。
        private void DrawLine(SpriteBatch batch, Vector2 p1, Vector2 p2, Color color)
        {
            float dx = p2.X - p1.X;
            float dy = p2.Y - p1.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            float angle = MathF.Atan2(dy, dx);
            batch.Draw(_white, p1, angle, new Vector2(len, LineWidth), color);
        }
    }
}
