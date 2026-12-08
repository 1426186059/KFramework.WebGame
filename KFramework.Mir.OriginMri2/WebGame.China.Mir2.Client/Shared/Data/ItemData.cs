public class UserItem
{
    /// <summary>
    /// 底层 proto 对象：网络收包时直接持有它，标量字段用属性代理读写，彻底干掉 FromProto/ToProto 的逐字段复制。
    /// 引用类型（Slots / AddedStats / Awake / ExpireInfo / RentalInformation / SealedInfo）因类型不同仍需转换一次。
    /// </summary>
    public readonly Web_Mir2.Shared.Protocol.PUserItem Proto;

    public ulong UniqueID { get => Proto.UniqueID; set => Proto.UniqueID = value; }
    public int ItemIndex { get => Proto.ItemIndex; set => Proto.ItemIndex = value; }

    /// <summary>客户端本地查表得到的物品配置（proto 不传，按 ItemIndex 查表）。</summary>
    public ItemInfoTable Info;

    public ushort CurrentDura { get => (ushort)Proto.CurrentDura; set => Proto.CurrentDura = value; }
    public ushort MaxDura { get => (ushort)Proto.MaxDura; set => Proto.MaxDura = value; }
    public ushort Count { get => (ushort)Proto.Count; set => Proto.Count = value; }

    /// <summary>宝石数量：proto 无此字段，客户端本地用。</summary>
    public ushort GemCount = 0;

    public RefinedValue RefinedValue { get => (RefinedValue)Proto.RefinedValue; set => Proto.RefinedValue = (int)value; }
    public byte RefineAdded { get => (byte)Proto.RefineAdded; set => Proto.RefineAdded = value; }
    public int RefineSuccessChance { get => Proto.RefineSuccessChance; set => Proto.RefineSuccessChance = value; }

    public bool DuraChanged { get => Proto.DuraChanged; set => Proto.DuraChanged = value; }
    public int SoulBoundId { get => Proto.SoulBoundId; set => Proto.SoulBoundId = value; }
    public bool Identified { get => Proto.Identified; set => Proto.Identified = value; }
    public bool Cursed { get => Proto.Cursed; set => Proto.Cursed = value; }

    public int WeddingRing { get => Proto.WeddingRing; set => Proto.WeddingRing = value; }

    public UserItem[] Slots;

    public DateTime BuybackExpiryDate
    {
        get => DateTime.FromBinary(Proto.BuybackExpiryDate);
        set => Proto.BuybackExpiryDate = value.ToBinary();
    }

    public ExpireInfo ExpireInfo;
    public RentalInformation RentalInformation;
    public SealedInfo SealedInfo;

    public bool IsShopItem { get => Proto.IsShopItem; set => Proto.IsShopItem = value; }

    // 原始传奇商店价格（NPCGoods 包下发）：0=金币/1=元宝/2=传奇币
    public byte ShopCurrencyType { get => (byte)Proto.ShopCurrencyType; set => Proto.ShopCurrencyType = value; }
    public uint ShopPrice { get => Proto.ShopPrice; set => Proto.ShopPrice = value; }

    public Awake Awake;
    public Stats AddedStats;

    /// <summary>GM 制造标记：proto 无此字段，客户端本地用。</summary>
    public bool GMMade { get; set; }

    public bool IsAdded
    {
        get { return AddedStats.Count > 0 || Slots.Length > Info.Slots; }
    }


    public string FriendlyName
    {
        get { return Count > 1 ? string.Format("{0} ({1})", Info.FriendlyName, Count) : Info.FriendlyName; }
    }

    /// <summary>
    /// 从网络下发的 proto 直接包装：标量字段零拷贝（属性代理到 p），引用类型转换一次。
    /// 这是客户端收包的主构造路径，替代旧的逐字段复制 + GetUninitializedObject。
    /// </summary>
    public UserItem(Web_Mir2.Shared.Protocol.PUserItem p)
    {
        Proto = p ?? new Web_Mir2.Shared.Protocol.PUserItem();
        Slots = new UserItem[Proto.Slots.Count];
        for (int i = 0; i < Proto.Slots.Count; i++)
        {
            Slots[i] = Proto.Slots[i] == null ? null : new UserItem(Proto.Slots[i]);
        }
        ExpireInfo = ProtoBridge.FromProtoExpireInfo(Proto.ExpireInfo);
        RentalInformation = ProtoBridge.FromProtoRentalInformation(Proto.RentalInformation);
        SealedInfo = ProtoBridge.FromProtoSealedInfo(Proto.SealedInfo);
        Awake = ProtoBridge.FromProtoAwake(Proto.Awake) ?? new Awake();
        AddedStats = ProtoBridge.FromProtoStats(Proto.AddedStats) ?? new Stats();
        // Info 是查表字段（proto 不传），按 ItemIndex 查本地表；否则 AddItem/Bind 读 Info 会崩。
        if (ExcelTableMgr.TryGetItem(ItemIndex, out var infoTable)) Info = infoTable;
    }

    /// <summary>
    /// 历史存档兼容构造：按老 Mir2 二进制格式读。客户端主路径是网络收包，这个仅为 Shared/Data 里
    /// 仍保留的 Mail/Auction/Recipe/GuildStorage 存档构造编译通过，字段经属性代理写入底层 proto。
    /// </summary>
    public UserItem(BinaryReader reader, int version = int.MaxValue, int customVersion = int.MaxValue)
    {
        Proto = new Web_Mir2.Shared.Protocol.PUserItem();
        UniqueID = reader.ReadUInt64();
        ItemIndex = reader.ReadInt32();
        CurrentDura = reader.ReadUInt16();
        MaxDura = reader.ReadUInt16();
        Count = version <= 84 ? (ushort)reader.ReadUInt32() : reader.ReadUInt16();

        AddedStats = new Stats();
        if (version <= 84)
        {
            AddedStats[Stat.MaxAC] = reader.ReadByte();
            AddedStats[Stat.MaxMAC] = reader.ReadByte();
            AddedStats[Stat.MaxDC] = reader.ReadByte();
            AddedStats[Stat.MaxMC] = reader.ReadByte();
            AddedStats[Stat.MaxSC] = reader.ReadByte();
            AddedStats[Stat.Accuracy] = reader.ReadByte();
            AddedStats[Stat.Agility] = reader.ReadByte();
            AddedStats[Stat.HP] = reader.ReadByte();
            AddedStats[Stat.MP] = reader.ReadByte();
            AddedStats[Stat.AttackSpeed] = reader.ReadSByte();
            AddedStats[Stat.Luck] = reader.ReadSByte();
        }

        SoulBoundId = reader.ReadInt32();
        byte bools = reader.ReadByte();
        Identified = (bools & 0x01) == 0x01;
        Cursed = (bools & 0x02) == 0x02;

        if (version <= 84)
        {
            AddedStats[Stat.Strong] = reader.ReadByte();
            AddedStats[Stat.MagicResist] = reader.ReadByte();
            AddedStats[Stat.PoisonResist] = reader.ReadByte();
            AddedStats[Stat.HealthRecovery] = reader.ReadByte();
            AddedStats[Stat.SpellRecovery] = reader.ReadByte();
            AddedStats[Stat.PoisonRecovery] = reader.ReadByte();
            AddedStats[Stat.CriticalRate] = reader.ReadByte();
            AddedStats[Stat.CriticalDamage] = reader.ReadByte();
            AddedStats[Stat.Freezing] = reader.ReadByte();
            AddedStats[Stat.PoisonAttack] = reader.ReadByte();
        }

        int count = reader.ReadInt32();
        Slots = new UserItem[count];
        for (int i = 0; i < count; i++)
        {
            if (reader.ReadBoolean()) continue;
            Slots[i] = new UserItem(reader, version, customVersion);
        }

        GemCount = version <= 84 ? (ushort)reader.ReadUInt32() : reader.ReadUInt16();
        if (version > 84) AddedStats = new Stats(reader, version, customVersion);
        Awake = new Awake(reader);
        RefinedValue = (RefinedValue)reader.ReadByte();
        RefineAdded = reader.ReadByte();
        if (version > 85) RefineSuccessChance = reader.ReadInt32();
        WeddingRing = reader.ReadInt32();
        if (version < 65) return;
        if (reader.ReadBoolean()) ExpireInfo = new ExpireInfo(reader, version, customVersion);
        if (version < 76) return;
        if (reader.ReadBoolean()) RentalInformation = new RentalInformation(reader, version, customVersion);
        if (version < 83) return;
        IsShopItem = reader.ReadBoolean();
        if (version < 92) return;
        if (reader.ReadBoolean()) SealedInfo = new SealedInfo(reader, version, customVersion);
        if (version > 107) GMMade = reader.ReadBoolean();
    }

    /// <summary>历史存档兼容：按老 Mir2 二进制格式写。</summary>
    public void Save(BinaryWriter writer)
    {
        writer.Write(UniqueID);
        writer.Write(ItemIndex);
        writer.Write(CurrentDura);
        writer.Write(MaxDura);
        writer.Write(Count);
        writer.Write(SoulBoundId);
        byte bools = 0;
        if (Identified) bools |= 0x01;
        if (Cursed) bools |= 0x02;
        writer.Write(bools);
        writer.Write(Slots.Length);
        foreach (var slot in Slots)
        {
            writer.Write(slot == null);
            if (slot != null) slot.Save(writer);
        }
        writer.Write(GemCount);
        AddedStats.Save(writer);
        Awake.Save(writer);
        writer.Write((byte)RefinedValue);
        writer.Write(RefineAdded);
        writer.Write(RefineSuccessChance);
        writer.Write(WeddingRing);
        writer.Write(ExpireInfo != null);
        ExpireInfo?.Save(writer);
        writer.Write(RentalInformation != null);
        RentalInformation?.Save(writer);
        writer.Write(IsShopItem);
        writer.Write(SealedInfo != null);
        SealedInfo?.Save(writer);
        writer.Write(GMMade);
    }

    /// <summary>本地新建（配方材料预览等）：造一个空 proto，标量走属性写入。</summary>
    public UserItem(ItemInfoTable info)
    {
        Proto = new Web_Mir2.Shared.Protocol.PUserItem();
        SoulBoundId = -1;
        ItemIndex = info.Index;
        Info = info;
        Count = 1;
        AddedStats = new Stats();
        Awake = new Awake();
        Slots = new UserItem[0];

        SetSlotSize();
    }

    /// <summary>把本地可能改过的引用类型字段同步回 proto，发包时调用（标量已是代理，无需同步）。</summary>
    public Web_Mir2.Shared.Protocol.PUserItem ToProto()
    {
        Proto.Slots.Clear();
        foreach (var slot in Slots)
        {
            Proto.Slots.Add(slot?.ToProto());
        }
        Proto.ExpireInfo = ProtoBridge.ToProtoExpireInfo(ExpireInfo);
        Proto.RentalInformation = ProtoBridge.ToProtoRentalInformation(RentalInformation);
        Proto.SealedInfo = ProtoBridge.ToProtoSealedInfo(SealedInfo);
        Proto.Awake = ProtoBridge.ToProtoAwake(Awake);
        Proto.AddedStats = ProtoBridge.ToProtoStats(AddedStats);
        return Proto;
    }

    public int GetTotal(Stat type)
    {
        return AddedStats[type] + Info.Stats[type];
    }

    public uint Price()
    {
        if (Info == null) return 0;

        uint p = Info.Price;


        if (Info.Durability > 0)
        {
            float r = ((Info.Price / 2F) / Info.Durability);

            p = (uint)(MaxDura * r);

            if (MaxDura > 0)
                r = CurrentDura / (float)MaxDura;
            else
                r = 0;

            p = (uint)Math.Floor(p / 2F + ((p / 2F) * r) + Info.Price / 2F);
        }


        p = (uint)(p * (AddedStats.Count * 0.1F + 1F));


        return p * Count;
    }
    public uint RepairPrice()
    {
        if (Info == null || Info.Durability == 0)
            return 0;

        var p = Info.Price;

        if (Info.Durability > 0)
        {
            p = (uint)Math.Floor(MaxDura * ((Info.Price / 2F) / Info.Durability) + Info.Price / 2F);
            p = (uint)(p * (AddedStats.Count * 0.1F + 1F));

        }

        var cost = p * Count - Price();

        if (RentalInformation == null)
            return cost;

        return cost * 2;
    }

    public uint Quality()
    {
        uint q = (uint)(AddedStats.Count + Awake.GetAwakeLevel() + 1);

        return q;
    }

    public uint AwakeningPrice()
    {
        if (Info == null) return 0;

        uint p = 1500;

        p = (uint)((p * (1 + Awake.GetAwakeLevel() * 2)) * (uint)Info.Grade);

        return p;
    }

    public uint DisassemblePrice()
    {
        if (Info == null) return 0;

        uint p = 1500 * (uint)Info.Grade;

        p = (uint)(p * ((AddedStats.Count + Awake.GetAwakeLevel()) * 0.1F + 1F));

        return p;
    }

    public uint DowngradePrice()
    {
        if (Info == null) return 0;

        uint p = 3000;

        p = (uint)((p * (1 + (Awake.GetAwakeLevel() + 1) * 2)) * (uint)Info.Grade);

        return p;
    }

    public uint ResetPrice()
    {
        if (Info == null) return 0;

        uint p = 3000 * (uint)Info.Grade;

        p = (uint)(p * (AddedStats.Count * 0.2F + 1F));

        return p;
    }
    public void SetSlotSize(int? size = null)
    {
        if (size == null)
        {
            switch (Info.Type)
            {
                case ItemType.Mount:
                    if (Info.Shape < 7)
                        size = 4;
                    else if (Info.Shape < 12)
                        size = 5;
                    break;
                case ItemType.Weapon:
                    if (Info.Shape == 49 || Info.Shape == 50)
                        size = 5;
                    break;
            }
        }

        if (size == null && Info == null) return;
        if (size != null && size == Slots.Length) return;
        if (size == null && Info != null && Info.Slots == Slots.Length) return;

        Array.Resize(ref Slots, size ?? Info.Slots);
    }

    public ushort Image
    {
        get
        {
            switch (Info.Type)
            {
                case ItemType.Amulet:
                    if (Info.StackSize > 0)
                    {
                        switch (Info.Shape)
                        {
                            case 0: //Amulet
                                if (Count >= 300) return 3662;
                                if (Count >= 200) return 3661;
                                if (Count >= 100) return 3660;
                                return 3660;
                            case 1: //Grey Poison
                                if (Count >= 150) return 3675;
                                if (Count >= 100) return 2960;
                                if (Count >= 50) return 3674;
                                return 3673;
                            case 2: //Yellow Poison
                                if (Count >= 150) return 3672;
                                if (Count >= 100) return 2961;
                                if (Count >= 50) return 3671;
                                return 3670;
                        }
                    }
                    break;
            }


            return (ushort)Info.Image;
        }
    }

    public UserItem Clone()
    {
        // proto 拷贝构造一次性深拷贝全部标量字段，比旧版逐个赋值更完整（含 RefinedValue/ShopPrice 等）。
        Web_Mir2.Shared.Protocol.PUserItem copy = new Web_Mir2.Shared.Protocol.PUserItem(ToProto());
        UserItem item = new UserItem(copy)
        {
            Info = Info,
            GemCount = GemCount,
            Slots = Slots,
            AddedStats = new Stats(AddedStats),
            Awake = Awake,
            ExpireInfo = ExpireInfo,
            RentalInformation = RentalInformation,
            SealedInfo = SealedInfo,
            GMMade = GMMade
        };
        return item;
    }

}

