using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient2
{
    /// <summary>
    /// 入口：构造并启动中国象棋游戏（浏览器里主循环由 requestAnimationFrame 驱动，RunAsync 不会阻塞）。
    /// 基于 KFramework.MonoGame + KFramework.MonoGameExtend 的 WASM 游戏模板。
    /// </summary>
    internal static class Program
    {
        private static async Task Main(string[] args)
        {
            using var game = new PikafishGame();
            await game.RunAsync();
        }
    }
}
