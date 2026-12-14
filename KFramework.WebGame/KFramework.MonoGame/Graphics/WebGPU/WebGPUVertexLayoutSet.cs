namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 顶点布局集中定义处：所有传给 <c>vertex.buffers</c> 的布局只在这里声明，按顶点语义命名。
    /// <para>
    /// 2D 精灵与 3D 网格共用 <see cref="VertexPositionColorTexture"/>，因此共用
    /// <see cref="PositionColorTexture"/> 一份布局；新布局也一律加在本类，不再散落到着色器程序里。
    /// </para>
    /// <para>
    /// 格式名必须用 WebGPU 的 <c>GPUVertexFormat</c> 枚举值：颜色是 4 个【无符号归一化字节】，
    /// 对应 <c>unorm8x4</c>（不是 wgpu / Dawn 里的 <c>uchar4norm</c>，那个名字在浏览器会直接报
    /// "not a valid enum value of type GPUVertexFormat"）。
    /// </para>
    /// </summary>
    internal static class WebGPUVertexLayoutSet
    {
        /// <summary>
        /// <see cref="VertexPositionColorTexture"/> 的布局：步长 28 字节，
        /// 0 位置（float32x4）/ 16 颜色（unorm8x4）/ 20 UV（float32x2）。
        /// </summary>
        internal static readonly WebGpuVertexBufferLayout[] PositionColorTexture =
        {
            new WebGpuVertexBufferLayout
            {
                ArrayStride = VertexPositionColorTexture.SizeInBytes,
                StepMode = "vertex",
                Attributes = new[]
                {
                    new WebGpuVertexAttribute { ShaderLocation = 0, Offset = 0, Format = "float32x4" },
                    new WebGpuVertexAttribute { ShaderLocation = 1, Offset = 16, Format = "unorm8x4" },
                    new WebGpuVertexAttribute { ShaderLocation = 2, Offset = 20, Format = "float32x2" },
                },
            },
        };
    }
}