public class ExpireInfo
{
    /// <summary>底层 proto：标量字段代理到它，收包零复制。</summary>
    public readonly Web_Mir2.Shared.Protocol.PExpireInfo Proto;

    public DateTime ExpiryDate
    {
        get => DateTime.FromBinary(Proto.ExpiryDate);
        set => Proto.ExpiryDate = value.ToBinary();
    }

    public ExpireInfo() : this(new Web_Mir2.Shared.Protocol.PExpireInfo()) { }

    public ExpireInfo(Web_Mir2.Shared.Protocol.PExpireInfo proto)
    {
        Proto = proto ?? new Web_Mir2.Shared.Protocol.PExpireInfo();
    }

    public ExpireInfo(BinaryReader reader, int version = int.MaxValue, int Customversion = int.MaxValue)
        : this()
    {
        ExpiryDate = DateTime.FromBinary(reader.ReadInt64());
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(ExpiryDate.ToBinary());
    }

    public Web_Mir2.Shared.Protocol.PExpireInfo ToProto() => Proto;
}

public class SealedInfo
{
    /// <summary>底层 proto：标量字段代理到它，收包零复制。</summary>
    public readonly Web_Mir2.Shared.Protocol.PSealedInfo Proto;

    public DateTime ExpiryDate
    {
        get => DateTime.FromBinary(Proto.ExpiryDate);
        set => Proto.ExpiryDate = value.ToBinary();
    }

