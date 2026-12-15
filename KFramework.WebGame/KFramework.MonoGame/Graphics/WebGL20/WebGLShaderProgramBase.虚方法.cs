namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 着色器程序的公共虚基类：持有 GLSL program 与通用材质属性应用器，
    /// 提供 <see cref="IShaderProgram"/> 标记之外所有 WebGL 程序共用的操作。
    /// <para>
    /// 默认程序 / 自定义程序只重写 <see cref="IsAnimated"/>；实例化 / URP 程序重写
    /// <see cref="Capacity"/> / <see cref="Draw2D_GpuInstance"/> / <see cref="Draw2D_URP"/>；其余走基类默认实现。
    /// </para>
    /// </summary>
    public abstract partial class WebGLShaderProgramBase
    {
        public virtual void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;
            JSBind_WEBGL20.DeleteProgram(_jsHandle_program);
        }
    }
}
