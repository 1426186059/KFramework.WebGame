namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 后端 —— 纹理资源（创建 / 上传 / 删除 / 绑定 / 格式映射）。
    /// </summary>
    internal sealed partial class WebGpuBackend
    {
        // 纹理句柄直接存在 Texture2D._jsHandle_texture 上；这里仅保留句柄集合供设备统一释放。
        private readonly HashSet<int> _textureHandles = new();

        private Texture2D? _boundTexture;

        /// <summary>材质 uMask 纹理（uParams.w 开启时采样）；未设置时 2D 绘制回落到主贴图。</summary>
        private Texture2D? _boundMaskTexture;

        // —— 供默认精灵程序回放批次时读取 / 记账的状态 ——
        // WebGL 侧这些缓冲与 uniform 由 shader 程序自己持有；WebGPU 的缓冲、管线缓存与 uniform 槽由后端统一管理
        // （3D 网格路径共享同一块顶点缓冲与 bump），故以 internal 暴露给默认程序，而非复制一份状态。
        internal Texture2D? BoundTexture => _boundTexture;
        internal Texture2D? BoundMaskTexture => _boundMaskTexture;
        internal void BindMaskTexture(Texture2D? texture)
        {
            _boundMaskTexture = texture;
        }


        /// <summary>
        /// 逐贴图解析采样器：ImportSetting.Sampler 优先，为空回退到 SpriteBatch.Begin 的全局采样器。
        /// 与 WebGL 侧 <c>ApplyMainTexture</c> 的 <c>texture.ImportSetting.ResolveSampler(...)</c> 语义一致；
        /// WebGPU 的采样器是独立对象，去重由 <see cref="GetOrCreateSampler"/> 的缓存完成，无需写回纹理状态。
        /// </summary>
        internal SamplerState ResolveSampler(Texture2D texture)
        {
            return texture.ImportSetting.ResolveSampler(_sampler);
        }

        public void BindTexture(Texture2D texture)
        {
            _boundTexture = texture;
        }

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
            texture._jsHandle_texture = _jsHandle_texture;
            _textureHandles.Add(_jsHandle_texture);
        }

        /// <summary>整张上传（origin 为 0,0）。</summary>
        public void SetTextureData(Texture2D texture, int level, Span<byte> bytes)
        {
            JSBind_WebGPU.UploadTexture(texture._jsHandle_texture, bytes,
                    0, 0, texture.Width, texture.Height, SurfaceFormatToWebGpu(texture.Format));
        }

        /// <summary>
        /// 区域上传。WebGPU 的 queue.writeTexture 原生支持写入原点，故子区域直接走 origin 即可
        /// —— SpriteFont 的字形图集正是靠它逐块填充的，这里是 2D 文本渲染的必经路径。
        /// </summary>
        public void SetTextureData(Texture2D texture, int level, Rectangle rect, Span<byte> bytes)
        {
            JSBind_WebGPU.UploadTexture(texture._jsHandle_texture, bytes,
                    rect.X, rect.Y, rect.Width, rect.Height, SurfaceFormatToWebGpu(texture.Format));
        }

        public void DeleteTexture(Texture2D texture)
        {
            int _jsHandle_texture = texture._jsHandle_texture;
            if (_jsHandle_texture == 0) return;
            InvalidateBindGroups(key => key.Texture == _jsHandle_texture || key.MaskTexture == _jsHandle_texture);
            JSBind_WebGPU.DestroyTexture(_jsHandle_texture);
            _textureHandles.Remove(_jsHandle_texture);
            texture._jsHandle_texture = 0;
        }
    }
}
