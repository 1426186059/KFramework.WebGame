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
    /// URP 批处理测试：<b>顶层 API 统一，两套底层实现现场对比</b>（按 M 切换）。
    /// <para>
    /// 两条实现共用的机制：
    /// <list type="number">
    ///   <item><description><b>逐物体常量进 UnityPerDraw UBO</b>（<c>unity_ObjectToWorld</c> / UV / 颜色），
    ///   由 C# 指针缓冲 <see cref="AlignmentBufferList{UrpDrawData}"/> 按策略步长排槽。</description></item>
    ///   <item><description><b>逐物体材质属性进 UnityPerMaterial UBO</b>：材质 <see cref="Material.Effect"/> 的默认属性
    ///   与逐笔 <see cref="ShaderPropertyBlock"/> 合并后按物体分槽、C# 反射 std140 打包；
    ///   本页用 4 个不同 <c>uColorScale</c> 的块循环交替，验证逐物体确实取到不同材质属性。</description></item>
    ///   <item><description><b>Merged（默认）</b>把两份 UBO 声明为定长结构体数组，用 <c>gl_InstanceID</c> 索引，
    ///   一次 <c>drawElementsInstanced</c> 覆盖至多 128 个物体；<b>SrpBatcher</b> 则是 Unity 式逐物体换 UBO 绑定范围 + 每物体一次 <c>drawElements</c>。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// 三条路一眼对照（都能"同材质同纹理画 N 个精灵"）：
    /// <list type="table">
    ///   <item><term>第 7 页 <see cref="GpuInstanceBatch"/></term><description>GPU 实例化：DrawCall = 1 / 缓冲容量；逐物体数据走顶点属性（受槽位与格式限制）。</description></item>
    ///   <item><term>第 8 页 <see cref="ShaderPropertyBlock"/></term><description>CPU 合批 + 可变 uniform：块一变就切批，N 个不同块 = N 次 DrawCall。</description></item>
    ///   <item><term>本页 <see cref="UrpBatch"/></term><description>DrawCall = N（不降），但每个物体只重绑一次 UBO 范围；数据走 uniform buffer，矩阵 / 整型 / 任意分量都装得下。</description></item>
    /// </list>
    /// </para>
    /// <para>交互：<b>空格</b>切换物体数量档位（256 / 1024 / 4096），<b>M</b> 切换两套 URP 底层实现（Merged / SrpBatcher）现场对比。</para>
    /// </summary>
    public sealed class UrpBatchScene : DemoScene
    {
        public override string Title => "9) URP 批处理（UrpBatch）：两套底层实现现场对比";

        protected override string Description
            => "M 键切换 Merged（UBO 数组 + gl_InstanceID，一次 draw 覆盖 128 物体）与 SrpBatcher（Unity 式逐物体换 UBO 偏移 + DrawCall=N）；两套都支持逐物体不同材质属性";

        /// <summary>可切换的物体数量档位（空格键循环）。</summary>
        private static readonly int[] CountPresets = [256, 1024, 4096];

        private const float GridLeft = 28f;
        private const float GridTop = 116f;

        private readonly Stopwatch _sw = Stopwatch.StartNew();

        private Texture2D? _chart;
        private SpriteFont? _small;
        private UrpBatch? _urp;

        /// <summary>本批材质（混合 / 采样）；与 SpriteBatch 一样在 <see cref="UrpBatch.Begin"/> 里给。</summary>
        private Material? _material;

        /// <summary>4 份不同的材质属性覆盖块（对应 Unity 的 MaterialPropertyBlock），逐物体按槽进 UnityPerMaterial UBO。</summary>
        private readonly ShaderPropertyBlock[] _blocks = new ShaderPropertyBlock[4];

        /// <summary>4 个块的基准色缩放，每帧在此基础上轻微脉动。</summary>
        private static readonly Vector4[] BaseColorScales =
        [
            new Vector4(1.30f, 0.75f, 0.75f, 1f),
            new Vector4(0.75f, 1.30f, 0.75f, 1f),
            new Vector4(0.75f, 0.75f, 1.30f, 1f),
            new Vector4(1.15f, 1.15f, 0.65f, 1f),
        ];

        private string _error = string.Empty;

        private float _time;
        private UrpMode _mode = UrpMode.Merged;
        private int _presetIndex = 1;
        private int _lastObjects;
        private long _lastDrawCalls = -1;

        /// <summary>组数据（Begin + Add×N）与 GL 提交（End）两段耗时，EMA 平滑。</summary>
        private double _addMs;
        private double _endMs;

        /// <summary>帧间隔（毫秒，EMA）≈ 整帧耗时。</summary>
        private double _frameMs;
        private long _lastFrameTicks;

        public override async Task LoadContentAsync()
        {
            _chart = MakeChecker(64, Color.White, new Color(36, 46, 66));
            _small = new SpriteFont(13f);

            // 材质与 SpriteBatch 一样在 Begin 里给（不占构造函数）。
            _material = new Material
            {
                Blend = BlendState.NonPremultiplied,
            };

            for (int i = 0; i < _blocks.Length; i++)
            {
                _blocks[i] = new ShaderPropertyBlock();
                _blocks[i].SetVector("uColorScale", BaseColorScales[i]);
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
        }

        public override void Update()
        {
            _time = (float)_sw.Elapsed.TotalSeconds;

            if (Input_KeyBoard.GetKeyDown(Keys.Space))
                _presetIndex = (_presetIndex + 1) % CountPresets.Length;

            if (Input_KeyBoard.GetKeyDown(Keys.KeyM))
                _mode = _mode == UrpMode.Merged ? UrpMode.SrpBatcher : UrpMode.Merged;
        }

        public override void Draw()
        {
            SpriteBatch batch = Batch;

            batch.Begin();
            DrawHeader(batch);
            DrawLine(batch, "空格键切换物体数量档位　M 键切换 Merged / SrpBatcher 两套 URP 实现", 28f, 80f, new Color(150, 165, 195));
            DrawFooter(batch);
            batch.End();

            if (_chart is null || _small is null) return;

            if (_urp is null || !_urp.IsSupported)
            {
                batch.Begin();
                DrawLine(batch, $"URP 批处理初始化失败：{_error}", 28f, GridTop, new Color(255, 150, 150));
                DrawLine(batch, $"当前后端（{Device.BackendName}）尚未接入 SRP-Batcher 式的 UBO 绘制。", 28f, GridTop + 24f, new Color(255, 206, 110));
                DrawLine(batch, "WebGL2 后端支持（uniform buffer + bindBufferRange）；WebGPU 需要另一套动态偏移的绑定方式。", 28f, GridTop + 48f, new Color(150, 165, 195));
                batch.End();
                return;
            }

            int count = CountPresets[_presetIndex];

            // 帧间隔：Draw 每帧一次，两次之间 ≈ 整帧耗时。
            long now = Stopwatch.GetTimestamp();
            if (_lastFrameTicks != 0)
                _frameMs = Ema(_frameMs, (now - _lastFrameTicks) * 1000.0 / Stopwatch.Frequency);
            _lastFrameTicks = now;

            // 4 个覆盖块每帧轻微脉动：每个块写进各自的 UnityPerMaterial 槽位，相邻格子的色偏一眼可辨。
            float pulse = 0.92f + 0.08f * MathF.Sin(_time * 2.4f);
            for (int i = 0; i < _blocks.Length; i++)
            {
                Vector4 baseScale = BaseColorScales[i];
                _blocks[i].SetVector("uColorScale", new Vector4(baseScale.X * pulse, baseScale.Y * pulse, baseScale.Z * pulse, 1f));
            }

            long beforeDraws = Device.Metrics.DrawCount;

            long t0 = Stopwatch.GetTimestamp();
            BeginAdds(count, out float cellW, out float cellH, out float size);
            long t1 = Stopwatch.GetTimestamp();
            int draws = _urp.End();
            long t2 = Stopwatch.GetTimestamp();

            _addMs = Ema(_addMs, (t1 - t0) * 1000.0 / Stopwatch.Frequency);
            _endMs = Ema(_endMs, (t2 - t1) * 1000.0 / Stopwatch.Frequency);
            _lastDrawCalls = Device.Metrics.DrawCount - beforeDraws;
            _lastObjects = count;
            _ = draws;

            // ---- 读数 ----
            batch.Begin();

            bool merged = _mode == UrpMode.Merged;
            float readoutY = Device.Viewport.Height - 172f;
            DrawLine(batch, $"模式 = {_mode}　物体数 = {_lastObjects} → DrawCall 增量 = {_lastDrawCalls}" +
                            (merged ? "（合并 draw：每 128 物体 1 次 drawElementsInstanced）" : "（Unity SRP Batcher：每物体 1 次 drawElements）"),
                28f, readoutY, new Color(120, 200, 160));
            if (merged)
            {
                DrawLine(batch, "UnityPerDraw / UnityPerMaterial 均为定长结构体数组，按 gl_InstanceID 索引；两份 UBO 整段绑定一次，逐物体不同材质属性照旧生效",
                    28f, readoutY + 20f, new Color(255, 206, 110));
                DrawLine(batch, "每段只做：上传本块 UBO 数据 + 1 次 drawElementsInstanced —— 无 256B 对齐填充、无逐物体 bindBufferRange",
                    28f, readoutY + 40f, new Color(180, 220, 255));
            }
            else
            {
                DrawLine(batch, $"UnityPerDraw = 整段 1 次上传（{_lastObjects * UrpDrawData.SizeInBytes / 1024} KB 有效数据）   UnityPerMaterial = 逐物体材质属性槽 1 次上传（C# 反射 std140）",
                    28f, readoutY + 20f, new Color(255, 206, 110));
                DrawLine(batch, "每个物体只做：两次 bindBufferRange（UnityPerDraw + UnityPerMaterial 换偏移）+ drawElements —— 不切程序、不设 uniform",
                    28f, readoutY + 40f, new Color(180, 220, 255));
            }
            DrawLine(batch, $"提交拆分：组数据(Draw×N) = {_addMs:F2} ms　GL 提交(End) = {_endMs:F2} ms　帧间隔 = {_frameMs:F1} ms（≈ {(_frameMs > 0 ? 1000.0 / _frameMs : 0):F0} FPS）",
                28f, readoutY + 60f, new Color(180, 220, 255));
            DrawLine(batch, merged
                ? "注：结构体数组按 std140 紧排（UnityPerDraw 96B/条），不受 UNIFORM_BUFFER_OFFSET_ALIGNMENT 的 256B 填充影响"
                : "注：两份 UBO 的逐物体槽位都按 UNIFORM_BUFFER_OFFSET_ALIGNMENT（运行时查询，常见 256 字节）对齐占位",
                28f, readoutY + 80f, new Color(150, 165, 195));
            DrawLine(batch, $"画布上的格子尺寸 {size:F0} px（每格一个物体，旋转动画）　—　按 M 键现场对比两套实现的 DrawCall 与帧耗时",
                28f, readoutY + 100f, new Color(150, 165, 195));

            batch.End();
        }

        /// <summary>排好 N 个物体（每个一条逐物体常量）。</summary>
        private void BeginAdds(int count, out float cellW, out float cellH, out float size)
        {
            ComputeLayout(count, out int cols, out cellW, out cellH, out size);

            Texture2D chart = _chart!;
            // 锚点放在纹理中心；目标矩形给位置与尺寸，origin 会按 源尺寸 → 矩形尺寸 自动放大（照 SpriteBatch）。
            var origin = new Vector2(chart.Width / 2f, chart.Height / 2f);
            int side = (int)MathF.Round(size);

            _material!.BatchParam.UrpMode = _mode;
            _urp!.Begin(_material!);
            for (int i = 0; i < count; i++)
            {
                int c = i % cols;
                int r = i / cols;

                var center = new Vector2(GridLeft + (c + 0.5f) * cellW, GridTop + (r + 0.5f) * cellH);
                float rotation = _time * 1.2f + (r + c) * 0.06f;

                // 目标矩形：X/Y 是"锚点落点"（origin 给了纹理中心，所以就是精灵中心落在 center），Width/Height 是尺寸
                // —— 语义与 SpriteBatch 的目标矩形重载一致。
                var target = new Rectangle((int)center.X, (int)center.Y, side, side);

                // Draw 的参数与 SpriteBatch 的「目标矩形」重载逐参数对应（末尾多一个逐笔材质属性块）。
                // 块不会切段：4 份不同 uColorScale 都进 UnityPerMaterial 的逐物体槽位。
                ShaderPropertyBlock block = _blocks[(r + c) % _blocks.Length];
                _urp.Draw(chart, target, null, Hue(i * 0.013f), rotation, origin, Vector2.One, SpriteEffects.None, 0f, block);
            }
        }

        /// <summary>方阵布局。</summary>
        private void ComputeLayout(int count, out int cols, out float cellW, out float cellH, out float size)
        {
            cols = (int)MathF.Ceiling(MathF.Sqrt(count));
            int rows = (int)MathF.Ceiling(count / (float)cols);

            float width = Math.Max(64f, Device.Viewport.Width - GridLeft * 2f);
            float height = Math.Max(64f, Device.Viewport.Height - GridTop - 188f);

            cellW = width / cols;
            cellH = height / rows;
            size = MathF.Max(3f, MathF.Min(cellW, cellH) * 0.92f);
        }

        /// <summary>指数滑动平均（0.9/0.1）。</summary>
        private static double Ema(double previous, double value)
            => previous <= 0 ? value : previous * 0.9 + value * 0.1;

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
            _urp?.Dispose();
            _urp = null;
        }
    }
}
