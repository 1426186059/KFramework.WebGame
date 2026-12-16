using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>GraphicsDevice 的纹理槽与 Texture2D 创建部分。</summary>
    public sealed partial class GraphicsDevice
    {
        /// <summary>设备纹理槽（照 MonoGame 的 GraphicsDevice.Textures，本 2D 后端只用单元 0）。</summary>
        public TextureCollection Textures { get; } = new TextureCollection(1);

        /// <summary>设备采样器状态槽（照 MonoGame 的 GraphicsDevice.SamplerStates，本 2D 后端只用单元 0）。</summary>
        public SamplerStateCollection SamplerStates { get; } = new SamplerStateCollection(1);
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
    }
}
