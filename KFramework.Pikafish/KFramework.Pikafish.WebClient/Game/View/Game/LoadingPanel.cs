using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 加载遮罩面板：显示 NNUE 权重下载/引擎初始化进度（卡片、印章、标题、说明、进度条）。
    /// 数据来自 <see cref="MatchModel"/> 的 Loading / LoadingText / LoadingDetail / LoadProgress。
    /// </summary>
    internal sealed class LoadingPanel : KUIBase
    {
        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private MatchModel _model;

        private KImage _dim = null!;
        private KImage _card = null!;
        private KImage _sealImg = null!;
        private KLabel _sealLabel = null!;
        private KLabel _title = null!;
        private KLabel _subtitle = null!;
        private KLabel _detail = null!;
        private KLabel _hint = null!;
        private KProgressBar _bar = null!;
        private float _shownProgress;
        private float _progressTarget;
        private KTween.Handle _progressTween;

        public bool Visible
        {
            get
            {
                return activeSelf;
            }
        }

        public LoadingPanel(MatchModel model)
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
            activeSelf = false;

            _dim = StretchChild(new KImage { Sprite = new KSprite(GameAssets.White), Color = new Color(244, 234, 216, 184) });
            _card = CenterChild(new KImage());
            _sealImg = CenterChild(new KImage());
            _sealLabel = CenterChild(new KLabel("象", new Color(251, 235, 209), GameFonts.Seal)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            _title = CenterChild(new KLabel("正在加载 Pikafish", UiTheme.Text, GameFonts.Heading)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            _subtitle = CenterChild(new KLabel(string.Empty, UiTheme.Muted, GameFonts.Small)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            _detail = CenterChild(new KLabel(string.Empty, UiTheme.Muted, GameFonts.Tiny)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            _hint = CenterChild(new KLabel("首次加载约 48 MB，之后会从缓存读取。", UiTheme.Muted, GameFonts.Tiny)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            _bar = new KProgressBar
            {
                Parent = this,
                Pivot = Vector2.Zero,
                Anchor = Half,
                Size = new Vector2(300, 6),
                BackgroundColor = new Color(120, 90, 58, 36),
                Color = new Color(120, 90, 58, 36),
                FillColor = UiTheme.Gold,
            };
            _bar.SetTextVisible(false);
        }

        private T StretchChild<T>(T w) where T : KWidget
        {
            w.Parent = this;
            w.Pivot = Vector2.Zero;
            w.MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f);
            w.AnchorOffset = AnchorRectOffset.Zero;
            return w;
        }

        private T CenterChild<T>(T w) where T : KWidget
        {
            w.Parent = this;
            w.Pivot = Half;
            w.Anchor = Half;
            w.AnchorPosition = Vector2.Zero;
            return w;
        }

        private static void PlaceCentered(KWidget w, Vector2 size, Vector2 offset)
        {
            w.Size = size;
            w.AnchorPosition = offset;
        }

        /// <summary>每帧刷新加载界面（仅在模型处于 Loading 时显示）。</summary>
        public void Tick()
        {
            bool loading = _model.Loading;
            activeSelf = loading;
            if (!loading)
            {
                if (_progressTween.IsValid()) _progressTween.Cancel();
                _shownProgress = 0f;
                _progressTarget = 0f;
                return;
            }

            const int cardW = 360;
            const int cardH = 260;
            float halfH = cardH * 0.5f;

            UiTheme.AnchorPanel(_card, Vector2.Zero, cardW, cardH, 20);
            UiTheme.AnchorSeal(_sealImg, new Vector2(0f, -halfH + 24f + 29f), 58, 58, 15, Color.White);
            PlaceCentered(_sealLabel, new Vector2(58, 58), new Vector2(0f, -halfH + 24f + 29f));
            PlaceCentered(_title, new Vector2(cardW, 24), new Vector2(0f, -halfH + 98f + 12f));
            _subtitle.Text = _model.LoadingText;
            PlaceCentered(_subtitle, new Vector2(cardW, 22), new Vector2(0f, -halfH + 126f + 11f));
            _bar.Size = new Vector2(300, 6);
            _bar.AnchorPosition = new Vector2(-150f, -halfH + 158f);
            _detail.Text = _model.LoadingDetail;
            PlaceCentered(_detail, new Vector2(cardW, 18), new Vector2(0f, -halfH + 174f + 9f));
            PlaceCentered(_hint, new Vector2(cardW, 18), new Vector2(0f, -halfH + 200f + 9f));

            float target = Math.Clamp(_model.LoadProgress, 0f, 1f);
            if (MathF.Abs(target - _progressTarget) > 0.001f)
            {
                _progressTarget = target;
                _progressTween.Cancel();
                float from = _shownProgress;
                _progressTween = KTween.AddTween(_bar, 0.22f,
                        f => _shownProgress = from + (target - from) * f)
                    .SetEase(KTweenType.easeOutQuad).GetHandle();
            }
            _bar.Progress = _shownProgress;
        }

        public override void Dispose()
        {
            _progressTween.Cancel();
            base.Dispose();
        }
    }
}
