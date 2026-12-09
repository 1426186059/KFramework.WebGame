using KFramework.MonoGame;

// Mir2OriginResource 的三个最基础取数方法：文本 / 字节流 / 纹理。
// 缺失 key 用调用方传入的原样 relativePath（不做 Norm）：入口先问 Missing.IsMissing(relativePath)，命中直接返回；
// 失败（返回 null 或抛异常，取消除外）也用 Missing.MarkMissing(relativePath) 记录，两边 key 必须一致。
// 缺失节流统一用通用实例类 Mir2MissingThrottle<TKey>，上层按业务 key 各持一个实例。
public static partial class Mir2OriginResource
{
    // 缺失冷却命中时复用的已完成任务，避免绘制路径每帧 new Task。
    private static readonly Task<Texture2D> NullTextureTask = Task.FromResult<Texture2D>(null);

    // —— 文本（string）取数：GetTextAsync 直接委托底层 LoadTextAsync（Cache 做 HTTP 级去重/驻留），
    // 不另设 string 字典缓存——图集/配置/地图等消费方各自已缓存解析结果，首次加载后不会重复取。

    /// <summary>按相对路径取文本（UTF-8 解码）。失败时记入缺失冷却，异常原样抛出。</summary>
    public static async Task<string> GetTextAsync(string relativePath,
        EResLoadPriority priority = EResLoadPriority.Background, CancellationToken ct = default)
    {
        if (Missing.IsMissing(relativePath)) return null;
        string path = Norm(relativePath);
        try
        {
            string text = await _content.LoadTextAsync(path, Cache, (int)priority, ct).ConfigureAwait(false);
            if (text == null) Missing.MarkMissing(relativePath);
            return text;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            Missing.MarkMissing(relativePath);
            throw;
        }
    }
    /// <summary>便捷重载：直接以 ct 作为第二参数。</summary>
    public static Task<string> GetTextAsync(string relativePath, CancellationToken ct)
    {
        return GetTextAsync(relativePath, EResLoadPriority.Background, ct);
    }

    /// <summary>按相对路径取纹理（浏览器原生解码 jpg/png → RGBA Texture2D）。
    /// 走 _texCache：同一 URL 只在首次下载+解码，之后 GetOrAdd 复用同一份，所有调用方共享；
    /// 新建条目时记 1 次缓存引用（命中复用不再累加），由 ReleaseTexture 配对释放；引用归零且超预算的纹理由 TrimTextureCache 回收。
    /// 失败按原样 relativePath 记入缺失冷却；TTL 放行后会丢弃缓存中的失败条目并重新下载。</summary>
    public static Task<Texture2D> GetTextureAsync(string relativePath,
        EResLoadPriority priority = EResLoadPriority.Background, CancellationToken ct = default,
        bool readable = false)
    {
        if (Missing.IsMissing(relativePath)) return NullTextureTask;
        string path = Norm(relativePath);
        // 上次加载失败的条目会一直返回同一个 null/Faulted Task，TTL 过期也不会重下。
        // 加载工厂执行时条目尚未插入字典，故在下一次调用（条目已入字典）这里丢弃它。
        if (_texCache.TryGetValue(path, out var stale) && stale != null && stale.Task != null
            && stale.Task.IsCompleted
            && (stale.Task.IsFaulted || stale.Task.IsCanceled || stale.Task.Result == null))
        {
            _texCache.TryRemove(path, out _);
        }
        // 缓存键直接用 path，与 TryGetTexture / ReleaseTexture 一致；readable 只决定首次加载是否保留
        // CPU 副本，命中已有纹理时沿用同一份（由首次加载决定，与 Mir2AtlasLibrary 的共享策略一致）。
        // 静态工厂 + 值元组 state：绘制路径每帧取同一纹理时不再 new 闭包 + 委托。
        var entry = _texCache.GetOrAdd(path, static (k, s) => new TexEntry
        {
            // 预乘由 EngineInitSetting.PremultiplyAlpha 全局控制，这里只决定保留不保留 CPU 副本。
            Task = LoadTextureAsync(s.RelativePath, s.Priority, s.Readable),
            LastAccess = Environment.TickCount64,
            RefCount = 1,   // 缓存自身持有一次引用，由 ReleaseTexture 配对释放；命中复用不再累加
        }, (RelativePath: relativePath, Priority: priority, Readable: readable));

        entry.LastAccess = Environment.TickCount64;
        TrimTextureCache();

        if (ct.CanBeCanceled)
        {
            return AwaitWithCancellation(entry.Task, ct);
        }
        return entry.Task;
    }

    private static async Task<Texture2D> LoadTextureAsync(string relativePath, EResLoadPriority priority, bool readable)
    {
        if (Missing.IsMissing(relativePath)) return null;
        string path = Norm(relativePath);
        try
        {
            Texture2D tex = await _content.LoadTexture2DAsync(path, Cache, (int)priority,
                readable ? MirTextureSettings.Readable : MirTextureSettings.Default).ConfigureAwait(false);
            if (tex == null) Missing.MarkMissing(relativePath);
            return tex;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            Missing.MarkMissing(relativePath);
            throw;
        }
    }

    private static async Task<Texture2D> AwaitWithCancellation(Task<Texture2D> task, CancellationToken ct)
    {
        return await task.WaitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>逻辑地图数据等：按相对路径取字节流（数据服务器根，非图片 CDN）。失败时记入缺失冷却，异常原样抛出。</summary>
    public static async Task<byte[]> GetDataBytesAsync(string relativePath,
        EResLoadPriority priority = EResLoadPriority.Map, CancellationToken ct = default)
    {
        if (Missing.IsMissing(relativePath)) return null;
        string path = Norm(relativePath);
        try
        {
            byte[] bytes = await _content.LoadBytesAsync(path, Cache, (int)priority, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0) Missing.MarkMissing(relativePath);
            return bytes;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            Missing.MarkMissing(relativePath);
            throw;
        }
    }
    /// <summary>便捷重载：直接以 ct 作为第二参数。</summary>
    public static Task<byte[]> GetDataBytesAsync(string relativePath, CancellationToken ct)
    {
        return GetDataBytesAsync(relativePath, EResLoadPriority.Map, ct);
    }
}
