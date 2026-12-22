using KFramework.Pikafish.WebClient2.Game.Model;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;

namespace KFramework.Pikafish.WebClient2.Game.View
{
    internal enum ResultOutcome
    {
        Victory,
        Defeat,
        Draw,
    }

    /// <summary>
    /// 终局弹层（胜利 / 失败 / 和棋）独立视图：全部挂在 KCanvas 下的全屏根节点上。
    /// 锚点用法与 KFramework.Example.Mario 的 TestScreen / Unity RectTransform 一一对应：
    /// Anchor 决定父矩形上的挂点，Pivot 决定自身缩放/旋转中心，AnchorPosition 是挂点相对锚矩形的偏移。
    /// </summary>
    internal sealed class ResultOverlayLayer : IDisposable
    {
        private const int RayCount = 10;
        private const int RingCount = 3;
        private const int BackBitCount = 26;
        private const int FrontBitCount = 14;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private readonly Texture2D _white;
        private readonly Texture2D _glow;
        private readonly Texture2D _ringTex;
        private readonly Texture2D _rayTex;
        private readonly Texture2D _fadeTex;
        private readonly IFont _body;
        private readonly Action _onRestart;
        private readonly Action _onStartScreen;

        private readonly KWidget _root;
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

        private ResultOutcome _outcome;
        private bool _active;
        private float _start = -10f;
        private Color _titleColor = UiTheme.Text;

        public bool Visible => _active;

