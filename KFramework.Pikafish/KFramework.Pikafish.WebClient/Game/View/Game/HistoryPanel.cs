using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 右上角「棋谱」面板：按回合显示历史走子记录（己方/敌方着色），终局时在标题右侧显示结果徽标。
    /// 数据直接读取 <see cref="MatchModel.Game"/> 的 History；布局与绘制由 <see cref="GamePagePanel"/> 每帧调用
    /// <see cref="Tick(Rectangle)"/> 驱动。
    /// </summary>
    internal sealed class HistoryPanel : KUIBase
    {
        private const int MoveRowCount = 4;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private MatchModel _model;
        private Texture2D _white;
        private IFont _small;
        private IFont _tiny;
        private IFont _heading;

        private KImage _bg = null!;
        private KLabel _title = null!;
        private KImage _badgeBg = null!;
        private KLabel _badgeLabel = null!;
        private KLabel _empty = null!;
        private KImage[] _lines = new KImage[MoveRowCount];
        private KLabel[] _index = new KLabel[MoveRowCount];
        private KLabel[] _leftNot = new KLabel[MoveRowCount];
        private KLabel[] _rightNot = new KLabel[MoveRowCount];

        public HistoryPanel(MatchModel model)
        {
            _model = model;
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
            _white = UiTheme.WhiteTexture();
            _small = UiTheme.Font(11.5f, UiTheme.BodyFont);
            _tiny = UiTheme.Font(10.5f, UiTheme.BodyFont);
            _heading = UiTheme.Font(15f, UiTheme.DisplayFont, bold: true);

            _bg = NewImage(_white);
            _title = NewLabel("棋谱", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _badgeBg = NewImage(_white);
            _badgeLabel = NewLabel(string.Empty, UiTheme.Red, _tiny, TextAnchor.MiddleCenter);
            _empty = NewLabel("尚未行棋", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            for (int i = 0; i < MoveRowCount; i++)
            {
                _lines[i] = NewImage(_white);
                _index[i] = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
                _leftNot[i] = NewLabel(string.Empty, UiTheme.Text, _small, TextAnchor.UpperLeft);
                _rightNot[i] = NewLabel(string.Empty, UiTheme.Text, _small, TextAnchor.UpperLeft);
            }
        }

        private KImage NewImage(Texture2D tex)
            => new KImage { Parent = this, Sprite = new KSprite(tex), Pivot = Half, activeSelf = true };

        private KLabel NewLabel(string text, Color color, IFont font, TextAnchor align)
            => new KLabel(text, color, font) { Parent = this, Alignment = align };

        /// <summary>每帧按给定矩形绘制历史棋谱面板。</summary>
        public void Tick(Rectangle rect)
        {
            GameStatus status = _model.Game.Status();
            TickPanelBase(rect, status.Over ? MatchModel.ResultSentence(status) : null, resultBadge: status.Over);

            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 50;
            IReadOnlyList<MoveRecord> history = _model.Game.History;
            if (history.Count == 0)
            {
                PutLabel(_empty, "尚未行棋", x, y, w, _small.LineSpacing, UiTheme.Muted);
                _empty.activeSelf = true;
                for (int i = 0; i < MoveRowCount; i++) SetRow(i, false);
                return;
            }
            _empty.activeSelf = false;
            int maxRows = Math.Max(1, (rect.Bottom - 12 - y) / 24);
            int start = Math.Max(0, (history.Count + 1) / 2 - maxRows);
            float col2 = w * 0.45f + 20f;
            int row = 0;
            for (int i = start * 2; i < history.Count && row < MoveRowCount; i += 2)
            {
                PutLabel(_index[row], (i / 2 + 1).ToString(), x, y + 2, 28, _tiny.LineSpacing, UiTheme.Muted);
                MoveRecord leftMove = history[i];
                Color leftColor = leftMove.Piece.Side == Side.Red ? UiTheme.Red : UiTheme.Ink;
                string leftText = (leftMove.Piece.Side == _model.PlayerColor ? "己方: " : "敌方: ") + leftMove.Notation;
                PutLabel(_leftNot[row], leftText, x + 28, y, (int)col2 - 28, _small.LineSpacing, leftColor);
                bool hasRight = i + 1 < history.Count;
                if (hasRight)
                {
                    MoveRecord rightMove = history[i + 1];
                    Color rightColor = rightMove.Piece.Side == Side.Red ? UiTheme.Red : UiTheme.Ink;
                    string rightText = (rightMove.Piece.Side == _model.PlayerColor ? "己方: " : "敌方: ") + rightMove.Notation;
                    PutLabel(_rightNot[row], rightText, x + (int)col2, y, w - (int)col2, _small.LineSpacing, rightColor);
                }
                PutRect(_lines[row], _white, x, y + 19, w, 1, UiTheme.Line);
                SetRow(row, true);
                if (!hasRight)
                {
                    _rightNot[row].activeSelf = false;
                }
                y += 24;
                row++;
            }
            for (int i = row; i < MoveRowCount; i++) SetRow(i, false);
        }

        private void TickPanelBase(Rectangle rect, string? badge, bool resultBadge)
        {
            UiTheme.PlacePanel(_bg, rect.X, rect.Y, rect.Width, rect.Height, 18);
            PutLabel(_title, "棋谱", rect.X + 16, rect.Y + 15, rect.Width - 80, _heading.LineSpacing, UiTheme.Text);
            if (string.IsNullOrEmpty(badge))
            {
                _badgeBg.activeSelf = false;
                _badgeLabel.activeSelf = false;
                return;
            }
            Vector2 size = _small.MeasureString(badge);
            float bw = (int)size.X + 18;
            float bx = rect.Right - 16 - bw;
            float by = rect.Y + 12;
            Color border = resultBadge ? new Color(169, 46, 36, 70) : UiTheme.Line;
            PutRect(_badgeBg, UiTheme.RoundTexture((int)bw, 23, 11, new Color(255, 250, 240, 0), border),
                bx, by, bw, 23, Color.White);
            PutLabel(_badgeLabel, badge, bx, by, bw, 23, resultBadge ? UiTheme.Red : UiTheme.Muted);
        }

        private void SetRow(int i, bool active)
        {
            _lines[i].activeSelf = active;
            _index[i].activeSelf = active;
            _leftNot[i].activeSelf = active;
            _rightNot[i].activeSelf = active;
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
            base.Dispose();
        }
    }
}
