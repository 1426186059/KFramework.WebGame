using System;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 2D 纹理（对应底层的一张 WebGL 纹理）。图集里的某个子图通过「单张整页纹理 + source rect」的方式绘制
    /// （照官方 MonoGame），同一张图集页能被 SpriteBatch 合并进同一个 draw call。
    /// 本类为 partial：公开 API 对齐 MonoGame 的 Texture2D，WebGL2 平台实现见 Texture2D.Web.cs。
    /// </summary>
    public partial class Texture2D : Texture
    {
        /// <summary>表面类型（照 MonoGame 的 Texture2D.SurfaceType）。</summary>
        internal protected enum SurfaceType
        {
            Texture,
            RenderTarget,
            SwapChainRenderTarget,
        }

        /// <summary>底层纹理句柄（与 WebGPU 一致的整数 id；WebGL 侧由 render_webgl20.ts 维护 id → WebGLTexture 的映射，
        /// 存放在 .Web.cs 的 PlatformConstruct 中创建）。</summary>
        internal int _jsHandle_texture = default;

        /// <summary>是否负责释放底层纹理。</summary>
        internal readonly bool OwnsHandle;

        /// <summary>是否为 GPU 压缩纹理（ASTC/BC7/DXT 等）；压缩纹理为不可变数据，不支持 SetData 局部更新。</summary>
        internal readonly bool IsCompressed;

        internal int width;
        internal int height;
        internal int ArraySize;

        /// <summary>本纹理上次应用的采样器（WebGL2 采样参数写在纹理对象上）。用于 BindTexture 时惰性去重，
        /// 避免每次换纹理都重发 texParameteri（每纹理至多下发一次）。</summary>
        internal SamplerState? _appliedSampler;

        /// <summary>CPU 侧像素副本（等价于 Unity 的 Read/Write Enabled）：SetData 上传后保留 mip0 的一份字节，
        /// 使 GetData 无需昂贵的 GPU 读回（readPixels）即可同步拿回像素；与平台无关，WebGL / WebGPU 通用。</summary>
        private byte[]? _cpuData;

        /// <summary>本纹理的逐贴图导入/采样设置（filter / wrap / mipmap / 颜色空间 / 可读写）。默认 <see cref="TextureImportSetting.Default"/>。</summary>
        public TextureImportSetting ImportSetting { get; private set; } = TextureImportSetting.Default;

        internal float TexelWidth { get; private set; }
        internal float TexelHeight { get; private set; }

        /// <summary>底层 WebGL 纹理尺寸（整图时等于 Width/Height，保留以兼容 SpriteBatch 的 UV 计算）。</summary>
        public int TextureWidth => width;
        public int TextureHeight => height;

        /// <summary>纹理像素尺寸对应的矩形（整图时为 0,0,Width,Height，照 MonoGame）。</summary>
        public Rectangle Bounds => new Rectangle(0, 0, width, height);

        /// <summary>
        /// 创建未初始化的 <see cref="Texture2D"/>（数据须随后通过 <see cref="SetData{T}(T[])"/> 上传）。
        /// 像素格式、mipmap、过滤/寻址、可读写、颜色空间全部由 <paramref name="importSetting"/> 决定
        /// （默认 <see cref="TextureImportSetting.Default"/> = RGBA8 / 无 mipmap / Point / Clamp / 不可读写 / 伽马）。
        /// 如需 GetData 请传 <see cref="TextureImportSetting.ReadableTexture"/>。
        /// </summary>
        public Texture2D(GraphicsDevice graphicsDevice, int width, int height, TextureImportSetting importSetting = null)
            : this(graphicsDevice, width, height, SurfaceType.Texture, importSetting) { }

        /// <summary>真正的构造入口（照 MonoGame 的 protected 构造），负责校验、赋值并交由平台层 PlatformConstruct 创建 GL 纹理。</summary>
        protected Texture2D(
            GraphicsDevice graphicsDevice, 
            int width, 
            int height,
            SurfaceType type, 
            TextureImportSetting importSetting = null)
        {
            if (graphicsDevice == null) throw new ArgumentNullException(nameof(graphicsDevice), "graphicsDevice 不能为空。");
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "纹理宽度必须大于零。");
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "纹理高度必须大于零。");

            ImportSetting = importSetting ?? TextureImportSetting.Default;
            this.graphicsDevice = graphicsDevice;
            this.width = width;
            this.height = height;
            this.TexelWidth = 1f / (float)width;
            this.TexelHeight = 1f / (float)height;

            Format = ImportSetting.Format;
            LevelCount = ImportSetting.Mipmap ? CalculateMipLevels(width, height) : 1;
            ArraySize = 1; // 当前后端不支持纹理数组，恒为 1。
            IsCompressed = Format.IsCompressed();
            OwnsHandle = true;
            // 可读写唯一来源是 ImportSetting.Readable；压缩纹理不支持（与 Unity 一致），保留像素副本没有意义。
            if (ImportSetting.Readable && IsCompressed)
                throw new NotSupportedException("压缩纹理不支持 CPU 可读写（Readable），与 Unity 一致；如需 GetData 请使用非压缩格式（如 SurfaceFormat.Color）。");

            // Swap chain 渲染目标的纹理由外部赋值，这里跳过 GL 创建。
            if (type == SurfaceType.SwapChainRenderTarget) return;

            PlatformConstruct(width, height, ImportSetting.Mipmap, Format, type);
        }

        /// <summary>纹理像素宽度（照 MonoGame）。</summary>
        public int Width => width;

        /// <summary>纹理像素高度（照 MonoGame）。</summary>
        public int Height => height;

        /// <summary>是否可读写（等价于 Unity 的 Read/Write Enabled）。为 true 时 SetData 才在 CPU 侧保留像素副本以支持 GetData。</summary>
        public bool IsReadable => ImportSetting.Readable;


        // 泛型 SetData<T> / GetData<T> 及其平台实现见 Texture2D.数据.cs。

        /// <summary>
        /// 通用取像素（异步）：当纹理本身不可读（压缩格式，或未开启 <c>readable</c>）时，用「渲染目标中转」绕开限制——
        /// 把本纹理 Blit 到一张可读的临时 RenderTarget，再 ReadPixels 读回。等价于 Unity 的
        /// Graphics.Blit + RenderTexture.ReadPixels。返回的 RenderTarget2D 已开启 readable，可直接调用 GetData。
        /// <para>开销：一次离屏绘制 + 一次 GPU→CPU 拷贝（readPixels），比直接 GetData 昂贵，仅必要时使用。
        /// WebGPU 的读回是异步的（copyTextureToBuffer + mapAsync），故本方法返回 Task，调用方需 await。</para>
        /// </summary>
        public async Task<Texture2D> GetPixelsViaRenderTargetAsync(GraphicsDevice device, Rectangle? sourceRect = null)
        {
            if (device == null) throw new ArgumentNullException(nameof(device));
            Rectangle rect = sourceRect ?? Bounds;
            if (rect.X < 0 || rect.Y < 0 || rect.X + rect.Width > width || rect.Y + rect.Height > height)
                throw new ArgumentOutOfRangeException(nameof(sourceRect), "区域超出纹理范围。");

            // 中转 RT：非压缩 RGBA8（RenderTarget2D 固定此格式）、不开 MSAA（MSAA 需先 resolve 才能读）、可读。
            var rt = new RenderTarget2D(device, rect.Width, rect.Height,
                                        TextureImportSetting.ReadableTexture, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);

            var prev = device.GetRenderTargets();
            try
            {
                device.SetRenderTarget(rt);
                device.Clear(Color.Transparent);
                // 复用全局那把批（同程序集虽仍可 new，但没必要再摊一份顶点池 + 顶点数组的垃圾）；
                // 走到这里必然是帧外的 await 读回路径，不会与正在进行的 Begin / End 撞车。
                // Game 尚未建立时（纯设备级调用）兜底自建一把。
                var batch = Game.SpriteBatch;
                batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, WorldToCameraMatrix: Matrix4x4.Identity);
                batch.Draw(this, new Rectangle(0, 0, rect.Width, rect.Height), rect, Color.White);
                batch.End();

                // 【读回必须发生在同一次绑定内】中转 rt 是 DiscardContents：按 MonoGame 语义，
                // 一旦切走再重绑，GraphicsDevice.ApplyRenderTargets 会自动 Clear 一次 ——
                // Blit 的内容当场被擦掉，读回来就是一片透明（例子 4 报"像素偏差拉满"的根因）。
                // SetRenderTargets 对"重复绑到同一个目标"是提前返回的（不重绑、不触发清屏），
                // 故保持绑定直接读是安全的：ReadPixels 内部的 SetRenderTarget(this) 不会再清屏。
                int bpp = SurfaceFormat.Color.GetSize();
                byte[] pixels = new byte[rect.Width * rect.Height * bpp];
                await rt.ReadPixels(new Rectangle(0, 0, rect.Width, rect.Height), pixels).ConfigureAwait(false);
                rt._cpuData = pixels;   // 使返回的 RT 可直接 GetData
            }
            finally
            {
                device.SetRenderTargets(prev);
            }
            return rt;
        }


        /// <summary>上传 RGBA8 像素数据到整张纹理。</summary>
        public void SetData(byte[] rgba)
        {
            SetData(rgba, 0, 0, width, height);
        }

        /// <summary>更新纹理的局部区域（用于动态字形图集等）。</summary>
        public void SetData(byte[] rgba, int x, int y, int w, int h)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            // 压缩纹理：rgba 已是整块字节流，elementCount 必须等于缓冲实际长度；
            // 不能套用 w*h*Format.GetSize()（后者对压缩格式返回块字节 16，会算出远大于缓冲的
            // elementCount，触发 Texture2D.ValidateParams 的“data 数组太小”）。
            int elementCount = Format.IsCompressed() ? rgba.Length : w * h * Format.GetSize();
            SetData(0, new Rectangle(x, y, w, h), rgba, 0, elementCount);
        }


        /// <summary>计算给定宽高下的 mip 层级数（照 MonoGame 的 Texture2D.CalculateMipLevels）。</summary>
        internal static int CalculateMipLevels(int width, int height)
        {
            int levels = 1;
            while ((width | height) >> levels != 0) levels++;
            return levels;
        }

        protected override void Dispose(bool disposing)
        {
            if(IsDisposed) return;
            IsDisposed = true;

            if (OwnsHandle && graphicsDevice != null)
            {
                graphicsDevice.Backend.DeleteTexture(this);
            }
        }
    }
}
