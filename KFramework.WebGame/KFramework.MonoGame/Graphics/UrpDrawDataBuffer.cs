using System.Runtime.CompilerServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// <see cref="AlignmentBuffer{T}"/> 在逐物体常量上的具体化：步长由 WebGL 运行时查询的
    /// <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 向上取整得到（见 <see cref="IGraphicsBackend.GetUrpDrawDataStride"/>）。
    /// </summary>
    public sealed class UrpDrawDataBuffer : AlignmentBuffer<UrpDrawData>
    {
        public UrpDrawDataBuffer(
            int stride, 
            int initialCapacity = GraphicsDevice.MaxBatchSize)
            : base(stride, initialCapacity)
        {
            if (Unsafe.SizeOf<UrpDrawData>() != UrpDrawData.SizeInBytes)
            {
                throw new InvalidOperationException(
                    $"UrpDrawData 实际大小 {Unsafe.SizeOf<UrpDrawData>()} 与声明的 {UrpDrawData.SizeInBytes} 不一致，std140 布局会错位。");
            }
        }
    }
}
