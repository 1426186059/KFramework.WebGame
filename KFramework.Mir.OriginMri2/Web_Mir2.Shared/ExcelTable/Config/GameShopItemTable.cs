// 元宝商城物品配置表 DTO，统一放 Server/ExcelConfig 目录管理。
// 从 Library/Data/ItemData.cs 迁出（类体未改动，仅换文件位置）。

namespace Web_Mir2.Shared
{
public sealed class GameShopItemTable
{
    public int ItemIndex { get; set; }
    public int GIndex { get; set; }
    public ItemInfoTable Info { get; set; }
    public uint GoldPrice { get; set; } = 0;
    public uint CreditPrice { get; set; } = 0;
    public ushort Count { get; set; } = 1;
    public string Class { get; set; } = "";
    public string Category { get; set; } = "";
    public int Stock { get; set; } = 0;
    public bool iStock { get; set; } = false;
    public bool Deal { get; set; } = false;
    public bool TopItem { get; set; } = false;
    public DateTime Date { get; set; }
    public bool CanBuyGold { get; set; } = false;
    public bool CanBuyCredit { get; set; } = false;

    public GameShopItemTable()
    {
    }

    public override string ToString()
    {
        return string.Format("{0}: {1}", GIndex, Info.Name);
    }

}

}