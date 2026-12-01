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
        set { Info.ItemIndex = value; }
    }
    public int GIndex
    {
        get { return Info.GIndex; }
        set { Info.GIndex = value; }
    }
    public ItemInfoRunItem Item { get; set; }
    public uint GoldPrice
    {
        get { return Info.GoldPrice; }
        set { Info.GoldPrice = value; }
    }
    public uint CreditPrice
    {
        get { return Info.CreditPrice; }
        set { Info.CreditPrice = value; }
    }
    public ushort Count
    {
        get { return Info.Count; }
        set { Info.Count = value; }
    }
    public string Class
    {
        get { return Info.Class; }
        set { Info.Class = value; }
    }
    public string Category
    {
        get { return Info.Category; }
        set { Info.Category = value; }
    }
    public int Stock
    {
        get { return Info.Stock; }
        set { Info.Stock = value; }
    }
    public bool iStock
    {
        get { return Info.iStock; }
        set { Info.iStock = value; }
    }
    public bool Deal
    {
        get { return Info.Deal; }
        set { Info.Deal = value; }
    }
    public bool TopItem
    {
        get { return Info.TopItem; }
        set { Info.TopItem = value; }
    }
    public DateTime Date
    {
        get { return Info.Date; }
        set { Info.Date = value; }
    }
    public bool CanBuyGold
    {
        get { return Info.CanBuyGold; }
        set { Info.CanBuyGold = value; }
    }
    public bool CanBuyCredit
    {
        get { return Info.CanBuyCredit; }
        set { Info.CanBuyCredit = value; }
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
        ItemIndex = reader.ReadInt32();
        GIndex = reader.ReadInt32();
        GoldPrice = reader.ReadUInt32();
        CreditPrice = reader.ReadUInt32();
        if (version <= 84)
        {
            Count = (ushort)reader.ReadUInt32();
        }
        else
        {
            Count = reader.ReadUInt16();
        }
        Class = reader.ReadString();
        Category = reader.ReadString();
        Stock = reader.ReadInt32();
        iStock = reader.ReadBoolean();
        Deal = reader.ReadBoolean();
        TopItem = reader.ReadBoolean();
        Date = DateTime.FromBinary(reader.ReadInt64());
        if (version > 105)
        {
            CanBuyCredit = reader.ReadBoolean();
            CanBuyGold = reader.ReadBoolean();
        }

    }

    public GameShopItemRunItem(BinaryReader reader, bool packet = false)
    {
        ItemIndex = reader.ReadInt32();
        GIndex = reader.ReadInt32();
        Item = new ItemInfoRunItem(reader);
        GoldPrice = reader.ReadUInt32();
        CreditPrice = reader.ReadUInt32();
        Count = reader.ReadUInt16();
        Class = reader.ReadString();
        Category = reader.ReadString();
        Stock = reader.ReadInt32();
        iStock = reader.ReadBoolean();
        Deal = reader.ReadBoolean();
        TopItem = reader.ReadBoolean();
        Date = DateTime.FromBinary(reader.ReadInt64());
        CanBuyCredit = reader.ReadBoolean();
        CanBuyGold = reader.ReadBoolean();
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