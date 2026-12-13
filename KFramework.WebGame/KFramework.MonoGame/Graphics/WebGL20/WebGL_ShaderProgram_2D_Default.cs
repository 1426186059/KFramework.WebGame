namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2D 的默认着色器程序（GLSL ES 3.00）：SpriteBatch 未指定自定义 Effect 时用它。
    /// 顶点为 位置(float4)+颜色+UV，片元做一次纹理采样与颜色相乘。
    /// <para>
    /// 自持有精灵 VAO + VBO + IBO（<see cref="CreateVAOLayout"/>）：绘制走 <c>DrawUserIndexedPrimitives</c> 时
    /// 由后端绑本程序的 VAO。Custom / ShaderEffect 没有自己的 VAO，顶点布局与本程序相同，复用本 VAO 的属性状态。
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Default : WebGLShaderProgramBase
    {
        private const string VertexSource = """
            #version 300 es
            // 顶点输入对齐 Unity 精灵着色器的 appdata_t：aPosition ↔ float4 vertex : POSITION，
            // aColor ↔ float4 color : COLOR，aTexCoord ↔ float2 texcoord : TEXCOORD0。
            // 声明顺序必须与 CreateVAOLayout 的槽位顺序一致（位置 → 颜色 → UV）。
            in vec4 aPosition;
            in vec4 aColor;
            in vec2 aTexCoord;

            uniform mat4 uProjection;

            // ---- 顶点 → 片元的 varying 接口 ----
            // 【契约】本引擎所有顶点源（本文件 / WebGL_ShaderProgram_2D_Custom / _Instanced / _Urp）
            // 必须声明完全相同的一组 varying，否则同一份片元源码换条路就编不过
            //（典型报错：FRAGMENT varying vInstanceID does not match any VERTEX varying）。
            // 这条契约就是 Unity 用一个 shader 兼顾传统与实例化的等价物：那边靠宏切换顶点输入，
            // 这边靠"接口固定、数据来源不同"——片元永远看到同一组名字。
            out vec2 vTexCoord;
            out vec4 vColor;
            // UNITY_VERTEX_INPUT_INSTANCE_ID 在 GLSL 里的等价物：实例号是内置输入，不占顶点布局。
            // 非实例化绘制里 gl_InstanceID 恒为 0。片元着色器要用它的话，声明 flat in int vInstanceID; 即可。
            flat out int vInstanceID;

            void main()
            {
                // 位置自带 w = 1，直接就是裁剪空间齐次坐标（照 D3D9 的 XYZRHW）。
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

        /// <summary>精灵顶点缓冲容量（MaxBatchSize 个四边形），供后端上传前校验。</summary>
        internal const int SpriteVertexBufferCapacity = GraphicsDevice.MaxBatchSize * 4 * VertexPositionColorTexture.SizeInBytes;
        internal const int SpriteIndexBufferCapacity = GraphicsDevice.MaxBatchSize * 6 * sizeof(ushort);

        internal readonly int PositionLocation;
        internal readonly int TexCoordLocation;
        internal readonly int ColorLocation;

        internal int ProgramHandle => _jsHandle_program;

        // 在 CreateVAOLayout() 里赋值（非构造函数体），所以不能 readonly。
        private int _jsHandle_vertexArray;
        private int _jsHandle_vertexBuffer;
        private int _jsHandle_indexBuffer;

        internal WebGL_ShaderProgram_2D_Default()
            : base(VertexSource, FragmentSource, "着色器")
        {
            PositionLocation = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, "aPosition");
            TexCoordLocation = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, "aTexCoord");
            ColorLocation = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, "aColor");

            CreateVAOLayout();
        }

        /// <summary>
        /// 创建并配置本程序自己的精灵 VAO 布局：动态顶点缓冲 + 静态索引缓冲 + aPosition/aColor/aTexCoord 属性。
        /// 顺序约束与 <see cref="WebGL_ShaderProgram_2D_Full.CreateVAOLayout"/> 相同：先建绑 VAO，
        /// 再绑 ARRAY_BUFFER 分配容量，再配属性（vertexAttribPointer 捕获当前 ARRAY_BUFFER），
        /// ELEMENT_ARRAY_BUFFER 在 VAO 已绑定时绑（记进自己 VAO），最后解绑。
        /// </summary>
        protected override void CreateVAOLayout()
        {
            _jsHandle_vertexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_indexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_vertexArray = JSBind_WEBGL20.CreateVertexArray();

            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER, SpriteVertexBufferCapacity, JSBind_WEBGL20.DYNAMIC_DRAW);

            int stride = VertexPositionColorTexture.SizeInBytes;
            BindVertexAttribute("aPosition", 4, JSBind_WEBGL20.FLOAT, false, stride, 0);
            BindVertexAttribute("aColor", 4, JSBind_WEBGL20.UNSIGNED_BYTE, true, stride, 16);
            BindVertexAttribute("aTexCoord", 2, JSBind_WEBGL20.FLOAT, false, stride, 20);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER,
                BuildQuadIndices(GraphicsDevice.MaxBatchSize), JSBind_WEBGL20.STATIC_DRAW);

            JSBind_WEBGL20.BindVertexArray(0);
        }

        /// <summary>
        /// 把一段精灵顶点上传到本程序的 VBO 并发起索引绘制（照 MonoGame 的 DrawUserIndexedPrimitives）。
        /// 索引来自 CreateVAOLayout 里建好的静态 ELEMENT_ARRAY_BUFFER（已绑进本 VAO）。
        /// <para>
        /// 索引缓冲存的是 [0, MaxBatchSize*4) 的绝对下标：第 i 个四边形占 6 个索引，起始字节 i*6*2。
        /// 因此把本批顶点（从 start 顶点起）上传到 VBO 的 start*SizeInBytes 处，
        /// 并让 DrawElements 从 (start/4)*6*2 字节处读索引，即可精确引用本批顶点 ——
        /// 多纹理切批后后面的 run 不会串到前一批的几何。
        /// </para>
        /// </summary>
        internal void DrawUserIndexedPrimitives(VertexPositionColorTexture[] vertices, int start, int end)
        {
            int vRun = end - start;
            if (vRun <= 0)
            {
                return;
            }

            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferSubData(
                JSBind_WEBGL20.ARRAY_BUFFER, 
                start * VertexPositionColorTexture.SizeInBytes,
                System.Runtime.InteropServices.MemoryMarshal.AsBytes(vertices.AsSpan(start, vRun)));

            JSBind_WEBGL20.DrawElements(
                JSBind_WEBGL20.TRIANGLES, 
                vRun / 4 * 6,
                JSBind_WEBGL20.UNSIGNED_SHORT, 
                (start / 4) * 6 * 2);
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
            return System.Runtime.InteropServices.MemoryMarshal.AsBytes(indices.AsSpan()).ToArray();
        }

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
