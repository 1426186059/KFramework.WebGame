using System.Diagnostics;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using Matrix4x4 = KFramework.MonoGame.Matrix4x4;

namespace KFramework.Test.WebGPU.Tests
{
    /// <summary>
    /// 自定义 Effect 场景（照 WebGL 侧 MaterialScene 移植）：6 个格子各自一个 <see cref="ShaderEffect"/>
    /// 和一个 <see cref="Material"/>，每格只改一类属性，直接验证
    /// <see cref="ShaderProperties.SetFloat"/>（uPulse）、SetColor（uTint）、SetFloat（uOrientation）、
    /// SetMatrix（uUvMatrix）、SetTexture（uMask）与 SetVector（uParams）落到画面上的效果。
    /// <para>
    /// WebGPU 侧用 WGSL 片元着色器经 <see cref="GraphicsDevice.CreateShaderEffect"/> 真实编译；
    /// 若浏览器不支持 WebGPU 回落 WebGL2，则改用同语义的 GLSL 片元源码。
    /// </para>
    /// </summary>
    public sealed class ShaderEffectScene : DemoScene
    {
        public override string Title => "5) 自定义 Effect";

        protected override string Description
            => "6 格各演示一类 ShaderEffect 属性";

        protected override string Hint
            => "空格暂停 · 点击切朝向 · 悬停换色 · Esc 返回";

        private const int TileCount = 6;

        private readonly Stopwatch _sw = Stopwatch.StartNew();

        private readonly ShaderEffect[] _effects = new ShaderEffect[TileCount];
        private readonly Material[] _materials = new Material[TileCount];
        private readonly Rectangle[] _tiles = new Rectangle[TileCount];
        private readonly int[] _orientations = [0, 0, 1, 0, 0, 0];

        private Texture2D? _chart;
        private Texture2D? _mask;
        private string? _shaderError;

        private float _time;
        private bool _paused;

        private static readonly string[] TileNames =
        [
            "uPulse",
            "uTint",
            "uOrientation",
            "uUvMatrix",
            "uMask",
            "uParams",
        ];

        public override Task LoadContentAsync()
        {
            _chart = MakeTestChart(256);
            _mask = MakeChecker(256, Color.White, new Color(115, 125, 150));

            try
            {
                string source = Device.BackendName == "WebGL2" ? GlslFragmentSource : WgslCompleteSource;
                for (int i = 0; i < TileCount; i++)
                {
                    _effects[i] = Device.CreateShaderEffect(source);
                    _materials[i] = new Material { Effect = _effects[i] };
                }
            }
            catch (Exception ex)
            {
                _shaderError = ex.Message;
                Console.Error.WriteLine($"[ShaderEffectScene] 效果创建失败：{ex.Message}");
            }

            return Task.CompletedTask;
        }

        protected override void UpdateBody()
        {
            if (Input_KeyBoard.GetKeyDown(Keys.Space))
            {
                _paused = !_paused;
            }
            if (!_paused)
            {
                _time = (float)_sw.Elapsed.TotalSeconds;
            }

            LayoutTiles();
            for (int i = 0; i < TileCount; i++)
            {
                if (_tiles[i].Width > 0 && _tiles[i].Contains(Input_Mouse.Position)
                    && Input_Mouse.GetButtonDown(MouseButton.Left))
                {
                    _orientations[i] = (_orientations[i] + 1) % 3;
                }
            }
        }

        public override void Draw()
        {
            SpriteBatch batch = Batch;
            float t = _time;

            batch.Begin();
            DrawHeader(batch);
            DrawScaledFit(batch, Hint, 24f, Device.Viewport.Height - 38f, new Color(110, 130, 170), 0.85f);
            batch.End();

            if (_shaderError is not null)
            {
                batch.Begin();
                DrawLine(batch, $"效果不可用：{_shaderError}", 24f, 96f, new Color(255, 150, 150));
                batch.End();
                return;
            }

            LayoutTiles();

            for (int i = 0; i < TileCount; i++)
            {
                Material material = _materials[i];
                ConfigureMaterial(i, _effects[i], t, _tiles[i].Contains(Input_Mouse.Position));

                // 每格独立材质 + 独立效果实例，故各自 Begin/End，属性值互不串味。
                batch.Begin(material);
                batch.Draw(_chart!, _tiles[i], null, Color.White);
                batch.End();
            }

            batch.Begin();
            for (int i = 0; i < TileCount; i++)
            {
                Rectangle tile = _tiles[i];
                float textY = tile.Y + tile.Height + 2f;
                DrawScaled(batch, TileNames[i], tile.X, textY, new Color(200, 220, 255), 0.85f);
                DrawScaled(batch, TileValueText(i), tile.X, textY + Font.LineSpacing + 4f, new Color(140, 158, 190), 0.85f);
            }
            DrawReadBack(batch);
            batch.End();
        }

