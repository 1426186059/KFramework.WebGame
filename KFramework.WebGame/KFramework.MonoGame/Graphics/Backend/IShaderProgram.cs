namespace KFramework.MonoGame
{
    /// <summary>
    /// 着色器程序的<b>标记接口</b>：仅表示"这是一个后端着色器程序"，不定义任何方法。
    /// <para>
    /// 各后端有自己的抽象基类承载实际操作：WebGL = <see cref="WebGLShaderProgramBase"/>，
    /// WebGPU = <see cref="WebGPUShaderProgramBase"/>，Canvas2D = <see cref="Canvas2DShaderProgramBase"/>。
    /// 上层（<see cref="GraphicsDevice"/> / 各 Batch）通过 <see cref="IGraphicsBackend"/> 的转发方法调用它们，
    /// 不直接依赖具体后端类型。
    /// </para>
    /// </summary>
    public interface IShaderProgram : IDisposable
    {
    }
}
