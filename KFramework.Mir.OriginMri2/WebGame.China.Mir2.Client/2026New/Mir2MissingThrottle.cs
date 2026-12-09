using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

/// <summary>
/// 通用「缺失冷却 + 日志节流」容器（实例类，不是静态类）。
/// 同一 key 加载失败后 TTL 内 IsMissing 为 true，调用方在方法入口即可直接返回，避免每帧刷 404；
/// TTL 过期自动放行重试，重试失败会刷新冷却时间；失败日志按 key 只打首次。
/// 每一层各持一个实例：资源层用调用方传入的原样 relativePath，上层用业务 key（物品 id / 图集 key / 特效 key）。
/// </summary>
/// <typeparam name="TKey">缺失记录键类型：string（路径、复合 key）或 int（物品 id 等）。</typeparam>
public sealed class Mir2MissingThrottle<TKey>
{
    /// <summary>默认冷却时长（ms）：一次瞬时失败不该永久拉黑，但也不该每帧重试。</summary>
    public const long DefaultTtlMs = 60_000;

    private readonly ConcurrentDictionary<TKey, long> _missing;
    private readonly ConcurrentDictionary<TKey, byte> _logged;
    private readonly long _ttlMs;

    /// <summary>路径/复合 key 传 StringComparer.OrdinalIgnoreCase 保持大小写不敏感；int key 用默认即可。</summary>
    public Mir2MissingThrottle(IEqualityComparer<TKey> comparer = null, long ttlMs = DefaultTtlMs)
    {
        _ttlMs = ttlMs;
        _missing = comparer == null
            ? new ConcurrentDictionary<TKey, long>()
            : new ConcurrentDictionary<TKey, long>(comparer);
        _logged = comparer == null
            ? new ConcurrentDictionary<TKey, byte>()
            : new ConcurrentDictionary<TKey, byte>(comparer);
    }

    /// <summary>是否处于缺失冷却中（失败未超过 TTL 才视为缺失，过期放行重试）。</summary>
    public bool IsMissing(TKey key)
    {
        return _missing.TryGetValue(key, out long ts)
            && (Environment.TickCount64 - ts) < _ttlMs;
    }

    /// <summary>记录一次失败并刷新冷却时间；返回是否首次记录，供调用方节流失败日志。</summary>
    public bool MarkMissing(TKey key)
    {
        _missing[key] = Environment.TickCount64;
        return _logged.TryAdd(key, 1);
    }

    /// <summary>清空冷却与日志去重（如版本表就绪后让此前 404 的资源立即用新 URL 重试）。</summary>
    public void Clear()
    {
        _missing.Clear();
        _logged.Clear();
    }
}