    public DateTime NextSealDate
    {
        get => DateTime.FromBinary(Proto.NextSealDate);
        set => Proto.NextSealDate = value.ToBinary();
    }

    public SealedInfo() : this(new Web_Mir2.Shared.Protocol.PSealedInfo()) { }

    public SealedInfo(Web_Mir2.Shared.Protocol.PSealedInfo proto)
    {
        Proto = proto ?? new Web_Mir2.Shared.Protocol.PSealedInfo();
    }

    public SealedInfo(BinaryReader reader, int version = int.MaxValue, int Customversion = int.MaxValue)
        : this()
    {
        ExpiryDate = DateTime.FromBinary(reader.ReadInt64());
        if (version > 92)
        {
            NextSealDate = DateTime.FromBinary(reader.ReadInt64());
        }
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(ExpiryDate.ToBinary());
        writer.Write(NextSealDate.ToBinary());
    }

    public Web_Mir2.Shared.Protocol.PSealedInfo ToProto() => Proto;
}

public class RentalInformation
{
    /// <summary>底层 proto：标量字段代理到它，收包零复制。</summary>
    public readonly Web_Mir2.Shared.Protocol.PRentalInformation Proto;

    public string OwnerName { get => Proto.OwnerName; set => Proto.OwnerName = value; }
    public BindMode BindingFlags { get => (BindMode)Proto.BindingFlags; set => Proto.BindingFlags = (int)value; }
    public DateTime ExpiryDate
    {
        get => DateTime.FromBinary(Proto.ExpiryDate);
        set => Proto.ExpiryDate = value.ToBinary();
    }
    public bool RentalLocked { get => Proto.RentalLocked; set => Proto.RentalLocked = value; }

