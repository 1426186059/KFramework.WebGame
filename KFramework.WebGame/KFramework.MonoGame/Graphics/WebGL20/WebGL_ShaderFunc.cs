namespace KFramework.MonoGame
{
    //WebGL Shader 通用静态方法
    internal static class WebGL_ShaderFunc
    {
        public static int CreateProgram(string vertexSource, string fragmentSource, string label)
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


        public static void BindVertexAttribute(
            int _jsHandle_program,
            string name, 
            int size, 
            int type, 
            bool normalized, 
            int stride, 
            int offset, 
            int divisor = 0)
        {
            int _location = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, name);
            if (_location < 0)
            {
                return;
            }

            BindAttribute(_location, size, type, normalized, stride, offset, divisor);
        }

        public static void BindAttribute(int location, int size, int type, bool normalized, int stride, int offset, int divisor)
        {
            JSBind_WEBGL20.EnableVertexAttribArray(location);
            JSBind_WEBGL20.VertexAttribPointer(location, size, type, normalized, stride, offset);
            JSBind_WEBGL20.VertexAttribDivisor(location, divisor);
        }

        public static void BindMatrixAttribute(int location, int stride, int offset, int divisor)
        {
            for (int i = 0; i < 4; i++)
            {
                BindAttribute(location + i, 4, JSBind_WEBGL20.FLOAT, false, stride, offset + i * 16, divisor);
            }
        }

        /// <summary>把字节数向上取整到 <paramref name="alignment"/> 的整数倍（不足补到下一格，已对齐则不变）。
        /// <paramref name="alignment"/> 来自运行时查询的 <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c>（实现相关，常见 256），
        /// 用于 <c>bindBufferRange</c> 的偏移 / 长度对齐。</summary>
        public static int AlignUp(int value, int alignment)
        {
            return alignment <= 1 ? value : (value + alignment - 1) / alignment * alignment;
        }
    }
}
