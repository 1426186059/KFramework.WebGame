using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System.Collections.Concurrent;
using System.Text;
using System.IO;
public static class Mir2AtlasLibrary
{
    private static readonly Dictionary<string, Mir2AtlasSheet> _sheets =
        new Dictionary<string, Mir2AtlasSheet>(StringComparer.OrdinalIgnoreCase);

    // 在途图集加载任务（按 sheet key 去重）：多个控件/调用方同时请求同一图集时，只发起一次下载，
    // 大家都 await 同一个 Task<Mir2AtlasSheet>，避免重复 HTTP 拉取。
    private static readonly ConcurrentDictionary<string, Task<Mir2AtlasSheet>> _sheetTasks =
        new ConcurrentDictionary<string, Task<Mir2AtlasSheet>>(StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, Mir2ResItem> _fsData;
    private static Dictionary<string, string> _alias;
    private static Dictionary<string, string[]> _groups;
    private const string ResourceRoot = "resource/";
    private static Task _initTask;
    public static Mir2AtlasManifest Manifest
    {
        get
        {
            return Mir2OriginResource.Manifest;
        }
    }

    public sealed class Mir2ResItem
    {
        public string Name;     // "advance-sheet_json"
        public string Url;      // "assets/gameui4/window-sheet/advance-sheet.json"（相对 resource/）
        public string Type;     // "sheet" / "image" / ...
        public string[] Subkeys;// ["adv_fail","adv_per","adv_suc"]
        public string Root = ResourceRoot;
        // Root/Url 只在 RES 配置加载时赋值一次，之后不变；算一次缓存住，避免 ResolveName 命中时每次都拼字符串。
        private string _manifestKey;
        public string ManifestKey
        {
            get
            {
                if (_manifestKey == null) { _manifestKey = Root + Url.TrimStart('/'); }
                return _manifestKey;
            }
        }
    }

    public static async Task EnsureManifestAsync(CancellationToken ct = default)
    {
        if (Mir2OriginResource.Manifest == null)
            await Mir2OriginResource.LoadManifestAsync(ct);
    }
    
    private static async Task EnsureResConfigAsync(CancellationToken ct)
    {
        if (_fsData != null)
        {
            return;
        }
        
        _fsData = new Dictionary<string, Mir2ResItem>(StringComparer.OrdinalIgnoreCase);
        _alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _groups = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var text = await Mir2OriginResource.GetTextAsync(
                Mir2OriginResource.ResolveManifestAssetPath("resource/default.res.json"), ct: ct);

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            // 用 OriginMir2.DefaultResJson DTO 反序列化（替代原先 JsonNode 手解析）。
            var cfg = DefaultResJson.Deserialize(text);
            if (cfg != null)
            {
                if (cfg.Resources != null)
                {
                    foreach (var item in cfg.Resources)
                    {
                        if (string.IsNullOrEmpty(item.Name) || string.IsNullOrEmpty(item.Url))
                            continue;

                        var subs = string.IsNullOrEmpty(item.Subkeys)
                            ? Array.Empty<string>()
                            : item.Subkeys.Split(',');
                        var it = new Mir2ResItem { Name = item.Name, Url = item.Url, Type = item.Type ?? "", Subkeys = subs };
                        _fsData[item.Name] = it;
                        foreach (var t in subs)
                        {
                            if (string.IsNullOrEmpty(t)) continue;
                            _alias[t] = item.Name + "#" + t;
                            _alias[item.Name + "." + t] = item.Name + "#" + t;
                        }
                    }
                }

                if (cfg.Groups != null)
                {
                    foreach (var g in cfg.Groups)
                    {
                        if (!string.IsNullOrEmpty(g.Name))
                            _groups[g.Name] = string.IsNullOrEmpty(g.Keys) ? Array.Empty<string>() : g.Keys.Split(',');
                    }
                }
            }
            //PrintTool.Log($"[Mir2Atlas] RES 配置已加载：资源 {_fsData.Count}，分组 {_groups.Count}，子资源别名 {_alias.Count}");
        }
        catch (Exception ex)
        {
            //PrintTool.LogError("[Mir2Atlas] RES 配置(default.res.json)加载失败，回退为直接用原始 key：" + ex);
        }
    }

    public static async Task InitializeAsync(CancellationToken ct = default)
    {
        await EnsureManifestAsync(ct).ConfigureAwait(false);
        await EnsureResConfigAsync(ct).ConfigureAwait(false);
    }
    
