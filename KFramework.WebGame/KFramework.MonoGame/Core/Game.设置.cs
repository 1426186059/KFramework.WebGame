namespace KFramework.MonoGame
{
    /// <summary>
    /// Game 的设置部分：启动期设置 / 运行期设置、设备创建与设置应用。
    /// 其余主循环与生命周期见 <see cref="Game"/> 的另一个 partial。
    /// </summary>
    public partial class Game : IDisposable
    {
        /// <summary>启动期设置（后端 / 画布 / 抗锯齿）：构造时定下，之后只读。</summary>
        public EngineInitSetting EngineInitSetting { get; }

        /// <summary>
        /// 运行期设置（呈现参数 / 清屏色 / 时间步等）：Game 持有唯一实例，游戏中可直接改它的属性，
        /// 每帧的 TickFrame 读的就是它，改动立即生效。
        /// </summary>
        public EngineRuntimeSetting EngineRuntimeSetting { get; protected set; } = new();

        /// <summary>
        /// 把 <see cref="EngineRuntimeSetting"/> 当前值重新应用到设备。
        /// 改了呈现参数（格式 / 深度 / 限帧等）后调它生效；设备尚未建好时调用会直接返回，建完设备会自动应用一次。
        /// </summary>
        public void ApplyGraphicsSettings()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (GraphicsDevice is null)
            {
                return;
            }

            PresentationParameters presentationParameters = EngineRuntimeSetting.PresentationParameters;
            if (presentationParameters == null)
            {
               throw new InvalidOperationException("EngineRuntimeSetting.PresentationParameters 不能为 null。");
            }
            JSBind_GameUpdate.SetFrameInterval(presentationParameters.PresentationInterval.ToFramesPerPresent());
        }
    }
}
