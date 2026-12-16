using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2D 的 GPU 实例化程序：一次 <c>drawElementsInstanced</c> 画 N 个实例。
    /// <para>
    /// 与 <see cref="SpriteBatch"/> 的路子对照：
    /// <list type="bullet">
    ///   <item><description>SpriteBatch：几何在 CPU 侧展开（每精灵 4 个顶点、每个顶点 28 字节），按纹理分批，逐批一次 drawElements。</description></item>
    ///   <item><description>本类：几何只有 4 个顶点的单位四边形（静态，一次上传），逐实例的「对象→世界矩阵 / 颜色 / UV 矩形」
    ///   按实例放进第二根缓冲（<c>vertexAttribDivisor = 1</c>，每实例 84 字节），
    ///   一次 draw 覆盖整个实例列表。</description></item>
    /// </list>
    /// 因此和"几何在 CPU 侧按精灵展开"相比，实例化把 CPU 侧每精灵的顶点开销从 4×28 字节降到一份实例数据，
    /// 并且把 DrawCall 压到"1 / 缓冲容量"。代价是一次 draw 只能一张纹理（图集同一页可以，跨页要分多次）。
    /// </para>
    /// <para>
    /// <b>矩阵就是 Unity 的 <c>unity_ObjectToWorld</c></b>：顶点着色器写
    /// <c>gl_Position = uProjection * (aObjectToWorld * vec4(单位四边形, 0, 1))</c>。
    /// 行主序直发、GLSL 按列读，恰好等价于本引擎的行向量约定 p×M（见 <see cref="Matrix4x4"/> 的说明）。
    /// </para>
    /// <para>
    /// 逐实例数据只有固定字段（矩阵 / 颜色 / UV 矩形，见 <see cref="GpuInstance"/>），
    /// 不提供「逐实例属性槽」：一次实例化 draw 只有一份 uniform，装不下任意属性，
    /// 要按物体覆盖 uniform 请走 <see cref="SpriteBatch"/> 或 <see cref="UrpBatch"/>。
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_GpuInstance : WebGLShaderProgramBase
    {
        private const string VertexSource = 
@"#version 300 es
layout(location = 0) in vec2 aQuadPos;           // 单位四边形 (0,0)-(1,1)，逐顶点（divisor = 0）
layout(location = 1) in vec2 aQuadUv;
// 逐实例：对象→世界矩阵（照 Unity 的 unity_ObjectToWorld）。GLSL 的 mat4 属性占 4 个连续槽位（location 2~5）。
layout(location = 2) in mat4 aObjectToWorld;
layout(location = 6) in vec4 aTint;              // 逐实例：颜色
layout(location = 7) in vec4 aUvRect;            // 逐实例：UV 矩形（xy = 起点，zw = 尺寸）
uniform mat4 uProjection;
// ---- 顶点 → 片元的 varying 接口 ----
// 【契约】必须与 WebGL_ShaderProgram_2D_Default / _Custom / _Urp 声明完全一致，
// 否则同一份片元源码换条路就编不过（典型报错：FRAGMENT varying xxx does not match any VERTEX varying）。
out vec2 vTexCoord;
out vec4 vColor;
// UNITY_VERTEX_INPUT_INSTANCE_ID 在 GLSL 里的等价物：实例号是内置输入，不占顶点布局。
flat out int vInstanceID;
void main()
{
    // 单位四边形先按逐实例矩阵变换到世界（Unity 里就是 unity_ObjectToWorld * 顶点），再乘投影到裁剪空间。
    // 矩阵按行主序直发、GLSL 按列读，两者恰好等价于本引擎的行向量约定 p×M（见 Matrix4x4 的说明）。
    gl_Position = uProjection * (aObjectToWorld * vec4(aQuadPos, 0.0, 1.0));
    vTexCoord = aUvRect.xy + aQuadUv * aUvRect.zw;
    vColor = aTint;
    vInstanceID = gl_InstanceID;
}";

        /// <summary>默认片元着色器：纹理 × 逐实例颜色。</summary>
        private const string DefaultFragmentSource = 
@"#version 300 es
precision highp float;
in vec2 vTexCoord;
in vec4 vColor;
uniform sampler2D _MainTex;
out vec4 fragColor;
void main()
{
    fragColor = texture(_MainTex, vTexCoord) * vColor;
}";

        private readonly int _jsHandle_projectionLocation;
        private readonly int _jsHandle_textureLocation;
        private readonly WebGL_VAO_2D_GpuInstance _vao;

        public override int Capacity { get; protected set; }

        internal WebGL_ShaderProgram_2D_GpuInstance(string? fragmentSource, int capacity)
            : base(VertexSource,
                   string.IsNullOrWhiteSpace(fragmentSource) ? DefaultFragmentSource : fragmentSource!,
                   "实例化着色器")
        {
            _vao = WebGL_SharedVAOSet.Get2DGpuInstance(capacity > 0 ? capacity : 256);
            Capacity = _vao.Capacity;

            _jsHandle_projectionLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "uProjection");
            _jsHandle_textureLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "_MainTex");
        }

        public override void Draw2D_GpuInstance(in Matrix4x4 transform, Span<GpuInstance> instances, int count, Texture2D texture)
        {
            if (count <= 0) return;

            JSBind_WEBGL20.UseProgram(_jsHandle_program);

            if (_jsHandle_projectionLocation != 0)
                JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_projectionLocation, JSBind_WEBGL20.NO_TRANSPOSE, Unsafe.AsRef(in transform).GetSpan());
            // 精灵纹理固定在 0 号单元（与 SpriteBatch / 自定义程序一致）。
            if (_jsHandle_textureLocation != 0)
            {
                JSBind_WEBGL20.Uniform1i(_jsHandle_textureLocation, 0);
            }

            // UV 矩形与逐实例矩阵都不走 uniform：它们随实例数据一起进缓冲（GpuInstance.UvRect / ObjectToWorld），
            // 所以同一个 draw 里每个实例都能取纹理的不同子区域、各有自己的变换。
            _vao.EnsureCapacity(count);
            Capacity = _vao.Capacity;
            WebGL_SharedVAOSet.Bind(_vao);
            _vao.BindInstanceBuffer();
            JSBind_WEBGL20.BufferSubData(
                JSBind_WEBGL20.ARRAY_BUFFER, 0,
                MemoryMarshal.AsBytes(instances.Slice(0, count)));
            _vao.DrawInstanced(count);
        }

        public override void Dispose()
        {
            if (isDisposed) return;
            // VAO 由 WebGL_SharedVAOSet 共享持有，统一在后端 Dispose 时释放；这里只释放本程序。
            base.Dispose();
        }
    }
}
