using System.Text.Json.Serialization;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 跨 JS 边界的描述对象 DTO 集合（管线 / 采样器 / 绑定组）。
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

        // 模板：WebGPU 把这些字段烘焙进管线的 depthStencil 状态（与 depth 共用同一附件）。

        [JsonPropertyName("stencilFront")]
        public WebGpuStencilState? StencilFront { get; set; }

        [JsonPropertyName("stencilBack")]
        public WebGpuStencilState? StencilBack { get; set; }

        [JsonPropertyName("stencilReadMask")]
        public int StencilReadMask { get; set; } = 0xFF;

        [JsonPropertyName("stencilWriteMask")]
        public int StencilWriteMask { get; set; } = 0xFF;
    }

    /// <summary>单个面（front / back）的模板比较与三种结果操作，值为 WebGPU 原生枚举名。</summary>
    internal sealed class WebGpuStencilState
    {
        [JsonPropertyName("compare")]
        public string Compare { get; set; } = string.Empty;

        [JsonPropertyName("passOp")]
        public string PassOp { get; set; } = string.Empty;

        [JsonPropertyName("failOp")]
        public string FailOp { get; set; } = string.Empty;

        [JsonPropertyName("zFailOp")]
        public string ZFailOp { get; set; } = string.Empty;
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

    /// <summary>
    /// TS 侧 <c>getShaderReflection</c> 返回的着色器反射描述 DTO（只含 uniform 成员布局）。
    /// 仅在 <see cref="WebGPU_ShaderProgram_2D_Custom"/> 构造时解析一次，用来代替固定布局表。
    /// </summary>
    internal sealed class WebGpuShaderReflectionDescriptor
    {
        [JsonPropertyName("uniforms")]
        public WebGpuUniformDescriptor[] Uniforms { get; set; } = Array.Empty<WebGpuUniformDescriptor>();
    }

    /// <summary>一个 <c>@group/@binding var&lt;uniform&gt;</c> 变量的反射信息。</summary>
    internal sealed class WebGpuUniformDescriptor
    {
        [JsonPropertyName("group")]
        public int Group { get; set; }

        [JsonPropertyName("binding")]
        public int Binding { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("typeName")]
        public string TypeName { get; set; } = string.Empty;

        [JsonPropertyName("size")]
        public int Size { get; set; }

        [JsonPropertyName("fields")]
        public WebGpuUniformFieldDescriptor[] Fields { get; set; } = Array.Empty<WebGpuUniformFieldDescriptor>();
    }

    /// <summary>uniform struct 的单个顶层成员：名字、反射算出的字节偏移、类型大小与种类。</summary>
    internal sealed class WebGpuUniformFieldDescriptor
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("offset")]
        public int Offset { get; set; }

        [JsonPropertyName("size")]
        public int Size { get; set; }

        [JsonPropertyName("kind")]
        public string Kind { get; set; } = string.Empty;
    }

    /// <summary>
    /// <c>render_webgpu.ts</c> 的 <c>createBindGroup</c> 描述对象 DTO。
    /// 绑定组条目不再由 C# 手写：TS 侧按管线的 WGSL 反射布局逐条解析资源，
    /// 这里只提供原始资源句柄（uniform 缓冲 + 槽位、主 / 遮罩贴图与采样器）。
    /// </summary>
    internal sealed class WebGpuBindGroupDescriptor
    {
        [JsonPropertyName("uniformBuffer")]
        public int _jsHandle_uniformBuffer { get; set; }

        [JsonPropertyName("uniformOffset")]
        public int UniformOffset { get; set; }

        [JsonPropertyName("uniformSize")]
        public int UniformSize { get; set; }

        [JsonPropertyName("mainTexture")]
        public int _jsHandle_mainTexture { get; set; }

        [JsonPropertyName("mainSampler")]
        public int _jsHandle_mainSampler { get; set; }

        [JsonPropertyName("maskTexture")]
        public int _jsHandle_maskTexture { get; set; }

        [JsonPropertyName("maskSampler")]
        public int _jsHandle_maskSampler { get; set; }
    }
}