    internal static (string key, string frame) ResolveName(string nameOrKey)
    {
        // 先按 # 拆分出 sheet 名与帧名：无论是否命中别名表都先拆，
        // 否则 "sheet#frame" 会被整体当成 key（ResolveManifestAssetPath 原样返回 -> 404）。
        string sheetName = nameOrKey;
        string frame = null;
        int h = nameOrKey.IndexOf('#');
        if (h >= 0)
        {
            sheetName = nameOrKey.Substring(0, h);
            frame = nameOrKey.Substring(h + 1);
        }

        // 别名表命中（如 "帧名" -> "sheetJsonKey#帧名"）：用别名指向的 sheetJsonKey 查 _fsData 得到 ManifestKey。
        if (_alias != null && _alias.TryGetValue(nameOrKey, out var spec) && spec != null)
        {
            int ah = spec.IndexOf('#');
            if (ah >= 0)
            {
                var aliasSheet = spec.Substring(0, ah);
                var aliasFrame = spec.Substring(ah + 1);
                if (_fsData.TryGetValue(aliasSheet, out var it))
                    return (it.ManifestKey, aliasFrame);
            }
        }

        // 直接按 sheet 名查 _fsData；裸名（如 y_homeUI-sheet）没有 _json 后缀时，
        // 兜底补 _json（如 y_homeUI-sheet_json）以匹配 RES 配置里的实际键。
        if (_fsData != null)
        {
            if (_fsData.TryGetValue(sheetName, out var item))
                return (item.ManifestKey, frame);
            if (_fsData.TryGetValue(sheetName + "_json", out var item2))
                return (item2.ManifestKey, frame);
        }

        return (nameOrKey, frame);
    }
    
    // 按 sheet key 去重在途加载：多个控件/调用方同时请求同一图集时，只发起一次下载，
    // 大家都 await 同一个 Task<Mir2AtlasSheet>，避免重复 HTTP 拉取（见 _sheetTasks）。
    // 注意：共享任务不使用调用方的 ct —— 一个控件取消不应连累其他共享同一图集的控件；
    // 各控件的「取消是否应用结果」在其自身层（见 MirImageControl.LoadAtlasAsync）处理。
    /// <summary>取图集。<paramref name="readable"/> 由上层调用方（如 MirImageControl.PixelDetect）声明：
    /// 需要逐像素命中检测时传 true，纹理保留 CPU 副本供 GetData 读 alpha；否则 false 省内存。
    /// 图集按 key 全局共享缓存，一份纹理的 readable 由首次加载决定。</summary>
    public static Task<Mir2AtlasSheet> GetSheetAsync(string nameOrKey, CancellationToken ct = default, EResLoadPriority priority = EResLoadPriority.Background, bool readable = false)
    {
        var (key, _) = ResolveName(nameOrKey);
        if (_sheets.TryGetValue(key, out var existing))
            return Task.FromResult(existing);
        // 传原始 nameOrKey 供 readable 列表匹配（key 可能是哈希路径，不含图集名）。
        return _sheetTasks.GetOrAdd(key, k => LoadSheetCoreAsync(k, priority, readable, nameOrKey));
    }

    // 实际加载（被 GetOrAdd 合并调用，保证同一 key 同时只下载一次）。
    private static async Task<Mir2AtlasSheet> LoadSheetCoreAsync(string key, EResLoadPriority priority = EResLoadPriority.Background, bool readable = false, string sourceName = null)
    {
        try
        {
            await EnsureManifestAsync(CancellationToken.None);
            await EnsureResConfigAsync(CancellationToken.None);
            if (_sheets.TryGetValue(key, out var existing))
                return existing;

            var jsonPath = Mir2OriginResource.ResolveManifestAssetPath(key);
            var text = await Mir2OriginResource.GetTextAsync(jsonPath, priority, CancellationToken.None);
            if (string.IsNullOrEmpty(text))
            {
                throw new InvalidOperationException(
                    $"[Mir2Atlas] 图集 JSON 下载为空：key={key}，resolvedPath={jsonPath}。" +
                    $"若 resolvedPath 仍是逻辑路径(含 resource/assets/...)且 404，说明 LocalMirrorUsesKeyPath 与 base 不匹配；" +
                    $"若已是哈希路径(resource/xx/...)仍空，说明该 key 不在 manifest 或资源缺失。");
            }

            var sheet = Mir2AtlasSheet.Parse(text);
            // 普通精灵图集从 JSON 的 "file" 取 PNG 名；MovieClip（mc/res 格式，无 "file"）则按 JSON 同名推断（task_complete.json → task_complete.png）。
            var pngFile = sheet.File;
            if (string.IsNullOrEmpty(pngFile)) pngFile = Path.GetFileNameWithoutExtension(key) + ".png";
            var pngKey = SheetPngKey(key, pngFile);
            var pngPath = Mir2OriginResource.ResolveManifestAssetPath(pngKey);
            // readable 由「图集名命中列表」决定（资源加载无固定先后，不靠上层预热顺序）：
            // 名字在需命中列表里就保留 CPU 副本供 GetData 读 alpha；上层显式要 readable 也算。
            bool needReadable = readable
                || MirTextureSettings.ShouldUseReadable(MirTextureReadableUsage.AtlasHitTest, sourceName ?? key);
            var texture = await Mir2OriginResource.GetTextureAsync(pngPath, priority, CancellationToken.None,
                readable: needReadable);
            if (texture == null)
            {
                KFramework.MonoGame.PrintTool.LogError(
                    $"[Mir2Atlas] 图集 PNG 贴图为空：pngPath={pngPath}（resolvedPath={Mir2OriginResource.ResolveManifestAssetPath(pngKey)}，检查是否在 manifest / CDN 404 或解码失败）");
            }

            sheet.Build(texture);
            _sheets[key] = sheet;
            //PrintTool.Log($"[Mir2Atlas] 已加载图集 {key}：{sheet.Frames.Count} 帧");
            return sheet;
        }
        catch (Exception)
        {
            _sheetTasks.TryRemove(key, out _); // 失败移除，允许下次重试
            throw;
        }
    }
    
