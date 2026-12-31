using System.Runtime.CompilerServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// URP 的「合并 draw」实现（Cocos / PixiJS 思路）：
    /// 逐物体数据仍走 UBO（保留 URP 不受顶点属性槽限制的特点），但在着色器里声明为<b>定长结构体数组</b>
    /// （对应 Cocos 的 <c>CCLocalBatched</c> 定长 UBO 数组 + <c>a_dyn_batch_id</c> 索引），
    /// 用 <c>gl_InstanceID</c> 当下标；一段只绑 2 次 UBO + 1 次 <c>drawElementsInstanced</c>，
    /// 把 draw call 从「物体数」压到「纹理段数 × ceil(物体数 / MaxObjects)」。
    /// <para>
    /// <see cref="WebGL_ShaderProgram_2D_Urp_Unity"/> 是 Unity SRP Batcher 式（逐物体换绑定范围、不合并几何）；
    /// 两者共用片元源码、<see cref="WebGLShaderProgramBase.ShaderUniformBlockLayout"/> C# std140 反射与
    /// <see cref="WebGLShaderProgramBase.ShaderUniformBufferApplier"/>，由 <see cref="UrpMode"/> 选择。
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Urp_Cocos : WebGLShaderProgramBase
    {
        /// <summary>逐物体常量块的绑定点（顶点着色器里的 <c>UnityPerDraw</c>）。</summary>
        private const int PerDrawBindingPoint = 0;

        /// <summary>逐材质常量块的绑定点（片元着色器里的 <c>UnityPerMaterial</c>）。</summary>
        private const int PerMaterialBindingPoint = 1;

        private const string PerDrawBlockName = "UnityPerDraw";
        private const string PerMaterialBlockName = "UnityPerMaterial";

        /// <summary>
        /// 单次 draw 最多覆盖的物体数（编译期常量，受 WebGL2 单 UBO 保证 16KB 约束：128×96B = 12KB）。
        /// 超出时按块拆分，仍是每段几次 draw 而不是每物体一次。
        /// </summary>
        private const int MaxObjects = 128;

        private const string VertexSource =
@"#version 300 es
layout(location = 0) in vec2 aQuadPos;      // 单位四边形 (0,0)-(1,1)，逐顶点
layout(location = 1) in vec2 aQuadUv;

// 逐物体常量数组（照 Cocos 的 CCLocalBatched + a_dyn_batch_id）：
// 结构体在 std140 下占 96 字节，与 UrpDrawData 逐字节一致；gl_InstanceID 就是本物体在数组里的下标。
layout(std140) uniform UnityPerDraw
{
    struct UnityPerDrawData
    {
        mat4 unity_ObjectToWorld;
        vec4 uUvRect;
        vec4 uTint;
    };
    UnityPerDrawData uDraws[128];
};

// 逐帧数据：一段只设一次
uniform mat4 uProjection;

// ---- 顶点 → 片元的 varying 接口（与 Default / Custom / Instanced / Urp 完全一致）----
out vec2 vTexCoord;
out vec4 vColor;
flat out int vInstanceID;

void main()
{
    UnityPerDrawData d = uDraws[gl_InstanceID];
    gl_Position = uProjection * (d.unity_ObjectToWorld * vec4(aQuadPos, 0.0, 1.0));
    vTexCoord = d.uUvRect.xy + aQuadUv * d.uUvRect.zw;
    vColor = d.uTint;
    vInstanceID = gl_InstanceID;
}";

        /// <summary>默认片元着色器：纹理 × 逐物体颜色 × 逐物体材质常量（构造时由 C# 改写成结构体数组）。</summary>
        private const string DefaultFragmentSource =
@"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;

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

        // UBO 不属于 VAO 状态；单位四边形 VAO 由 WebGL_SharedVAOSet 全局共享。
        private readonly WebGL_VAO_2D_URP _vao;

        internal WebGL_ShaderProgram_2D_Urp_Cocos(WebGl20Backend backend, string? fragmentSource)
            : base(backend, VertexSource, PrepareFragment(fragmentSource), "URP 合并绘制着色器",
                   ShaderUniformBlockLayout.Parse(
                       string.IsNullOrWhiteSpace(fragmentSource) ? DefaultFragmentSource : fragmentSource!,
                       PerMaterialBlockName))
        {
            if (Unsafe.SizeOf<UrpDrawData>() != UrpDrawData.SizeInBytes)
            {
                throw new InvalidOperationException(
                    $"UrpDrawData 实际大小 {Unsafe.SizeOf<UrpDrawData>()} 与声明的 {UrpDrawData.SizeInBytes} 不一致，std140 数组布局会错位。");
            }
            _vao = WebGL_SharedVAOSet.Get2DURP();

            UniformBufferApplier.ConfigureBlock(PerDrawBlockName, PerDrawBindingPoint, MaxObjects * UrpDrawData.SizeInBytes);
            if (MaterialBlockLayout != null)
            {
                UniformBufferApplier.ConfigureBlock(PerMaterialBlockName, PerMaterialBindingPoint,
                                                    MaxObjects * MaterialBlockLayout.SizeInBytes);
            }

            PrintTool.Log($"[WebGL_ShaderProgram_2D_Urp_Cocos] block: perDraw={PerDrawBlockName}@{PerDrawBindingPoint} " +
                          $"perMaterial={(MaterialBlockLayout != null ? $"{MaterialBlockLayout.BlockName}({MaterialBlockLayout.SizeInBytes}B/条)" : "无")} | " +
                          $"maxObjects={MaxObjects} → 一次 drawElementsInstanced 覆盖至多 {MaxObjects} 个物体");
        }

        /// <summary>把片元源码里的 UnityPerMaterial 改写成定长结构体数组，按 gl_InstanceID 逐物体取值。</summary>
        private static string PrepareFragment(string? fragmentSource)
        {
            string source = string.IsNullOrWhiteSpace(fragmentSource) ? DefaultFragmentSource : fragmentSource!;
            ShaderUniformBlockLayout? layout = ShaderUniformBlockLayout.Parse(source, PerMaterialBlockName);
            return layout != null ? layout.RewriteToObjectArray(source, MaxObjects) : source;
        }

        public override void Draw2D_URP(
            AlignmentBufferList<UrpDrawData> draws,
            ShaderProperties[] materialProperties,
            int count)
        {
            if (count <= 0) return;

            WebGL_SharedVAOSet.Bind(_vao);

            int perDrawHandle = UniformBufferApplier.GetBufferHandle(PerDrawBlockName);
            int perMaterialHandle = MaterialBlockLayout != null
                ? UniformBufferApplier.GetBufferHandle(PerMaterialBlockName)
                : 0;

            // 两份 UBO 整段绑定一次（偏移 0，覆盖整个 MaxObjects 数组），之后只在块内换上传数据。
            JSBind_WEBGL20.BindBufferRange(JSBind_WEBGL20.UNIFORM_BUFFER, PerDrawBindingPoint,
                                           perDrawHandle, 0, MaxObjects * UrpDrawData.SizeInBytes);
            if (MaterialBlockLayout != null)
            {
                JSBind_WEBGL20.BindBufferRange(JSBind_WEBGL20.UNIFORM_BUFFER, PerMaterialBindingPoint,
                                               perMaterialHandle, 0, MaxObjects * MaterialBlockLayout.SizeInBytes);
            }

            Span<byte> allDraws = draws.AsSpan(count);
            for (int offset = 0; offset < count; offset += MaxObjects)
            {
                int chunk = Math.Min(MaxObjects, count - offset);

                // _drawBuffer 在合并模式下按 96B 紧排（无需 256B 对齐填充），直接切片整段上传。
                UniformBufferApplier.ApplySpan(PerDrawBlockName, PerDrawBindingPoint,
                    allDraws.Slice(offset * UrpDrawData.SizeInBytes, chunk * UrpDrawData.SizeInBytes));

                if (MaterialBlockLayout != null)
                {
                    UniformBufferApplier.ApplyMaterialProperties(
                        materialProperties.AsSpan(offset, chunk), MaterialBlockLayout!, PerMaterialBindingPoint,
                        MaterialBlockLayout!.SizeInBytes);
                }

                _vao.DrawQuads(chunk);
            }
        }
    }
}
