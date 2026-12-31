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
    /// 逐物体变换 / UV / 颜色都进 <c>UnityPerDraw</c> UBO，但材质属性与性能取舍不同：
    /// <list type="number">
    ///   <item><description><b>Cocos（默认，Cocos 合并 VB 思路）</b>：材质 <see cref="Material.Effect"/> 默认属性与逐笔
    ///   <see cref="ShaderPropertyBlock"/> 合并后按物体分槽进 <c>UnityPerMaterial</c> vec4 扁平数组；
    ///   CPU 合并 VB + 逐顶点 <c>aDynBatchId</c> 索引，一次 <c>drawElements</c> 覆盖至多 128 个物体。
    ///   本页默认用 4 个不同 <c>uColorScale</c> 的块循环交替（两套实现都传，保证画面一致），验证逐物体确实取到不同材质属性。</description></item>
    ///   <item><description><b>Unity（Unity 思路）</b>：<c>UnityPerMaterial</c> 材质常驻 GPU（值不变零上传、零重绑），
    ///   每个物体只换一次 <c>UnityPerDraw</c> 动态偏移 + <c>drawElements</c>，DrawCall = 物体数。
    ///   逐笔 <see cref="ShaderPropertyBlock"/> 对应 Unity 的 <c>MaterialPropertyBlock</c>，会踢出 SRP Batcher
    ///   （改绑材质 UBO 覆盖槽，槽 1 起；批内相同块去重、每份只上传一次）；按 B 关掉逐笔块即可看到纯 SRP Batcher 快路径。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// 三条路一眼对照（都能"同材质同纹理画 N 个精灵"）：
    /// <list type="table">
    ///   <item><term>第 7 页 <see cref="GpuInstanceBatch"/></term><description>GPU 实例化：DrawCall = 1 / 缓冲容量；逐物体数据走顶点属性（受槽位与格式限制）。</description></item>
    ///   <item><term>第 8 页 <see cref="ShaderPropertyBlock"/></term><description>CPU 合批 + 可变 uniform：块一变就切批，N 个不同块 = N 次 DrawCall。</description></item>
    ///   <item><term>本页 Unity</term><description>DrawCall = N（不降），但每物体只换一次 UBO 范围；材质常驻、不支持无代价逐笔材质覆盖。</description></item>
    ///   <item><term>本页 Cocos</term><description>DrawCall = ceil(N / 128)；合并 VB + UBO 数组，逐物体材质属性照旧生效。</description></item>
    /// </list>
    /// </para>
    /// <para>交互：<b>空格</b>切换物体数量档位（256 / 1024 / 4096），<b>M</b> 切换两套 URP 底层实现（Cocos / Unity），
    /// <b>B</b> 切换是否传逐笔材质块（保证两种模式画面一致，便于公平对比）。</para>
    /// </summary>
    public sealed class UrpBatchScene : DemoScene
    {
        public override string Title => "9) URP 批处理（UrpBatch）：两套底层实现现场对比";

        protected override string Description
            => "M 键切换 Cocos（合并 VB + aDynBatchId 索引 UBO 数组，一次 draw 覆盖 128 物体）与 Unity（材质常驻 + 逐物体换 UnityPerDraw 偏移 + DrawCall=N）；B 键开关逐笔材质块（Unity 下会踢出 SRP Batcher）";

        /// <summary>与两套 URP 默认片元一致的源码：创建材质级 <see cref="ShaderEffect"/>，供 Unity 常驻材质 UBO 使用。</summary>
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

        /// <summary>材质级效果：Unity 模式下它的 uColorScale 常驻进 UnityPerMaterial UBO 槽 0。</summary>
        private ShaderEffect? _effect;

        /// <summary>4 份不同的材质属性覆盖块（对应 Unity 的 MaterialPropertyBlock），Cocos 模式下逐物体按槽进 UnityPerMaterial UBO。</summary>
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
        private UrpMode _mode = UrpMode.Cocos;
        /// <summary>是否传逐笔材质块（默认开：两套实现画面一致；关掉后 Unity 走纯 SRP Batcher 快路径）。</summary>
        private bool _perObjectBlocks = true;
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
            _effect = Device.CreateShaderEffect(UrpFragmentSource);
            _effect.SetVector("uColorScale", new Vector4(1.15f, 1.05f, 0.90f, 1f));
            _material = new Material
            {
                Blend = BlendState.NonPremultiplied,
                Effect = _effect,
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
                _mode = _mode == UrpMode.Cocos ? UrpMode.Unity : UrpMode.Cocos;

            if (Input_KeyBoard.GetKeyDown(Keys.KeyB))
                _perObjectBlocks = !_perObjectBlocks;
        }

        public override void Draw()
        {
            SpriteBatch batch = Batch;

            batch.Begin();
            DrawHeader(batch);
            DrawLine(batch, "空格键切换物体数量　M 键切换 Cocos / Unity　B 键开关逐笔材质块", 28f, 80f, new Color(150, 165, 195));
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

            // 材质默认色与 4 个覆盖块每帧轻微脉动：
            // Unity 用材质级 uColorScale（常驻槽 0，值不变零上传）；Cocos 用 4 个块交替进逐物体槽。
            float pulse = 0.92f + 0.08f * MathF.Sin(_time * 2.4f);
            _effect!.SetVector("uColorScale", new Vector4(1.15f * pulse, 1.05f * pulse, 0.90f * pulse, 1f));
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

            bool cocos = _mode == UrpMode.Cocos;
            float readoutY = Device.Viewport.Height - 172f;
            DrawLine(batch, $"模式 = {_mode}　物体数 = {_lastObjects} → DrawCall 增量 = {_lastDrawCalls}" +
                            (cocos ? "（Cocos 合并 VB：每 128 物体 1 次 drawElements）" : "（Unity SRP Batcher：每物体 1 次 drawElements）"),
                28f, readoutY, new Color(120, 200, 160));
            if (cocos)
            {
                DrawLine(batch, "UnityPerDraw / UnityPerMaterial 均为 vec4 扁平数组（每物体 96B / layout.SizeInBytes），按 aDynBatchId 索引；两份 UBO 整段绑定一次",
                    28f, readoutY + 20f, new Color(255, 206, 110));
                DrawLine(batch, "每段只做：上传本块 UBO 数据 + 展开合并 VB + 1 次 drawElements —— 无 256B 对齐填充、无逐物体 bindBufferRange",
                    28f, readoutY + 40f, new Color(180, 220, 255));
            }
            else
            {
                DrawLine(batch, $"UnityPerDraw = 整段 1 次上传（{_lastObjects * UrpDrawData.SizeInBytes / 1024} KB 有效数据）   UnityPerMaterial = 材质常驻槽 0（值不变零上传、零重绑）",
                    28f, readoutY + 20f, new Color(255, 206, 110));
                DrawLine(batch, _perObjectBlocks
                    ? "逐笔材质块已开（踢出 SRP Batcher）：批内相同块去重上传到覆盖槽（槽 1 起），每物体按槽位绑定；按 B 关掉即可只绑一次"
                    : "每个物体只做：一次 bindBufferRange（只换 UnityPerDraw 偏移）+ drawElements —— 不切程序、不设 uniform、不换材质槽",
                    28f, readoutY + 40f, new Color(180, 220, 255));
            }
            DrawLine(batch, $"提交拆分：组数据(Draw×N) = {_addMs:F2} ms　GL 提交(End) = {_endMs:F2} ms　帧间隔 = {_frameMs:F1} ms（≈ {(_frameMs > 0 ? 1000.0 / _frameMs : 0):F0} FPS）",
                28f, readoutY + 60f, new Color(180, 220, 255));
            DrawLine(batch, cocos
                ? "注：vec4 扁平数组按 std140 紧排（UnityPerDraw 96B/条），不受 UNIFORM_BUFFER_OFFSET_ALIGNMENT 的 256B 填充影响"
                : "注：UnityPerDraw 逐物体槽按 UNIFORM_BUFFER_OFFSET_ALIGNMENT（运行时查询，常见 256 字节）对齐；逐笔 ShaderPropertyBlock 会踢出 SRP Batcher",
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
                // 两套实现都传同一组 4 份块，保证画面完全一致：Cocos 进逐物体槽，Unity 则按 MaterialPropertyBlock 踢出批。
                ShaderPropertyBlock? block = _perObjectBlocks
                    ? _blocks[(r + c) % _blocks.Length]
                    : null;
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
            _effect?.Dispose();
            _effect = null;
        }
    }
}
