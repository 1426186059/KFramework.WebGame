using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Test.Common.Tests.MapImageCompare
{
    /// <summary>
    /// 比奇省瓦片 4967.jpg：把「2 种解码方案 × 4 种位图选项」共 8 种组合全部解码，
    /// 用 KScrollView 承载、KImage 按 512×256 原始尺寸 1:1 显示（Point 采样，绝不能缩放，
    /// 否则跳过 1px 抖动暗纹导致阴影发白）。Canvas 用 ConstantPixelSize 保证世界坐标=屏幕像素。
    /// 界面全部用 KButton / KLabel / KScrollView，不自造控件。
    /// </summary>
    public sealed class MapImageCompareScene : TestSceneBase, IDisposable
    {
        public override string Title => "地图瓦片 4967 · 8 种解码组合对比（KScrollView 1:1）";

        private const string TileId = "4967";
        private const int CanvasLayer = 21;

        private const float ImgW = 512f;
        private const float ImgH = 256f;
        private const float CellW = 528f;
        private const float CellH = 312f;   // 图 256 + 标签两行 + 间距

        private static readonly (string Name, EngineInitSetting.JSEngineSetting.BitmapDecodeFlags Flags)[] DecodeModes =
        {
            ("default", EngineInitSetting.JSEngineSetting.BitmapDecodeFlags.None),
            ("colorSpace=none", EngineInitSetting.JSEngineSetting.BitmapDecodeFlags.ColorSpaceNone),
            ("premultiply=none", EngineInitSetting.JSEngineSetting.BitmapDecodeFlags.PremultiplyNone),
            ("premultiply", EngineInitSetting.JSEngineSetting.BitmapDecodeFlags.Premultiply),
        };

        private static readonly (string Name, EngineInitSetting.JSEngineSetting.ImageDecodeMethod Method)[] DecodeSchemes =
        {
            ("createImageBitmap", EngineInitSetting.JSEngineSetting.ImageDecodeMethod.CreateImageBitmap),
            ("img标签", EngineInitSetting.JSEngineSetting.ImageDecodeMethod.ImgElement),
        };

        private static readonly (string Name, BlendState Blend)[] BlendModes =
        {
            ("NonPremultiplied", BlendState.NonPremultiplied),
            ("Opaque", BlendState.Opaque),
            ("AlphaBlend", BlendState.AlphaBlend),
            ("Additive", BlendState.Additive),
            ("Multiply", BlendState.Multiply),
        };
        private int _blendIndex;

        private KCanvas _canvas;
        private KTransform _root;
        private KScrollView _scroll;
        private readonly KImage[] _slots = new KImage[8];
        private KLabel _hint;
        private KButton _blendButton;
        private bool _started;

        public override async Task LoadContentAsync()
        {
            await base.LoadContentAsync();
            // 自建 Canvas：直接设公开属性做到 1 世界像素 = 1 屏幕像素（512×256 图片原尺寸显示）。
            // 不调引擎私有逻辑、不改引擎代码 —— KCanvas 构造里按 ScaleWithScreenSize 算过一次，这里覆盖回去。
            var vp = KSceneMgr.Game.GraphicsDevice.Viewport;
            _canvas = new KCanvas { Parent = KSceneMgr.DontDestroyOnLoadRoot };
            _canvas.Size = new Vector2(vp.Width, vp.Height);
            _canvas.LocalScale = Vector2.One;
            _canvas.WorldPosition = Vector2.Zero;

            _root = new KTransform { Parent = _canvas, activeSelf = true };
            IFont font = KDefaultRes.DefaultSpriteFont;

            // 顶部按钮（KButton）
            var reloadBtn = new KButton
            {
                Parent = _root, Size = new Vector2(180, 36),
                Anchor = Vector2.Zero, Pivot = Vector2.Zero,
                AnchorPosition = new Vector2(28f, 62f), WorldPosition = new Vector2(28f, 62f),
                Color = new Color(58, 86, 140), NormalColor = new Color(58, 86, 140),
                HighlightedColor = new Color(78, 110, 170), PressedColor = new Color(40, 60, 100),
                Label = new KLabel("重新解析 8 种组合", Color.White, font) { Alignment = TextAnchor.MiddleCenter },
            };
            reloadBtn.PointerClickEvent += (_, _) => { _ = RunAsync(); };

            _blendButton = new KButton
            {
                Parent = _root, Size = new Vector2(210, 36),
                Anchor = Vector2.Zero, Pivot = Vector2.Zero,
                AnchorPosition = new Vector2(220f, 62f), WorldPosition = new Vector2(220f, 62f),
                Color = new Color(58, 86, 140), NormalColor = new Color(58, 86, 140),
                HighlightedColor = new Color(78, 110, 170), PressedColor = new Color(40, 60, 100),
                Label = new KLabel("混合: " + BlendModes[_blendIndex].Name, Color.White, font) { Alignment = TextAnchor.MiddleCenter },
            };
            _blendButton.PointerClickEvent += (_, _) =>
            {
                _blendIndex = (_blendIndex + 1) % BlendModes.Length;
                _blendButton.Label.Text = "混合: " + BlendModes[_blendIndex].Name;
            };

            _hint = new KLabel(
                "4967.jpg · 1:1 原尺寸 · KScrollView 滚动查看。8 种组合 = 2 方案(createImageBitmap Worker / img标签 主线程) × 4 位图选项。",
                new Color(150, 165, 195), font)
            {
                Parent = _root, Size = new Vector2(1300, 28),
                Anchor = Vector2.Zero, Pivot = Vector2.Zero,
                AnchorPosition = new Vector2(28f, 104f), WorldPosition = new Vector2(28f, 104f),
                Alignment = TextAnchor.UpperLeft,
            };

            // KScrollView：视口从 y=136 到画布底，右侧滚动条可见。
            float viewW = KSceneMgr.Game.GraphicsDevice.Viewport.Width - 56f;
            float viewH = KSceneMgr.Game.GraphicsDevice.Viewport.Height - 148f;
            _scroll = new KScrollView
            {
                Parent = _root, Size = new Vector2(viewW, viewH),
                Anchor = Vector2.Zero, Pivot = Vector2.Zero,
                AnchorPosition = new Vector2(28f, 136f), WorldPosition = new Vector2(28f, 136f),
                BackgroundColor = new Color(24, 28, 42, 220),
                EnableScrollBar = true, ScrollBarWidth = 12f,
                EnableDragScroll = true,   // 内容区按住拖动即可滚动（图片/标签无需点击）
            };

            // 8 个 KImage 槽位 + 标签，2 列 × 4 行（内容高 4*312=1248 > 视口，滚动条出现）。
            int index = 0;
            foreach (var scheme in DecodeSchemes)
            {
                foreach (var mode in DecodeModes)
                {
                    int col = index % 2;
                    int row = index / 2;
                    float px = 8f + col * CellW;
                    float py = 8f + row * CellH;

                    var img = new KImage
                    {
                        Size = new Vector2(ImgW, ImgH),
                        Anchor = Vector2.Zero, Pivot = Vector2.Zero,
                        AnchorPosition = Vector2.Zero, WorldPosition = new Vector2(px, py),
                    };
                    _scroll.Add(img);
                    _slots[index] = img;

                    var tag = new KLabel(scheme.Name + " · " + mode.Name, Color.LightGray, font)
                    {
                        Size = new Vector2(ImgW, 26),
                        Anchor = Vector2.Zero, Pivot = Vector2.Zero,
                        AnchorPosition = Vector2.Zero, WorldPosition = new Vector2(px, py + ImgH + 4f),
                        Alignment = TextAnchor.UpperLeft,
                    };
                    _scroll.Add(tag);
                    index++;
                }
            }
        }

        public override void Update()
        {
            base.Update();
            if (!_started)
            {
                _started = true;
                _ = RunAsync();
            }
        }

        protected override void DrawBody(SpriteBatch batch, Vector2 origin)
        {
            // 界面全部由 KCanvas 的 K 控件绘制，这里无需 SpriteBatch 绘制。
        }

        private async Task RunAsync()
        {
            // 起始设置取自启动期设置（Game 构造时已下发过一次），跑完恢复成它。
            var orig = KSceneMgr.Game.EngineInitSetting.JSEngine;
            try
            {
                int index = 0;
                foreach (var scheme in DecodeSchemes)
                {
                    foreach (var mode in DecodeModes)
                    {
                        new EngineInitSetting.JSEngineSetting
                        {
                            ImageDecode = scheme.Method,
                            ImageBitmapOptionsFlags = mode.Flags,
                        }.Apply();

                        try
                        {
                            Texture2D tex = await ContentManager.Default
                                .LoadTexture2DAsync("map/" + TileId + ".jpg", importSetting: TextureImportSetting.ReadableTexture).ConfigureAwait(false);
                            if (tex != null && index < _slots.Length)
                            {
                                _slots[index].Sprite = new KSprite(tex);
                                _slots[index].Size = new Vector2(ImgW, ImgH);
                            }
                        }
                        catch (Exception)
                        {
                            // 单张失败不影响其它组合。
                        }
                        index++;
                    }
                }
            }
            finally
            {
                orig.Apply();
            }
        }

        public new void Dispose()
        {
            if (_root != null) _root.Parent = null;
            _scroll = null;
            _canvas = null;
        }
    }
}
