using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// 地图地板瓦片图片的加载与缓存：从 MapControl.cs 拆出的 partial，主文件只保留 DrawFloor 的调用。
// 缺失冷却复用通用 Mir2MissingThrottle，按瓦片 index 记 key，TTL 内不再重试也不计入 pending。
public sealed partial class MapControl
{
    private readonly Dictionary<int, KFramework.MonoGame.Texture2D> _mapTileCache = new Dictionary<int, KFramework.MonoGame.Texture2D>();
    private readonly HashSet<int> _mapTileLoading = new HashSet<int>();
    // 地图瓦片专属的缺失节流实例，与资源层 path 冷却、物品/图集数值 key 冷却相互独立。
    private readonly Mir2MissingThrottle<int> _missingTile = new(ttlMs: Mir2OriginResource.MissingTtlMs);

    private int _tilesReady;              // 本次切图已就绪瓦片数，仅采样日志用

    /// <summary>切图：清缓存/在途/缺失冷却，并重置采样计数。</summary>
    private void ResetMapTiles()
    {
        _mapTileCache.Clear();
        _mapTileLoading.Clear();
        _missingTile.Clear();
        _tilesReady = 0;
    }

    /// <summary>该瓦片是否处于缺失冷却中；DrawFloor 据此决定是否计入 pending。</summary>
    private bool IsMapTileMissing(int index)
    {
        return _missingTile.IsMissing(index);
    }

    /// <summary>取瓦片纹理；未就绪返回 null，并按需发起一次异步加载。</summary>
    private KFramework.MonoGame.Texture2D GetMapTile(int index)
    {
        if (_mapTileCache.TryGetValue(index, out var t)) { return t; }
        if (_missingTile.IsMissing(index)) { return null; }
        if (_mapTileLoading.Add(index)) { _ = LoadMapTileAsync(index); }
        return null;
    }

    private async Task LoadMapTileAsync(int index)
    {
        try
        {
            var tex = await Mir2OriginResource.GetMapTileTextureAsync(MapImg, index).ConfigureAwait(false);
            if (tex != null)
            {
                _mapTileCache[index] = tex;
            }
            else
            {
                _missingTile.MarkMissing(index);    // 404 进冷却，TTL 内不再每帧重试
            }
            _tilesReady++;
        }
        catch (Exception ex)
        {
            if (_missingTile.MarkMissing(index))   // 失败日志按 key 只打首次
            {
                KFramework.MonoGame.PrintTool.Log("[Map] 瓦片加载失败 img=" + MapImg + " idx=" + index + " " + ex.Message);
            }
        }
        finally
        {
            _mapTileLoading.Remove(index);
        }
    }
}