        public ResultOverlayLayer(KCanvas canvas,
            Texture2D white, Texture2D glow, Texture2D ringTex, Texture2D rayTex, Texture2D fadeTex,
            IFont body, Action onRestart, Action onStartScreen)
        {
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

            // ---- 背景特效 ----
            _dim = NewStretch(new Color(0, 0, 0, 0));
            _glowFx = NewFx(_glow, Half);
            for (int i = 0; i < RayCount; i++)
                _rays[i] = NewFx(_rayTex, new Vector2(0f, 0.5f));
            for (int i = 0; i < RingCount; i++)
                _rings[i] = NewFx(_ringTex, Half);
            for (int i = 0; i < BackBitCount; i++)
                _backBits[i] = NewFx(_glow, Half);

            // ---- 面板 / 印章 / 文本 / 按钮 ----
            _card = new KImage
            {
                Parent = _root,
                Sprite = new KSprite(_white),
                Size = new Vector2(430, 342),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
            };
            _sealImg = new KImage
            {
                Parent = _root,
                Sprite = new KSprite(_white),
                Size = new Vector2(78, 78),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
            };
            _sealLabel = new KLabel("胜", new Color(255, 244, 224), sealFont)
            {
                Parent = _root,
                Size = new Vector2(78, 78),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _title = new KLabel("胜利", UiTheme.Text, titleFont)
            {
                Parent = _root,
                Size = new Vector2(430, 64),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _sub = new KLabel(string.Empty, UiTheme.Text, subFont)
            {
                Parent = _root,
                Size = new Vector2(430, 24),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _info = new KLabel(string.Empty, UiTheme.Muted, infoFont)
            {
                Parent = _root,
                Size = new Vector2(430, 18),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };
            _hint = new KLabel("Enter / N 再来一把 · Esc 返回开始界面", UiTheme.Muted, hintFont)
            {
                Parent = _root,
                Size = new Vector2(430, 18),
                Anchor = Half,
                Pivot = Half,
                AnchorPosition = Vector2.Zero,
                Alignment = TextAnchor.MiddleCenter,
            };

            _btnRestart = new KButton
            {
                Parent = _root,
                Size = new Vector2(154, 42),
                Anchor = Half,
                Pivot = Vector2.Zero,
                AnchorPosition = Vector2.Zero,
                Label = new KLabel("再来一把", new Color(255, 244, 222), body) { Alignment = TextAnchor.MiddleCenter },
            };
            _btnRestart.PointerClickEvent += (_, _) => _onRestart();
            _btnStartScreen = new KButton
            {
                Parent = _root,
                Size = new Vector2(154, 42),
                Anchor = Half,
                Pivot = Vector2.Zero,
                AnchorPosition = Vector2.Zero,
                Label = new KLabel("返回开始界面", UiTheme.Text, body) { Alignment = TextAnchor.MiddleCenter },
            };
            _btnStartScreen.PointerClickEvent += (_, _) => _onStartScreen();

            // ---- 前景特效 ----
            _flash = NewStretch(new Color(0, 0, 0, 0));
            for (int i = 0; i < FrontBitCount; i++)
                _frontBits[i] = NewFx(_glow, Half);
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

        public void Show(GameStatus status, Side player, int rounds, string difficultyLabel, float now)
        {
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
            _start = now;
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
        }

        public void Hide()
        {
            _active = false;
            _root.activeSelf = false;
            _btnRestart.Interactable = false;
            _btnStartScreen.Interactable = false;
        }

        public void Dispose()
        {
            _btnRestart.Unregister();
            _btnStartScreen.Unregister();
            Root.Parent = null;
        }

        public void Tick(float now, int viewW, int viewH)
        {
            if (!_active)
            {
                _btnRestart.Interactable = false;
                _btnStartScreen.Interactable = false;
                return;
            }
            _root.activeSelf = true;
            float age = now - _start;

            float ease = age / 0.42f;
            if (ease < 0f) ease = 0f;
            if (ease > 1f) ease = 1f;
            float inv = 1f - ease;
            ease = 1f - inv * inv * inv;
            float slide = (1f - ease) * 26f;

            float fade = age / 0.30f;
            if (fade < 0f) fade = 0f;
            if (fade > 1f) fade = 1f;

            int cw = Math.Min(430, Math.Max(260, viewW - 28));
            int ch = 342;
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            float cardCenterY = cy + slide;

            TickFx(now, age, viewW, viewH, cx, cardCenterY, cw, ch, ease, fade);

            Color cardColor = new Color(255, 255, 255, (int)MathF.Round(fade * 255f));
            UiTheme.AnchorPanel(_card, new Vector2(0f, slide), cw, ch, 20, cardColor);
            float sealY = slide - ch * 0.5f + 65f;
            UiTheme.AnchorSeal(_sealImg, new Vector2(0f, sealY), 78, 78, 18, cardColor);

            _sealLabel.Size = new Vector2(78, 78);
            _sealLabel.AnchorPosition = new Vector2(0f, sealY);
            _sealLabel.Color = new Color(255, 244, 224, (int)MathF.Round(fade * 255f));

            float titleScale = 0.86f + 0.14f * ease;
            _title.Size = new Vector2(cw, 64);
            _title.LocalScale = new Vector2(titleScale, titleScale);
            _title.AnchorPosition = new Vector2(0f, slide - ch * 0.5f + 144f);
            _title.Color = new Color((int)_titleColor.R, (int)_titleColor.G,
                (int)_titleColor.B, (int)MathF.Round(fade * 255f));

            Color subColor = new Color((int)UiTheme.Text.R, (int)UiTheme.Text.G, (int)UiTheme.Text.B,
                (int)MathF.Round(fade * 255f));
            Color mutedColor = new Color((int)UiTheme.Muted.R, (int)UiTheme.Muted.G, (int)UiTheme.Muted.B,
                (int)MathF.Round(fade * 220f));
            _sub.Size = new Vector2(cw, 24);
            _sub.AnchorPosition = new Vector2(0f, slide - ch * 0.5f + 192f);
            _sub.Color = subColor;
            _info.Size = new Vector2(cw, 18);
            _info.AnchorPosition = new Vector2(0f, slide - ch * 0.5f + 215f);
            _info.Color = mutedColor;
            _hint.Size = new Vector2(cw, 18);
            _hint.AnchorPosition = new Vector2(0f, slide - ch * 0.5f + 311f);
            _hint.Color = mutedColor;

            int bw = (int)MathF.Min(154f, (cw - 28f) / 2f);
            int gap = 14;
            int total = bw * 2 + gap;
            float buttonY = slide - ch * 0.5f + 238f;
            float bx = -total * 0.5f;
            ApplyButton(_btnRestart, new Vector2(bx, buttonY), bw, 42, true, 11);
            ApplyButton(_btnStartScreen, new Vector2(bx + bw + gap, buttonY), bw, 42, false, 10);
            SetStates(_btnRestart, Color.White, new Color(255, 247, 240),
                new Color(226, 208, 196), new Color(225, 215, 205, 150));
            SetStates(_btnStartScreen, new Color(240, 232, 218), Color.White,
                new Color(206, 190, 172), new Color(228, 220, 208, 120));
            bool buttonsOn = age > 0.18f;
            _btnRestart.Interactable = buttonsOn;
            _btnStartScreen.Interactable = buttonsOn;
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

        private static void PlaceCenter(KImage img, Texture2D tex, Vector2 center, float w, float h,
            float rotation, Color color)
        {
            img.Sprite = new KSprite(tex);
            img.Size = new Vector2(w, h);
            img.LocalPosition = center;
            img.LocalRotation = rotation;
            img.Color = color;
            img.activeSelf = true;
        }

        private void TickFx(float now, float age, int viewW, int viewH,
            float cardCx, float cardCy, int cw, int ch, float ease, float fade)
        {
            float cx = cardCx;
            float cy = cardCy;
            float minDim = MathF.Min(viewW, viewH);
            bool victory = _outcome == ResultOutcome.Victory;
            bool defeat = _outcome == ResultOutcome.Defeat;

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

            _dim.Color = WithAlpha(dimCol, dimAlpha * fade);

            float pulse = 0.84f + 0.16f * MathF.Sin(now * (victory ? 2.2f : defeat ? 1.4f : 1.7f));
            float glowSize = minDim * 1.45f * (0.9f + 0.1f * ease);
            PlaceCenter(_glowFx, _glow, new Vector2(cx, cy - 10f), glowSize, glowSize, 0f,
                WithAlpha(glowCol, glowAlpha * fade * pulse));

            for (int i = 0; i < RayCount; i++)
            {
                float dirSign = (i % 2 == 0) ? 1f : -1f;
                float rot = i * (MathF.PI * 2f / RayCount) + now * (defeat ? 0.05f : 0.10f) * dirSign;
                float len = minDim * (1.12f + 0.08f * (i % 3)) * (0.86f + 0.14f * ease);
                float width = 84f + 26f * (i % 4);
                float a = rayAlpha * fade * (0.72f + 0.28f * MathF.Sin(now * 1.3f + i * 0.9f));
                PlaceCenter(_rays[i], _rayTex, new Vector2(cx, cy - 6f), len, width, rot,
                    WithAlpha(rayCol, a));
            }

            for (int i = 0; i < RingCount; i++)
            {
                KImage ring = _rings[i];
                float t = age - i * 0.16f;
                if (t <= 0f) { ring.activeSelf = false; continue; }
                float dur = (victory ? 1.7f : defeat ? 2.2f : 2.6f) + i * 0.5f;
                float k = (t % dur) / dur;
                float radius = cw * (0.34f + i * 0.05f) + k * minDim * (victory ? 0.62f : 0.50f);
                float half = radius / 0.93f;
                float a = ringAlpha * fade * MathF.Pow(1f - k, 1.5f) * Math.Clamp(k * 12f, 0f, 1f);
                ring.activeSelf = true;
                ring.Size = new Vector2(half * 2f, half * 2f);
                ring.LocalPosition = new Vector2(cx, cy);
                ring.LocalRotation = now * (defeat ? -0.35f : 0.45f) + i * 0.9f;
                ring.Color = WithAlpha(ringCol, a);

            }

            for (int i = 0; i < BackBitCount; i++)
            {
                KImage bit = _backBits[i];
                float seedX = Frac(i * 0.618f + 0.27f);
                float seedY = Frac(i * 0.377f + 0.61f);
                float seedS = Frac(i * 0.283f + 0.53f);
                if (victory)
                {
                    float sp = 65f + seedS * 95f;
                    float cycle = viewH + 140f;
                    float y = ((age * sp + seedY * cycle) % cycle) - 60f;
                    float x = seedX * viewW + MathF.Sin(now * (0.9f + seedX) + i) * 34f;
                    float spin = now * (1.6f + seedS * 2.6f) * (i % 2 == 0 ? 1f : -1f) + i;
                    bool streak = i % 3 == 1;
                    Color c = i % 5 == 0 ? new Color(255, 236, 198)
                        : i % 5 == 1 ? new Color(214, 164, 93)
                        : i % 5 == 2 ? new Color(255, 214, 130)
                        : i % 5 == 3 ? new Color(206, 72, 52) : new Color(240, 214, 170);
                    float tw = 0.72f + 0.28f * MathF.Sin(now * 3.1f + i * 1.3f);
                    float sz = 9f + (i % 4) * 4f;
                    bit.Sprite = new KSprite(streak ? _fadeTex : _glow);
                    bit.Size = streak ? new Vector2(22f + (i % 4) * 6f, 5f) : new Vector2(sz, sz);
                    bit.LocalRotation = streak ? spin : 0f;
                    bit.LocalPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.85f * fade * tw);
                    bit.activeSelf = true;
                }
                else if (defeat)
                {
                    float sp = 24f + seedS * 46f;
                    float cycle = viewH + 120f;
                    float y = viewH + 40f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(now * (0.5f + seedS * 0.6f) + i * 1.7f) * 44f - age * 7f * (0.4f + seedS);
                    float sz = 8f + (i % 4) * 5f;
                    Color c = i % 4 == 0 ? new Color(210, 86, 58)
                        : i % 4 == 1 ? new Color(150, 118, 96)
                        : i % 4 == 2 ? new Color(108, 92, 84) : new Color(176, 52, 38);
                    float ember = 0.25f + 0.75f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.3f + seedS) + i * 2.1f), 2f);
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.LocalPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.70f * fade * ember);
                    bit.activeSelf = true;
                }
                else
                {
                    float sp = 22f + seedS * 34f;
                    float cycle = viewH + 140f;
                    float y = viewH + 50f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(now * (0.55f + seedS * 0.5f) + i * 2.3f) * 50f;
                    float sz = 10f + (i % 4) * 5f;
                    Color c = i % 4 == 0 ? new Color(190, 224, 204)
                        : i % 4 == 1 ? new Color(120, 176, 148)
                        : i % 4 == 2 ? new Color(224, 206, 160) : new Color(150, 196, 168);
                    float tw = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.2f + seedS * 1.4f) + i * 1.5f), 2f);
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.LocalPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.62f * fade * tw);
                    bit.activeSelf = true;
                }
            }

            float fa = age < 0.30f ? MathF.Pow(1f - age / 0.30f, 2f) : 0f;
            _flash.Color = WithAlpha(flashCol, fa * (victory ? 0.34f : defeat ? 0.28f : 0.24f));

            for (int i = 0; i < FrontBitCount; i++)
            {
                KImage bit = _frontBits[i];
                float seedX = Frac(i * 0.463f + 0.07f);
                float seedY = Frac(i * 0.271f + 0.13f);
                float seedS = Frac(i * 0.719f + 0.33f);
                if (victory)
                {
                    float sp = 34f + seedS * 44f;
                    float cycle = viewH + 100f;
                    float y = ((age * sp + seedY * cycle) % cycle) - 40f;
                    float x = seedX * viewW + MathF.Sin(now * (1.1f + seedS) + i * 1.3f) * 38f;
                    float tw = MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (2.6f + seedS * 2.0f) + i * 1.9f), 2f);
                    bool streak = i % 3 == 0;
                    Color c = i % 3 == 0 ? new Color(255, 244, 214)
                        : i % 3 == 1 ? new Color(255, 216, 140) : new Color(255, 232, 196);
                    float sz = 9f + (i % 3) * 4f;
                    bit.Sprite = new KSprite(streak ? _fadeTex : _glow);
                    bit.Size = streak ? new Vector2(18f + (i % 4) * 5f, 4f) : new Vector2(sz, sz);
                    bit.LocalRotation = streak ? now * (2.4f + seedS * 2.8f) * (i % 2 == 0 ? 1f : -1f) + i : 0f;
                    bit.LocalPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, (0.40f + 0.60f * tw) * 0.9f * fade);
                    bit.activeSelf = true;
                }
                else if (defeat)
                {
                    float sp = 18f + seedS * 30f;
                    float cycle = viewH + 100f;
                    float y = viewH + 30f - ((age * sp + seedY * cycle) % cycle) + (seedY - 0.5f) * 60f;
                    float x = seedX * viewW + MathF.Sin(now * (0.7f + seedS) + i * 2.1f) * 40f;
                    float tw = 0.3f + 0.7f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.8f + seedS) + i), 2f);
                    Color c = i % 2 == 0 ? new Color(220, 96, 64) : new Color(160, 124, 102);
                    float sz = 7f + (i % 3) * 4f;
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.LocalPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.60f * fade * tw);
                    bit.activeSelf = true;
                }
                else
                {
                    float sp = 16f + seedS * 24f;
                    float cycle = viewH + 100f;
                    float y = viewH + 30f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(now * (0.8f + seedS * 0.6f) + i * 1.7f) * 44f;
                    float tw = 0.3f + 0.7f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.6f + seedS * 1.4f) + i * 1.1f), 2f);
                    Color c = i % 3 == 0 ? new Color(214, 236, 222)
                        : i % 3 == 1 ? new Color(140, 190, 164) : new Color(230, 212, 168);
                    float sz = 8f + (i % 3) * 4f;
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.LocalPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.60f * fade * tw);
                    bit.activeSelf = true;
                }
            }
        }
    }
}