        /// <summary>先写全中性值，再把本格要演示的那一项改成有差异的值（属性是效果级状态，漏设会串值）。</summary>
        private void ConfigureMaterial(int index, ShaderEffect effect, float t, bool hover)
        {
            int w = _chart?.Width ?? 256;
            int h = _chart?.Height ?? 256;

            effect.SetVector("uParams", new System.Numerics.Vector4(w, h, 0f, 0f));
            effect.SetColor("uTint", Color.White);
            effect.SetFloat("uPulse", 1f);
            effect.SetFloat("uOrientation", _orientations[index]);
            effect.SetMatrix("uUvMatrix", Matrix4x4.Identity);
            effect.SetTexture("uMask", null);
            effect.SetFloat("uTime", t);

            switch (index)
            {
                case 0:
                    effect.SetFloat("uPulse", 0.65f + 0.35f * MathF.Sin(t * 2.2f) + 0.35f);
                    break;
                case 1:
                    effect.SetColor("uTint", hover ? new Color(255, 255, 255) : CycleTint(t));
                    break;
                case 2:
                    break;
                case 3:
                    effect.SetMatrix("uUvMatrix", RotationAboutCenter(t * 0.6f));
                    break;
                case 4:
                    effect.SetTexture("uMask", _mask);
                    effect.SetVector("uParams", new System.Numerics.Vector4(w, h, 0f, 1f));
                    break;
                default:
                    effect.SetVector("uParams", new System.Numerics.Vector4(w, h, (t * 0.15f) % 1f, 0f));
                    break;
            }
        }

        private string TileValueText(int index)
        {
            ShaderEffect e = _effects[index];
            switch (index)
            {
                case 0:
                    return $"SetFloat = {e.GetFloat("uPulse"):F2}";
                case 1:
                    Color c = e.GetColor("uTint");
                    return $"SetColor = #{c.R:X2}{c.G:X2}{c.B:X2}";
                case 2:
                    return $"SetFloat = {e.GetFloat("uOrientation"):F0}";
                case 3:
                    return "SetMatrix = 旋转";
                case 4:
                    return $"SetTexture = {(e.GetTexture("uMask") is null ? "null" : "棋盘")}";
                default:
                    System.Numerics.Vector4 p = e.GetVector("uParams");
                    return $"SetVector = {p.Z:F2}";
            }
        }

        private void DrawReadBack(SpriteBatch batch)
        {
            ShaderEffect e = _effects[0];
            Color tint = e.GetColor("uTint");
            System.Numerics.Vector4 p = e.GetVector("uParams");

            float y = Device.Viewport.Height - 92f;
            string line1 = $"uPulse={e.GetFloat("uPulse"):F2}  uTint=#{tint.R:X2}{tint.G:X2}{tint.B:X2}  " +
                           $"Orient={e.GetFloat("uOrientation"):F0}";
            string line2 = $"uParams.z={p.Z:F2}  uMask={(e.GetTexture("uMask") is null ? "null" : "棋盘")}  " +
                           $"属性={e.Properties.Count}  版本={e.PropertiesVersion}";

            DrawScaledFit(batch, line1, 24f, y, new Color(120, 200, 160), 0.8f);
            DrawScaledFit(batch, line2, 24f, y + Font.LineSpacing + 4f, new Color(120, 200, 160), 0.8f);
        }

        private void DrawScaled(SpriteBatch batch, string text, float x, float y, Color color, float scale)
        {
            batch.DrawString(Font, text, new Vector2(x, y), color, 0f, Vector2.Zero, scale);
        }

        /// <summary>按视口宽度自动缩小，保证窄屏下读数行与底部提示不被右边缘裁掉。</summary>
        private void DrawScaledFit(SpriteBatch batch, string text, float x, float y, Color color, float maxScale)
        {
            float textWidth = Font.MeasureString(text).X;
            float available = Device.Viewport.Width - x * 2f;
            float scale = textWidth > 0f && textWidth * maxScale > available ? available / textWidth : maxScale;
            DrawScaled(batch, text, x, y, color, scale);
        }

        /// <summary>按视口把 6 个格子排成 2 列（窄屏）或 3 列（宽屏），并留出读数区与底部提示。</summary>
        private void LayoutTiles()
        {
            int cols = Device.Viewport.Width >= 620f ? 3 : 2;
            int rows = (TileCount + cols - 1) / cols;

            float margin = 24f;
            float gapX = 26f;
            float rowGap = 6f;
            float top = 88f;
            float footerReserve = 38f;
            float readbackReserve = 70f;
            float labelArea = 2f * (Font.LineSpacing + 4f);

            float width = Device.Viewport.Width;
            float height = Device.Viewport.Height;

            float byWidth = (width - margin * 2f - gapX * (cols - 1)) / cols;
            float byHeight = (height - top - footerReserve - readbackReserve
                              - rows * labelArea - (rows - 1) * rowGap) / rows;
            float tileSize = MathF.Floor(MathF.Max(96f, MathF.Min(180f, MathF.Min(byWidth, byHeight))));
            float rowPitch = tileSize + labelArea + rowGap;
            float startX = MathF.Max(margin, (width - (cols * tileSize + (cols - 1) * gapX)) / 2f);

            for (int i = 0; i < TileCount; i++)
            {
                int c = i % cols;
                int r = i / cols;
                _tiles[i] = new Rectangle(
                    (int)(startX + c * (tileSize + gapX)),
                    (int)(top + r * rowPitch),
                    (int)tileSize,
                    (int)tileSize);
            }
        }

