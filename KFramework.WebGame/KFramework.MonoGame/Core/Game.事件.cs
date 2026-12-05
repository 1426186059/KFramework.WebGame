namespace KFramework.MonoGame
{
    /// <summary>
    /// Game 的设置部分：启动期设置 / 运行期设置、设备创建与设置应用。
    /// 其余主循环与生命周期见 <see cref="Game"/> 的另一个 partial。
    /// </summary>
    public partial class Game : IDisposable
    {
        /// <summary>收到画布尺寸事件：应用新尺寸，变了才通知 Window（与原先每帧同步的行为一致）。</summary>
        private void OnWindowSizeChanged()
        {
            if (GraphicsDevice.ApplyCanvasSize())
                Window.OnWindowSizeChanged();
        }

        private void OnWindowFocusChanged(bool bFocus)
        {
            Window.OnWindowFocusChanged(bFocus);
        }
    }
}
