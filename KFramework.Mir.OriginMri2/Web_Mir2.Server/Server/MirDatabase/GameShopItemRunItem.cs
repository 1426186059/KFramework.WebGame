using Web_Mir2.Shared;
// 元宝商城物品配置表 DTO，统一放 Server/ExcelConfig 目录管理。
// 从 Library/Data/ItemData.cs 迁出（类体未改动，仅换文件位置）。

namespace Server.MirDatabase
{
public class GameShopItemRunItem
{
    public GameShopItemTable Info { get; set; } = new GameShopItemTable();
    public int ItemIndex
    {
        get { return Info.ItemIndex; }
    }
    public int GIndex
    {
        get { return Info.GIndex; }
    }
    public ItemInfoRunItem Item { get; set; }
    public uint GoldPrice
    {
        get { return Info.GoldPrice; }
    }
    public uint CreditPrice
    {
        get { return Info.CreditPrice; }
    }
    public ushort Count
    {
        get { return Info.Count; }
    }
    public string Class
    {
        get { return Info.Class; }
    }
    public string Category
    {
        get { return Info.Category; }
    }
    public int Stock
    {
        get { return Info.Stock; }
    }
    public bool iStock
    {
        get { return Info.iStock; }
    }
    public bool Deal
    {
        get { return Info.Deal; }
    }
    public bool TopItem
    {
        get { return Info.TopItem; }
    }
    public DateTime Date
    {
        get { return Info.Date; }
    }
    public bool CanBuyGold
    {
        get { return Info.CanBuyGold; }
    }
    public bool CanBuyCredit
    {
        get { return Info.CanBuyCredit; }
    }
        public GameShopItemRunItem(GameShopItemTable info)
        {
            Info = info ?? new GameShopItemTable();
        }

    public GameShopItemRunItem()
    {
    }

    public GameShopItemRunItem(BinaryReader reader, int version = int.MaxValue, int Customversion = int.MaxValue)
    {
        Info.ItemIndex = reader.ReadInt32();
        Info.GIndex = reader.ReadInt32();
        Info.GoldPrice = reader.ReadUInt32();
        Info.CreditPrice = reader.ReadUInt32();
        if (version <= 84)
        {
            Info.Count = (ushort)reader.ReadUInt32();
        }
        else
        {
            Info.Count = reader.ReadUInt16();
        }
        Info.Class = reader.ReadString();
        Info.Category = reader.ReadString();
        Info.Stock = reader.ReadInt32();
        Info.iStock = reader.ReadBoolean();
        Info.Deal = reader.ReadBoolean();
        Info.TopItem = reader.ReadBoolean();
        Info.Date = DateTime.FromBinary(reader.ReadInt64());
        if (version > 105)
        {
            Info.CanBuyCredit = reader.ReadBoolean();
            Info.CanBuyGold = reader.ReadBoolean();
        }

    }

    public GameShopItemRunItem(BinaryReader reader, bool packet = false)
    {
        Info.ItemIndex = reader.ReadInt32();
        Info.GIndex = reader.ReadInt32();
        Item = new ItemInfoRunItem(reader);
        Info.GoldPrice = reader.ReadUInt32();
        Info.CreditPrice = reader.ReadUInt32();
        Info.Count = reader.ReadUInt16();
        Info.Class = reader.ReadString();
        Info.Category = reader.ReadString();
        Info.Stock = reader.ReadInt32();
        Info.iStock = reader.ReadBoolean();
        Info.Deal = reader.ReadBoolean();
        Info.TopItem = reader.ReadBoolean();
        Info.Date = DateTime.FromBinary(reader.ReadInt64());
        Info.CanBuyCredit = reader.ReadBoolean();
        Info.CanBuyGold = reader.ReadBoolean();
    }

    public void Save(BinaryWriter writer, bool packet = false)
    {
        writer.Write(ItemIndex);
        writer.Write(GIndex);
        if (packet) Item.Save(writer);
        writer.Write(GoldPrice);
        writer.Write(CreditPrice);
        writer.Write(Count);
        writer.Write(Class);
        writer.Write(Category);
        writer.Write(Stock);
        writer.Write(iStock);
        writer.Write(Deal);
        writer.Write(TopItem);
        writer.Write(Date.ToBinary());
        writer.Write(CanBuyCredit);
        writer.Write(CanBuyGold);
    }

    public override string ToString()
    {
        return string.Format("{0}: {1}", GIndex, Item != null ? Item.Name : string.Empty);
    }

}

}