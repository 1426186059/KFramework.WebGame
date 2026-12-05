namespace KFramework.MonoGame
{
    /// <summary>
    /// <see cref="Game.PreparingDeviceSettings"/> 事件的参数。
    /// </summary>
    public class PreparingDeviceSettingsEventArgs : EventArgs
    {
        /// <summary>
        /// 创建事件实例。
        /// </summary>
        /// <param name="graphicsDeviceSetting">当前图形设置（可在事件里改写）。</param>
        public PreparingDeviceSettingsEventArgs(GraphicsDeviceSetting graphicsDeviceSetting)
        {
            GraphicsDeviceSetting = graphicsDeviceSetting;
        }

        /// <summary>当前图形设置（可在事件里改写其 <see cref="GraphicsDeviceSetting.PresentationParameters"/>）。</summary>
        public GraphicsDeviceSetting GraphicsDeviceSetting { get; }
    }
}
