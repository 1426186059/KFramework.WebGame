using System;
using System.Diagnostics;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;
// 引擎自带 Vector2（KFramework.MonoGame.Vector2），与 System.Numerics 同名：
// 这里只给 Vector4（材质常量）起个别名，避免同文件两个 using 造成 Vector2 二义。
using Vector4 = System.Numerics.Vector4;

namespace KFramework.Test.WebGL20.Tests
{
    /// <summary>
    /// 三条批处理路线的现场对比页：<b>URP（<see cref="UrpBatch"/>）/ CPU 合批（<see cref="SpriteBatch"/>）/ GPU 实例化（<see cref="GpuInstanceBatch"/>）</b>，
    /// 用同一批物体（同布局、同颜色、同旋转、同纹理、同材质数），按 M 键切换路径、B 键切换材质数量档位，读数表实时对比。
    /// <para>
    /// 三条路的本质差别：
    /// <list type="number">
    ///   <item><description><b>URP</b>（<see cref="WebGL_ShaderProgram_2D_Urp"/>，照 Unity SRP Batcher）：
    ///   <c>UnityPerMaterial</c> 材质常驻 GPU（值不变零上传、零重绑），每个物体只换一次 <c>UnityPerDraw</c> 动态偏移 + <c>drawElements</c>，
    ///   DrawCall = 物体数；逐笔 <see cref="ShaderPropertyBlock"/> 对应 Unity 的 <c>MaterialPropertyBlock</c>，会踢出 SRP Batcher
    ///   （改绑材质 UBO 的临时覆盖槽；批内相同块去重、内容不变不重传；各材质默认值按材质常驻分槽）。</description></item>
    ///   <item><description><b>SpriteBatch</b>（CPU 合批）：几何在 C# 侧展开成逐顶点（每精灵 4×28 = 112 字节）再整段上传；
    ///   分批键 = 纹理 + 属性块，<b>块一变就另起一段</b>（所以材质越多/切换越频繁，DrawCall 越多）；单次 draw 上限 4096 个四边形。</description></item>
    ///   <item><description><b>GpuInstanceBatch</b>（GPU 实例化）：单位四边形 + 逐实例数据（84 字节/实例，<c>vertexAttribDivisor = 1</c>），
    ///   一次 <c>drawElementsInstanced</c> 画完整批（DrawCall 最少）；但<b>不接受逐笔 <see cref="ShaderPropertyBlock"/></b> ——
    ///   一次实例化 draw 只有一份 uniform，装不下逐物体材质属性（本页开材质块时它忽略块，画面无 <c>uColorScale</c> 差异）。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// 材质数量档位（B 键）：<b>无覆盖</b>（只用材质默认值）/ <b>少材质</b>（4 份块）/ <b>多材质</b>（256 份块）。
    /// 物体按连续区块分配块：少材质时 SpriteBatch 只需 4 段，多材质时被切成 256 段；
    /// URP 则把不同块去重进临时覆盖槽（排在常驻材质槽之后，按需翻倍扩容），DrawCall 恒等于物体数；
    /// GPU 实例化 DrawCall 恒为 1 但无法表达逐物体材质差异 —— 这就是三条路的取舍。
    /// </para>
    /// <para>交互：<b>空格</b>切换物体数量档位（256 / 1024 / 4096），<b>M</b> 切换路径（URP / SpriteBatch / GPU 实例化），
    /// <b>B</b> 切换材质数量档位（无覆盖 / 少 4 块 / 多 256 块）。切换数量或材质档位会清空读数表，保证同一条件下对比。</para>
    /// </summary>
    public sealed class UrpBatchScene : DemoScene
    {
        public override string Title => "9) URP / SpriteBatch / GPU 实例化：三条路现场对比";

        protected override string Description
            => "同物体同材质数切换三条路：URP（材质常驻 + 逐物体换 UnityPerDraw 偏移，DrawCall=N）、SpriteBatch（CPU 合批，块一变就切批）、GPU 实例化（DrawCall=1，不支持逐笔材质块）";

