using System.Diagnostics;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Test.WebGPU.Tests
{
    /// <summary>
    /// 后效着色器场景（照 WebGL20 侧 EffectScene 移植）：8 个 WGSL 片元着色器经
    /// <see cref="GraphicsDevice.CreateShaderEffect"/> 编译成独立程序，套到同一张参考图上。
    /// <para>
    /// 效果：高斯模糊 / 发光描边 / 水波 / Metaball / 阴影 / 马赛克 / 反相 / 扫描线。
    /// 空格键：网格总览 ⇄ 单图查看；网格里点格子进入单图，单图里点击切下一个。
    /// </para>
    /// </summary>
    public sealed class EffectScene : DemoScene
    {
        public override string Title => "6) 后效着色器（WGSL）";

        protected override string Description
            => "8 种 WGSL 后效：模糊/描边/水波/Metaball/阴影/马赛克/反相/扫描线";

        protected override string Hint
            => "空格单图总览 · 点击切下一张 · Esc 返回";

        private sealed class EffectEntry
        {
            public required string Name;
            public required ShaderEffect Effect;
            public required Material Material;
            public System.Numerics.Vector4 BaseParams;
            public bool Failed;
        }

        private readonly List<EffectEntry> _effects = new();
        private readonly Rectangle[] _tiles = new Rectangle[8];
        private readonly Stopwatch _sw = Stopwatch.StartNew();

        private Texture2D? _tex;
        private string? _error;
        private bool _solo;
        private int _soloIndex;
        private bool _drawFaultLogged;

        public override Task LoadContentAsync()
        {
            _tex = MakeChart(256);

            if (Device.BackendName == "WebGL2")
            {
                _error = "当前为 WebGL2 回落：本页效果为 WGSL 片元着色器，需要 WebGPU 后端。";
                return Task.CompletedTask;
            }

            BuildEffects();
            return Task.CompletedTask;
        }

        private void BuildEffects()
        {
            int w = _tex?.Width ?? 256;
            int h = _tex?.Height ?? 256;
            var V4 = (float a, float b, float c, float d) => new System.Numerics.Vector4(a, b, c, d);

            void Add(string name, string wgsl, System.Numerics.Vector4 p)
            {
                try
                {
                    ShaderEffect effect = Device.CreateShaderEffect(wgsl);
                    effect.Time = 0f;
                    effect.Params = p;
                    _effects.Add(new EffectEntry
                    {
                        Name = name,
                        Effect = effect,
                        Material = new Material { Effect = effect },
                        BaseParams = p,
                    });
                }
                catch (Exception ex)
                {
                    _error = $"效果「{name}」创建失败：{ex.Message}";
                    Console.Error.WriteLine($"[EffectScene] 效果「{name}」创建失败：{ex.Message}");
                }
            }

            Add("高斯模糊", WgslBlur, V4(w, h, 2f, 0f));
            Add("发光描边", WgslGlow, V4(w, h, 0.35f, 0f));
            Add("水波特效", WgslWater, V4(0f, 0f, 2f, 0f));
            Add("Metaball", WgslMetaball, System.Numerics.Vector4.Zero);
            Add("阴影", WgslShadow, V4(0f, 0f, 0.04f, 0.06f));
            Add("马赛克", WgslPixelate, V4(14f, 0f, 0f, 0f));
            Add("反相", WgslInvert, System.Numerics.Vector4.Zero);
            Add("扫描线/CRT", WgslScanline, V4(220f, 0f, 0f, 0f));
        }

        protected override void UpdateBody()
        {
            LayoutTiles();

            if (Input_KeyBoard.GetKeyDown(Keys.Space))
            {
                _solo = !_solo;
            }

            if (_effects.Count > 0 && Input_Mouse.GetButtonDown(MouseButton.Left))
            {
                if (_solo)
                {
                    _soloIndex = (_soloIndex + 1) % _effects.Count;
                }
                else
                {
                    for (int i = 0; i < _effects.Count; i++)
                    {
                        if (_tiles[i].Width > 0 && _tiles[i].Contains(Input_Mouse.Position))
                        {
                            _soloIndex = i;
                            _solo = true;
                            break;
                        }
                    }
                }
            }
        }

        public override void Draw()
        {
            // 外层兜底：单个效果绘制异常不拖垮整个主循环。
            try
            {
                DrawCore();
            }
            catch (Exception ex)
            {
                if (!_drawFaultLogged)
                {
                    _drawFaultLogged = true;
                    Console.Error.WriteLine($"[EffectScene] Draw 异常（已抑制，主循环继续）：{ex}");
                }
            }
        }

        private void DrawCore()
        {
            SpriteBatch batch = Batch;
            float t = (float)_sw.Elapsed.TotalSeconds;

            batch.Begin();
            DrawScaledFit(batch, Title, 24f, 20f, new Color(126, 200, 255), 1f);
            DrawScaledFit(batch, Description, 24f, 48f, new Color(150, 165, 195), 0.85f);
            DrawScaledFit(batch, Hint, 24f, Device.Viewport.Height - 38f, new Color(110, 130, 170), 0.85f);
            if (_error is not null)
            {
                DrawScaledFit(batch, _error, 24f, 82f, new Color(255, 150, 150), 0.85f);
            }
            batch.End();

            if (_tex is null || _effects.Count == 0)
            {
                return;
            }

            if (_solo)
            {
                DrawSolo(batch, t);
                return;
            }

            LayoutTiles();
            for (int i = 0; i < _effects.Count; i++)
            {
                DrawEffect(batch, _effects[i], _tiles[i], t);
            }

            batch.Begin();
            for (int i = 0; i < _effects.Count; i++)
            {
                Rectangle tile = _tiles[i];
                DrawScaledFit(batch, _effects[i].Name, tile.X, tile.Y + tile.Height + 2f,
                    new Color(200, 220, 255), 0.85f, tile.Width);
            }
            batch.End();
        }

        private void DrawSolo(SpriteBatch batch, float t)
        {
            int index = Math.Clamp(_soloIndex, 0, _effects.Count - 1);
            EffectEntry entry = _effects[index];

            const float top = 88f;
            const float footerReserve = 42f;
            const float labelArea = 30f;
            float availableWidth = Device.Viewport.Width - 48f;
            float availableHeight = Device.Viewport.Height - top - footerReserve - labelArea;
            float size = MathF.Floor(MathF.Max(96f, MathF.Min(availableWidth, availableHeight)));
            float x = (Device.Viewport.Width - size) / 2f;
            float y = top + MathF.Max(0f, (availableHeight - size) / 2f);
            var rect = new Rectangle((int)x, (int)y, (int)size, (int)size);

            DrawEffect(batch, entry, rect, t);

            batch.Begin();
            DrawScaledFit(batch, $"{entry.Name}（空格返回总览）", 24f, rect.Y + rect.Height + 6f,
                new Color(220, 235, 255), 0.95f);
            batch.End();
        }

        private void DrawEffect(SpriteBatch batch, EffectEntry entry, Rectangle rect, float t)
        {
            if (entry.Failed || _tex is null)
            {
                return;
            }

            try
            {
                entry.Effect.Time = t;
                entry.Effect.Params = entry.BaseParams;
                batch.Begin(entry.Material, new BatchParam());
                batch.Draw(_tex, rect, null, Color.White);
                batch.End();
            }
            catch (Exception ex)
            {
                entry.Failed = true;
                try { batch.End(); } catch { }
                Console.Error.WriteLine($"[EffectScene] 效果「{entry.Name}」绘制异常：{ex}");
            }
        }

        private void DrawScaledFit(SpriteBatch batch, string text, float x, float y, Color color,
                                   float maxScale, float maxWidth = 0f)
        {
            float textWidth = Font.MeasureString(text).X;
            float available = maxWidth > 0f ? maxWidth : Device.Viewport.Width - x * 2f;
            float scale = textWidth > 0f && textWidth * maxScale > available ? available / textWidth : maxScale;
            batch.DrawString(Font, text, new Vector2(x, y), color, 0f, Vector2.Zero, scale);
        }

        /// <summary>按视口把 8 个格子排成 2 / 3 / 4 列，并留出底部提示区与每格下方名称行。</summary>
        private void LayoutTiles()
        {
            int count = _effects.Count;
            if (count == 0)
            {
                return;
            }

            float width = Device.Viewport.Width;
            float height = Device.Viewport.Height;
            int cols = width >= 900f ? 4 : (width >= 620f ? 3 : 2);
            int rows = (count + cols - 1) / cols;

            const float margin = 22f;
            const float gapX = 22f;
            const float rowGap = 10f;
            const float top = 86f;
            const float footerReserve = 42f;
            float labelArea = Font.LineSpacing + 4f;

            float byWidth = (width - margin * 2f - gapX * (cols - 1)) / cols;
            float byHeight = (height - top - footerReserve - rows * labelArea - (rows - 1) * rowGap) / rows;
            float tileSize = MathF.Floor(MathF.Max(72f, MathF.Min(200f, MathF.Min(byWidth, byHeight))));
            float rowPitch = tileSize + labelArea + rowGap;
            float totalWidth = cols * tileSize + (cols - 1) * gapX;
            float startX = MathF.Max(margin, (width - totalWidth) / 2f);

            for (int i = 0; i < _tiles.Length; i++)
            {
                if (i >= count)
                {
                    _tiles[i] = default;
                    continue;
                }
                int c = i % cols;
                int r = i / cols;
                _tiles[i] = new Rectangle(
                    (int)(startX + c * (tileSize + gapX)),
                    (int)(top + r * rowPitch),
                    (int)tileSize,
                    (int)tileSize);
            }
        }

        /// <summary>程序化生成一张带软边、带彩色渐变的圆盘图（照 WebGL 侧 EffectScene）。</summary>
        private Texture2D MakeChart(int size)
        {
            var tex = Device.CreateTexture(size, size);
            var data = new byte[size * size * 4];
            float cx = size / 2f, cy = size / 2f;
            float radius = size * 0.42f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    int idx = (y * size + x) * 4;

                    float a = Math.Clamp(1f - (dist - radius * 0.85f) / (radius * 0.15f), 0f, 1f);
                    if (a <= 0f) { data[idx + 3] = 0; continue; }

                    float t = dist / radius;
                    data[idx] = (byte)(255 * (1f - t));
                    data[idx + 1] = (byte)(120f + 120f * (1f - t));
                    data[idx + 2] = (byte)(255 * t);
                    data[idx + 3] = (byte)(255 * a);
                }
            }

            tex.SetData(data);
            return tex;
        }

        // ============================================================
        // 8 个完整的 WGSL 着色器程序：每个常量都自带 FrameUniform / 绑定 / 顶点与片元入口，
        // 直接传给 CreateShaderEffect，不再拼接任何前导常量。
        // ============================================================

        private const string WgslBlur = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let texel = vec2<f32>(1.0 / uTransform.params.x, 1.0 / uTransform.params.y);
                let r = max(uTransform.params.z, 0.0);
                var sum = vec4<f32>(0.0);
                var wsum = 0.0;
                for (var i : i32 = -2; i <= 2; i = i + 1) {
                    for (var j : i32 = -2; j <= 2; j = j + 1) {
                        let off = vec2<f32>(f32(i), f32(j)) * texel * r;
                        let w = exp(-f32(i * i + j * j) / 4.0);
                        sum = sum + textureSampleLevel(_MainTex, uSampler, input.texCoord + off, 0.0) * w;
                        wsum = wsum + w;
                    }
                }
                return sum / wsum * input.color;
            }
            """;

        private const string WgslGlow = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let texel = vec2<f32>(1.0 / uTransform.params.x, 1.0 / uTransform.params.y);
                let a = textureSampleLevel(_MainTex, uSampler, input.texCoord, 0.0).a;
                var edge = 0.0;
                for (var i : i32 = -1; i <= 1; i = i + 1) {
                    for (var j : i32 = -1; j <= 1; j = j + 1) {
                        if (i == 0 && j == 0) { continue; }
                        let na = textureSampleLevel(_MainTex, uSampler,
                            input.texCoord + vec2<f32>(f32(i), f32(j)) * texel * 2.0, 0.0).a;
                        edge = edge + step(uTransform.params.z, na) * (1.0 - step(uTransform.params.z, a));
                    }
                }
                let glow = vec3<f32>(0.25, 0.9, 1.0);
                let base = textureSampleLevel(_MainTex, uSampler, input.texCoord, 0.0) * input.color;
                let g = clamp(edge, 0.0, 1.0);
                return vec4<f32>(base.rgb + glow * g, max(base.a, g));
            }
            """;

        private const string WgslWater = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let amp = uTransform.params.z * 0.01;
                let freq = 16.0;
                var uv = input.texCoord;
                uv.x = uv.x + sin(input.texCoord.y * freq + uTransform.time * 2.0) * amp;
                uv.y = uv.y + cos(input.texCoord.x * freq + uTransform.time * 1.7) * amp;
                return textureSample(_MainTex, uSampler, uv) * input.color;
            }
            """;

        private const string WgslMetaball = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let p = input.texCoord;
                let t = uTransform.time;
                var f = 0.0;
                for (var k : i32 = 0; k < 3; k = k + 1) {
                    let fk = f32(k);
                    let c = vec2<f32>(0.5 + 0.32 * sin(t * 1.1 + fk * 2.1),
                                      0.5 + 0.32 * cos(t * 0.9 + fk * 1.7));
                    let d = distance(p, c);
                    f = f + 0.03 / (d * d + 0.002);
                }
                let ball = smoothstep(0.8, 1.3, f);
                let tex = textureSample(_MainTex, uSampler, p);
                let col = mix(tex.rgb, vec3<f32>(0.3, 0.85, 1.0), ball);
                return vec4<f32>(col * input.color.rgb, tex.a);
            }
            """;

        private const string WgslShadow = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let off = vec2<f32>(uTransform.params.z, uTransform.params.w);
                let a = textureSampleLevel(_MainTex, uSampler, input.texCoord - off, 0.0).a;
                return vec4<f32>(0.0, 0.0, 0.0, a * 0.6);
            }
            """;

        private const string WgslPixelate = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let cells = max(uTransform.params.x, 2.0);
                let uv = floor(input.texCoord * cells) / cells + vec2<f32>(0.5 / cells);
                return textureSample(_MainTex, uSampler, uv) * input.color;
            }
            """;

        private const string WgslInvert = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let c = textureSample(_MainTex, uSampler, input.texCoord) * input.color;
                return vec4<f32>(1.0 - c.rgb, c.a);
            }
            """;

        private const string WgslScanline = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                let c = textureSample(_MainTex, uSampler, input.texCoord) * input.color;
                let scan = 0.85 + 0.15 * sin(input.texCoord.y * uTransform.params.x + uTransform.time * 6.0);
                return vec4<f32>(c.rgb * scan, c.a);
            }
            """;
    }
}
