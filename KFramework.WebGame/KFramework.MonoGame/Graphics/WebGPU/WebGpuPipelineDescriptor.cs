using System.Text.Json.Serialization;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 跨 JS 边界的描述对象 DTO 集合（管线 / 采样器）。
    /// <para>
    /// 跨 JS 边界的 JSON 一律由 <see cref="AppJsonContext"/>（AOT 源生成器）序列化，
    /// 不再手工拼字符串：字段名用 <see cref="JsonPropertyNameAttribute"/> 显式对齐 TS 侧的 camelCase 契约。
    /// 可选节点用 nullable 表示，null 会被 <c>DefaultIgnoreCondition</c> 忽略，TS 侧因而走默认分支
    /// （不设 blend / 不设 depthStencil）。
    /// </para>
    /// </summary>
    internal sealed class WebGpuPipelineDescriptor
    {
        [JsonPropertyName("vertexShader")]
        public int _jsHandle_vertexShader { get; set; }

        [JsonPropertyName("fragmentShader")]
        public int _jsHandle_fragmentShader { get; set; }

        [JsonPropertyName("vertex")]
        public WebGpuVertexState? Vertex { get; set; }

        [JsonPropertyName("fragment")]
        public WebGpuFragmentState? Fragment { get; set; }

        [JsonPropertyName("primitive")]
        public WebGpuPrimitiveState? Primitive { get; set; }

        [JsonPropertyName("colorFormat")]
        public string ColorFormat { get; set; } = string.Empty;

        [JsonPropertyName("sampleCount")]
        public int SampleCount { get; set; } = 1;

        [JsonPropertyName("blend")]
        public WebGpuBlendState? Blend { get; set; }

        [JsonPropertyName("depthStencil")]
        public WebGpuDepthStencilState? DepthStencil { get; set; }
    }

    /// <summary>顶点阶段：入口函数与顶点缓冲布局数组。</summary>
    internal sealed class WebGpuVertexState
    {
        [JsonPropertyName("entryPoint")]
        public string EntryPoint { get; set; } = "vs_main";

        [JsonPropertyName("buffers")]
        public WebGpuVertexBufferLayout[] Buffers { get; set; } = Array.Empty<WebGpuVertexBufferLayout>();
    }

    /// <summary>一根顶点缓冲的布局，与 <see cref="VertexPositionColorTexture"/> 的内存布局严格对应。</summary>
    internal sealed class WebGpuVertexBufferLayout
    {
        [JsonPropertyName("arrayStride")]
        public int ArrayStride { get; set; }

        [JsonPropertyName("stepMode")]
        public string StepMode { get; set; } = "vertex";

        [JsonPropertyName("attributes")]
        public WebGpuVertexAttribute[] Attributes { get; set; } = Array.Empty<WebGpuVertexAttribute>();
    }

    /// <summary>单个顶点属性：shaderLocation / 字节偏移 / GPUVertexFormat 名。</summary>
    internal sealed class WebGpuVertexAttribute
    {
        [JsonPropertyName("shaderLocation")]
        public int ShaderLocation { get; set; }

        [JsonPropertyName("offset")]
        public int Offset { get; set; }

        [JsonPropertyName("format")]
        public string Format { get; set; } = string.Empty;
    }

    /// <summary>片元阶段：入口函数。</summary>
    internal sealed class WebGpuFragmentState
    {
        [JsonPropertyName("entryPoint")]
        public string EntryPoint { get; set; } = "fs_main";
    }

    /// <summary>图元拓扑与正反面设置。</summary>
    internal sealed class WebGpuPrimitiveState
    {
        [JsonPropertyName("topology")]
        public string Topology { get; set; } = "triangle-list";

        [JsonPropertyName("cullMode")]
        public string CullMode { get; set; } = "none";

        [JsonPropertyName("frontFace")]
        public string FrontFace { get; set; } = "ccw";
    }

    /// <summary>颜色与 Alpha 两路混合因子 / 运算。</summary>
    internal sealed class WebGpuBlendState
    {
        [JsonPropertyName("color")]
        public WebGpuBlendComponent Color { get; set; } = new();

        [JsonPropertyName("alpha")]
        public WebGpuBlendComponent Alpha { get; set; } = new();
    }

    /// <summary>混合因子与运算，值均为 WebGPU 原生枚举名（由后端映射方法产出）。</summary>
    internal sealed class WebGpuBlendComponent
    {
        [JsonPropertyName("srcFactor")]
        public string SrcFactor { get; set; } = string.Empty;

        [JsonPropertyName("dstFactor")]
        public string DstFactor { get; set; } = string.Empty;

        [JsonPropertyName("operation")]
        public string Operation { get; set; } = string.Empty;
    }

    /// <summary>深度附件设置。</summary>
    internal sealed class WebGpuDepthStencilState
    {
        [JsonPropertyName("format")]
        public string Format { get; set; } = string.Empty;

        [JsonPropertyName("depthWriteEnabled")]
        public bool DepthWriteEnabled { get; set; }

        [JsonPropertyName("depthCompare")]
        public string DepthCompare { get; set; } = string.Empty;
    }

    /// <summary>
    /// <c>render_webgpu.ts</c> 的 <c>createSampler</c> 描述对象 DTO。
    /// 字段名对齐 TS 侧读取的 magFilter / minFilter / addressU / addressV / mipmapFilter
    /// （注意 TS 会把它映射成 WebGPU 的 addressModeU / addressModeV，这里按 JSON 契约名写）。
    /// </summary>
    internal sealed class WebGpuSamplerDescriptor
    {
        [JsonPropertyName("magFilter")]
        public string MagFilter { get; set; } = "linear";

        [JsonPropertyName("minFilter")]
        public string MinFilter { get; set; } = "linear";

        [JsonPropertyName("addressU")]
        public string AddressU { get; set; } = "clamp-to-edge";

        [JsonPropertyName("addressV")]
        public string AddressV { get; set; } = "clamp-to-edge";

        [JsonPropertyName("mipmapFilter")]
        public string MipmapFilter { get; set; } = "nearest";
    }
}
