namespace KFramework.MonoGame
{
    /// <summary>
    /// 渲染目标贴图 内容保留策略（照 MonoGame 的 RenderTargetUsage）。
    /// 这里的绑定指的是把 RenderTarget 设置为当前渲染输出目标这个操作，
    /// 也就是 GPU 接下来画的像素都写进这块贴图里，而不是写进屏幕后备缓冲(back buffer)。
    public enum RenderTargetUsage
    {
        /// <summary>每次绑定都清空（XNA 兼容行为，也是默认值）。</summary>
        DiscardContents,

        /// <summary>绑定时保留上次绘制的内容（用于累积绘制 / 分帧叠加）。</summary>
        PreserveContents,

        /// <summary>由平台自行决定；本后端等同 <see cref="PreserveContents"/>。</summary>
        PlatformContents,
    }
}
