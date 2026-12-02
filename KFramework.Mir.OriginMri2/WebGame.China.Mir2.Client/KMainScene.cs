using KFramework.MonoGameExtend;
using System.Threading.Tasks;

namespace WebGame.Mir2.MonoGame.Client
{
    /// <summary>
    /// Mir2 主场景：CMain 的初始化与主循环全部收敛在这里。
    /// MirGame 只负责启动本场景，不再直接调 CMain.Update/Draw。
    /// </summary>
    public class KMainScene : KSceneBase
    {
        public override async Task LoadContentAsync()
        {
            await CMain.InitAsync().ConfigureAwait(false);
        }

        public override void Update()
        {
            CMain.Update(KSceneMgr.CurrentGameTime);
            base.Update();
        }

        public override void Draw()
        {
            CMain.Draw();
            base.Draw();
        }
    }
}
