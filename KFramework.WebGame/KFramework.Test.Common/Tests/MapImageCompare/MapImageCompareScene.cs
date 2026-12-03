using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KFramework.MonoGame;
using KFramework.MonoGame.Setting;
using KFramework.MonoGameExtend;

namespace KFramework.Test.Common.Tests.MapImageCompare
{
    /// <summary>
    /// 比奇省瓦片 HTTP 加载显示：4967.jpg / 4999.jpg 走 ContentManager.LoadTexture2DAsync，
    /// 按 512×256 原始尺寸 1:1 显示（绝不能缩小，否则 Point 采样跳过 1px 抖动暗纹，阴影会发白）。
    /// </summary>
    public sealed class MapImageCompareScene : TestSceneBase
    {
        public override string Title => "地图瓦片 HTTP 加载（1:1 原尺寸）";

        private static readonly string[] TileIds = { "4967", "4999" };

        private static readonly (string Name, JSEngineSetting.BitmapDecodeFlags Flags)[] DecodeModes =
        {
            ("default", JSEngineSetting.BitmapDecodeFlags.None),
            ("colorSpace=none", JSEngineSetting.BitmapDecodeFlags.ColorSpaceNone),
            ("premultiply=none", JSEngineSetting.BitmapDecodeFlags.PremultiplyNone),
            ("premultiply", JSEngineSetting.BitmapDecodeFlags.Premultiply),
        };
        private int _decodeModeIndex;

        private static readonly (string Name, BlendState Blend)[] BlendModes =
        {
            ("NonPremultiplied", BlendState.NonPremultiplied),
            ("Opaque", BlendState.Opaque),
            ("AlphaBlend", BlendState.AlphaBlend),
            ("Additive", BlendState.Additive),
            ("Multiply", BlendState.Multiply),
        };
        private int _blendIndex;

        private sealed record ImgItem(string Label, Texture2D? Tex, string Status);

        private readonly List<ImgItem> _items = new();
        private bool _started;

        public override void Update()
        {
            base.Update();
            if (!_started)
            {
                _started = true;
                _ = RunAsync();
            }
            ClickButtons();
        }

        protected override void DrawBody(SpriteBatch batch, Vector2 origin)
        {
            BeginButtons(68);
            AddUiButton("解码方案: " + (JSEngineSetting.ImageDecode == JSEngineSetting.ImageDecodeMethod.CreateImageBitmap ? "createImageBitmap" : "img标签") + " [点击切换]",
                        () =>
                        {
                            JSEngineSetting.ImageDecode = JSEngineSetting.ImageDecode == JSEngineSetting.ImageDecodeMethod.CreateImageBitmap
                                ? JSEngineSetting.ImageDecodeMethod.ImgElement
                                : JSEngineSetting.ImageDecodeMethod.CreateImageBitmap;
                            JSEngineSetting.Apply();
                            _items.Clear();
                            _ = RunAsync();
                        });
            AddUiButton("位图选项: " + DecodeModes[_decodeModeIndex].Name + " [点击切换]",
                        () =>
                        {
                            _decodeModeIndex = (_decodeModeIndex + 1) % DecodeModes.Length;
                            JSEngineSetting.ImageBitmapOptionsFlags = DecodeModes[_decodeModeIndex].Flags;
                            JSEngineSetting.Apply();
                            _items.Clear();
                            _ = RunAsync();
                        });
            AddUiButton("重新加载", () => { _items.Clear(); _ = RunAsync(); });
            AddUiButton("混合: " + BlendModes[_blendIndex].Name + " [点击切换]",
                        () => _blendIndex = (_blendIndex + 1) % BlendModes.Length);
            DrawButtons(batch);

            float x = origin.X;
            float y = ContentTop + 4f;

            BlendState blend = BlendModes[_blendIndex].Blend;
            y = DrawItems(batch, x, y, blend);

            y += DrawLine(batch, Font,
                "512×256 原尺寸 1:1 显示。方案：" + (JSEngineSetting.ImageDecode == JSEngineSetting.ImageDecodeMethod.CreateImageBitmap ? "createImageBitmap(Worker)" : "img标签(主线程)") +
                "；位图选项：" + DecodeModes[_decodeModeIndex].Name +
                "；混合：" + BlendModes[_blendIndex].Name + "。切选项会重新加载。",
                new Vector2(x, y + 8f), new Color(150, 165, 195));
        }

        private float DrawItems(SpriteBatch batch, float x, float y, BlendState blend)
        {
            const float cellW = 540f, imgW = 512f, imgH = 256f;
            float lineH = Font.LineSpacing;
            float rowH = imgH + lineH * 2 + 22f;
            float cx = x, cy = y;
            var rects = new List<(Rectangle Rect, ImgItem Item)>();
            foreach (var it in _items)
            {
                if (cx + cellW > Device.Viewport.Width - 20 && cx > x)
                {
                    cx = x;
                    cy += rowH;
                }
                rects.Add((new Rectangle((int)cx, (int)cy, (int)imgW, (int)imgH), it));
                cx += cellW;
            }

            batch.End();
            batch.Begin(SpriteSortMode.Deferred, blend);
            foreach (var (rect, it) in rects)
            {
                if (it.Tex != null) batch.Draw(it.Tex, rect, null, Color.White);
            }
            batch.End();

            batch.Begin();
            foreach (var (rect, it) in rects)
            {
                if (it.Tex == null) DrawRect(batch, rect, new Color(120, 44, 44));
                DrawLine(batch, Font, Fit(it.Label, cellW), new Vector2(rect.X, rect.Y + imgH + 4f), Color.LightGray);
                DrawLine(batch, Font, Fit(it.Status, cellW), new Vector2(rect.X, rect.Y + imgH + lineH + 8f),
                    it.Tex != null ? new Color(130, 235, 150) : new Color(255, 150, 150));
            }
            return _items.Count == 0 ? cy + rowH : cy + rowH;
        }

        private string Fit(string text, float maxW)
        {
            if (string.IsNullOrEmpty(text) || Font.MeasureString(text).X <= maxW) return text;
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (Font.MeasureString(text.Substring(0, mid) + "…").X <= maxW) lo = mid;
                else hi = mid - 1;
            }
            return text.Substring(0, lo) + "…";
        }

        private async Task RunAsync()
        {
            foreach (string id in TileIds)
            {
                string label = "HTTP · " + id + ".jpg";
                try
                {
                    Texture2D tex = await ContentManager.Default.LoadTexture2DAsync("map/" + id + ".jpg", readable: true).ConfigureAwait(false);
                    _items.Add(tex == null
                        ? new ImgItem(label, null, "404 / 下载失败")
                        : new ImgItem(label, tex, tex.Width + "×" + tex.Height + " OK"));
                }
                catch (Exception ex)
                {
                    _items.Add(new ImgItem(label, null, "失败: " + FirstLine(ex.Message)));
                }
            }
        }

        private static string FirstLine(string s)
        {
            int i = s.IndexOf('\n');
            string line = i >= 0 ? s.Substring(0, i).Trim() : s.Trim();
            return line.Length > 90 ? line.Substring(0, 90) + "…" : line;
        }
    }
}
