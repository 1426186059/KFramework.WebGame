namespace Web_Mir2.Shared
{
using System.Text.RegularExpressions;

public enum Stat : byte // 属性键；数值为存档与网络协议字节 ID，勿改或复用
{
    MinAC = 0, // 物理防御下限

    MaxAC = 1, // 物理防御上限

    MinMAC = 2, // 魔法防御下限

    MaxMAC = 3, // 魔法防御上限

    MinDC = 4, // 物理攻击下限（战士攻击）

    MaxDC = 5, // 物理攻击上限

    MinMC = 6, // 魔法攻击下限（法师魔法）

    MaxMC = 7, // 魔法攻击上限

    MinSC = 8, // 道术下限（道士道术）

    MaxSC = 9, // 道术上限

    Accuracy = 10, // 准确：提高命中率

    Agility = 11, // 敏捷：提高闪避率

    HP = 12, // 生命值上限

    MP = 13, // 魔法值上限

    AttackSpeed = 14, // 攻击速度

    Luck = 15, // 幸运：提高发挥攻击上限的几率

    Reflect = 19, // 伤害反弹：受击时把部分伤害返还攻击者

    Strong = 20, // 强壮：额外增加造成的伤害

    Holy = 21, // 神圣：对不死系怪物伤害加成

    Freezing = 22, // 冰冻：攻击附带冰冻效果

    PoisonAttack = 23, // 中毒攻击：攻击附带中毒效果

    MagicResist = 30, // 魔法躲避：按比例躲避魔法攻击

    PoisonResist = 31, // 中毒抗性：降低中毒伤害

    HealthRecovery = 32, // 生命恢复：每次恢复跳动的回血量

    SpellRecovery = 33, // 魔法恢复：每次恢复跳动的回蓝量

    PoisonRecovery = 34, // 中毒恢复：每次恢复跳动的解毒量

    CriticalRate = 35, // 暴击几率（百分比）

    CriticalDamage = 36, // 暴击伤害：暴击时的伤害加成倍数

    MaxACRatePercent = 40, // 防御加成百分比：按 MaxAC 的百分比追加物理防御

    MaxMACRatePercent = 41, // 魔防加成百分比：按 MaxMAC 的百分比追加魔法防御

    MaxDCRatePercent = 42, // 攻击加成百分比：按 MaxDC 的百分比追加物理攻击

    MaxMCRatePercent = 43, // 法术加成百分比：按 MaxMC 的百分比追加魔法攻击

    MaxSCRatePercent = 44, // 道术加成百分比：按 MaxSC 的百分比追加道术

    AttackSpeedRatePercent = 45, // 攻速加成百分比

    HPRatePercent = 46, // 生命加成百分比：按 HP 的百分比追加生命上限

    MPRatePercent = 47, // 魔法加成百分比：按 MP 的百分比追加魔法上限

    HPDrainRatePercent = 48, // 生命汲取百分比：造成伤害时按比例回血

    ExpRatePercent = 100, // 经验倍率百分比：打怪获得经验的加成

    ItemDropRatePercent = 101, // 物品爆率百分比：装备掉落概率的加成

    GoldDropRatePercent = 102, // 金币爆率百分比：金币掉落量的加成

    MineRatePercent = 103, // 挖矿倍率百分比：挖矿产出几率的加成

    GemRatePercent = 104, // 宝石倍率百分比：宝石产出几率的加成

    FishRatePercent = 105, // 钓鱼倍率百分比：钓鱼产出几率的加成

    CraftRatePercent = 106, // 合成倍率百分比：合成成功率的加成

    SkillGainMultiplier = 107, // 技能领悟百分比：技能熟练度获取速度的加成

    AttackBonus = 108, // 攻击附加值：在攻击上下限之外固定追加的伤害

    LoverExpRatePercent = 120, // 情侣经验加成百分比：组队情侣双方的经验加成

    MentorDamageRatePercent = 121, // 师徒伤害加成百分比：师徒关系带来的伤害加成

    MentorExpRatePercent = 123, // 师徒经验加成百分比：师徒关系带来的经验加成

    DamageReductionPercent = 124, // 伤害减免百分比：按比例降低受到的伤害

    EnergyShieldPercent = 125, // 能量护盾触发几率百分比：受击时触发回血护盾的概率

    EnergyShieldHPGain = 126, // 能量护盾触发时的回血量

    ManaPenaltyPercent = 127, // 法力惩罚百分比：施法耗蓝的额外增加比例

    TeleportManaPenaltyPercent = 128, // 传送法力惩罚百分比：使用传送技能时额外的耗蓝增加比例

    Unknown = 255 // 未知属性：协议 / 存档兼容保留的占位值
}

public sealed class ItemInfoTable
{
    private static readonly int[] FishingRodShapes = new int[] { 49, 50 };

    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;

    // 原始传奇外观模型号（1config.item[col17]，"男/女" 或单号）：供 origin 地图渲染按性别取模型。
    // 由 ItemInfo.json 的 OriginModel 列反序列化；无该列的旧数据为空串，渲染时回落裸身。
    public string OriginModel { get; set; } = string.Empty;

    // 原始传奇品质（1config.item[col9]）：1~9 显示 ngrid_<Quality> 品质框，>=10 为普通无框。
    // 用于物品格背景着色；由 ItemInfo.json 的 Quality 列反序列化，旧数据缺列时为 0（不显示框）。
    public int Quality { get; set; }

    public ItemType Type { get; set; }
    public ItemGrade Grade { get; set; }
    public RequiredType RequiredType { get; set; } = RequiredType.Level;
    public RequiredClass RequiredClass { get; set; } = RequiredClass.None;
    public RequiredGender RequiredGender { get; set; } = RequiredGender.None;
    public ItemSet Set { get; set; }

    public short Shape { get; set; }
    public byte Light { get; set; }
    public byte RequiredAmount { get; set; }

    public uint Image { get; set; }
    public ushort Durability { get; set; }

    public uint Price { get; set; }
    // 原始传奇 col16 堆叠上限可达 9999999，配置与网络协议均为 uint（4 字节）。
    public uint StackSize { get; set; } = 1;

    public bool StartItem { get; set; }
    // 新角色赠送数量；默认 1，与服务端配置保持同构。
    public int StartItemCount { get; set; } = 1;
    public byte Effect { get; set; }

    public bool NeedIdentify { get; set; }
    public bool ShowGroupPickup { get; set; }
    public bool GlobalDropNotify { get; set; }
    public bool ClassBased { get; set; }
    public bool LevelBased { get; set; }
    public bool CanMine { get; set; }
    public bool CanFastRun { get; set; }
    public bool CanAwakening { get; set; }

    public BindMode Bind { get; set; } = BindMode.None;

    public SpecialItemMode Unique { get; set; } = SpecialItemMode.None;
    public byte RandomStatsId { get; set; }
    public RandomItemStat RandomStats { get; set; }
    public string ToolTip { get; set; } = string.Empty;

    public byte Slots { get; set; }

    public Dictionary<int, int> Stats { get; set; }

    public bool IsFishingRod
    {
        get { return FishingRodShapes.Contains(Shape); }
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

    public ItemInfoTable()
    {
        Stats = new Dictionary<int, int>();
    }

    public ItemInfoTable(BinaryReader reader, int version = int.MaxValue, int customVersion = int.MaxValue)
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
            Stats = new Dictionary<int, int>();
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

        StartItem = reader.ReadBoolean();

        if (version <= 84)
        {
        }

        Effect = reader.ReadByte();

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
            Stats[(int)Stat.MaxACRatePercent] = reader.ReadByte();
            Stats[(int)Stat.MaxMACRatePercent] = reader.ReadByte();
            Stats[(int)Stat.Holy] = reader.ReadByte();
            Stats[(int)Stat.Freezing] = reader.ReadByte();
            Stats[(int)Stat.PoisonAttack] = reader.ReadByte();
        }

        Bind = (BindMode)reader.ReadInt16();

        if (version <= 84)
        {
            Stats[(int)Stat.Reflect] = reader.ReadByte();
            Stats[(int)Stat.HPDrainRatePercent] = reader.ReadByte();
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
            Stats = new Dictionary<int, int>();
            int statCount = reader.ReadInt32();
            for (int i = 0; i < statCount; i++)
            {
                Stats[reader.ReadByte()] = reader.ReadInt32();
            }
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

    public override string ToString()
    {
        return string.Format("{0}: {1}", Index, Name);
    }

}

    // 物品随机属性模板（原 Library/Data/ItemData.cs 的纯数据部分，构造逻辑留服务端）。
    public sealed class RandomItemStat
    {
        public byte MaxDuraChance { get; set; } // 最大耐久随机加成触发几率分母（1/N）
        public byte MaxDuraStatChance { get; set; } // 最大耐久每点加成几率分母
        public byte MaxDuraMaxStat { get; set; } // 最大耐久随机加成最大值
        public byte MaxAcChance { get; set; } // 物理防御上限随机加成触发几率分母（1/N）
        public byte MaxAcStatChance { get; set; } // 物理防御上限每点加成几率分母
        public byte MaxAcMaxStat { get; set; } // 物理防御上限随机加成最大值
        public byte MaxMacChance { get; set; } // 魔法防御上限随机加成触发几率分母（1/N）
        public byte MaxMacStatChance { get; set; } // 魔法防御上限每点加成几率分母
        public byte MaxMacMaxStat { get; set; } // 魔法防御上限随机加成最大值
        public byte MaxDcChance { get; set; } // 物理攻击上限随机加成触发几率分母（1/N）
        public byte MaxDcStatChance { get; set; } // 物理攻击上限每点加成几率分母
        public byte MaxDcMaxStat { get; set; } // 物理攻击上限随机加成最大值
        public byte MaxMcChance { get; set; } // 魔法攻击上限随机加成触发几率分母（1/N）
        public byte MaxMcStatChance { get; set; } // 魔法攻击上限每点加成几率分母
        public byte MaxMcMaxStat { get; set; } // 魔法攻击上限随机加成最大值
        public byte MaxScChance { get; set; } // 道术上限随机加成触发几率分母（1/N）
        public byte MaxScStatChance { get; set; } // 道术上限每点加成几率分母
        public byte MaxScMaxStat { get; set; } // 道术上限随机加成最大值
        public byte AccuracyChance { get; set; } // 准确随机加成触发几率分母（1/N）
        public byte AccuracyStatChance { get; set; } // 准确每点加成几率分母
        public byte AccuracyMaxStat { get; set; } // 准确随机加成最大值
        public byte AgilityChance { get; set; } // 敏捷随机加成触发几率分母（1/N）
        public byte AgilityStatChance { get; set; } // 敏捷每点加成几率分母
        public byte AgilityMaxStat { get; set; } // 敏捷随机加成最大值
        public byte HpChance { get; set; } // 生命值随机加成触发几率分母（1/N）
        public byte HpStatChance { get; set; } // 生命值每点加成几率分母
        public byte HpMaxStat { get; set; } // 生命值随机加成最大值
        public byte MpChance { get; set; } // 魔法值随机加成触发几率分母（1/N）
        public byte MpStatChance { get; set; } // 魔法值每点加成几率分母
        public byte MpMaxStat { get; set; } // 魔法值随机加成最大值
        public byte StrongChance { get; set; } // 强壮随机加成触发几率分母（1/N）
        public byte StrongStatChance { get; set; } // 强壮每点加成几率分母
        public byte StrongMaxStat { get; set; } // 强壮随机加成最大值
        public byte MagicResistChance { get; set; } // 魔法躲避随机加成触发几率分母（1/N）
        public byte MagicResistStatChance { get; set; } // 魔法躲避每点加成几率分母
        public byte MagicResistMaxStat { get; set; } // 魔法躲避随机加成最大值
        public byte PoisonResistChance { get; set; } // 中毒抗性随机加成触发几率分母（1/N）
        public byte PoisonResistStatChance { get; set; } // 中毒抗性每点加成几率分母
        public byte PoisonResistMaxStat { get; set; } // 中毒抗性随机加成最大值
        public byte HpRecovChance { get; set; } // 生命恢复随机加成触发几率分母（1/N）
        public byte HpRecovStatChance { get; set; } // 生命恢复每点加成几率分母
        public byte HpRecovMaxStat { get; set; } // 生命恢复随机加成最大值
        public byte MpRecovChance { get; set; } // 魔法恢复随机加成触发几率分母（1/N）
        public byte MpRecovStatChance { get; set; } // 魔法恢复每点加成几率分母
        public byte MpRecovMaxStat { get; set; } // 魔法恢复随机加成最大值
        public byte PoisonRecovChance { get; set; } // 中毒恢复随机加成触发几率分母（1/N）
        public byte PoisonRecovStatChance { get; set; } // 中毒恢复每点加成几率分母
        public byte PoisonRecovMaxStat { get; set; } // 中毒恢复随机加成最大值
        public byte CriticalRateChance { get; set; } // 暴击率随机加成触发几率分母（1/N）
        public byte CriticalRateStatChance { get; set; } // 暴击率每点加成几率分母
        public byte CriticalRateMaxStat { get; set; } // 暴击率随机加成最大值
        public byte CriticalDamageChance { get; set; } // 暴击伤害随机加成触发几率分母（1/N）
        public byte CriticalDamageStatChance { get; set; } // 暴击伤害每点加成几率分母
        public byte CriticalDamageMaxStat { get; set; } // 暴击伤害随机加成最大值
        public byte FreezeChance { get; set; } // 冰冻随机加成触发几率分母（1/N）
        public byte FreezeStatChance { get; set; } // 冰冻每点加成几率分母
        public byte FreezeMaxStat { get; set; } // 冰冻随机加成最大值
        public byte PoisonAttackChance { get; set; } // 中毒攻击随机加成触发几率分母（1/N）
        public byte PoisonAttackStatChance { get; set; } // 中毒攻击每点加成几率分母
        public byte PoisonAttackMaxStat { get; set; } // 中毒攻击随机加成最大值
        public byte AttackSpeedChance { get; set; } // 攻击速度随机加成触发几率分母（1/N）
        public byte AttackSpeedStatChance { get; set; } // 攻击速度每点加成几率分母
        public byte AttackSpeedMaxStat { get; set; } // 攻击速度随机加成最大值
        public byte LuckChance { get; set; } // 幸运随机加成触发几率分母（1/N）
        public byte LuckStatChance { get; set; } // 幸运每点加成几率分母
        public byte LuckMaxStat { get; set; } // 幸运随机加成最大值
        public byte CurseChance { get; set; } // 诅咒几率（百分比）
        public byte SlotChance { get; set; } // 装备槽位随机增加触发几率分母（1/N）
        public byte SlotStatChance { get; set; } // 装备槽位每点增加几率分母
        public byte SlotMaxStat { get; set; } // 随机增加槽位上限
    }

}