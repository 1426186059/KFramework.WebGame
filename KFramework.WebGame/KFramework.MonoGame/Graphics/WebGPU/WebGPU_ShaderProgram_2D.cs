using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 2D 精灵着色器程序公共基类：默认精灵程序与自定义 WGSL 程序共享同一套顶点契约、
    /// 绑定组布局与索引绘制回放（照 WebGL 侧「同一份片元 + 标准精灵顶点」的约定）。
    /// </summary>
    internal abstract class WebGPU_ShaderProgram_2D : WebGPUShaderProgramBase
    {
        /// <summary>
        /// 所有 2D 精灵 WGSL 的公共前导：FrameUniform 布局（与手动路径 <see cref="WebGpuBackend.ManualShaderPropertyApplier"/> 严格对齐）、
        /// 材质 / 主贴图绑定与标准精灵顶点着色器 vs_main。
        /// 自定义片元只要提供 <c>@fragment fn fs_main(input : VertexOutput) -> @location(0) vec4&lt;f32&gt;</c> 即可。
        /// </summary>
        internal const string UniformBindingsWgsl = """
            struct FrameUniform {
                proj : mat4x4<f32>,
                uvMatrix : mat4x4<f32>,
                params : vec4<f32>,
                tint : vec4<f32>,
                pulse : f32,
                orientation : i32,
                time : f32,
                padding : f32,
            };

            @group(0) @binding(0) var<uniform> uTransform : FrameUniform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;
            """;

        internal const string MaskBindingsWgsl = """
            @group(0) @binding(3) var uMask : texture_2d<f32>;
            @group(0) @binding(4) var uMaskSampler : sampler;
            """;

        internal const string VertexWgsl = """
            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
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
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                output.instanceIndex = input.instanceIndex;
                return output;
            }
            """;

        internal const string BasePreludeWgsl = UniformBindingsWgsl + "\n" + VertexWgsl;
        internal const string MaskPreludeWgsl = UniformBindingsWgsl + "\n" + MaskBindingsWgsl + "\n" + VertexWgsl;

        protected WebGPU_ShaderProgram_2D(WebGpuBackend backend, string wgslSource, string label)
            : base(backend, wgslSource, label)
        {
        }

        /// <summary>本程序的 WGSL 是否声明并使用 uMask / uMaskSampler（决定绑定组要不要带 3/4 号条目）。</summary>
        protected virtual bool UsesMaskTexture => true;

        /// <summary>绑定组里 uniform 缓冲声明的字节数：默认 2D 用手动固定布局，自定义 WGSL 用反射得到的大小。</summary>
        protected virtual int UniformBufferSize => WebGpuBackend.FrameUniformSizeInBytes;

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

            int _jsHandle_pipeline = Backend.GetOrCreatePipeline(Backend.Blend, Backend.DepthStencil, Backend.Rasterizer, _jsHandle_shaderModule);
            // 逐贴图 ImportSetting.Sampler 优先，为空沿用 SpriteBatch.Begin 的全局采样器。
            SamplerState effectiveSampler = Backend.ResolveSampler(boundTexture);
            int _jsHandle_sampler = Backend.GetOrCreateSampler(effectiveSampler);

            int _jsHandle_maskTexture = 0;
            int _jsHandle_maskSampler = 0;
            if (UsesMaskTexture)
            {
                // uMask 未设置时用主贴图占位（uParams.w=0 时着色器不会用到它的颜色）。
                Texture2D maskTexture = Backend.BoundMaskTexture ?? boundTexture;
                if (!Backend.TryGetTexture(maskTexture, out _jsHandle_maskTexture)) _jsHandle_maskTexture = _jsHandle_texture;
                _jsHandle_maskSampler = Backend.GetOrCreateSampler(Backend.ResolveSampler(maskTexture));
            }

            int _jsHandle_bindGroup = Backend.GetOrCreateBindGroup(
                _jsHandle_pipeline, _jsHandle_texture, _jsHandle_sampler,
                _jsHandle_maskTexture, _jsHandle_maskSampler, Backend.UniformSlot, UniformBufferSize);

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