    public RentalInformation() : this(new Web_Mir2.Shared.Protocol.PRentalInformation()) { }

    public RentalInformation(Web_Mir2.Shared.Protocol.PRentalInformation proto)
    {
        Proto = proto ?? new Web_Mir2.Shared.Protocol.PRentalInformation();
    }

    public RentalInformation(BinaryReader reader, int version = int.MaxValue, int CustomVersion = int.MaxValue)
        : this()
    {
        OwnerName = reader.ReadString();
        BindingFlags = (BindMode)reader.ReadInt16();
        ExpiryDate = DateTime.FromBinary(reader.ReadInt64());
        RentalLocked = reader.ReadBoolean();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(OwnerName);
        writer.Write((short)BindingFlags);
        writer.Write(ExpiryDate.ToBinary());
        writer.Write(RentalLocked);
    }

    public Web_Mir2.Shared.Protocol.PRentalInformation ToProto() => Proto;
}

public class GameShopItem
{
    public int ItemIndex;
    public int GIndex;
    public ItemInfoTable Info;
    public uint GoldPrice = 0;
    public uint CreditPrice = 0;
    public ushort Count = 1;
    public string Class = "";
    public string Category = "";
    public int Stock = 0;
    public bool iStock = false;
    public bool Deal = false;
    public bool TopItem = false;
    public DateTime Date;
    public bool CanBuyGold = false;
    public bool CanBuyCredit = false;

