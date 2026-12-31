using System.Runtime.CompilerServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2D 的 SRP-Batcher 式程序（照 Unity 的 URP / SRP Batcher）：
    /// <b>DrawCall 不减少</b>，但"换物体"的 CPU 开销被压到只剩一次绑定。
    /// <para>
    /// 三条路的对照：
    /// <list type="table">
    ///   <item><term><see cref="SpriteBatch"/>（CPU 合批）</term><description>几何在 CPU 侧展开、按纹理分批；
    ///   逐物体差异随顶点数据走，但每帧要把整批顶点重新上传。</description></item>
    ///   <item><term><see cref="GpuInstanceBatch"/>（GPU 实例化）</term><description>单位四边形 + 逐实例属性（divisor=1），
    ///   一次 <c>drawElementsInstanced</c> 画完整批：DrawCall 最少，但逐实例数据只能走顶点通道（受属性槽与格式限制）。</description></item>
    ///   <item><term>本类（SRP Batcher 式）</term><description>逐物体常量 (UnityPerDraw) 与逐物体材质属性 (UnityPerMaterial)
    ///   各放一份 <b>uniform buffer</b>，都按动态对齐 stride 分槽、整段一次性上传；
    ///   之后每个物体只换两个 <c>bindBufferRange</c> 偏移 + <c>drawElements</c>，逐物体可以有不同的材质属性。
    ///   优势是不受顶点属性格式限制（凑不齐的槽、矩阵/整型/更多分量都能放）；代价是 DrawCall 仍是每物体一次。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// <b>两个容易踩的硬约束</b>（都交给 <see cref="ShaderUniformBufferApplier"/> 处理）：
    /// <list type="number">
    ///   <item><description>GLSL ES 3.00 的 uniform block 没有 <c>layout(binding = N)</c>，绑定点必须用
    ///   <c>glUniformBlockBinding</c> 显式指定。</description></item>
    ///   <item><description><c>bindBufferRange</c> 的偏移必须是 <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 的整数倍
    ///   （实现相关，运行时查询；常见 256）。逐物体常量由 <see cref="AlignmentBufferList{UrpDrawData}"/> 按动态步长分配指针槽位，
    ///   绘制时整段一次 <c>bufferSubData</c>，每条记录只换一次 <c>bindBufferRange</c> 偏移。</description></item>
    /// </list>
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Urp_Unity : WebGLShaderProgramBase
    {
        /// <summary>逐物体常量块的绑定点（顶点着色器里的 <c>UnityPerDraw</c>）。</summary>
        private const int PerDrawBindingPoint = 0;

        /// <summary>逐材质常量块的绑定点（片元着色器里的 <c>UnityPerMaterial</c>）。</summary>
        private const int PerMaterialBindingPoint = 1;

        private const string PerDrawBlockName = "UnityPerDraw";
        private const string PerMaterialBlockName = "UnityPerMaterial";

        /// <summary>逐物体缓冲的初始容量（不够会自动增长，故只是个起步值）。</summary>
        private const int InitialCapacity = 256;

        private const string VertexSource = 
@"#version 300 es
layout(location = 0) in vec2 aQuadPos;      // 单位四边形 (0,0)-(1,1)，逐顶点
layout(location = 1) in vec2 aQuadUv;

// 逐物体常量缓冲（照 Unity 的 UnityPerDraw）：整段一次性上传；
// 绘制时每个物体只用 bindBufferRange 换一段偏移 —— 不上传、不设 uniform、不切程序。
layout(std140) uniform UnityPerDraw
{
    mat4 unity_ObjectToWorld;   // 照 Unity：对象→世界矩阵
    vec4 uUvRect;               // 逐物体 UV 矩形（xy 起点 / zw 尺寸）
    vec4 uTint;                 // 逐物体颜色
};

// 逐帧数据：一段只设一次（URP 里它在 UnityPerFrame 缓冲里）
uniform mat4 uProjection;

// ---- 顶点 → 片元的 varying 接口 ----
// 【契约】必须与 WebGL_ShaderProgram_2D_Default / _Custom / _Instanced 声明完全一致，
// 否则同一份片元源码换条路就编不过（典型报错：FRAGMENT varying vInstanceID does not match any VERTEX varying）。
out vec2 vTexCoord;
out vec4 vColor;
// UNITY_VERTEX_INPUT_INSTANCE_ID 的等价物：本路径是逐个 drawElements，gl_InstanceID 恒为 0。
flat out int vInstanceID;

void main()
{
    gl_Position = uProjection * (unity_ObjectToWorld * vec4(aQuadPos, 0.0, 1.0));
    vTexCoord = uUvRect.xy + aQuadUv * uUvRect.zw;
    vColor = uTint;
    vInstanceID = gl_InstanceID;
}";

        /// <summary>默认片元着色器：纹理 × 逐物体颜色 × 材质常量。</summary>
        private const string DefaultFragmentSource = 
@"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;

// 逐材质常量缓冲（照 Unity 的 UnityPerMaterial）：材质不变 → 一段只上传一次。
layout(std140) uniform UnityPerMaterial
{
    vec4 uColorScale;
};

uniform sampler2D _MainTex;
out vec4 fragColor;

void main()
{
    fragColor = texture(_MainTex, vTexCoord) * vColor * uColorScale;
}";

        // UBO 不属于 VAO 状态，由基类的 ShaderUniformBufferApplier 按块名持有；单位四边形 VAO 由 WebGL_SharedVAOSet 全局共享。
        private readonly WebGL_VAO_2D_URP _vao;

        /// <summary>每条逐物体常量记录的实际占位（与 <see cref="AlignmentBufferList{UrpDrawData}.Stride"/> 一致）。</summary>
        private readonly int _stride;

        /// <summary>每条逐物体材质属性记录的实际占位（按 <c>UnityPerMaterial</c> 反射大小与运行时对齐值计算）。</summary>
        private readonly int _materialStride;

        internal WebGL_ShaderProgram_2D_Urp_Unity(WebGl20Backend backend, string? fragmentSource)
            : base(backend, VertexSource,
                   string.IsNullOrWhiteSpace(fragmentSource) ? DefaultFragmentSource : fragmentSource!,
                   "URP 着色器")
        {
            if (Unsafe.SizeOf<UrpDrawData>() != UrpDrawData.SizeInBytes)
            {
                throw new InvalidOperationException(
                    $"UrpDrawData 实际大小 {Unsafe.SizeOf<UrpDrawData>()} 与声明的 {UrpDrawData.SizeInBytes} 不一致，std140 布局会错位。");
            }
            _vao = WebGL_SharedVAOSet.Get2DURP();
            _stride = backend.GetUrpDrawDataStride();
            int alignment = backend.GetUniformBufferOffsetAlignment();
            // 材质块不存在时 _materialStride = 0：着色器没有 UnityPerMaterial，绘制循环就只绑 UnityPerDraw。
            _materialStride = MaterialBlockLayout != null
                ? WebGL_ShaderFunc.AlignUp(MaterialBlockLayout.SizeInBytes, alignment)
                : 0;

            // 逐物体 / 逐材质常量 UBO：绑定点由 GLSL ES 3.00 的 glUniformBlockBinding 显式指定，对齐由应用器按运行时值处理。
            UniformBufferApplier.ConfigureBlock(PerDrawBlockName, PerDrawBindingPoint, InitialCapacity * _stride);
            if (MaterialBlockLayout != null)
            {
                UniformBufferApplier.ConfigureBlock(PerMaterialBlockName, PerMaterialBindingPoint, _materialStride);
            }

            PrintTool.Log($"[WebGL_ShaderProgram_2D_Urp_Unity] block: perDraw={PerDrawBlockName}@{PerDrawBindingPoint} " +
                          $"perMaterial={(MaterialBlockLayout != null ? $"{MaterialBlockLayout.BlockName}({MaterialBlockLayout.SizeInBytes}B)" : "无")} | " +
                          $"offsetAlignment={alignment} → perDraw 每条占位 {_stride} 字节（有效 {UrpDrawData.SizeInBytes} 字节）" +
                          $" / perMaterial 每条占位 {_materialStride} 字节 | capacity={InitialCapacity}");
        }

        public override void Draw2D_URP(
            AlignmentBufferList<UrpDrawData> draws,
            ShaderProperties[] materialProperties,
            int count)
        {
            if (count <= 0) return;

            // 逐帧矩阵与贴图已由 ApplyShaderUniformBuffer 下发；这里上传两份逐物体常量：
            // UnityPerDraw（变换 / UV / 颜色）与 UnityPerMaterial（逐物体材质属性）。
            UploadPerDraw(draws, count);
            if (MaterialBlockLayout != null)
            {
                UploadPerMaterial(materialProperties, count);
            }

            WebGL_SharedVAOSet.Bind(_vao);

            int perDrawHandle = UniformBufferApplier.GetBufferHandle(PerDrawBlockName);
            int perMaterialHandle = MaterialBlockLayout != null
                ? UniformBufferApplier.GetBufferHandle(PerMaterialBlockName)
                : 0;

            for (int i = 0; i < count; i++)
            {
                // 【核心】换物体 = 换两个绑定范围：不上传数据、不设 uniform、不切程序。
                JSBind_WEBGL20.BindBufferRange(
                    JSBind_WEBGL20.UNIFORM_BUFFER,
                    PerDrawBindingPoint,
                    perDrawHandle,
                    i * draws.Stride,
                    draws.Stride);

                if (MaterialBlockLayout != null)
                {
                    JSBind_WEBGL20.BindBufferRange(
                        JSBind_WEBGL20.UNIFORM_BUFFER,
                        PerMaterialBindingPoint,
                        perMaterialHandle,
                        i * _materialStride,
                        _materialStride);
                }

                _vao.DrawQuad();
            }
        }

        /// <summary>上传整段逐物体常量：<see cref="AlignmentBufferList{UrpDrawData}"/> 已按动态步长排好每条指针槽位，一次上传即可。</summary>
        private void UploadPerDraw(AlignmentBufferList<UrpDrawData> draws, int count)
        {
            UniformBufferApplier.ApplySpan(PerDrawBlockName, PerDrawBindingPoint, draws.AsSpan(count));
        }

        /// <summary>按 C# 反射出的 std140 布局把每个物体的材质属性打包进 <c>UnityPerMaterial</c> UBO，一次上传。</summary>
        private void UploadPerMaterial(ShaderProperties[] materialProperties, int count)
        {
            UniformBufferApplier.ApplyMaterialProperties(
                materialProperties.AsSpan(0, count), MaterialBlockLayout!, PerMaterialBindingPoint, _materialStride);
        }
    }
}
