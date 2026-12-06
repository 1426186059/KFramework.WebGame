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
        protected static int AlignUp(int value, int alignment)
        {
            return alignment <= 1 ? value : (value + alignment - 1) / alignment * alignment;
        }

        protected void BindVertexAttribute(
            string name,
            int size,
            int type,
            bool normalized,
            int stride,
            int offset,
            int divisor = 0)
        {
            //这里返回的不是 js handle 而是 数字 int
            int _location = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, name);
            if (_location < 0)
            {
                return;
            }

            JSBind_WEBGL20.EnableVertexAttribArray(_location);
            JSBind_WEBGL20.VertexAttribPointer(_location, size, type, normalized, stride, offset);
            JSBind_WEBGL20.VertexAttribDivisor(_location, divisor);
        }

        /// <summary>
        /// 单个顶点属性槽位包含的分量数量，规范明确规定它必须是 1、2、3 或 4。
        /// 传 16 会触发 INVALID_VALUE 错误，数据根本绑不上去。
        /// 绑定 <c>mat4</c> 属性：GLSL 的矩阵属性占 4 个【连续】槽位（一列一个 vec4），
        /// <c>GetAttribLocation</c> 返回的是第 0 列的槽位，故四列都要各自配指针与实例步长。
        /// </summary>
        protected void BindMatrixAttribute(string name, int stride, int offset, int divisor)
        {
            int location = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, name);
            if (location < 0) return;
            for (int column = 0; column < 4; column++)
            {
                int slot = location + column;
                int columnOffset = offset + column * 4 * sizeof(float);

                JSBind_WEBGL20.EnableVertexAttribArray(slot);
                JSBind_WEBGL20.VertexAttribPointer(slot, 4, JSBind_WEBGL20.FLOAT, false, stride, columnOffset);
                JSBind_WEBGL20.VertexAttribDivisor(slot, divisor);
            }
        }

    }
}
