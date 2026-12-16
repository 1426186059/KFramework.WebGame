using System;

namespace KFramework.MonoGame
{
    public partial class Texture2D : Texture
    {
        /// <summary>
        /// 平台层：创建底层纹理并设置初始采样参数（照 MonoGame 的 PlatformConstruct）。
        /// <para>具体 WebGL 调用已迁到 <c>WebGl20Backend</c>（见 Graphics/Backend/WebGl20Backend.cs），
        /// 这里只做转发，使纹理的平台操作与渲染后端解耦。</para>
        /// </summary>
        private void PlatformConstruct(int width, int height, bool mipmap, SurfaceFormat format, SurfaceType type)
        {
            graphicsDevice.Backend.CreateTexture(this, width, height, mipmap, format, type);
        }

        /// <summary>把上传像素字节按区域并入 mip0 的 CPU 副本（满层则整体替换）。仅 level 0 保留副本；
        /// readable 为 false 时不保留任何副本；readable 为 true 时构造已禁止压缩格式，故此处无需处理压缩分支。</summary>
        private void StoreCpuData(int level, Rectangle rect, byte[] bytes)
        {
            if (!ImportSetting.Readable) return;
            if (level != 0) return;
            int fSize = Format.GetSize();
            int fullSize = width * height * fSize;

            // 整图上传（rect 覆盖全图）且字节数恰好等于整图：直接引用上传数组当 CPU 副本，零拷贝。
            // 典型场景：图片解码结果 byte[] 经 CreateTexture→SetData 进来，数据层直接复用那份数组，
            // 于是 JS→C# 那份数组就是 _cpuData，不再重复分配+复制。
            if (rect.X == 0 && rect.Y == 0 && rect.Width == width && rect.Height == height
                && bytes.Length == fullSize)
            {
                _cpuData = bytes;
                return;
            }

            // 子区域上传：并入已有副本的对应位置。
            if (_cpuData == null || _cpuData.Length != fullSize) _cpuData = new byte[fullSize];
            int rowBytes = rect.Width * fSize;
            int destPitch = width * fSize;
            for (int row = 0; row < rect.Height; row++)
            {
                int srcOff = row * rowBytes;
                int dstOff = ((rect.Y + row) * destPitch) + rect.X * fSize;
                Buffer.BlockCopy(bytes, srcOff, _cpuData, dstOff, rowBytes);
            }
        }
    }
}
