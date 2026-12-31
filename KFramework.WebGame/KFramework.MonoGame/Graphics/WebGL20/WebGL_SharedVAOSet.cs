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

        public static WebGL_VAO_2D_GpuInstance Get2DGpuInstance()
        {
            return _sharedGpuInstance ??= new WebGL_VAO_2D_GpuInstance();
        }

        public static void Bind(WebGL_VAO_Base vao)
        {
            if (Current != vao)
            {
                Current = vao;
                Current.Bind();
            }
        }

        /// <summary>
        /// 非集合管理的 VAO（如 Cocos 合并 VB 的动态 VAO）直接改过 glBindVertexArray 后调用，
        /// 清掉缓存，避免后续 <see cref="Bind"/> 误以为共享 VAO 仍处于绑定状态而跳过切换。
        /// </summary>
        public static void Invalidate()
        {
            Current = null;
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
