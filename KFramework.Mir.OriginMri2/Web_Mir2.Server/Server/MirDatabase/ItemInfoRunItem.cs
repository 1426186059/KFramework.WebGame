// 原始传奇/运行时物品配置表 DTO，统一放 Server/ExcelConfig 目录管理。
// 从 Library/Data/ItemData.cs 迁出（类体未改动，仅换文件位置）。

using System.Text.RegularExpressions;

namespace Server.MirDatabase
{
public class ItemInfoRunItem
{
    public ItemInfoTable Info { get; set; } = new ItemInfoTable();
    public int Index
    {
        get { return Info.Index; }
        set { Info.Index = value; }
    }
    public string Name
    {
        get { return Info.Name; }
        set { Info.Name = value; }
    }
    // 原始传奇品质（1config.item[col9]），客户端物品格品质框用；服务器不参与逻辑，仅保持配置表同构。
    public int Quality
    {
        get { return Info.Quality; }
        set { Info.Quality = value; }
    }
    public ItemType Type
    {
        get { return Info.Type; }
        set { Info.Type = value; }
    }
    public ItemGrade Grade
    {
        get { return Info.Grade; }
        set { Info.Grade = value; }
    }
    public RequiredType RequiredType
    {
        get { return Info.RequiredType; }
        set { Info.RequiredType = value; }
    }
    public RequiredClass RequiredClass
    {
        get { return Info.RequiredClass; }
        set { Info.RequiredClass = value; }
    }
    public RequiredGender RequiredGender
    {
        get { return Info.RequiredGender; }
        set { Info.RequiredGender = value; }
    }
    public ItemSet Set
    {
        get { return Info.Set; }
        set { Info.Set = value; }
    }

    public short Shape
    {
        get { return Info.Shape; }
        set { Info.Shape = value; }
    }
    public byte Light
    {
        get { return Info.Light; }
        set { Info.Light = value; }
    }
    public byte RequiredAmount
    {
        get { return Info.RequiredAmount; }
        set { Info.RequiredAmount = value; }
    }

    public uint Image
    {
        get { return Info.Image; }
        set { Info.Image = value; }
    }
    public ushort Durability
    {
        get { return Info.Durability; }
        set { Info.Durability = value; }
    }

    public uint Price
    {
        get { return Info.Price; }
        set { Info.Price = value; }
    }
    // 原始传奇 col16 堆叠上限可达 9999999，配置与网络协议均为 uint（4 字节）。
    public uint StackSize
    {
        get { return Info.StackSize; }
        set { Info.StackSize = value; }
    }

    public bool StartItem
    {
        get { return Info.StartItem; }
        set { Info.StartItem = value; }
    }
    // 新角色赠送数量；默认 1，回城卷等可通过配置表改成 100。
    public int StartItemCount
    {
        get { return Info.StartItemCount; }
        set { Info.StartItemCount = value; }
    }
    public byte Effect
    {
        get { return Info.Effect; }
        set { Info.Effect = value; }
    }

    public bool NeedIdentify
    {
        get { return Info.NeedIdentify; }
        set { Info.NeedIdentify = value; }
    }
    public bool ShowGroupPickup
    {
        get { return Info.ShowGroupPickup; }
        set { Info.ShowGroupPickup = value; }
    }
    public bool GlobalDropNotify
    {
        get { return Info.GlobalDropNotify; }
        set { Info.GlobalDropNotify = value; }
    }
    public bool ClassBased
    {
        get { return Info.ClassBased; }
        set { Info.ClassBased = value; }
    }
    public bool LevelBased
    {
        get { return Info.LevelBased; }
        set { Info.LevelBased = value; }
    }
    public bool CanMine
    {
        get { return Info.CanMine; }
        set { Info.CanMine = value; }
    }
    public bool CanFastRun
    {
        get { return Info.CanFastRun; }
        set { Info.CanFastRun = value; }
    }
    public bool CanAwakening
    {
        get { return Info.CanAwakening; }
        set { Info.CanAwakening = value; }
    }

