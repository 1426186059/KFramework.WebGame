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
        private BlendState _blend = null!;
        private SamplerState _sampler = SamplerState.Point;
        private RasterizerState _rasterizer = RasterizerState.CullNone;

        // 当前材质由 GraphicsDevice.ApplyMaterial 每批下发一次；_blend / _depthStencil / _rasterizer / _sampler
        // 都是它的状态快照（管线烘焙用）；Effect / Block 属性由手动或反射属性应用器写入 uniform 槽。
        internal Material? CurrentMaterial { get; private set; }

        private bool _frameActive;

        public string Name => "WebGPU";
        private ShaderEffect _defaultEffect = null!;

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
            _defaultEffect = new ShaderEffect(this, _default2D);
            _current2D = _default2D;
            // 3D 网格程序自带独立的 WGSL 与 shader module，管线缓存按键中的 module 区分。
            _mesh3D = new WebGPU_ShaderProgram_3D(this);
            _ownedPrograms.Add(_mesh3D);

            CreateSharedBuffers();
        }

        // ================================================================
        // 主链路：清屏 / 状态 / 绘制 / 收帧
        // ================================================================

        /// <summary>
        /// 开帧并清屏。WebGPU 没有独立的 clear：clearValue 必须在 beginRenderPass 时给出，
        /// 所以本方法即"开帧"。若上一帧的通道还开着，先提交掉。
        /// </summary>
        public void Clear(Color color)
        {
            BeginPass(color, clear: true);
        }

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

            // 槽位重置与 0 号槽初始化归 Shader partial 的共享 uniform 缓冲管理。
            ResetUniformSlots();
        }

        /// <summary>收帧：结束渲染通道并提交命令缓冲。GraphicsDevice.EndFrame 会调用它。</summary>
        public void EndFrame()
        {
            if (!_frameActive) return;
            JSBind_WebGPU.EndFrame();
            _frameActive = false;
            _vertexBump = 0;
        }

        public void SetBlendState(BlendState state)
        {
            _blend = state;
        }

        public void SetSamplerState(SamplerState state)
        {
            _sampler = state;
        }

        /// <summary>当前深度/模板状态。WebGPU 里它是管线的烘焙属性，故先记下来，建管线时一起编进去。</summary>
        private DepthStencilState _depthStencil = DepthStencilState.None;

        /// <summary>
        /// 光栅化状态在 WebGPU 里是<b>管线对象的属性</b>，不能像 WebGL 那样随时切换，
        /// 故这里只记下当前 Material 的快照，真正生效发生在 GetOrCreatePipeline 建/取管线时。
        /// </summary>
        public void ApplyRasterizerState(RasterizerState state)
        {
            _rasterizer = state;
        }

        public void ApplyDepthStencilState(DepthStencilState state)
        {
            _depthStencil = state;
        }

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

        public void SetScissor(int x, int y, int width, int height)
        {
            // WebGPU 的 scissor 永远生效（没有 enable 位）。未设置时通道默认用整个附件范围，
            // 因此"不启用裁剪"的行为天然正确；要支持真正的裁剪矩形需另加 setScissorRect 绑定（待办）。
        }

        public int GetError()
        {
            return 0;
        }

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

            foreach (int _jsHandle_texture in _textureHandles) JSBind_WebGPU.DestroyTexture(_jsHandle_texture);
            _textureHandles.Clear();

            foreach (WebGPUShaderProgramBase program in _ownedPrograms) program.Dispose();
            _ownedPrograms.Clear();
            _shaderReflections.Clear();
            _current2D = null;
            DisposeSharedBuffers();
        }
    }
}
