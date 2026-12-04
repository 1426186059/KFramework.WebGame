namespace KFramework.MonoGame
{
    /// <summary>
    /// 所有 GPU 资源的基类（照 MonoGame 的 GraphicsResource）。
    /// 持有所属 GraphicsDevice，提供 Name/Tag 与标准的 Dispose 模式。
    /// </summary>
    public abstract class GraphicsResource : IDisposable
    {
        internal GraphicsDevice? graphicsDevice;

        /// <summary>创建该资源的 GraphicsDevice（照 MonoGame）。</summary>
        public GraphicsDevice GraphicsDevice => graphicsDevice!;

        /// <summary>调试用名称（照 MonoGame 的 GraphicsResource.Name）。</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>用户自定义附加对象（照 MonoGame 的 GraphicsResource.Tag）。</summary>
        public object? Tag { get; set; }

        /// <summary>资源是否已释放（照 MonoGame 的 GraphicsResource.IsDisposed）。</summary>
        public bool IsDisposed { get; protected set; }

        //对象内存由 GC 在对象不可达后自动回收，你无法也无需手动“销毁”它。
        //终结器（析构函数） 只是 GC 在回收内存前的一个可选回调，用于释放文件句柄、数据库连接、原生内存等非托管资源。
        //不调用 终结器，对象照样会被 GC 回收
        ~GraphicsResource()
        {
            Dispose(false);
        }

        /// <summary>
        /// 主动释放资源（标准 Dispose 模式）。调用 <see cref="Dispose(bool)"/>(true) 后
        /// 用 <see cref="GC.SuppressFinalize"/> 告诉 GC"别再跑析构了"，避免同一资源释放两遍。
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
        }

        //disposing: 上层逻辑主动释放资源
        protected virtual void Dispose(bool disposing)
        {
            if(IsDisposed) return;
            IsDisposed = true;

            if (disposing)
            {
                GC.SuppressFinalize(this);
            }
        }

        /// <summary>设备重置时调用；WebGL 后端无需重建资源，这里为空实现（保持与官方同名 API）。</summary>
        protected void GraphicsDeviceResetting() { }
    }
}
