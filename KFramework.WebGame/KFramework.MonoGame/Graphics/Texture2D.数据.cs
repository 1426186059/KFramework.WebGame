using System;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    // Texture2D 的数据读写部分：所有泛型 SetData<T> / GetData<T> 及其平台实现集中于此。
    // 保留泛型是因为像素不一定占 1 字节（如单通道/短整型格式，受 UnpackAlignment 影响），
    // Marshal.SizeOf<T>() 决定元素字节数，不能简单按 byte 处理。
    public partial class Texture2D
    {
        /// <summary>把数据复制到指定 mip 层级、数组切片与区域（照 MonoGame）。</summary>
        public void SetData<T>(int level, int arraySlice, Rectangle? rect, T[] data, int startIndex, int elementCount) where T : struct
        {
            Rectangle checkedRect;
            ValidateParams(level, arraySlice, rect, data, startIndex, elementCount, out checkedRect);
            PlatformSetData(level, arraySlice, checkedRect, data, startIndex, elementCount);
        }

        /// <summary>把数据复制到指定 mip 层级与区域（照 MonoGame）。</summary>
        public void SetData<T>(int level, Rectangle? rect, T[] data, int startIndex, int elementCount) where T : struct
        {
            Rectangle checkedRect;
            ValidateParams(level, 0, rect, data, startIndex, elementCount, out checkedRect);
            if (rect.HasValue)
                PlatformSetData(level, 0, checkedRect, data, startIndex, elementCount);
            else
                PlatformSetData(level, data, startIndex, elementCount);
        }

        /// <summary>把整层数据复制到纹理（照 MonoGame）。</summary>
        public void SetData<T>(T[] data, int startIndex, int elementCount) where T : struct
        {
            Rectangle checkedRect;
            ValidateParams(0, 0, null, data, startIndex, elementCount, out checkedRect);
            PlatformSetData(0, data, startIndex, elementCount);
        }

        /// <summary>把整层数据复制到纹理（照 MonoGame）。</summary>
        public void SetData<T>(T[] data) where T : struct
        {
            Rectangle checkedRect;
            ValidateParams(0, 0, null, data, 0, data.Length, out checkedRect);
            PlatformSetData(0, data, 0, data.Length);
        }

        /// <summary>把纹理数据读入数组（照 MonoGame）。本框架在 SetData 上传时保留一份 CPU 副本（等价于 Unity 的 Read/Write Enabled），
        /// GetData 据此同步读回，与后端无关（WebGL / WebGPU 通用），无需昂贵的 GPU readPixels 读回；
        /// 若从未通过 SetData 上传过数据则无副本，调用会抛 InvalidOperationException。</summary>
        public void GetData<T>(int level, int arraySlice, Rectangle? rect, T[] data, int startIndex, int elementCount) where T : struct
        {
            Rectangle checkedRect;
            ValidateParams(level, arraySlice, rect, data, startIndex, elementCount, out checkedRect);
            PlatformGetData(level, arraySlice, checkedRect, data, startIndex, elementCount);
        }

        /// <summary>把纹理数据读入数组（照 MonoGame）。</summary>
        public void GetData<T>(int level, Rectangle? rect, T[] data, int startIndex, int elementCount) where T : struct
        {
            GetData(level, 0, rect, data, startIndex, elementCount);
        }

        /// <summary>把纹理数据读入数组（照 MonoGame）。</summary>
        public void GetData<T>(T[] data, int startIndex, int elementCount) where T : struct
        {
            GetData(0, null, data, startIndex, elementCount);
        }

        /// <summary>把纹理数据读入数组（照 MonoGame）。</summary>
        public void GetData<T>(T[] data) where T : struct
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            GetData(0, null, data, 0, data.Length);
        }

        /// <summary>平台层：整层上传。像素以 Span 零拷贝交给后端；仅 readable 时保留 CPU 副本
        /// （byte[] 整段直接引用原数组，不复制）。</summary>
        private void PlatformSetData<T>(int level, T[] data, int startIndex, int elementCount) where T : struct
        {
            Span<byte> bytes = MemoryMarshal.AsBytes(new Span<T>(data, startIndex, elementCount));
            if (ImportSetting.Readable)
            {
                byte[] cpu = (data is byte[] raw && startIndex == 0 && elementCount == raw.Length)
                    ? raw : bytes.ToArray();
                StoreCpuData(level, new Rectangle(0, 0, width, height), cpu);
            }
            graphicsDevice.Backend.SetTextureData(this, level, bytes);
        }

        /// <summary>平台层：区域上传。整层区域走 TexImage2D，子区域走 TexSubImage2D；压缩纹理仅支持整块上传。
        /// 像素以 Span 零拷贝交给后端；仅 readable 时并入 CPU 副本。</summary>
        private void PlatformSetData<T>(int level, int arraySlice, Rectangle rect, T[] data, int startIndex, int elementCount) where T : struct
        {
            Span<byte> bytes = MemoryMarshal.AsBytes(new Span<T>(data, startIndex, elementCount));
            if (ImportSetting.Readable)
            {
                byte[] cpu = (data is byte[] raw && startIndex == 0 && elementCount == raw.Length)
                    ? raw : bytes.ToArray();
                StoreCpuData(level, rect, cpu);
            }
            graphicsDevice.Backend.SetTextureData(this, level, rect, bytes);
        }

        /// <summary>
        /// 平台层：从 CPU 副本读回像素（照 MonoGame 的 PlatformGetData）。
        /// 显存对 CPU 不可直接访问，本框架改为在 SetData 上传时保留一份 CPU 副本，因此 GetData 同步、与后端无关。
        /// 仅支持 mip0；压缩纹理不支持 CPU 可读写（创建时即禁止），故不会命中压缩路径。
        /// </summary>
        private void PlatformGetData<T>(int level, int arraySlice, Rectangle rect, T[] data, int startIndex, int elementCount) where T : struct
        {
            if (!ImportSetting.Readable)
                throw new InvalidOperationException(
                    "此纹理未开启可读写（创建时未指定可读的 TextureImportSetting），GetData 不可用；请创建时传入 Readable 设置以在 CPU 侧保留像素副本。");
            if (_cpuData == null)
                throw new InvalidOperationException(
                    "此纹理尚未通过 SetData 上传过数据，CPU 侧无像素副本，GetData 不可用；如需读回请先通过 SetData 上传。");
            if (level != 0)
                throw new NotSupportedException("当前 GetData 仅支持读取 CPU 副本的 mip0，更高层级未保留副本。");

            int fSize = Format.GetSize();
            int tSize = Marshal.SizeOf<T>();

            byte[] tmp = new byte[elementCount * tSize];
            int rowBytes = rect.Width * fSize;
            int srcPitch = width * fSize;
            for (int row = 0; row < rect.Height; row++)
            {
                int srcOff = ((rect.Y + row) * srcPitch) + rect.X * fSize;
                int dstOff = row * rowBytes;
                Buffer.BlockCopy(_cpuData, srcOff, tmp, dstOff, rowBytes);
            }
            Buffer.BlockCopy(tmp, 0, data, startIndex * tSize, elementCount * tSize);
        }

        private void ValidateParams<T>(int level, int arraySlice, Rectangle? rect, T[] data,
            int startIndex, int elementCount, out Rectangle checkedRect) where T : struct
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (startIndex < 0 || startIndex >= data.Length)
                throw new ArgumentException("startIndex 必须 >= 0 且小于 data.Length。", nameof(startIndex));
            if (data.Length < startIndex + elementCount)
                throw new ArgumentException("data 数组太小。", nameof(data));
            CommonValidations<T>(level, arraySlice, rect, elementCount, out checkedRect);
        }

        private void CommonValidations<T>(int level, int arraySlice, Rectangle? rect,
             int elementCount, out Rectangle checkedRect) where T : struct
        {
            if (level < 0 || level >= LevelCount) throw new ArgumentException("level 必须小于纹理的 mip 层级数。", nameof(level));
            if (arraySlice < 0 || arraySlice >= ArraySize) throw new ArgumentException("arraySlice 必须 >= 0 且小于 ArraySize。", nameof(arraySlice));

            var textureBounds = new Rectangle(0, 0, Math.Max(width >> level, 1), Math.Max(height >> level, 1));
            checkedRect = rect ?? textureBounds;
            if (!textureBounds.Contains(checkedRect) || checkedRect.Width <= 0 || checkedRect.Height <= 0)
                throw new ArgumentException("Rectangle 必须在纹理范围内。", nameof(rect));

            int tSize = Marshal.SizeOf<T>();
            int fSize = Format.GetSize();
            if (tSize > fSize || fSize % tSize != 0)
                throw new ArgumentException("类型 T 的大小与该纹理格式不兼容。", nameof(T));

            int dataByteSize = Format.IsCompressed()
                ? SurfaceFormatInfo.GetExpectedCompressedBytes(Format, checkedRect.Width, checkedRect.Height)
                : checkedRect.Width * checkedRect.Height * fSize;

            if (dataByteSize <= 0)
                throw new InvalidOperationException("无法计算该纹理格式的预期字节数。");
            if (elementCount * tSize != dataByteSize)
                throw new ArgumentException(
                    $"elementCount 大小不正确：elementCount * sizeof(T) = {elementCount * tSize}，但数据应为 {dataByteSize} 字节。",
                    nameof(elementCount));
        }

    }
}
