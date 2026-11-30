using System.Drawing;
﻿using Server.MirEnvir;
using Server.MirNetwork;
using Server.MirObjects;

namespace Server.MirDatabase
{
    public class CharacterInfo
    {
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        public int Index;
        public string Name;
        public ushort Level;
        public MirClass Class;
        public MirGender Gender;
        public byte Hair;
        public int GuildIndex = -1;

        public string CreationIP;
        public DateTime CreationDate;

        public bool Banned;
        public string BanReason = string.Empty;
        public DateTime ExpiryDate;

        public bool ChatBanned;
        public DateTime ChatBanExpiryDate;

        public string LastIP = string.Empty;
        public DateTime LastLogoutDate;
        public DateTime LastLoginDate;

        public bool Deleted;
        public DateTime DeleteDate;

        //Marriage
        public int Married = 0;
        public DateTime MarriedDate;

        //Mentor
        public int Mentor = 0;
        public DateTime MentorDate;
        public bool IsMentor;
        public long MentorExp = 0;

        //Location
        public int CurrentMapIndex;
        public Point CurrentLocation;
        public MirDirection Direction;
        public int BindMapIndex;
        public Point BindLocation;

        public int HP, MP;
        public long Experience;

        // 角色存档三种货币，角色各自持有、不通用；账号 AccountInfo 已不含货币。
        // 本游戏不区分绑定/非绑定：绑定与非绑定都并入同一字段（原始传奇 cost 里绑定的金币/元宝/传奇币也走同一 id）。
        public uint Gold;       // 金币（原始传奇 cost 货币 id 1 / 499，绑定金币也并入此字段）
        public uint Credit;     // 元宝（原始传奇 cost 货币 id 6，绑定元宝也并入此字段）
        public uint LegendCoin; // 传奇币（原始传奇 cost 货币 id 41，绑定传奇币也并入此字段）
        // 10倍经验点数量（原始传奇 expMedal.actPoints，中文"10倍经验点"）：打怪时每消耗 1 点，
        // 本次经验 ×10。新角色初始赠送 Settings.NewCharacterSExp 点。
        public uint SExp;

        public AttackMode AMode;
        public PetMode PMode;
        public bool AllowGroup;
        public bool AllowTrade;
        public bool AllowObserve;

        public int PKPoints;

        public bool NewDay;

        public bool Thrusting, HalfMoon, CrossHalfMoon;
        public bool DoubleSlash;
        public byte MentalState;
        public byte MentalStateLvl;

        public UserItem[] Inventory = new UserItem[InventoryLayout.InitialSlots], Equipment = new UserItem[Enum.GetNames(typeof(EquipmentSlot)).Length], Trade = new UserItem[10], QuestInventory = new UserItem[40], Refine = new UserItem[16];
        public List<ItemRentalInformation> RentedItems = new List<ItemRentalInformation>();
        public List<ItemRentalInformation> RentedItemsToRemove = new List<ItemRentalInformation>();
        public bool HasRentedItem;
        public UserItem CurrentRefine = null;
        public long CollectTime = 0, RefineTimeRemaining = 0;
        public List<MagicInfoRunItem> Magics = new List<MagicInfoRunItem>();
        public List<PetInfo> Pets = new List<PetInfo>();
        public List<Buff> Buffs = new List<Buff>();
        public List<Poison> Poisons = new List<Poison>();
        public List<MailInfo> Mail = new List<MailInfo>();
        public List<FriendInfo> Friends = new List<FriendInfo>();

        public List<UserIntelligentCreature> IntelligentCreatures = new List<UserIntelligentCreature>();
        public int PearlCount;

        public List<QuestProgressInfo> CurrentQuests = new List<QuestProgressInfo>();
        public List<int> CompletedQuests = new List<int>();
        // 任务跟踪栏勾选状态（服务器权威，随角色存档持久化，最多 5 个当前任务 ID）。
        public List<int> TrackedQuests = new List<int>();

        public bool[] Flags = new bool[Globals.FlagIndexCount];

