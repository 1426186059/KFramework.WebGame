namespace KFramework.MonoGame
{
    internal sealed partial class WebGl20Backend : IGraphicsBackend
    {
        /// <summary>运行时查询的 <c>QUERY_UNIFORM_BUFFER_OFFSET_ALIGNMENT</c>（实现相关，常见 256）。</summary>
        private readonly int _uniformBufferOffsetAlignment;

        /// <summary>运行时查询的 <c>QUERY_MAX_UNIFORM_BLOCK_SIZE</c>（单块常量缓冲上限，常见 16384 / 65536 字节）。</summary>
        private readonly int _maxUniformBlockSize;

        // 默认着色器程序在首次绘制时才创建：构造 WebGl20Backend 时 GraphicsDevice 还没建好，
        // 程序构造要从 Game.Current.GraphicsDevice.Backend 取当前 WebGL 后端。
        private ShaderEffect? _defaultEffect;
        private ShaderEffect? _default3DEffect;
        private ShaderEffect? _defaultGpuInstanceEffect;
        private ShaderEffect? _defaultUrpEffect;

        internal ShaderEffect DefaultEffect => _defaultEffect ??= new ShaderEffect(new WebGL_ShaderProgram_2D_Default());
        internal ShaderEffect Default3DEffect => _default3DEffect ??= new ShaderEffect(new WebGL_ShaderProgram_3D());
        internal ShaderEffect DefaultGpuInstanceEffect => _defaultGpuInstanceEffect ??= new ShaderEffect(new WebGL_ShaderProgram_2D_GpuInstance(null));
        internal ShaderEffect DefaultUrpEffect => _defaultUrpEffect ??= new ShaderEffect(new WebGL_ShaderProgram_2D_Urp(null));

        // 记录当前视口尺寸：glScissor 用左下原点，需据此把"屏幕左上原点"的裁剪矩形翻转到 GL 坐标。
        private int _viewportWidth, _viewportHeight;

        private BlendState? _appliedBlend;
        private DepthStencilState? _appliedDepthStencil;
        private RasterizerState? _appliedRasterizer;

        public int MaxTextureSize { get; private set; }
        public string Renderer { get; private set; } = string.Empty;
        public string Name => "WebGL2";

        public WebGl20Backend()
        {
            var contextSetting = Game.Current?.EngineInitSetting.WebGL ?? new EngineInitSetting.WebGLSetting();
            JSBind_WEBGL20.SetWebGLContext(
                contextSetting.Antialias,
                contextSetting.Alpha,
                contextSetting.PremultipliedAlpha,
                contextSetting.PreserveDrawingBuffer,
                contextSetting.Depth,
                contextSetting.Stencil,
                contextSetting.PowerPreference ?? "high-performance", contextSetting.Desynchronized);

            if (!JSBind_WEBGL20.InitContext())
            {
                throw new InvalidOperationException("无法创建 WebGL 2.0 上下文，请使用支持 WebGL2 的浏览器。");
            }

            MaxTextureSize = JSBind_WEBGL20.GetParameterInt(JSBind_WEBGL20.QUERY_MAX_TEXTURE_SIZE);
            Renderer = JSBind_WEBGL20.GetParameterString(JSBind_WEBGL20.QUERY_RENDERER);

            // 一些动态常量必须在创建默认 URP 程序之前查询：程序构造要看对齐值来决定逐物体步长。
            int alignment = JSBind_WEBGL20.GetParameterInt(JSBind_WEBGL20.QUERY_UNIFORM_BUFFER_OFFSET_ALIGNMENT);
            _uniformBufferOffsetAlignment = alignment > 0 ? alignment : 256;   // 实现没给就按最常见的 256 保守处理
            int maxBlockSize = JSBind_WEBGL20.GetParameterInt(JSBind_WEBGL20.QUERY_MAX_UNIFORM_BLOCK_SIZE);
            _maxUniformBlockSize = maxBlockSize > 0 ? maxBlockSize : 16384;     // WebGL2 规范最低保证 16KB

            // 默认绑的是画布（屏幕），正面绕序按屏幕投影设定；切到离屏 RT 时会由 ApplyRenderTargets 切换。
            ApplyFrontFace(false);
        }

        public void EndFrame() { }

        internal int GetUniformBufferOffsetAlignment()
        {
            return _uniformBufferOffsetAlignment;
        }

        /// <summary>单个 uniform block 的最大字节数（运行时查询 <c>QUERY_MAX_UNIFORM_BLOCK_SIZE</c>）。</summary>
        internal int MaxUniformBlockSize => _maxUniformBlockSize;

        /// <summary>逐物体常量每条记录的步长：<see cref="UrpDrawData.SizeInBytes"/> 向上取整到对齐值。</summary>
        public int GetUrpDrawDataStride()
        {
            return WebGL_ShaderFunc.AlignUp(UrpDrawData.SizeInBytes, _uniformBufferOffsetAlignment);
        }

        /// <summary>
        /// 按当前渲染目标设置正面绕序（照 PixiJS 的 frontFaceInverted）：
        /// 屏幕投影翻 Y、离屏 RT 投影不翻 Y，同一个三角形在两处的 NDC 绕序相反，
        /// 因此正面判定必须跟着目标切换，才能让 CullBack / CullFront 在屏幕与离屏一致。
        /// 即使 CullMode.Off 也要下发，否则着色器里的 gl_FrontFacing 会读反。
        /// </summary>
        private void ApplyFrontFace(bool isRenderTarget)
        {
            //WebGL 得根据是否离屏，来处理哪种绕序为 正面。
            JSBind_WEBGL20.FrontFace(isRenderTarget ? JSBind_WEBGL20.CW : JSBind_WEBGL20.CCW);
        }

        public Task InitializeAsync()
        {
            // 初始化已在构造函数中同步完成（WebGL 上下文创建是同步的）。
            return Task.CompletedTask;
        }

        public int GetError()
        {
            return JSBind_WEBGL20.GetError();
        }

        public void SetViewport(int x, int y, int width, int height)
        {
            _viewportWidth = width;
            _viewportHeight = height;
            JSBind_WEBGL20.Viewport(x, y, width, height);
        }

        public void SetScissor(int x, int y, int width, int height)
        {
            // 上层（KFramework.MonoGameExtend.Mask.Mask 等）传入的是屏幕左上原点、Y 向下的坐标；WebGL 的 glScissor 用左下原点，故翻转 Y。
            // 全屏矩形 (x=0,y=0,w=W,h=H) 翻转后仍为 (0,0,W,H)，与历史内部调用一致。
            int glY = _viewportHeight - (y + height);
            JSBind_WEBGL20.Scissor(x, glY, width, height);
        }

        public void Clear(Color color)
        {
            JSBind_WEBGL20.ClearColor(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f);
            // 模板一并清：上下文已申请了模板缓冲（stencil:true），不清会留着上一帧的残值，
            // 一旦有页开启模板测试就会读到脏数据。
            JSBind_WEBGL20.Clear(JSBind_WEBGL20.COLOR_BUFFER_BIT | JSBind_WEBGL20.DEPTH_BUFFER_BIT | JSBind_WEBGL20.STENCIL_BUFFER_BIT);
        }

        /// <summary>读像素。WebGL 的帧缓冲原点在左下，故这里做 Y 换算（上层按左上原点传入）。</summary>
        public void ReadPixel(int x, int y, int viewportHeight, Span<byte> rgba)
        {
            JSBind_WEBGL20.ReadPixel(x, viewportHeight - 1 - y, rgba);
        }

        public Task ReadPixels(int x, int y, int width, int height, byte[] rgba)
        {
            JSBind_WEBGL20.ReadPixels(x, y, width, height, rgba);
            return Task.CompletedTask;
        }

        public void SetBlendState(BlendState state)
        {
            if (ReferenceEquals(_appliedBlend, state)) return;
            _appliedBlend = state;

            if (state.Enabled)
            {
                // BLEND 开：下发因子 + 混合方程（RGB 与 Alpha 各一条方程）。
                JSBind_WEBGL20.Enable(JSBind_WEBGL20.BLEND);
                JSBind_WEBGL20.BlendFuncSeparate(
                    ToGLBlendMode(state.SourceColorBlendFactor),
                    ToGLBlendMode(state.DestinationColorBlendFactor),
                    ToGLBlendMode(state.SourceAlphaBlendFactor),
                    ToGLBlendMode(state.DestinationAlphaBlendFactor));
                JSBind_WEBGL20.BlendEquationSeparate(ToGLBlendOp(state.ColorBlendOperation),
                                            ToGLBlendOp(state.AlphaBlendOperation));
            }
            else
            {
                // Enabled=false（如 Opaque）：彻底关闭混合单元，整像素直接覆盖，省去一次混合开销。
                JSBind_WEBGL20.Disable(JSBind_WEBGL20.BLEND);
            }
        }

        /// <summary>中立混合因子 → GL 常量（GL 常量只应出现在后端里，公共状态类保持后端无关）。</summary>
        private static int ToGLBlendMode(BlendMode mode)
        {
            return mode switch
            {
                BlendMode.Zero => JSBind_WEBGL20.ZERO,
                BlendMode.One => JSBind_WEBGL20.ONE,
                BlendMode.DstColor => JSBind_WEBGL20.DST_COLOR,
                BlendMode.SrcColor => JSBind_WEBGL20.SRC_COLOR,
                BlendMode.OneMinusDstColor => JSBind_WEBGL20.ONE_MINUS_DST_COLOR,
                BlendMode.SrcAlpha => JSBind_WEBGL20.SRC_ALPHA,
                BlendMode.OneMinusSrcColor => JSBind_WEBGL20.ONE_MINUS_SRC_COLOR,
                BlendMode.DstAlpha => JSBind_WEBGL20.DST_ALPHA,
                BlendMode.OneMinusDstAlpha => JSBind_WEBGL20.ONE_MINUS_DST_ALPHA,
                BlendMode.SrcAlphaSaturate => JSBind_WEBGL20.SRC_ALPHA_SATURATE,
                BlendMode.OneMinusSrcAlpha => JSBind_WEBGL20.ONE_MINUS_SRC_ALPHA,
                _ => JSBind_WEBGL20.ONE,
            };
        }

        /// <summary>中立混合运算 → GL 混合方程常量。</summary>
        private static int ToGLBlendOp(BlendOp op)
        {
            return op switch
            {
                BlendOp.Sub => JSBind_WEBGL20.BLEND_FUNC_SUBTRACT,
                BlendOp.RevSub => JSBind_WEBGL20.BLEND_FUNC_REVERSE_SUBTRACT,
                BlendOp.Min => JSBind_WEBGL20.BLEND_FUNC_MIN,
                BlendOp.Max => JSBind_WEBGL20.BLEND_FUNC_MAX,
                _ => JSBind_WEBGL20.BLEND_FUNC_ADD,
            };
        }

        /// <summary>
        /// 把光栅化状态下发给 WebGL。
        /// <see cref="CullMode.Off"/> 关闭剔除；Front / Back 开启 CULL_FACE 后直接对应
        /// GL 的 FRONT / BACK —— 正面绕序已由 <see cref="ApplyFrontFace"/> 按当前渲染目标设好，
        /// “面朝向”与 GL 的剔除面同名同义，无需再按绕序换算。
        /// </summary>
        public void ApplyRasterizerState(RasterizerState state)
        {
            if (ReferenceEquals(_appliedRasterizer, state)) return;
            _appliedRasterizer = state;

            switch (state.CullMode)
            {
                case CullMode.Off:
                    JSBind_WEBGL20.Disable(JSBind_WEBGL20.CULL_FACE);
                    break;
                case CullMode.Front:
                    JSBind_WEBGL20.Enable(JSBind_WEBGL20.CULL_FACE);
                    JSBind_WEBGL20.CullFace(JSBind_WEBGL20.FRONT);
                    break;
                case CullMode.Back:
                    JSBind_WEBGL20.Enable(JSBind_WEBGL20.CULL_FACE);
                    JSBind_WEBGL20.CullFace(JSBind_WEBGL20.BACK);
                    break;
                default:
                    JSBind_WEBGL20.Enable(JSBind_WEBGL20.CULL_FACE);
                    JSBind_WEBGL20.CullFace(JSBind_WEBGL20.BACK);
                    break;
            }

            if (state.ScissorTestEnable)
                JSBind_WEBGL20.Enable(JSBind_WEBGL20.SCISSOR_TEST);
            else
                JSBind_WEBGL20.Disable(JSBind_WEBGL20.SCISSOR_TEST);
        }

        /// <summary>
        /// 把深度 / 模板状态下发给 WebGL（照 MonoGame 的 DepthStencilState.Apply）。
        /// 切换 DEPTH_TEST 开关，并下发深度写入掩码与比较函数。
        /// </summary>
        public void ApplyDepthStencilState(DepthStencilState state)
        {
            if (ReferenceEquals(_appliedDepthStencil, state)) return;
            _appliedDepthStencil = state;

            ApplyDepth(state.Depth);
            ApplyStencil(state.Stencil);
        }

        /// <summary>
        /// 深度部分。Unity 语义：<see cref="CompareFunction.Disabled"/> 即关闭深度测试，
        /// 不再单独看一个 bool 开关。
        /// </summary>
        private void ApplyDepth(DepthState depth)
        {
            if (depth.DepthCompare != CompareFunction.Disabled)
                JSBind_WEBGL20.Enable(JSBind_WEBGL20.DEPTH_TEST);
            else
                JSBind_WEBGL20.Disable(JSBind_WEBGL20.DEPTH_TEST);

            JSBind_WEBGL20.DepthMask(depth.DepthWrite);
            JSBind_WEBGL20.DepthFunc(ToGLCompareFunction(depth.DepthCompare));
        }

        /// <summary>
        /// 模板部分。正反面各下发一组「比较函数 + 三种结果的操作」；
        /// 关闭时直接 disable(STENCIL_TEST)，不碰其余模板状态。
        /// </summary>
        private void ApplyStencil(StencilState stencil)
        {
            if (!stencil.Enabled)
            {
                JSBind_WEBGL20.Disable(JSBind_WEBGL20.STENCIL_TEST);
                return;
            }

            JSBind_WEBGL20.Enable(JSBind_WEBGL20.STENCIL_TEST);
            JSBind_WEBGL20.StencilMask(stencil.WriteMask);

            JSBind_WEBGL20.StencilFuncSeparate(JSBind_WEBGL20.FRONT,
                ToGLCompareFunction(stencil.CompareFunctionFront), stencil.Reference, stencil.ReadMask);
            JSBind_WEBGL20.StencilOpSeparate(JSBind_WEBGL20.FRONT,
                ToGLStencilOp(stencil.FailOperationFront),
                ToGLStencilOp(stencil.ZFailOperationFront),
                ToGLStencilOp(stencil.PassOperationFront));

            JSBind_WEBGL20.StencilFuncSeparate(JSBind_WEBGL20.BACK,
                ToGLCompareFunction(stencil.CompareFunctionBack), stencil.Reference, stencil.ReadMask);
            JSBind_WEBGL20.StencilOpSeparate(JSBind_WEBGL20.BACK,
                ToGLStencilOp(stencil.FailOperationBack),
                ToGLStencilOp(stencil.ZFailOperationBack),
                ToGLStencilOp(stencil.PassOperationBack));
        }

        /// <summary>中立模板操作 → GL 常量。</summary>
        private static int ToGLStencilOp(StencilOp op)
        {
            return op switch
            {
                StencilOp.Zero => JSBind_WEBGL20.ZERO,
                StencilOp.Replace => JSBind_WEBGL20.STENCIL_REPLACE,
                StencilOp.IncrementSaturate => JSBind_WEBGL20.STENCIL_INCR,
                StencilOp.DecrementSaturate => JSBind_WEBGL20.STENCIL_DECR,
                StencilOp.Invert => JSBind_WEBGL20.STENCIL_INVERT,
                StencilOp.IncrementWrap => JSBind_WEBGL20.STENCIL_INCR_WRAP,
                StencilOp.DecrementWrap => JSBind_WEBGL20.STENCIL_DECR_WRAP,
                _ => JSBind_WEBGL20.STENCIL_KEEP,
            };
        }

        private static int ToGLCompareFunction(CompareFunction func)
        {
            return func switch
            {
                CompareFunction.Never => JSBind_WEBGL20.NEVER,
                CompareFunction.Less => JSBind_WEBGL20.LESS,
                CompareFunction.Equal => JSBind_WEBGL20.EQUAL,
                CompareFunction.LessEqual => JSBind_WEBGL20.LEQUAL,
                CompareFunction.Greater => JSBind_WEBGL20.GREATER,
                CompareFunction.NotEqual => JSBind_WEBGL20.NOTEQUAL,
                CompareFunction.GreaterEqual => JSBind_WEBGL20.GEQUAL,
                _ => JSBind_WEBGL20.ALWAYS,     // Always 与 Disabled
            };
        }


        public void Dispose()
        {
            // 渲染目标的 FBO 缓存归后端所有，随设备一起释放（单个 RT 的 Dispose 会先摘掉自己的条目）。
            foreach (int _jsHandle_framebuffer in _glFramebuffers.Values)
            {
                JSBind_WEBGL20.DeleteFramebuffer(_jsHandle_framebuffer);
            }
            _glFramebuffers.Clear();

            _defaultEffect?.Dispose();
            _default3DEffect?.Dispose();   // 释放 _mesh3D
            _defaultGpuInstanceEffect?.Dispose();
            _defaultUrpEffect?.Dispose();

            // 共享 VAO 集合最后统一释放（各 Shader 的 Dispose 不再碰 VAO）。
            WebGL_SharedVAOSet.Dispose();
            CurrentShaderProgram = null;
        }

    }
}