    public GameShopItem()
    {
    }

    public GameShopItem(BinaryReader reader, int version = int.MaxValue, int Customversion = int.MaxValue)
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

    public GameShopItem(BinaryReader reader, bool packet = false)
    {
        ItemIndex = reader.ReadInt32();
        GIndex = reader.ReadInt32();
        Info = new ItemInfoTable(reader);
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
        if (packet) Info.Save(writer);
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
        return string.Format("{0}: {1}", GIndex, Info.Name);
    }

}

public class Awake
{
    //Awake Option
    public static byte AwakeSuccessRate = 70;
    public static byte AwakeHitRate = 70;
    public static int MaxAwakeLevel = 5;
    public static byte Awake_WeaponRate = 1;
    public static byte Awake_HelmetRate = 1;
    public static byte Awake_ArmorRate = 5;
    public static byte AwakeChanceMin = 1;
    public static float[] AwakeMaterialRate = new float[5] { 1.0F, 1.0F, 1.0F, 1.0F, 1.0F };
    public static byte[] AwakeChanceMax = new byte[5] { 1, 2, 3, 4, 5 };
    public static List<List<byte>[]> AwakeMaterials = new List<List<byte>[]>();

    public AwakeType Type = AwakeType.None;
    readonly List<byte> listAwake = new List<byte>();

