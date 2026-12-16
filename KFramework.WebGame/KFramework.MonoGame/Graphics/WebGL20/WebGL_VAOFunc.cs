using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace KFramework.MonoGame
{
    internal static class WebGL_VAO_Func
    {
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
    }
}
