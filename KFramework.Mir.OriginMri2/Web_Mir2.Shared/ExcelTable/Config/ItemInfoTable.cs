namespace Web_Mir2.Shared
{
using System.Text.RegularExpressions;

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

    // 原始传奇 col40 里的两个特殊属性（不属于 Stat 枚举，单独存字段）：
    //   id 3 = reply（每 10 秒恢复生命），id 37 = mpRestore（每 10 秒恢复魔法）。
    // 疗伤石/魔血石靠它实现「佩戴时每 10 秒回复生命/魔法」，由服务端定期回复结算。
    public int RegenHP { get; set; }
    public int RegenMP { get; set; }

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
            Stats[0] = reader.ReadByte();
            Stats[1] = reader.ReadByte();
            Stats[2] = reader.ReadByte();
            Stats[3] = reader.ReadByte();
            Stats[4] = reader.ReadByte();
            Stats[5] = reader.ReadByte();
            Stats[6] = reader.ReadByte();
            Stats[7] = reader.ReadByte();
            Stats[8] = reader.ReadByte();
            Stats[9] = reader.ReadByte();
            Stats[12] = reader.ReadUInt16();
            Stats[13] = reader.ReadUInt16();
            Stats[10] = reader.ReadByte();
            Stats[11] = reader.ReadByte();

            Stats[15] = reader.ReadSByte();
            Stats[14] = reader.ReadSByte();
        }

        StartItem = reader.ReadBoolean();

        if (version <= 84)
        {
        }

        Effect = reader.ReadByte();

        if (version <= 84)
        {
            Stats[20] = reader.ReadByte();
            Stats[30] = reader.ReadByte();
            Stats[31] = reader.ReadByte();
            Stats[32] = reader.ReadByte();
            Stats[33] = reader.ReadByte();
            Stats[34] = reader.ReadByte();
            Stats[46] = reader.ReadByte();
            Stats[47] = reader.ReadByte();
            Stats[35] = reader.ReadByte();
            Stats[36] = reader.ReadByte();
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
            Stats[40] = reader.ReadByte();
            Stats[41] = reader.ReadByte();
            Stats[21] = reader.ReadByte();
            Stats[22] = reader.ReadByte();
            Stats[23] = reader.ReadByte();
        }

        Bind = (BindMode)reader.ReadInt16();

        if (version <= 84)
        {
            Stats[19] = reader.ReadByte();
            Stats[48] = reader.ReadByte();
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