    public BindMode Bind
    {
        get { return Info.Bind; }
        set { Info.Bind = value; }
    }

    public SpecialItemMode Unique
    {
        get { return Info.Unique; }
        set { Info.Unique = value; }
    }
    public byte RandomStatsId
    {
        get { return Info.RandomStatsId; }
        set { Info.RandomStatsId = value; }
    }
    public RandomItemStat RandomStats { get; set; }
    public string ToolTip
    {
        get { return Info.ToolTip; }
        set { Info.ToolTip = value; }
    }

    public byte Slots
    {
        get { return Info.Slots; }
        set { Info.Slots = value; }
    }

    public Stats Stats
    {
        get { return Info.Stats; }
        set { Info.Stats = value; }
    }

    public bool IsConsumable
    {
        get { return Type == ItemType.Potion || Type == ItemType.Scroll || Type == ItemType.Food || Type == ItemType.Transform || Type == ItemType.Script; }
    }
    public bool IsFishingRod
    {
        get { return Globals.FishingRodShapes.Contains(Shape); }
    }

    public string FriendlyName
    {
        get
        {
            string temp = Name;
            temp = Regex.Replace(temp, @"\d+$", string.Empty); //hides end numbers
            temp = Regex.Replace(temp, @"\[[^\]]*\]", string.Empty); //hides square brackets

            return temp;
        }
    }
        public ItemInfoRunItem(ItemInfoTable info)
        {
            Info = info ?? new ItemInfoTable();
        }

    public ItemInfoRunItem()
    {
        Stats = new Stats();
    }

