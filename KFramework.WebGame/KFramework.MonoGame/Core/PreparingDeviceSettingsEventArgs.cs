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
        /// <param name="runtimeSetting">当前运行期设置（可在事件里改写）。</param>
        public PreparingDeviceSettingsEventArgs(EngineRuntimeSetting runtimeSetting)
        {
            RuntimeSetting = runtimeSetting;
        }

        /// <summary>当前运行期设置（可在事件里改写其 <see cref="EngineRuntimeSetting.PresentationParameters"/>）。</summary>
        public EngineRuntimeSetting RuntimeSetting { get; }
    }
}
