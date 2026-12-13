using System;

namespace KFramework.MonoGame
{
    //离屏渲染目标（RenderTarget2D）是一个特殊的纹理，允许 GPU 渲染到它上面，而不是直接渲染到屏幕。
    public sealed class RenderTarget2D : Texture2D, IRenderTarget
    {
        /// <summary>该渲染目标附带的深度 / 模板格式。</summary>
        public DepthFormat DepthStencilFormat { get; }

        /// <summary>每像素采样数；>0 表示多重采样（由 GraphicsDevice 用 renderbufferStorageMultisample + blitFramebuffer 实现）。</summary>
        public int MultiSampleCount { get; }

        /// <summary>内容保留策略（照 MonoGame）。</summary>
        public RenderTargetUsage RenderTargetUsage { get; }

        int IRenderTarget._jsHandle_texture => _jsHandle_texture;

        int IRenderTarget._jsHandle_colorRenderbuffer { get; set; }

        int IRenderTarget._jsHandle_multiSampleFramebuffer { get; set; }

        int IRenderTarget._jsHandle_resolveFramebuffer { get; set; }

        int IRenderTarget._jsHandle_depthBuffer { get; set; }

        int IRenderTarget._jsHandle_stencilBuffer { get; set; }

        /// <summary>创建一个默认 RGBA8、无深度缓冲、DiscardContents 的渲染目标。</summary>
        public RenderTarget2D(GraphicsDevice graphicsDevice, int width, int height)
            : this(graphicsDevice, 
                  width, 
                  height, 
                  TextureImportSetting.Default, 
                  DepthFormat.None,
                   0, 
                  RenderTargetUsage.DiscardContents) 
        {
        }

        public RenderTarget2D(GraphicsDevice graphicsDevice, int width, int height, TextureImportSetting setting, int MSAASampleCount)
         : this(graphicsDevice,
               width,
               height,
               setting,
               DepthFormat.None,
               MSAASampleCount,
               RenderTargetUsage.DiscardContents)
        {
        }

        public RenderTarget2D(
            GraphicsDevice graphicsDevice, 
            int width, 
            int height,
            TextureImportSetting importSetting, 
            DepthFormat preferredDepthFormat,
            int preferredMultiSampleCount, 
            RenderTargetUsage usage)
                : base(graphicsDevice, 
                      width, 
                      height, 
                      SurfaceType.RenderTarget,
                      importSetting)
        {
            DepthStencilFormat = preferredDepthFormat;
            MultiSampleCount = preferredMultiSampleCount;
            RenderTargetUsage = usage;
            graphicsDevice.PlatformCreateRenderTarget(this, width, height, preferredDepthFormat);
            _sortingKey = graphicsDevice.NextSortingKey();
        }
        
        public async Task ReadPixels(Rectangle rect, byte[] pixels)
        {
            if (pixels == null) throw new ArgumentNullException(nameof(pixels));
            int bpp = Format.GetSize();
            int need = rect.Width * rect.Height * bpp;
            if (pixels.Length < need)
            {
                throw new ArgumentException($"pixels 数组太小：需 {need} 字节。", nameof(pixels));
            }

            // 像素读回统一按「顶左原点、行从上到下」交给调用方。
            // WebGL 离屏已用 Y 向上投影，把图案顶端放在 FBO 的 y=0（v=0），
            // 因此 glReadPixels 从 y=rect.Y 开始读到的第一行就是顶行；再翻一次反而会上下颠倒。
            // WebGPU / Canvas2D 的读回本来就是顶左原点。
            byte[] raw = new byte[need];
            var prev = graphicsDevice.GetRenderTargets();
            try
            {
                graphicsDevice.SetRenderTarget(this);
                await graphicsDevice.Backend.ReadPixels(rect.X, rect.Y, rect.Width, rect.Height, raw)
                    .ConfigureAwait(false);
            }
            finally
            {
                graphicsDevice.SetRenderTargets(prev);
            }

            raw.CopyTo(pixels);
        }

        protected override void Dispose(bool disposing)
        {
            if (IsDisposed) return;
            IsDisposed = true;

            if (graphicsDevice != null)
            {
                graphicsDevice.PlatformDeleteRenderTarget(this);
            }
        }

    }
}
