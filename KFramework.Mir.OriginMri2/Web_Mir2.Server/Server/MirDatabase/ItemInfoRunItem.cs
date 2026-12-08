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
    }
    public string Name
    {
        get { return Info.Name; }
    }
    // 原始传奇品质（1config.item[col9]），客户端物品格品质框用；服务器不参与逻辑，仅保持配置表同构。
    public int Quality
    {
        get { return Info.Quality; }
    }
    public ItemType Type
    {
        get { return Info.Type; }
    }
    public ItemGrade Grade
    {
        get { return Info.Grade; }
    }
    public RequiredType RequiredType
    {
        get { return Info.RequiredType; }
    }
    public RequiredClass RequiredClass
    {
        get { return Info.RequiredClass; }
    }
    public RequiredGender RequiredGender
    {
        get { return Info.RequiredGender; }
    }
    public ItemSet Set
    {
        get { return Info.Set; }
    }

    public short Shape
    {
        get { return Info.Shape; }
    }
    public byte Light
    {
        get { return Info.Light; }
    }
    public byte RequiredAmount
    {
        get { return Info.RequiredAmount; }
    }

    public uint Image
    {
        get { return Info.Image; }
    }
    public ushort Durability
    {
        get { return Info.Durability; }
    }

    public uint Price
    {
        get { return Info.Price; }
    }
    // 原始传奇 col16 堆叠上限可达 9999999，配置与网络协议均为 uint（4 字节）。
    public uint StackSize
    {
        get { return Info.StackSize; }
    }

    public bool StartItem
    {
        get { return Info.StartItem; }
    }
    // 新角色赠送数量；默认 1，回城卷等可通过配置表改成 100。
    public int StartItemCount
    {
        get { return Info.StartItemCount; }
    }
    public byte Effect
    {
        get { return Info.Effect; }
    }

    public bool NeedIdentify
    {
        get { return Info.NeedIdentify; }
    }
    public bool ShowGroupPickup
    {
        get { return Info.ShowGroupPickup; }
    }
    public bool GlobalDropNotify
    {
        get { return Info.GlobalDropNotify; }
    }
    public bool ClassBased
    {
        get { return Info.ClassBased; }
    }
    public bool LevelBased
    {
        get { return Info.LevelBased; }
    }
    public bool CanMine
    {
        get { return Info.CanMine; }
    }
    public bool CanFastRun
    {
        get { return Info.CanFastRun; }
    }
    public bool CanAwakening
    {
        get { return Info.CanAwakening; }
    }

    public BindMode Bind
    {
        get { return Info.Bind; }
    }

    public SpecialItemMode Unique
    {
        get { return Info.Unique; }
    }
    public byte RandomStatsId
    {
        get { return Info.RandomStatsId; }
    }
    public RandomItemStat RandomStats { get; set; }
    public string ToolTip
    {
        get { return Info.ToolTip; }
    }

    public byte Slots
    {
        get { return Info.Slots; }
    }

    public Dictionary<int, int> Stats
    {
        get { return Info.Stats; }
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
        Info.Stats = new Dictionary<int, int>();
    }

    public ItemInfoRunItem(BinaryReader reader, int version = int.MaxValue, int customVersion = int.MaxValue)
    {
        Info.Index = reader.ReadInt32();
        Info.Name = reader.ReadString();
        Info.Type = (ItemType)reader.ReadByte();
        Info.Grade = (ItemGrade)reader.ReadByte();
        Info.RequiredType = (RequiredType)reader.ReadByte();
        Info.RequiredClass = (RequiredClass)reader.ReadByte();
        Info.RequiredGender = (RequiredGender)reader.ReadByte();
        Info.Set = (ItemSet)reader.ReadByte();

        Info.Shape = reader.ReadInt16();
        Info.Light = reader.ReadByte();
        Info.RequiredAmount = reader.ReadByte();

        Info.Image = reader.ReadUInt32();
        Info.Durability = reader.ReadUInt16();

        Info.StackSize = reader.ReadUInt32();

        Info.Price = reader.ReadUInt32();

        if (version <= 84)
        {
            Info.Stats = new Dictionary<int, int>();
            Stats[(int)Stat.MinAC] = reader.ReadByte();
            Stats[(int)Stat.MaxAC] = reader.ReadByte();
            Stats[(int)Stat.MinMAC] = reader.ReadByte();
            Stats[(int)Stat.MaxMAC] = reader.ReadByte();
            Stats[(int)Stat.MinDC] = reader.ReadByte();
            Stats[(int)Stat.MaxDC] = reader.ReadByte();
            Stats[(int)Stat.MinMC] = reader.ReadByte();
            Stats[(int)Stat.MaxMC] = reader.ReadByte();
            Stats[(int)Stat.MinSC] = reader.ReadByte();
            Stats[(int)Stat.MaxSC] = reader.ReadByte();
            Stats[(int)Stat.HP] = reader.ReadUInt16();
            Stats[(int)Stat.MP] = reader.ReadUInt16();
            Stats[(int)Stat.Accuracy] = reader.ReadByte();
            Stats[(int)Stat.Agility] = reader.ReadByte();

            Stats[(int)Stat.Luck] = reader.ReadSByte();
            Stats[(int)Stat.AttackSpeed] = reader.ReadSByte();
        }

        Info.StartItem = reader.ReadBoolean();

        if (version <= 84)
        {
        }

        Info.Effect = reader.ReadByte();

        if (version <= 84)
        {
            Stats[(int)Stat.Strong] = reader.ReadByte();
            Stats[(int)Stat.MagicResist] = reader.ReadByte();
            Stats[(int)Stat.PoisonResist] = reader.ReadByte();
            Stats[(int)Stat.HealthRecovery] = reader.ReadByte();
            Stats[(int)Stat.SpellRecovery] = reader.ReadByte();
            Stats[(int)Stat.PoisonRecovery] = reader.ReadByte();
            Stats[(int)Stat.HPRatePercent] = reader.ReadByte();
            Stats[(int)Stat.MPRatePercent] = reader.ReadByte();
            Stats[(int)Stat.CriticalRate] = reader.ReadByte();
            Stats[(int)Stat.CriticalDamage] = reader.ReadByte();
        }

        byte bools = reader.ReadByte();
        Info.NeedIdentify = (bools & 0x01) == 0x01;
        Info.ShowGroupPickup = (bools & 0x02) == 0x02;
        Info.ClassBased = (bools & 0x04) == 0x04;
        Info.LevelBased = (bools & 0x08) == 0x08;
        Info.CanMine = (bools & 0x10) == 0x10;

        if (version >= 77)
        {
            Info.GlobalDropNotify = (bools & 0x20) == 0x20;
        }

        if (version <= 84)
        {
            Stats[(int)Stat.MaxACRatePercent] = reader.ReadByte();
            Stats[(int)Stat.MaxMACRatePercent] = reader.ReadByte();
            Stats[(int)Stat.Holy] = reader.ReadByte();
            Stats[(int)Stat.Freezing] = reader.ReadByte();
            Stats[(int)Stat.PoisonAttack] = reader.ReadByte();
        }

        Info.Bind = (BindMode)reader.ReadInt16();

        if (version <= 84)
        {
            Stats[(int)Stat.Reflect] = reader.ReadByte();
            Stats[(int)Stat.HPDrainRatePercent] = reader.ReadByte();
        }

        Info.Unique = (SpecialItemMode)reader.ReadInt16();
        Info.RandomStatsId = reader.ReadByte();

        Info.CanFastRun = reader.ReadBoolean();

        Info.CanAwakening = reader.ReadBoolean();

        if (version > 83)
        {
            Info.Slots = reader.ReadByte();
        }

        if (version > 84)
        {
            Info.Stats = new Dictionary<int, int>();
            int statCount = reader.ReadInt32();
            for (int i = 0; i < statCount; i++)
            {
                Info.Stats[reader.ReadByte()] = reader.ReadInt32();
            }
        }

        bool isTooltip = reader.ReadBoolean();
        if (isTooltip)
        {
            Info.ToolTip = reader.ReadString();
        }

        if (version < 70) //before db version 70 all specialitems had wedding rings disabled, after that it became a server option
        {
            if ((Type == ItemType.Ring) && (Unique != SpecialItemMode.None))
                Info.Bind |= BindMode.NoWeddingRing;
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

        writer.Write(Stats.Count);
        foreach (var pair in Stats)
        {
            writer.Write((byte)pair.Key);
            writer.Write(pair.Value);
        }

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