        private enum PathKind
        {
            Urp = 0,
            SpriteBatch = 1,
            GpuInstance = 2,
        }

        /// <summary>每条路最近一次的读数（切换路径后保留，汇总成对比表）。</summary>
        private struct PathStats
        {
            public double AddMs;
            public double EndMs;
            public double FrameMs;
            public long DrawCalls;
            public bool HasValue;
        }

        private const int MaxBlocks = 256;
        private const int FewBlocks = 4;
        private const int ManyBlocks = MaxBlocks;

        /// <summary>与 URP 默认片元一致的源码：<c>UnityPerMaterial</c> 常量块，供材质常驻 UBO 使用。</summary>
        private const string UrpFragmentSource =
@"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;
layout(std140) uniform UnityPerMaterial
{
    vec4 uColorScale;
};
uniform sampler2D _MainTex;
out vec4 fragColor;
void main()
{
    fragColor = texture(_MainTex, vTexCoord) * vColor * uColorScale;
}";

        /// <summary>SpriteBatch 用：uColorScale 是普通 uniform（逐笔块也会改它，块一变就切批）。</summary>
        private const string SpriteFragmentSource =
@"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;
uniform vec4 uColorScale;
uniform sampler2D _MainTex;
out vec4 fragColor;
void main()
{
    fragColor = texture(_MainTex, vTexCoord) * vColor * uColorScale;
}";

        /// <summary>GPU 实例化用：没有逐实例材质覆盖（一次实例化 draw 只有一份 uniform），只保留逐实例颜色与纹理。</summary>
        private const string InstanceFragmentSource =
@"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;
uniform sampler2D _MainTex;
out vec4 fragColor;
void main()
{
    fragColor = texture(_MainTex, vTexCoord) * vColor;
}";

        /// <summary>可切换的物体数量档位（空格键循环）。</summary>
        private static readonly int[] CountPresets = [256, 1024, 4096];

        private const float GridLeft = 28f;
        private const float GridTop = 116f;

        private readonly Stopwatch _sw = Stopwatch.StartNew();

        private Texture2D? _chart;
        private SpriteFont? _small;
        private UrpBatch? _urp;
        private GpuInstanceBatch? _instances;

        /// <summary>URP / SpriteBatch / GPU 实例化各一份材质（同一套混合状态，各自挂不同的 Effect）。</summary>
        private Material? _urpMaterial;
        private Material? _spriteMaterial;
        private Material? _instanceMaterial;

        /// <summary>三个材质级 Effect：URP 的 uColorScale 走 UBO，SpriteBatch 的走普通 uniform，GPU 实例化没有。</summary>
        private ShaderEffect? _urpEffect;
        private ShaderEffect? _spriteEffect;
        private ShaderEffect? _instanceEffect;

        /// <summary>最多 256 份材质属性块（对应 Unity 的 MaterialPropertyBlock），供「少材质 / 多材质」档位按区块取用。</summary>
        private readonly ShaderPropertyBlock[] _blocks = new ShaderPropertyBlock[MaxBlocks];

        /// <summary>4 个基准色缩放，派生出 256 份不同颜色的块。</summary>
        private static readonly Vector4[] BaseColorScales =
        [
            new Vector4(1.30f, 0.75f, 0.75f, 1f),
            new Vector4(0.75f, 1.30f, 0.75f, 1f),
            new Vector4(0.75f, 0.75f, 1.30f, 1f),
            new Vector4(1.15f, 1.15f, 0.65f, 1f),
        ];

        private string _error = string.Empty;

        private float _time;
        private PathKind _path = PathKind.Urp;

        /// <summary>材质数量档位：0 = 只用材质默认值，4 = 少材质，256 = 多材质。</summary>
        private int _blockCount;

        private int _presetIndex = 1;
        private int _lastObjects;

        /// <summary>三条路各自的最近读数（切换数量 / 材质档位时清空）。</summary>
        private readonly PathStats[] _stats = new PathStats[3];

        private long _lastFrameTicks;

