using System.Numerics;

namespace KFramework.MonoGame
{

    /// <summary>
    /// 对 WebGL 2.0 上下文的封装：负责上下文创建、视口同步、状态切换与资源分配。
    /// 所有绘制都通过 <see cref="SpriteBatch"/> 完成。
    /// </summary>
    public sealed partial class GraphicsDevice : IDisposable
    {
        /// <summary>单批最大精灵数，决定顶点/索引缓冲大小。</summary>
        public const int MaxBatchSize = 4096;

        /// <summary>渲染后端（WebGL 2.0 / WebGPU 二选一）。所有平台层调用都经它下发，本类不再直接碰具体图形 API。</summary>
        internal readonly IGraphicsBackend Backend;

        // 初值必须为 null：SetBlendState 用引用相等做短路，若初值就等于目标值，
        // 首次调用会被跳过，glBlendFunc 永远不下发（表现为画面全黑）。
        private BlendState _blendState = null!;
        private SamplerState _samplerState = null!;
        private RasterizerState _rasterizerState = null!;
        private DepthStencilState _depthStencilState = null!;
        private ulong _sortingKeySource = 1;

        // 材质级状态去重缓存：ApplyMaterial 按「材质内容 + 变换」短路，相同配置不重复跨 JS 下发。
        private BlendState _appliedBlend = null!;
        private SamplerState _appliedSampler = null!;
        private DepthStencilState _appliedDepth = null!;
        private RasterizerState _appliedRasterizer = null!;
        private IShaderProgram _appliedEffect = null!;
        // 效果自带属性（ShaderEffect.SetFloat / Time / Params 等）也要并进去重键：改了值必须重发。
        private int _appliedEffectPropertiesVersion = -1;
        private Matrix4x4 _appliedTransform = Matrix4x4.Identity;
        private Material _appliedMaterial = null!;
        // 每次绘制的属性覆盖块（ShaderPropertyBlock）：按「块实例 + 块的属性版本号」判断有没有变。
        private ShaderPropertyBlock? _appliedPropertyBlock;
        private int _appliedBlockVersion = -1;



        private Viewport _viewport;

        /// <summary>
        /// 当前渲染视口（照 MonoGame：切换渲染目标时会被同步为目标尺寸，切回屏幕时恢复为画布尺寸）。
        /// setter 立即下发 glViewport。
        /// </summary>
        public Viewport Viewport
        {
            get => _viewport;
            set
            {
                _viewport = value;
                Backend.SetViewport(value.X, value.Y, value.Width, value.Height);
            }
        }


        /// <summary>
        /// 当前呈现参数：直接用 <see cref="Game.EngineRuntimeSetting"/> 的那一份，不再在设备里另存一份。
        /// 后备缓冲尺寸由 <see cref="ApplyCanvasSize"/> 从画布同步；<see cref="PresentationParameters.RenderTargetUsage"/>
        /// 决定 SetRenderTarget(null) 切回画布时是否自动清屏（默认 DiscardContents → 清）。
        /// </summary>
        private PresentationParameters PresentationParameters =>
            Game.Current?.EngineRuntimeSetting.PresentationParameters
            ?? throw new InvalidOperationException("Game.Current 尚未初始化，无法读取呈现参数。");

        /// <summary>
        /// WebGL2 上下文是否带 MSAA（<c>antialias</c>）。
        /// </summary>
        /// <remarks>
        /// 照 MonoGame：MSAA 是「创建设备时」决定的属性（SDL 里在窗口/上下文创建前设 MultiSampleSamples），
        /// 上下文建好后就改不了 —— 所以只能在 <see cref="Game"/> / 本类构造时指定。
        /// </remarks>
        public bool Antialias { get; }

        internal GraphicsMetrics _metrics;

        // GC 统计基线：EndFrame 里用当前累计值减去上一帧基线，得到本帧回收次数与分配字节数。
        private long _gcBaseline;
        private long _gcAllocatedBaseline;

        /// <summary>
        /// 渲染统计快照，照 MonoGame 的 GraphicsDevice.Metrics。
        /// 每帧由 <see cref="EndFrame"/> 重置一次（照 MonoGame 在 Present 里重置），跨所有 SpriteBatch 批次累计。
        /// </summary>
        public GraphicsMetrics Metrics { get { return _metrics; } set { _metrics = value; } }

