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
        /// <summary>
        /// 创建并配置本程序自己的 VAO 布局（VAO + VBO/IBO + 顶点属性）。
        /// <para>
        /// 默认空实现 = 不建 VAO，绘制时复用 WebGl20Backend 的共享精灵 VAO
        /// （<see cref="WebGL_ShaderProgram_2D_Default"/> / <see cref="WebGL_ShaderProgram_2D_Custom"/> / ShaderEffect）。
        /// 自带 VAO 的程序（Full / URP / Instanced / 3D）重写本方法，并在<b>自己的构造函数末尾</b>调用它 ——
        /// 不能放到基类构造里做构造期虚调用：URP/Instanced 的布局依赖子类构造里先算好的 Capacity / _stride 等字段。
        /// </para>
        /// </summary>
        protected virtual void CreateVAOLayout()
        {

        }

        public virtual void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;
            JSBind_WEBGL20.DeleteProgram(_jsHandle_program);
        }
    }
}
