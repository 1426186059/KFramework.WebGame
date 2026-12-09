using System.Collections.Concurrent;

// Mir2OriginResource 的缺失冷却部分：404 / 加载失败的 TTL 软黑名单与日志去重。
public static partial class Mir2OriginResource
{
    // 一次瞬时失败（连接池占满／超时）若永久拉黑会让动画再也不显示，
    // 而每帧对真缺失资源重试又会刷 404 占满单域名连接；故用带 TTL 的软黑名单，过期自动放行重试。
    // key 由各上层自定义（对象图集用 "{kind}:{id}:{action}:{dir}"，瓦片/UI 可用路径），本层不假设语义。
    public const long MissingTtlMs = 60_000;
    private static readonly ConcurrentDictionary<string, long> _missing =
        new(StringComparer.OrdinalIgnoreCase);
    // 已打印过「加载失败」的 key，避免 TTL 到期重试后重复刷日志。
    private static readonly ConcurrentDictionary<string, byte> _loggedMissing =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>该 key 是否处于缺失冷却中（失败未超过 TTL 才视为缺失，过期自动重试）。</summary>
    public static bool IsMissing(string key)
    {
        if (_missing.TryGetValue(key, out long ts))
            return (Environment.TickCount64 - ts) < MissingTtlMs;
        return false;
    }

    /// <summary>记录一次加载失败，进入 TTL 冷却；底层重试耗尽后的短时冷却，过期由 IsMissing 自动放行。
    /// 只由三个基础取数方法（见 Mir2OriginResource.Load.cs）调用；extraKey 是上层自定义的复合 key，一并记录。</summary>
    private static void RecordMissing(string key, string extraKey = null)
    {
        _missing[key] = Environment.TickCount64;
        if (!string.IsNullOrEmpty(extraKey) && !string.Equals(extraKey, key, StringComparison.OrdinalIgnoreCase))
            _missing[extraKey] = Environment.TickCount64;
    }

    /// <summary>缺失日志去重：同一 key 首次失败才返回 true，直到 ClearMissing 重置。</summary>
    public static bool ShouldLogMissing(string key)
    {
        return _loggedMissing.TryAdd(key, 1);
    }

    /// <summary>清空缺失冷却与日志去重（如版本表就绪后让此前 404 的资源立即用新 URL 重试）。</summary>
    public static void ClearMissing()
    {
        _missing.Clear();
        _loggedMissing.Clear();
    }
}
