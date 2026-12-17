using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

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
    ///   <item><term>本类（SRP Batcher 式）</term><description>逐物体数据放 <b>uniform buffer</b>：整段一次性上传，
    ///   之后每个物体只 <c>bindBufferRange</c> 换个偏移 + <c>drawElements</c>；材质常量进另一个常驻缓冲，材质不变就一次都不传。
    ///   优势是不受顶点属性格式限制（凑不齐的槽、矩阵/整型/更多分量都能放）；代价是 DrawCall 仍是每物体一次。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// <b>两个容易踩的硬约束</b>（都在这里处理掉了）：
    /// <list type="number">
    ///   <item><description>GLSL ES 3.00 的 uniform block 没有 <c>layout(binding = N)</c>，绑定点必须用
    ///   <c>glUniformBlockBinding</c> 显式指定（见构造函数）。</description></item>
    ///   <item><description><c>bindBufferRange</c> 的偏移必须是 <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 的整数倍
    ///   （常见 256），所以每条记录按该值向上取整占位，C# 侧先把记录摆到对齐后的位置上，再整段一次上传。</description></item>
    /// </list>
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Urp : WebGLShaderProgramBase
    {
        /// <summary>逐物体常量块的绑定点（顶点着色器里的 <c>UnityPerDraw</c>）。</summary>
        private const int PerDrawBindingPoint = 0;

        /// <summary>逐材质常量块的绑定点（片元着色器里的 <c>UnityPerMaterial</c>）。</summary>
        private const int PerMaterialBindingPoint = 1;

        /// <summary>逐物体缓冲的初始容量（不够会自动增长，故只是个起步值）。</summary>
        private const int InitialCapacity = 256;

        /// <summary>逐材质常量块的字节数（std140：一个 vec4）。</summary>
        private const int MaterialBlockBytes = 16;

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

        // UBO 不属于 VAO 状态，仍由每个 URP 程序自己持有；单位四边形 VAO 由 WebGL_SharedVAOSet 全局共享。
        private int _jsHandle_perDrawBuffer;
        private int _jsHandle_materialBuffer;

        private readonly WebGL_VAO_2D_URP _vao;

        /// <summary>每条逐物体记录的实际占位（96 向上取整到 <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c>）。</summary>
        private readonly int _stride;

        /// <summary>逐物体常量的上传暂存（按 <see cref="_stride"/> 摆位，整段一次上传）；容量不够时整块换新。</summary>
        private byte[] _staging;

        /// <summary>上一次真正上传过的逐物体字节；整段一致时跳过 BufferSubData。</summary>
        private byte[] _uploadedStaging;
        private int _uploadedPerDrawBytes = -1;

        /// <summary>逐材质常量块上一次上传的颜色（UBO 是逐程序持有的，故可跨批次去重）。</summary>
        private Vector4 _uploadedMaterialColor;
        private bool _materialUploaded;

        /// <summary>逐材质常量的上传暂存。</summary>
        private readonly byte[] _materialBytes = new byte[MaterialBlockBytes];

        /// <summary>逐材质常量块按对齐取整后的字节数（<c>bindBufferRange</c> 的 size 用它，稳妥些）。</summary>
        private readonly int _materialSize;

        /// <summary>逐物体缓冲当前能放的物体数（不够就按 2 倍增长，调用方不需要关心）。</summary>
        public override int Capacity { get; protected set; }

        internal WebGL_ShaderProgram_2D_Urp(string? fragmentSource)
            : base(VertexSource,
                   string.IsNullOrWhiteSpace(fragmentSource) ? DefaultFragmentSource : fragmentSource!,
                   "URP 着色器")
        {
            Capacity = InitialCapacity;
            _vao = WebGL_SharedVAOSet.Get2DURP();

            // GLSL ES 3.00 的 uniform block 没有 layout(binding = N)：绑定点必须显式指定（一次即可）。
            int perDrawBlock = JSBind_WEBGL20.GetUniformBlockIndex(_jsHandle_program, "UnityPerDraw");
            int perMaterialBlock = JSBind_WEBGL20.GetUniformBlockIndex(_jsHandle_program, "UnityPerMaterial");
            if (perDrawBlock == JSBind_WEBGL20.INVALID_INDEX || perMaterialBlock == JSBind_WEBGL20.INVALID_INDEX)
                throw new InvalidOperationException(
                    "URP 着色器里找不到 uniform block（需要 UnityPerDraw 与 UnityPerMaterial）：检查顶点 / 片元源码。");

            JSBind_WEBGL20.UniformBlockBinding(_jsHandle_program, perDrawBlock, PerDrawBindingPoint);
            JSBind_WEBGL20.UniformBlockBinding(_jsHandle_program, perMaterialBlock, PerMaterialBindingPoint);

            // 对齐要求：bindBufferRange 的偏移必须是 UNIFORM_BUFFER_OFFSET_ALIGNMENT 的整数倍。
            int alignment = JSBind_WEBGL20.GetParameterInt(JSBind_WEBGL20.UNIFORM_BUFFER_OFFSET_ALIGNMENT);
            if (alignment <= 0) alignment = 256;   // 实现没给就按最常见的 256 保守处理
            _stride = WebGL_ShaderFunc.AlignUp(UrpDrawData.SizeInBytes, alignment);
            _materialSize = WebGL_ShaderFunc.AlignUp(MaterialBlockBytes, alignment);
            _staging = new byte[Capacity * _stride];
            _uploadedStaging = new byte[_staging.Length];

            // UBO 逐程序持有：顶点缓冲/索引/VAO 已在 WebGL_VAO_Urp 里建好并复用。
            _jsHandle_perDrawBuffer = JSBind_WEBGL20.CreateBuffer();
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.UNIFORM_BUFFER, _jsHandle_perDrawBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, Capacity * _stride, JSBind_WEBGL20.DYNAMIC_DRAW);
            _jsHandle_materialBuffer = JSBind_WEBGL20.CreateBuffer();
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.UNIFORM_BUFFER, _jsHandle_materialBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, _materialSize, JSBind_WEBGL20.DYNAMIC_DRAW);

            // 打一条诊断日志：UBO 的绑定点与对齐要求（出问题时这是第一手线索）。
            PrintTool.Log($"[WebGL_ShaderProgram_2D_Urp] block: perDraw={perDrawBlock}@{PerDrawBindingPoint} " +
                          $"perMaterial={perMaterialBlock}@{PerMaterialBindingPoint} | " +
                          $"offsetAlignment={alignment} → 每条记录占位 {_stride} 字节（数据 {UrpDrawData.SizeInBytes} 字节）| capacity={Capacity}");
        }

        public override int Draw2D_URP(
            in Matrix4x4 projection, 
            Span<UrpDrawData> draws, 
            int count,
            Texture2D texture, 
            in Vector4 materialColor, 
            bool uploadMaterial)
        {
            if (count <= 0) return 0;

            // 逐帧数据：一段只设一次（不是逐物体）。
            ApplyUniformMatrix("uProjection", projection);
            ApplyMainTexture(texture);

            // 逐材质常量：调用方标记变化且 Shader 侧确认值也变了才上传（SRP Batcher 的常驻常量缓冲）。
            if (uploadMaterial && (!_materialUploaded || materialColor != _uploadedMaterialColor))
            {
                UploadMaterial(materialColor);
                _materialUploaded = true;
                _uploadedMaterialColor = materialColor;
            }
            UploadPerDraw(draws, count);

            WebGL_SharedVAOSet.Bind(_vao);

            for (int i = 0; i < count; i++)
            {
                // 【核心】换物体 = 只改这一次绑定：不上传数据、不设 uniform、不切程序。
                JSBind_WEBGL20.BindBufferRange(
                    JSBind_WEBGL20.UNIFORM_BUFFER, 
                    PerDrawBindingPoint,
                    _jsHandle_perDrawBuffer, 
                    i * _stride, 
                    _stride);

                _vao.DrawQuad();
            }

            return count;
        }

        /// <summary>
        /// 上传整段逐物体常量：记录本来是 96 字节紧排的，而每条必须摆到 <c>i × _stride</c>（对齐后），
        /// 所以在暂存里逐条搬到位，再整段一次 <c>bufferSubData</c> —— 绝不逐物体上传；
        /// 与上次上传字节完全一致时整段跳过。
        /// </summary>
        private void UploadPerDraw(Span<UrpDrawData> draws, int count)
        {
            EnsureCapacity(count);

            Span<byte> packed = MemoryMarshal.AsBytes(draws.Slice(0, count));
            Span<byte> staging = _staging;

            for (int i = 0; i < count; i++)
                packed.Slice(i * UrpDrawData.SizeInBytes, UrpDrawData.SizeInBytes)
                      .CopyTo(staging.Slice(i * _stride, UrpDrawData.SizeInBytes));

            int byteCount = count * _stride;
            Span<byte> active = staging.Slice(0, byteCount);
            if (_uploadedPerDrawBytes == byteCount
                && active.SequenceEqual(_uploadedStaging.AsSpan(0, byteCount)))
            {
                return;
            }

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.UNIFORM_BUFFER, _jsHandle_perDrawBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, 0, active);
            active.CopyTo(_uploadedStaging);
            _uploadedPerDrawBytes = byteCount;
        }

        /// <summary>
        /// 确保逐物体缓冲放得下 <paramref name="count"/> 条记录，不够就按 2 倍增长（摊还 O(1)）。
        /// 缓冲重分配是安全的：每个物体在绘制时都会现做一次 <c>bindBufferRange</c>，不存在"记住旧缓冲"的状态。
        /// </summary>
        private void EnsureCapacity(int count)
        {
            if (count <= Capacity) return;

            Capacity = Math.Max(count, Capacity * 2);
            _staging = new byte[Capacity * _stride];
            // 底层 UBO 已重新分配，上传镜像作废，下一次必须整段重传。
            _uploadedStaging = new byte[_staging.Length];
            _uploadedPerDrawBytes = -1;

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.UNIFORM_BUFFER, _jsHandle_perDrawBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.UNIFORM_BUFFER, Capacity * _stride, JSBind_WEBGL20.DYNAMIC_DRAW);
        }

        /// <summary>上传逐材质常量并绑定到它的绑定点。</summary>
        private void UploadMaterial(in Vector4 color)
        {
            Span<byte> staging = _materialBytes;
            BinaryPrimitives.WriteSingleLittleEndian(staging[..4], color.X);
            BinaryPrimitives.WriteSingleLittleEndian(staging.Slice(4, 4), color.Y);
            BinaryPrimitives.WriteSingleLittleEndian(staging.Slice(8, 4), color.Z);
            BinaryPrimitives.WriteSingleLittleEndian(staging.Slice(12, 4), color.W);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.UNIFORM_BUFFER, _jsHandle_materialBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.UNIFORM_BUFFER, 0, staging);
            JSBind_WEBGL20.BindBufferRange(JSBind_WEBGL20.UNIFORM_BUFFER, PerMaterialBindingPoint,
                                           _jsHandle_materialBuffer, 0, _materialSize);
        }

        public override void Dispose()
        {
            if (isDisposed) return;
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_perDrawBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_materialBuffer);
            // VAO 由 WebGL_SharedVAOSet 共享持有，统一在后端 Dispose 时释放；这里只释放本程序的 UBO 与 program。
            base.Dispose();
        }
    }
}
