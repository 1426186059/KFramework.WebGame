using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// Toast 提示面板：订阅 <see cref="ToastEvent"/>，在屏幕顶部居中滑入显示提示并在数秒后淡出。
    /// </summary>
    internal sealed class ToastPanel : KUIBase
    {
        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);


        private KImage _toastBg = null!;
        private KLabel _toastLabel = null!;
        private KTween.Handle _toastTimer;

        public ToastPanel()
        {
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

            _toastBg = AnchorChild(new KImage { Sprite = new KSprite(GameAssets.White) }, new Vector2(0.5f, 1f), Vector2.Zero);
            _toastLabel = AnchorChild(new KLabel(string.Empty, UiTheme.Text, GameFonts.Body)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, new Vector2(0.5f, 1f), Vector2.Zero);

            EventManager.Subscribe<ToastEvent>(OnToast);
        }

        private T AnchorChild<T>(T w, Vector2 anchor, Vector2 pivot) where T : KWidget
        {
            w.Parent = this;
            w.Pivot = pivot;
            w.Anchor = anchor;
            w.AnchorPosition = Vector2.Zero;
            return w;
        }

        private void OnToast(in ToastEvent evt)
        {
            _toastTimer.Cancel();
            _toastTimer = default;
            KTween.Cancel(this);
            KTween.Cancel(_toastBg);
            KTween.Cancel(_toastLabel);

            string message = evt.Message ?? string.Empty;
            if (string.IsNullOrEmpty(message))
            {
                activeSelf = false;
                return;
            }

            Vector2 textSize = GameFonts.Body.MeasureString(message);
            int w = (int)MathF.Ceiling(textSize.X) + 32;
            int h = 40;
            const float TopY = -70f;
            const float SlideOffset = 14f;
            const float SlideSeconds = 0.18f;
            const float HoldSeconds = 2.3f;
            const float FadeSeconds = 0.3f;

            Texture2D bgTex = UiTheme.RoundTexture(w, h, 10, UiTheme.PanelSolid, UiTheme.Line);
            if (!ReferenceEquals(_toastBg.Sprite.Texture, bgTex)) _toastBg.Sprite = new KSprite(bgTex);
            _toastBg.Size = new Vector2(w, h);
            _toastLabel.Text = message;
            _toastLabel.Size = new Vector2(w, h);

            // 终态锚点 → 换算成本地坐标；起点向下偏移 14px。
            Vector2 finalAnchor = new Vector2(-w * 0.5f, TopY);
            _toastBg.AnchorPosition = finalAnchor;
            Vector2 bgTarget = _toastBg.LocalPosition;
            _toastBg.LocalPosition = bgTarget + new Vector2(0f, SlideOffset);
            _toastBg.Color = new Color(255, 255, 255, 0);

            _toastLabel.AnchorPosition = finalAnchor;
            Vector2 labelTarget = _toastLabel.LocalPosition;
            _toastLabel.LocalPosition = labelTarget + new Vector2(0f, SlideOffset);
            _toastLabel.Color = WithAlpha(UiTheme.Text, 0f);

            activeSelf = true;
            KTweenEx.moveLocal(_toastBg, bgTarget, SlideSeconds).SetEase(KTweenType.easeOutQuad);
            KTweenEx.moveLocal(_toastLabel, labelTarget, SlideSeconds).SetEase(KTweenType.easeOutQuad);
            KTweenEx.color(_toastBg, new Color(255, 255, 255, 255), SlideSeconds).SetEase(KTweenType.easeOutQuad);
            TweenLabelColor(_toastLabel, WithAlpha(UiTheme.Text, 0f), WithAlpha(UiTheme.Text, 1f), SlideSeconds);

            _toastTimer = KTween.delayedCall(this, SlideSeconds + HoldSeconds, () =>
            {
                _toastTimer = default;
                KTweenEx.color(_toastBg, new Color(255, 255, 255, 0), FadeSeconds);
                TweenLabelColor(_toastLabel, WithAlpha(UiTheme.Text, 1f), WithAlpha(UiTheme.Text, 0f), FadeSeconds)
                    .SetOnCompleteFunc(() =>
                    {
                        activeSelf = false;
                        _toastLabel.Text = string.Empty;
                    });
            }).GetHandle();
        }

        /// <summary>给 KLabel 做颜色补间（KTweenEx 的 color 只接受 KImage，KLabel 用 KTween.AddTween 驱动 Color）。</summary>
        private static KTween.TweenItem TweenLabelColor(KLabel label, Color from, Color to, float duration, float delay = 0f)
        {
            label.Color = from;
            KTween.TweenItem item = KTween.AddTween(label, duration, f => label.Color = Color.LerpPrecise(from, to, f));
            if (delay > 0f) item.SetDelay(delay);
            return item;
        }

        private static Color WithAlpha(Color c, float a)
        {
            return new Color(c.R, c.G, c.B, (byte)MathF.Round(Math.Clamp(a, 0f, 1f) * 255f));
        }

        public override void Dispose()
        {
            EventManager.Unsubscribe<ToastEvent>(OnToast);
            _toastTimer.Cancel();
            KTween.Cancel(this);
            KTween.Cancel(_toastBg);
            KTween.Cancel(_toastLabel);
            base.Dispose();
        }
    }
}
