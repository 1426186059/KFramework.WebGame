using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// HUD 按钮面板：悔棋 / 提示 / 翻转 / 设置 / 分析开关。
    /// 按钮位置由 <see cref="GamePagePanel"/> 与 <see cref="AnalysisPanel"/> 通过 Place* 接口摆放，
    /// 是否显示由 <see cref="UIManager"/> 每帧传入 <see cref="Tick"/> 决定。
    /// </summary>
    internal sealed class HudPanel : KUIBase
    {
        private enum ButtonKind { Secondary, Primary, Select, Toggle }

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private MatchModel _model;
        private Action _settingsRequested;

        private KButton _btnUndo = null!;
        private KButton _btnHint = null!;
        private KButton _btnFlip = null!;
        private KButton _btnSettings = null!;
        private KButton _btnAnalysis = null!;
        private readonly List<KButton> _buttons = new List<KButton>();

        private Rectangle _undoRect;
        private Rectangle _hintRect;
        private Rectangle _flipRect;
        private Rectangle _settingsRect;
        private Rectangle _analysisRect;

        public HudPanel(MatchModel model, Action settingsRequested)
        {
            _model = model;
            _settingsRequested = settingsRequested;
            Init();
        }

        protected override void Init()
        {
            if (bInit) return;
            base.Init();
            Pivot = Vector2.Zero;
            MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f);
            AnchorOffset = AnchorRectOffset.Zero;
            AnchorPosition = Vector2.Zero;
            activeSelf = false;

            _btnUndo = MakeButton("悔棋", GameFonts.Small, UiTheme.Muted, () => _model.Undo());
            _btnHint = MakeButton("提示", GameFonts.Small, UiTheme.Muted, () => _model.ShowHint());
            _btnFlip = MakeButton("翻转", GameFonts.Small, UiTheme.Muted, () => _model.ToggleFlip());
            _btnSettings = MakeButton("设置", GameFonts.Small, UiTheme.Text, () => _settingsRequested());
            _btnAnalysis = MakeButton("关", GameFonts.Tiny, UiTheme.Muted, () => _model.ToggleAnalysis());
        }

        private KButton MakeButton(string text, IFont font, Color textColor, Action onClick)
        {
            KButton b = new KButton
            {
                Parent = this,
                Size = new Vector2(64, 32),
                Label = new KLabel(text, textColor, font) { Alignment = TextAnchor.MiddleCenter },
                // HUD 初始隐藏（加载/开始界面/演出/终局期间），由 Tick 按可见状态逐帧启用，初始先禁用。
                Interactable = false,
            };
            b.PointerClickEvent += (_, _) => onClick();
            _buttons.Add(b);
            return b;
        }

        private void ApplyGeometry(KButton b, Rectangle r, ButtonKind kind, int radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            Texture2D tex = kind switch
            {
                ButtonKind.Primary => UiTheme.PrimaryButtonTexture(radius),
                ButtonKind.Toggle => UiTheme.WhiteRoundTexture(r.Width, r.Height, radius),
                _ => UiTheme.RoundTexture(r.Width, r.Height, radius, UiTheme.PanelSolid, UiTheme.Line),
            };
            b.Sprite = new KSprite(tex);
            b.Size = new Vector2(r.Width, r.Height);
            b.LocalPosition = new Vector2(r.X, r.Y);
        }

        private static void SetStates(KButton b, Color normal, Color highlight, Color pressed, Color disabled)
        {
            b.NormalColor = normal;
            b.HighlightedColor = highlight;
            b.PressedColor = pressed;
            b.DisabledColor = disabled;
        }

        // ---------- 供 GamePagePanel / AnalysisPanel 在布局时摆放 HUD 按钮 ----------

        public void PlaceUndo(Rectangle r) { if (_undoRect == r) return; _undoRect = r; ApplyGeometry(_btnUndo, r, ButtonKind.Secondary, 9); }
        public void PlaceHint(Rectangle r) { if (_hintRect == r) return; _hintRect = r; ApplyGeometry(_btnHint, r, ButtonKind.Secondary, 9); }
        public void PlaceFlip(Rectangle r) { if (_flipRect == r) return; _flipRect = r; ApplyGeometry(_btnFlip, r, ButtonKind.Secondary, 9); }
        public void PlaceSettings(Rectangle r) { if (_settingsRect == r) return; _settingsRect = r; ApplyGeometry(_btnSettings, r, ButtonKind.Secondary, 9); }
        public void PlaceAnalysis(Rectangle r) { if (_analysisRect == r) return; _analysisRect = r; ApplyGeometry(_btnAnalysis, r, ButtonKind.Toggle, 11); }

        /// <summary>每帧刷新 HUD 可见状态、按钮配色与可交互状态。</summary>
        public void Tick(bool visible)
        {
            activeSelf = visible;

            GameStatus status = _model.Game.Status();
            Color toolNormal = new Color(242, 232, 216);
            Color toolHi = new Color(255, 250, 240);
            Color toolPressed = new Color(205, 190, 170);
            Color toolDisabled = new Color(226, 218, 206, 110);

            SetStates(_btnUndo, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnHint, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnFlip, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnSettings, toolNormal, toolHi, toolPressed, toolDisabled);
            _btnUndo.Label.Color = UiTheme.Muted;
            _btnHint.Label.Color = UiTheme.Muted;
            _btnFlip.Label.Color = UiTheme.Muted;
            _btnSettings.Label.Color = UiTheme.Text;

            bool analysisOn = _model.AnalysisOn;
            Color analysisNormal = analysisOn ? UiTheme.Green : new Color(120, 90, 58, 51);
            Color analysisHi = analysisOn ? new Color(72, 138, 106) : new Color(120, 90, 58, 96);
            Color analysisPressed = analysisOn ? new Color(40, 92, 68) : new Color(120, 90, 58, 130);
            SetStates(_btnAnalysis, analysisNormal, analysisHi, analysisPressed, new Color(170, 160, 148, 90));
            _btnAnalysis.Label.Text = analysisOn ? "开" : "关";
            _btnAnalysis.Label.Color = analysisOn ? new Color(255, 250, 240) : UiTheme.Muted;

            _btnUndo.Interactable = visible && !_model.Thinking && _model.Game.History.Count > 0;
            _btnHint.Interactable = visible && _model.EngineReady && !_model.Thinking && !status.Over;
            _btnFlip.Interactable = visible;
            _btnSettings.Interactable = visible;
            _btnAnalysis.Interactable = visible && _model.EngineReady;
        }

        public override void Dispose()
        {
            foreach (KButton b in _buttons) b.Unregister();
            base.Dispose();
        }
    }
}
