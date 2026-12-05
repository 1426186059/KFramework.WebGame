using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 着色器程序的公共虚基类：持有 GLSL program 与通用材质属性应用器，
    /// 提供 <see cref="IShaderProgram"/> 标记之外所有 WebGL 程序共用的操作。
    /// <para>
    /// 默认程序 / 自定义程序只重写 <see cref="IsAnimated"/>；实例化 / URP 程序重写
    /// <see cref="Capacity"/> / <see cref="Draw"/> / <see cref="DrawSegment"/>；其余走基类默认实现。
    /// </para>
    /// </summary>
    internal abstract partial class WebGLShaderProgramBase
    {
        protected void BindVertexAttribute(
            string name,
            int size,
            int type,
            bool normalized,
            int stride,
            int offset)
        {
            int _jsHandle_location = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, name);
            if (_jsHandle_location <= 0)
            {
                return;
            }

            JSBind_WEBGL20.EnableVertexAttribArray(_jsHandle_location);
            JSBind_WEBGL20.VertexAttribPointer(_jsHandle_location, size, type, normalized, stride, offset);
        }
    }
}
