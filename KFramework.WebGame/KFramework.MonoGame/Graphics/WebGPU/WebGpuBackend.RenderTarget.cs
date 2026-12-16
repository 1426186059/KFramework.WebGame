namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 后端 —— 渲染目标（离屏附件 / 通道附件切换 / 解析 / 读回）。
    /// </summary>
    internal sealed partial class WebGpuBackend
    {
        /// <summary>离屏渲染目标的纹理格式（画布格式可能不同，二者管线不可混用）。</summary>
        private const string RtColorFormat = "rgba8unorm";

        /// <summary>深度附件格式（通道的 depthStencil 与管线的 depthStencil 必须一致）。</summary>
        private const string RtDepthFormat = "depth24plus";

        /// <summary>深度 + 模板附件格式：DepthFormat.Depth24Stencil8 用，二者共用同一张纹理。</summary>
        private const string RtDepthStencilFormat = "depth24plus-stencil8";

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

        /// <summary>离屏渲染目标的额外附件（多重采样颜色 / 深度 / 深度格式）；颜色纹理句柄在 Texture2D._jsHandle_texture。</summary>
        private readonly Dictionary<IRenderTarget, (int Msaa, int Depth, string DepthFormat)> _renderTargetExtras = new();

        /// <summary>DepthFormat → WebGPU 的 GPUTextureFormat；None 返回空串（不建深度附件）。</summary>
        private static string DepthFormatName(DepthFormat format)
        {
            return format switch
                {
                    DepthFormat.None => string.Empty,
                    DepthFormat.Depth24Stencil8 => RtDepthStencilFormat,
                    _ => RtDepthFormat,
                };
        }

        // ================================================================
        // 读像素
        // ================================================================

        public void ReadPixel(int x, int y, int viewportHeight, Span<byte> rgba)
        {
            throw new NotSupportedException("WebGPU 后端暂不支持读像素（步骤④）。");
        }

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

            int color = first._jsHandle_texture;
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
    }
}
