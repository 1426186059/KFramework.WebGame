namespace KFramework.MonoGame
{
    // WebGL VAO 共享集合：每种顶点布局全局只建一份，同类 Shader 复用。
    internal static class WebGL_SharedVAOSet
    {
        private static WebGL_VAO_Base? Current;
        private static WebGL_VAO_2D? _shared2D;
        private static WebGL_VAO_3D? _shared3D;
        private static WebGL_VAO_2D_URP? _sharedUrp;
        private static WebGL_VAO_2D_GpuInstance? _sharedGpuInstance;

        public static WebGL_VAO_2D Get2D()
        {
            return _shared2D ??= new WebGL_VAO_2D();
        }

        public static WebGL_VAO_3D Get3D()
        {
            return _shared3D ??= new WebGL_VAO_3D();
        }

        public static WebGL_VAO_2D_URP Get2DURP()
        {
            return _sharedUrp ??= new WebGL_VAO_2D_URP();
        }

        public static WebGL_VAO_2D_GpuInstance Get2DGpuInstance(int capacity)
        {
            WebGL_VAO_2D_GpuInstance vao = _sharedGpuInstance ??= new WebGL_VAO_2D_GpuInstance(capacity);
            vao.EnsureCapacity(capacity);
            return vao;
        }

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
        public static void Dispose()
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