        public override async Task LoadContentAsync()
        {
            _chart = MakeChecker(64, Color.White, new Color(36, 46, 66));
            _small = new SpriteFont(13f);

            _urpEffect = Device.CreateUrpShaderEffect(UrpFragmentSource);
            _urpEffect.SetVector("uColorScale", new Vector4(1.15f, 1.05f, 0.90f, 1f));
            _urpMaterial = new Material
            {
                Blend = BlendState.NonPremultiplied,
                Effect = _urpEffect,
            };

            _spriteEffect = Device.CreateShaderEffect(SpriteFragmentSource);
            _spriteEffect.SetVector("uColorScale", new Vector4(1.15f, 1.05f, 0.90f, 1f));
            _spriteMaterial = new Material
            {
                Blend = BlendState.NonPremultiplied,
                Effect = _spriteEffect,
            };

            _instanceEffect = Device.CreateGpuInstanceShaderEffect(InstanceFragmentSource);
            _instanceMaterial = new Material
            {
                Blend = BlendState.NonPremultiplied,
                Effect = _instanceEffect,
            };

            for (int i = 0; i < _blocks.Length; i++)
            {
                _blocks[i] = new ShaderPropertyBlock();
                _blocks[i].SetVector("uColorScale", BlockColor(i, 1f));
            }

            try
            {
                _urp = new UrpBatch(Device);
            }
            catch (Exception ex)
            {
                _error = ex.Message;
                Console.Error.WriteLine($"[UrpBatchScene] URP 批处理初始化失败：{ex.Message}");
            }

            try
            {
                _instances = new GpuInstanceBatch(Device);
            }
            catch (Exception ex)
            {
                _error = ex.Message;
                Console.Error.WriteLine($"[UrpBatchScene] 实例化初始化失败：{ex.Message}");
            }
        }

        public override void Update()
        {
            _time = (float)_sw.Elapsed.TotalSeconds;

            if (Input_KeyBoard.GetKeyDown(Keys.Space))
            {
                _presetIndex = (_presetIndex + 1) % CountPresets.Length;
                ResetStats();
            }

            if (Input_KeyBoard.GetKeyDown(Keys.KeyM))
            {
                _path = (PathKind)(((int)_path + 1) % 3);
            }

            if (Input_KeyBoard.GetKeyDown(Keys.KeyB))
            {
                _blockCount = _blockCount == 0 ? FewBlocks : _blockCount == FewBlocks ? ManyBlocks : 0;
                ResetStats();
            }
        }

        private void ResetStats()
        {
            Array.Clear(_stats, 0, _stats.Length);
            _lastFrameTicks = 0;
        }

