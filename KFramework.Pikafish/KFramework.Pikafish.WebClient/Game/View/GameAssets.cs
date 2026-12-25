using KFramework.MonoGame;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// xiangqiai.com 美术与音效资源：经 KFramework 内容管线打进 AssetBundle（包名 skins），
    /// 运行时从 <see cref="ContentManager.Default"/> 取出并缓存为纹理与音效。
    /// 资源路径为相对 Content/raw 的小写路径（含扩展名），与 Content/build.config.json 的打包结果一致。
    /// </summary>
    internal static class GameAssets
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

        private static readonly Dictionary<string, Texture2D> PieceTextures = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, SoundEffect> Sounds = new(StringComparer.OrdinalIgnoreCase);

        public static Texture2D Board { get; private set; } = null!;
        public static Texture2D BoardDark { get; private set; } = null!;
        public static Texture2D BoardPlain { get; private set; } = null!;
        public static Texture2D Selection { get; private set; } = null!;
        public static Texture2D PathGo { get; private set; } = null!;
        public static Texture2D From { get; private set; } = null!;
        public static Texture2D To { get; private set; } = null!;

        // ---- UI 程序化纹理（统一由 UiTheme 缓存生成，供各 Panel 共享）----
        public static Texture2D White { get; private set; } = null!;
        public static Texture2D Disc { get; private set; } = null!;
        public static Texture2D Glow { get; private set; } = null!;
        public static Texture2D Ring { get; private set; } = null!;
        public static Texture2D Ray { get; private set; } = null!;
        public static Texture2D FadeLine { get; private set; } = null!;
        public static Texture2D Halo { get; private set; } = null!;

        public static async Task LoadAsync()
        {
            ContentManager content = ContentManager.Default;
            await content.LoadAsync().ConfigureAwait(false);
            AssetBundle bundle = content.GetBundle("skins")
                ?? throw new InvalidOperationException("资源包 skins 未加载：请确认 Content/raw/skins 已构建到 wwwroot/hot_update_res。");

            Board = LoadTexture(bundle, BoardSkin + "board.webp");
            BoardDark = LoadTexture(bundle, BoardSkin + "board_dark.webp");
            BoardPlain = LoadTexture(bundle, BoardSkin + "board_plain.webp");
            Selection = LoadTexture(bundle, BoardSkin + "selection.webp");
            PathGo = LoadTexture(bundle, BoardSkin + "path_go.webp");
            From = LoadTexture(bundle, BoardSkin + "from.webp");
            To = LoadTexture(bundle, BoardSkin + "to.webp");
            White = UiTheme.WhiteTexture();
            Disc = UiTheme.DiscTexture();
            Glow = UiTheme.GlowTexture();
            Ring = UiTheme.RingTexture();
            Ray = UiTheme.RayTexture();
            FadeLine = UiTheme.FadeLineTexture();
            Halo = UiTheme.HaloTexture();

            foreach (string key in PieceKeys)
                PieceTextures[key] = LoadTexture(bundle, PieceSkin + key + ".webp");

            foreach (string key in SoundKeys)
            {
                bool found = bundle.TryGetAsset(SoundSkin + key + ".wav", out byte[] bytes) && bytes.Length > 0
                    || bundle.TryGetAsset(SoundSkin + key + ".mp3", out bytes) && bytes.Length > 0;
                if (!found)
                {
                    PrintTool.Log($"[Pikafish] 缺少音效资源：{SoundSkin}{key}.wav|.mp3");
                    continue;
                }
                Sounds[key] = SoundEffect.FromBytes(bytes);
            }
        }

        private static Texture2D LoadTexture(AssetBundle bundle, string name)
        {
            if (!bundle.TryLoadTexture(name, out Texture2D? tex) || tex == null)
                throw new InvalidOperationException($"资源包 skins 缺少纹理：{name}");
            return tex;
        }

        public static Texture2D Piece(Side side, PieceType type)
        {
            string key = (side == Side.Red ? "w" : "b") + (char)type;
            return PieceTextures.TryGetValue(key, out Texture2D? tex) ? tex : PieceTextures["wk"];
        }

        public static SoundEffect? Sound(string key)
        {
            return Sounds.TryGetValue(key, out SoundEffect? effect) ? effect : null;
        }
    }
}
