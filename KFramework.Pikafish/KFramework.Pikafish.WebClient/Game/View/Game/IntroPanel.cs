using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 开局演出面板：新局开始时播放遮罩、标题、中心辉光、旋转光束、光带、扩散圆环与微尘动画。
    /// 由 <see cref="UIManager"/> 调度显示/隐藏，并读取 <see cref="Visible"/> / <see cref="Blocking"/> 控制输入。
    /// </summary>
    internal sealed class IntroPanel : KUIBase
    {
        public const float Duration = 1.45f;
        public const float BlockSeconds = 0.85f;
        public const int EngineDelayMs = 1100;

        private const int RayCount = 8;
        private const int RingCount = 3;
        private const int BackDustCount = 18;
        private const int FrontDustCount = 14;
        private const float InSeconds = 0.30f;
        private const float OutSeconds = 0.40f;
        private const float OutStart = Duration - OutSeconds;
        private const int DustSamples = 12;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private KCanvas _canvas;

        private KImage _dim = null!;
        private KImage _glowImg = null!;
        private KImage[] _rays = new KImage[RayCount];
        private KImage[] _lines = new KImage[2];
        private KImage[] _rings = new KImage[RingCount];
        private KImage[] _backDust = new KImage[BackDustCount];
        private KImage _flash = null!;
        private KImage[] _frontDust = new KImage[FrontDustCount];
        private KLabel _title = null!;
        private KLabel _sub = null!;
        private KLabel _hint = null!;
        private bool _active;
        private bool _blocking;

        public bool Visible
        {
            get
            {
                return _active;
            }
        }
        public bool Blocking
        {
            get
            {
                return _blocking;
            }
        }

        public IntroPanel(KCanvas canvas)
        {
            _canvas = canvas;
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

            InitBack();
            _title = CenterChild(new KLabel("楚河汉界", new Color(255, 244, 222), GameFonts.IntroTitle)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            _sub = CenterChild(new KLabel("新局开始 · 红方先行", new Color(232, 198, 132), GameFonts.Subtitle)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            _hint = CenterChild(new KLabel("请点击红方棋子开始对局", new Color(206, 188, 158), GameFonts.Body)
            {
                Alignment = TextAnchor.MiddleCenter,
            });
            InitFront();
        }

        private static KImage NewFx(KTransform parent, Texture2D tex, Vector2 pivot, bool active = true)
        {
            return new KImage
            {
                Parent = parent,
                Sprite = new KSprite(tex),
                Pivot = pivot,
                Color = new Color(255, 255, 255, 0),
                activeSelf = active,
            };
        }

        private KImage NewStretch(Texture2D tex, Color color)
        {
            KImage img = new KImage
            {
                Sprite = new KSprite(tex),
                Color = color,
                Pivot = Vector2.Zero,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                AnchorOffset = AnchorRectOffset.Zero,
            };
            img.Parent = this;
            return img;
        }

        private void InitBack()
        {
            _dim = NewStretch(GameAssets.White, new Color(0, 0, 0, 0));
            _glowImg = NewFx(this, GameAssets.Glow, Half);
            for (int i = 0; i < RayCount; i++)
                _rays[i] = NewFx(this, GameAssets.Ray, new Vector2(0f, 0.5f));
            for (int i = 0; i < 2; i++)
                _lines[i] = NewFx(this, GameAssets.FadeLine, Half);
            for (int i = 0; i < RingCount; i++)
                _rings[i] = NewFx(this, GameAssets.Ring, Half, false);
            for (int i = 0; i < BackDustCount; i++)
                _backDust[i] = NewFx(this, GameAssets.Glow, Half);
        }

        private void InitFront()
        {
            _flash = NewStretch(GameAssets.White, new Color(0, 0, 0, 0));
            for (int i = 0; i < FrontDustCount; i++)
                _frontDust[i] = NewFx(this, GameAssets.Glow, Half);
        }

        private T CenterChild<T>(T w) where T : KWidget
        {
            w.Parent = this;
            w.Pivot = Half;
            w.Anchor = Half;
            w.AnchorPosition = Vector2.Zero;
            return w;
        }

        public void ShowIntro()
        {
            // 重新开始前先取消上一轮尚未结束的演出补间与定时器。
            HideIntro();
            _active = true;
            _blocking = true;
            activeSelf = true;

            Vector2 canvasSize = _canvas.Size;
            int viewW = Math.Max(1, (int)MathF.Round(canvasSize.X));
            int viewH = Math.Max(1, (int)MathF.Round(canvasSize.Y));
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            float minDim = MathF.Min(viewW, viewH);

            Color titleColor = new Color(255, 244, 222);
            Color subColor = new Color(232, 198, 132);
            Color hintColor = new Color(206, 188, 158);

            _title.Size = new Vector2(viewW, 72);
            _title.AnchorPosition = new Vector2(0f, -18f);
            Vector2 titleTarget = _title.LocalPosition;
            _title.LocalPosition = titleTarget + new Vector2(0f, 24f);
            _title.LocalScale = new Vector2(0.88f, 0.88f);
            _title.Color = WithAlpha(titleColor, 0f);
            KTweenEx.moveLocal(_title, titleTarget, InSeconds).SetEase(KTweenType.easeOutCubic);
            KTweenEx.scale(_title, Vector2.One, InSeconds).SetEase(KTweenType.easeOutCubic);
            TweenLabelColor(_title, WithAlpha(titleColor, 0f), WithAlpha(titleColor, 1f), InSeconds);
            KTween.delayedCall(_title, OutStart,
                () => TweenLabelColor(_title, WithAlpha(titleColor, 1f), WithAlpha(titleColor, 0f), OutSeconds));

            _sub.Size = new Vector2(viewW, 26);
            _sub.AnchorPosition = new Vector2(0f, 47f);
            Vector2 subTarget = _sub.LocalPosition;
            _sub.LocalPosition = subTarget + new Vector2(0f, 10f);
            _sub.Color = WithAlpha(subColor, 0f);
            KTweenEx.moveLocal(_sub, subTarget, 0.32f).SetDelay(0.12f).SetEase(KTweenType.easeOutCubic);
            TweenLabelColor(_sub, WithAlpha(subColor, 0f), WithAlpha(subColor, 1f), 0.32f, 0.12f);
            KTween.delayedCall(_sub, OutStart,
                () => TweenLabelColor(_sub, WithAlpha(subColor, 1f), WithAlpha(subColor, 0f), OutSeconds));

            _hint.Size = new Vector2(viewW, 20);
            _hint.AnchorPosition = new Vector2(0f, 78f);
            _hint.Color = WithAlpha(hintColor, 0f);
            TweenLabelColor(_hint, WithAlpha(hintColor, 0f), WithAlpha(hintColor, 0.9f), 0.32f, 0.24f);
            KTween.delayedCall(_hint, OutStart,
                () => TweenLabelColor(_hint, WithAlpha(hintColor, 0.9f), WithAlpha(hintColor, 0f), OutSeconds));

            Color dimTint = new Color(22, 14, 9);
            _dim.activeSelf = true;
            _dim.Color = WithAlpha(dimTint, 0f);
            KTweenEx.color(_dim, WithAlpha(dimTint, 0.66f), InSeconds);
            KTween.delayedCall(_dim, OutStart,
                () => KTweenEx.color(_dim, WithAlpha(dimTint, 0f), OutSeconds));

            Color flashTint = new Color(255, 246, 224);
            _flash.activeSelf = true;
            _flash.Color = WithAlpha(flashTint, 0.30f);
            KTweenEx.color(_flash, WithAlpha(flashTint, 0f), 0.24f).SetEase(KTweenType.easeOutQuad);

            Color glowColor = new Color(255, 196, 110);
            float glowSize = minDim * 1.32f;
            PlaceCenterStatic(_glowImg, GameAssets.Glow, new Vector2(cx, cy - 12f), glowSize, glowSize, 0f);
            _glowImg.LocalScale = new Vector2(0.98f, 0.98f);
            _glowImg.Color = WithAlpha(glowColor, 0f);
            KTweenEx.color(_glowImg, WithAlpha(glowColor, 0.31f), InSeconds);
            KTweenEx.scale(_glowImg, new Vector2(1.02f, 1.02f), 1.3f)
                .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
            KTween.delayedCall(_glowImg, OutStart,
                () => KTweenEx.color(_glowImg, WithAlpha(glowColor, 0f), OutSeconds));

            Color rayColor = new Color(255, 214, 150);
            for (int i = 0; i < RayCount; i++)
            {
                float dirSign = (i % 2 == 0) ? 1f : -1f;
                float len = minDim * (1.02f + 0.10f * (i % 3));
                float width = 96f + 26f * (i % 4);
                float baseRot = i * (MathF.PI * 2f / RayCount);
                KImage ray = _rays[i];
                PlaceCenterStatic(ray, GameAssets.Ray, new Vector2(cx, cy - 6f), len, width, baseRot);
                ray.LocalScale = new Vector2(0.82f, 0.82f);
                ray.Color = WithAlpha(rayColor, 0f);
                KTweenEx.scale(ray, Vector2.One, InSeconds);
                KTweenEx.color(ray, WithAlpha(rayColor, 0.13f * 0.86f), InSeconds);
                KTweenEx.rotateAroundLocal(ray, dirSign * 0.16f * Duration, Duration);
                KTween.delayedCall(ray, OutStart,
                    () => KTweenEx.color(ray, WithAlpha(rayColor, 0f), OutSeconds));
            }

            Color lineColor = new Color(214, 164, 93);
            for (int i = 0; i < 2; i++)
            {
                float dirSign = i == 0 ? -1f : 1f;
                KImage line = _lines[i];
                line.Sprite = new KSprite(GameAssets.FadeLine);
                line.Size = new Vector2(300f, 3f);
                line.LocalRotation = 0f;
                line.LocalPosition = new Vector2(cx + dirSign * 190f, cy + 24f);
                line.LocalScale = new Vector2(0.0001f, 1f);
                line.Color = WithAlpha(lineColor, 0f);
                line.activeSelf = true;
                KTweenEx.moveLocal(line, new Vector2(cx + dirSign * 354f, cy + 24f), 0.42f);
                KTweenEx.scale(line, Vector2.One, 0.42f);
                KTweenEx.color(line, WithAlpha(lineColor, 0.85f), 0.42f);
                KTween.delayedCall(line, OutStart,
                    () => KTweenEx.color(line, WithAlpha(lineColor, 0f), OutSeconds));
            }

            Color ringColor = new Color(255, 214, 150);
            float finalRadius = minDim * 0.88f;
            float finalHalf = finalRadius / 0.93f;
            float ringStartScale = 0.10f / 0.88f;
            for (int i = 0; i < RingCount; i++)
            {
                KImage ring = _rings[i];
                KTween.Cancel(ring);
                ring.activeSelf = false;
                ring.Sprite = new KSprite(GameAssets.Ring);
                ring.Size = new Vector2(finalHalf * 2f, finalHalf * 2f);
                ring.LocalPosition = new Vector2(cx, cy - 12f);
                ring.LocalRotation = i * 0.7f;
                ring.LocalScale = new Vector2(ringStartScale, ringStartScale);
                ring.Color = WithAlpha(ringColor, 0.55f);
                float delay = i * 0.24f;
                if (delay > 0f)
                    KTween.delayedCall(ring, delay, () => StartRing(ring, ringStartScale, ringColor, 1.05f));
                else
                    StartRing(ring, ringStartScale, ringColor, 1.05f);
            }

            for (int i = 0; i < BackDustCount; i++)
            {
                float seedX = Frac(i * 0.317f + 0.13f);
                float seedY = Frac(i * 0.713f + 0.31f);
                float seedS = Frac(i * 0.531f + 0.47f);
                float size = 9f + seedX * 16f;
                Color baseCol = (i % 3 == 0) ? new Color(255, 226, 166)
                    : (i % 3 == 1) ? new Color(232, 196, 126) : new Color(214, 164, 93);
                float twinkle = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(i * 1.13f), 2f);
                float alphaPeak = (0.40f + 0.60f * twinkle) * 0.85f;
                KImage dust = _backDust[i];
                dust.Sprite = new KSprite(GameAssets.Glow);
                dust.Size = new Vector2(size, size);
                dust.LocalRotation = 0f;
                dust.Color = WithAlpha(baseCol, 0f);
                dust.activeSelf = true;

                Vector2[] path = new Vector2[DustSamples + 1];
                for (int j = 0; j <= DustSamples; j++)
                {
                    float age = Duration * j / DustSamples;
                    float x = cx + (seedX - 0.5f) * viewW * 0.92f + MathF.Sin(age * 0.85f + i * 1.3f) * 22f;
                    float y = cy + (seedY - 0.5f) * viewH * 0.86f - age * (26f + seedS * 46f);
                    path[j] = new Vector2(x, y);
                }
                dust.LocalPosition = path[0];
                dust.LocalScale = new Vector2(0.82f, 0.82f);
                KTweenEx.moveLocal(dust, path, Duration);
                KTweenEx.color(dust, WithAlpha(baseCol, alphaPeak), InSeconds);
                KTweenEx.scale(dust, Vector2.One, MathF.PI / (1.1f + seedS * 1.1f))
                    .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
                KTween.delayedCall(dust, OutStart,
                    () => KTweenEx.color(dust, WithAlpha(baseCol, 0f), OutSeconds));
            }

            for (int i = 0; i < FrontDustCount; i++)
            {
                float size = 7f + (i % 3) * 5f;
                Color baseCol = (i % 4 == 0) ? new Color(255, 250, 236)
                    : (i % 4 == 1) ? new Color(255, 224, 168)
                    : (i % 4 == 2) ? new Color(240, 198, 120) : new Color(255, 210, 150);
                float twinkle = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(i * 1.9f), 2f);
                float alphaPeak = (0.45f + 0.55f * twinkle) * 0.9f;
                KImage dust = _frontDust[i];
                dust.Sprite = new KSprite(GameAssets.Glow);
                dust.Size = new Vector2(size, size);
                dust.LocalRotation = 0f;
                dust.Color = WithAlpha(baseCol, 0f);
                dust.activeSelf = true;

                Vector2[] path = new Vector2[DustSamples + 1];
                for (int j = 0; j <= DustSamples; j++)
                {
                    float age = Duration * j / DustSamples;
                    float ang = i * (MathF.PI * 2f / FrontDustCount) + age * 0.5f;
                    float r = 70f + (i % 4) * 36f + age * 150f * (0.55f + 0.15f * (i % 3));
                    float x = cx + MathF.Cos(ang) * r * 1.9f;
                    float y = cy - 14f + MathF.Sin(ang) * r * 0.95f;
                    path[j] = new Vector2(x, y);
                }
                dust.LocalPosition = path[0];
                dust.LocalScale = new Vector2(0.85f, 0.85f);
                KTweenEx.moveLocal(dust, path, Duration);
                KTweenEx.color(dust, WithAlpha(baseCol, alphaPeak), InSeconds);
                KTweenEx.scale(dust, Vector2.One, MathF.PI / (1.5f + (i % 3) * 0.5f))
                    .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
                KTween.delayedCall(dust, OutStart,
                    () => KTweenEx.color(dust, WithAlpha(baseCol, 0f), OutSeconds));
            }

            // 入场输入保护 & 整段演出结束隐藏（KTween 计时器）。
            KTween.delayedCall(this, BlockSeconds, () => _blocking = false);
            KTween.delayedCall(this, Duration, HideIntro);
        }

        private static void StartRing(KImage ring, float startScale, Color color, float duration)
        {
            ring.LocalScale = new Vector2(startScale, startScale);
            ring.Color = WithAlpha(color, 0.55f);
            ring.activeSelf = true;
            KTweenEx.scale(ring, Vector2.One, duration);
            KTweenEx.color(ring, WithAlpha(color, 0f), duration)
                .SetEase(KTweenType.easeOutQuad)
                .SetOnCompleteFunc(() => ring.activeSelf = false);
            KTweenEx.rotateAroundLocal(ring, 0.55f * duration, duration);
        }

        public void HideIntro()
        {
            _active = false;
            _blocking = false;
            activeSelf = false;
            CancelTweens();
        }

        private void CancelTweens()
        {
            KTween.Cancel(this);
            KTween.Cancel(_dim);
            KTween.Cancel(_glowImg);
            KTween.Cancel(_flash);
            KTween.Cancel(_title);
            KTween.Cancel(_sub);
            KTween.Cancel(_hint);
            for (int i = 0; i < RayCount; i++) KTween.Cancel(_rays[i]);
            for (int i = 0; i < 2; i++) KTween.Cancel(_lines[i]);
            for (int i = 0; i < RingCount; i++) KTween.Cancel(_rings[i]);
            for (int i = 0; i < BackDustCount; i++) KTween.Cancel(_backDust[i]);
            for (int i = 0; i < FrontDustCount; i++) KTween.Cancel(_frontDust[i]);
        }

        private static KTween.TweenItem TweenLabelColor(KLabel label, Color from, Color to, float duration, float delay = 0f)
        {
            label.Color = from;
            KTween.TweenItem item = KTween.AddTween(label, duration, f => label.Color = Color.LerpPrecise(from, to, f));
            if (delay > 0f) item.SetDelay(delay);
            return item;
        }

        private static void PlaceCenterStatic(KImage img, Texture2D tex, Vector2 center, float w, float h,
            float rotation)
        {
            img.Sprite = new KSprite(tex);
            img.Size = new Vector2(w, h);
            img.LocalPosition = center;
            img.LocalRotation = rotation;
            img.activeSelf = true;
        }

        private static float Frac(float v)
        {
            return v - MathF.Floor(v);
        }

        private static Color WithAlpha(Color c, float a)
        {
            return new Color(c.R, c.G, c.B, (byte)MathF.Round(Math.Clamp(a, 0f, 1f) * 255f));
        }

        public override void Dispose()
        {
            CancelTweens();
            base.Dispose();
        }
    }
}