        public AccountInfo AccountInfo;
        public PlayerObject Player;
        public MountInfo Mount;

        // 装扮系统（页游 cm.title，type 区分）当前激活的外观 id；0 = 未激活。
        // type: 装扮0 / 幻武1 / 足迹2 / 称号3 / 徽记4 / 法阵5 / 旋光7。客户端据此查 cm.title[id].model 出 origin 光环层。
        public int ActiveZhuangBan;   // 装扮（时装身体，覆盖普通盔甲）
        public int ActiveHuanWu;      // 幻武（时装武器，覆盖普通武器）
        public int ActiveFoot;        // 足迹
        public int ActiveTitle;       // 称号
        public int ActiveHuiJi;       // 徽记
        public int ActiveZhenFa;      // 法阵
        public int ActiveXuanGuang;   // 旋光

        // 页游装饰装备层（cm.item[type] 的角色精灵，type：斗笠50/勋章51/玉佩52/护盾53/护肩54/披风55/面纱406/疗伤石）。
        // 本服务端版本无这些独立装备槽，暂以 Active* 字段承载（装扮系统/装备槽接入后即可填充，默认 0 = 不绘制）。
        public int ActiveDouLi;       // 斗笠（头部）
        public int ActiveMianSha;     // 面纱（面部）
        public int ActiveYuPei;       // 玉佩
        public int ActiveXunZhang;    // 勋章（荣誉勋章）
        public int ActiveHuDun;       // 护盾
        public int ActiveHuJian;      // 护肩
        public int ActivePiFeng;      // 披风
        public int ActiveLiaoShang;   // 疗伤石（通常为纯属性，无精灵；保留字段以备）

        public Dictionary<int, int> GSpurchases = new Dictionary<int, int>();
        public int[] Rank = new int[2];//dont save this in db!(and dont send it to clients :p)
        
        public CharacterInfo() { }

        public CharacterInfo(ClientPackets.NewCharacter p, MirConnection c)
        {
            Name = p.Name;
            Class = p.Class;
            Gender = p.Gender;

            CreationIP = c.IPAddress;
            CreationDate = Envir.Now;

            // 新角色初始金币（角色级，每角色独立，可在 Setup.ini [Birth] NewCharacterGold 配置）
            Gold = Settings.NewCharacterGold;
            // 新角色初始 10 倍经验点（可在 [Birth] NewCharacterSExp 配置）
            SExp = Settings.NewCharacterSExp;
        }

        public CharacterInfo(BinaryReader reader, int version, int customVersion)
        {
            Load(reader, version, customVersion);            
        }

