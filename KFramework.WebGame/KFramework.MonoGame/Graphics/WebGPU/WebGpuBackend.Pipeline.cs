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

            /// <summary>深度附件格式（depth24plus / depth24plus-stencil8）也进键：二者管线不可混用。</summary>
            internal readonly string DepthStencilFormat;
            internal readonly bool StencilEnabled;
            internal readonly byte StencilReadMask;
            internal readonly byte StencilWriteMask;
            internal readonly CompareFunction StencilCompareFront;
            internal readonly StencilOp StencilPassFront;
            internal readonly StencilOp StencilFailFront;
            internal readonly StencilOp StencilZFailFront;
            internal readonly CompareFunction StencilCompareBack;
            internal readonly StencilOp StencilPassBack;
            internal readonly StencilOp StencilFailBack;
            internal readonly StencilOp StencilZFailBack;

            internal readonly bool BlendEnabled;
            internal readonly BlendMode SrcColorFactor;
            internal readonly BlendMode DstColorFactor;
            internal readonly BlendOp ColorOperation;
            internal readonly BlendMode SrcAlphaFactor;
            internal readonly BlendMode DstAlphaFactor;
            internal readonly BlendOp AlphaOperation;
            internal readonly CullMode RasterizerCullMode;
            internal readonly bool DepthWrite;
            internal readonly CompareFunction DepthCompare;

            internal WebGPUPipelineKey(int _jsHandle_shaderModule, string colorFormat, int sampleCount, bool hasDepthAttachment,
                                       string depthStencilFormat, StencilState stencil, BlendState blend,
                                       RasterizerState rasterizer, DepthState depth)
            {
                this._jsHandle_shaderModule = _jsHandle_shaderModule;
                ColorFormat = colorFormat;
                SampleCount = sampleCount;
                HasDepthAttachment = hasDepthAttachment;
                DepthStencilFormat = depthStencilFormat;
                StencilEnabled = stencil.Enabled;
                StencilReadMask = stencil.ReadMask;
                StencilWriteMask = stencil.WriteMask;
                StencilCompareFront = stencil.CompareFunctionFront;
                StencilPassFront = stencil.PassOperationFront;
                StencilFailFront = stencil.FailOperationFront;
                StencilZFailFront = stencil.ZFailOperationFront;
                StencilCompareBack = stencil.CompareFunctionBack;
                StencilPassBack = stencil.PassOperationBack;
                StencilFailBack = stencil.FailOperationBack;
                StencilZFailBack = stencil.ZFailOperationBack;
                BlendEnabled = blend.Enabled;
                SrcColorFactor = blend.SourceColorBlendFactor;
                DstColorFactor = blend.DestinationColorBlendFactor;
                ColorOperation = blend.ColorBlendOperation;
                SrcAlphaFactor = blend.SourceAlphaBlendFactor;
                DstAlphaFactor = blend.DestinationAlphaBlendFactor;
                AlphaOperation = blend.AlphaBlendOperation;
                RasterizerCullMode = rasterizer.CullMode;
                DepthWrite = depth.DepthWrite;
                DepthCompare = depth.DepthCompare;
            }

            public bool Equals(WebGPUPipelineKey other)
            {
                return _jsHandle_shaderModule == other._jsHandle_shaderModule
                    && SampleCount == other.SampleCount
                    && HasDepthAttachment == other.HasDepthAttachment
                    && string.Equals(DepthStencilFormat, other.DepthStencilFormat, StringComparison.Ordinal)
                    && StencilEnabled == other.StencilEnabled
                    && StencilReadMask == other.StencilReadMask
                    && StencilWriteMask == other.StencilWriteMask
                    && StencilCompareFront == other.StencilCompareFront
                    && StencilPassFront == other.StencilPassFront
                    && StencilFailFront == other.StencilFailFront
                    && StencilZFailFront == other.StencilZFailFront
                    && StencilCompareBack == other.StencilCompareBack
                    && StencilPassBack == other.StencilPassBack
                    && StencilFailBack == other.StencilFailBack
                    && StencilZFailBack == other.StencilZFailBack
                    && BlendEnabled == other.BlendEnabled
                    && SrcColorFactor == other.SrcColorFactor
                    && DstColorFactor == other.DstColorFactor
                    && ColorOperation == other.ColorOperation
                    && SrcAlphaFactor == other.SrcAlphaFactor
                    && DstAlphaFactor == other.DstAlphaFactor
                    && AlphaOperation == other.AlphaOperation
                    && RasterizerCullMode == other.RasterizerCullMode
                    && DepthWrite == other.DepthWrite
                    && DepthCompare == other.DepthCompare
                    && string.Equals(ColorFormat, other.ColorFormat, StringComparison.Ordinal);
            }

            public override bool Equals(object? obj)
            {
                return obj is WebGPUPipelineKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = ColorFormat is null ? 0 : StringComparer.Ordinal.GetHashCode(ColorFormat);
                    hash = hash * 397 ^ _jsHandle_shaderModule;
                    hash = hash * 397 ^ SampleCount;
                    hash = hash * 397 ^ (HasDepthAttachment ? 1 : 0);
                    hash = hash * 397 ^ (DepthStencilFormat is null ? 0 : StringComparer.Ordinal.GetHashCode(DepthStencilFormat));
                    hash = hash * 397 ^ (StencilEnabled ? 1 : 0);
                    hash = hash * 397 ^ StencilReadMask;
                    hash = hash * 397 ^ StencilWriteMask;
                    hash = hash * 397 ^ (int)StencilCompareFront;
                    hash = hash * 397 ^ (int)StencilPassFront;
                    hash = hash * 397 ^ (int)StencilFailFront;
                    hash = hash * 397 ^ (int)StencilZFailFront;
                    hash = hash * 397 ^ (int)StencilCompareBack;
                    hash = hash * 397 ^ (int)StencilPassBack;
                    hash = hash * 397 ^ (int)StencilFailBack;
                    hash = hash * 397 ^ (int)StencilZFailBack;
                    hash = hash * 397 ^ (BlendEnabled ? 1 : 0);
                    hash = hash * 397 ^ (int)SrcColorFactor;
                    hash = hash * 397 ^ (int)DstColorFactor;
                    hash = hash * 397 ^ (int)ColorOperation;
                    hash = hash * 397 ^ (int)SrcAlphaFactor;
                    hash = hash * 397 ^ (int)DstAlphaFactor;
                    hash = hash * 397 ^ (int)AlphaOperation;
                    hash = hash * 397 ^ (int)RasterizerCullMode;
                    hash = hash * 397 ^ (DepthWrite ? 1 : 0);
                    hash = hash * 397 ^ (int)DepthCompare;
                    return hash;
                }
            }
        }
    }
}
