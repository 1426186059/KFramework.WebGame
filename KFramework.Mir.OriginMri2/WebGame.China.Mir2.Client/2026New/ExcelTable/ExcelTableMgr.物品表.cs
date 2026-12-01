// 物品表调用方法（集合定义在主文件 ExcelTableMgr.cs）。
public static partial class ExcelTableMgr
{
    /// <summary>按物品 Index 查表：补全协议截断的 uint 图标号与 OriginModel 外观模型号。</summary>
    public static bool TryGetItem(int index, out ItemInfoTable item)
    {
        item = null;
        return _itemsByIndex != null && _itemsByIndex.TryGetValue(index, out item) && item != null;
    }

    /// <summary>取物品图标号（完整 uint，不走协议 ushort 截断）。</summary>
    public static uint GetItemImage(int index)
    {
        return TryGetItem(index, out ItemInfoTable item) ? item.Image : 0u;
    }

    /// <summary>取物品在原始传奇中的外观模型号（男/女 或单号）。</summary>
    public static string GetItemOriginModel(int index)
    {
        return TryGetItem(index, out ItemInfoTable item) ? item.OriginModel : string.Empty;
    }
}