    public ItemInfoRunItem(BinaryReader reader, int version = int.MaxValue, int customVersion = int.MaxValue)
    {
        Index = reader.ReadInt32();
        Name = reader.ReadString();
        Type = (ItemType)reader.ReadByte();
        Grade = (ItemGrade)reader.ReadByte();
        RequiredType = (RequiredType)reader.ReadByte();
        RequiredClass = (RequiredClass)reader.ReadByte();
        RequiredGender = (RequiredGender)reader.ReadByte();
        Set = (ItemSet)reader.ReadByte();

        Shape = reader.ReadInt16();
        Light = reader.ReadByte();
        RequiredAmount = reader.ReadByte();

        Image = reader.ReadUInt32();
        Durability = reader.ReadUInt16();

        StackSize = reader.ReadUInt32();

        Price = reader.ReadUInt32();

        if (version <= 84)
        {
            Stats = new Stats();
            Stats[Stat.MinAC] = reader.ReadByte();
            Stats[Stat.MaxAC] = reader.ReadByte();
            Stats[Stat.MinMAC] = reader.ReadByte();
            Stats[Stat.MaxMAC] = reader.ReadByte();
            Stats[Stat.MinDC] = reader.ReadByte();
            Stats[Stat.MaxDC] = reader.ReadByte();
            Stats[Stat.MinMC] = reader.ReadByte();
            Stats[Stat.MaxMC] = reader.ReadByte();
            Stats[Stat.MinSC] = reader.ReadByte();
            Stats[Stat.MaxSC] = reader.ReadByte();
            Stats[Stat.HP] = reader.ReadUInt16();
            Stats[Stat.MP] = reader.ReadUInt16();
            Stats[Stat.Accuracy] = reader.ReadByte();
            Stats[Stat.Agility] = reader.ReadByte();

            Stats[Stat.Luck] = reader.ReadSByte();
            Stats[Stat.AttackSpeed] = reader.ReadSByte();
        }

        StartItem = reader.ReadBoolean();

        if (version <= 84)
        {
        }

        Effect = reader.ReadByte();

        if (version <= 84)
        {
            Stats[Stat.Strong] = reader.ReadByte();
            Stats[Stat.MagicResist] = reader.ReadByte();
            Stats[Stat.PoisonResist] = reader.ReadByte();
            Stats[Stat.HealthRecovery] = reader.ReadByte();
            Stats[Stat.SpellRecovery] = reader.ReadByte();
            Stats[Stat.PoisonRecovery] = reader.ReadByte();
            Stats[Stat.HPRatePercent] = reader.ReadByte();
            Stats[Stat.MPRatePercent] = reader.ReadByte();
            Stats[Stat.CriticalRate] = reader.ReadByte();
            Stats[Stat.CriticalDamage] = reader.ReadByte();
        }

        byte bools = reader.ReadByte();
        NeedIdentify = (bools & 0x01) == 0x01;
        ShowGroupPickup = (bools & 0x02) == 0x02;
        ClassBased = (bools & 0x04) == 0x04;
        LevelBased = (bools & 0x08) == 0x08;
        CanMine = (bools & 0x10) == 0x10;

        if (version >= 77)
        {
            GlobalDropNotify = (bools & 0x20) == 0x20;
        }

        if (version <= 84)
        {
            Stats[Stat.MaxACRatePercent] = reader.ReadByte();
            Stats[Stat.MaxMACRatePercent] = reader.ReadByte();
            Stats[Stat.Holy] = reader.ReadByte();
            Stats[Stat.Freezing] = reader.ReadByte();
            Stats[Stat.PoisonAttack] = reader.ReadByte();
        }

        Bind = (BindMode)reader.ReadInt16();

        if (version <= 84)
        {
            Stats[Stat.Reflect] = reader.ReadByte();
            Stats[Stat.HPDrainRatePercent] = reader.ReadByte();
        }

        Unique = (SpecialItemMode)reader.ReadInt16();
        RandomStatsId = reader.ReadByte();

        CanFastRun = reader.ReadBoolean();

        CanAwakening = reader.ReadBoolean();

        if (version > 83)
        {
            Slots = reader.ReadByte();
        }

        if (version > 84)
        {
            Stats = new Stats(reader, version, customVersion);
        }

        bool isTooltip = reader.ReadBoolean();
        if (isTooltip)
        {
            ToolTip = reader.ReadString();
        }

        if (version < 70) //before db version 70 all specialitems had wedding rings disabled, after that it became a server option
        {
            if ((Type == ItemType.Ring) && (Unique != SpecialItemMode.None))
                Bind |= BindMode.NoWeddingRing;
        }
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Index);
        writer.Write(Name);
        writer.Write((byte)Type);
        writer.Write((byte)Grade);
        writer.Write((byte)RequiredType);
        writer.Write((byte)RequiredClass);
        writer.Write((byte)RequiredGender);
        writer.Write((byte)Set);

        writer.Write(Shape);
        writer.Write(Light);
        writer.Write(RequiredAmount);

        // Image/StackSize 两端均为 uint，协议写 4 字节；Durability 为 ushort，不能漏写（漏写会让客户端 ReadUInt16 错位到 StackSize，最终 EOF）。
        writer.Write(Image);
        writer.Write(Durability);

        writer.Write(StackSize);
        writer.Write(Price);

        writer.Write(StartItem);

        writer.Write(Effect);

        byte bools = 0;
        if (NeedIdentify) bools |= 0x01;
        if (ShowGroupPickup) bools |= 0x02;
        if (ClassBased) bools |= 0x04;
        if (LevelBased) bools |= 0x08;
        if (CanMine) bools |= 0x10;
        if (GlobalDropNotify) bools |= 0x20;
        writer.Write(bools);

        writer.Write((short)Bind);
        writer.Write((short)Unique);

        writer.Write(RandomStatsId);

        writer.Write(CanFastRun);
        writer.Write(CanAwakening);
        writer.Write(Slots);

        Stats.Save(writer);

        writer.Write(ToolTip != null);
        if (ToolTip != null)
            writer.Write(ToolTip);
    }

    public static ItemInfoRunItem FromText(string text)
    {
        return null;
    }

    public string ToText()
    {
        return null;
    }

    public override string ToString()
    {
        return string.Format("{0}: {1}", Index, Name);
    }

}

}