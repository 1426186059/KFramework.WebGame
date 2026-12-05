using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 完整 2D 精灵着色器：自带 VAO + 顶点缓冲 + 索引缓冲，不复用 WebGl20Backend 的共享精灵 VAO。
    /// <para>
    /// 与 <see cref="WebGL_ShaderProgram_2D_Custom"/> 的区别：Custom 不建 VAO，靠共享 VAO 里
    /// ConfigureAttributes() 配好的槽位；本类自己 CreateVertexArray()，顶点属性按名字 GetAttribLocation
    /// 查出来后配进自己的 VAO，因此不依赖"三份顶点源码同序声明"那个隐式契约。
    /// </para>
    /// <para>
    /// 顶点布局与 SpriteBatch 一致（<see cref="VertexPositionColorTexture"/>，28 字节：
    /// 位置 FLOAT4@0 / 颜色 UNSIGNED_BYTE4 归一化@16 / UV FLOAT2@20）。
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Full : WebGLShaderProgramBase
    {
        private const string VertexSource = """
            #version 300 es
            // 顶点输入向前兼容 Unity 精灵着色器的 appdata_t。
            // 本类按名字查 location，顺序不与共享 VAO 绑定，但 varying 接口必须与其它程序一致。
            in vec4 aPosition;
            in vec4 aColor;
            in vec2 aTexCoord;

            uniform mat4 uProjection;

            out vec2 vTexCoord;
            out vec4 vColor;
            flat out int vInstanceID;

            void main()
            {
                gl_Position = uProjection * aPosition;
                vTexCoord = aTexCoord;
                vColor = aColor;
                vInstanceID = gl_InstanceID;
            }
            """;

        private const string FragmentSource = """
            #version 300 es
            precision highp float;

            in vec2 vTexCoord;
            in vec4 vColor;

            uniform sampler2D _MainTex;

            out vec4 fragColor;

            void main()
            {
                fragColor = texture(_MainTex, vTexCoord) * vColor;
            }
            """;

        /// <summary>与 WebGl20Backend 的共享精灵缓冲同容量：MaxBatchSize 个四边形。</summary>
        private const int MaxVertices = GraphicsDevice.MaxBatchSize * 4;

        // 在 BindConfigVAO() 里赋值（非构造函数体），所以不能 readonly。
        private int _jsHandle_vertexArray;
        private int _jsHandle_vertexBuffer;
        private int _jsHandle_indexBuffer;
        private readonly int _jsHandle_projectionLocation;
        private readonly int _jsHandle_textureLocation;
        private readonly byte[] _matrixBuffer = new byte[16 * sizeof(float)];

        internal int ProgramHandle => _jsHandle_program;

        internal WebGL_ShaderProgram_2D_Full()
            : base(VertexSource, FragmentSource, "完整 2D 着色器")
        {
            _jsHandle_projectionLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "uProjection");
            _jsHandle_textureLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "_MainTex");

            CreateVAOLayout();
        }

        /// <summary>
        /// 创建并配置本程序自己的 VAO（顶点数组对象）+ VBO + IBO。
        /// <para>
        /// VAO 像一个“插线板/配置文件”：记录每个属性槽位从哪个 buffer 取、怎么取（分量数、类型、是否归一化、stride、offset），
        /// 以及索引缓冲的绑定。配置好后，绘制时只要 BindVertexArray 一次就恢复全部状态。
        /// </para>
        /// <para>
        /// 顺序有两条硬约束，必须同时满足：
        /// 1. BindBuffer(ELEMENT_ARRAY_BUFFER, ibo) 必须在 BindVertexArray 之后 —— IBO 的绑定是记进【当前 VAO】的，
        ///    绑早了会记到默认 VAO（handle 0）里，自己的 VAO 就没有索引缓冲，DrawElements 会画空。
        /// 2. vertexAttribPointer（即 BindVertexAttribute）必须在 BindBuffer(ARRAY_BUFFER, vbo) 之后 ——
        ///    它会把【调用当下绑定的 ARRAY_BUFFER】捕获进属性状态，绑晚了属性就指向旧 buffer 或 null。
        /// ARRAY_BUFFER 本身是全局绑定、不属于 VAO，但为了让上面的捕获正确，仍在 VAO 绑定之后再绑它。
        /// </para>
        /// </summary>
        protected override void CreateVAOLayout()
        {
            // 先建 VAO 并绑定：接下来的 ELEMENT_ARRAY_BUFFER 绑定与属性配置才会记进它自己。
            _jsHandle_vertexArray = JSBind_WEBGL20.CreateVertexArray();
            //绑定使用 VAO 布局
            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray); 

            // 顶点缓冲：分配 MaxBatchSize 个四边形的容量。
            _jsHandle_vertexBuffer = JSBind_WEBGL20.CreateBuffer();
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER,
                MaxVertices * VertexPositionColorTexture.SizeInBytes, JSBind_WEBGL20.DYNAMIC_DRAW);

            // 属性配置：此时 ARRAY_BUFFER 绑的是自己的 VBO，vertexAttribPointer 会把它捕获进当前 VAO。
            BindVertexAttribute("aPosition", 4, JSBind_WEBGL20.FLOAT, false, VertexPositionColorTexture.SizeInBytes, 0);
            BindVertexAttribute("aColor", 4, JSBind_WEBGL20.UNSIGNED_BYTE, true, VertexPositionColorTexture.SizeInBytes, 16);
            BindVertexAttribute("aTexCoord", 2, JSBind_WEBGL20.FLOAT, false, VertexPositionColorTexture.SizeInBytes, 20);

            // 索引缓冲：绑定发生在 VAO 已绑定之后，记进自己的 VAO（不是默认 VAO）。
            _jsHandle_indexBuffer = JSBind_WEBGL20.CreateBuffer();
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER,
                BuildQuadIndices(GraphicsDevice.MaxBatchSize), JSBind_WEBGL20.STATIC_DRAW);

            // 收尾解绑，避免污染其它绘制路径。
            JSBind_WEBGL20.BindVertexArray(0);
        }

        /// <summary>
        /// 画一段精灵顶点：上传 [start, end) 到自己的 VBO，用自己的 VAO 与索引绘制。
        /// 索引缓冲存 MaxBatchSize 个四边形的绝对下标，与 WebGl20Backend.DrawUserIndexedPrimitives 同法。
        /// </summary>
        internal void DrawBatch(in Matrix4x4 projection, VertexPositionColorTexture[] vertices,
                                int start, int end, Texture2D texture)
        {
            if (vertices is null)
            {
                throw new ArgumentNullException(nameof(vertices));
            }
            if (start < 0 || end > vertices.Length || start > end)
            {
                throw new ArgumentOutOfRangeException(nameof(start),
                    $"顶点区间 [{start}, {end}) 越出数组范围 [0, {vertices.Length})。");
            }

            int vRun = end - start;
            if (vRun <= 0)
            {
                return;
            }

            // 索引缓冲建的是 MaxBatchSize 个四边形（每个 4 顶点 / 6 索引）的绝对下标，
            // 且 DrawElements 的索引起移按 (start / 4) 算，所以 start、vRun 都必须按 4 顶点对齐。
            if (start % 4 != 0 || vRun % 4 != 0)
            {
                throw new ArgumentException(
                    $"顶点区间 [{start}, {end}) 必须按 4 顶点（一个四边形）对齐，实际 start={start}, vRun={vRun}。",
                    nameof(start));
            }
            if (end > MaxVertices)
            {
                throw new InvalidOperationException(
                    $"本批顶点数 {end} 超出容量 {MaxVertices}（MaxBatchSize={GraphicsDevice.MaxBatchSize} 个四边形）。");
            }

            JSBind_WEBGL20.UseProgram(_jsHandle_program);

            if (_jsHandle_projectionLocation != 0)
            {
                WriteMatrix(projection, _matrixBuffer);
                JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_projectionLocation, 0, _matrixBuffer);
            }
            if (_jsHandle_textureLocation != 0)
            {
                JSBind_WEBGL20.Uniform1i(_jsHandle_textureLocation, 0);
            }

            JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);

            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ARRAY_BUFFER, start * VertexPositionColorTexture.SizeInBytes,
                MemoryMarshal.AsBytes(vertices.AsSpan(start, vRun)));
            JSBind_WEBGL20.DrawElements(JSBind_WEBGL20.TRIANGLES, vRun / 4 * 6,
                JSBind_WEBGL20.UNSIGNED_SHORT, (start / 4) * 6 * 2);
        }

        private static byte[] BuildQuadIndices(int batchSize)
        {
            ushort[] indices = new ushort[batchSize * 6];
            for (int i = 0; i < batchSize; i++)
            {
                int v = i * 4;
                int o = i * 6;
                indices[o + 0] = (ushort)(v + 0);
                indices[o + 1] = (ushort)(v + 1);
                indices[o + 2] = (ushort)(v + 2);
                indices[o + 3] = (ushort)(v + 1);
                indices[o + 4] = (ushort)(v + 3);
                indices[o + 5] = (ushort)(v + 2);
            }
            return MemoryMarshal.AsBytes(indices.AsSpan()).ToArray();
        }

        /// <summary>矩阵写法与其它 WebGL 程序一致（行主序直写 = GLSL 期望的列主序）。</summary>
        private static void WriteMatrix(in Matrix4x4 value, Span<byte> destination)
        {
            Write(destination, 0, value.M11); Write(destination, 1, value.M12);
            Write(destination, 2, value.M13); Write(destination, 3, value.M14);
            Write(destination, 4, value.M21); Write(destination, 5, value.M22);
            Write(destination, 6, value.M23); Write(destination, 7, value.M24);
            Write(destination, 8, value.M31); Write(destination, 9, value.M32);
            Write(destination, 10, value.M33); Write(destination, 11, value.M34);
            Write(destination, 12, value.M41); Write(destination, 13, value.M42);
            Write(destination, 14, value.M43); Write(destination, 15, value.M44);
        }

        private static void Write(Span<byte> destination, int index, float value)
            => BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(index * 4, 4), value);

        public override void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;

            JSBind_WEBGL20.DeleteBuffer(_jsHandle_vertexBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_indexBuffer);
            JSBind_WEBGL20.DeleteVertexArray(_jsHandle_vertexArray);
            JSBind_WEBGL20.DeleteProgram(_jsHandle_program);
        }
    }
}
