using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{

    /// <summary>
    /// WebGPU 渲染后端（与 <see cref="WebGl20Backend"/> 并列实现 <see cref="IGraphicsBackend"/>）。
    /// <para>
    /// 两个 WebGPU 特有的坑（照 WebGPU 规范，改动前务必读懂）：
    /// <list type="bullet">
    ///   <item><description><b>uniform 必须分槽</b>：<c>queue.writeBuffer</c> 排队到时间线，同一帧重复写同一段内存
    ///   会让该帧所有 draw 都看到最后一次写入的值，故每次 Apply（SpriteBatch.Begin）占一个独立槽位。</description></item>
    ///   <item><description><b>顶点必须累加分区</b>：同理，同一帧多次写同一顶点区间会互相覆盖，故顶点按 bump 分配器往后排，
    ///   用 DrawIndexed 的 baseVertex 把索引偏移到本次区间起点。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// 暂未实现（会抛 <see cref="NotSupportedException"/>）：渲染目标 / 离屏渲染、读像素、区域纹理更新。
    /// 这些是步骤④的内容，先保证屏幕直绘的主链路可用。
    /// </para>
    /// </summary>
    internal sealed partial class WebGpuBackend : IGraphicsBackend
    {
        internal const int VerticesPerSprite = 4;
        internal const int IndicesPerSprite = 6;

        /// <summary>uniform 槽位步长：WebGPU 的 minUniformBufferOffsetAlignment = 256。</summary>
        internal const int UniformSlotStride = 256;

        // 槽位只在"清屏开帧"时重置，故一帧内切换 PreserveContents 目标（走 load，不重置）会持续消耗槽位。
        // 传奇那种一帧内多次在画布与离屏之间来回切的用法需要足够余量，256 个（64KB）留足空间。
        private const int UniformSlotCount = 256;

        internal static readonly int VertexSizeInBytes = VertexPositionColorTexture.SizeInBytes; // 28

        /// <summary>
        /// WebGPU 后端的实例化尚未接入（需要另一套「带实例属性」的 WGSL 与管线，stepMode=instance 的第二根顶点缓冲），
        /// 故这里如实返回 false / null：<see cref="GpuInstanceBatch.IsSupported"/> 会为 false，绘制时给出明确提示而不是静默画错。
        /// </summary>
        public bool SupportsGpuInstancing => false;

        public IShaderProgram? CreateGpuInstanceProgram(string? fragmentSource, int capacity) => null;

        /// <summary>
        /// WebGPU 侧的 SRP-Batcher 式绘制尚未接入（需要另一套「带 dynamic offset 的 uniform buffer」的 WGSL 与管线绑定），
        /// 故如实返回 false / null：<see cref="UrpBatch.IsSupported"/> 会为 false，绘制时给出明确提示而不是静默画错。
        /// </summary>
        public bool SupportsUrpBatching => false;

        public IShaderProgram? CreateUrpProgram(string? fragmentSource) => null;

        /// <summary>离屏渲染目标的纹理格式（画布格式可能不同，二者管线不可混用）。</summary>
        private const string RtColorFormat = "rgba8unorm";

        /// <summary>深度附件格式（通道的 depthStencil 与管线的 depthStencil 必须一致）。</summary>
        private const string RtDepthFormat = "depth24plus";

        /// <summary>深度 + 模板附件格式：DepthFormat.Depth24Stencil8 用，二者共用同一张纹理。</summary>
        private const string RtDepthStencilFormat = "depth24plus-stencil8";

        /// <summary>单帧顶点容量（按精灵数）。uint16 索引上限决定了不能超过 16384 个精灵。</summary>
        internal static readonly int MaxSpritesPerFrame = GraphicsDevice.MaxBatchSize * 4;

        // 后端自有资源表：领域对象 → GPU 句柄。
        // （WebGL 后端把 JSObject 直接存在 Texture2D.Handle 里；WebGPU 用整数句柄，故在后端自己建表。）
        private readonly Dictionary<Texture2D, int> _textures = new();
        private readonly Dictionary<WebGPUPipelineKey, int> _pipelines = new();
        private readonly Dictionary<SamplerState, int> _samplers = new();
        private readonly Dictionary<(int Pipeline, int Texture, int Sampler, int MaskTexture, int MaskSampler, int Slot), int> _bindGroups = new();
        // shader module 句柄 → C# 侧 WGSL 反射结果（建管线时生成绑定组布局）。
        private readonly Dictionary<int, WebGPU_WgslReflection.Reflection> _shaderReflections = new();

        internal void RegisterShaderReflection(int _jsHandle_shaderModule, WebGPU_WgslReflection.Reflection reflection)
            => _shaderReflections[_jsHandle_shaderModule] = reflection;

        internal void UnregisterShaderReflection(int _jsHandle_shaderModule)
            => _shaderReflections.Remove(_jsHandle_shaderModule);

        /// <summary>默认 2D 精灵程序：持有 WGSL 着色器模块，精灵批次回放也由它完成（照 WebGL 侧的分工）。</summary>
        private WebGPU_ShaderProgram_2D_Default _default2D = null!;

        /// <summary>最近一次 ApplyProgram 下发的程序：SpriteBatch 回放精灵时用它选管线与绑定组（照 WebGL 当前 program 语义）。</summary>
        private WebGPU_ShaderProgram_2D? _current2D;

        /// <summary>后端创建的全部 WGSL 程序（默认 / 3D / 自定义），随设备释放统一销毁各自模块。</summary>
        private readonly List<WebGPUShaderProgramBase> _ownedPrograms = new();

        // 顶点 / 索引缓冲供默认 2D 与 3D 程序直接读写（它们负责上传与发起绘制），故为 internal。
        internal int _jsHandle_vertexBuffer;
        internal int _jsHandle_indexBuffer;
        private int _jsHandle_uniformBuffer;

        // —— 3D 网格绘制路径（与 2D 精灵批次隔离：独立 shader module + 索引缓冲 + 深度状态）——
        private WebGPU_ShaderProgram_3D _mesh3D = null!;
        internal int _jsHandle_meshIndexBuffer;
        internal const int MeshIndexCapacity = 128 * 1024;

        private BlendState _blend = null!;
        private SamplerState _sampler = SamplerState.Point;
        private RasterizerState _rasterizer = RasterizerState.CullNone;
        private Texture2D? _boundTexture;

        /// <summary>材质 uMask 纹理（uParams.w 开启时采样）；未设置时 2D 绘制回落到主贴图。</summary>
        private Texture2D? _boundMaskTexture;

        // 当前材质由 GraphicsDevice.ApplyMaterial 每批下发一次；_blend / _depthStencil / _rasterizer / _sampler
        // 都是它的状态快照（管线烘焙用）；Effect / Block 属性由手动或反射属性应用器写入 uniform 槽。
        internal Material? CurrentMaterial { get; private set; }

        private bool _frameActive;
        private int _vertexBump;
        private int _nextUniformSlot;
        private int _uniformSlot;

        // 最近一次写入 uniform 的变换矩阵，用于复用槽位（见 AllocateTransform）。
        private Matrix4x4 _lastTransform;
        private bool _hasTransform;
        // 自定义 WGSL 走反射布局时的槽位记账：换布局或槽内写过材质覆盖后不复用旧槽。
        private ReflectedUniformLayout? _lastUniformLayout;
        private bool _uniformSlotHasOverrides;

        // —— 供默认精灵程序回放批次时读取 / 记账的状态 ——
        // WebGL 侧这些缓冲与 uniform 由 shader 程序自己持有；WebGPU 的缓冲、管线缓存与 uniform 槽由后端统一管理
        // （3D 网格路径共享同一块顶点缓冲与 bump），故以 internal 暴露给默认程序，而非复制一份状态。
        internal Texture2D? BoundTexture => _boundTexture;
        internal Texture2D? BoundMaskTexture => _boundMaskTexture;
        internal void BindMaskTexture(Texture2D? texture) => _boundMaskTexture = texture;
        internal bool TryGetTexture(Texture2D texture, out int _jsHandle_texture) => _textures.TryGetValue(texture, out _jsHandle_texture);
        internal BlendState Blend => _blend;
        internal DepthStencilState DepthStencil => _depthStencil;
        internal RasterizerState Rasterizer => _rasterizer;
        internal SamplerState Sampler => _sampler;

        /// <summary>
        /// 逐贴图解析采样器：ImportSetting.Sampler 优先，为空回退到 SpriteBatch.Begin 的全局采样器。
        /// 与 WebGL 侧 <c>ApplyMainTexture</c> 的 <c>texture.ImportSetting.ResolveSampler(...)</c> 语义一致；
        /// WebGPU 的采样器是独立对象，去重由 <see cref="GetOrCreateSampler"/> 的缓存完成，无需写回纹理状态。
        /// </summary>
        internal SamplerState ResolveSampler(Texture2D texture) => texture.ImportSetting.ResolveSampler(_sampler);
        internal int UniformSlot => _uniformSlot;
        internal int VertexBump { get => _vertexBump; set => _vertexBump = value; }

        public string Name => "WebGPU";

        /// <summary>WebGPU 的附件与纹理原点都在左上，与屏幕一致，离屏渲染<b>不需要</b>额外翻转（详见接口注释）。</summary>
        public bool NeedsOffscreenYFlip => false;

        public int MaxTextureSize { get; private set; }

        public string Renderer { get; private set; } = string.Empty;

        public async Task InitializeAsync()
        {
            var setting = Game.Current?.EngineInitSetting.WebGPU ?? new EngineInitSetting.WebGPUSetting();
            int sampleCount = Math.Max(1, setting.Multisampling);
            bool ok = await JSBind_WebGPU.Init(
                sampleCount,
                setting.AlphaMode ?? "premultiplied",
                setting.CanvasFormat ?? "rgba8unorm",
                setting.PowerPreference ?? "high-performance",
                setting.ForceFallbackAdapter,
                setting.EnableTextureCompressionFeatures).ConfigureAwait(false);
            if (!ok)
                throw new InvalidOperationException("无法创建 WebGPU 上下文，请使用支持 WebGPU 的浏览器。");

            MaxTextureSize = JSBind_WebGPU.GetParameterInt(JSBind_WebGPU.MAX_TEXTURE_SIZE);
            Renderer = JSBind_WebGPU.GetParameterString(JSBind_WebGPU.RENDERER);

            // 画布格式由 EngineInitSetting.WebGPUSetting.CanvasFormat 决定（TS init 已用它 configure），
            // 与 TS 保持一致；GetPreferredFormat 仅作调试对照，不再作为画布格式来源。
            _canvasFormat = setting.CanvasFormat ?? "rgba8unorm";
            _targetFormat = _canvasFormat;
            // 画布 MSAA 采样数来自 WebGPUSetting.Multisampling（TS 侧会钳到设备上限），这里保持一致。
            _canvasSampleCount = sampleCount;
            _targetSampleCount = _canvasSampleCount;

            // 默认精灵程序在构造时编译 WGSL、持有 shader module；建管线时复用它的句柄。
            _default2D = new WebGPU_ShaderProgram_2D_Default(this);
            _ownedPrograms.Add(_default2D);
            _current2D = _default2D;
            // 3D 网格程序自带独立的 WGSL 与 shader module，管线缓存按键中的 module 区分。
            _mesh3D = new WebGPU_ShaderProgram_3D(this);
            _ownedPrograms.Add(_mesh3D);

            _jsHandle_indexBuffer = JSBind_WebGPU.CreateBuffer(
                MaxSpritesPerFrame * IndicesPerSprite * sizeof(ushort),
                JSBind_WebGPU.BUFFER_USAGE_INDEX | JSBind_WebGPU.BUFFER_USAGE_COPY_DST);
            JSBind_WebGPU.WriteBuffer(_jsHandle_indexBuffer, 0, BuildQuadIndices(MaxSpritesPerFrame));

            _jsHandle_meshIndexBuffer = JSBind_WebGPU.CreateBuffer(
                MeshIndexCapacity * sizeof(ushort),
                JSBind_WebGPU.BUFFER_USAGE_INDEX | JSBind_WebGPU.BUFFER_USAGE_COPY_DST);

            _jsHandle_vertexBuffer = JSBind_WebGPU.CreateBuffer(
                MaxSpritesPerFrame * VerticesPerSprite * VertexSizeInBytes,
                JSBind_WebGPU.BUFFER_USAGE_VERTEX | JSBind_WebGPU.BUFFER_USAGE_COPY_DST);

            _jsHandle_uniformBuffer = JSBind_WebGPU.CreateBuffer(
                UniformSlotCount * UniformSlotStride,
                JSBind_WebGPU.BUFFER_USAGE_UNIFORM | JSBind_WebGPU.BUFFER_USAGE_COPY_DST);
        }

        public IShaderProgram CreateShaderProgram() => _default2D;

        /// <summary>
        /// 创建自定义 WGSL 2D 精灵程序。WebGPU 下 <paramref name="fragmentSource"/> 参数承载的是
        /// <b>完整 WGSL 程序</b>（参数名沿用 WebGL 侧创建接口），引擎不拼接任何前导或顶点着色器；
        /// <paramref name="vertexSource"/> 被忽略。
        /// </summary>
        public IShaderProgram CreateCustomShaderProgram(string vertexSource, string fragmentSource)
        {
            if (string.IsNullOrWhiteSpace(fragmentSource))
            {
                throw new ArgumentException("自定义 WGSL 程序源码不能为空。", nameof(fragmentSource));
            }
            var program = new WebGPU_ShaderProgram_2D_Custom(this, fragmentSource);
            _ownedPrograms.Add(program);
            return program;
        }

        private static WebGPUShaderProgramBase AsWebGPU(IShaderProgram program)
        {
            return program as WebGPUShaderProgramBase
                ?? throw new InvalidOperationException($"[webgpu] 期望 WebGPU 着色器程序，实际是 {program?.GetType().Name ?? "null"}。");
        }

        public void ApplyProgram(IShaderProgram program, Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
        {
            // 记下当前材质：状态快照由 ApplyRenderStates 先下发，Effect/Block 属性由 applier 写入 uniform。
            CurrentMaterial = material;
            WebGPUShaderProgramBase gpuProgram = AsWebGPU(program);
            gpuProgram.Apply(projection, material, block);
            _current2D = gpuProgram as WebGPU_ShaderProgram_2D;
        }

        public void ApplyMainTexture(IShaderProgram program, Texture2D texture)
            => AsWebGPU(program).ApplyMainTexture(texture);

        public bool IsProgramAnimated(IShaderProgram program)
            => AsWebGPU(program).IsAnimated;

        public int GetProgramCapacity(IShaderProgram program) => 0;

        public void DrawGpuInstances(IShaderProgram program, in Matrix4x4 transform, Span<GpuInstance> instances, int count, Texture2D texture)
            => throw new NotSupportedException("WebGPU 后端尚未接入 GPU 实例化绘制。");

        public int DrawUrpSegment(IShaderProgram program, in Matrix4x4 projection, Span<UrpDrawData> draws, int count,
                                  Texture2D texture, in Vector4 materialColor, bool uploadMaterial)
            => throw new NotSupportedException("WebGPU 后端尚未接入 URP 批量绘制。");

        // ================================================================
        // 主链路：清屏 / 状态 / 绘制 / 收帧
        // ================================================================

        /// <summary>
        /// 开帧并清屏。WebGPU 没有独立的 clear：clearValue 必须在 beginRenderPass 时给出，
        /// 所以本方法即"开帧"。若上一帧的通道还开着，先提交掉。
        /// </summary>
        public void Clear(Color color) => BeginPass(color, clear: true);

        /// <summary>
        /// 开一个通道。
        /// </summary>
        /// <param name="clear">
        /// true = 按 clearValue 清屏（游戏显式调 <c>Clear</c>）；
        /// false = <b>沿用目标里已有的内容</b>。切换渲染目标会结束当前通道，之后继续绘制必须走 false，
        /// 否则会擦掉已画好的部分 —— 传奇那种「画布 ↔ 多个离屏 RT 来回切换做合成」正是这个模式。
        /// </param>
        private void BeginPass(Color clearColor, bool clear)
        {
            if (_frameActive) EndFrame();

            // depthClear / stencilClear < 0 → TS 侧不带对应的 load/store 操作（2D 精灵通道没有深度附件）。
            // 通道附件的格式必须与管线描述一致，故这里按当前深度附件的格式决定要不要带模板操作。
            // 注意 stencilClear 表示"附件带模板面"，不是"当前状态启用了模板"：
            // 即使 Stencil.Enabled=false，只要附件格式含 stencil，WebGPU 通道也必须给 stencilLoadOp/StoreOp，
            // 否则设备校验失败；是否真正启用模板由管线的 stencilFront/Back 与 setStencilReference 决定。
            bool hasStencil = _targetDepthStencilFormat.Contains("stencil", StringComparison.Ordinal);
            StencilState stencil = _depthStencil.Stencil;
            JSBind_WebGPU.BeginFrame(
                clearColor.R / 255f, clearColor.G / 255f, clearColor.B / 255f, clearColor.A / 255f,
                _jsHandle_depthTarget != 0 ? 1f : -1f,
                hasStencil ? 0f : -1f,
                hasStencil && stencil.Enabled ? stencil.Reference : -1,
                _jsHandle_colorTarget, _jsHandle_resolveTarget, _jsHandle_depthTarget,
                clear ? 0 : 1);                 // 0 = clear，1 = load

            _frameActive = true;
            _vertexBump = 0;

            // 【关键】只有"清屏开帧"才重置 uniform 槽位。
            // "沿用内容开帧"（load）绝不能动槽位：它是在【本批次第一次绘制】时才被触发的，
            // 此时 SpriteBatch 早已在提交前（FlushBatch）ApplyMaterial → ShaderEffect.Apply
            // 分配好槽位并写入投影矩阵（apply 必定排在 FlushVertexArray 之前）；
            // 一重置就会让本批次退回 0 号槽（单位矩阵），画面整体塌进右上角（看着像黑屏）。
            if (!clear) return;

            // 绑定组跨帧复用：这里不再 Clear。uniform 槽号按帧重置，但绑定组引用的是同一块缓冲的同一区间，
            // 矩阵内容会在 AllocateTransform 中重写，因此槽号相同的组可以直接复用。
            // 资源销毁时的失效由 InvalidateBindGroups 负责，Dispose 时统一销毁。

            // 槽位重置；先占 0 号槽写单位矩阵，避免未 Apply 就绘制时取到无效槽位。
            Matrix4x4 identity = Matrix4x4.Identity;
            _nextUniformSlot = 0;
            JSBind_WebGPU.WriteBuffer(_jsHandle_uniformBuffer, 0, identity.GetSpan());
            WriteMaterialDefaults(0);
            _uniformSlot = 0;
            _nextUniformSlot = 1;
            // 0 号槽刚写入单位矩阵，记录下来以便首个批次直接复用它。
            _lastTransform = identity;
            _hasTransform = true;
            _lastUniformLayout = null;
            _uniformSlotHasOverrides = false;
        }

        /// <summary>收帧：结束渲染通道并提交命令缓冲。GraphicsDevice.EndFrame 会调用它。</summary>
        public void EndFrame()
        {
            if (!_frameActive) return;
            JSBind_WebGPU.EndFrame();
            _frameActive = false;
            _vertexBump = 0;
        }

        public void SetBlendState(BlendState state) => _blend = state;

        public void SetSamplerState(SamplerState state) => _sampler = state;

        public void BindTexture(Texture2D texture) => _boundTexture = texture;

        /// <summary>
        /// 按 ShaderProperties 的纹理属性名绑定到对应槽位：
        /// <c>_MainTex</c> = 主贴图（null 时保留原绑定），<c>uMask</c> = 遮罩贴图（null 可解绑）。
        /// </summary>
        internal void BindTextureProperty(string propertyName, Texture2D? texture)
        {
            if (propertyName == ShaderProperties.DefaultMainTextureName)
            {
                if (texture is not null)
                {
                    BindTexture(texture);
                }
                return;
            }
            if (propertyName == "uMask")
            {
                BindMaskTexture(texture);
            }
        }

        // ---- 当前渲染目标集合（0 = 画布交换链）----
        // 通道附件在【通道创建时】就固定下来，所以切换目标必须先结束当前通道。
        private int _jsHandle_colorTarget;
        private int _jsHandle_resolveTarget;
        private int _jsHandle_depthTarget;

        /// <summary>当前目标集合的颜色格式（画布可能是 bgra8unorm，离屏 RT 是 rgba8unorm）。初始化时填入画布格式。</summary>
        private string _targetFormat = string.Empty;

        /// <summary>当前目标集合的采样数（离屏 RT 的 MSAA 与画布 antialias 是两回事）。</summary>
        private int _targetSampleCount = 1;

        /// <summary>画布首选格式（切回画布时恢复用）。</summary>
        private string _canvasFormat = "rgba8unorm";

        /// <summary>画布 MSAA 采样数（切回画布时恢复用）。</summary>
        private int _canvasSampleCount = 1;

        /// <summary>当前深度附件的 WebGPU 格式；空串表示本通道没有深度 / 模板附件。</summary>
        private string _targetDepthStencilFormat = string.Empty;

        /// <summary>离屏渲染目标的额外附件（多重采样颜色 / 深度 / 深度格式）；颜色纹理本身走 _textures。</summary>
        private readonly Dictionary<IRenderTarget, (int Msaa, int Depth, string DepthFormat)> _renderTargetExtras = new();

        /// <summary>当前深度/模板状态。WebGPU 里它是管线的烘焙属性，故先记下来，建管线时一起编进去。</summary>
        private DepthStencilState _depthStencil = DepthStencilState.None;

        /// <summary>
        /// 光栅化状态在 WebGPU 里是<b>管线对象的属性</b>，不能像 WebGL 那样随时切换，
        /// 故这里只记下当前 Material 的快照，真正生效发生在 GetOrCreatePipeline 建/取管线时。
        /// </summary>
        public void ApplyRasterizerState(RasterizerState state) => _rasterizer = state;

        public void ApplyDepthStencilState(DepthStencilState state) => _depthStencil = state;

        public void DrawUserIndexedPrimitives(VertexPositionColorTexture[] vertices, int start, int end)
            => (_current2D ?? _default2D).DrawUserIndexedPrimitives(vertices, start, end);

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：实现在独立的 <see cref="WebGPU_ShaderProgram_3D"/> 中（自带 WGSL 与 shader module），
        /// 这里只做接口转发，与 WebGL 侧的 <c>_mesh3D.DrawPrimitives3D</c> 分工一致。
        /// </summary>
        public void DrawPrimitives3D(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
            => _mesh3D.DrawPrimitives3D(vertices, indices, mvp, texture);

        internal void EnsureFrameActive()
        {
            if (_frameActive) return;

            // 没显式 Clear 就开画：<b>沿用目标里已有的内容</b>（load），绝不清屏。
            // 这里曾无条件走 Clear()，于是每次切换渲染目标都会擦掉目标里已画好的东西 ——
            // 表现为离屏 RT 永远只剩最后一次绘制（PreserveContents 形同虚设）、
            // 以及"画布画一半 → 切 RT → 切回"时前半段凭空消失。
            // 需要清屏时上层会显式调 Clear()，或由 GraphicsDevice 按
            // RenderTargetUsage.DiscardContents 自动清（见 GraphicsDevice.ApplyRenderTargets）。
            BeginPass(default, clear: false);
        }


        // ================================================================
        // 资源：管线 / 采样器 / 绑定组（管线缓存键见 WebGpuBackend.Pipeline.cs）
        // ================================================================

        internal int GetOrCreatePipeline(BlendState blend, DepthStencilState depthStencil,
                                         RasterizerState rasterizer, int _jsHandle_shaderModule)
        {
            // 模板是深度附件的组成部分：没有附件 / 附件格式不含模板时直接报错，不静默降级。
            if (depthStencil.Stencil.Enabled && !_targetDepthStencilFormat.Contains("stencil", StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "[webgpu] 模板测试需要带模板附件的渲染目标（DepthFormat.Depth24Stencil8），当前目标没有模板附件。");

            DepthState depth = depthStencil.Depth;
            // PSO 缓存键 = 完整状态的内容键（照 DX12 的 PipelineStateManager：对管线描述做内容哈希）。
            // 不能用 Vulkan 那种"指针身份哈希"—— JS/TS 侧没有稳定的指针身份。
            // WebGPU 的管线必须与通道附件严格匹配，故颜色格式 / 采样数 / 是否有深度附件都得进键，
            // 否则切换到不同目标时会因管线与附件不匹配而报错。
            // 混合运算（BlendOp）、深度状态与剔除模式同样是烘焙进管线的，也必须进键。
            // 这些字段都是 GraphicsDevice.ApplyMaterial 从当前 Material 下发的状态快照。
            var key = new WebGPUPipelineKey(_jsHandle_shaderModule, _targetFormat, _targetSampleCount,
                                            _jsHandle_depthTarget != 0, _targetDepthStencilFormat,
                                            depthStencil.Stencil, blend, rasterizer, depth);
            if (_pipelines.TryGetValue(key, out int _jsHandle_pipeline)) return _jsHandle_pipeline;

            // Enabled=false（如 Opaque）：Blend 保持 null，源生成器会忽略该字段，TS 侧不设 blend = 直接覆盖。
            WebGpuBlendState? blendState = null;
            if (blend.Enabled)
            {
                blendState = new WebGpuBlendState
                {
                    Color = new WebGpuBlendComponent
                    {
                        SrcFactor = BlendModeName(blend.SourceColorBlendFactor),
                        DstFactor = BlendModeName(blend.DestinationColorBlendFactor),
                        Operation = BlendOpName(blend.ColorBlendOperation),
                    },
                    Alpha = new WebGpuBlendComponent
                    {
                        SrcFactor = BlendModeName(blend.SourceAlphaBlendFactor),
                        DstFactor = BlendModeName(blend.DestinationAlphaBlendFactor),
                        Operation = BlendOpName(blend.AlphaBlendOperation),
                    },
                };
            }

            StencilState stencil = depthStencil.Stencil;
            WebGpuStencilState? stencilFront = null;
            WebGpuStencilState? stencilBack = null;
            if (stencil.Enabled)
            {
                stencilFront = new WebGpuStencilState
                {
                    Compare = CompareFunctionName(stencil.CompareFunctionFront),
                    PassOp = StencilOpName(stencil.PassOperationFront),
                    FailOp = StencilOpName(stencil.FailOperationFront),
                    ZFailOp = StencilOpName(stencil.ZFailOperationFront),
                };
                stencilBack = new WebGpuStencilState
                {
                    Compare = CompareFunctionName(stencil.CompareFunctionBack),
                    PassOp = StencilOpName(stencil.PassOperationBack),
                    FailOp = StencilOpName(stencil.FailOperationBack),
                    ZFailOp = StencilOpName(stencil.ZFailOperationBack),
                };
            }

            if (!_shaderReflections.TryGetValue(_jsHandle_shaderModule, out WebGPU_WgslReflection.Reflection? reflection))
                throw new InvalidOperationException("[webgpu] 管线缺少着色器模块的 WGSL 反射结果（着色器程序是否已销毁）。");

            var descriptor = new WebGpuPipelineDescriptor
            {
                _jsHandle_vertexShader = _jsHandle_shaderModule,
                _jsHandle_fragmentShader = _jsHandle_shaderModule,
                BindGroupLayouts = reflection.BuildBindGroupLayoutDescriptors(),
                Vertex = new WebGpuVertexState
                {
                    EntryPoint = "vs_main",
                    Buffers = WebGPUVertexLayoutSet.PositionColorTexture,
                },
                Fragment = new WebGpuFragmentState { EntryPoint = "fs_main" },
                Primitive = new WebGpuPrimitiveState
                {
                    Topology = "triangle-list",
                    CullMode = CullModeName(rasterizer.CullMode),
                    FrontFace = "ccw",
                },
                ColorFormat = _targetFormat,
                SampleCount = _targetSampleCount,
                Blend = blendState,
                // 深度测试关闭时用 always 比较 + 禁止写入，等价于 GL 的 disable(DEPTH_TEST)；
                // WebGPU 没有独立的深度开关，只能这样表达。
                DepthStencil = _jsHandle_depthTarget != 0
                    ? new WebGpuDepthStencilState
                    {
                        Format = _targetDepthStencilFormat,
                        DepthWriteEnabled = depth.DepthWrite,
                        DepthCompare = CompareFunctionName(depth.DepthCompare),
                        StencilFront = stencilFront,
                        StencilBack = stencilBack,
                        StencilReadMask = stencil.ReadMask,
                        StencilWriteMask = stencil.WriteMask,
                    }
                    : null,
            };

            // AOT 源生成序列化：禁止运行时反射，也禁止手工拼 JSON。
            string json = JsonTool.ToJson(descriptor, AppJsonContext.Default.WebGpuPipelineDescriptor);
            _jsHandle_pipeline = JSBind_WebGPU.CreatePipeline(json);
            if (_jsHandle_pipeline == 0) throw new InvalidOperationException("[webgpu] 创建渲染管线失败。");
            _pipelines[key] = _jsHandle_pipeline;
            return _jsHandle_pipeline;
        }

        internal int GetOrCreateSampler(SamplerState sampler)
        {
            if (sampler is null)
                throw new InvalidOperationException("[webgpu] 采样器状态未设置：材质或后端未下发 SamplerState。");

            // SamplerState 是只读状态对象，直接用实例身份作缓存键（静态单例 Point / Linear / LinearWrap
            // 复用同一个句柄），不再为每个查询拼接内容字符串。
            if (_samplers.TryGetValue(sampler, out int _jsHandle_sampler)) return _jsHandle_sampler;

            string address = AddressName(sampler.WrapMode);
            var descriptor = new WebGpuSamplerDescriptor
            {
                MagFilter = FilterName(sampler.MagFilter),
                MinFilter = FilterName(sampler.MinFilter),
                AddressU = address,
                AddressV = address,
                MipmapFilter = "nearest",
            };

            string json = JsonTool.ToJson(descriptor, AppJsonContext.Default.WebGpuSamplerDescriptor);
            _jsHandle_sampler = JSBind_WebGPU.CreateSampler(json);
            if (_jsHandle_sampler == 0) throw new InvalidOperationException("[webgpu] 创建采样器失败。");
            _samplers[sampler] = _jsHandle_sampler;
            return _jsHandle_sampler;
        }

        /// <summary>中立混合因子 → WebGPU 的 GPUBlendFactor 字符串。</summary>
        private static string BlendModeName(BlendMode mode) => mode switch
        {
            BlendMode.Zero => "zero",
            BlendMode.One => "one",
            BlendMode.DstColor => "dst",
            BlendMode.SrcColor => "src",
            BlendMode.OneMinusDstColor => "one-minus-dst",
            BlendMode.SrcAlpha => "src-alpha",
            BlendMode.OneMinusSrcColor => "one-minus-src",
            BlendMode.DstAlpha => "dst-alpha",
            BlendMode.OneMinusDstAlpha => "one-minus-dst-alpha",
            BlendMode.SrcAlphaSaturate => "src-alpha-saturated",
            BlendMode.OneMinusSrcAlpha => "one-minus-src-alpha",
            _ => "one",
        };

        /// <summary>中立混合运算 → WebGPU 的 GPUBlendOperation 字符串。</summary>
        private static string BlendOpName(BlendOp op) => op switch
        {
            BlendOp.Sub => "subtract",
            BlendOp.RevSub => "reverse-subtract",
            BlendOp.Min => "min",
            BlendOp.Max => "max",
            _ => "add",
        };

        /// <summary>材质剔除模式 → WebGPU 的 GPUCullMode 字符串（正面固定 CCW）。</summary>
        private static string CullModeName(CullMode mode) => mode switch
        {
            CullMode.Front => "front",
            CullMode.Back => "back",
            _ => "none",
        };

        /// <summary>中立比较函数 → WebGPU 的 GPUCompareFunction 字符串。</summary>
        private static string CompareFunctionName(CompareFunction func) => func switch
        {
            CompareFunction.Never => "never",
            CompareFunction.Less => "less",
            CompareFunction.Equal => "equal",
            CompareFunction.LessEqual => "less-equal",
            CompareFunction.Greater => "greater",
            CompareFunction.NotEqual => "not-equal",
            CompareFunction.GreaterEqual => "greater-equal",
            _ => "always",     // Always 与 Disabled
        };

        /// <summary>中立模板操作 → WebGPU 的 GPUStencilOperation 字符串。</summary>
        private static string StencilOpName(StencilOp op) => op switch
        {
            StencilOp.Zero => "zero",
            StencilOp.Replace => "replace",
            StencilOp.IncrementSaturate => "increment-saturate",
            StencilOp.DecrementSaturate => "decrement-saturate",
            StencilOp.Invert => "invert",
            StencilOp.IncrementWrap => "increment-wrap",
            StencilOp.DecrementWrap => "decrement-wrap",
            _ => "keep",
        };

        private static string FilterName(TextureFilter filter)
            => filter == TextureFilter.Point ? "nearest" : "linear";

        /// <summary>DepthFormat → WebGPU 的 GPUTextureFormat；None 返回空串（不建深度附件）。</summary>
        private static string DepthFormatName(DepthFormat format)
            => format switch
            {
                DepthFormat.None => string.Empty,
                DepthFormat.Depth24Stencil8 => RtDepthStencilFormat,
                _ => RtDepthFormat,
            };

        private static string AddressName(TextureAddressMode mode)
            => mode switch
            {
                TextureAddressMode.Wrap => "repeat",
                TextureAddressMode.Mirror => "mirror-repeat",
                _ => "clamp-to-edge",
            };

        /// <summary>
        /// <see cref="SurfaceFormat"/>（后端中立枚举）→ WebGPU 的 GPUTextureFormat 字符串映射表。
        /// 覆盖本子集里 WebGPU 支持的格式（与 render_webgpu.ts 的 COMPRESSED_INFO 对齐）。
        /// PVRTC 为 WebGL2-only（WebGPU 不支持），故意不入表；查不到即抛错，而非静默兜底成 rgba8unorm 造成数据错乱。
        /// </summary>
        private static readonly Dictionary<SurfaceFormat, string> SurfaceFormatToWebGpuMap = new()
        {
            [SurfaceFormat.Color] = "rgba8unorm",
            [SurfaceFormat.Dxt1] = "bc1-rgba-unorm",
            [SurfaceFormat.Dxt3] = "bc2-rgba-unorm",
            [SurfaceFormat.Dxt5] = "bc3-rgba-unorm",   // BC3 = DXT5
            [SurfaceFormat.Bc7] = "bc7-rgba-unorm",
            [SurfaceFormat.Astc4X4] = "astc-4x4-rgba-unorm",
            [SurfaceFormat.Astc5X5] = "astc-5x5-rgba-unorm",
            [SurfaceFormat.Astc6X6] = "astc-6x6-rgba-unorm",
            [SurfaceFormat.Astc8X8] = "astc-8x8-rgba-unorm",
            [SurfaceFormat.Astc10X10] = "astc-10x10-rgba-unorm",
            [SurfaceFormat.Astc12X12] = "astc-12x12-rgba-unorm",
            [SurfaceFormat.Etc2Rgb8] = "etc2-rgb8unorm",
            [SurfaceFormat.Etc2Rgba8] = "etc2-rgba8unorm",
        };

        private static string SurfaceFormatToWebGpu(SurfaceFormat format)
        {
            if (!SurfaceFormatToWebGpuMap.TryGetValue(format, out string gpuFormat))
                throw new NotSupportedException(
                    $"[webgpu] 不支持的 SurfaceFormat: {format}（WebGPU 不支持 PVRTC 等 WebGL2-only 格式；" +
                    "压缩格式须由 Ktx2TranscodeSelector 在 WebGPU 后端下选择 ASTC / BC7 / ETC2）。");
            return gpuFormat;
        }

        internal int GetOrCreateBindGroup(int _jsHandle_pipeline, int _jsHandle_texture, int _jsHandle_sampler,
                                          int _jsHandle_maskTexture, int _jsHandle_maskSampler, int uniformSlot,
                                          int uniformSize = FrameUniformSizeInBytes)
        {
            var key = (_jsHandle_pipeline, _jsHandle_texture, _jsHandle_sampler,
                       _jsHandle_maskTexture, _jsHandle_maskSampler, uniformSlot);
            if (_bindGroups.TryGetValue(key, out int _jsHandle_bindGroup)) return _jsHandle_bindGroup;

            // 绑定组条目由 TS 侧按管线描述里 C# 反射生成的布局条目自动解析资源，这里只传原始资源句柄。
            // 3D 程序或未引用 uMask 的自定义 WGSL 没有 3/4 号绑定，传 0 不会被解析。
            var descriptor = new WebGpuBindGroupDescriptor
            {
                _jsHandle_uniformBuffer = _jsHandle_uniformBuffer,
                UniformOffset = uniformSlot * UniformSlotStride,
                UniformSize = uniformSize,
                _jsHandle_mainTexture = _jsHandle_texture,
                _jsHandle_mainSampler = _jsHandle_sampler,
                _jsHandle_maskTexture = _jsHandle_maskTexture,
                _jsHandle_maskSampler = _jsHandle_maskSampler,
            };

            // AOT 源生成序列化：禁止运行时反射，也禁止手工拼 JSON。
            string json = JsonTool.ToJson(descriptor, AppJsonContext.Default.WebGpuBindGroupDescriptor);
            _jsHandle_bindGroup = JSBind_WebGPU.CreateBindGroup(_jsHandle_pipeline, 0, json);
            if (_jsHandle_bindGroup == 0) throw new InvalidOperationException("[webgpu] 创建绑定组失败。");
            _bindGroups[key] = _jsHandle_bindGroup;
            return _jsHandle_bindGroup;
        }

        /// <summary>
        /// 销毁并移除引用指定 GPU 资源的绑定组。绑定组现在跨帧复用，故资源销毁时必须主动失效，
        /// 否则会留下悬空句柄；这里销毁的是 JS 侧 GPUBindGroup，不只是清掉 C# 字典项。
        /// </summary>
        private void InvalidateBindGroups(Func<(int Pipeline, int Texture, int Sampler, int MaskTexture, int MaskSampler, int Slot), bool> predicate)
        {
            List<(int Pipeline, int Texture, int Sampler, int MaskTexture, int MaskSampler, int Slot)> stale = new();
            foreach (var pair in _bindGroups)
            {
                if (!predicate(pair.Key)) continue;
                JSBind_WebGPU.DestroyBindGroup(pair.Value);
                stale.Add(pair.Key);
            }
            foreach (var key in stale)
            {
                _bindGroups.Remove(key);
            }
        }

        /// <summary>
        /// 分配 uniform 槽位并写入矩阵（由精灵程序的 Apply 调用）。
        /// <para>
        /// 【矩阵相同则复用槽位】同一渲染目标、同一视口下，一帧内大量 <c>SpriteBatch.Begin/End</c>
        /// 用的其实是<b>同一个投影矩阵</b>。重 2D 游戏（每个图元一次 Begin/End）一帧能有几百个批次，
        /// 逐个占槽就等于往 uniform 缓冲里写几百份完全相同的数据，白白耗尽上限。
        /// 这里只在矩阵真的变化时才占新槽 —— 于是槽位消耗从"批次数"降为"投影变化次数"。
        /// </para>
        /// </summary>
        /// <summary>
        /// 分配（或复用）一个 uniform 槽位并写入矩阵与中性材质属性，返回槽号供建绑定组用。
        /// <paramref name="forceNewSlot"/>：带材质属性时必须独占新槽 —— 同帧内多次 writeBuffer 到同一区间，
        /// 后写的值会覆盖先写的，而所有 draw 都排在帧末 submit 时才执行（见 render_webgpu.ts 的 endFrame）。
        /// </summary>
        internal int AllocateTransform(in Matrix4x4 matrix, bool forceNewSlot = false)
        {
            _lastUniformLayout = null;
            if (!forceNewSlot && _hasTransform && SameTransform(matrix, _lastTransform)) return _uniformSlot;

            if (_nextUniformSlot >= UniformSlotCount)
                throw new InvalidOperationException(
                    $"[webgpu] 单帧 uniform 槽位耗尽（上限 {UniformSlotCount}）：SpriteBatch 的 Begin/End 次数过多，请合并批次。");

            _uniformSlot = _nextUniformSlot++;
            _lastTransform = matrix;
            _hasTransform = true;
            _uniformSlotHasOverrides = false;
            JSBind_WebGPU.WriteBuffer(_jsHandle_uniformBuffer, _uniformSlot * UniformSlotStride, Unsafe.AsRef(in matrix).GetSpan());
            WriteMaterialDefaults(_uniformSlot);
            return _uniformSlot;
        }

        /// <summary>
        /// 自定义 WGSL（反射布局）专用的槽位分配：按反射字段偏移写入投影矩阵与默认材质值，
        /// 写入长度取反射结构体总大小。默认 2D / 3D 仍走上面的手动 <see cref="AllocateTransform(in Matrix4x4, bool)"/>。
        /// </summary>
        internal int AllocateTransform(in Matrix4x4 matrix, ReflectedUniformLayout layout, bool forceNewSlot = false)
        {
            if (!forceNewSlot
                && _hasTransform
                && SameTransform(matrix, _lastTransform)
                && ReferenceEquals(_lastUniformLayout, layout)
                && !_uniformSlotHasOverrides)
            {
                return _uniformSlot;
            }

            if (_nextUniformSlot >= UniformSlotCount)
                throw new InvalidOperationException(
                    $"[webgpu] 单帧 uniform 槽位耗尽（上限 {UniformSlotCount}）：SpriteBatch 的 Begin/End 次数过多，请合并批次。");
            if (layout.Size <= 0 || layout.Size > UniformSlotStride)
                throw new InvalidOperationException(
                    $"[webgpu] 反射 uniform 大小 {layout.Size} 超出单槽容量 {UniformSlotStride}。");

            _uniformSlot = _nextUniformSlot++;
            _lastTransform = matrix;
            _hasTransform = true;
            _lastUniformLayout = layout;
            _uniformSlotHasOverrides = false;

            Span<byte> bytes = layout.Size <= 1024
                ? stackalloc byte[layout.Size]
                : new byte[layout.Size];
            layout.WriteDefaults(bytes, matrix);
            JSBind_WebGPU.WriteBuffer(_jsHandle_uniformBuffer, _uniformSlot * UniformSlotStride, bytes);
            return _uniformSlot;
        }

        /// <summary>标记当前 uniform 槽已写入材质属性覆盖值，下次布局复用判断会重新分配槽。</summary>
        internal void MarkUniformSlotOverrides()
        {
            _uniformSlotHasOverrides = true;
        }

        /// <summary>逐元素判等（Matrix4x4 未定义 == 运算符，且 Equals 走装箱，不适合每帧数百次的比较）。</summary>
        private static bool SameTransform(in Matrix4x4 a, in Matrix4x4 b)
            => a.M11 == b.M11 && a.M12 == b.M12 && a.M13 == b.M13 && a.M14 == b.M14
            && a.M21 == b.M21 && a.M22 == b.M22 && a.M23 == b.M23 && a.M24 == b.M24
            && a.M31 == b.M31 && a.M32 == b.M32 && a.M33 == b.M33 && a.M34 == b.M34
            && a.M41 == b.M41 && a.M42 == b.M42 && a.M43 == b.M43 && a.M44 == b.M44;


        // ================================================================
        // 纹理
        // ================================================================

        public void CreateTexture(Texture2D texture, int width, int height, bool mipmap, SurfaceFormat format, Texture2D.SurfaceType type)
        {
            // 渲染目标也是一张普通纹理（单采样、可采样），额外附件（MSAA / 深度）在
            // CreateRenderTarget 里补建，与 MonoGame 各后端的分工一致。
            // 仅渲染目标（RenderTarget 类型）需要 COPY_SRC 用途，供 readPixels 中转读回；
            // 普通纹理（字体图集、白色像素、加载的贴图等）一律不加，避免污染用途组合导致闪烁。
            int _jsHandle_texture = JSBind_WebGPU.CreateTexture(width, height, SurfaceFormatToWebGpu(format), 1,
                type == Texture2D.SurfaceType.RenderTarget ? 0x01 : 0);
            if (_jsHandle_texture == 0) throw new InvalidOperationException("[webgpu] 创建纹理失败。");
            _textures[texture] = _jsHandle_texture;
        }

        /// <summary>整张上传（origin 为 0,0）。</summary>
        public void SetTextureData(Texture2D texture, int level, Span<byte> bytes)
            => JSBind_WebGPU.UploadTexture(RequireTexture(texture), bytes,
                0, 0, texture.Width, texture.Height, SurfaceFormatToWebGpu(texture.Format));

        /// <summary>
        /// 区域上传。WebGPU 的 queue.writeTexture 原生支持写入原点，故子区域直接走 origin 即可
        /// —— SpriteFont 的字形图集正是靠它逐块填充的，这里是 2D 文本渲染的必经路径。
        /// </summary>
        public void SetTextureData(Texture2D texture, int level, Rectangle rect, Span<byte> bytes)
            => JSBind_WebGPU.UploadTexture(RequireTexture(texture), bytes,
                rect.X, rect.Y, rect.Width, rect.Height, SurfaceFormatToWebGpu(texture.Format));

        public void DeleteTexture(Texture2D texture)
        {
            if (!_textures.TryGetValue(texture, out int _jsHandle_texture)) return;
            InvalidateBindGroups(key => key.Texture == _jsHandle_texture || key.MaskTexture == _jsHandle_texture);
            JSBind_WebGPU.DestroyTexture(_jsHandle_texture);
            _textures.Remove(texture);
        }

        private int RequireTexture(Texture2D texture)
        {
            if (_textures.TryGetValue(texture, out int _jsHandle_texture)) return _jsHandle_texture;
            throw new InvalidOperationException("[webgpu] 纹理尚未在 WebGPU 后端创建。");
        }


        // ================================================================
        // 尚未实现的能力（步骤④）
        // ================================================================

        public void ReadPixel(int x, int y, int viewportHeight, Span<byte> rgba)
            => throw new NotSupportedException("WebGPU 后端暂不支持读像素（步骤④）。");

        public async Task ReadPixels(int x, int y, int width, int height, byte[] rgba)
        {
            // 读回前必须先把通道提交掉：pass 还开着时，本通道的写入尚未落进纹理，
            // 此时 copyTextureToBuffer（另一个 encoder 提交）拷到的是【本通道之前】的内容。
            if (_frameActive) EndFrame();

            // 取当前绑定的单采样颜色纹理（MSAA 时取解析目标）；它须带 COPY_SRC 用途（createTexture 已加）。
            int srcTex = _jsHandle_resolveTarget != 0 ? _jsHandle_resolveTarget : _jsHandle_colorTarget;
            if (srcTex == 0) return;
            // 异步发起（copyTextureToBuffer + mapAsync），结果暂存 JS 模块；再同步拷回 rgba。
            await JSBind_WebGPU.ReadPixels(srcTex, x, y, width, height).ConfigureAwait(false);
            JSBind_WebGPU.ReadPixelsGet(rgba);
        }

        public void SetScissor(int x, int y, int width, int height)
        {
            // WebGPU 的 scissor 永远生效（没有 enable 位）。未设置时通道默认用整个附件范围，
            // 因此"不启用裁剪"的行为天然正确；要支持真正的裁剪矩形需另加 setScissorRect 绑定（待办）。
        }

        /// <summary>
        /// 创建渲染目标的额外附件（照 MonoGame 各后端的分工）：多重采样颜色纹理 + 深度纹理。
        /// 可采样的单采样颜色纹理已由 <see cref="CreateTexture"/> 建好。
        /// </summary>
        public void CreateRenderTarget(IRenderTarget renderTarget, int width, int height, DepthFormat depthFormat)
        {
            int _jsHandle_msaa = 0;
            if (renderTarget.MultiSampleCount > 0)
            {
                // 多重采样颜色附件：只用于渲染，最后解析进单采样纹理。
                _jsHandle_msaa = JSBind_WebGPU.CreateTexture(width, height, RtColorFormat, renderTarget.MultiSampleCount, 0);
                if (_jsHandle_msaa == 0) throw new InvalidOperationException("[webgpu] 创建多重采样附件失败。");
            }

            int _jsHandle_depth = 0;
            string depthName = DepthFormatName(depthFormat);
            if (depthName.Length > 0)
            {
                _jsHandle_depth = JSBind_WebGPU.CreateTexture(width, height, depthName, renderTarget.MultiSampleCount, 0);
                if (_jsHandle_depth == 0) throw new InvalidOperationException("[webgpu] 创建深度附件失败。");
            }

            _renderTargetExtras[renderTarget] = (_jsHandle_msaa, _jsHandle_depth, depthName);
        }

        public void DeleteRenderTarget(IRenderTarget renderTarget)
        {
            if (!_renderTargetExtras.TryGetValue(renderTarget, out (int Msaa, int Depth, string DepthFormat) extras)) return;

            if (extras.Msaa != 0)
            {
                InvalidateBindGroups(key => key.Texture == extras.Msaa || key.MaskTexture == extras.Msaa);
                JSBind_WebGPU.DestroyTexture(extras.Msaa);
            }
            if (extras.Depth != 0)
            {
                InvalidateBindGroups(key => key.Texture == extras.Depth || key.MaskTexture == extras.Depth);
                JSBind_WebGPU.DestroyTexture(extras.Depth);
            }
            _renderTargetExtras.Remove(renderTarget);
        }

        /// <summary>
        /// 绑定渲染目标集合。
        /// <para>
        /// 关键：WebGPU 的通道附件（含 <c>resolveTarget</c>）在通道创建时就固定，
        /// 因此切换目标<b>必须先结束当前通道</b> —— 这与 MonoGame 里
        /// <c>ApplyRenderTargets</c> 开头先调 <c>PlatformResolveRenderTargets</c> 是同一个契约。
        /// </para>
        /// <para>MSAA 走 Vulkan 的 pResolveAttachments 语义：渲染进多重采样纹理，
        /// 解析目标指向 RT 自己的单采样纹理，通道结束时自动完成解析。</para>
        /// </summary>
        public IRenderTarget ApplyRenderTargets(RenderTargetBinding[] bindings, int count)
        {
            var first = (IRenderTarget)bindings[0].RenderTarget!;

            int color = RequireTexture((Texture2D)first);
            _renderTargetExtras.TryGetValue(first, out (int Msaa, int Depth, string DepthFormat) extras);

            if (extras.Msaa != 0)
            {
                _jsHandle_colorTarget = extras.Msaa;   // 渲染进多重采样附件
                _jsHandle_resolveTarget = color;       // 解析回可采样的单采样纹理
            }
            else
            {
                _jsHandle_colorTarget = color;
                _jsHandle_resolveTarget = 0;
            }
            _jsHandle_depthTarget = extras.Depth;
            _targetDepthStencilFormat = extras.DepthFormat;

            _targetFormat = RtColorFormat;
            _targetSampleCount = first.MultiSampleCount > 0 ? first.MultiSampleCount : 1;

            // 附件变了，已经开始绘制的通道必须收掉重开。
            if (_frameActive) EndFrame();
            return first;
        }

        public void ApplyDefaultRenderTarget()
        {
            _jsHandle_colorTarget = 0;
            _jsHandle_resolveTarget = 0;
            _jsHandle_depthTarget = 0;
            // 画布通道目前不带深度附件（depthClear < 0），故也没有模板附件。
            _targetDepthStencilFormat = string.Empty;
            _targetFormat = _canvasFormat;
            _targetSampleCount = _canvasSampleCount;

            if (_frameActive) EndFrame();
        }

        /// <summary>
        /// 解析渲染目标。WebGPU 的解析由通道的 resolveTarget 在<b>通道结束时自动完成</b>
        /// （等价 Vulkan 的 pResolveAttachments，而非 GL 的 blitFramebuffer），
        /// 所以这里只需保证通道已经结束 —— 上层正是在切换 / 解绑目标前调用它。
        /// </summary>
        public void ResolveRenderTarget(IRenderTarget renderTarget)
        {
            if (_frameActive) EndFrame();
        }


        public int GetError() => 0;

        /// <summary>
        /// 设置视口。
        /// <para>
        /// 渲染到<b>离屏目标</b>时不能去动画布尺寸：WebGPU 的绘制区域默认就是通道附件的整个范围，
        /// 而改画布尺寸会连带重新配置交换链（作废当前帧纹理）。故离屏时这里只记尺寸、不下发。
        /// </para>
        /// </summary>
        public void SetViewport(int x, int y, int width, int height)
        {
            if (_jsHandle_colorTarget != 0) return;
            JSBind_WebGPU.Resize(width, height);
        }

        public void Dispose()
        {
            foreach (int _jsHandle_bindGroup in _bindGroups.Values) JSBind_WebGPU.DestroyBindGroup(_jsHandle_bindGroup);
            _bindGroups.Clear();

            foreach (int _jsHandle_sampler in _samplers.Values) JSBind_WebGPU.DestroySampler(_jsHandle_sampler);
            _samplers.Clear();

            foreach (int _jsHandle_pipeline in _pipelines.Values) JSBind_WebGPU.DestroyPipeline(_jsHandle_pipeline);
            _pipelines.Clear();

            foreach (int _jsHandle_texture in _textures.Values) JSBind_WebGPU.DestroyTexture(_jsHandle_texture);
            _textures.Clear();

            foreach (WebGPUShaderProgramBase program in _ownedPrograms) program.Dispose();
            _ownedPrograms.Clear();
            _shaderReflections.Clear();
            _current2D = null;
            JSBind_WebGPU.DestroyBuffer(_jsHandle_vertexBuffer);
            JSBind_WebGPU.DestroyBuffer(_jsHandle_indexBuffer);
            JSBind_WebGPU.DestroyBuffer(_jsHandle_meshIndexBuffer);
            JSBind_WebGPU.DestroyBuffer(_jsHandle_uniformBuffer);
        }

        /// <summary>
        /// 静态四边形索引，与 <see cref="WebGl20Backend"/> 完全一致：
        /// 顶点顺序 TL,TR,BL,BR，两个三角形绕向相同 —— 三角1 = (0,1,2)，三角2 = (1,3,2)。
        /// </summary>
        private static byte[] BuildQuadIndices(int spriteCount)
        {
            byte[] data = new byte[spriteCount * IndicesPerSprite * sizeof(ushort)];
            Span<ushort> indices = MemoryMarshal.Cast<byte, ushort>(data.AsSpan());
            for (int i = 0; i < spriteCount; i++)
            {
                int v = i * VerticesPerSprite;
                int o = i * IndicesPerSprite;
                indices[o + 0] = (ushort)(v + 0);
                indices[o + 1] = (ushort)(v + 1);
                indices[o + 2] = (ushort)(v + 2);
                indices[o + 3] = (ushort)(v + 1);
                indices[o + 4] = (ushort)(v + 3);
                indices[o + 5] = (ushort)(v + 2);
            }
            return data;
        }

    }

}
