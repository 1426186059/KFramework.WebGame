using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— Shader 程序创建、顶点属性配置与 3D 网格程序。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        private WebGL_ShaderProgram_2D_Default _default2D = null!;

        // —— 3D 网格绘制路径（与 2D 精灵批次完全隔离，自带 MVP 顶点着色器 + 深度缓冲）——
        private WebGL_ShaderProgram_3D _mesh3D = null!;
        private int _jsHandle_meshVertexBuffer;
        private int _jsHandle_meshIndexBuffer;
        private int _jsHandle_meshVertexArray;
        private readonly byte[] _meshMatrixBuffer = new byte[16 * sizeof(float)];

        private const int MeshVertexBufferCapacity = 64 * 1024 * VertexPositionColorTexture.SizeInBytes;
        private const int MeshIndexBufferCapacity = 128 * 1024 * sizeof(ushort);

        /// <summary>
        /// 创建并链接一个 GLSL program：编译顶点/片元 → 附加 → 链接 → 校验 → 释放中间 shader。
        /// 所有 WebGL shader 程序共用本方法；<paramref name="label"/> 只用于错误信息（如 "URP 着色器"）。
        /// </summary>
        internal static int CreateProgram(string vertexSource, string fragmentSource, string label)
        {
            int _jsHandle_program = JSBind_WEBGL20.CreateProgram();
            int _jsHandle_vertexShader = CompileShader(JSBind_WEBGL20.VERTEX_SHADER, vertexSource, label);
            int _jsHandle_fragmentShader = CompileShader(JSBind_WEBGL20.FRAGMENT_SHADER, fragmentSource, label);

            JSBind_WEBGL20.AttachShader(_jsHandle_program, _jsHandle_vertexShader);
            JSBind_WEBGL20.AttachShader(_jsHandle_program, _jsHandle_fragmentShader);
            JSBind_WEBGL20.LinkProgram(_jsHandle_program);

            if (JSBind_WEBGL20.GetProgramParameter(_jsHandle_program, JSBind_WEBGL20.LINK_STATUS) == 0)
            {
                string log = JSBind_WEBGL20.GetProgramInfoLog(_jsHandle_program);
                JSBind_WEBGL20.DeleteProgram(_jsHandle_program);
                throw new InvalidOperationException($"{label}链接失败: {log}");
            }

            JSBind_WEBGL20.DeleteShader(_jsHandle_vertexShader);
            JSBind_WEBGL20.DeleteShader(_jsHandle_fragmentShader);
            return _jsHandle_program;
        }

        private static int CompileShader(int type, string source, string label)
        {
            int _jsHandle_shader = JSBind_WEBGL20.CreateShader(type);
            JSBind_WEBGL20.ShaderSource(_jsHandle_shader, source);
            JSBind_WEBGL20.CompileShader(_jsHandle_shader);
            if (JSBind_WEBGL20.GetShaderParameter(_jsHandle_shader, JSBind_WEBGL20.COMPILE_STATUS) == 0)
            {
                string log = JSBind_WEBGL20.GetShaderInfoLog(_jsHandle_shader);
                JSBind_WEBGL20.DeleteShader(_jsHandle_shader);
                throw new InvalidOperationException($"{label}编译失败: {log}");
            }
            return _jsHandle_shader;
        }

        public IShaderProgram CreateShaderProgram()
        {
            return _default2D;
        }

        public IShaderProgram CreateCustomShaderProgram(string vertexSource, string fragmentSource)
        {
            return new WebGL_ShaderProgram_2D_Custom(fragmentSource);
        }

        private static WebGLShaderProgramBase AsWebGL(IShaderProgram program)
        {
            return program as WebGLShaderProgramBase
                ?? throw new InvalidOperationException($"[webgl20] 期望 WebGL 着色器程序，实际是 {program?.GetType().Name ?? "null"}。");
        }

        public void ApplyProgram(IShaderProgram program, Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
            => AsWebGL(program).Apply(projection, material, block);

        public void ApplyMainTexture(IShaderProgram program, Texture2D texture)
            => AsWebGL(program).ApplyMainTexture(texture);

        public bool IsProgramAnimated(IShaderProgram program)
            => AsWebGL(program).IsAnimated;

        public int GetProgramCapacity(IShaderProgram program)
            => AsWebGL(program).Capacity;

        public void DrawGpuInstances(IShaderProgram program, in Matrix4x4 transform, Span<GpuInstance> instances, int count, Texture2D texture)
            => AsWebGL(program).Draw(transform, instances, count, texture);

        public int DrawUrpSegment(IShaderProgram program, in Matrix4x4 projection, Span<UrpDrawData> draws, int count,
                                  Texture2D texture, in Vector4 materialColor, bool uploadMaterial)
            => AsWebGL(program).DrawSegment(projection, draws, count, texture, materialColor, uploadMaterial);

        /// <summary>WebGL2 支持 SRP-Batcher 式的 UBO 绘制（uniform buffer + bindBufferRange）。</summary>
        public bool SupportsUrpBatching
        {
            get { return true; }
        }

        /// <summary>WebGL2 原生支持 GPU 实例化（drawElementsInstanced + vertexAttribDivisor）。</summary>
        public bool SupportsGpuInstancing
        {
            get { return true; }
        }

        /// <summary>创建 SRP-Batcher 式程序：逐物体缓冲按需增长，不需要容量参数。</summary>
        public IShaderProgram CreateUrpProgram(string? fragmentSource)
        {
            return new WebGL_ShaderProgram_2D_Urp(fragmentSource);
        }

        /// <summary>创建 GPU 实例化程序。</summary>
        public IShaderProgram CreateGpuInstanceProgram(string? fragmentSource, int capacity)
        {
            return new WebGL_ShaderProgram_2D_Instanced(fragmentSource, capacity);
        }

        private void ConfigureAttributes()
        {
            // 槽位顺序 = 顶点着色器的声明顺序（位置 → 颜色 → UV），
            // 与 VertexPositionColorTexture 的 28 字节布局（0 / 16 / 20）严格对应。
            // 三个顶点源（WebGL_ShaderProgram_2D_Default / WebGL_ShaderProgram_2D_Custom / ShaderEffect.DefaultVertexSource）必须同序声明：
            // 属性位置由链接期分配，顺序不一致就会拿到与这里配置的槽位不同的编号。
            int stride = VertexPositionColorTexture.SizeInBytes;
            if (_default2D.PositionLocation >= 0)
            {
                JSBind_WEBGL20.EnableVertexAttribArray(_default2D.PositionLocation);
                JSBind_WEBGL20.VertexAttribPointer(_default2D.PositionLocation, 4, JSBind_WEBGL20.FLOAT, false, stride, 0);
            }
            if (_default2D.ColorLocation >= 0)
            {
                JSBind_WEBGL20.EnableVertexAttribArray(_default2D.ColorLocation);
                JSBind_WEBGL20.VertexAttribPointer(_default2D.ColorLocation, 4, JSBind_WEBGL20.UNSIGNED_BYTE, true, stride, 16);
            }
            if (_default2D.TexCoordLocation >= 0)
            {
                JSBind_WEBGL20.EnableVertexAttribArray(_default2D.TexCoordLocation);
                JSBind_WEBGL20.VertexAttribPointer(_default2D.TexCoordLocation, 2, JSBind_WEBGL20.FLOAT, false, stride, 20);
            }
        }

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：上传顶点（position + 逐顶点 color + uv）与索引，
        /// 按 <paramref name="mvp"/> 投影并启用深度测试。与 2D 精灵批次完全隔离（独立程序 / 缓冲 / VAO）。
        /// 绘制前上层必须已把 <c>DepthStencilState</c> 设为启用深度（如 <c>DepthStencilState.Default</c>）。
        /// </summary>
        public void DrawPrimitives3D(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
        {
            if (vertices == null || vertices.Length == 0 || indices == null || indices.Length == 0) return;
            if (vertices.Length * VertexPositionColorTexture.SizeInBytes > MeshVertexBufferCapacity)
                throw new InvalidOperationException($"[webgl20] 3D 顶点超出容量（上限 {MeshVertexBufferCapacity / VertexPositionColorTexture.SizeInBytes} 个）。");
            if (indices.Length > MeshIndexBufferCapacity / sizeof(ushort))
                throw new InvalidOperationException($"[webgl20] 3D 索引超出容量（上限 {MeshIndexBufferCapacity / sizeof(ushort)} 个）。");

            JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);
            JSBind_WEBGL20.UseProgram(_mesh3D.ProgramHandle);
            if (_mesh3D._jsHandle_mvpLocation != 0)
            {
                WriteMeshMatrix(mvp, _meshMatrixBuffer);
                JSBind_WEBGL20.UniformMatrix4fv(_mesh3D._jsHandle_mvpLocation, 0, _meshMatrixBuffer);
            }
            if (_mesh3D._jsHandle_textureLocation != 0)
                JSBind_WEBGL20.Uniform1i(_mesh3D._jsHandle_textureLocation, 0);

            JSBind_WEBGL20.BindVertexArray(_jsHandle_meshVertexArray);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_meshVertexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ARRAY_BUFFER, 0, MemoryMarshal.AsBytes(vertices.AsSpan()));
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_meshIndexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, 0, MemoryMarshal.AsBytes(indices.AsSpan()));
            JSBind_WEBGL20.DrawElements(JSBind_WEBGL20.TRIANGLES, indices.Length, JSBind_WEBGL20.UNSIGNED_SHORT, 0);
        }

        private void BindMeshAttributes()
        {
            int stride = VertexPositionColorTexture.SizeInBytes;
            if (_mesh3D.PositionLocation >= 0)
            {
                JSBind_WEBGL20.EnableVertexAttribArray(_mesh3D.PositionLocation);
                JSBind_WEBGL20.VertexAttribPointer(_mesh3D.PositionLocation, 4, JSBind_WEBGL20.FLOAT, false, stride, 0);
            }
            if (_mesh3D.ColorLocation >= 0)
            {
                JSBind_WEBGL20.EnableVertexAttribArray(_mesh3D.ColorLocation);
                JSBind_WEBGL20.VertexAttribPointer(_mesh3D.ColorLocation, 4, JSBind_WEBGL20.UNSIGNED_BYTE, true, stride, 16);
            }
            if (_mesh3D.TexCoordLocation >= 0)
            {
                JSBind_WEBGL20.EnableVertexAttribArray(_mesh3D.TexCoordLocation);
                JSBind_WEBGL20.VertexAttribPointer(_mesh3D.TexCoordLocation, 2, JSBind_WEBGL20.FLOAT, false, stride, 20);
            }
        }

        private static void WriteMeshMatrix(in Matrix4x4 value, Span<byte> destination)
        {
            WriteSingle(destination, 0, value.M11); WriteSingle(destination, 1, value.M12);
            WriteSingle(destination, 2, value.M13); WriteSingle(destination, 3, value.M14);
            WriteSingle(destination, 4, value.M21); WriteSingle(destination, 5, value.M22);
            WriteSingle(destination, 6, value.M23); WriteSingle(destination, 7, value.M24);
            WriteSingle(destination, 8, value.M31); WriteSingle(destination, 9, value.M32);
            WriteSingle(destination, 10, value.M33); WriteSingle(destination, 11, value.M34);
            WriteSingle(destination, 12, value.M41); WriteSingle(destination, 13, value.M42);
            WriteSingle(destination, 14, value.M43); WriteSingle(destination, 15, value.M44);
        }

        private static void WriteSingle(Span<byte> destination, int index, float value)
        {
            BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(index * 4, 4), value);
        }
    }
}
