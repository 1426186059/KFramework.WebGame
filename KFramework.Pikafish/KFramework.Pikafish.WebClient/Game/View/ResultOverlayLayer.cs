using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    internal enum ResultOutcome
    {
        Victory,
        Defeat,
        Draw,
    }

    /// <summary>
    /// 终局弹层（胜利 / 失败 / 和棋）独立视图：全部挂在 KCanvas 下的全屏根节点上。
    /// 入场滑入、淡入、卡片标题缩放、背景光束/圆环/粒子等动画全部由 KTweenEx / KTween 驱动，
    /// 不再在 Tick 中手写时间差与缓动公式。
    /// </summary>
    internal sealed class ResultOverlayLayer : IDisposable
    {
        private const int RayCount = 10;
        private const int RingCount = 3;
        private const int BackBitCount = 26;
        private const int FrontBitCount = 14;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private readonly KCanvas _canvas;
        private readonly Texture2D _white;
        private readonly Texture2D _glow;
        private readonly Texture2D _ringTex;
        private readonly Texture2D _rayTex;
        private readonly Texture2D _fadeTex;
        private readonly IFont _body;
        private readonly Action _onRestart;
        private readonly Action _onStartScreen;

        private readonly KWidget _root;
        private readonly KWidget _panel;
        private readonly KImage _dim;
        private readonly KImage _glowFx;
        private readonly KImage[] _rays = new KImage[RayCount];
        private readonly KImage[] _rings = new KImage[RingCount];
        private readonly KImage[] _backBits = new KImage[BackBitCount];
        private readonly KImage _flash;
        private readonly KImage[] _frontBits = new KImage[FrontBitCount];
        private readonly KImage _card;
        private readonly KImage _sealImg;
        private readonly KLabel _sealLabel;
        private readonly KLabel _title;
        private readonly KLabel _sub;
        private readonly KLabel _info;
        private readonly KLabel _hint;
        private readonly KButton _btnRestart;
        private readonly KButton _btnStartScreen;
        private readonly List<KTransform> _tweenNodes = new List<KTransform>();

        private ResultOutcome _outcome;
        private bool _active;
        private Color _titleColor = UiTheme.Text;

        public bool Visible => _active;

        public ResultOverlayLayer(KCanvas canvas,
            Texture2D white, Texture2D glow, Texture2D ringTex, Texture2D rayTex, Texture2D fadeTex,
            IFont body, Action onRestart, Action onStartScreen)
        {
            _canvas = canvas;
            _white = white;
            _glow = glow;
            _ringTex = ringTex;
            _rayTex = rayTex;
            _fadeTex = fadeTex;
            _body = body;
            _onRestart = onRestart;
            _onStartScreen = onStartScreen;

            IFont titleFont = UiTheme.Font(42f, UiTheme.DisplayFont, bold: true);
            IFont sealFont = UiTheme.Font(38f, UiTheme.DisplayFont, bold: true);
            IFont subFont = UiTheme.Font(15f, UiTheme.BodyFont);
            IFont infoFont = UiTheme.Font(12f, UiTheme.BodyFont);
            IFont hintFont = UiTheme.Font(11.5f, UiTheme.BodyFont);

            // 全屏根节点：与 TestScreen 的根节点写法一致（Parent → AnchorPosition → MinMaxAnchor → AnchorOffset）。
            _root = new KWidget
            {
                Parent = canvas,
                AnchorPosition = Vector2.Zero,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                AnchorOffset = AnchorRectOffset.Zero,
                Pivot = Vector2.Zero,
                activeSelf = false,
            };

            // ---- 背景特效（KTweenEx 直接补间 KImage）----
            _dim = NewStretch(new Color(0, 0, 0, 0));
            _glowFx = NewFx(_glow, Half);
            for (int i = 0; i < RayCount; i++)
                _rays[i] = NewFx(_rayTex, new Vector2(0f, 0.5f));
            for (int i = 0; i < RingCount; i++)
                _rings[i] = NewFx(_ringTex, Half);
            for (int i = 0; i < BackBitCount; i++)
                _backBits[i] = NewFx(_glow, Half);

            // 卡片容器：整体滑入由 KTweenEx.moveLocal(_panel, ...) 驱动，子元素相对卡片中心布局。
            _panel = new KWidget
            {
                Parent = _root,
                Size = new Vector2(430f, 342f),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
            };

            // ---- 面板 / 印章 / 文本 / 按钮 ----
            _card = new KImage
            {
                Parent = _panel,
                Sprite = new KSprite(_white),
                Size = new Vector2(430, 342),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
            };
            _sealImg = new KImage
            {
                Parent = _panel,
                Sprite = new KSprite(_white),
                Size = new Vector2(78, 78),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
            };
            _sealLabel = new KLabel("胜", new Color(255, 244, 224), sealFont)
            {
                Parent = _panel,
                Size = new Vector2(78, 78),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _title = new KLabel("胜利", UiTheme.Text, titleFont)
            {
                Parent = _panel,
                Size = new Vector2(430, 64),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _sub = new KLabel(string.Empty, UiTheme.Text, subFont)
            {
                Parent = _panel,
                Size = new Vector2(430, 24),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _info = new KLabel(string.Empty, UiTheme.Muted, infoFont)
            {
                Parent = _panel,
                Size = new Vector2(430, 18),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _hint = new KLabel("Enter / N 再来一把 · Esc 返回开始界面", UiTheme.Muted, hintFont)
            {
                Parent = _panel,
                Size = new Vector2(430, 18),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };

            _btnRestart = new KButton
            {
                Parent = _panel,
                Size = new Vector2(154, 42),
                Anchor = Half,
                Pivot = Vector2.Zero,
                AnchorPosition = Vector2.Zero,
                Label = new KLabel("再来一把", new Color(255, 244, 222), body) { Alignment = TextAnchor.MiddleCenter },
            };
            _btnRestart.PointerClickEvent += (_, _) => _onRestart();
            _btnStartScreen = new KButton
            {
                Parent = _panel,
                Size = new Vector2(154, 42),
                Anchor = Half,
                Pivot = Vector2.Zero,
                AnchorPosition = Vector2.Zero,
                Label = new KLabel("返回开始界面", UiTheme.Text, body) { Alignment = TextAnchor.MiddleCenter },
            };
            _btnStartScreen.PointerClickEvent += (_, _) => _onStartScreen();
            // 弹层初始隐藏：按钮必须处于不可交互状态，避免隐藏期间仍被指针射线命中。
            _btnRestart.Interactable = false;
            _btnStartScreen.Interactable = false;

            // ---- 前景特效 ----
            _flash = NewStretch(new Color(0, 0, 0, 0));
            for (int i = 0; i < FrontBitCount; i++)
                _frontBits[i] = NewFx(_glow, Half);

            _tweenNodes.Add(_root);
            _tweenNodes.Add(_panel);
            _tweenNodes.Add(_card);
            _tweenNodes.Add(_sealImg);
            _tweenNodes.Add(_sealLabel);
            _tweenNodes.Add(_title);
            _tweenNodes.Add(_sub);
            _tweenNodes.Add(_info);
            _tweenNodes.Add(_hint);
            _tweenNodes.Add(_btnRestart);
            _tweenNodes.Add(_btnStartScreen);
            _tweenNodes.Add(_dim);
            _tweenNodes.Add(_glowFx);
            _tweenNodes.Add(_flash);
            for (int i = 0; i < RayCount; i++) _tweenNodes.Add(_rays[i]);
            for (int i = 0; i < RingCount; i++) _tweenNodes.Add(_rings[i]);
            for (int i = 0; i < BackBitCount; i++) _tweenNodes.Add(_backBits[i]);
            for (int i = 0; i < FrontBitCount; i++) _tweenNodes.Add(_frontBits[i]);
        }

        private KWidget Root => _root;

        private KImage NewFx(Texture2D tex, Vector2 pivot)
        {
            return new KImage
            {
                Parent = _root,
                Sprite = new KSprite(tex),
                Pivot = pivot,
                Color = new Color(255, 255, 255, 0),
            };
        }

        private KImage NewStretch(Color color)
        {
            return new KImage
            {
                Parent = _root,
                Sprite = new KSprite(_white),
                Color = color,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                Pivot = Vector2.Zero,
                AnchorOffset = AnchorRectOffset.Zero,
            };
        }

        public void Show(GameStatus status, Side player, int rounds, string difficultyLabel)
        {
            CancelTweens();

            ResultOutcome outcome;
            if (status.Result == GameResult.Draw)
            {
                outcome = ResultOutcome.Draw;
            }
            else
            {
                Side winner = status.Result == GameResult.Red ? Side.Red : Side.Black;
                outcome = winner == player ? ResultOutcome.Victory : ResultOutcome.Defeat;
            }

            _outcome = outcome;
            _active = true;
            switch (outcome)
            {
                case ResultOutcome.Victory:
                    _title.Text = "胜利";
                    _sealLabel.Text = "胜";
                    _titleColor = new Color(154, 98, 34);
                    break;
                case ResultOutcome.Defeat:
                    _title.Text = "失败";
                    _sealLabel.Text = "负";
                    _titleColor = new Color(159, 40, 31);
                    break;
                default:
                    _title.Text = "和棋";
                    _sealLabel.Text = "和";
                    _titleColor = new Color(47, 104, 80);
                    break;
            }
            _sub.Text = MatchModel.ResultSentence(status);
            _info.Text = $"共 {Math.Max(1, rounds)} 回合 · {difficultyLabel}";
            _root.activeSelf = true;
            _btnRestart.Interactable = false;
            _btnStartScreen.Interactable = false;

            Vector2 canvasSize = _canvas.Size;
            int viewW = Math.Max(1, (int)MathF.Round(canvasSize.X));
            int viewH = Math.Max(1, (int)MathF.Round(canvasSize.Y));
            int cw = Math.Min(430, Math.Max(260, viewW - 28));
            const int ch = 342;
            float chHalf = ch * 0.5f;
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            float minDim = MathF.Min(viewW, viewH);
            bool victory = outcome == ResultOutcome.Victory;
            bool defeat = outcome == ResultOutcome.Defeat;

            // ---- 配色（胜利 / 失败 / 和棋三套主题）----
            Color dimCol, glowCol, rayCol, ringCol, flashCol;
            float dimAlpha, glowAlpha, rayAlpha, ringAlpha;
            if (victory)
            {
                dimCol = new Color(28, 17, 9); dimAlpha = 0.58f;
                glowCol = new Color(255, 190, 92); glowAlpha = 0.34f;
                rayCol = new Color(255, 205, 120); rayAlpha = 0.14f;
                ringCol = new Color(255, 205, 120); ringAlpha = 0.42f;
                flashCol = new Color(255, 240, 200);
            }
            else if (defeat)
            {
                dimCol = new Color(14, 10, 10); dimAlpha = 0.70f;
                glowCol = new Color(150, 32, 25); glowAlpha = 0.30f;
                rayCol = new Color(170, 40, 30); rayAlpha = 0.055f;
                ringCol = new Color(200, 54, 42); ringAlpha = 0.30f;
                flashCol = new Color(255, 86, 64);
            }
            else
            {
                dimCol = new Color(14, 20, 17); dimAlpha = 0.56f;
                glowCol = new Color(96, 156, 128); glowAlpha = 0.26f;
                rayCol = new Color(120, 190, 160); rayAlpha = 0.06f;
                ringCol = new Color(110, 180, 150); ringAlpha = 0.26f;
                flashCol = new Color(190, 236, 214);
            }

            // ---- 背景：遮罩淡入、辉光缩放淡入 + 呼吸、光束旋转、圆环扩散、飘散粒子 ----
            _dim.activeSelf = true;
            _dim.Color = WithAlpha(dimCol, 0f);
            KTweenEx.color(_dim, WithAlpha(dimCol, dimAlpha), 0.30f);

            _glowFx.activeSelf = true;
            _glowFx.Sprite = new KSprite(_glow);
            _glowFx.Size = new Vector2(minDim * 1.45f, minDim * 1.45f);
            _glowFx.LocalPosition = new Vector2(cx, cy - 10f);
            _glowFx.LocalRotation = 0f;
            _glowFx.LocalScale = new Vector2(0.9f, 0.9f);
            _glowFx.Color = WithAlpha(glowCol, 0f);
            KTweenEx.scale(_glowFx, Vector2.One, 0.42f).SetEase(KTweenType.easeOutCubic);
            KTweenEx.color(_glowFx, WithAlpha(glowCol, glowAlpha), 0.30f);
            KTween.delayedCall(_glowFx, 0.30f, () =>
            {
                if (!_active) return;
                KTweenEx.color(_glowFx, WithAlpha(glowCol, glowAlpha * 0.84f), 0.5f)
                    .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
            });

            float raySpeed = defeat ? 0.05f : 0.10f;
            float rayPeriod = MathF.PI * 2f / raySpeed;
            for (int i = 0; i < RayCount; i++)
            {
                float dirSign = (i % 2 == 0) ? 1f : -1f;
                float baseRot = i * (MathF.PI * 2f / RayCount);
                float len = minDim * (1.12f + 0.08f * (i % 3));
                float width = 84f + 26f * (i % 4);
                KImage ray = _rays[i];
                ray.Sprite = new KSprite(_rayTex);
                ray.Size = new Vector2(len, width);
                ray.LocalPosition = new Vector2(cx, cy - 6f);
                ray.LocalRotation = baseRot;
                ray.LocalScale = new Vector2(0.86f, 0.86f);
                ray.Color = WithAlpha(rayCol, 0f);
                ray.activeSelf = true;
                KTweenEx.scale(ray, Vector2.One, 0.42f).SetEase(KTweenType.easeOutCubic);
                KTweenEx.color(ray, WithAlpha(rayCol, rayAlpha * 0.86f), 0.30f);
                KTweenEx.rotateAroundLocal(ray, dirSign * MathF.PI * 2f, rayPeriod).SetLoop(-1);
            }

            float ringDurBase = victory ? 1.7f : defeat ? 2.2f : 2.6f;
            float ringRotSpeed = defeat ? -0.35f : 0.45f;
            float ringExtra = minDim * (victory ? 0.62f : 0.50f);
            for (int i = 0; i < RingCount; i++)
            {
                KImage ring = _rings[i];
                KTween.Cancel(ring);
                ring.activeSelf = false;
                int ri = i;
                float baseRadius = cw * (0.34f + ri * 0.05f);
                float ringDur = ringDurBase + ri * 0.5f;
                float delay = ri * 0.16f;
                if (delay > 0f)
                    KTween.delayedCall(ring, delay, () => StartResultRing(ring, ri, baseRadius, ringExtra, ringCol, ringAlpha, ringDur, ringRotSpeed, cx, cy));
                else
                    StartResultRing(ring, ri, baseRadius, ringExtra, ringCol, ringAlpha, ringDur, ringRotSpeed, cx, cy);
            }

            for (int i = 0; i < BackBitCount; i++) StartBackBit(i, victory, defeat, viewW, viewH);
            for (int i = 0; i < FrontBitCount; i++) StartFrontBit(i, victory, defeat, viewW, viewH);

            // ---- 开场闪白 ----
            _flash.activeSelf = true;
            _flash.Color = WithAlpha(flashCol, victory ? 0.34f : defeat ? 0.28f : 0.24f);
            KTweenEx.color(_flash, WithAlpha(flashCol, 0f), 0.30f).SetEase(KTweenType.easeOutQuad);

            // ---- 卡片容器：整体从下方 26px 滑入 ----
            _panel.Size = new Vector2(cw, ch);
            _panel.LocalScale = Vector2.One;
            _panel.AnchorPosition = Vector2.Zero;
            Vector2 panelTarget = _panel.LocalPosition;
            _panel.LocalPosition = panelTarget + new Vector2(0f, 26f);
            KTweenEx.moveLocal(_panel, panelTarget, 0.42f).SetEase(KTweenType.easeOutCubic);

            // ---- 面板 / 印章 / 文本 ----
            UiTheme.AnchorPanel(_card, Vector2.Zero, cw, ch, 20);
            _card.Color = new Color(255, 255, 255, 0);
            KTweenEx.color(_card, Color.White, 0.30f);

            float sealY = -chHalf + 65f;
            UiTheme.AnchorSeal(_sealImg, new Vector2(0f, sealY), 78, 78, 18, Color.White);
            _sealImg.Color = new Color(255, 255, 255, 0);
            KTweenEx.color(_sealImg, Color.White, 0.30f);
            _sealLabel.Size = new Vector2(78, 78);
            _sealLabel.AnchorPosition = new Vector2(0f, sealY);
            TweenLabelColor(_sealLabel, new Color(255, 244, 224, 0), new Color(255, 244, 224, 255), 0.30f);

            float titleScale = 0.86f;
            _title.Size = new Vector2(cw, 64);
            _title.AnchorPosition = new Vector2(0f, -chHalf + 144f);
            _title.LocalScale = new Vector2(titleScale, titleScale);
            KTweenEx.scale(_title, Vector2.One, 0.42f).SetEase(KTweenType.easeOutCubic);
            TweenLabelColor(_title,
                new Color((int)_titleColor.R, (int)_titleColor.G, (int)_titleColor.B, 0),
                new Color((int)_titleColor.R, (int)_titleColor.G, (int)_titleColor.B, 255), 0.30f);

            _sub.Size = new Vector2(cw, 24);
            _sub.AnchorPosition = new Vector2(0f, -chHalf + 192f);
            TweenLabelColor(_sub,
                new Color((int)UiTheme.Text.R, (int)UiTheme.Text.G, (int)UiTheme.Text.B, 0),
                new Color((int)UiTheme.Text.R, (int)UiTheme.Text.G, (int)UiTheme.Text.B, 255), 0.30f);

            Color mutedFrom = new Color((int)UiTheme.Muted.R, (int)UiTheme.Muted.G, (int)UiTheme.Muted.B, 0);
            Color mutedTo = new Color((int)UiTheme.Muted.R, (int)UiTheme.Muted.G, (int)UiTheme.Muted.B, 220);
            _info.Size = new Vector2(cw, 18);
            _info.AnchorPosition = new Vector2(0f, -chHalf + 215f);
            TweenLabelColor(_info, mutedFrom, mutedTo, 0.30f);

            _hint.Size = new Vector2(cw, 18);
            _hint.AnchorPosition = new Vector2(0f, -chHalf + 311f);
            TweenLabelColor(_hint, mutedFrom, mutedTo, 0.30f);

            // ---- 按钮：随卡片滑入；0.18s 后启用交互 ----
            int bw = (int)MathF.Min(154f, (cw - 28f) / 2f);
            int gap = 14;
            int total = bw * 2 + gap;
            float buttonY = -chHalf + 238f;
            float bx = -total * 0.5f;
            ApplyButton(_btnRestart, new Vector2(bx, buttonY), bw, 42, true, 11);
            ApplyButton(_btnStartScreen, new Vector2(bx + bw + gap, buttonY), bw, 42, false, 10);
            SetStates(_btnRestart, Color.White, new Color(255, 247, 240),
                new Color(226, 208, 196), new Color(225, 215, 205, 150));
            SetStates(_btnStartScreen, new Color(240, 232, 218), Color.White,
                new Color(206, 190, 172), new Color(228, 220, 208, 120));
            KTween.delayedCall(_panel, 0.18f, () =>
            {
                if (!_active) return;
                _btnRestart.Interactable = true;
                _btnStartScreen.Interactable = true;
            });
        }

        public void Hide()
        {
            _active = false;
            CancelTweens();
            _root.activeSelf = false;
            _btnRestart.Interactable = false;
            _btnStartScreen.Interactable = false;
        }

        public void Dispose()
        {
            CancelTweens();
            _btnRestart.Unregister();
            _btnStartScreen.Unregister();
            Root.Parent = null;
        }

        private void CancelTweens()
        {
            for (int i = 0; i < _tweenNodes.Count; i++)
                KTween.Cancel(_tweenNodes[i]);
        }

        private void StartResultRing(KImage ring, int index, float baseRadius, float extraRadius,
            Color ringCol, float ringAlpha, float duration, float rotSpeed, float cx, float cy)
        {
            if (!_active) return;
            float finalRadius = baseRadius + extraRadius;
            float finalHalf = finalRadius / 0.93f;
            float startRatio = baseRadius / finalRadius;
            ring.Sprite = new KSprite(_ringTex);
            ring.Size = new Vector2(finalHalf * 2f, finalHalf * 2f);
            ring.LocalPosition = new Vector2(cx, cy);
            ring.LocalRotation = index * 0.9f;
            ring.LocalScale = new Vector2(startRatio, startRatio);
            ring.Color = WithAlpha(ringCol, ringAlpha);
            ring.activeSelf = true;
            KTweenEx.scale(ring, Vector2.One, duration).SetLoop(-1);
            KTweenEx.color(ring, WithAlpha(ringCol, 0f), duration).SetEase(KTweenType.easeOutQuad).SetLoop(-1);
            float period = MathF.PI * 2f / MathF.Abs(rotSpeed);
            float dir = rotSpeed >= 0f ? 1f : -1f;
            KTweenEx.rotateAroundLocal(ring, dir * MathF.PI * 2f, period).SetLoop(-1);
        }

        /// <summary>初始化粒子基础外观：贴图/尺寸/透明起点，并挂上淡入颜色补间与缩放闪烁（KTweenEx）。</summary>
        private static void SetupResultBit(KImage bit, Texture2D tex, Vector2 size, Color color, float alphaPeak,
            float scaleStart, float scaleHalfPeriod)
        {
            bit.Sprite = new KSprite(tex);
            bit.Size = size;
            bit.LocalScale = new Vector2(scaleStart, scaleStart);
            bit.Color = WithAlpha(color, 0f);
            bit.activeSelf = true;
            KTweenEx.color(bit, WithAlpha(color, alphaPeak), 0.30f);
            KTweenEx.scale(bit, Vector2.One, scaleHalfPeriod).SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
        }

        private void StartBackBit(int i, bool victory, bool defeat, int viewW, int viewH)
        {
            KImage bit = _backBits[i];
            int idx = i;
            float seedX = Frac(idx * 0.618f + 0.27f);
            float seedY = Frac(idx * 0.377f + 0.61f);
            float seedS = Frac(idx * 0.283f + 0.53f);
            if (victory)
            {
                float sp = 65f + seedS * 95f;
                float cycle = viewH + 140f;
                float period = cycle / sp;
                bool streak = idx % 3 == 1;
                Color c = idx % 5 == 0 ? new Color(255, 236, 198)
                    : idx % 5 == 1 ? new Color(214, 164, 93)
                    : idx % 5 == 2 ? new Color(255, 214, 130)
                    : idx % 5 == 3 ? new Color(206, 72, 52) : new Color(240, 214, 170);
                float sz = 9f + (idx % 4) * 4f;
                SetupResultBit(bit, streak ? _fadeTex : _glow,
                    streak ? new Vector2(22f + (idx % 4) * 6f, 5f) : new Vector2(sz, sz),
                    c, 0.85f * 0.86f, 0.82f, 0.24f + seedS * 0.5f);
                int spinCycles = Math.Max(1, (int)MathF.Round((1.6f + seedS * 2.6f) * period / (MathF.PI * 2f)));
                float spinOmega = ((idx % 2 == 0) ? 1f : -1f) * spinCycles * MathF.PI * 2f / period;
                float swayOmega = (1 + (idx % 2)) * MathF.PI * 2f / period;
                bit.LocalRotation = streak ? idx : 0f;
                KTween.AddTween(bit, period, f =>
                {
                    if (!_active) return;
                    float age = f * period;
                    float y = ((age * sp + seedY * cycle) % cycle) - 60f;
                    float x = seedX * viewW + MathF.Sin(age * swayOmega + idx) * 34f;
                    bit.LocalPosition = new Vector2(x, y);
                    if (streak) bit.LocalRotation = age * spinOmega + idx;
                }).SetLoop(-1);
                bit.LocalPosition = new Vector2(
                    seedX * viewW + MathF.Sin(idx) * 34f,
                    (seedY * cycle) % cycle - 60f);
            }
            else if (defeat)
            {
                float sp = 24f + seedS * 46f;
                float cycle = viewH + 120f;
                float period = cycle / sp;
                Color c = idx % 4 == 0 ? new Color(210, 86, 58)
                    : idx % 4 == 1 ? new Color(150, 118, 96)
                    : idx % 4 == 2 ? new Color(108, 92, 84) : new Color(176, 52, 38);
                float sz = 8f + (idx % 4) * 5f;
                SetupResultBit(bit, _glow, new Vector2(sz, sz), c, 0.70f * 0.625f, 0.82f, 0.24f + seedS * 0.5f);
                float swayOmega = Math.Max(1, (int)MathF.Round((0.5f + seedS * 0.6f) * period / (MathF.PI * 2f))) * MathF.PI * 2f / period;
                bit.LocalRotation = 0f;
                KTween.AddTween(bit, period, f =>
                {
                    if (!_active) return;
                    float age = f * period;
                    float y = viewH + 40f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(age * swayOmega + idx * 1.7f) * 44f;
                    bit.LocalPosition = new Vector2(x, y);
                }).SetLoop(-1);
                bit.LocalPosition = new Vector2(
                    seedX * viewW + MathF.Sin(idx * 1.7f) * 44f,
                    viewH + 40f - (seedY * cycle) % cycle);
            }
            else
            {
                float sp = 22f + seedS * 34f;
                float cycle = viewH + 140f;
                float period = cycle / sp;
                Color c = idx % 4 == 0 ? new Color(190, 224, 204)
                    : idx % 4 == 1 ? new Color(120, 176, 148)
                    : idx % 4 == 2 ? new Color(224, 206, 160) : new Color(150, 196, 168);
                float sz = 10f + (idx % 4) * 5f;
                SetupResultBit(bit, _glow, new Vector2(sz, sz), c, 0.62f * 0.675f, 0.82f, 0.24f + seedS * 0.5f);
                float swayOmega = Math.Max(1, (int)MathF.Round((0.55f + seedS * 0.5f) * period / (MathF.PI * 2f))) * MathF.PI * 2f / period;
                bit.LocalRotation = 0f;
                KTween.AddTween(bit, period, f =>
                {
                    if (!_active) return;
                    float age = f * period;
                    float y = viewH + 50f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(age * swayOmega + idx * 2.3f) * 50f;
                    bit.LocalPosition = new Vector2(x, y);
                }).SetLoop(-1);
                bit.LocalPosition = new Vector2(
                    seedX * viewW + MathF.Sin(idx * 2.3f) * 50f,
                    viewH + 50f - (seedY * cycle) % cycle);
            }
        }

        private void StartFrontBit(int i, bool victory, bool defeat, int viewW, int viewH)
        {
            KImage bit = _frontBits[i];
            int idx = i;
            float seedX = Frac(idx * 0.463f + 0.07f);
            float seedY = Frac(idx * 0.271f + 0.13f);
            float seedS = Frac(idx * 0.719f + 0.33f);
            if (victory)
            {
                float sp = 34f + seedS * 44f;
                float cycle = viewH + 100f;
                float period = cycle / sp;
                bool streak = idx % 3 == 0;
                Color c = idx % 3 == 0 ? new Color(255, 244, 214)
                    : idx % 3 == 1 ? new Color(255, 216, 140) : new Color(255, 232, 196);
                float sz = 9f + (idx % 3) * 4f;
                SetupResultBit(bit, streak ? _fadeTex : _glow,
                    streak ? new Vector2(18f + (idx % 4) * 5f, 4f) : new Vector2(sz, sz),
                    c, (0.40f + 0.60f * 0.5f) * 0.9f, 0.85f, 0.18f + seedS * 0.32f);
                int spinCycles = Math.Max(1, (int)MathF.Round((2.4f + seedS * 2.8f) * period / (MathF.PI * 2f)));
                float spinOmega = ((idx % 2 == 0) ? 1f : -1f) * spinCycles * MathF.PI * 2f / period;
                float swayOmega = Math.Max(1, (int)MathF.Round((1.1f + seedS) * period / (MathF.PI * 2f))) * MathF.PI * 2f / period;
                bit.LocalRotation = streak ? idx : 0f;
                KTween.AddTween(bit, period, f =>
                {
                    if (!_active) return;
                    float age = f * period;
                    float y = ((age * sp + seedY * cycle) % cycle) - 40f;
                    float x = seedX * viewW + MathF.Sin(age * swayOmega + idx * 1.3f) * 38f;
                    bit.LocalPosition = new Vector2(x, y);
                    if (streak) bit.LocalRotation = age * spinOmega + idx;
                }).SetLoop(-1);
                bit.LocalPosition = new Vector2(
                    seedX * viewW + MathF.Sin(idx * 1.3f) * 38f,
                    (seedY * cycle) % cycle - 40f);
            }
            else if (defeat)
            {
                float sp = 18f + seedS * 30f;
                float cycle = viewH + 100f;
                float period = cycle / sp;
                Color c = idx % 2 == 0 ? new Color(220, 96, 64) : new Color(160, 124, 102);
                float sz = 7f + (idx % 3) * 4f;
                SetupResultBit(bit, _glow, new Vector2(sz, sz), c, (0.3f + 0.7f * 0.5f) * 0.60f, 0.85f, 0.18f + seedS * 0.32f);
                float swayOmega = Math.Max(1, (int)MathF.Round((0.7f + seedS) * period / (MathF.PI * 2f))) * MathF.PI * 2f / period;
                bit.LocalRotation = 0f;
                KTween.AddTween(bit, period, f =>
                {
                    if (!_active) return;
                    float age = f * period;
                    float y = viewH + 30f - ((age * sp + seedY * cycle) % cycle) + (seedY - 0.5f) * 60f;
                    float x = seedX * viewW + MathF.Sin(age * swayOmega + idx * 2.1f) * 40f;
                    bit.LocalPosition = new Vector2(x, y);
                }).SetLoop(-1);
                bit.LocalPosition = new Vector2(
                    seedX * viewW + MathF.Sin(idx * 2.1f) * 40f,
                    viewH + 30f - (seedY * cycle) % cycle + (seedY - 0.5f) * 60f);
            }
            else
            {
                float sp = 16f + seedS * 24f;
                float cycle = viewH + 100f;
                float period = cycle / sp;
                Color c = idx % 3 == 0 ? new Color(214, 236, 222)
                    : idx % 3 == 1 ? new Color(140, 190, 164) : new Color(230, 212, 168);
                float sz = 8f + (idx % 3) * 4f;
                SetupResultBit(bit, _glow, new Vector2(sz, sz), c, (0.3f + 0.7f * 0.5f) * 0.60f, 0.85f, 0.18f + seedS * 0.32f);
                float swayOmega = Math.Max(1, (int)MathF.Round((0.8f + seedS * 0.6f) * period / (MathF.PI * 2f))) * MathF.PI * 2f / period;
                bit.LocalRotation = 0f;
                KTween.AddTween(bit, period, f =>
                {
                    if (!_active) return;
                    float age = f * period;
                    float y = viewH + 30f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(age * swayOmega + idx * 1.7f) * 44f;
                    bit.LocalPosition = new Vector2(x, y);
                }).SetLoop(-1);
                bit.LocalPosition = new Vector2(
                    seedX * viewW + MathF.Sin(idx * 1.7f) * 44f,
                    viewH + 30f - (seedY * cycle) % cycle);
            }
        }

        private static void ApplyButton(KButton b, Vector2 offset, int w, int h, bool primary, int radius)
        {
            if (w <= 0 || h <= 0) return;
            Texture2D tex = primary
                ? UiTheme.PrimaryButtonTexture(radius)
                : UiTheme.RoundTexture(w, h, radius, UiTheme.PanelSolid, UiTheme.Line);
            if (!ReferenceEquals(b.Sprite.Texture, tex)) b.Sprite = new KSprite(tex);
            b.Size = new Vector2(w, h);
            b.Anchor = Half;
            b.Pivot = Vector2.Zero;
            b.AnchorPosition = offset;
        }

        private static void SetStates(KButton b, Color normal, Color highlight, Color pressed, Color disabled)
        {
            b.NormalColor = normal;
            b.HighlightedColor = highlight;
            b.PressedColor = pressed;
            b.DisabledColor = disabled;
        }

        private static float Frac(float v) => v - MathF.Floor(v);

        private static Color WithAlpha(Color c, float a)
            => new Color(c.R, c.G, c.B, (byte)MathF.Round(Math.Clamp(a, 0f, 1f) * 255f));

        /// <summary>KLabel 颜色补间（KTweenEx.color 仅提供 KImage 重载）。</summary>
        private static KTween.TweenItem TweenLabelColor(KLabel label, Color from, Color to, float duration, float delay = 0f)
        {
            label.Color = from;
            KTween.TweenItem item = KTween.AddTween(label, duration, f => label.Color = Color.LerpPrecise(from, to, f));
            if (delay > 0f) item.SetDelay(delay);
            return item;
        }
    }
}