    public static async Task<KSpriteInfo> GetResSpriteAsync(string nameOrFrame, CancellationToken ct = default)
    {
        await EnsureResConfigAsync(ct);
        await EnsureManifestAsync(ct);
        var (key, frame) = ResolveName(nameOrFrame);
        var sheet = await GetSheetAsync(key, ct);
        if (frame != null && sheet.Frames.TryGetValue(frame, out var fi))
        {
            return fi;
        }
        return null;
    }
    
    public static async Task<Texture2D> GetImageTextureAsync(string name, CancellationToken ct = default)
    {
        await EnsureManifestAsync(ct);
        await EnsureResConfigAsync(ct);
        var (key, _) = ResolveName(name); // 图片资源 -> 其 manifestKey（无帧）
        return await Mir2OriginResource.GetManifestAssetTextureAsync(key, ct: ct);
    }
    
    public static async Task<Mir2AtlasSheet> GetSheetByPathsAsync(string jsonRelativePath, string pngRelativePath, CancellationToken ct = default)
    {
        await EnsureManifestAsync(ct); // 仅保证 Manifest 字段存在（不影响直链解析）
        var text = await Mir2OriginResource.GetTextAsync(jsonRelativePath, ct: ct);
        if (string.IsNullOrEmpty(text)) return null;
        var sheet = Mir2AtlasSheet.Parse(text);
        // 直链图集（技能 CD 特效等）不做逐像素命中检测，无需 CPU 副本。
        var texture = await Mir2OriginResource.GetTextureAsync(pngRelativePath, ct: ct);
        sheet.Build(texture);
        //PrintTool.Log($"[Mir2Atlas] 已加载直链图集 {jsonRelativePath}：{sheet.Frames.Count} 帧");
        return sheet;
    }

    public static bool TryGetFrame(string sheetOrFrameName, string frameName, out KSpriteInfo frame)
    {
        var (key, aliasFrame) = ResolveName(sheetOrFrameName);
        frame = null;
        if (!_sheets.TryGetValue(key, out var s))
        {
            return false;
        }

        var fn = frameName ?? aliasFrame;
        return fn != null && s.Frames.TryGetValue(fn, out frame);
    }

    /// <summary>
    /// 取裁剪帧的 offX/offY：也就是“去掉透明边后的小图”放回原始逻辑画布时，左上角该往哪放。
    /// 绘制真实小图时必须先加这个偏移；只用 KSpriteInfo.SourceRectangle 会把字形贴到框左上角。
    /// </summary>
    public static bool TryGetFrameAnchor(string sheetOrFrameName, string frameName, out Vector2 anchor)
    {
        anchor = Vector2.Zero;
        var (key, aliasFrame) = ResolveName(sheetOrFrameName);
        if (!_sheets.TryGetValue(key, out var s))
        {
            return false;
        }

        var fn = frameName ?? aliasFrame;
        if (fn == null || s.Anchors == null)
        {
            return false;
        }

        return s.Anchors.TryGetValue(fn, out anchor);
    }

    public static string[] GetGroupResourceNames(string groupName)
    { 
        return (_groups != null && _groups.TryGetValue(groupName, out var names)) ? names : Array.Empty<string>();
    }

    public static void DrawFrame(this SpriteBatch batch, KSprite sprite, Rectangle targetRect, Color color)
    {
        var r = sprite.Rectangle;
        batch.Draw(sprite.Texture, targetRect, r, color);
    }

    public static void DrawFrame(this SpriteBatch batch, Mir2AtlasSheet sheet, string frameName, int x, int y, Color color)
    {
        if (sheet.Frames.TryGetValue(frameName, out var s))
        {
            Rectangle targetRect  = new Rectangle(x, y, (int)s.Size.X, (int)s.Size.Y);
            DrawFrame(batch, s, targetRect, color);
        }
    }

    private static string SheetPngKey(string sheetKey, string pngFile)
    {
        var idx = sheetKey.LastIndexOf('/');
        var dir = idx >= 0 ? sheetKey.Substring(0, idx) : "";
        return dir.Length == 0 ? pngFile : dir + "/" + pngFile;
    }
}
