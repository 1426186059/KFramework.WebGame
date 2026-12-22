using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Pikafish.WebClient2
{
    /// <summary>
    /// 占位主场景：后续按 xiangqiai.com 的对局界面移植。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        private SpriteFont _font = null!;

        public override Task LoadContentAsync()
        {
            _font = new SpriteFont(22f, "'Noto Sans SC', 'Microsoft YaHei', system-ui, sans-serif");
            return Task.CompletedTask;
        }

        public override void Draw()
        {
            SpriteBatch batch = KSceneMgr.SpriteBatch;
            batch.Begin();
            batch.DrawString(_font, "KFramework.Pikafish.WebClient2（待移植 xiangqiai.com 界面）",
                new Vector2(24f, 24f), new Color(90, 70, 50));
            batch.End();
        }
    }
}
