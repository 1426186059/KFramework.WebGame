using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 右上角「分析」面板：显示引擎评分、深度/NPS 与最多两行主变（MultiPV）。
    /// 数据来自 <see cref="MatchModel"/> 发布的 <see cref="AnalysisUpdatedEvent"/> / <see cref="AnalysisClearedEvent"/>；
    /// 布局与绘制由 <see cref="GamePagePanel"/> 每帧调用 <see cref="Tick(Rectangle)"/> 驱动。
    /// </summary>
    internal sealed class AnalysisPanel : KUIBase
    {
        private const int RowCount = 2;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private MatchModel _model;
        private GameUiPanel _ui;
        private Texture2D _white;
        private IFont _small;
        private IFont _tiny;
        private IFont _heading;
        private IFont _eval;

        private KImage _bg = null!;
        private KLabel _title = null!;
        private KLabel _score = null!;
        private KLabel _meta = null!;
        private KLabel _empty = null!;
        private KImage[] _rowLines = new KImage[RowCount];
        private KLabel[] _rowRank = new KLabel[RowCount];
        private KLabel[] _rowScore = new KLabel[RowCount];
        private KLabel[] _rowPv = new KLabel[RowCount];

        private List<AnalysisSlot> _slots = new List<AnalysisSlot>();

        private sealed class AnalysisSlot
        {
            public int Multipv;
            public AnalysisInfo Info = null!;
            public string PvText = string.Empty;
        }

        public AnalysisPanel(MatchModel model, GameUiPanel ui)
        {
            _model = model;
            _ui = ui;
            Init();
        }

        protected override void Init()
        {
            if (bInit) return;
            bInit = true;
            Pivot = Vector2.Zero;
            MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f);
            AnchorOffset = AnchorRectOffset.Zero;
            AnchorPosition = Vector2.Zero;
            _white = UiTheme.WhiteTexture();
            _small = UiTheme.Font(11.5f, UiTheme.BodyFont);
            _tiny = UiTheme.Font(10.5f, UiTheme.BodyFont);
            _heading = UiTheme.Font(15f, UiTheme.DisplayFont, bold: true);
            _eval = UiTheme.Font(27f, UiTheme.DisplayFont);

            _bg = NewImage(_white);
            _title = NewLabel("分析", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _score = NewLabel("--", UiTheme.Text, _eval, TextAnchor.UpperLeft);
            _meta = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            _empty = NewLabel("开启分析后显示引擎主变。", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            for (int i = 0; i < RowCount; i++)
            {
                _rowLines[i] = NewImage(_white);
                _rowRank[i] = NewLabel(string.Empty, UiTheme.Gold, _tiny, TextAnchor.UpperLeft);
                _rowScore[i] = NewLabel(string.Empty, UiTheme.Red, _tiny, TextAnchor.UpperLeft);
                _rowPv[i] = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            }

            EventManager.Subscribe<AnalysisUpdatedEvent>(OnAnalysisUpdated);
            EventManager.Subscribe<AnalysisClearedEvent>(OnAnalysisCleared);
        }

        private KImage NewImage(Texture2D tex)
            => new KImage { Parent = this, Sprite = new KSprite(tex), Pivot = Half, activeSelf = true };

        private KLabel NewLabel(string text, Color color, IFont font, TextAnchor align)
            => new KLabel(text, color, font) { Parent = this, Alignment = align };

        private void OnAnalysisUpdated(in AnalysisUpdatedEvent evt)
        {
            int index = -1;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Multipv == evt.Multipv) { index = i; break; }
            }
            if (index < 0)
            {
                AnalysisSlot added = new AnalysisSlot { Multipv = evt.Multipv };
                int insert = _slots.Count;
                while (insert > 0 && _slots[insert - 1].Multipv > evt.Multipv) insert--;
                _slots.Insert(insert, added);
                index = insert;
            }
            AnalysisSlot slot = _slots[index];
            slot.Info = evt.Info;
            slot.PvText = evt.PvText;
        }

        private void OnAnalysisCleared(in AnalysisClearedEvent evt)
        {
            _slots.Clear();
        }

        /// <summary>每帧按给定矩形绘制分析面板（含右上角分析开关按钮）。</summary>
        public void Tick(Rectangle rect)
        {
            UiTheme.PlacePanel(_bg, rect.X, rect.Y, rect.Width, rect.Height, 18);
            PutLabel(_title, "分析", rect.X + 16, rect.Y + 15, rect.Width - 80, _heading.LineSpacing, UiTheme.Text);
            _ui.PlaceAnalysis(new Rectangle(rect.Right - 16 - 44, rect.Y + 14, 44, 24));

            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 48;

            AnalysisInfo? primary = _slots.Count > 0 ? _slots[0].Info : null;
            PutLabel(_score, primary != null ? MatchModel.FormatScore(primary) : "--",
                x, y, 120, _eval.LineSpacing, UiTheme.Text);
            string meta = primary == null
                ? (_model.EngineReady ? "等待分析" : "引擎加载中")
                : (primary.Depth.HasValue ? "深度 " + primary.Depth : "分析中")
                  + (primary.Nps.HasValue ? " · " + MatchModel.FormatNps(primary.Nps.Value) : "");
            PutLabel(_meta, meta, x + 98, y + 15, MathF.Max(40f, w - 98f), _tiny.LineSpacing, UiTheme.Muted);
            y += 42;

            if (primary == null)
            {
                PutLabel(_empty, "开启分析后显示引擎主变。", x, y, w, _small.LineSpacing, UiTheme.Muted);
                _empty.activeSelf = true;
                for (int i = 0; i < RowCount; i++) SetRow(i, false);
                return;
            }
            _empty.activeSelf = false;
            int row = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (row >= RowCount || y > rect.Bottom - 20) break;
                AnalysisSlot slot = _slots[i];
                PutRect(_rowLines[row], _white, x, y - 3, w, 1, UiTheme.Line);
                PutLabel(_rowRank[row], slot.Multipv.ToString(), x, y, 16, _tiny.LineSpacing, UiTheme.Gold);
                PutLabel(_rowScore[row], MatchModel.FormatScore(slot.Info), x + 16, y, 56, _tiny.LineSpacing, UiTheme.Red);
                string pvText = Ellipsize(_tiny, string.IsNullOrEmpty(slot.PvText) ? "计算中…" : slot.PvText, w - 72);
                PutLabel(_rowPv[row], pvText, x + 72, y, MathF.Max(1f, w - 72), _tiny.LineSpacing, UiTheme.Muted);
                SetRow(row, true);
                y += 20;
                row++;
            }
            for (int i = row; i < RowCount; i++) SetRow(i, false);
        }

        private void SetRow(int i, bool active)
        {
            _rowLines[i].activeSelf = active;
            _rowRank[i].activeSelf = active;
            _rowScore[i].activeSelf = active;
            _rowPv[i].activeSelf = active;
        }

        private static string Ellipsize(IFont font, string text, float maxWidth)
        {
            if (font.MeasureString(text).X <= maxWidth) return text;
            string dots = "…";
            int len = text.Length;
            while (len > 0 && font.MeasureString(text.Substring(0, len) + dots).X > maxWidth) len--;
            return text.Substring(0, len) + dots;
        }

        private static void PutRect(KImage img, Texture2D tex, float x, float y, float w, float h, Color color)
        {
            img.Sprite = new KSprite(tex);
            img.Size = new Vector2(w, h);
            img.LocalPosition = new Vector2(x + w * 0.5f, y + h * 0.5f);
            img.Color = color;
            img.activeSelf = true;
        }

        private static void PutLabel(KLabel label, string text, float x, float y, float w, float h, Color color)
        {
            label.Text = text;
            label.Size = new Vector2(w, h);
            label.LocalPosition = new Vector2(x, y);
            label.Color = color;
        }

        public override void Dispose()
        {
            EventManager.Unsubscribe<AnalysisUpdatedEvent>(OnAnalysisUpdated);
            EventManager.Unsubscribe<AnalysisClearedEvent>(OnAnalysisCleared);
            base.Dispose();
        }
    }
}