        public int MaxTextureSize { get; }

        public string Renderer { get; }

        public BlendState BlendState => _blendState;
        public SamplerState SamplerState => _samplerState;

        /// <summary>光栅化状态（照 MonoGame 的 GraphicsDevice.RasterizerState）。setter 立即下发到 WebGL。</summary>
        public RasterizerState RasterizerState
        {
            get => _rasterizerState;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                _rasterizerState = value;
                ApplyRasterizerState();
            }
        }

        /// <summary>深度/模板状态（照 MonoGame 的 GraphicsDevice.DepthStencilState）。setter 立即下发到 WebGL。</summary>
        public DepthStencilState DepthStencilState
        {
            get => _depthStencilState;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                _depthStencilState = value;
                ApplyDepthStencilState();
            }
        }

        /// <summary>
        /// 设置剪刀（裁剪）矩形，供"矩形遮罩"使用。坐标采用屏幕左上原点、Y 向下（与精灵批一致）；
        /// 各后端在内部换算成自己的原生坐标（WebGL 左下原点会翻转 Y，Canvas2D 左上原点直接用）。
        /// <para>本方法只设置矩形；是否真正裁剪由当前 <see cref="RasterizerState.ScissorTestEnable"/> 决定，
        /// 通常配合 <c>KFramework.MonoGameExtend.Mask.Mask</c> 的矩形遮罩材质使用。</para>
        /// </summary>
        public void SetScissor(int x, int y, int width, int height)
        {
            if (width < 0) width = 0;
            if (height < 0) height = 0;
            Backend.SetScissor(x, y, width, height);
        }

        /// <summary>取消裁剪：把剪刀矩形恢复到整个当前视口（等于不裁剪）。</summary>
        public void ClearScissor()
        {
            var v = Viewport;
            Backend.SetScissor(v.X, v.Y, v.Width, v.Height);
        }



        public GraphicsDevice(bool antialias = false)
            : this(CreateInitializedBackend(new WebGl20Backend()), antialias)
        {
        }

        /// <summary>
        /// 按指定后端<b>同步</b>创建图形设备（WebGL 2.0 / Canvas2D 的初始化都是同步完成的）。
        /// WebGPU 的初始化是异步的，必须走 <see cref="CreateAsync(GraphicsBackendKind, bool, bool)"/>。
        /// </summary>
        public GraphicsDevice(bool antialias, GraphicsBackendKind backend)
            : this(CreateInitializedBackend(CreateBackend(backend)), antialias)
        {
        }

        /// <summary>按后端种类创建实例（只 new，不初始化）。</summary>
        private static IGraphicsBackend CreateBackend(GraphicsBackendKind kind)
        {
            return kind switch
            {
                GraphicsBackendKind.Canvas2D => new Canvas2DBackend(),
                GraphicsBackendKind.WebGL20 => new WebGl20Backend(),
                GraphicsBackendKind.WebGPU => throw new InvalidOperationException(
                    "WebGPU 的初始化是异步的（requestAdapter / requestDevice），请使用 GraphicsDevice.CreateAsync。"),
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的渲染后端。"),
            };
        }

        /// <summary>
        /// 异步创建图形设备：优先 WebGPU，不可用时回落 WebGL 2.0。
        /// <para>
        /// WebGPU 的 requestAdapter / requestDevice 是<b>异步</b>的，因此必须走本工厂，
        /// 不能像 WebGL 那样在构造函数里同步建好上下文。
        /// </para>
        /// </summary>
        /// <param name="canvasSelector">画布选择器或 DOM id。</param>
        /// <param name="antialias">是否启用 MSAA。</param>
        /// <param name="preferWebGpu">true（默认）：先试 WebGPU，失败则回落 WebGL 2.0。</param>
        public static async Task<GraphicsDevice> CreateAsync(bool antialias = false, bool preferWebGpu = true)
        {
            return await CreateAsync(preferWebGpu ? GraphicsBackendKind.WebGPU : GraphicsBackendKind.WebGL20, antialias)
                         .ConfigureAwait(false);
        }

        /// <summary>
        /// 按指定后端<b>异步</b>创建图形设备（统一入口：WebGPU 的初始化本来就是异步的）。
        /// <paramref name="backend"/> 为 WebGPU 且 <paramref name="allowFallback"/> 为 true 时，
        /// 初始化失败会回落 WebGL 2.0；为 false 则把异常抛给调用方。
        /// </summary>
        public static async Task<GraphicsDevice> CreateAsync(GraphicsBackendKind backend, bool antialias = false,
                                                            bool allowFallback = true)
        {
            if (backend == GraphicsBackendKind.WebGPU)
            {
                try
                {
                    var webgpu = new WebGpuBackend();
                    await webgpu.InitializeAsync().ConfigureAwait(false);
                    return new GraphicsDevice(webgpu, antialias);
                }
                catch (Exception ex) when (allowFallback)
                {
                    PrintTool.Log($"[KFramework.MonoGame] WebGPU 不可用，回落 WebGL 2.0：{ex.Message}");
                    backend = GraphicsBackendKind.WebGL20;
                }
            }

            IGraphicsBackend created = CreateBackend(backend);
            await created.InitializeAsync().ConfigureAwait(false);
            return new GraphicsDevice(created, antialias);
        }

        /// <summary>
        /// 同步初始化后端（仅供 WebGL 构造函数使用）：WebGL 的 InitializeAsync 返回的是已完成的 Task，
        /// 因此这里不会真正阻塞。WebGPU 必须走 <see cref="CreateAsync"/>。
        /// </summary>
        private static IGraphicsBackend CreateInitializedBackend(IGraphicsBackend backend)
        {
            backend.InitializeAsync().GetAwaiter().GetResult();
            return backend;
        }

        /// <summary>后端已初始化完毕后的构造入口（WebGL / WebGPU 共用）。</summary>
        private GraphicsDevice(IGraphicsBackend backend, bool antialias)
        {
            // 画布必须在进入本构造前已创建（CreateAsync / 同步构造路径都会先 EnsureCanvas），
            // 照 MonoGame：先有 GameWindow，再有 GraphicsDevice——后端 Initialize 只认已存在的画布。
            if (HTML_Canvas.Current == null)
                throw new InvalidOperationException(
                    "画布尚未创建：GraphicsDevice 构造前必须先创建画布（照 MonoGame 先窗口后设备的顺序）。");

            Antialias = antialias;

            // 呈现参数不再由设备另存一份，统一用 Game.EngineRuntimeSetting.PresentationParameters；
            // 画布尺寸随后由 ApplyCanvasSize 同步进去。

            Backend = backend;
            MaxTextureSize = Backend.MaxTextureSize;
            Renderer = Backend.Renderer;

            // 设备默认效果写进静态字段（<see cref="ShaderEffect.Default"/>）：材质没指定效果时由程序自己去取它，
            // 因此本类不再持有该字段。
            ShaderEffect.Default = new ShaderEffect(Backend, Backend.CreateShaderProgram());

            ApplyCanvasSize(true);

            // 照 MonoGame：绘制前把状态强制下发一次，保证 2D 绘制不受外部遗留状态影响。
            _rasterizerState = RasterizerState.CullNone;
            ApplyRasterizerState();
            _depthStencilState = DepthStencilState.None;
            ApplyDepthStencilState();
            SetBlendState(BlendState.DefaultBlend);

            PrintTool.Log($"[KFramework.MonoGame] {Backend.Name} 就绪 | {Renderer} | 画布 {Viewport.Width}x{Viewport.Height} | 最大纹理 {MaxTextureSize}");
        }

        /// <summary>
        /// 用自定义着色器源码创建一个可被 <see cref="SpriteBatch.Begin"/> 使用的 <see cref="ShaderEffect"/>。
        /// 返回的效果每帧应写入 <see cref="ShaderEffect.Time"/> / <see cref="ShaderEffect.Params"/>（或任意自定义属性）以驱动动画。
        /// <para>
        /// 源码语言与内容随后端而定：
        /// WebGL2 传入 GLSL ES 3.00 片元着色器源码（顶点由引擎提供）；
        /// WebGPU 传入<b>完整 WGSL 程序</b>（须包含 struct 声明、<c>@group/@binding</c> 资源、<c>@vertex</c> 与
        /// <c>@fragment</c> 入口函数），引擎不拼接前导。
        /// </para>
        /// </summary>
        public ShaderEffect CreateShaderEffect(string fragmentSource, string? vertexSource = null)
        {
            // 自定义程序按后端类型直接实例化公开的具体程序类（后端接口不放通用的创建方法：
            // WebGL 传 GLSL 片元、WebGPU 传完整 WGSL，两边签名语义不同）。
            IShaderProgram program = Backend switch
            {
                WebGl20Backend => new WebGL_ShaderProgram_2D_Custom(fragmentSource),
                WebGpuBackend => new WebGPU_ShaderProgram_2D_Custom(this, fragmentSource),
                _ => throw new NotSupportedException(
                    $"渲染后端「{Backend.Name}」不支持自定义着色器（Canvas2D 没有可编程管线）：请改用 WebGL2 / WebGPU 后端。"),
            };
            // 源码一并存进效果：GpuInstanceBatch / UrpBatch 要拿它去创建"它们那一路"的程序
            //（顶点输入不同，不能复用这个普通精灵程序）。
            return new ShaderEffect(Backend, program, fragmentSource);
        }

        /// <summary>
        /// 收帧（照 MonoGame 的 GraphicsDevice.Present）。
        /// WebGL 后端无需动作（画面由浏览器在 rAF 回调结束时自动合成）；
        /// WebGPU 后端在此结束渲染通道并提交命令缓冲，不调则画面永不呈现。
        /// <para>
        /// 帧末顺带重置渲染统计（照 MonoGame 在 Present 里 <c>_graphicsMetrics = new GraphicsMetrics()</c>）。
        /// 放在这里而不是 <see cref="Clear"/>：一帧内可能清多次屏，而统计要覆盖整帧。
        /// </para>
        /// </summary>
        public void EndFrame()
        {
            Backend.EndFrame();

            long gcNow = System.GC.CollectionCount(0) + System.GC.CollectionCount(1) + System.GC.CollectionCount(2);
            long allocatedNow = System.GC.GetTotalAllocatedBytes(precise: false);
            GraphicsMetrics next = new GraphicsMetrics();
            next._gcCount = gcNow - _gcBaseline;
            next._gcAllocated = allocatedNow - _gcAllocatedBaseline;
            _gcBaseline = gcNow;
            _gcAllocatedBaseline = allocatedNow;
            _metrics = next;
        }

        /// <summary>当前渲染后端名（"WebGL2" / "WebGPU" / "Canvas2D"）。</summary>
        public string BackendName => Backend.Name;

        /// <summary>
        /// 用画布尺寸事件带来的数据同步后备缓冲与视口，返回是否发生了变化。
        /// <para>
        /// 与 <see cref="SyncCanvasSize"/> 的区别：这一版的数据已经随事件过界送到了，
        /// <b>不再为它跨界调一次 <c>GetCanvasSize</c></b> —— 这正是把尺寸改成事件的收益。
        /// </para>
        /// </summary>
        public bool ApplyCanvasSize(bool bSync = false)
        {
            if (bSync) HTML_Canvas.Current.SyncJSInfo();

            if (HTML_Canvas.Current.DrawSize.X <= 0 || HTML_Canvas.Current.DrawSize.Y <= 0) return false;

            PresentationParameters.BackBufferWidth = HTML_Canvas.Current.DrawSize.X;
            PresentationParameters.BackBufferHeight = HTML_Canvas.Current.DrawSize.Y;
            if (HTML_Canvas.Current.DrawSize.X == Viewport.Width && HTML_Canvas.Current.DrawSize.Y == Viewport.Height)
            {
                return false;
            }

            if (_currentRenderTargetCount > 0) return false;
            Viewport = new Viewport(
                0, 
                0, 
                HTML_Canvas.Current.DrawSize.X, 
                HTML_Canvas.Current.DrawSize.Y);
            return true;
        }

        /// <summary>
        /// 读取画布上的一个像素。坐标以**左上角为原点**（与精灵坐标系一致）；
        /// 是否需要换算 Y 轴由后端决定（WebGL 帧缓冲原点在左下）。用于截图式自检。
        /// </summary>
        public Color ReadPixel(int x, int y)
        {
            Span<byte> rgba = stackalloc byte[4];
            Backend.ReadPixel(x, y, Viewport.Height, rgba);
            return new Color(rgba[0], rgba[1], rgba[2], rgba[3]);
        }






        public void Dispose()
        {
            // FBO 缓存、常驻缓冲与着色器程序都归后端所有，随设备一起释放
            //（单个 RT 的 Dispose 会先摘掉自己的条目）。
            Backend.Dispose();
        }
    }
}
