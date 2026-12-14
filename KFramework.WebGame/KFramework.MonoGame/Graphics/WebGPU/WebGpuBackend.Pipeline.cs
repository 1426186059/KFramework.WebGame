namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGpuBackend —— 管线缓存键（从主文件拆出，避免主文件继续膨胀）。
    /// </summary>
    internal sealed partial class WebGpuBackend
    {
        /// <summary>
        /// 管线缓存键：把原先拼接的 "|" 字符串替换为值类型。
        /// <para>
        /// 必须实现 <see cref="IEquatable{T}"/> 并手写 <see cref="GetHashCode"/>：
        /// 否则 Dictionary 会退到 <c>ValueType.Equals</c> 的逐字段反射，在 wasm AOT 下既慢又会被裁剪。
        /// 颜色格式是 string，所以只能逐字段比较，不能靠默认的位比较。
        /// </para>
        /// </summary>
        private readonly struct WebGPUPipelineKey : IEquatable<WebGPUPipelineKey>
        {
            // 2D 精灵与 3D 网格各有独立 shader module，管线描述把它们烘焙进去，故必须进键，否则会互相串用。
            internal readonly int _jsHandle_shaderModule;
            internal readonly string ColorFormat;
            internal readonly int SampleCount;
            internal readonly bool HasDepthAttachment;
            internal readonly bool BlendEnabled;
            internal readonly BlendMode SrcColorFactor;
            internal readonly BlendMode DstColorFactor;
            internal readonly BlendOp ColorOperation;
            internal readonly BlendMode SrcAlphaFactor;
            internal readonly BlendMode DstAlphaFactor;
            internal readonly BlendOp AlphaOperation;
            internal readonly bool DepthWrite;
            internal readonly CompareFunction DepthCompare;

            internal WebGPUPipelineKey(int _jsHandle_shaderModule, string colorFormat, int sampleCount, bool hasDepthAttachment,
                                       BlendState blend, DepthState depth)
            {
                this._jsHandle_shaderModule = _jsHandle_shaderModule;
                ColorFormat = colorFormat;
                SampleCount = sampleCount;
                HasDepthAttachment = hasDepthAttachment;
                BlendEnabled = blend.Enabled;
                SrcColorFactor = blend.SourceColorBlendFactor;
                DstColorFactor = blend.DestinationColorBlendFactor;
                ColorOperation = blend.ColorBlendOperation;
                SrcAlphaFactor = blend.SourceAlphaBlendFactor;
                DstAlphaFactor = blend.DestinationAlphaBlendFactor;
                AlphaOperation = blend.AlphaBlendOperation;
                DepthWrite = depth.DepthWrite;
                DepthCompare = depth.DepthCompare;
            }

            public bool Equals(WebGPUPipelineKey other)
                => _jsHandle_shaderModule == other._jsHandle_shaderModule
                && SampleCount == other.SampleCount
                && HasDepthAttachment == other.HasDepthAttachment
                && BlendEnabled == other.BlendEnabled
                && SrcColorFactor == other.SrcColorFactor
                && DstColorFactor == other.DstColorFactor
                && ColorOperation == other.ColorOperation
                && SrcAlphaFactor == other.SrcAlphaFactor
                && DstAlphaFactor == other.DstAlphaFactor
                && AlphaOperation == other.AlphaOperation
                && DepthWrite == other.DepthWrite
                && DepthCompare == other.DepthCompare
                && string.Equals(ColorFormat, other.ColorFormat, StringComparison.Ordinal);

            public override bool Equals(object? obj) => obj is WebGPUPipelineKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = ColorFormat is null ? 0 : StringComparer.Ordinal.GetHashCode(ColorFormat);
                    hash = hash * 397 ^ _jsHandle_shaderModule;
                    hash = hash * 397 ^ SampleCount;
                    hash = hash * 397 ^ (HasDepthAttachment ? 1 : 0);
                    hash = hash * 397 ^ (BlendEnabled ? 1 : 0);
                    hash = hash * 397 ^ (int)SrcColorFactor;
                    hash = hash * 397 ^ (int)DstColorFactor;
                    hash = hash * 397 ^ (int)ColorOperation;
                    hash = hash * 397 ^ (int)SrcAlphaFactor;
                    hash = hash * 397 ^ (int)DstAlphaFactor;
                    hash = hash * 397 ^ (int)AlphaOperation;
                    hash = hash * 397 ^ (DepthWrite ? 1 : 0);
                    hash = hash * 397 ^ (int)DepthCompare;
                    return hash;
                }
            }
        }
    }
}
