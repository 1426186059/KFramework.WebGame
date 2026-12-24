using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 开始游戏界面（参考 xiangqiai.com 对弈前设置页）：集中放置引擎设置（网络 / 构建 / 分析）、
    /// 对局设置（难度 / 执子）与「开始对弈」入口；进入对局后由对弈页只保留棋盘与少量操作按钮。
    /// </summary>
    internal sealed class StartScreenLayer : IDisposable
    {
        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private readonly KWidget _root;
        private readonly MatchModel _model;
        private readonly Action _startRequested;
        private readonly Texture2D _white;
        private readonly Texture2D _disc;
        private readonly List<KButton> _buttons = new List<KButton>();

        private readonly IFont _display;
        private readonly IFont _heading;
        private readonly IFont _body;
        private readonly IFont _bodyBold;
        private readonly IFont _small;
        private readonly IFont _tiny;
        private readonly IFont _sealFont;
        private readonly IFont _chipFont;

        private readonly KImage _bg;
        private readonly KImage _sealImg;
        private readonly KLabel _sealLabel;
        private readonly KLabel _titleLabel;
        private readonly KLabel _subLabel;
        private readonly KImage _pillBg;
        private readonly KImage _pillGlow;
        private readonly KImage _pillDot;
        private readonly KLabel _pillLabel;

        private readonly KImage _cardBg;
        private readonly KLabel _settingsTitle;
        private readonly KLabel _settingsHint;
        private readonly KLabel _diffLabel;
        private readonly KLabel _diffCurrent;
        private readonly KButton[] _chips;
        private readonly KLabel _diffDesc;
        private readonly KImage _div1;
        private readonly KImage _div2;
        private readonly KLabel _sideLabel;
        private readonly KLabel _sideHint;
        private readonly KButton _btnRed;
        private readonly KButton _btnBlack;
        private readonly KLabel _engineTitle;
        private readonly KLabel _engineBadge;
        private readonly KButton _btnEngineKind;
        private readonly KButton _btnBuild;
        private readonly KButton _btnAnalysis;
        private readonly KLabel _engineInfo;
        private readonly KLabel _engineNote;
        private readonly KButton _btnStart;
        private readonly KLabel _footer;

        public bool Visible { get; set; }

        public StartScreenLayer(KWidget root, MatchModel model, Action startRequested)
        {
            _root = root;
            _model = model;
            _startRequested = startRequested;
            _white = UiTheme.WhiteTexture();
            _disc = UiTheme.DiscTexture();

            _display = UiTheme.Font(24f, UiTheme.DisplayFont, bold: true);
            _heading = UiTheme.Font(16f, UiTheme.DisplayFont, bold: true);
            _body = UiTheme.Font(13f, UiTheme.BodyFont);
            _bodyBold = UiTheme.Font(13f, UiTheme.BodyFont, bold: true);
            _small = UiTheme.Font(11.5f, UiTheme.BodyFont);
            _tiny = UiTheme.Font(10.5f, UiTheme.BodyFont);
            _sealFont = UiTheme.Font(26f, UiTheme.DisplayFont, bold: true);
            _chipFont = UiTheme.Font(14f, UiTheme.BodyFont, bold: true);

            _bg = new KImage
            {
                Parent = _root,
                Sprite = new KSprite(UiTheme.BackgroundTexture()),
                AnchorPosition = Vector2.Zero,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                Pivot = Vector2.Zero,
                AnchorOffset = AnchorRectOffset.Zero,
            };

            _sealImg = NewImage(_white);
            _sealLabel = NewLabel("象", new Color(251, 235, 209), _sealFont, TextAnchor.MiddleCenter);
            _titleLabel = NewLabel("Pikafish 象棋", UiTheme.Text, _display, TextAnchor.UpperLeft);
            _subLabel = NewLabel("人机对弈 · 浏览器内推理，不发送棋局数据", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _pillBg = NewImage(_white);
            _pillGlow = NewImage(_disc);
            _pillDot = NewImage(_disc);
            _pillLabel = NewLabel("引擎加载中", UiTheme.Muted, _small, TextAnchor.MiddleLeft);

            _cardBg = NewImage(_white);
            _settingsTitle = NewLabel("对局设置", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _settingsHint = NewLabel("选择难度与执子，然后开始对弈", UiTheme.Muted, _small, TextAnchor.UpperRight);
            _diffLabel = NewLabel("难度", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _diffCurrent = NewLabel(string.Empty, UiTheme.Gold, _small, TextAnchor.UpperRight);

            _chips = new KButton[MatchModel.Levels.Length];
            for (int i = 0; i < _chips.Length; i++)
            {
                int level = i + 1;
                _chips[i] = NewButton(level.ToString(), _chipFont, () => _model.SetDifficulty(level));
            }

            _diffDesc = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            _div1 = NewImage(_white);
            _div2 = NewImage(_white);
            _sideLabel = NewLabel("执子", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _sideHint = NewLabel("红方先行，黑方后手", UiTheme.Muted, _tiny, TextAnchor.UpperRight);
            _btnRed = NewButton("帅 · 红方", _bodyBold, () => _model.SetPlayerSide(Side.Red));
            _btnBlack = NewButton("将 · 黑方", _bodyBold, () => _model.SetPlayerSide(Side.Black));

            _engineTitle = NewLabel("引擎", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _engineBadge = NewLabel("Pikafish · AGPL-3.0", UiTheme.Muted, _tiny, TextAnchor.UpperRight);
            _btnEngineKind = NewButton(string.Empty, _body, () => _model.CycleEngineKind());
            _btnBuild = NewButton(string.Empty, _body, () => _model.CycleBuild());
            _btnAnalysis = NewButton(string.Empty, _small, () => _model.ToggleAnalysis());
            _engineInfo = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            _engineNote = new KLabel(string.Empty, UiTheme.Muted, _tiny)
            {
                Parent = _root,
                Alignment = TextAnchor.UpperLeft,
                HorizontalWrap = HorizontalWrapMode.Wrap,
                VerticalWrap = VerticalWrapMode.Truncate,
            };

            _btnStart = NewButton("开始对弈", UiTheme.Font(15f, UiTheme.BodyFont, bold: true), () => _startRequested());
            _footer = NewLabel("项目源码 · 上游引擎 · AGPL-3.0 · 基准测试 · 项目文档", UiTheme.Muted, _tiny, TextAnchor.MiddleCenter);
        }

        private KImage NewImage(Texture2D tex)
            => new KImage { Parent = _root, Sprite = new KSprite(tex), Pivot = Vector2.Zero };

        private KLabel NewLabel(string text, Color color, IFont font, TextAnchor align)
            => new KLabel(text, color, font) { Parent = _root, Alignment = align };

        private KButton NewButton(string text, IFont font, Action onClick)
        {
            KButton b = new KButton
            {
                Parent = _root,
                Label = new KLabel(text, UiTheme.Text, font) { Alignment = TextAnchor.MiddleCenter },
            };
            b.PointerClickEvent += (_, _) => onClick();
            _buttons.Add(b);
            return b;
        }

        private static void Put(KImage img, Texture2D tex, float x, float y, float w, float h, Color? color = null)
        {
            if (!ReferenceEquals(img.Sprite.Texture, tex)) img.Sprite = new KSprite(tex);
            img.Size = new Vector2(w, h);
            img.LocalPosition = new Vector2(x, y);
            img.Color = color ?? Color.White;
            img.activeSelf = true;
        }

        private static void PutLabel(KLabel label, string text, float x, float y, float w, float h, Color color)
        {
            label.Text = text;
            label.Size = new Vector2(w, h);
            label.LocalPosition = new Vector2(x, y);
            label.Color = color;
        }

        private static void PlaceButton(KButton b, float x, float y, float w, float h,
            Texture2D tex, Color normal, Color highlight, Color pressed, Color disabled, Color labelColor)
        {
            if (w <= 0f || h <= 0f) return;
            if (!ReferenceEquals(b.Sprite.Texture, tex)) b.Sprite = new KSprite(tex);
            b.Size = new Vector2(w, h);
            b.LocalPosition = new Vector2(x, y);
            b.NormalColor = normal;
            b.HighlightedColor = highlight;
            b.PressedColor = pressed;
            b.DisabledColor = disabled;
            b.Label.Color = labelColor;
        }

        private static Texture2D ChipTexture(float w, float h, int radius, bool selected, bool accentRed)
        {
            Color fill = selected ? new Color(255, 251, 243) : new Color(255, 251, 243, 160);
            Color border = selected
                ? (accentRed ? new Color(181, 58, 45, 215) : new Color(168, 117, 60, 220))
                : UiTheme.Line;
            return UiTheme.RoundTexture((int)MathF.Round(w), (int)MathF.Round(h), radius, fill, border);
        }

        public void Tick(int viewW, int viewH)
        {
            _root.activeSelf = Visible;
            bool enabled = Visible && !_model.Loading;
            for (int i = 0; i < _buttons.Count; i++) _buttons[i].Interactable = enabled;
            bool wasmKind = _model.EngineKindChoice == EngineKind.CppNnue;
            _btnBuild.Interactable = enabled && wasmKind;
            if (!Visible) return;

            int vw = Math.Max(240, viewW);
            int vh = Math.Max(320, viewH);
            int cardW = Math.Min(760, Math.Max(280, vw - 32));
            int padX = cardW >= 620 ? 34 : 22;
            int innerW = cardW - padX * 2;
            const int gap = 8;
            const int chipH = 46;
            int perRow = Math.Clamp((int)((innerW + gap) / 62f), 1, MatchModel.Levels.Length);
            float chipW = (innerW - gap * (perRow - 1)) / (float)perRow;
            int rows = (MatchModel.Levels.Length + perRow - 1) / perRow;
            int chipsBlockH = rows * chipH + (rows - 1) * gap;

            float rel = 26f;
            float titleRel = rel; rel += 30f;
            float diffLabelRel = rel; rel += 22f;
            float chipsRel = rel; rel += chipsBlockH + 8f;
            float levelDescRel = rel; rel += 22f;
            rel += 14f;
            float div1Rel = rel; rel += 1f;
            float sideLabelRel = rel + 14f; rel += 14f + 22f;
            float sideButtonsRel = rel; rel += 46f;
            rel += 14f;
            float div2Rel = rel; rel += 1f;
            float engineHeadRel = rel + 14f; rel += 14f + 28f;
            float engineSelRel = rel; rel += 44f + 8f;
            float engineInfoRel = rel; rel += 20f;
            float engineNoteRel = rel; rel += 44f;
            rel += 6f;
            float analysisRel = rel; rel += 34f;
            rel += 12f;
            float startRel = rel; rel += 54f;
            float cardH = rel + 26f;

            float cardX = (vw - cardW) * 0.5f;
            float topbarBottom = 86f;
            float cardY = Math.Max(topbarBottom + 14f, topbarBottom + (vh - topbarBottom - cardH) * 0.5f);
            if (cardY + cardH + 30f > vh) cardY = Math.Max(8f, vh - cardH - 30f);

            // 顶栏：标题 + 引擎状态（对齐卡片左右边）
            float sealY = 22f;
            UiTheme.PlaceSeal(_sealImg, cardX, sealY, 44, 44, 12);
            PutLabel(_sealLabel, "象", cardX, sealY, 44, 44, new Color(251, 235, 209));
            PutLabel(_titleLabel, "Pikafish 象棋", cardX + 58f, sealY - 3f, 360f, 34f, UiTheme.Text);
            PutLabel(_subLabel, "人机对弈 · 浏览器内推理，不发送棋局数据", cardX + 59f, sealY + 26f, 460f, 20f, UiTheme.Muted);

            string pillText = _model.EngineReady ? "引擎就绪" : _model.Loading ? "引擎加载中" : "引擎不可用";
            Color dot = _model.EngineReady ? UiTheme.Green : _model.Loading ? UiTheme.Gold : UiTheme.Red;
            float pw = MathF.Max(92f, _small.MeasureString(pillText).X + 40f);
            float px = cardX + cardW - pw;
            float py = 28f;
            Put(_pillBg, UiTheme.RoundTexture((int)pw, 32, 16, UiTheme.PanelSolid, UiTheme.Line), px, py, pw, 32f);
            Put(_pillGlow, _disc, px + 16f, py + 16f, 15f, 15f, new Color(dot.R, dot.G, dot.B, (byte)34));
            Put(_pillDot, _disc, px + 16f, py + 16f, 7f, 7f, dot);
            PutLabel(_pillLabel, pillText, px + 28f, py, pw - 28f, 32f, UiTheme.Muted);

            // 设置卡片
            UiTheme.PlacePanel(_cardBg, cardX, cardY, cardW, (int)MathF.Ceiling(cardH), 22);
            float ix = cardX + padX;

            PutLabel(_settingsTitle, "对局设置", ix, cardY + titleRel, 240f, 26f, UiTheme.Text);
            PutLabel(_settingsHint, innerW >= 420 ? "选择难度与执子，然后开始对弈" : string.Empty,
                ix, cardY + titleRel + 1f, innerW, 22f, UiTheme.Muted);

            int level = Math.Clamp(_model.Difficulty, 1, MatchModel.Levels.Length);
            MatchModel.Level current = MatchModel.Levels[level - 1];
            PutLabel(_diffLabel, "难度", ix, cardY + diffLabelRel, 80f, 20f, UiTheme.Muted);
            PutLabel(_diffCurrent, current.Name, ix, cardY + diffLabelRel, innerW, 20f, UiTheme.Gold);

            for (int i = 0; i < _chips.Length; i++)
            {
                int row = i / perRow;
                int col = i % perRow;
                float bx = ix + col * (chipW + gap);
                float by = cardY + chipsRel + row * (chipH + gap);
                bool selected = (i + 1) == level;
                _chips[i].Label.Text = (i + 1).ToString();
                PlaceButton(_chips[i], bx, by, chipW, chipH,
                    ChipTexture(chipW, chipH, 12, selected, false),
                    Color.White, Color.White, new Color(226, 216, 202), new Color(232, 224, 212, 170),
                    selected ? UiTheme.Text : UiTheme.Muted);
            }

            string desc = current.Random
                ? current.Name + " · 合法随机走子"
                : current.Name + " · 搜索深度 " + current.Depth + " · 最多 " + current.Movetime + " ms";
            PutLabel(_diffDesc, desc, ix, cardY + levelDescRel, innerW, 20f, UiTheme.Muted);

            Put(_div1, _white, ix, cardY + div1Rel, innerW, 1f, UiTheme.Line);

            PutLabel(_sideLabel, "执子", ix, cardY + sideLabelRel, 80f, 20f, UiTheme.Muted);
            PutLabel(_sideHint, innerW >= 420 ? "红方先行，黑方后手" : string.Empty,
                ix, cardY + sideLabelRel, innerW, 20f, UiTheme.Muted);

            float sideW = (innerW - 10f) * 0.5f;
            bool isRed = _model.PlayerColor == Side.Red;
            _btnRed.Label.Text = "帅 · 红方";
            _btnBlack.Label.Text = "将 · 黑方";
            PlaceButton(_btnRed, ix, cardY + sideButtonsRel, sideW, 46f,
                ChipTexture(sideW, 46f, 12, isRed, true),
                Color.White, Color.White, new Color(226, 216, 202), new Color(232, 224, 212, 170),
                isRed ? UiTheme.Red : UiTheme.Muted);
            PlaceButton(_btnBlack, ix + sideW + 10f, cardY + sideButtonsRel, sideW, 46f,
                ChipTexture(sideW, 46f, 12, !isRed, false),
                Color.White, Color.White, new Color(226, 216, 202), new Color(232, 224, 212, 170),
                !isRed ? UiTheme.Text : UiTheme.Muted);

            Put(_div2, _white, ix, cardY + div2Rel, innerW, 1f, UiTheme.Line);

            PutLabel(_engineTitle, "引擎", ix, cardY + engineHeadRel, 120f, 26f, UiTheme.Text);
            PutLabel(_engineBadge, "Pikafish · AGPL-3.0", ix, cardY + engineHeadRel + 3f, innerW, 20f, UiTheme.Muted);

            float selW = (innerW - 10f) * 0.5f;
            _btnEngineKind.Label.Text = "引擎类型  " + _model.EngineKindLabel;
            _btnBuild.Label.Text = wasmKind ? "构建  " + _model.BuildChoice : "构建  C# 内置";
            Texture2D selectTex = UiTheme.RoundTexture((int)selW, 44, 11, UiTheme.PanelSolid, UiTheme.Line);
            PlaceButton(_btnEngineKind, ix, cardY + engineSelRel, selW, 44f, selectTex,
                Color.White, Color.White, new Color(226, 216, 202), new Color(232, 224, 212, 170), UiTheme.Text);
            PlaceButton(_btnBuild, ix + selW + 10f, cardY + engineSelRel, selW, 44f, selectTex,
                Color.White, Color.White, new Color(226, 216, 202), new Color(232, 224, 212, 170),
                wasmKind ? UiTheme.Text : UiTheme.Muted);

            ReadyInfo? info = _model.EngineInfo;
            string infoText;
            if (_model.EngineReady && info != null)
            {
                infoText = (_model.EngineBuildLabel ?? _model.EngineKindLabel)
                    + " · 线程 " + info.Threads
                    + " · 置换表 " + info.HashMB + " MB"
                    + " · NNUE " + MatchModel.FormatBytes(info.NetBytes);
            }
            else if (_model.Loading)
            {
                int pct = (int)MathF.Round(Math.Clamp(_model.LoadProgress, 0f, 1f) * 100f);
                infoText = "引擎加载中… " + pct + "%";
            }
            else
            {
                infoText = "引擎未就绪：仅「入门 · 随机走子」可不依赖引擎运行。";
            }
            PutLabel(_engineInfo, infoText, ix, cardY + engineInfoRel, innerW, 18f, UiTheme.Muted);
            string noteText = wasmKind
                ? "C++ NNUE 引擎以 WebAssembly 运行在浏览器 Worker 中，可切换构建（线程 / SIMD）；切换引擎类型或构建会重新初始化引擎。"
                : "C# NNUE 引擎直接调用 KFramework.Pikafish.Engine（纯 C# 移植），与 C++ NNUE 引擎共用同一份 master-net 权重；浏览器单线程下单次搜索限时以保持界面响应。";
            PutLabel(_engineNote, noteText, ix, cardY + engineNoteRel, innerW, 42f, UiTheme.Muted);

            bool analysisOn = _model.AnalysisOn;
            _btnAnalysis.Label.Text = analysisOn ? "引擎分析：已开启" : "引擎分析：已关闭";
            PlaceButton(_btnAnalysis, ix, cardY + analysisRel, 156f, 34f,
                UiTheme.RoundTexture(156, 34, 17, analysisOn ? UiTheme.Green : UiTheme.PanelSolid,
                    analysisOn ? UiTheme.Green : UiTheme.Line),
                Color.White, Color.White, new Color(226, 216, 202), new Color(232, 224, 212, 170),
                analysisOn ? new Color(255, 250, 240) : UiTheme.Muted);

            PlaceButton(_btnStart, ix, cardY + startRel, innerW, 54f,
                UiTheme.PrimaryButtonTexture(14),
                Color.White, new Color(255, 246, 238), new Color(222, 202, 190), new Color(225, 215, 205, 150),
                new Color(255, 242, 220));

            float footerY = cardY + cardH + 10f;
            PutLabel(_footer, footerY + 16f <= vh ? "项目源码 · 上游引擎 · AGPL-3.0 · 基准测试 · 项目文档" : string.Empty,
                cardX, footerY, cardW, 16f, UiTheme.Muted);
        }

        public void Dispose()
        {
            for (int i = 0; i < _buttons.Count; i++) _buttons[i].Unregister();
            _buttons.Clear();
        }
    }
}
