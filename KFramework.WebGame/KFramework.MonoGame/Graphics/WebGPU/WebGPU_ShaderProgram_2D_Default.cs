using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 的默认 2D 精灵着色器程序：WGSL 源码、顶点布局、Transform uniform 布局、着色器模块
    /// 以及精灵批次的回放（DrawUserIndexedPrimitives）都归本类持有。
    /// <para>
    /// 语义与 WebGL 侧的 <see cref="WebGL_ShaderProgram_2D_Default"/> 一致：
    /// 顶点为 位置(float4)+颜色+UV，片元 = 纹理采样 × 顶点色；投影矩阵由基类 <see cref="WebGPUShaderProgramBase.Apply"/>
    /// 写到后端分配的独立 uniform 槽位。
    /// </para>
    /// </summary>
    internal sealed class WebGPU_ShaderProgram_2D_Default : WebGPUShaderProgramBase
    {
        /// <summary>Transform uniform 的字节数（mat4x4&lt;f32&gt; = 16 个 float）。</summary>
        internal const int TransformSizeInBytes = 64;

        /// <summary>
        /// 精灵着色器（WGSL）。顶点输入对齐 Unity 精灵着色器的 appdata_t，
        /// 片元做一次 _MainTex 采样并与顶点色相乘。
        /// </summary>
        internal const string WgslSource = """
            struct Transform {
                proj : mat4x4<f32>,
            };

            @group(0) @binding(0) var<uniform> uTransform : Transform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            // 顶点输入对齐 Unity 精灵着色器的 appdata_t：position ↔ float4 vertex : POSITION，
            // color ↔ float4 color : COLOR，texCoord ↔ float2 texcoord : TEXCOORD0。
            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
                // UNITY_VERTEX_INPUT_INSTANCE_ID 在 WGSL 里的等价物：实例号是内置输入，不占顶点布局。
                @builtin(instance_index) instanceIndex : u32,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
                @location(2) @interpolate(flat) instanceIndex : u32,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                // 位置自带 w = 1，直接就是裁剪空间齐次坐标（照 D3D9 的 XYZRHW）。
                var clip : vec4<f32> = uTransform.proj * input.position;
                // 【WebGPU 与 WebGL 的裁剪空间差异】
                // WebGL 的 NDC z ∈ [-1,1]，WebGPU 的 NDC z ∈ [0,1]。
                // 而本引擎的投影矩阵是按 OpenGL 约定生成的：CreateOrthographicScreen(w,h)
                // = CreateOrthographicOffCenter(0, w, h, 0, 0, 1)，其中 M33=-2、M43=-1，
                // 精灵 z=0 按行向量约定算出 z_ndc = 0*(-2) + 1*(-1) = -1。
                // 这个值在 WebGL 下正好落在近裁剪面上（可见），但在 WebGPU 下 < 0 会被引擎直接裁掉 ——
                // 症状是「不报任何错误、画面全黑」。故这里做标准换算 [-1,1] → [0,1]：(z + w) / 2。
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                return textureSample(_MainTex, uSampler, input.texCoord) * input.color;
            }
            """;

        /// <summary>
        /// 顶点布局，与 VertexPositionColorTexture 严格对应（步长 28 字节：0 位置 / 16 颜色 / 20 UV）。
        /// <para>
        /// 格式名必须用 WebGPU 的 <c>GPUVertexFormat</c> 枚举值：颜色是 4 个【无符号归一化字节】，
        /// 对应 <c>unorm8x4</c>（不是 wgpu / Dawn 里的 <c>uchar4norm</c>，那个名字在浏览器会直接报
        /// "not a valid enum value of type GPUVertexFormat"）。
        /// </para>
        /// </summary>
        internal static readonly WebGpuVertexBufferLayout[] VertexLayouts =
        {
            new WebGpuVertexBufferLayout
            {
                ArrayStride = 28,
                StepMode = "vertex",
                Attributes = new[]
                {
                    new WebGpuVertexAttribute { ShaderLocation = 0, Offset = 0, Format = "float32x4" },
                    new WebGpuVertexAttribute { ShaderLocation = 1, Offset = 16, Format = "unorm8x4" },
                    new WebGpuVertexAttribute { ShaderLocation = 2, Offset = 20, Format = "float32x2" },
                },
            },
        };

        /// <summary>WGSL 编译出的着色器模块句柄：本程序创建并持有，后端建管线时复用它。</summary>
        internal int _jsHandle_shaderModule { get; }

        internal WebGPU_ShaderProgram_2D_Default(WebGpuBackend backend)
            : base(backend)
        {
            _jsHandle_shaderModule = JSBind_WebGPU.CreateShaderModule(WgslSource);
            if (_jsHandle_shaderModule == 0)
                throw new InvalidOperationException("[webgpu] 创建着色器模块失败。");
        }

        /// <summary>
        /// 把一段精灵顶点上传并发起索引绘制（照 WebGL 侧 <see cref="WebGL_ShaderProgram_2D_Default.DrawUserIndexedPrimitives"/> 的分工）。
        /// <para>
        /// WebGPU 的顶点缓冲 / 索引缓冲 / uniform 槽由后端统一管理（3D 网格路径也要共享同一块顶点缓冲），
        /// 因此这里通过 <see cref="Backend"/> 读取状态与记账，实际的 JSBind 下发与 DrawIndexed 由本程序完成。
        /// 静态索引以"每个四边形内部编号"为基准，靠 baseVertex 偏移到本批次顶点区间。
        /// </para>
        /// </summary>
        internal void DrawUserIndexedPrimitives(VertexPositionColorTexture[] vertices, int start, int end)
        {
            int vRun = end - start;
            if (vRun <= 0)
            {
                return;
            }

            Backend.EnsureFrameActive();

            Texture2D? boundTexture = Backend.BoundTexture;
            if (boundTexture is null || !Backend.TryGetTexture(boundTexture, out int _jsHandle_texture))
            {
                // 没有绑定纹理就无从采样，跳过（WebGL 侧会绑到 0 号纹理，行为不同但 2D 链路必先绑纹理）。
                return;
            }

            int _jsHandle_pipeline = Backend.GetOrCreatePipeline(Backend.Blend, Backend.DepthStencil, _jsHandle_shaderModule);
            // 逐贴图 ImportSetting.Sampler 优先，为空沿用 SpriteBatch.Begin 的全局采样器。
            SamplerState effectiveSampler = Backend.ResolveSampler(boundTexture);
            int _jsHandle_sampler = Backend.GetOrCreateSampler(effectiveSampler);
            int _jsHandle_bindGroup = Backend.GetOrCreateBindGroup(_jsHandle_pipeline, _jsHandle_texture, _jsHandle_sampler, Backend.UniformSlot);

            if (Backend.VertexBump + vRun > WebGpuBackend.MaxSpritesPerFrame * WebGpuBackend.VerticesPerSprite)
                throw new InvalidOperationException(
                    $"[webgpu] 单帧顶点超出容量：上限 {WebGpuBackend.MaxSpritesPerFrame} 个精灵，已用 {Backend.VertexBump / WebGpuBackend.VerticesPerSprite} 个。");

            int baseVertex = Backend.VertexBump;
            JSBind_WebGPU.WriteBuffer(
                Backend._jsHandle_vertexBuffer,
                baseVertex * WebGpuBackend.VertexSizeInBytes,
                MemoryMarshal.AsBytes(vertices.AsSpan(start, vRun)));

            JSBind_WebGPU.SetPipeline(_jsHandle_pipeline);
            JSBind_WebGPU.SetVertexBuffer(0, Backend._jsHandle_vertexBuffer);
            JSBind_WebGPU.SetIndexBuffer(Backend._jsHandle_indexBuffer, "uint16");
            JSBind_WebGPU.SetBindGroup(0, _jsHandle_bindGroup);
            JSBind_WebGPU.DrawIndexed(vRun / WebGpuBackend.VerticesPerSprite * WebGpuBackend.IndicesPerSprite, 1, 0, baseVertex);

            Backend.VertexBump += vRun;
        }
    }
}
