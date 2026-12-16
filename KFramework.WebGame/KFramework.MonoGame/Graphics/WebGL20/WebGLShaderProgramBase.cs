using System.Numerics;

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
    public abstract partial class WebGLShaderProgramBase : IShaderProgram, IDisposable
    {
        protected bool isDisposed;
        public readonly int _jsHandle_program;
        internal readonly WebGl20Backend.ShaderUniformApplier Properties;
        /// <summary>本程序唯一的 uniform 属性表：固定 uniform、材质、Block 合并于此，按 bDirty 决定是否下发。</summary>
        internal readonly ShaderProperties mUniformProperties;
        /// <summary>
        /// 当前已绑定的 GLSL program 句柄（WebGL 是全局状态，所有程序实例共享）。
        /// -1 表示尚未绑定任何程序，确保第一次调用一定切换。
        /// </summary>
        private static int s_currentProgramHandle = -1;

        /// <summary>批次全局采样器（来自 BatchParam），Apply 时记住，供 ApplyMainTexture 回退。</summary>
        protected SamplerState MaterialSampler = SamplerState.Point;

        protected WebGLShaderProgramBase(string vertexSource, string fragmentSource, string label)
        {
            _jsHandle_program = WebGL_ShaderFunc.CreateProgram(vertexSource, fragmentSource, label);
            Properties = new WebGl20Backend.ShaderUniformApplier(_jsHandle_program);
            mUniformProperties = new ShaderProperties();
        }
        
        //使用这个Shader程序
        public void BindProgram()
        {
            JSBind_WEBGL20.UseProgram(_jsHandle_program);
        }

    }
}
