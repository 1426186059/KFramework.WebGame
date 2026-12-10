using KFramework.MonoGame;
using System.Collections.Concurrent;

public static partial class Mir2OriginResource
{
    // 线上原始传奇 CDN 地址（保留备查；当前默认走本地资源服务器，切回时改回这一行即可）。
    // public const string CdnBase = "https://cdn.yscq-wy.yscq.com/fugu_20201203";
    public const string CdnBase = RemoteWebSetting.OriginResBaseUrl;
    public const string ResourceVersion = "1.0.2";   // 瓦片 ?ver=
    public const string GameVersion = "10.25341.1";   // 配置分片 / 地图包版本号

    // —— 可配置根地址（默认本地资源服务器；换回线上 CDN 只改 CdnBase 那一个 URL，路径逻辑不变）——
    public static string ImageBaseUrl { get; private set; } = CdnBase;
    public static string DataBaseUrl { get; private set; } = CdnBase;

    /// <summary>资源服务器基址（= ContentManager 的 base，与 ImageBaseUrl 同一个值）。</summary>
    public static string LibBaseUrl { get; private set; } = CdnBase;

    /// <summary>全客户端唯一的资源 ContentManager（base 在 Configure 时重建固定）。
    /// .Lib、MyRes 配置/语言包、原始传奇模型图集/瓦片/图标/音效全走它，浏览器端不再各自维护 HttpClient；
    /// 文本/字节/纹理三种取数共用下面同一个 Cache。</summary>
    public static ContentManager Content { get; private set; } = new ContentManager("", CdnBase);

    /// <summary>HTTP 级下载缓存（文本/字节/纹理共用）。</summary>
    public static readonly Caching Cache = Caching.Open("Mir2Origin.Cache");

    // —— 解码后 Texture2D 的内存缓存（key = 规范化相对路径/URL）——
    // 这是原始传奇 RES.host（root+name → 解码 Texture/SpriteSheet）在我们工程里的对应层：所有远程图
    // （模型图集 / UI 图集 / 人物立绘 / 物品图标 / 地图瓦片）统一经此取解码纹理，首次下载+解码后常驻复用，
    // 不再每次 GetTextureAsync 都重新 decode + CreateTexture（之前每帧/每次取都重建，是显存与 CPU 双重浪费）。
    // 用「引用计数 + 时间/容量 LRU」管理释放：新建条目记 1 次缓存引用，上层图集销毁时调 ReleaseTexture
    // 配对减到 0；仅 refCount==0 且超过 TrimAge 才 Dispose，避免 Mir2AtlasSheet 仍持有的纹理被释放而悬空。
    private sealed class TexEntry
    {
        public Task<Texture2D> Task;
        public long LastAccess;
        public int RefCount;
    }
    private static readonly ConcurrentDictionary<string, TexEntry> _texCache =
        new(StringComparer.OrdinalIgnoreCase);

    private const int TexCacheMaxEntries = 1500;     // 容量预算（条目数），超即触发淘汰
    private const long TexTrimAgeMs = 30_000;       // 无引用且超过该时长(ms)才释放（对齐原版 SKIN_TIME_OUT）
    private const long TexTrimIntervalMs = 1500;    // 淘汰轮询间隔（对齐原版 CacheManager.update 1500ms）
    private static long _lastTexTrimTick;

    /// <summary>切换取数来源：只换基址，路径逻辑与线上 CDN 完全一致
    /// （模型/图标带版本段、UI 图集走 allmanifest 哈希路径；映射到本地文件由资源服务器负责）。
    /// base 必须是绝对 URL（如 https://cdn.../fugu_20201203 或 http://127.0.0.1:5080）。</summary>
    public static void Configure()
    {
        ImageBaseUrl = CdnBase;
        DataBaseUrl = ImageBaseUrl;
        LibBaseUrl = ImageBaseUrl;
        Content?.Dispose();
        Content = new ContentManager("", ImageBaseUrl);
    }

