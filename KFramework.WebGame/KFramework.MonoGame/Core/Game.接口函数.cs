namespace KFramework.MonoGame
{
    /// <summary>
    /// Game 的设置部分：启动期设置 / 运行期设置、设备创建与设置应用。
    /// 其余主循环与生命周期见 <see cref="Game"/> 的另一个 partial。
    /// </summary>
    public partial class Game : IDisposable
    {
        protected virtual void Initialize() { }
        protected virtual Task LoadContentAsync()
        {
            return Task.CompletedTask;
        }

        protected virtual void Update(GameTime gameTime) { }

        protected virtual void Draw(GameTime gameTime) { }
    }
}
