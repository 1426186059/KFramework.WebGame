using KFramework.Pikafish.WebClient2.Game.Model;
using KFramework.MonoGame;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient2.Game.View
{
    /// <summary>
    /// xiangqiai.com 美术与音效资源：经 KFramework 内容管线打进 AssetBundle（包名 skins），
    /// 运行时从 <see cref="ContentManager.Default"/> 取出并缓存为纹理与音效。
    /// 资源路径为相对 Content/raw 的小写路径（含扩展名），与 Content/build.config.json 的打包结果一致。
    /// </summary>
    internal sealed class GameAssets
    {
        private const string BoardSkin = "skins/board/default-v3/";
        private const string PieceSkin = "skins/piece/default-v1/";
        private const string SoundSkin = "skins/default-v3/";

        private static readonly string[] PieceKeys =
        {
            "wr", "wn", "wb", "wa", "wk", "wc", "wp",
            "br", "bn", "bb", "ba", "bk", "bc", "bp",
        };

        private static readonly string[] SoundKeys =
        {
            "move", "select", "capture", "check", "checkmate", "invalid", "start", "end",
        };

        private readonly Dictionary<string, Texture2D> _pieces = new(StringComparer.Ordinal);
        private readonly Dictionary<string, SoundEffect> _sounds = new(StringComparer.OrdinalIgnoreCase);

        public Texture2D Board { get; private init; } = null!;
        public Texture2D BoardDark { get; private init; } = null!;
        public Texture2D BoardPlain { get; private init; } = null!;
        public Texture2D Selection { get; private init; } = null!;
        public Texture2D PathGo { get; private init; } = null!;
        public Texture2D From { get; private init; } = null!;
        public Texture2D To { get; private init; } = null!;

        private GameAssets()
        {
        }

        public static async Task<GameAssets> LoadAsync()
        {
            ContentManager content = ContentManager.Default;
            await content.LoadAsync().ConfigureAwait(false);
            AssetBundle bundle = content.GetBundle("skins")
                ?? throw new InvalidOperationException("资源包 skins 未加载：请确认 Content/raw/skins 已构建到 wwwroot/hot_update_res。");

            GameAssets assets = new GameAssets
            {
                Board = LoadTexture(bundle, BoardSkin + "board.webp"),
                BoardDark = LoadTexture(bundle, BoardSkin + "board_dark.webp"),
                BoardPlain = LoadTexture(bundle, BoardSkin + "board_plain.webp"),
                Selection = LoadTexture(bundle, BoardSkin + "selection.webp"),
                PathGo = LoadTexture(bundle, BoardSkin + "path_go.webp"),
                From = LoadTexture(bundle, BoardSkin + "from.webp"),
                To = LoadTexture(bundle, BoardSkin + "to.webp"),
            };

            foreach (string key in PieceKeys)
                assets._pieces[key] = LoadTexture(bundle, PieceSkin + key + ".webp");

            foreach (string key in SoundKeys)
            {
                // 走子/提示音为 wav，开局/终局 bookends 为原始 mp3，两种格式都经 WebAudio decodeAudioData 解码。
                bool found = bundle.TryGetAsset(SoundSkin + key + ".wav", out byte[] bytes) && bytes.Length > 0
                    || bundle.TryGetAsset(SoundSkin + key + ".mp3", out bytes) && bytes.Length > 0;
                if (!found)
                {
                    PrintTool.Log($"[Pikafish] 缺少音效资源：{SoundSkin}{key}.wav|.mp3");
                    continue;
                }
                // FromBytes 后台解码，不阻塞场景加载；解码完成前的极短窗口内播放请求会被忽略。
                assets._sounds[key] = SoundEffect.FromBytes(bytes);
            }

            return assets;
        }

        private static Texture2D LoadTexture(AssetBundle bundle, string name)
        {
            if (!bundle.TryLoadTexture(name, out Texture2D? tex) || tex == null)
                throw new InvalidOperationException($"资源包 skins 缺少纹理：{name}");
            return tex;
        }

        public Texture2D Piece(Side side, PieceType type)
        {
            string key = (side == Side.Red ? "w" : "b") + (char)type;
            return _pieces.TryGetValue(key, out Texture2D? tex) ? tex : _pieces["wk"];
        }

        public SoundEffect? Sound(string key)
        {
            return _sounds.TryGetValue(key, out SoundEffect? effect) ? effect : null;
        }
    }
}
