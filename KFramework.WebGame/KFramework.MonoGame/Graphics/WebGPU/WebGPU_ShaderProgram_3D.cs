using System.Numerics;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 的 3D 网格着色器程序：自带独立的 WGSL 与 shader module，与默认 2D 精灵程序完全分离。
    /// <para>
    /// 顶点布局取 <see cref="WebGPUVertexLayoutSet.PositionColorTexture"/>（与 <see cref="VertexPositionColorTexture"/> 一致：
    /// position float4 / color unorm8x4 / uv float32x2，步长 28），片元 = 纹理 × 逐顶点颜色。
    /// 3D 与 2D 的管线由各自的 shader module 区分（见 WebGPUPipelineKey.ShaderModule）。
    /// </para>
    /// <para>
    /// 顶点缓冲 / uniform 槽仍由后端统一管理（3D 与 2D 共享同一块顶点缓冲，靠 bump 分区），
    /// 索引缓冲由后端单独创建（<see cref="WebGpuBackend._jsHandle_meshIndexBuffer"/>），本程序负责上传与发起绘制。
    /// </para>
    /// </summary>
    internal sealed class WebGPU_ShaderProgram_3D : WebGPUShaderProgramBase
    {
        /// <summary>
        /// 3D 网格着色器（WGSL）。
        /// <para>
        /// <c>uTransform.proj</c> 即上层传入的 MVP 矩阵。本引擎投影按 OpenGL 约定产出 NDC z ∈ [-1,1]，
        /// 而 WebGPU 要求 z ∈ [0,1]，故在 shader 内做标准换算 <c>(z + w) / 2</c> ——
        /// 与 <see cref="WebGPU_ShaderProgram_2D_Default"/> 的做法一致，不必再在 CPU 侧乘 z 修正矩阵。
        /// </para>
        /// </summary>
        internal const string WgslSource = """
            struct Transform {
                proj : mat4x4<f32>,
            };

            @group(0) @binding(0) var<uniform> uTransform : Transform;
            @group(0) @binding(1) var _MainTex : texture_2d<f32>;
            @group(0) @binding(2) var uSampler : sampler;

            struct VertexInput {
                @location(0) position : vec4<f32>,
                @location(1) color : vec4<f32>,
                @location(2) texCoord : vec2<f32>,
            };

            struct VertexOutput {
                @builtin(position) clipPosition : vec4<f32>,
                @location(0) texCoord : vec2<f32>,
                @location(1) color : vec4<f32>,
            };

            @vertex
            fn vs_main(input : VertexInput) -> VertexOutput {
                var output : VertexOutput;
                var clip : vec4<f32> = uTransform.proj * input.position;
                clip.z = (clip.z + clip.w) * 0.5;
                output.clipPosition = clip;
                output.texCoord = input.texCoord;
                output.color = input.color;
                return output;
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                return textureSample(_MainTex, uSampler, input.texCoord) * input.color;
            }
            """;

        /// <summary>WGSL 编译出的着色器模块句柄：本程序创建并持有，建管线时复用它。</summary>
        internal int _jsHandle_shaderModule { get; }

        internal WebGPU_ShaderProgram_3D(WebGpuBackend backend)
            : base(backend)
        {
            _jsHandle_shaderModule = JSBind_WebGPU.CreateShaderModule(WgslSource);
            if (_jsHandle_shaderModule == 0)
                throw new InvalidOperationException("[webgpu] 创建 3D 着色器模块失败。");
        }

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：上传顶点与索引，把 MVP 写入本程序的 uniform 槽后发起 DrawIndexed。
        /// 与 2D 精灵批次共享顶点缓冲但用 bump 分区，索引走独立的 mesh 索引缓冲。
        /// </summary>
        internal void DrawPrimitives3D(VertexPositionColorTexture[] vertices, ushort[] indices,
                                       Matrix4x4 mvp, Texture2D texture)
        {
            if (vertices == null || vertices.Length == 0 || indices == null || indices.Length == 0)
            {
                return;
            }
            if (indices.Length > WebGpuBackend.MeshIndexCapacity)
                throw new InvalidOperationException($"[webgpu] 3D 索引超出容量（上限 {WebGpuBackend.MeshIndexCapacity}）。");

            Backend.EnsureFrameActive();
            if (texture is null || !Backend.TryGetTexture(texture, out int _jsHandle_texture))
            {
                return;
            }

            int slot = Backend.AllocateTransform(mvp);

            int vRun = vertices.Length;
            if (Backend.VertexBump + vRun > WebGpuBackend.MaxSpritesPerFrame * WebGpuBackend.VerticesPerSprite)
                throw new InvalidOperationException(
                    $"[webgpu] 单帧顶点超出容量（上限 {WebGpuBackend.MaxSpritesPerFrame * WebGpuBackend.VerticesPerSprite} 个）。");
            int baseVertex = Backend.VertexBump;
            JSBind_WebGPU.WriteBuffer(Backend._jsHandle_vertexBuffer, baseVertex * WebGpuBackend.VertexSizeInBytes,
                MemoryMarshal.AsBytes(vertices.AsSpan()));
            Backend.VertexBump += vRun;

            JSBind_WebGPU.WriteBuffer(Backend._jsHandle_meshIndexBuffer, 0, MemoryMarshal.AsBytes(indices.AsSpan()));

            int _jsHandle_pipeline = Backend.GetOrCreatePipeline(Backend.Blend, DepthStencilState.Default, _jsHandle_shaderModule);
            // 与 WebGL 侧一致：逐贴图 ImportSetting.Sampler 优先，未指定才用全局采样器。
            int _jsHandle_sampler = Backend.GetOrCreateSampler(Backend.ResolveSampler(texture));
            int _jsHandle_bindGroup = Backend.GetOrCreateBindGroup(_jsHandle_pipeline, _jsHandle_texture, _jsHandle_sampler, slot);

            JSBind_WebGPU.SetPipeline(_jsHandle_pipeline);
            JSBind_WebGPU.SetVertexBuffer(0, Backend._jsHandle_vertexBuffer);
            JSBind_WebGPU.SetIndexBuffer(Backend._jsHandle_meshIndexBuffer, "uint16");
            JSBind_WebGPU.SetBindGroup(0, _jsHandle_bindGroup);
            JSBind_WebGPU.DrawIndexed(indices.Length, 1, 0, baseVertex);
        }
    }
}
