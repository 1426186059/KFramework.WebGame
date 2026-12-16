using System.Numerics;

namespace KFramework.MonoGame
{

    /// <summary>
    /// 对 WebGL 2.0 上下文的封装：负责上下文创建、视口同步、状态切换与资源分配。
    /// 所有绘制都通过 <see cref="SpriteBatch"/> 完成。
    /// </summary>
    public sealed class GraphicsDevice : IDisposable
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

        // ---- 渲染目标状态（照 MonoGame 的 GraphicsDevice 渲染目标管理） ----

        /// <summary>当前绑定的渲染目标；长度固定为 4，只有前 RenderTargetCount 项有效（照 MonoGame）。</summary>
        private readonly RenderTargetBinding[] _currentRenderTargetBindings = new RenderTargetBinding[4];

        /// <summary>SetRenderTarget(单个) 用的临时数组（照 MonoGame，避免每次分配）。</summary>
        private readonly RenderTargetBinding[] _tempRenderTargetBinding = new RenderTargetBinding[1];

        private int _currentRenderTargetCount;

        // 照 MonoGame 的 GraphicsDevice：Intel 集显对「各分量非 0 即 255」的颜色有清屏硬件快路径，
        // 用紫色会触发性能告警，故 Release 用不透明黑；XNA4 传统的紫色只在 Debug 下保留。
#if DEBUG
        private static Color _discardColor = new Color(68, 34, 136, 255);
#else
        private static Color _discardColor = new Color(0, 0, 0, 255);
#endif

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
        /// 渲染目标在「被绑定」时清屏所用的颜色（照 MonoGame 的 GraphicsDevice.DiscardColor，静态属性）。
        /// 仅对 <see cref="RenderTargetUsage.DiscardContents"/> 的目标生效。
        /// <para>
        /// 默认值照 MonoGame：Debug 为 XNA4 传统的紫色，Release 为黑色（不透明）——
        /// MonoGame 的注释说明：Intel 集显对「分量全 0 或全 255」的清屏有硬件快路径，
        /// 用紫色会触发性能告警，故 Release 改用黑色。
        /// </para>
        /// </summary>
        public static Color DiscardColor
        {
            get { return _discardColor; }
            set { _discardColor = value; }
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

        /// <summary>设备纹理槽（照 MonoGame 的 GraphicsDevice.Textures，本 2D 后端只用单元 0）。</summary>
        public TextureCollection Textures { get; } = new TextureCollection(1);

        /// <summary>设备采样器状态槽（照 MonoGame 的 GraphicsDevice.SamplerStates，本 2D 后端只用单元 0）。</summary>
        public SamplerStateCollection SamplerStates { get; } = new SamplerStateCollection(1);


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

        public void Clear(Color color)
        {
            // 预乘工作流下，gl.clearColor 直接写 RGBA（不经过像素传输的 UNPACK_PREMULTIPLY_ALPHA），
            // 必须在此把 rgb 乘 alpha。否则「RGB 白 + alpha=0」的背景色（CommonColor.Transparent）
            // 清进 MirLabel.ControlTexture 后，上屏 AlphaBlend（源因子 One）会把 RGB=1 直接加上去，
            // 形成文字后面的白色矩形。不透明色 premultiply 后不变，兼容所有既有 Clear 调用。
            if (Game.Current?.EngineInitSetting.PremultiplyAlpha == true)
            {
                color = color.PremultiplyTint();
            }

            // 只累加清屏次数：整个统计快照在帧末（EndFrame）重置，照 MonoGame 在 Present 里重置。
            // 绝不能在这里 new GraphicsMetrics() —— 一帧内可能清多次屏（离屏 RT 逐块清 + 切回画布再清），
            // 那会把本帧已累积的 sprite / draw / primitive 计数全部抹掉，度量退化成"最后一次 Clear 之后"。
            _metrics._clearCount++;

            // 【必须与后端的新通道同步失效材质去重缓存】
            // 开新通道（Backend.Clear → BeginPass）时后端会重置 uniform 槽位编号，并把 0 号槽
            // 回填成单位矩阵、让"当前槽"重新指向它。而上方 ApplyMaterial 是按「材质内容 + 变换」
            // 去重的：缓存里留着上一帧的值，就会判定"配置和上次一样"而直接跳过 effect.Apply ——
            // 本批次的 draw 于是仍旧绑在 0 号槽上，也就是【用单位矩阵代替正交投影】。
            // 精灵坐标被当成 NDC 原样送出，几乎全部落在 [-1,1] 之外被裁掉：
            // 离屏 RT 变成一块纯背景色的死矩形，画布上也只残留下零星内容。
            // 这里同步清掉去重标记，保证每个新通道都真正下发一次状态与变换矩阵。
            //
            // 【这不是 MonoGame 的做法，MonoGame 里没有也不需要这一步】
            // MonoGame 的 SpriteBatch 在提交前（End → Setup()，仅 Immediate 模式在 Begin）【全量下发】
            // 混合 / 深度 / 剔除 / 采样与 _spritePass，且原生 GL / DX 调用便宜，所以不存在
            // "缓存以为没变、实际状态已经变了"的裂缝，它的 Clear 里自然没有东西要失效。
            // 本引擎为省 Web/WASM 的跨 JS 调用引入了 ApplyMaterial 去重，又让后端用"槽位"管理 uniform，
            // 两者叠加才产生这条裂缝 —— 这句是本引擎特有的必要配套。
            // 将来若砍掉去重缓存（回到每批全量下发），这句与 ApplyMaterial 里那组 _appliedXxx 可一起删除。
            InvalidateMaterialCache();

            Backend.Clear(color);
        }

        /// <summary>
        /// 让下一次 <see cref="ApplyMaterial"/> 必定完整下发（只失效去重标记，不改真状态）。
        /// 用于"后端侧的状态已被重置、而本类的去重缓存还以为没变"的场合（见 <see cref="Clear"/>）。
        /// </summary>
        private void InvalidateMaterialCache()
        {
            _appliedBlend = null!;
            _appliedSampler = null!;
            _appliedDepth = null!;
            _appliedRasterizer = null!;
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedTransform = Matrix4x4.Identity;
            _appliedMaterial = null!;
            _appliedPropertyBlock = null;
            _appliedBlockVersion = -1;
        }

        internal void SetBlendState(BlendState state)
        {
            if (ReferenceEquals(_blendState, state)) return;
            _blendState = state;
            Backend.SetBlendState(state);
        }

        /// <summary>
        /// 把当前 <see cref="RasterizerState"/> 下发给后端（照 MonoGame 的 RasterizerState.Apply）。
        /// <see cref="CullMode.Off"/> 关闭剔除；Front / Back 剔除对应朝向的面。
        /// 每次 <see cref="SpriteBatch.Begin"/> / <see cref="GpuInstanceBatch.Begin"/> / <see cref="UrpBatch.Begin"/>
        /// 都会重新设置，因此绘制前状态始终被强制回 2D 设定，不受外部遗留状态影响。
        /// </summary>
        private void ApplyRasterizerState()
        {
            Backend.ApplyRasterizerState(_rasterizerState);
        }

        /// <summary>
        /// 把当前 <see cref="DepthStencilState"/> 下发给后端（照 MonoGame 的 DepthStencilState.Apply）。
        /// 切换深度测试开关并下发写入掩码与比较函数；SpriteBatch 默认用
        /// <see cref="DepthStencilState.None"/>（关闭深度测试）。
        /// </summary>
        private void ApplyDepthStencilState()
        {
            Backend.ApplyDepthStencilState(_depthStencilState);
        }

        /// <summary>
        /// 记录当前期望的采样参数（不再直接下发：实际 texParameteri 在 <see cref="ApplyMaterial_MainTexture"/> 里
        /// 按「每张纹理记住自己已应用的采样器」惰性下发，避免每次换纹理重发 4 次 texParameteri）。
        /// </summary>
        internal void SetSamplerState(SamplerState state)
        {
            _samplerState = state;
        }

        /// <summary>
        /// 应用材质的主贴图（等价 Unity <c>material.mainTexture</c>）：实际 GPU 绑定下沉到当前 program 的
        /// <see cref="IShaderProgram.ApplyMainTexture"/>，本方法只维护设备侧的 TextureCollection 镜像与统计。
        /// </summary>
        internal void ApplyMaterial_MainTexture(Texture2D texture)
        {
            if (_appliedEffect is not null)
            {
                // 2D 精灵路径：实际 GPU 绑定由当前 program 统一处理（逐贴图采样器优先）。
                Backend.ApplyMainTexture(_appliedEffect, texture);
            }
            else
            {
                // 3D / 实例化 / URP 路径绕过了 ApplyMaterial（_appliedEffect 为空），直接走后端绑定。
                Backend.BindTexture(texture);
                SamplerState effectiveSampler = texture.ImportSetting.ResolveSampler(_samplerState);
                if (!ReferenceEquals(texture._appliedSampler, effectiveSampler))
                {
                    Backend.SetSamplerState(effectiveSampler);
                    texture._appliedSampler = effectiveSampler;
                }
            }

            Textures[0] = texture;
            _metrics._textureCount++;   // 照 MonoGame 的 TextureCollection：真正下发纹理绑定时计数
            SamplerStates[0] = texture.ImportSetting.Sampler ?? _samplerState;
        }

        /// <summary>
        /// 按「材质内容 + 变换」下发渲染状态。与上次完全一致则整体跳过（省去 blend / depth / rasterizer /
        /// 着色器切换与矩阵上传这一串跨 JS 调用）。材质正是 Unity 的 Material：打包效果 + 采样/混合/深度/剔除状态。
        /// <para>
        /// <b>调用时机</b>：一个批（Begin/End）只有一个材质，所以 <see cref="SpriteBatch"/> 在
        /// <b>提交前（<c>FlushBatch</c>）</b>调它一次即可，批内每段不再重复调用 —— 不在 <c>Begin</c> 里调：
        /// 空批就不必白设状态，且批中途若发生 <c>Clear</c>（会让本类的去重缓存失效、后端重置 uniform 槽位），
        /// 提交那一刻仍能把状态拉回确定值。
        /// 只有「带属性块」的段才需要再调一次（块值必须逐段生效，块结束后还要再用
        /// <paramref name="properties"/> = null 调一次把材质默认值发回去）。
        /// <see cref="GpuInstanceBatch"/> / <see cref="UrpBatch"/> 走的是 <see cref="ApplyRenderStates"/>，
        /// 它们各自的着色器程序不由本方法管理。
        /// </para>
        /// </summary>
        internal void ApplyMaterial(
            Material material, 
            Matrix4x4 transform, 
            ShaderPropertyBlock? properties,
            SamplerState sampler)
        {
            // SpriteBatch.Begin 已把空效果落到设备默认效果，这里直接取。
            ShaderEffect effect = material.Effect!;
            IShaderProgram program = effect.Program;

            // 动画效果每帧都要重灌 uTime / 自定义参数，不做材质去重短路。
            bool animated = effect.IsAnimated;
            // 效果自带属性（PropertiesVersion 变了）、每次绘制的属性覆盖块（换实例或改值）都必须重发，
            // 故把它们一起并进去重键。
            bool sameProperties = ReferenceEquals(_appliedMaterial, material)
                                  && _appliedEffectPropertiesVersion == effect.PropertiesVersion
                                  && ReferenceEquals(_appliedPropertyBlock, properties)
                                  && _appliedBlockVersion == (properties?.PropertiesVersion ?? -1);
            if (!animated
                && sameProperties
                && ReferenceEquals(_appliedBlend, material.Blend)
                && ReferenceEquals(_appliedSampler, sampler)
                && ReferenceEquals(_appliedDepth, material.DepthStencil)
                && ReferenceEquals(_appliedRasterizer, material.Rasterizer)
                && ReferenceEquals(_appliedEffect, program)
                && _appliedTransform.Equals(transform))
            {
                return;
            }

            // 着色器程序真的换了才算一次切换（照 MonoGame 用 dirty 标志：只在真正下发时计数）。
            // 本引擎顶点 / 片元是同一个 program 对象（WebGL 单一 program、WebGPU 单一 pipeline），故两个计数一起加。
            if (!ReferenceEquals(_appliedEffect, program))
            {
                _metrics._vertexShaderCount++;
                _metrics._pixelShaderCount++;
            }

            _appliedBlend = material.Blend;
            _appliedSampler = sampler;
            _appliedDepth = material.DepthStencil;
            _appliedRasterizer = material.Rasterizer;
            _appliedEffect = program;
            _appliedEffectPropertiesVersion = effect.PropertiesVersion;
            _appliedTransform = transform;
            _appliedMaterial = material;
            _appliedPropertyBlock = properties;
            _appliedBlockVersion = properties?.PropertiesVersion ?? -1;

            ApplyRenderStates(material, sampler);
            Backend.ApplyProgram(program, transform, material, properties, sampler);
        }

        /// <summary>
        /// 只下发渲染状态（混合 / 深度 / 剔除 / 采样），<b>不动着色器程序与 uniform</b>。
        /// <para>
        /// 供 <see cref="GpuInstanceBatch"/> / <see cref="UrpBatch"/> 在 <c>Begin</c> 里调用一次：
        /// 一个批只有一个材质，这些状态在整批内不变，所以不必每段（甚至每个物体）前重复下发
        /// —— 它们各自的着色器程序由自己的程序对象管理，不走 <see cref="ApplyMaterial"/>。
        /// </para>
        /// </summary>
        internal void ApplyRenderStates(Material material, SamplerState sampler)
        {
            SetBlendState(material.Blend);      // 内部按引用去重：状态没变就不发跨 JS 调用
            _depthStencilState = material.DepthStencil;
            ApplyDepthStencilState();
            _rasterizerState = material.Rasterizer;
            ApplyRasterizerState();
            _samplerState = sampler;
            Backend.SetSamplerState(sampler);

            // 记下"设备上此刻的渲染状态来自哪个材质"：这几项本就是 ApplyMaterial 去重键的一部分，
            // 与实际下发值保持一致，后续 ApplyMaterial 才不会误判成"状态没变"而跳过。
            _appliedBlend = material.Blend;
            _appliedSampler = sampler;
            _appliedDepth = material.DepthStencil;
            _appliedRasterizer = material.Rasterizer;

            // 但这条路的"程序 / uniform / 投影"不由本方法下发（实例化 / URP 的程序各自管理自己的程序与 VAO），
            // 所以材质身份作废：下一次 ApplyMaterial 必须完整下发（含 UseProgram），
            // 否则会延续上一个程序绘制 —— 与 DrawGpuInstances / DrawUrpSegment 末尾那处作废同一个道理。
            _appliedMaterial = null!;
        }

        /// <summary>
        /// 把若干顶点上传并发起一次索引绘制（照 MonoGame 的 DrawUserIndexedPrimitives）。
        /// 顶点缓冲 / 索引缓冲的绑定与上传由后端负责。
        /// 每调用一次累加一次 DrawCount；PrimitiveCount 同步累加（每个四边形 = 2 三角形）。
        /// SpriteCount 由 <see cref="SpriteBatch"/> 提交时整批累加一次，这里不再加。
        /// </summary>
        internal void Draw2D_Default(VertexPositionColorTexture[] vertices, int start, int end)
        {
            int vRun = end - start;
            if (vRun <= 0) return;
            Backend.Draw2D_Default(vertices, start, end);
            _metrics._drawCount++;
            _metrics._primitiveCount += vRun / 2;
        }

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：上传顶点（position + 逐顶点 color + uv）与索引，
        /// 按 <paramref name="mvp"/> 投影并启用深度测试，由 GPU 做遮挡（不再用画家算法做排序）。
        /// <para>
        /// 调用前无需设置深度状态：本方法会把 <see cref="DepthStencilState"/> 设为
        /// <see cref="DepthStencilState.Default"/>（启用深度写入 + LessEqual）。
        /// 绘制后请由调用方把 <see cref="DepthStencilState"/> 复位为 <see cref="DepthStencilState.None"/>
        /// （2D 精灵默认关闭深度）。
        /// </para>
        /// <para>与 2D 精灵批次完全隔离：绘制绕过了 ApplyMaterial 的去重缓存，故会一并作废缓存。</para>
        /// </summary>
        public void DrawPrimitives3D(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
        {
            if (vertices == null || indices == null) return;

            // 启用深度测试（写入 + LessEqual）
            if (_depthStencilState != DepthStencilState.Default)
            {
                _depthStencilState = DepthStencilState.Default;
                ApplyDepthStencilState();
            }

            ApplyMaterial_MainTexture(texture);
            Backend.DrawPrimitives3D(vertices, indices, mvp, texture);

            _metrics._drawCount++;
            _metrics._primitiveCount += indices.Length / 3;

            // 3D 路径绕过了 ApplyMaterial 的「材质级去重」缓存，必须作废，否则紧接着的 SpriteBatch
            // 会因为"材质/变换都没变"被短路而不重新 UseProgram，导致后续 2D 内容错用 3D 程序绘制。
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedMaterial = null!;
        }

        /// <summary>
        /// 实例化绘制（GPU 实例化路径）：绑定本段纹理 → 后端发起一次实例化绘制 → 计入渲染统计。
        /// 渲染状态（混合 / 深度 / 剔除 / 采样）已在 <see cref="GpuInstanceBatch.Begin"/> 里下发过一次
        /// （见 <see cref="ApplyRenderStates"/>），这里只处理批内唯一会变的东西 —— 纹理。
        /// <para>
        /// 与 <see cref="DrawUserIndexedPrimitives"/> 的区别：这里一份数据（<see cref="GpuInstance"/>）对应一个实例，
        /// 每个实例都算 1 个精灵、2 个三角形、而整批只算 1 次 DrawCall。
        /// </para>
        /// </summary>
        internal void DrawGpuInstances(IShaderProgram program, in Matrix4x4 transform,
                                       Span<GpuInstance> instances, int count, Texture2D texture)
        {
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return;

            ApplyMaterial_MainTexture(texture);

            Backend.DrawGpuInstances(program, transform, instances, count, texture);

            // 实例化程序会自己 UseProgram / 绑定自己的 VAO，绕过了 ApplyMaterial 维护的「材质级去重」缓存。
            // 这里必须把缓存作废，否则紧接着的 SpriteBatch 批次会因为"材质/变换都没变"被去重短路，
            // 从而不重新 UseProgram —— 于是后续精灵继续用着实例化程序绘制，表现是"实例化之后的文字/精灵全都不显示"。
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedMaterial = null!;

            _metrics._drawCount++;
            _metrics._primitiveCount += count * 2;
            _metrics._spriteCount += count;
        }

        /// <summary>
        /// 精灵类绘制共用的默认投影矩阵（<see cref="SpriteBatch"/> / <see cref="GpuInstanceBatch"/> / <see cref="UrpBatch"/> 三家一致）；
        /// 各 Begin 也可传入自定义投影（如透视矩阵）覆盖本默认，使 2D 批绘制也能走透视渲染。
        /// <para>
        /// 离屏时是否改用 Y 向上投影，取决于后端的坐标系原点（详见 <see cref="IGraphicsBackend.NeedsOffscreenYFlip"/>）：
        /// <list type="bullet">
        ///   <item><description>WebGL —— FBO 原点在左下，"屏幕翻转"与"FBO 翻转"抵消后才对，故需要；</description></item>
        ///   <item><description>WebGPU —— 附件原点与屏幕一致（都在左上），再翻一次就会上下颠倒，故不需要。</description></item>
        /// </list>
        /// WebGL 这条等价于 MonoGame GL 后端在顶点着色器里对离屏渲染做的 <c>posFixup.y *= -1</c>。
        /// 注意：曾把 WebGL 的事实当成通用真理硬编码，导致 WebGPU 的离屏画面上下颠倒（症状：渲染目标里的文字是倒的）。
        /// </para>
        /// </summary>
        internal Matrix4x4 CreateSpriteProjection()
        {
            var viewport = Viewport;
            return RenderTargetCount > 0 && Backend.NeedsOffscreenYFlip
                ? Matrix4x4.CreateOrthographicOffCenter(0f, viewport.Width, 0f, viewport.Height, 0f, 1f)
                : Matrix4x4.CreateOrthographicScreen(viewport.Width, viewport.Height);
        }

        /// <summary>
        /// SRP-Batcher 式的一段绘制（见 <see cref="UrpBatch"/>）：绑定本段纹理 →
        /// 后端"整段上传逐物体常量 + 逐个 drawElements（每次只重绑一次 UBO 范围）" → 计入渲染统计。
        /// 渲染状态已在 <see cref="UrpBatch.Begin"/> 里下发过一次（见 <see cref="ApplyRenderStates"/>）。
        /// <para>
        /// 统计口径与其它路径一致：每个物体算 1 个精灵、2 个三角形，而 <b>DrawCall 就是物体数</b>
        /// —— SRP Batcher 本来就不减少 DrawCall，它省的是每次 draw 前的状态与数据上传。
        /// </para>
        /// </summary>
        internal int DrawUrpSegment(IShaderProgram program, in Matrix4x4 transform,
                                    Span<UrpDrawData> draws, int count, Texture2D texture,
                                    in Vector4 materialColor, bool uploadMaterial)
        {
            ArgumentNullException.ThrowIfNull(program);
            if (count <= 0) return 0;

            ApplyMaterial_MainTexture(texture);

            int drawCalls = Backend.DrawUrpSegment(program, transform, draws, count, texture, materialColor, uploadMaterial);

            // 与实例化路径同理：URP 程序自己 UseProgram / 绑自己的 VAO / 改 UBO 绑定，
            // 绕过了 ApplyMaterial 的「材质级去重」缓存 —— 必须作废，否则紧接着的 SpriteBatch 批次
            // 会因为"材质/变换都没变"被短路，不重新 UseProgram，画面会整个错掉。
            _appliedEffect = null!;
            _appliedEffectPropertiesVersion = -1;
            _appliedMaterial = null!;

            _metrics._drawCount += drawCalls;
            _metrics._primitiveCount += drawCalls * 2;
            _metrics._spriteCount += drawCalls;
            return drawCalls;
        }

        // ================================================================
        // 渲染目标 / 离屏渲染（照 MonoGame 的 GraphicsDevice + OpenGL 平台层）
        // ================================================================

        /// <summary>当前绑定的渲染目标数量；0 表示直接渲染到画布。</summary>
        public int RenderTargetCount => _currentRenderTargetCount;

        /// <summary>绑定单个渲染目标；传 null 回到画布（照 MonoGame 的 SetRenderTarget）。</summary>
        public void SetRenderTarget(RenderTarget2D? renderTarget)
        {
            if (renderTarget == null)
            {
                SetRenderTargets(Array.Empty<RenderTargetBinding>());
                return;
            }

            _tempRenderTargetBinding[0] = new RenderTargetBinding(renderTarget);
            SetRenderTargets(_tempRenderTargetBinding);
        }

        /// <summary>
        /// 同时绑定多个渲染目标（MRT，照 MonoGame 的 SetRenderTargets）；传空数组回到画布。
        /// </summary>
        public void SetRenderTargets(params RenderTargetBinding[] renderTargets)
        {
            ArgumentNullException.ThrowIfNull(renderTargets);
            if (renderTargets.Length > _currentRenderTargetBindings.Length)
                throw new ArgumentOutOfRangeException(nameof(renderTargets),
                    $"最多支持 {_currentRenderTargetBindings.Length} 个渲染目标。");

            // 与当前绑定完全一致则复用（照 MonoGame：避免重复 resolve / 重建绘制批）。
            if (_currentRenderTargetCount == renderTargets.Length)
            {
                bool isEqual = true;
                for (int i = 0; i < _currentRenderTargetCount; i++)
                {
                    if (!ReferenceEquals(_currentRenderTargetBindings[i].RenderTarget, renderTargets[i].RenderTarget))
                    {
                        isEqual = false;
                        break;
                    }
                }
                if (isEqual) return;
            }

            ApplyRenderTargets(renderTargets);
        }

        /// <summary>取当前绑定渲染目标的副本（照 MonoGame 的 GetRenderTargets）。</summary>
        public RenderTargetBinding[] GetRenderTargets()
        {
            var bindings = new RenderTargetBinding[_currentRenderTargetCount];
            Array.Copy(_currentRenderTargetBindings, bindings, _currentRenderTargetCount);
            return bindings;
        }

        /// <summary>真正切换渲染目标：解绑 → 重绑 → 同步视口 / 裁剪 → 按需清屏（照 MonoGame 的 ApplyRenderTargets）。</summary>
        internal void ApplyRenderTargets(RenderTargetBinding[]? renderTargets)
        {
            bool clearTarget;
            int renderTargetWidth;
            int renderTargetHeight;

            // 多重采样：切走之前先把当前绑定的 MSAA 目标 resolve 到纹理（否则离屏结果是未解析的多重采样缓冲）。
            if (_currentRenderTargetCount > 0)
            {
                for (int i = 0; i < _currentRenderTargetCount; i++)
                    Backend.ResolveRenderTarget((IRenderTarget)_currentRenderTargetBindings[i].RenderTarget!);
            }

            Array.Clear(_currentRenderTargetBindings, 0, _currentRenderTargetBindings.Length);

            if (renderTargets == null || renderTargets.Length == 0)
            {
                _currentRenderTargetCount = 0;
                Backend.ApplyDefaultRenderTarget();
                _metrics._targetCount++;                    // 照 MonoGame：绑回默认目标记一次

                // 目标换了，纹理单元绑定失效（照 MonoGame 的 Textures.Dirty()）；
                // 采样参数写在纹理对象上、随纹理存活，切 FBO 不会失效，无需重发。
                Textures.Clear();

                // 照 MonoGame 的 ApplyRenderTargets：切回画布是否清屏由后台缓冲的 RenderTargetUsage 决定
                //（默认 DiscardContents → 清屏）。多个离屏目标轮流回绑画布做合成时，把 PP 里的
                // RenderTargetUsage 设为 PreserveContents，才不会擦掉已合成的内容（清屏交给每帧显式 Clear）。
                clearTarget = PresentationParameters.RenderTargetUsage == RenderTargetUsage.DiscardContents;
                renderTargetWidth = PresentationParameters.BackBufferWidth;
                renderTargetHeight = PresentationParameters.BackBufferHeight;
            }
            else
            {
                _currentRenderTargetCount = renderTargets.Length;
                Array.Copy(renderTargets, _currentRenderTargetBindings, renderTargets.Length);
                _metrics._targetCount += renderTargets.Length;   // 照 MonoGame：按绑定数量累加

                IRenderTarget platformTarget = Backend.ApplyRenderTargets(_currentRenderTargetBindings, _currentRenderTargetCount);

                // 目标换了，纹理单元绑定失效（照 MonoGame 的 Textures.Dirty()）；
                // 采样参数写在纹理对象上、随纹理存活，切 FBO 不会失效，无需重发。
                Textures.Clear();

                renderTargetWidth = platformTarget.Width;
                renderTargetHeight = platformTarget.Height;
                clearTarget = platformTarget.RenderTargetUsage == RenderTargetUsage.DiscardContents;
            }

            // 视口与裁剪矩形跟随渲染目标尺寸（照 MonoGame）。
            Viewport = new Viewport(0, 0, renderTargetWidth, renderTargetHeight);
            Backend.SetScissor(0, 0, renderTargetWidth, renderTargetHeight);

            if (clearTarget) Clear(DiscardColor);
        }

        /// <summary>创建渲染目标的深度 / 模板附件（转发给后端，照 MonoGame 的 PlatformCreateRenderTarget）。</summary>
        internal void PlatformCreateRenderTarget(IRenderTarget renderTarget, int width, int height, DepthFormat depthFormat)
        {
            Backend.CreateRenderTarget(renderTarget, width, height, depthFormat);
        }

        /// <summary>释放渲染目标的附件，并丢弃引用到它的 FBO 缓存（转发给后端，照 MonoGame 的 PlatformDeleteRenderTarget）。</summary>
        internal void PlatformDeleteRenderTarget(IRenderTarget renderTarget)
        {
            Backend.DeleteRenderTarget(renderTarget);
        }

        /// <summary>渲染目标等内部资源用的排序键（照 MonoGame 的 sorting key 分配）。</summary>
        internal ulong NextSortingKey()
        {
            return _sortingKeySource++;
        }

        /// <summary>创建一张空的 RGBA8 纹理（便捷重载）。</summary>
        public Texture2D CreateTexture(int width, int height)
        {
            return CreateTexture(width, height, new byte[width * height * 4], TextureImportSetting.Default);
        }

        /// <summary>创建一张空的 RGBA8 纹理并指定逐贴图导入设置（便捷重载，避免调用方多传 byte[]）。</summary>
        public Texture2D CreateTexture(int width, int height, TextureImportSetting importSetting)
        {
            return CreateTexture(width, height, new byte[width * height * 4], importSetting);
        }

        /// <summary>
        /// 创建纹理：格式、过滤、寻址、mipmap、可读写、颜色空间全由逐贴图 <see cref="TextureImportSetting"/> 决定
        /// （默认 <see cref="TextureImportSetting.Default"/> = RGBA8 / Point / Clamp / 不可读写）。
        /// <paramref name="data"/> 为 RGBA8 像素或压缩字节（DXT / ASTC / BC7 等）；压缩数据按「宽高 × 块大小」校验长度，
        /// 压缩纹理为不可变 GPU 数据（不支持 generateMipmap / SetData 局部更新）。
        /// </summary>
        public Texture2D CreateTexture(int width, int height, byte[] data, TextureImportSetting importSetting = null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
            if (width > MaxTextureSize || height > MaxTextureSize)
                throw new ArgumentOutOfRangeException(nameof(width), $"纹理尺寸超过上限 {MaxTextureSize}");
            ArgumentNullException.ThrowIfNull(data);
            if (data.Length == 0)
                throw new ArgumentException("纹理数据不能为空", nameof(data));

            TextureImportSetting mSetting = importSetting ?? TextureImportSetting.Default;
            SurfaceFormat format = mSetting.Format;

            // 压缩格式：先按宽高 × 块大小校验长度（上传前的兜底，避免创建无效 GL 纹理）。
            if (format.IsCompressed())
            {
                int expected = SurfaceFormatInfo.GetExpectedCompressedBytes(format, width, height);
                if (expected > 0 && data.Length != expected)
                    throw new ArgumentException(
                        $"压缩数据长度 {data.Length} 与格式 {format} 预期的 {expected} 字节不一致（宽高 {width}x{height}）。",
                        nameof(data));
            }

            // 照 MonoGame 的「构造 + SetData」流程：构造时创建 GL 纹理，再由 SetData 上传像素。
            var texture = new Texture2D(this, width, height, mSetting);
            texture.SetData(data);

            int error = Backend.GetError();
            if (error != 0)
            {
                Console.Error.WriteLine($"[KFramework.MonoGame] 纹理上传失败 0x{error:X4}（{(format.IsCompressed() ? "压缩" : "RGBA8")} {width}x{height}，{data.Length} 字节）");
            }
            texture._sortingKey = _sortingKeySource++;
            return texture;
        }

        public void Dispose()
        {
            // FBO 缓存、常驻缓冲与着色器程序都归后端所有，随设备一起释放
            //（单个 RT 的 Dispose 会先摘掉自己的条目）。
            Backend.Dispose();
        }
    }
}