    /// <summary>把 Windows 风格的相对路径（".\Data\ChrSel.Lib"）规范成 HTTP 友好的 "Data/ChrSel.Lib"：
    /// 反斜杠转正斜杠、折叠连续斜杠（"Sound//x.wav" → "Sound/x.wav"，避免 404）、去掉开头的 "./"。</summary>
    public static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        path = path.Replace('\\', '/');
        while (path.Contains("//")) path = path.Replace("//", "/");
        while (path.StartsWith("./")) path = path.Substring(2);
        return path;
    }

    // 内部别名：所有取数入口统一先规范化。
    private static string Norm(string p)
    {
        return NormalizePath(p);
    }

    // 缺失冷却实例见 Mir2OriginResource.Missing.cs，通用缺失节流类见 Mir2MissingThrottle.cs；
    // 基础取数方法（GetTextAsync / GetTextureAsync / GetDataBytesAsync / GetBytesAsync）见 Mir2OriginResource.基础加载方法.cs。

    // ===================== 原始传奇音效 =====================

    /// <summary>
    /// 原始传奇音效相对路径。JS ResUrl.url(id+"",15) → AudioIcon("audio/")+id+mp3Ext(".mp3")，
    /// 即 assets/resource/audio/{soundId}.mp3。技能音效 id 来自 5config.skillEffects[].sound。
    /// </summary>
    public static string OriginAudioPath(int soundId)
    {
        return $"assets/resource/audio/{soundId}.mp3?ver={ResourceVersion}";
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte[]> _originAudioCache = new();

    /// <summary>取原始传奇音效字节（内存缓存：同一 id 只下载一次）。缺失返回 null。</summary>
    public static async Task<byte[]> GetOriginAudioBytesAsync(int soundId)
    {
        if (_originAudioCache.TryGetValue(soundId, out var cached)) return cached;
        try
        {
            byte[] bytes = await Content.LoadBytesAsync(OriginAudioPath(soundId), Cache, priority: (int)EResLoadPriority.Background).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0) return null;
            _originAudioCache[soundId] = bytes;
            return bytes;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>同步取出已就绪的纹理（不触发下载）。供绘制路径判断「图下来了没」（物品图标等）。
    /// 只读取 _texCache 的完成态；是否该（重新）拉取由基础取数方法入口的缺失冷却决定，失败由其自动记录。</summary>
    public static bool TryGetTexture(string relativePath, out Texture2D tex)
    {
        tex = null;
        if (_texCache.TryGetValue(Norm(relativePath), out var entry) && entry != null
            && entry.Task != null && entry.Task.IsCompletedSuccessfully)
        {
            tex = entry.Task.Result;
            return tex != null;
        }
        return false;
    }

    /// <summary>上层不再需要某纹理时调用（与 GetTextureAsync 新建条目时的 1 次引用配对）。
    /// refCount 归 0 后，该纹理在 TrimTextureCache 超时被 Dispose，真正释放显存。</summary>
    public static void ReleaseTexture(string relativePath)
    {
        string key = Norm(relativePath);
        if (_texCache.TryGetValue(key, out var entry))
            Interlocked.Decrement(ref entry.RefCount);
    }

    /// <summary>显式释放一批纹理（按 key 匹配，对齐原版 RES.destroyRes 按组/场景卸载）。调用方需确保这些纹理已无引用。</summary>
    public static void ReleaseTextures(Func<string, bool> match)
    {
        foreach (var kv in _texCache.Where(e => match(e.Key)).ToList())
        {
            if (_texCache.TryRemove(kv.Key, out var entry) && entry.Task != null && entry.Task.IsCompletedSuccessfully)
                entry.Task.Result?.Dispose();
        }
    }

    /// <summary>纹理缓存淘汰（对齐原版 Egret 的 texture.dispose + 定时定量清理）：超容量预算且距上次扫描
    /// ≥ TexTrimIntervalMs 时，把「refCount==0（已 ReleaseTexture 配对释放）且超过 TexTrimAgeMs 未再使用」的纹理 Dispose 并移除。
    /// 只释放无人引用的纹理，上层 Mir2AtlasSheet 正在持有的不会被选中，绘制不会崩。</summary>
    private static void TrimTextureCache()
    {
        long now = Environment.TickCount64;
        if (now - _lastTexTrimTick < TexTrimIntervalMs) return;
        if (_texCache.Count <= TexCacheMaxEntries) { _lastTexTrimTick = now; return; }
        _lastTexTrimTick = now;

        long cutoff = now - TexTrimAgeMs;
        int toEvict = _texCache.Count - TexCacheMaxEntries + 32;
        foreach (var kv in _texCache
            .Where(e => e.Value.RefCount <= 0 && e.Value.LastAccess < cutoff)
            .OrderBy(e => e.Value.LastAccess)
            .Take(toEvict))
        {
            if (_texCache.Count <= TexCacheMaxEntries) break;
            if (!_texCache.TryRemove(kv.Key, out var entry)) continue;
            if (entry.Task != null && entry.Task.IsCompletedSuccessfully) entry.Task.Result?.Dispose();
        }
    }

    // ===================== ResUrl 映射（与线上 main.min.js 对齐）=====================
    // 地图资源优先级最高（EResLoadPriority.Map）：进图/传送后第一时间出地面。

    /// <summary>真实地图瓦片：assets/resource/zipmap/{img}/{index}.jpg（512×256，index 从 1 开始、无零补零）。</summary>
    public static string MapTilePath(int img, int index)
    {
        return $"assets/resource/zipmap/{img}/{index}.jpg?ver={ResourceVersion}";
    }
    public static Task<Texture2D> GetMapTileTextureAsync(int img, int index, CancellationToken ct = default)
    {
        return GetTextureAsync(MapTilePath(img, index), EResLoadPriority.Map, ct);
    }

    /// <summary>小地图：assets/resource/minimap/{img}.jpg（优先独立整图；图集帧回退由上层处理）。</summary>
    public static string MinimapPath(int img)
    {
        return $"assets/resource/minimap/{img}.jpg?ver={ResourceVersion}";
    }
    public static Task<Texture2D> GetMinimapTextureAsync(int img, CancellationToken ct = default)
    {
        return GetTextureAsync(MinimapPath(img), EResLoadPriority.Map, ct);
    }

    /// <summary>大地图（世界地图整图）：assets/resource/bigmap/{img}.jpg。路径按站点资源规律推断，若实际不符请调整此处。</summary>
    public static string BigMapPath(int img)
    {
        return $"assets/resource/bigmap/{img}.jpg?ver={ResourceVersion}";
    }
    public static Task<Texture2D> GetBigMapTextureAsync(int img, CancellationToken ct = default)
    {
        return GetTextureAsync(BigMapPath(img), EResLoadPriority.Map, ct);
    }

    /// <summary>配置分片：{i}config{GameVersion}.json（地图表 map 在 0config 分片）。</summary>
    public static string ConfigShardPath(int shard)
    {
        return $"{shard}config{GameVersion}.json?v={GameVersion}";
    }
    // 配置分片文本进程内复用：0config 等超大分片（6.7MB / 175 表）会被 ExcelTableMgr 与
    // Mir2MapSource 等多个模块各自请求。若每次都重新下载 + UTF-8 解码，进 GameScene 时叠加会长时间
    // 阻塞主线程（WASM 单线程，Task.Run 不另起 OS 线程），导致心跳（5s）超时断开。故在此层对同一
    // shard 只下载/解码一次，各调用方共享同一份 string。
    // 注意：图集/UI 帧 JSON 不在此缓存——其解析结果由 Mir2AtlasLibrary._sheets 自身缓存，源文本无复用需求。
    private static readonly ConcurrentDictionary<int, Task<string>> _configShardTextCache =
        new ConcurrentDictionary<int, Task<string>>();
    public static Task<string> GetConfigShardTextAsync(int shard, CancellationToken ct = default)
    {
        return _configShardTextCache.GetOrAdd(shard, s => GetTextAsync(ConfigShardPath(s), ct: ct));
    }

    /// <summary>逻辑地图数据：{data}.bin / .dat / .csv（数据服务器根，非图片 CDN）。</summary>
    // ===================== UI / 图集资源（manifest 索引：key → {v,s}）=====================
    // CDN：实际文件 = resource/{v前2}/{v}_{s}.{ext}
    // 本地镜像（KeyPath 模式）：直接用 key 原路径
    /// <summary>资源总索引 manifest（图集 + UI + 配置 总索引）；由 LoadManifestAsync 填充。</summary>
    public static Mir2AtlasManifest Manifest { get; private set; }

    /// <summary>拉取资源清单 manifest（图集 + UI + 配置 总索引），供 UI/图集资源按 key 解析。解析委托 Mir2AtlasManifest。</summary>
    public static async Task LoadManifestAsync(CancellationToken ct = default)
    {
        var json = await GetTextAsync($"allmanifest{GameVersion}.json?v=20260922111844&qufu_version=229", ct: ct);
        Manifest = Mir2AtlasManifest.Deserialize(json);
        //PrintTool.Log($"[Mir2Origin] manifest 已加载：{Manifest.Entries.Count} 条");
    }

    /// <summary>把 manifest key 解析成实际相对路径：resource/{v前2}/{v}_{s}.{ext}（与线上 CDN 一致）。</summary>
    public static string ResolveManifestAssetPath(string key)
    {
        return Manifest?.ResolvePath(key) ?? key;
    }

    public static Task<Texture2D> GetManifestAssetTextureAsync(string key, EResLoadPriority priority = EResLoadPriority.UI, CancellationToken ct = default, bool readable = false)
    {
        return GetTextureAsync(ResolveManifestAssetPath(key), priority, ct: ct, readable: readable);
    }
}
