using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Test.WebGPU.Tests
{

    /// <summary>
    /// 剔除模式（<see cref="CullMode"/>）对照页：左半屏画进离屏 <see cref="RenderTarget2D"/> 再贴回屏幕，
    /// 右半屏用同样的几何、同样的材质/剔除枚举直接画到屏幕。
    /// <para>
    /// 每侧都放两个绕序相反的精灵（scale.X = +1 正向 / scale.X = -1 镜像），
    /// 这样在 Off / Back / Front 三种模式下都能通过「哪个精灵还在」直接看出正面判定：
    /// 若左右留下的精灵不同，就说明目标切换改变了绕序，剔除状态需要按渲染目标修正。
    /// </para>
    /// </summary>
    public sealed class CullModeScene : DemoScene
    {
        public override string Title => "7) 剔除模式对比（左：离屏 RT / 右：屏幕）";

        protected override string Description
            => "点按钮或点击画布切换 CullMode；两侧几何、材质、剔除枚举完全相同，只差渲染目标";

        protected override string Hint => "点击画布循环切换剔除模式；按 1..6 直接切换测试页，Esc 返回总纲";

        private static readonly RasterizerState[] States =
        [
            RasterizerState.CullNone,
            RasterizerState.CullBack,
            RasterizerState.CullFront,
        ];

        private static readonly string[] ModeNames =
        [
            "Off（不剔除）",
            "Back（剔除背面）",
            "Front（剔除正面）",
        ];

        private const float LeftX = 28f;
        private const int PanelW = 420;
        private const int PanelH = 300;
        private const float PanelGap = 32f;
        private const float PanelTop = 132f;
        private const float RightX = LeftX + PanelW + PanelGap;
        private const float QuadSize = 120f;

        private int _modeIndex;
        private readonly List<Rectangle> _buttons = [];
        private RenderTarget2D? _rt;
        private Texture2D? _directional;

        protected override void UpdateBody()
        {
            LayoutButtons();

            if (!Input_Mouse.GetButtonDown(MouseButton.Left)) return;

            Vector2 p = Input_Mouse.Position;
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i].Contains(p))
                {
                    _modeIndex = i;
                    return;
                }
            }

            _modeIndex = (_modeIndex + 1) % States.Length;
        }

        private void LayoutButtons()
        {
            _buttons.Clear();
            for (int i = 0; i < ModeNames.Length; i++)
                _buttons.Add(new Rectangle(28 + i * 180, 84, 170, 30));
        }

        public override void Draw()
        {
            SpriteBatch batch = Batch;
            _directional ??= MakeDirectionalTexture();
            _rt ??= new RenderTarget2D(Device, PanelW, PanelH);

            RasterizerState state = States[_modeIndex];

            // ---- 1) 离屏阶段：切换渲染目标必须在 SpriteBatch 的 Begin / End 之外 ----
            Device.SetRenderTarget(_rt);
            Device.Clear(new Color(18, 24, 40));

            batch.Begin(rasterizerState: state);
            DrawComparisonContent(batch, 0f, 0f);
            batch.End();

            // 面板内文字用 CullNone，避免被当前剔除模式一起剔掉。
            batch.Begin();
            DrawPanelLabels(batch, 0f, 0f);
            batch.End();

            Device.SetRenderTarget(null);

            // ---- 2) 屏幕阶段：标题 / 按钮 / 左 RT 贴图 ----
            batch.Begin();
            DrawHeader(batch);
            DrawButtons(batch);
            batch.Draw(_rt, new Rectangle((int)LeftX, (int)PanelTop, PanelW, PanelH), null, Color.White);
            batch.DrawString(Font, "左：离屏 RenderTarget（先画进 RT，再贴回屏幕）",
                new Vector2(LeftX, PanelTop - 28f), new Color(126, 200, 255));
            DrawPanelLabels(batch, LeftX, PanelTop);
            batch.End();

            // ---- 3) 右：与离屏完全相同的剔除状态，直接画到屏幕 ----
            batch.Begin(rasterizerState: state);
            DrawComparisonContent(batch, RightX, PanelTop);
            batch.End();

            batch.Begin();
            batch.DrawString(Font, "右：直接画到屏幕",
                new Vector2(RightX, PanelTop - 28f), new Color(126, 200, 255));
            DrawPanelLabels(batch, RightX, PanelTop);
            DrawLine(batch, $"当前剔除枚举：{ModeNames[_modeIndex]}（{States[_modeIndex].CullMode}）",
                LeftX, PanelTop + PanelH + 18f, new Color(255, 206, 110));
            DrawFooter(batch);
            batch.End();
        }

        private void DrawButtons(SpriteBatch batch)
        {
            LayoutButtons();
            for (int i = 0; i < _buttons.Count; i++)
            {
                Rectangle rect = _buttons[i];
                bool active = i == _modeIndex;
                bool hover = rect.Contains(Input_Mouse.Position);
                batch.Draw(KDefaultRes.DefaultTexture2D, rect, null,
                    active ? new Color(52, 96, 158) : hover ? new Color(46, 66, 104) : new Color(30, 38, 58));
                batch.DrawString(Font, ModeNames[i],
                    new Vector2(rect.X + 10f, rect.Y + 4f),
                    active ? new Color(255, 230, 150) : new Color(210, 230, 255));
            }
        }

        /// <summary>两侧共用的几何：一正一反两个四边形，绕序相反。</summary>
        private void DrawComparisonContent(SpriteBatch batch, float x, float y)
        {
            DrawQuad(batch, x + 48f, y + 70f, mirror: false);
            DrawQuad(batch, x + 250f, y + 70f, mirror: true);
        }

        /// <summary>
        /// 负 X 缩放会把顶点左右对调、绕序反转；锚点相应右移一个宽度，使落点仍为 [x, x + QuadSize]。
        /// </summary>
        private void DrawQuad(SpriteBatch batch, float x, float y, bool mirror)
        {
            var rect = new RectangleF(x + (mirror ? QuadSize : 0f), y, QuadSize, QuadSize);
            batch.Draw(_directional!, rect, null, Color.White,
                scale: new Vector2(mirror ? -1f : 1f, 1f));
        }

        private void DrawPanelLabels(SpriteBatch batch, float x, float y)
        {
            batch.DrawString(Font, "正向（scale +1）", new Vector2(x + 48f, y + 42f), new Color(210, 230, 255));
            batch.DrawString(Font, "镜像（scale -1）", new Vector2(x + 250f, y + 42f), new Color(210, 230, 255));
        }

        /// <summary>带方向与上下区分的色块：红在左、蓝在右、黄色在上，镜像后一眼可辨。</summary>
        private Texture2D MakeDirectionalTexture()
        {
            const int size = 96;
            var pixels = new byte[size * size * 4];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = y < size / 4 ? new Color(255, 220, 90)
                            : x < size / 2 ? new Color(240, 90, 90)
                            : new Color(80, 170, 255);
                    int i = (y * size + x) * 4;
                    pixels[i] = c.R;
                    pixels[i + 1] = c.G;
                    pixels[i + 2] = c.B;
                    pixels[i + 3] = c.A;
                }
            }

            return Device.CreateTexture(size, size, pixels);
        }
    }

}