        private static Color CycleTint(float t)
        {
            Color[] palette =
            [
                new Color(255, 150, 150),
                new Color(150, 255, 180),
                new Color(150, 190, 255),
                new Color(255, 225, 150),
            ];

            float f = t * 0.5f;
            int i0 = (int)(f % palette.Length);
            int i1 = (i0 + 1) % palette.Length;
            float k = f - MathF.Floor(f);
            Color a = palette[i0];
            Color b = palette[i1];

            return new Color((byte)(a.R + (b.R - a.R) * k),
                             (byte)(a.G + (b.G - a.G) * k),
                             (byte)(a.B + (b.B - a.B) * k),
                             (byte)255);
        }

        /// <summary>绕 UV 中心 (0.5, 0.5) 旋转的矩阵（行向量约定：p' = p × M，平移在 M41 / M42）。</summary>
        private static Matrix4x4 RotationAboutCenter(float angle)
        {
            float cs = MathF.Cos(angle);
            float sn = MathF.Sin(angle);

            Matrix4x4 m = Matrix4x4.Identity;
            m.M11 = cs; m.M12 = sn;
            m.M21 = -sn; m.M22 = cs;
            m.M41 = 0.5f - (0.5f * cs - 0.5f * sn);
            m.M42 = 0.5f - (0.5f * sn + 0.5f * cs);
            return m;
        }

        /// <summary>WebGPU 自定义着色器由外部传入完整 WGSL 程序（标准 2D 精灵契约 + 遮罩绑定 + 本效果片元）。</summary>
        private const string WgslCompleteSource = """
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
            @group(0) @binding(3) var uMask : texture_2d<f32>;
            @group(0) @binding(4) var uMaskSampler : sampler;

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

            fn hueShift(c : vec3<f32>, h : f32) -> vec3<f32> {
                let k = vec3<f32>(0.57735);
                let a = h * 6.2831853;
                return c * cos(a) + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - cos(a));
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                var uv = (uTransform.uvMatrix * vec4<f32>(input.texCoord, 0.0, 1.0)).xy;
                if (uTransform.orientation == 1) { uv = vec2<f32>(uv.x, 1.0 - uv.y); }
                else if (uTransform.orientation == 2) { uv = vec2<f32>(1.0 - uv.x, uv.y); }
                let inside = uv.x >= 0.0 && uv.x <= 1.0 && uv.y >= 0.0 && uv.y <= 1.0;

                let sampled = textureSample(_MainTex, uSampler, uv) * input.color;
                var rgb = sampled.rgb;
                rgb = hueShift(rgb, uTransform.params.z);
                rgb = rgb * (uTransform.tint.rgb * uTransform.tint.a * uTransform.pulse);
                let mask = mix(1.0, textureSample(uMask, uMaskSampler, input.texCoord).r, uTransform.params.w);
                let result = vec4<f32>(rgb * mask, sampled.a);
                return select(vec4<f32>(0.0), result, inside);
            }
            """;

        /// <summary>WebGL2 回落用的同源 GLSL 片元着色器（照 WebGL MaterialScene）。</summary>
        private const string GlslFragmentSource = """
            #version 300 es
            precision highp float;
            in vec2 vTexCoord;
            in vec4 vColor;

            uniform sampler2D _MainTex;
            uniform sampler2D uMask;
            uniform float uTime;
            uniform vec4  uParams;
            uniform vec4  uTint;
            uniform float uPulse;
            uniform float uOrientation;
            uniform mat4  uUvMatrix;

            out vec4 fragColor;

            vec3 hueShift(vec3 c, float h){
              const vec3 k = vec3(0.57735);
              float a = h * 6.2831853;
              return c * cos(a) + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - cos(a));
            }

            void main(){
              vec2 uv = (uUvMatrix * vec4(vTexCoord, 0.0, 1.0)).xy;
              if (uOrientation == 1.0) uv.y = 1.0 - uv.y;
              else if (uOrientation == 2.0) uv.x = 1.0 - uv.x;
              if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) { fragColor = vec4(0.0); return; }

              vec4 c = texture(_MainTex, uv) * vColor;
              c.rgb = hueShift(c.rgb, uParams.z);
              c.rgb *= uTint.rgb * uTint.a;
              c.rgb *= uPulse;

              float m = mix(1.0, texture(uMask, vTexCoord).r, uParams.w);
              fragColor = vec4(c.rgb * m, c.a);
            }
            """;
    }
}