        public override void Draw()
        {
            SpriteBatch batch = Batch;

            batch.Begin();
            DrawHeader(batch);
            DrawLine(batch, "空格切换物体数（256/1024/4096）　M 切换路径（URP / SpriteBatch / GPU 实例化）　B 切换材质数（无覆盖 / 少 4 / 多 256）",
                28f, 80f, new Color(150, 165, 195));
            DrawFooter(batch);
            batch.End();

            if (_chart is null || _small is null) return;

            if (!IsPathSupported(_path))
            {
                batch.Begin();
                DrawLine(batch, $"当前路径不可用：{PathName(_path)}（{_error}）", 28f, GridTop, new Color(255, 150, 150));
                DrawLine(batch, $"当前后端（{Device.BackendName}）尚未接入该批处理路径；按 M 切换到其它路径。", 28f, GridTop + 24f, new Color(255, 206, 110));
                batch.End();
                return;
            }

            int count = CountPresets[_presetIndex];

            // 帧间隔：Draw 每帧一次，两次之间 ≈ 整帧耗时。
            long now = Stopwatch.GetTimestamp();
            int pathIndex = (int)_path;
            if (_stats[pathIndex].HasValue && _lastFrameTicks != 0)
            {
                double frameMs = (now - _lastFrameTicks) * 1000.0 / Stopwatch.Frequency;
                _stats[pathIndex].FrameMs = Ema(_stats[pathIndex].FrameMs, frameMs);
            }
            _lastFrameTicks = now;

            // 材质默认色与各块每帧轻微脉动。
            float pulse = 0.92f + 0.08f * MathF.Sin(_time * 2.4f);
            _urpEffect!.SetVector("uColorScale", new Vector4(1.15f * pulse, 1.05f * pulse, 0.90f * pulse, 1f));
            _spriteEffect!.SetVector("uColorScale", new Vector4(1.15f * pulse, 1.05f * pulse, 0.90f * pulse, 1f));
            for (int i = 0; i < _blocks.Length; i++)
            {
                _blocks[i].SetVector("uColorScale", BlockColor(i, pulse));
            }

            long beforeDraws = Device.Metrics.DrawCount;

            long t0 = Stopwatch.GetTimestamp();
            switch (_path)
            {
                case PathKind.Urp:
                    BeginUrp(count);
                    break;
                case PathKind.SpriteBatch:
                    BeginSpriteBatch(count);
                    break;
                default:
                    BeginGpuInstance(count);
                    break;
            }
            long t1 = Stopwatch.GetTimestamp();
            switch (_path)
            {
                case PathKind.Urp:
                    _ = _urp!.End();
                    break;
                case PathKind.SpriteBatch:
                    batch.End();
                    break;
                default:
                    _ = _instances!.End();
                    break;
            }
            long t2 = Stopwatch.GetTimestamp();

            double addMs = (t1 - t0) * 1000.0 / Stopwatch.Frequency;
            double endMs = (t2 - t1) * 1000.0 / Stopwatch.Frequency;
            long drawCalls = Device.Metrics.DrawCount - beforeDraws;

            _stats[pathIndex].AddMs = Ema(_stats[pathIndex].AddMs, addMs);
            _stats[pathIndex].EndMs = Ema(_stats[pathIndex].EndMs, endMs);
            _stats[pathIndex].DrawCalls = drawCalls;
            _stats[pathIndex].HasValue = true;
            _lastObjects = count;

            // ---- 读数 ----
            batch.Begin();

            float readoutY = Device.Viewport.Height - 200f;
            DrawLine(batch, $"物体数 = {_lastObjects}　当前路径 = {PathName(_path)}（M 切换）　材质档位 = {BlockModeName()}（B 切换）",
                28f, readoutY, new Color(120, 200, 160));
            DrawLine(batch, StatsLine(PathKind.Urp, "URP"), 28f, readoutY + 20f, StatsColor(PathKind.Urp));
            DrawLine(batch, StatsLine(PathKind.SpriteBatch, "SpriteBatch"), 28f, readoutY + 40f, StatsColor(PathKind.SpriteBatch));
            DrawLine(batch, StatsLine(PathKind.GpuInstance, "GPU实例化"), 28f, readoutY + 60f, StatsColor(PathKind.GpuInstance));
            DrawLine(batch, PathNote(), 28f, readoutY + 80f, new Color(255, 206, 110));
            DrawLine(batch, _blockCount == 0
                ? "材质档位 = 无覆盖：三条路都只用材质默认 uColorScale（GPU 实例化没有 uColorScale）= 同一材质，适合对比纯吞吐"
                : _blockCount == FewBlocks
                    ? "材质档位 = 少材质（4 份块按区块连续分配）：SpriteBatch 切 4 段；URP 去重成 4 个覆盖槽；GPU 实例化忽略块（无法表达逐物体材质）"
                    : "材质档位 = 多材质（256 份块按区块连续分配）：SpriteBatch 切 256 段；URP 覆盖槽扩到 256 个且每帧上传；GPU 实例化忽略块",
                28f, readoutY + 100f, new Color(180, 220, 255));
            DrawLine(batch, $"格子尺寸 {MathF.Round(LayoutSize(_lastObjects))} px（每格一个物体，旋转动画）　读数表随路径切换累积，切数量/材质档位会清空",
                28f, readoutY + 120f, new Color(150, 165, 195));

            batch.End();
        }

        private bool IsPathSupported(PathKind path)
        {
            return path switch
            {
                PathKind.Urp => _urp != null && _urp.IsSupported,
                PathKind.SpriteBatch => true,
                _ => _instances != null && _instances.IsSupported,
            };
        }