    public Awake() { }

    public Awake(BinaryReader reader)
    {
        Type = (AwakeType)reader.ReadByte();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            listAwake.Add(reader.ReadByte());
        }
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write((byte)Type);
        writer.Write(listAwake.Count);
        foreach (byte value in listAwake)
        {
            writer.Write(value);
        }
    }
    public bool IsMaxLevel() { return listAwake.Count == Awake.MaxAwakeLevel; }

    public int GetAwakeLevel() { return listAwake.Count; }

    public byte GetAwakeValue()
    {
        byte total = 0;

        foreach (byte value in listAwake)
        {
            total += value;
        }

        return total;
    }

    public bool CheckAwakening(UserItem item, AwakeType type)
    {
        if (item.Info.Bind.HasFlag(BindMode.DontUpgrade))
            return false;

        if (item.Info.CanAwakening != true)
            return false;

        if (item.Info.Grade == ItemGrade.None)
            return false;

        if (IsMaxLevel()) return false;

        if (this.Type == AwakeType.None)
        {
            if (item.Info.Type == ItemType.Weapon)
            {
                if (type == AwakeType.DC ||
                    type == AwakeType.MC ||
                    type == AwakeType.SC)
                {
                    this.Type = type;
                    return true;
                }
                else
                    return false;
            }
            else if (item.Info.Type == ItemType.Helmet)
            {
                if (type == AwakeType.AC ||
                    type == AwakeType.MAC)
                {
                    this.Type = type;
                    return true;
                }
                else
                    return false;
            }
            else if (item.Info.Type == ItemType.Armour)
            {
                if (type == AwakeType.HPMP)
                {
                    this.Type = type;
                    return true;
                }
                else
                    return false;
            }
            else
                return false;
        }
        else
        {
            if (this.Type == type)
                return true;
            else
                return false;
        }
    }

    public int UpgradeAwake(UserItem item, AwakeType type, out bool[] isHit)
    {
        //return -1 condition error, -1 = dont upgrade, 0 = failed, 1 = Succeed,  
        isHit = null;
        if (CheckAwakening(item, type) != true)
            return -1;

        Random rand = new Random(DateTime.Now.Millisecond);

        if (rand.Next(0, 100) <= AwakeSuccessRate)
        {
            isHit = Awakening(item);
            return 1;
        }
        else
        {
            isHit = MakeHit(1, out _);
            return 0;
        }
    }

    public int RemoveAwake()
    {
        if (listAwake.Count > 0)
        {
            listAwake.Remove(listAwake[listAwake.Count - 1]);

            if (listAwake.Count == 0)
                Type = AwakeType.None;

            return 1;
        }
        else
        {
            Type = AwakeType.None;
            return 0;
        }
    }

    public int GetAwakeLevelValue(int i) { return listAwake[i]; }

    public byte GetDC() { return (Type == AwakeType.DC ? GetAwakeValue() : (byte)0); }
    public byte GetMC() { return (Type == AwakeType.MC ? GetAwakeValue() : (byte)0); }
    public byte GetSC() { return (Type == AwakeType.SC ? GetAwakeValue() : (byte)0); }
    public byte GetAC() { return (Type == AwakeType.AC ? GetAwakeValue() : (byte)0); }
    public byte GetMAC() { return (Type == AwakeType.MAC ? GetAwakeValue() : (byte)0); }
    public byte GetHPMP() { return (Type == AwakeType.HPMP ? GetAwakeValue() : (byte)0); }

    private bool[] MakeHit(int maxValue, out int makeValue)
    {
        float stepValue = (float)maxValue / 5.0f;
        float totalValue = 0.0f;
        bool[] isHit = new bool[5];
        Random rand = new Random(DateTime.Now.Millisecond);

        for (int i = 0; i < 5; i++)
        {
            if (rand.Next(0, 100) < AwakeHitRate)
            {
                totalValue += stepValue;
                isHit[i] = true;
            }
            else
            {
                isHit[i] = false;
            }
        }

        makeValue = totalValue <= 1.0f ? 1 : (int)totalValue;
        return isHit;
    }

    private bool[] Awakening(UserItem item)
    {
        int minValue = AwakeChanceMin;
        int maxValue = (AwakeChanceMax[(int)item.Info.Grade - 1] < minValue) ? minValue : AwakeChanceMax[(int)item.Info.Grade - 1];

        bool[] returnValue = MakeHit(maxValue, out int result);

        switch (item.Info.Type)
        {
            case ItemType.Weapon:
                result *= (int)Awake_WeaponRate;
                break;
            case ItemType.Armour:
                result *= (int)Awake_ArmorRate;
                break;
            case ItemType.Helmet:
                result *= (int)Awake_HelmetRate;
                break;
            default:
                result = 0;
                break;
        }

        listAwake.Add((byte)result);

        return returnValue;
    }
}


