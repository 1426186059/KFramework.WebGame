namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 默认 2D 精灵着色器程序（直接继承 <see cref="WebGPUShaderProgramBase"/>）：持有本程序的 WGSL 源码 / 着色器模块，
    /// 精灵批次的回放（<see cref="WebGPUShaderProgramBase.DrawUserIndexedPrimitives"/>）由基类统一提供；
    /// 顶点布局统一在 <see cref="WebGPUVertexLayoutSet"/>。
    /// <para>
    /// 语义与 WebGL 侧的 <see cref="WebGL_ShaderProgram_2D_Default"/> 一致，并额外消费基类
    /// <see cref="WebGPUShaderProgramBase.ManualProperties"/> 写入的材质属性：投影矩阵、UV 矩阵、颜色 / 亮度、
    /// 色相偏移与可选遮罩都由后端分配的独立 uniform 槽位提供。
    /// </para>
    /// </summary>
    internal sealed class WebGPU_ShaderProgram_2D_Default : WebGPUShaderProgramBase
    {
        /// <summary>
        /// 精灵着色器（WGSL，整段写在一起）。顶点输入对齐 Unity 精灵着色器的 appdata_t；
        /// 片元采样 _MainTex，并按材质属性做 UV 变换 / 色相偏移 / 着色 / 遮罩。
        /// </summary>
        internal const string WgslSource = """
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
            @group(0) @binding(3) var uMask : texture_2d<f32>;
            @group(0) @binding(4) var uMaskSampler : sampler;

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

            fn hueShift(c : vec3<f32>, h : f32) -> vec3<f32> {
                let k = vec3<f32>(0.57735);
                let a = h * 6.2831853;
                return c * cos(a) + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - cos(a));
            }

            @fragment
            fn fs_main(input : VertexOutput) -> @location(0) vec4<f32> {
                var uv = (uTransform.uvMatrix * vec4<f32>(input.texCoord, 0.0, 1.0)).xy;
                // WGSL 的 swizzle 不能作为赋值左值，整向量重建。
                if (uTransform.orientation == 1) { uv = vec2<f32>(uv.x, 1.0 - uv.y); }
                else if (uTransform.orientation == 2) { uv = vec2<f32>(1.0 - uv.x, uv.y); }
                let inside = uv.x >= 0.0 && uv.x <= 1.0 && uv.y >= 0.0 && uv.y <= 1.0;

                // textureSample 必须在统一控制流里调用：越界不提前 return，采样后用 select 归零。
                let sampled = textureSample(_MainTex, uSampler, uv) * input.color;
                var rgb = sampled.rgb;
                rgb = hueShift(rgb, uTransform.params.z);
                rgb = rgb * (uTransform.tint.rgb * uTransform.tint.a * uTransform.pulse);
                let mask = mix(1.0, textureSample(uMask, uMaskSampler, input.texCoord).r, uTransform.params.w);
                let result = vec4<f32>(rgb * mask, sampled.a);
                return select(vec4<f32>(0.0), result, inside);
            }
            """;

        internal WebGPU_ShaderProgram_2D_Default(WebGpuBackend backend)
            : base(backend, WgslSource, "2D")
        {
        }
    }
}