        private static string PathName(PathKind path)
        {
            return path switch
            {
                PathKind.Urp => "URP",
                PathKind.SpriteBatch => "SpriteBatch",
                _ => "GPU实例化",
            };
        }

        private string BlockModeName()
        {
            return _blockCount == 0 ? "无覆盖（1 份默认材质）"
                : _blockCount == FewBlocks ? $"少材质（{FewBlocks} 块）"
                : $"多材质（{ManyBlocks} 块）";
        }

        private string StatsLine(PathKind path, string name)
        {
            string mark = path == _path ? "▶ " : "   ";
            if (!IsPathSupported(path))
            {
                return $"{mark}{name}：当前后端不支持";
            }
            PathStats s = _stats[(int)path];
            if (!s.HasValue)
            {
                return $"{mark}{name}：未测（按 M 切到该路径看一次）";
            }
            double submit = s.AddMs + s.EndMs;
            return $"{mark}{name}：DrawCall = {s.DrawCalls}　组数据 = {s.AddMs:F2} ms　GL 提交 = {s.EndMs:F2} ms　合计 = {submit:F2} ms　帧间隔 = {s.FrameMs:F1} ms（{(s.FrameMs > 0 ? 1000.0 / s.FrameMs : 0):F0} FPS）";
        }

        private Color StatsColor(PathKind path)
        {
            return path == _path ? new Color(180, 220, 255) : new Color(120, 140, 165);
        }

        private string PathNote()
        {
            return _path switch
            {
                PathKind.Urp => "URP：UnityPerMaterial 按材质常驻分槽（一材质一槽）；逐物体只换 UnityPerDraw 偏移 + drawElements（DrawCall=N）；逐笔块去重进临时覆盖槽",
                PathKind.SpriteBatch => "SpriteBatch：C# 展开逐顶点（112 B/精灵）整段上传，按纹理 + 属性块切批（块一变就多一次 drawElements）",
                _ => "GPU 实例化：单位四边形 + 逐实例 84 B，一次 drawElementsInstanced 画完整批（DrawCall=1）；不接受逐笔块",
            };
        }

        /// <summary>物体 i 对应的材质块编号：按连续区块分配（前 count/blockCount 个物体用块 0，依此类推）。</summary>
        private int BlockIndexFor(int i, int count)
        {
            if (_blockCount <= 0)
            {
                return -1;
            }
            int index = (int)((long)i * _blockCount / count);
            return index < _blockCount ? index : _blockCount - 1;
        }

        private void BeginUrp(int count)
        {
            ComputeLayout(count, out int cols, out float cellW, out float cellH, out float size);
            Texture2D chart = _chart!;
            var origin = new Vector2(chart.Width / 2f, chart.Height / 2f);
            int side = (int)MathF.Round(size);

            _urp!.Begin(_urpMaterial!);
            for (int i = 0; i < count; i++)
            {
                int c = i % cols;
                int r = i / cols;
                var center = new Vector2(GridLeft + (c + 0.5f) * cellW, GridTop + (r + 0.5f) * cellH);
                float rotation = _time * 1.2f + (r + c) * 0.06f;
                var target = new Rectangle((int)center.X, (int)center.Y, side, side);

                int bi = BlockIndexFor(i, count);
                ShaderPropertyBlock? block = bi >= 0 ? _blocks[bi] : null;
                _urp.Draw(chart, target, null, Hue(i * 0.013f), rotation, origin, Vector2.One, SpriteEffects.None, 0f, block);
            }
        }

        private void BeginSpriteBatch(int count)
        {
            ComputeLayout(count, out int cols, out float cellW, out float cellH, out float size);
            Texture2D chart = _chart!;
            var origin = new Vector2(chart.Width / 2f, chart.Height / 2f);
            int side = (int)MathF.Round(size);

            Batch.Begin(_spriteMaterial!);
            for (int i = 0; i < count; i++)
            {
                int c = i % cols;
                int r = i / cols;
                var center = new Vector2(GridLeft + (c + 0.5f) * cellW, GridTop + (r + 0.5f) * cellH);
                float rotation = _time * 1.2f + (r + c) * 0.06f;
                var target = new Rectangle((int)center.X, (int)center.Y, side, side);

                int bi = BlockIndexFor(i, count);
                ShaderPropertyBlock? block = bi >= 0 ? _blocks[bi] : null;
                Batch.Draw(chart, target, null, Hue(i * 0.013f), rotation, origin, Vector2.One, SpriteEffects.None, 0f, block);
            }
        }