        private static void SkipLegacyHeroInfo(BinaryReader reader, int version, int customVersion)
        {
            reader.ReadInt32();
            reader.ReadString();
            reader.ReadUInt16();
            reader.ReadByte();
            reader.ReadByte();
            reader.ReadByte();
            reader.ReadInt64();
            reader.ReadBoolean();
            reader.ReadInt64();
            reader.ReadInt32();
            reader.ReadInt32();
            reader.ReadInt64();

            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                if (reader.ReadBoolean())
                {
                    new UserItem(reader, version, customVersion);
                }
            }

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                if (reader.ReadBoolean())
                {
                    new UserItem(reader, version, customVersion);
                }
            }

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                new MagicInfoRunItem(reader, version, customVersion);
            }

            if (version > 99)
            {
                reader.ReadBoolean();
                reader.ReadByte();
                reader.ReadInt32();
                reader.ReadInt32();
                reader.ReadByte();
                reader.ReadByte();
            }

            if (version > 101)
            {
                reader.ReadUInt16();
            }
        }

        public virtual void Load(BinaryReader reader, int version, int customVersion)
        {
            Index = reader.ReadInt32();
            Name = reader.ReadString();

            if (version < 62)
            {
                Level = (ushort)reader.ReadByte();
            }
            else
            {
                Level = reader.ReadUInt16();
            }

            Class = (MirClass)reader.ReadByte();
            Gender = (MirGender)reader.ReadByte();
            Hair = reader.ReadByte();

            CreationIP = reader.ReadString();
            CreationDate = DateTime.FromBinary(reader.ReadInt64());

            Banned = reader.ReadBoolean();
            BanReason = reader.ReadString();
            ExpiryDate = DateTime.FromBinary(reader.ReadInt64());

            LastIP = reader.ReadString();
            LastLogoutDate = DateTime.FromBinary(reader.ReadInt64());

            if (version > 81)
            {
                LastLoginDate = DateTime.FromBinary(reader.ReadInt64());
            }

            Deleted = reader.ReadBoolean();
            DeleteDate = DateTime.FromBinary(reader.ReadInt64());

            CurrentMapIndex = reader.ReadInt32();
            CurrentLocation = new Point(reader.ReadInt32(), reader.ReadInt32());
            Direction = (MirDirection)reader.ReadByte();
            BindMapIndex = reader.ReadInt32();
            BindLocation = new Point(reader.ReadInt32(), reader.ReadInt32());

            if (version <= 84)
            {
                HP = reader.ReadUInt16();
                MP = reader.ReadUInt16();
            }
            else
            {
                HP = reader.ReadInt32();
                MP = reader.ReadInt32();
            }

            Experience = reader.ReadInt64();

            AMode = (AttackMode)reader.ReadByte();
            PMode = (PetMode)reader.ReadByte();

            if (version > 34)
            {
                PKPoints = reader.ReadInt32();
            }

            int count = reader.ReadInt32();

            Array.Resize(ref Inventory, count);

            for (int i = 0; i < count; i++)
            {
                if (!reader.ReadBoolean()) continue;
                UserItem item = new UserItem(reader, version, customVersion);
                if (Envir.BindItem(item) && i < Inventory.Length)
                {
                    Inventory[i] = item;
                }
            }

            // 旧存档可能只有 53 格（InitialSlots 曾为 53）。按存档数量读完物品后再补齐到
            // 当前初始值，否则第 54 格（背包第二页首格）会被客户端判为未解锁而显示锁。
            if (Inventory.Length < InventoryLayout.InitialSlots)
                Array.Resize(ref Inventory, InventoryLayout.InitialSlots);

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                if (!reader.ReadBoolean()) continue;
                UserItem item = new UserItem(reader, version, customVersion);
                if (Envir.BindItem(item) && i < Equipment.Length)
                {
                    Equipment[i] = item;
                }
            }

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                if (!reader.ReadBoolean()) continue;
                UserItem item = new UserItem(reader, version, customVersion);
                if (Envir.BindItem(item) && i < QuestInventory.Length)
                {
                    QuestInventory[i] = item;
                }
            }

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                MagicInfoRunItem magic = new MagicInfoRunItem(reader, version, customVersion);
                if (magic.Info == null) continue;

                magic.CastTime = int.MinValue;
                Magics.Add(magic);
            }

            Thrusting = reader.ReadBoolean();
            HalfMoon = reader.ReadBoolean();
            CrossHalfMoon = reader.ReadBoolean();
            DoubleSlash = reader.ReadBoolean();

            MentalState = reader.ReadByte();

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                Pets.Add(new PetInfo(reader, version, customVersion));
            }

            AllowGroup = reader.ReadBoolean();

            for (int i = 0; i < Globals.FlagIndexCount; i++)
            {
                Flags[i] = reader.ReadBoolean();
            }

            GuildIndex = reader.ReadInt32();

            AllowTrade = reader.ReadBoolean();
            if (version > 104)
                AllowObserve = reader.ReadBoolean();

            count = reader.ReadInt32();

            for (int i = 0; i < count; i++)
            {
                QuestProgressInfo quest = new QuestProgressInfo(reader, version, customVersion);

                if (quest == null || quest.Info == null || quest.IsOrphan)
                {
                    Console.WriteLine($"[Load] Skipped orphan QuestProgress (Index={quest?.Index}) for character: {Name}");
                    continue;
                }
                if (Envir.BindQuest(quest))
                {
                    CurrentQuests.Add(quest);
                }
            }

            // v120 起跟任务列表一起保存跟踪栏勾选；老存档没有这段，保持为空。
            if (version > 119 && reader.BaseStream.Position + 4 <= reader.BaseStream.Length)
            {
                count = reader.ReadInt32();
                if (count > 0 && count <= 5 && reader.BaseStream.Position + count * 4 <= reader.BaseStream.Length)
                {
                    for (int i = 0; i < count; i++)
                    {
                        int trackedId = reader.ReadInt32();
                        if (trackedId > 0) TrackedQuests.Add(trackedId);
                    }
                }
            }

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                Buff buff = new Buff(reader, version, customVersion);

                Buffs.Add(buff);
            }

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                Mail.Add(new MailInfo(reader, version, customVersion));
            }

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                UserIntelligentCreature creature = new UserIntelligentCreature(reader, version, customVersion);
                if (creature.Info == null) continue;
                IntelligentCreatures.Add(creature);
            }

            if (version == 45)
            {
                var old1 = (IntelligentCreatureType)reader.ReadByte();
                var old2 = reader.ReadBoolean();
            }

            PearlCount = reader.ReadInt32();

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                CompletedQuests.Add(reader.ReadInt32());
            }

            if (reader.ReadBoolean())
            {
                CurrentRefine = new UserItem(reader, version, customVersion);
            }

            if (CurrentRefine != null)
            {
                Envir.BindItem(CurrentRefine);
            }

            RefineTimeRemaining = reader.ReadInt64();
            CollectTime = Envir.Time + RefineTimeRemaining;

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                Friends.Add(new FriendInfo(reader, version, customVersion));
            }

            if (version > 75)
            {
                count = reader.ReadInt32();
                for (var i = 0; i < count; i++)
                {
                    RentedItems.Add(new ItemRentalInformation(reader, version, customVersion));
                }

                HasRentedItem = reader.ReadBoolean();
            }

            Married = reader.ReadInt32();
            MarriedDate = DateTime.FromBinary(reader.ReadInt64());
            Mentor = reader.ReadInt32();
            MentorDate = DateTime.FromBinary(reader.ReadInt64());
            IsMentor = reader.ReadBoolean();
            MentorExp = reader.ReadInt64();

            if (version >= 63)
            {
                int logCount = reader.ReadInt32();

                for (int i = 0; i < logCount; i++)
                {
                    GSpurchases.Add(reader.ReadInt32(), reader.ReadInt32());
                }
            }

            // 英雄系统已删除：保留旧存档字段的读取/跳过，避免账号二进制流错位。
            if (version > 98)
            {
                int legacyHeroCount = reader.ReadInt32();
                if (version > 102)
                {
                    for (int i = 0; i < legacyHeroCount; i++)
                    {
                        reader.ReadInt32();
                    }
                }
                else
                {
                    for (int i = 0; i < legacyHeroCount; i++)
                    {
                        SkipLegacyHeroInfo(reader, version, customVersion);
                    }
                }

                if (version < 104) reader.ReadInt32();
                reader.ReadInt32(); // CurrentHeroIndex
                reader.ReadBoolean(); // HeroSpawned
            }

            if (version > 100)
            {
                reader.ReadByte(); // HeroBehaviour
            }

            // 装扮系统 active id（Envir.Version 117 → 118 新增；旧档(version<=117)无此段，跳过保持默认 0）。
            // 额外用剩余字节数防御：避免 v118 过渡档（仅写了 7 个 int）在更高版本下读越界。
            if (version > 117 && reader.BaseStream.Position + 7 * 4 <= reader.BaseStream.Length)
            {
                ActiveZhuangBan = reader.ReadInt32();
                ActiveHuanWu = reader.ReadInt32();
                ActiveFoot = reader.ReadInt32();
                ActiveTitle = reader.ReadInt32();
                ActiveHuiJi = reader.ReadInt32();
                ActiveZhenFa = reader.ReadInt32();
                ActiveXuanGuang = reader.ReadInt32();
            }

            // 页游装饰装备层 active id（Envir.Version 118 → 119 新增；旧档跳过）。同样做剩余字节防御。
            if (version > 118 && reader.BaseStream.Position + 8 * 4 <= reader.BaseStream.Length)
            {
                ActiveDouLi = reader.ReadInt32();
                ActiveMianSha = reader.ReadInt32();
                ActiveYuPei = reader.ReadInt32();
                ActiveXunZhang = reader.ReadInt32();
                ActiveHuDun = reader.ReadInt32();
                ActiveHuJian = reader.ReadInt32();
                ActivePiFeng = reader.ReadInt32();
                ActiveLiaoShang = reader.ReadInt32();
            }

            // 角色存档尾部：三种货币（金币 / 元宝 / 传奇币）+ 10倍经验点，顺序必须与 Save 一致。
            // 直接清库运行，无旧档兼容：无条件读取。
            Gold = reader.ReadUInt32();
            Credit = reader.ReadUInt32();
            LegendCoin = reader.ReadUInt32();
            SExp = reader.ReadUInt32();
        }

        public virtual void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Name);
            writer.Write(Level);
            writer.Write((byte) Class);
            writer.Write((byte) Gender);
            writer.Write(Hair);

            writer.Write(CreationIP);
            writer.Write(CreationDate.ToBinary());

            writer.Write(Banned);
            writer.Write(BanReason);
            writer.Write(ExpiryDate.ToBinary());

            writer.Write(LastIP);
            writer.Write(LastLogoutDate.ToBinary());
            writer.Write(LastLoginDate.ToBinary());

            writer.Write(Deleted);
            writer.Write(DeleteDate.ToBinary());

            writer.Write(CurrentMapIndex);
            writer.Write(CurrentLocation.X);
            writer.Write(CurrentLocation.Y);
            writer.Write((byte)Direction);
            writer.Write(BindMapIndex);
            writer.Write(BindLocation.X);
            writer.Write(BindLocation.Y);

            writer.Write(HP);
            writer.Write(MP);
            writer.Write(Experience);

            writer.Write((byte) AMode);
            writer.Write((byte) PMode);

            writer.Write(PKPoints);

            writer.Write(Inventory.Length);
            for (int i = 0; i < Inventory.Length; i++)
            {
                writer.Write(Inventory[i] != null);
                if (Inventory[i] == null) continue;

                Inventory[i].Save(writer);
            }

            writer.Write(Equipment.Length);
            for (int i = 0; i < Equipment.Length; i++)
            {
                writer.Write(Equipment[i] != null);
                if (Equipment[i] == null) continue;

                Equipment[i].Save(writer);
            }

            writer.Write(QuestInventory.Length);
            for (int i = 0; i < QuestInventory.Length; i++)
            {
                writer.Write(QuestInventory[i] != null);
                if (QuestInventory[i] == null) continue;

                QuestInventory[i].Save(writer);
            }

            writer.Write(Magics.Count);
            for (int i = 0; i < Magics.Count; i++)
            {
                Magics[i].Save(writer);
            }

            writer.Write(Thrusting);
            writer.Write(HalfMoon);
            writer.Write(CrossHalfMoon);
            writer.Write(DoubleSlash);
            writer.Write(MentalState);

            writer.Write(Pets.Count);
            for (int i = 0; i < Pets.Count; i++)
            {
                Pets[i].Save(writer);
            }

            writer.Write(AllowGroup);

            for (int i = 0; i < Flags.Length; i++)
            {
                writer.Write(Flags[i]);
            }

            writer.Write(GuildIndex);

            writer.Write(AllowTrade);
            writer.Write(AllowObserve);

            writer.Write(CurrentQuests.Count);
            for (int i = 0; i < CurrentQuests.Count; i++)
            {
                CurrentQuests[i].Save(writer);
            }

            writer.Write(TrackedQuests.Count);
            for (int i = 0; i < TrackedQuests.Count; i++)
            {
                writer.Write(TrackedQuests[i]);
            }

            writer.Write(Buffs.Count);
            for (int i = 0; i < Buffs.Count; i++)
            {
                Buffs[i].Save(writer);
            }

            writer.Write(Mail.Count);
            for (int i = 0; i < Mail.Count; i++)
            {
                Mail[i].Save(writer);
            }

            writer.Write(IntelligentCreatures.Count);
            for (int i = 0; i < IntelligentCreatures.Count; i++)
            {
                IntelligentCreatures[i].Save(writer);
            }

            writer.Write(PearlCount);

            writer.Write(CompletedQuests.Count);
            for (int i = 0; i < CompletedQuests.Count; i++)
            {
                writer.Write(CompletedQuests[i]);
            }


            writer.Write(CurrentRefine != null);
            if (CurrentRefine != null)
            {
                CurrentRefine.Save(writer);
            }

            RefineTimeRemaining = CollectTime - Envir.Time;

            if (RefineTimeRemaining < 0)
                RefineTimeRemaining = 0;

            writer.Write(RefineTimeRemaining);

            writer.Write(Friends.Count);
            for (int i = 0; i < Friends.Count; i++)
            {
                if (Friends[i].Info == null) continue;
                Friends[i].Save(writer);
            }

            writer.Write(RentedItems.Count);
            foreach (var rentedItemInformation in RentedItems)
            {
                rentedItemInformation.Save(writer);
            }

            writer.Write(HasRentedItem);

            writer.Write(Married);
            writer.Write(MarriedDate.ToBinary());
            writer.Write(Mentor);
            writer.Write(MentorDate.ToBinary());
            writer.Write(IsMentor);
            writer.Write(MentorExp);

            writer.Write(GSpurchases.Count);

            foreach (var item in GSpurchases)
            {
                writer.Write(item.Key);
                writer.Write(item.Value);
            }

            // 英雄系统已删除：保留旧存档字段占位，避免账号文件格式变化。
            writer.Write(0); // MaximumHeroCount
            writer.Write(0); // CurrentHeroIndex
            writer.Write(false); // HeroSpawned
            writer.Write((byte)0); // HeroBehaviour

            // 装扮系统 active id（与 Load 的 version>117 段对应；Save 无条件写入，由调用方写入版本号）
            writer.Write(ActiveZhuangBan);
            writer.Write(ActiveHuanWu);
            writer.Write(ActiveFoot);
            writer.Write(ActiveTitle);
            writer.Write(ActiveHuiJi);
            writer.Write(ActiveZhenFa);
            writer.Write(ActiveXuanGuang);

            // 页游装饰装备层 active id（与 Load 的 version>118 段对应）
            writer.Write(ActiveDouLi);
            writer.Write(ActiveMianSha);
            writer.Write(ActiveYuPei);
            writer.Write(ActiveXunZhang);
            writer.Write(ActiveHuDun);
            writer.Write(ActiveHuJian);
            writer.Write(ActivePiFeng);
            writer.Write(ActiveLiaoShang);

            // 角色存档尾部：三种货币（金币 Gold / 元宝 Credit / 传奇币 LegendCoin）+ 10倍经验点 SExp，顺序必须与 Load 一致。
            writer.Write(Gold);
            writer.Write(Credit);
            writer.Write(LegendCoin);
            writer.Write(SExp);
        }

        public SelectInfo ToSelectInfo()
        {
            return new SelectInfo
                {
                    Index = Index,
                    Name = Name,
                    Level = Level,
                    Class = Class,
                    Gender = Gender,
                    LastAccess = LastLogoutDate
                };
        }

        public bool CheckHasIntelligentCreature(IntelligentCreatureType petType)
        {
            for (int i = 0; i < IntelligentCreatures.Count; i++)
            {
                if (IntelligentCreatures[i].PetType == petType) return true;
            }

            return false;
        }
        public virtual int ResizeInventory()
        {
            if (Inventory.Length >= InventoryLayout.MaxSlots) return Inventory.Length;

            int size = Inventory.Length == InventoryLayout.InitialSlots
                ? Inventory.Length + InventoryLayout.InventoryExpandFirstStep
                : Inventory.Length + InventoryLayout.InventoryExpandStep;

            if (size > InventoryLayout.MaxSlots) size = InventoryLayout.MaxSlots;

            Array.Resize(ref Inventory, size);
            return Inventory.Length;
        }
    }

    public class PetInfo
    {
        public int MonsterIndex;
        public int HP;
        public uint Experience;
        public byte Level, MaxPetLevel;

        public long TameTime;

        public PetInfo(MonsterObject ob)
        {
            MonsterIndex = ob.Info.Index;
            HP = ob.HP;
            Experience = ob.PetExperience;
            Level = ob.PetLevel;
            MaxPetLevel = ob.MaxPetLevel;
        }

        public PetInfo(BinaryReader reader, int version, int customVersion)
        {
            MonsterIndex = reader.ReadInt32();
            if (MonsterIndex == 271) MonsterIndex = 275;

            if (version <= 84)
            {
                HP = (int)reader.ReadUInt32();
            }
            else
            {
                HP = reader.ReadInt32();
            }

            Experience = reader.ReadUInt32();
            Level = reader.ReadByte();
            MaxPetLevel = reader.ReadByte();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(MonsterIndex);
            writer.Write(HP);
            writer.Write(Experience);
            writer.Write(Level);
            writer.Write(MaxPetLevel);
        }
    }

    public class MountInfo
    {
        private HumanObject Player { get; set; }
        public short MountType = -1;

        private bool PlayerHasMap
        {
            get { return Player != null && Player.CurrentMap != null; }
        }

        public bool CanRide
        {
            get { return HasMount && Slots[(int)MountSlot.Saddle] != null; }
        }
        public bool CanMapRide
        {
            get { return HasMount && PlayerHasMap && !Player.CurrentMap.Info.NoMount; }
        }
        public bool CanDungeonRide
        {
            get { return HasMount && CanMapRide && (!Player.CurrentMap.Info.NeedBridle || Slots[(int)MountSlot.Reins] != null); }
        }
        public bool CanAttack
        {
            get { return HasMount && Slots[(int)MountSlot.Bells] != null || !RidingMount; }
        }
        public bool SlowLoyalty
        {
            get { return HasMount && Slots[(int)MountSlot.Ribbon] != null; }
        }

        public bool HasMount
        {
            get { return Player.Info.Equipment[(int)EquipmentSlot.Mount] != null; }
        }

        private bool RidingMount
        {
            get { return Player.RidingMount; }
            set { Player.RidingMount = value; }
        }

        public UserItem[] Slots
        {
            get { return Player.Info.Equipment[(int)EquipmentSlot.Mount].Slots; }
        }


        public MountInfo(HumanObject ob)
        {
            Player = ob;
        }
    }

    public class FriendInfo
    {
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        public int Index;

        private CharacterInfo _Info;
        public CharacterInfo Info
        {
            get 
            {
                if (_Info == null)
                {
                    _Info = Envir.GetCharacterInfo(Index);
                }

                return _Info;
            }
        }

        public bool Blocked;
        public string Memo;

        public FriendInfo(CharacterInfo info, bool blocked) 
        {
            Index = info.Index;
            Blocked = blocked;
            Memo = "";
        }

        public FriendInfo(BinaryReader reader, int version, int customVersion)
        {
            Index = reader.ReadInt32();
            Blocked = reader.ReadBoolean();
            Memo = reader.ReadString();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Blocked);
            writer.Write(Memo);
        }

        public ClientFriend CreateClientFriend()
        {
            return new ClientFriend()
            {
                Index = Index,
                Name = Info.Name,
                Blocked = Blocked,
                Memo = Memo,
                Online = Info.Player != null && Info.Player.Node != null
            };
        }
    }
}
