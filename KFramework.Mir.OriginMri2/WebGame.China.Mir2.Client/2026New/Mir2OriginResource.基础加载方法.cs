using KFramework.MonoGame;

// Mir2OriginResource 的三个最基础取数方法：文本 / 字节流 / 纹理。
// 失败（返回 null 或抛异常，取消除外）一律在这里直接调 RecordMissing 记缺失冷却；
// missingKey 供上层用自定义 key（对象图集的 "{kind}:{id}:{action}:{dir}"）查询 IsMissing。
public static partial class Mir2OriginResource
{
    // —— 文本（string）取数：GetTextAsync 直接委托底层 LoadTextAsync（Cache 做 HTTP 级去重/驻留），
    // 不另设 string 字典缓存——图集/配置/地图等消费方各自已缓存解析结果，首次加载后不会重复取。

    /// <summary>按相对路径取文本（UTF-8 解码）。失败时记入缺失冷却，异常原样抛出。</summary>
    public static async Task<string> GetTextAsync(string relativePath,
        EResLoadPriority priority = EResLoadPriority.Background, CancellationToken ct = default, string missingKey = null)
    {
        string path = Norm(relativePath);
        try
        {
            string text = await _content.LoadTextAsync(path, Cache, (int)priority, ct).ConfigureAwait(false);
            if (text == null) RecordMissing(path, missingKey);
            return text;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            RecordMissing(path, missingKey);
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
    /// 引用计数 +1（上层不再需要时调 ReleaseTexture）；超预算且引用归零的纹理由 TrimTextureCache 释放。
    /// 失败记录挂在缓存里的加载任务上，同一 URL 只判定一次。</summary>
    public static Task<Texture2D> GetTextureAsync(string relativePath,
        EResLoadPriority priority = EResLoadPriority.Background, CancellationToken ct = default,
        bool readable = false, string missingKey = null)
    {
        // readable=true 会保留 CPU 像素副本（供图集 alpha 命中检测），内存成本更高且 GetData 可用；
        // 用后缀区分缓存键，避免与同一 URL 的普通（不可读）纹理串到同一份。
        string path = Norm(relativePath);
        string key = readable ? path + "#R" : path;
        // 静态工厂 + 值元组 state：绘制路径每帧取同一纹理时不再 new 闭包 + 委托。
        var entry = _texCache.GetOrAdd(key, static (k, s) => new TexEntry
        {
            // 预乘由 EngineInitSetting.PremultiplyAlpha 全局控制，这里只决定保留不保留 CPU 副本。
            Task = LoadTextureAsync(s.Path, s.Priority, s.Readable, s.MissingKey),
            LastAccess = Environment.TickCount64,
            RefCount = 0,
        }, (Path: path, Priority: priority, Readable: readable, MissingKey: missingKey));

        Interlocked.Increment(ref entry.RefCount);
        entry.LastAccess = Environment.TickCount64;
        TrimTextureCache();

        if (ct.CanBeCanceled)
        {
            return AwaitWithCancellation(entry.Task, ct);
        }
        return entry.Task;
    }

    private static async Task<Texture2D> LoadTextureAsync(string path, EResLoadPriority priority, bool readable, string missingKey)
    {
        try
        {
            Texture2D tex = await _content.LoadTexture2DAsync(path, Cache, (int)priority,
                readable ? MirTextureSettings.Readable : MirTextureSettings.Default).ConfigureAwait(false);
            if (tex == null) RecordMissing(path, missingKey);
            return tex;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            RecordMissing(path, missingKey);
            throw;
        }
    }

    private static async Task<Texture2D> AwaitWithCancellation(Task<Texture2D> task, CancellationToken ct)
    {
        return await task.WaitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>逻辑地图数据等：按相对路径取字节流（数据服务器根，非图片 CDN）。失败时记入缺失冷却，异常原样抛出。</summary>
    public static async Task<byte[]> GetDataBytesAsync(string relativePath,
        EResLoadPriority priority = EResLoadPriority.Map, CancellationToken ct = default, string missingKey = null)
    {
        string path = Norm(relativePath);
        try
        {
            byte[] bytes = await _content.LoadBytesAsync(path, Cache, (int)priority, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0) RecordMissing(path, missingKey);
            return bytes;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            RecordMissing(path, missingKey);
            throw;
        }
    }
    /// <summary>便捷重载：直接以 ct 作为第二参数。</summary>
    public static Task<byte[]> GetDataBytesAsync(string relativePath, CancellationToken ct)
    {
        return GetDataBytesAsync(relativePath, EResLoadPriority.Map, ct);
    }
}
