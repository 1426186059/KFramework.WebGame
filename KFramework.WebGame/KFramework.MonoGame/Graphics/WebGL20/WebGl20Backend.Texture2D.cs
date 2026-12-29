namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— 纹理资源（创建 / 数据上传 / 绑定 / 采样状态 / 格式映射）。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        public void SetSamplerState(SamplerState state)
        {
            // WebGL2 的采样参数写在纹理对象上（无独立 sampler 对象），没有"全局采样器状态"可设：
            // 纹理创建时（CreateTexture）已按逐贴图 Sampler 初始化，shader 绑定主/材质贴图时
            // （WebGLShaderProgramBase.BindTexture）会按 material.BatchParam.Sampler 覆盖。
        }

        internal static int ToGLFilter(TextureFilter filter)
        {
            return filter == TextureFilter.Point ? JSBind_WEBGL20.NEAREST : JSBind_WEBGL20.LINEAR;
        }

        internal static int ToGLAddressMode(TextureAddressMode mode)
        {
            return mode switch
            {
                TextureAddressMode.Wrap => JSBind_WEBGL20.REPEAT,
                TextureAddressMode.Mirror => JSBind_WEBGL20.MIRRORED_REPEAT,
                _ => JSBind_WEBGL20.CLAMP_TO_EDGE,
            };
        }

        /// <summary>
        /// 把采样器（过滤 + 寻址）下发到当前已绑定的纹理对象。创建纹理时与 shader 绑定纹理时共用同一套下发逻辑，
        /// 保证「普通贴图创建即有采样设置」，不依赖绘制时的惰性分支。
        /// </summary>
        internal static void ApplyTextureSampler(SamplerState sampler)
        {
            int minFilter = ToGLFilter(sampler.MinFilter);
            int magFilter = ToGLFilter(sampler.MagFilter);
            int wrap = ToGLAddressMode(sampler.WrapMode);
            JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_MIN_FILTER, minFilter);
            JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_MAG_FILTER, magFilter);
            JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_WRAP_S, wrap);
            JSBind_WEBGL20.TexParameteri(JSBind_WEBGL20.TEXTURE_2D, JSBind_WEBGL20.TEXTURE_WRAP_T, wrap);
        }

        public void BindTexture(Texture2D texture)
        {
            JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);
        }

        // ============ 纹理资源（原 Texture2D.Web.cs 的平台层） ============

        public void CreateTexture(Texture2D texture, int width, int height, bool mipmap, SurfaceFormat format, Texture2D.SurfaceType type)
        {
            texture._jsHandle_texture = JSBind_WEBGL20.CreateTexture();

            // 渲染目标（照 MonoGame 的 RenderTarget2D.PlatformConstruct）：内容由 GPU 绘制产生，
            // 这里只把存储分配出来（传 null 像素），否则 FBO 挂的是一张没有存储的不完整纹理。
            if (type == Texture2D.SurfaceType.RenderTarget)
            {
                if (format.IsCompressed())
                {
                    throw new ArgumentException("渲染目标不支持压缩格式。", nameof(format));
                }

                // 【关键】gl.createTexture 只分配纹理对象、不带任何采样参数，默认 MIN_FILTER 是
                // NEAREST_MIPMAP_LINEAR（无 mipmap 时纹理不完整、采样为黑）；所有纹理必须在创建时
                // 就写入采样参数，不能依赖绘制阶段惰性下发（3D / 实例化 / URP 路径的 SetSamplerState
                // 在 WebGL 后端是空实现，那些纹理永远走不到惰性分支）。
                // 绑定后下发，并把该采样器记为「已应用」初值：绘制时若全局采样器恰好相同就跳过重复设置。
                JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);
                SamplerState initialSampler = texture.ImportSetting.Sampler ?? SamplerState.Point;
                ApplyTextureSampler(initialSampler);
                texture._appliedSampler = initialSampler;

                JSBind_WEBGL20.TexImage2DStorage(
                    JSBind_WEBGL20.TEXTURE_2D,
                    0,
                    JSBind_WEBGL20.RGBA8,
                    width,
                    height,
                    JSBind_WEBGL20.RGBA,
                    JSBind_WEBGL20.UNSIGNED_BYTE);
            }
        }

        public void SetTextureData(Texture2D texture, int level, Span<byte> bytes)
        {
            int levelWidth = Math.Max(texture.Width >> level, 1);
            int levelHeight = Math.Max(texture.Height >> level, 1);

            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);
            JSBind_WEBGL20.PixelStorei(JSBind_WEBGL20.UNPACK_ALIGNMENT, texture.ImportSetting.UnpackAlignment);
            // UNPACK_PREMULTIPLY_ALPHA 是全局状态：每次上传都按全局开关显式写入，避免状态泄漏。
            bool premultiply = Game.Current?.EngineInitSetting.PremultiplyAlpha == true;
            JSBind_WEBGL20.PixelStorei(JSBind_WEBGL20.UNPACK_PREMULTIPLY_ALPHA, premultiply ? 1 : 0);

            if (texture.Format.IsCompressed())
            {
                JSBind_WEBGL20.CompressedTexImage2D(
                    JSBind_WEBGL20.TEXTURE_2D,
                    level,
                    SurfaceFormatGL.ToInternalFormat(texture.Format),
                    levelWidth,
                    levelHeight,
                    0,
                    bytes);
            }
            else
            {
                JSBind_WEBGL20.TexImage2D(
                    JSBind_WEBGL20.TEXTURE_2D,
                    level,
                    JSBind_WEBGL20.RGBA8,
                    levelWidth,
                    levelHeight,
                    0,
                    JSBind_WEBGL20.RGBA,
                    JSBind_WEBGL20.UNSIGNED_BYTE,
                    bytes);
            }
        }

        public void SetTextureData(Texture2D texture, int level, Rectangle rect, Span<byte> bytes)
        {
            int levelWidth = Math.Max(texture.Width >> level, 1);
            int levelHeight = Math.Max(texture.Height >> level, 1);

            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);
            JSBind_WEBGL20.PixelStorei(JSBind_WEBGL20.UNPACK_ALIGNMENT, texture.ImportSetting.UnpackAlignment);
            bool premultiply = Game.Current?.EngineInitSetting.PremultiplyAlpha == true;
            JSBind_WEBGL20.PixelStorei(JSBind_WEBGL20.UNPACK_PREMULTIPLY_ALPHA, premultiply ? 1 : 0);

            if (texture.Format.IsCompressed())
            {
                if (rect.X != 0 || rect.Y != 0 || rect.Width != levelWidth || rect.Height != levelHeight)
                    throw new InvalidOperationException("压缩纹理为不可变 GPU 数据，不支持 SetData 局部更新；如需更新请整张重建。");
                JSBind_WEBGL20.CompressedTexImage2D(JSBind_WEBGL20.TEXTURE_2D, level, SurfaceFormatGL.ToInternalFormat(texture.Format), levelWidth, levelHeight, 0, bytes);
            }
            else if (rect.X == 0 && rect.Y == 0 && rect.Width == levelWidth && rect.Height == levelHeight)
                JSBind_WEBGL20.TexImage2D(JSBind_WEBGL20.TEXTURE_2D, level, JSBind_WEBGL20.RGBA8, levelWidth, levelHeight, 0, JSBind_WEBGL20.RGBA, JSBind_WEBGL20.UNSIGNED_BYTE, bytes);
            else
                JSBind_WEBGL20.TexSubImage2D(JSBind_WEBGL20.TEXTURE_2D, level, rect.X, rect.Y, rect.Width, rect.Height, JSBind_WEBGL20.RGBA, JSBind_WEBGL20.UNSIGNED_BYTE, bytes);
        }

        public void DeleteTexture(Texture2D texture)
        {
            JSBind_WEBGL20.DeleteTexture(texture._jsHandle_texture);
        }
    }

    /// <summary>
    /// WebGL2 的 GL 内部格式常量（= compressedTexImage2D 的 internalFormat），以及
    /// <see cref="SurfaceFormat"/>（后端中立枚举）→ GL 内部格式的映射表。
    /// 仅 WebGL2 后端使用；压缩块/字节数等后端无关信息见共享层的 <see cref="SurfaceFormatInfo"/>。
    /// </summary>
    internal static class SurfaceFormatGL
    {
        public const int RGBA8 = 0x8058;
        public const int COMPRESSED_RGBA_S3TC_DXT1_EXT = 0x83F0;
        public const int COMPRESSED_RGBA_S3TC_DXT3_EXT = 0x83F1;
        public const int COMPRESSED_RGBA_S3TC_DXT5_EXT = 0x83F3;
        public const int COMPRESSED_RGBA_BPTC_UNORM_EXT = 0x8E8C;   // BC7，需 EXT_texture_compression_bptc
        public const int COMPRESSED_RGBA_ASTC_4X4_KHR = 0x93B0;
        public const int COMPRESSED_RGBA_ASTC_5X5_KHR = 0x93B1;
        public const int COMPRESSED_RGBA_ASTC_6X6_KHR = 0x93B2;
        public const int COMPRESSED_RGBA_ASTC_8X8_KHR = 0x93B3;
        public const int COMPRESSED_RGBA_ASTC_10X10_KHR = 0x93B4;
        public const int COMPRESSED_RGBA_ASTC_12X12_KHR = 0x93B5;
        public const int COMPRESSED_RGB8_ETC2 = 0x9274;
        public const int COMPRESSED_RGBA8_ETC2_EAC = 0x9278;
        public const int COMPRESSED_RGBA_PVRTC_2BPPV1_IMG = 0x8C03;
        public const int COMPRESSED_RGBA_PVRTC_4BPPV1_IMG = 0x8C02;

        /// <summary>
        /// <see cref="SurfaceFormat"/>（后端中立枚举）→ GL 内部格式常量。
        /// WebGL2 的 compressedTexImage2D 的 internalFormat 即取此值；未压缩（<see cref="SurfaceFormat.Color"/>）返回 RGBA8。
        /// </summary>
        public static int ToInternalFormat(SurfaceFormat format)
        {
            return format switch
            {
                SurfaceFormat.Color => RGBA8,
                SurfaceFormat.Dxt1 => COMPRESSED_RGBA_S3TC_DXT1_EXT,
                SurfaceFormat.Dxt3 => COMPRESSED_RGBA_S3TC_DXT3_EXT,
                SurfaceFormat.Dxt5 => COMPRESSED_RGBA_S3TC_DXT5_EXT,
                SurfaceFormat.Bc7 => COMPRESSED_RGBA_BPTC_UNORM_EXT,
                SurfaceFormat.Astc4X4 => COMPRESSED_RGBA_ASTC_4X4_KHR,
                SurfaceFormat.Astc5X5 => COMPRESSED_RGBA_ASTC_5X5_KHR,
                SurfaceFormat.Astc6X6 => COMPRESSED_RGBA_ASTC_6X6_KHR,
                SurfaceFormat.Astc8X8 => COMPRESSED_RGBA_ASTC_8X8_KHR,
                SurfaceFormat.Astc10X10 => COMPRESSED_RGBA_ASTC_10X10_KHR,
                SurfaceFormat.Astc12X12 => COMPRESSED_RGBA_ASTC_12X12_KHR,
                SurfaceFormat.Etc2Rgb8 => COMPRESSED_RGB8_ETC2,
                SurfaceFormat.Etc2Rgba8 => COMPRESSED_RGBA8_ETC2_EAC,
                SurfaceFormat.PvrtcRgba2Bpp => COMPRESSED_RGBA_PVRTC_2BPPV1_IMG,
                SurfaceFormat.PvrtcRgba4Bpp => COMPRESSED_RGBA_PVRTC_4BPPV1_IMG,
                _ => RGBA8,
            };
        }
    }
}