        private void BeginGpuInstance(int count)
        {
            ComputeLayout(count, out int cols, out float cellW, out float cellH, out float size);
            Texture2D chart = _chart!;
            var origin = new Vector2(chart.Width / 2f, chart.Height / 2f);
            int side = (int)MathF.Round(size);

            _instances!.Begin(_instanceMaterial!);
            for (int i = 0; i < count; i++)
            {
                int c = i % cols;
                int r = i / cols;
                var center = new Vector2(GridLeft + (c + 0.5f) * cellW, GridTop + (r + 0.5f) * cellH);
                float rotation = _time * 1.2f + (r + c) * 0.06f;
                var target = new Rectangle((int)center.X, (int)center.Y, side, side);

                _instances.Draw(chart, target, null, Hue(i * 0.013f), rotation, origin, Vector2.One, SpriteEffects.None, 0f);
            }
        }

        /// <summary>指数滑动平均（0.9/0.1），让读数不被单帧抖动带偏。</summary>
        private static double Ema(double previous, double value)
            => previous <= 0 ? value : previous * 0.9 + value * 0.1;

        /// <summary>方阵布局（底部留 200px 给读数表）。</summary>
        private void ComputeLayout(int count, out int cols, out float cellW, out float cellH, out float size)
        {
            cols = (int)MathF.Ceiling(MathF.Sqrt(count));
            int rows = (int)MathF.Ceiling(count / (float)cols);

            float width = Math.Max(64f, Device.Viewport.Width - GridLeft * 2f);
            float height = Math.Max(64f, Device.Viewport.Height - GridTop - 200f);

            cellW = width / cols;
            cellH = height / rows;
            size = MathF.Max(3f, MathF.Min(cellW, cellH) * 0.92f);
        }

        private float LayoutSize(int count)
        {
            ComputeLayout(count, out _, out _, out _, out float size);
            return size;
        }

        /// <summary>第 index 份材质块的颜色缩放：以 4 个基准色为底按索引微调亮度/通道，保证块之间可区分。</summary>
        private static Vector4 BlockColor(int index, float pulse)
        {
            Vector4 b = BaseColorScales[index % BaseColorScales.Length];
            float k = 0.85f + 0.15f * ((index * 37 % 11) / 10f);
            float sw = 1f + 0.12f * ((index * 13 % 5) - 2);
            return new Vector4(b.X * k * pulse, b.Y * k * sw * pulse, b.Z * k * pulse, 1f);
        }

        /// <summary>HSV → RGB（h 取 0~1）：给每个物体一个明显不同的色调（逐物体颜色走逐物体常量）。</summary>
        private static Color Hue(float h)
        {
            h -= MathF.Floor(h);
            float s = 0.75f, v = 1f;
            float i = MathF.Floor(h * 6f);
            float f = h * 6f - i;
            float p = v * (1f - s);
            float q = v * (1f - f * s);
            float t = v * (1f - (1f - f) * s);

            return ((int)i % 6) switch
            {
                0 => new Color(v, t, p),
                1 => new Color(q, v, p),
                2 => new Color(p, v, t),
                3 => new Color(p, q, v),
                4 => new Color(t, p, v),
                _ => new Color(v, p, q),
            };
        }

        public override void Dispose()
        {
            _instances?.Dispose();
            _instances = null;
            _urp?.Dispose();
            _urp = null;
            _urpEffect?.Dispose();
            _urpEffect = null;
            _spriteEffect?.Dispose();
            _spriteEffect = null;
            _instanceEffect?.Dispose();
            _instanceEffect = null;
        }
    }
}
