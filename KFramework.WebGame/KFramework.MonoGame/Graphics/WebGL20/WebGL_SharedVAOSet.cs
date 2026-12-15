namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL VAO 共享集合：每种顶点布局全局只建一份，同类 Shader 复用。
    /// <para>
    /// VAO 保存的是顶点属性状态与 VBO/IBO 句柄，与具体 GLSL program 无关；
    /// DrawRange / DrawMesh / DrawQuad / DrawInstanced 等绘制方法也定义在 VAO 里，
    /// Shader 只负责 UseProgram、设 uniform、绑纹理，再调用 VAO 的绘制方法。
    /// </para>
    /// <para>
    /// 生命周期由 WebGl20Backend 统一持有：后端 Dispose 时调用 <see cref="Dispose"/> 一次性释放；
    /// 单个 Shader 的 Dispose 不得释放 VAO（其它 Shader 还在用）。释放后置空引用，
    /// 下次取用时重建，以适配上下文重建场景。
    /// </para>
    /// </summary>
    internal static class WebGL_SharedVAOSet
    {
        private static WebGL_VAO_2D? _shared2D;
        private static WebGL_VAO_3D? _shared3D;
        private static WebGL_VAO_2D_URP? _sharedUrp;
        private static WebGL_VAO_2D_GpuInstance? _sharedGpuInstance;

        /// <summary>取共享的 2D 精灵 VAO（默认 / 完整 2D 程序复用）。</summary>
        internal static WebGL_VAO_2D Get2D() => _shared2D ??= new WebGL_VAO_2D();

        /// <summary>取共享的 3D 网格 VAO。</summary>
        internal static WebGL_VAO_3D Get3D() => _shared3D ??= new WebGL_VAO_3D();

        /// <summary>取共享的 URP 单位四边形 VAO（所有 URP 程序复用）。</summary>
        internal static WebGL_VAO_2D_URP Get2DURP() => _sharedUrp ??= new WebGL_VAO_2D_URP();

        /// <summary>取共享的 GPU 实例 VAO（所有实例化程序复用），并保证放得下 capacity 条实例。</summary>
        internal static WebGL_VAO_2D_GpuInstance Get2DGpuInstance(int capacity)
        {
            WebGL_VAO_2D_GpuInstance vao = _sharedGpuInstance ??= new WebGL_VAO_2D_GpuInstance(capacity);
            vao.EnsureCapacity(capacity);
            return vao;
        }

        private static WebGL_VAO_Base? Current;

        public static void Bind(WebGL_VAO_Base vao)
        {
            if (Current != vao)
            {
                Current = vao;
                Current.Bind();
            }
        }

        public static void UnBind(WebGL_VAO_Base vao)
        {
            if (Current != null)
            {
                Current.UnBind();
                Current = null;
            }
        }

        /// <summary>释放全部共享 VAO 并清空引用，以便下次取用时重建。</summary>
        internal static void Dispose()
        {
            _shared2D?.Dispose();
            _shared3D?.Dispose();
            _sharedUrp?.Dispose();
            _sharedGpuInstance?.Dispose();
            _shared2D = null;
            _shared3D = null;
            _sharedUrp = null;
            _sharedGpuInstance = null;
            Current = null;
        }
    }
}