public class ItemSets
{
    public ItemSet Set;
    public List<ItemType> Type;

    private byte Amount
    {
        get
        {
            switch (Set)
            {
                case ItemSet.Mundane:
                case ItemSet.NokChi:
                case ItemSet.TaoProtect:
                case ItemSet.Whisker1:
                case ItemSet.Whisker2:
                case ItemSet.Whisker3:
                case ItemSet.Whisker4:
                case ItemSet.Whisker5:
                    return 2;
                case ItemSet.RedOrchid:
                case ItemSet.RedFlower:
                case ItemSet.Smash:
                case ItemSet.HwanDevil:
                case ItemSet.Purity:
                case ItemSet.FiveString:
                case ItemSet.Bone:
                case ItemSet.Bug:
                case ItemSet.DarkGhost:
                    return 3;
                case ItemSet.Recall:
                    return 4;
                case ItemSet.Spirit:
                case ItemSet.WhiteGold:
                case ItemSet.WhiteGoldH:
                case ItemSet.RedJade:
                case ItemSet.RedJadeH:
                case ItemSet.Nephrite:
                case ItemSet.NephriteH:
                case ItemSet.Hyeolryong:
                case ItemSet.Monitor:
                case ItemSet.Oppressive:
                case ItemSet.Paeok:
                case ItemSet.Sulgwan:
                case ItemSet.BlueFrostH:
                case ItemSet.BlueFrost:
                    return 5;
                default:
                    return 0;
            }
        }
    }
    public byte Count;
    public bool SetComplete
    {
        get
        {
            return Count >= Amount;
    }
}
}

public class ChatItem
{
    public ulong UniqueID;
    public string Title;
    public MirGridType Grid;

    public string RegexInternalName
    {
        get { return $"<{Title.Replace("(", "\\(").Replace(")", "\\)")}>"; }
    }

    public string InternalName
    {
        get { return $"<{Title}/{UniqueID}>"; }
    }

    public ChatItem() { }

    public ChatItem(BinaryReader reader)
    {
        UniqueID = reader.ReadUInt64();
        Title = reader.ReadString();
        Grid = (MirGridType)reader.ReadByte();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(UniqueID);
        writer.Write(Title);
        writer.Write((byte)Grid);
    }
}
