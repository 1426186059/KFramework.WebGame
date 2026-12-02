using Google.Protobuf;
using System;
using Google.Protobuf;

namespace ServerPackets
{
    public sealed class KeepAlive : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.KeepAlive; }
        }
        public long Time;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.KeepAlive.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Time = m.Time;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.KeepAlive();
            m.Time = Time;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Connected : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.Connected; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Connected.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Connected();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ClientVersion : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ClientVersion; }
        }

        public byte Result;
        /*
         * 0: Wrong Version
         * 1: Correct Version
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ClientVersion.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ClientVersion();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Disconnect : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.Disconnect; }
        }

        public byte Reason;

        /*
         * 0: Server Closing.
         * 1: Another User.
         * 2: Packet Error.
         * 3: Server Crashed.
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Disconnect.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Reason = ((byte)m.Reason);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Disconnect();
            m.Reason = ((int)Reason);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NewAccount : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewAccount; }
        }

        public byte Result;
        /*
         * 0: Disabled
         * 1: Bad AccountID
         * 2: Bad Password
         * 3: Bad Email
         * 4: Bad Name
         * 5: Bad Question
         * 6: Bad Answer
         * 7: Account Exists.
         * 8: Success
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewAccount.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewAccount();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }
    public sealed class ChangePassword : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ChangePassword; }
        }

        public byte Result;
        /*
         * 0: Disabled
         * 1: Bad AccountID
         * 2: Bad Current Password
         * 3: Bad New Password
         * 4: Account Not Exist
         * 5: Wrong Password
         * 6: Success
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ChangePassword.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ChangePassword();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChangePasswordBanned : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ChangePasswordBanned; }
        }

        public string Reason = string.Empty;
        public DateTime ExpiryDate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ChangePasswordBanned.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Reason = m.Reason;
            ExpiryDate = DateTime.FromBinary(m.ExpiryDate);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ChangePasswordBanned();
            m.Reason = Reason;
            m.ExpiryDate = ExpiryDate.ToBinary();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StorageUnlockResult : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.StorageUnlockResult; }
        }

        public byte Result;
        public bool HasPassword;
        /*
         * 0: Success
         * 1: Bad Password
         * 2: Wrong Password
         * 3: Not Available
         * 4: No Password Set
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.StorageUnlockResult.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
            HasPassword = m.HasPassword;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.StorageUnlockResult();
            m.Result = ((int)Result);
            m.HasPassword = HasPassword;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StoragePasswordResult : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.StoragePasswordResult; }
        }

        public byte Result;
        public bool Removing;
        public bool HasPassword;
        public DateTime LastSetTime;
        /*
         * 0: Not Available
         * 1: Bad Current Password
         * 2: Wrong Current Password
         * 3: Bad New Password
         * 4: Success
         * 5: No Password Set
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.StoragePasswordResult.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
            Removing = m.Removing;
            HasPassword = m.HasPassword;
            LastSetTime = DateTime.FromBinary(m.LastSetTime);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.StoragePasswordResult();
            m.Result = ((int)Result);
            m.Removing = Removing;
            m.HasPassword = HasPassword;
            m.LastSetTime = LastSetTime.ToBinary();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Login : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.Login; }
        }

        public byte Result;
        /*
         * 0: Disabled
         * 1: Bad AccountID
         * 2: Bad Password
         * 3: Account Not Exist
         * 4: Wrong Password
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Login.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Login();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LoginBanned : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LoginBanned; }
        }

        public string Reason = string.Empty;
        public DateTime ExpiryDate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LoginBanned.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Reason = m.Reason;
            ExpiryDate = DateTime.FromBinary(m.ExpiryDate);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LoginBanned();
            m.Reason = Reason;
            m.ExpiryDate = ExpiryDate.ToBinary();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LoginSuccess : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LoginSuccess; }
        }

        public List<SelectInfo> Characters = new List<SelectInfo>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LoginSuccess.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Characters = m.Characters.Select(x => ProtoBridge.FromProtoSelectInfo(x)).ToList();
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LoginSuccess();
            m.Characters.AddRange(Characters.Select(x => ProtoBridge.ToProtoSelectInfo(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NewCharacter : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewCharacter; }
        }

        /*
         * 0: Disabled.
         * 1: Bad Character Name
         * 2: Bad Gender
         * 3: Bad Class
         * 4: Max Characters
         * 5: Character Exists.
         * 
         * 10: Success
         * */
        public byte Result;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewCharacter.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewCharacter();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NewCharacterSuccess : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewCharacterSuccess; }
        }

        public SelectInfo CharInfo;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewCharacterSuccess.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CharInfo = ProtoBridge.FromProtoSelectInfo(m.CharInfo);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewCharacterSuccess();
            m.CharInfo = ProtoBridge.ToProtoSelectInfo(CharInfo);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DeleteCharacter : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DeleteCharacter; }
        }

        public byte Result;

        /*
         * 0: Disabled.
         * 1: Character Not Found
         * */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DeleteCharacter.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DeleteCharacter();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DeleteCharacterSuccess : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DeleteCharacterSuccess; }
        }

        public int CharacterIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DeleteCharacterSuccess.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CharacterIndex = m.CharacterIndex;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DeleteCharacterSuccess();
            m.CharacterIndex = CharacterIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StartGame : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.StartGame; }
        }

        public byte Result;
        public int Resolution;

        /*
         * 0: Disabled.
         * 1: Not logged in
         * 2: Character not found.
         * 3: Start Game Error
         * */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.StartGame.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((byte)m.Result);
            Resolution = m.Resolution;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.StartGame();
            m.Result = ((int)Result);
            m.Resolution = Resolution;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StartGameBanned : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.StartGameBanned; }
        }

        public string Reason = string.Empty;
        public DateTime ExpiryDate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.StartGameBanned.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Reason = m.Reason;
            ExpiryDate = DateTime.FromBinary(m.ExpiryDate);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.StartGameBanned();
            m.Reason = Reason;
            m.ExpiryDate = ExpiryDate.ToBinary();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StartGameDelay : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.StartGameDelay; }
        }

        public long Milliseconds;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.StartGameDelay.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Milliseconds = m.Milliseconds;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.StartGameDelay();
            m.Milliseconds = Milliseconds;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }
    public sealed class MapInformation : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.MapInformation; }
        }

        public int MapIndex;
        public string FileName = string.Empty;
        public string Title = string.Empty;
        public ushort MiniMap, BigMap, Music;
        public LightSetting Lights;
        public bool Lightning, Fire;
        public byte MapDarkLight;
        public WeatherSetting WeatherParticles = WeatherSetting.None;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MapInformation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MiniMap = (ushort)m.MiniMap;
            BigMap = (ushort)m.BigMap;
            Music = (ushort)m.Music;
            Lightning = m.Lightning;
            Fire = m.Fire;
            MapIndex = m.MapIndex;
            FileName = m.FileName;
            Title = m.Title;
            Lights = ((LightSetting)m.Lights);
            MapDarkLight = ((byte)m.MapDarkLight);
            WeatherParticles = ((WeatherSetting)m.WeatherParticles);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MapInformation();
            m.MapIndex = MapIndex;
            m.FileName = FileName;
            m.Title = Title;
            m.Lights = ((int)Lights);
            m.MapDarkLight = ((int)MapDarkLight);
            m.WeatherParticles = ((int)WeatherParticles);            m.MiniMap = ((int)MiniMap);
            m.BigMap = ((int)BigMap);
            m.Music = ((int)Music);
            m.Lightning = Lightning;
            m.Fire = Fire;

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NewMapInfo : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewMapInfo; }
        }

        public int MapIndex;
        public ClientMapInfo Info;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewMapInfo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MapIndex = m.MapIndex;
            Info = ProtoBridge.FromProtoClientMapInfo(m.Info);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewMapInfo();
            m.MapIndex = MapIndex;
            m.Info = ProtoBridge.ToProtoClientMapInfo(Info);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class WorldMapSetupInfo : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.WorldMapSetup; }
        }

        public WorldMapSetup Setup;
        public int TeleportToNPCCost;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.WorldMapSetupInfo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Setup = ProtoBridge.FromProtoWorldMapSetup(m.Setup);
            TeleportToNPCCost = m.TeleportToNPCCost;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.WorldMapSetupInfo();
            m.Setup = ProtoBridge.ToProtoWorldMapSetup(Setup);
            m.TeleportToNPCCost = TeleportToNPCCost;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SearchMapResult : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.SearchMapResult; }
        }

        public int MapIndex = -1;
        public uint NPCIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SearchMapResult.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MapIndex = m.MapIndex;
            NPCIndex = m.NPCIndex;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SearchMapResult();
            m.MapIndex = MapIndex;
            m.NPCIndex = NPCIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public class UserInformation : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserInformation; }
        }

        public uint ObjectID;
        public uint RealId;
        public string Name = string.Empty;
        public string GuildName = string.Empty;
        public string GuildRank = string.Empty;
        public Color NameColour;
        public MirClass Class;
        public MirGender Gender;
        public ushort Level;
        public Point Location;
        public MirDirection Direction;
        public byte Hair;
        public int HP, MP;
        public long Experience, MaxExperience;

        public LevelEffects LevelEffects;

        public UserItem[] Inventory, Equipment, QuestInventory;
        // 三种货币：金币/元宝/传奇币，均不区分绑定与非绑定（绑定也并入同一字段）
        public uint Gold, Credit, LegendCoin;
        public uint SExp; // 10倍经验点剩余数量（原始传奇 expMedal.actPoints）

        public bool HasExpandedStorage;
        public bool HasStoragePassword;
        public bool RequireStoragePassword;
        public DateTime StoragePasswordLastSet;
        public DateTime ExpandedStorageExpiryTime;

        public List<ClientMagic> Magics = new List<ClientMagic>();

        public List<ClientIntelligentCreature> IntelligentCreatures = new List<ClientIntelligentCreature>();
        public IntelligentCreatureType SummonedCreatureType = IntelligentCreatureType.None;
        public bool CreatureSummoned;
        public bool AllowObserve;
        public bool Observer;



        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserInformation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Equipment = new UserItem[m.EquipmentLength]; foreach (var slot in m.Equipment) { if (slot.Slot >= 0 && slot.Slot < Equipment.Length) Equipment[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
            QuestInventory = new UserItem[m.QuestInventoryLength]; foreach (var slot in m.QuestInventory) { if (slot.Slot >= 0 && slot.Slot < QuestInventory.Length) QuestInventory[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
            Inventory = new UserItem[m.InventoryLength]; foreach (var slot in m.Inventory) { if (slot.Slot >= 0 && slot.Slot < Inventory.Length) Inventory[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
            Equipment = new UserItem[m.EquipmentLength]; foreach (var slot in m.Equipment) { if (slot.Slot >= 0 && slot.Slot < Equipment.Length) Equipment[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
            ObjectID = m.ObjectID;
            RealId = m.RealId;
            Name = m.Name;
            GuildName = m.GuildName;
            GuildRank = m.GuildRank;
            NameColour = ProtoBridge.ColorFromUInt(m.NameColour);
            Class = ((MirClass)m.Class);
            Gender = ((MirGender)m.Gender);
            Level = ((ushort)m.Level);
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Hair = ((byte)m.Hair);
            LevelEffects = ((LevelEffects)m.LevelEffects);
            HP = m.HP;
            MP = m.MP;
            Experience = m.Experience;
            MaxExperience = m.MaxExperience;
            Gold = m.Gold;
            Credit = m.Credit;
            LegendCoin = m.LegendCoin;
            SExp = m.SExp;
            HasExpandedStorage = m.HasExpandedStorage;
            HasStoragePassword = m.HasStoragePassword;
            RequireStoragePassword = m.RequireStoragePassword;
            StoragePasswordLastSet = DateTime.FromBinary(m.StoragePasswordLastSet);
            ExpandedStorageExpiryTime = DateTime.FromBinary(m.ExpandedStorageExpiryTime);
            Magics = m.Magics.Select(x => ProtoBridge.FromProtoClientMagic(x)).ToList();
            IntelligentCreatures = m.IntelligentCreatures.Select(x => ProtoBridge.FromProtoClientIntelligentCreature(x)).ToList();
            SummonedCreatureType = ((IntelligentCreatureType)m.SummonedCreatureType);
            CreatureSummoned = m.CreatureSummoned;
            AllowObserve = m.AllowObserve;
            Observer = m.Observer;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserInformation();
            m.ObjectID = ObjectID;
            m.RealId = RealId;
            m.Name = Name;
            m.GuildName = GuildName;
            m.GuildRank = GuildRank;
            m.NameColour = ProtoBridge.ColorToUInt(NameColour);
            m.Class = ((int)Class);
            m.Gender = ((int)Gender);
            m.Level = ((int)Level);
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Hair = ((int)Hair);
            m.LevelEffects = ((int)LevelEffects);
            m.HP = HP;
            m.MP = MP;
            m.Experience = Experience;
            m.MaxExperience = MaxExperience;
            m.Gold = Gold;
            m.Credit = Credit;
            m.LegendCoin = LegendCoin;
            m.SExp = SExp;
            m.HasExpandedStorage = HasExpandedStorage;
            m.HasStoragePassword = HasStoragePassword;
            m.RequireStoragePassword = RequireStoragePassword;
            m.StoragePasswordLastSet = StoragePasswordLastSet.ToBinary();
            m.ExpandedStorageExpiryTime = ExpandedStorageExpiryTime.ToBinary();
            m.Magics.AddRange(Magics.Select(x => ProtoBridge.ToProtoClientMagic(x)).ToList());
            m.IntelligentCreatures.AddRange(IntelligentCreatures.Select(x => ProtoBridge.ToProtoClientIntelligentCreature(x)).ToList());
            m.SummonedCreatureType = ((int)SummonedCreatureType);
            m.CreatureSummoned = CreatureSummoned;
            m.AllowObserve = AllowObserve;
            m.Observer = Observer;            m.InventoryLength = Inventory == null ? 0 : Inventory.Length; if (Inventory != null) { for (int __i = 0; __i < Inventory.Length; __i++) { if (Inventory[__i] == null) continue; m.Inventory.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(Inventory[__i]) }); } }            m.QuestInventoryLength = QuestInventory == null ? 0 : QuestInventory.Length; if (QuestInventory != null) { for (int __i = 0; __i < QuestInventory.Length; __i++) { if (QuestInventory[__i] == null) continue; m.QuestInventory.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(QuestInventory[__i]) }); } }            m.EquipmentLength = Equipment == null ? 0 : Equipment.Length; if (Equipment != null) { for (int __i = 0; __i < Equipment.Length; __i++) { if (Equipment[__i] == null) continue; m.Equipment.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(Equipment[__i]) }); } }





            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UserSlotsRefresh : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserSlotsRefresh; }
        }
  
        public UserItem[] Inventory, Equipment;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserSlotsRefresh.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Equipment = new UserItem[m.EquipmentLength]; foreach (var slot in m.Equipment) { if (slot.Slot >= 0 && slot.Slot < Equipment.Length) Equipment[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
            Inventory = new UserItem[m.InventoryLength]; foreach (var slot in m.Inventory) { if (slot.Slot >= 0 && slot.Slot < Inventory.Length) Inventory[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserSlotsRefresh();            m.InventoryLength = Inventory == null ? 0 : Inventory.Length; if (Inventory != null) { for (int __i = 0; __i < Inventory.Length; __i++) { if (Inventory[__i] == null) continue; m.Inventory.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(Inventory[__i]) }); } }            m.EquipmentLength = Equipment == null ? 0 : Equipment.Length; if (Equipment != null) { for (int __i = 0; __i < Equipment.Length; __i++) { if (Equipment[__i] == null) continue; m.Equipment.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(Equipment[__i]) }); } }






            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UserLocation : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserLocation; }
        }

        public override bool Observable
        {
            get { return false; }
        }

        public Point Location;
        public MirDirection Direction;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserLocation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserLocation();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public class ObjectPlayer : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectPlayer; }
        }

        public uint ObjectID;
        public string Name = string.Empty;
        public string GuildName = string.Empty;
        public string GuildRankName = string.Empty;
        public Color NameColour;
        public MirClass Class;
        public MirGender Gender;
        public ushort Level;
        public Point Location;
        public MirDirection Direction;
        public byte Hair;
        public byte Light;
		public short Weapon, WeaponEffect, Armour;
		public PoisonType Poison;
        public bool Dead, Hidden;
        public SpellEffect Effect;
        public byte WingEffect;
        public bool Extra;

        public short MountType;
        public bool RidingMount;
        public bool Fishing;

        public short TransformType;

        public uint ElementOrbEffect;
        public uint ElementOrbLvl;
        public uint ElementOrbMax;

        public LevelEffects LevelEffects;

        // 原始传奇 origin 分层渲染：各层页游 id，由服务端下发（客户端查 cm.item[col17] 或 cm.title[id].model 得模型号）。
        // cm.title 十大类（radioName）：装扮0 / 幻武1 / 足迹2 / 称号3 / 徽记4 / 法阵5 / 旋光7 / 灵宠8(独立宠物,不在此) / 坐骑9 / 羽翼13。
        // 本服务端版本仅追踪 坐骑(MountType) 与 翅膀(Looks_Wings)；其余装扮类 cosmetics 暂未追踪，默认 0（不画），待装扮系统补上即点亮。
        public int OriginArmourID;    // 盔甲槽页游物品 id → cm.item[col17]（身体）
        public int OriginWeaponID;    // 武器槽页游物品 id → cm.item[col17]（武器）
        public int OriginWingID;      // = Looks_Wings（羽翼/光翼外观 id，待接 cm.title type13）
        public int OriginMountID;     // = MountType（坐骑外观 id）
        public int OriginZhuangBanID; // 装扮 type0（时装身体，覆盖身体）
        public int OriginHuanWuID;    // 幻武 type1（时装武器，覆盖武器）
        public int OriginFootID;      // 足迹 type2
        public int OriginTitleID;     // 称号 type3
        public int OriginHuiJiID;     // 徽记 type4
        public int OriginZhenfaID;    // 法阵 type5
        public int OriginXuanGuangID; // 旋光 type7

        // 页游装饰装备层（cm.item[type] 角色精灵；type：斗笠50/勋章51/玉佩52/护盾53/护肩54/披风55/面纱406/疗伤石）。默认 0 = 不绘制。
        public int OriginDouLiID;     // 斗笠（头部）
        public int OriginMianShaID;   // 面纱（面部）
        public int OriginYuPeiID;     // 玉佩
        public int OriginXunZhangID;  // 勋章（荣誉勋章）
        public int OriginHuDunID;     // 护盾
        public int OriginHuJianID;    // 护肩
        public int OriginPiFengID;    // 披风
        public int OriginLiaoShangID; // 疗伤石

        public List<BuffType> Buffs = new List<BuffType>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectPlayer.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Hidden = m.Hidden;
            Weapon = (short)m.Weapon;
            WeaponEffect = (short)m.WeaponEffect;
            Armour = (short)m.Armour;
            Dead = m.Dead;
            ObjectID = m.ObjectID;
            Name = m.Name;
            GuildName = m.GuildName;
            GuildRankName = m.GuildRankName;
            NameColour = ProtoBridge.ColorFromUInt(m.NameColour);
            Class = ((MirClass)m.Class);
            Gender = ((MirGender)m.Gender);
            Level = ((ushort)m.Level);
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Hair = ((byte)m.Hair);
            Light = ((byte)m.Light);
            Poison = ((PoisonType)m.Poison);
            Effect = ((SpellEffect)m.Effect);
            WingEffect = ((byte)m.WingEffect);
            Extra = m.Extra;
            MountType = ((short)m.MountType);
            RidingMount = m.RidingMount;
            Fishing = m.Fishing;
            TransformType = ((short)m.TransformType);
            ElementOrbEffect = m.ElementOrbEffect;
            ElementOrbLvl = m.ElementOrbLvl;
            ElementOrbMax = m.ElementOrbMax;
            LevelEffects = ((LevelEffects)m.LevelEffects);
            OriginArmourID = m.OriginArmourID;
            OriginWeaponID = m.OriginWeaponID;
            OriginWingID = m.OriginWingID;
            OriginMountID = m.OriginMountID;
            OriginZhuangBanID = m.OriginZhuangBanID;
            OriginHuanWuID = m.OriginHuanWuID;
            OriginFootID = m.OriginFootID;
            OriginTitleID = m.OriginTitleID;
            OriginHuiJiID = m.OriginHuiJiID;
            OriginZhenfaID = m.OriginZhenfaID;
            OriginXuanGuangID = m.OriginXuanGuangID;
            OriginDouLiID = m.OriginDouLiID;
            OriginMianShaID = m.OriginMianShaID;
            OriginYuPeiID = m.OriginYuPeiID;
            OriginXunZhangID = m.OriginXunZhangID;
            OriginHuDunID = m.OriginHuDunID;
            OriginHuJianID = m.OriginHuJianID;
            OriginPiFengID = m.OriginPiFengID;
            OriginLiaoShangID = m.OriginLiaoShangID;
            Buffs = m.Buffs.Select(x => ((BuffType)x)).ToList();
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectPlayer();
            m.ObjectID = ObjectID;
            m.Name = Name;
            m.GuildName = GuildName;
            m.GuildRankName = GuildRankName;
            m.NameColour = ProtoBridge.ColorToUInt(NameColour);
            m.Class = ((int)Class);
            m.Gender = ((int)Gender);
            m.Level = ((int)Level);
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Hair = ((int)Hair);
            m.Light = ((int)Light);
            m.Poison = ((int)Poison);
            m.Effect = ((int)Effect);
            m.WingEffect = ((int)WingEffect);
            m.Extra = Extra;
            m.MountType = ((int)MountType);
            m.RidingMount = RidingMount;
            m.Fishing = Fishing;
            m.TransformType = ((int)TransformType);
            m.ElementOrbEffect = ElementOrbEffect;
            m.ElementOrbLvl = ElementOrbLvl;
            m.ElementOrbMax = ElementOrbMax;
            m.LevelEffects = ((int)LevelEffects);
            m.OriginArmourID = OriginArmourID;
            m.OriginWeaponID = OriginWeaponID;
            m.OriginWingID = OriginWingID;
            m.OriginMountID = OriginMountID;
            m.OriginZhuangBanID = OriginZhuangBanID;
            m.OriginHuanWuID = OriginHuanWuID;
            m.OriginFootID = OriginFootID;
            m.OriginTitleID = OriginTitleID;
            m.OriginHuiJiID = OriginHuiJiID;
            m.OriginZhenfaID = OriginZhenfaID;
            m.OriginXuanGuangID = OriginXuanGuangID;
            m.OriginDouLiID = OriginDouLiID;
            m.OriginMianShaID = OriginMianShaID;
            m.OriginYuPeiID = OriginYuPeiID;
            m.OriginXunZhangID = OriginXunZhangID;
            m.OriginHuDunID = OriginHuDunID;
            m.OriginHuJianID = OriginHuJianID;
            m.OriginPiFengID = OriginPiFengID;
            m.OriginLiaoShangID = OriginLiaoShangID;
            m.Buffs.AddRange(Buffs.Select(x => ((int)x)).ToList());            m.Weapon = ((int)Weapon);
            m.WeaponEffect = ((int)WeaponEffect);
            m.Armour = ((int)Armour);
            m.Dead = Dead;            m.Hidden = Hidden;




            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectRemove : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectRemove; }
        }

        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectRemove.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectRemove();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }
    public sealed class ObjectTurn : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectTurn; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectTurn.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectTurn();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectWalk : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectWalk; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectWalk.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectWalk();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectRun : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectRun; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectRun.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectRun();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Chat : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.Chat; }
        }

        public override bool Observable
        {
            get { return Type != ChatType.PrivateChat; }
        }

        public string Message = string.Empty;
        public ChatType Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Chat.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Message = m.Message;
            Type = ((ChatType)m.Type);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Chat();
            m.Message = Message;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectChat : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectChat; }
        }

        public uint ObjectID;
        public string Text = string.Empty;
        public ChatType Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectChat.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Text = m.Text;
            Type = ((ChatType)m.Type);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectChat();
            m.ObjectID = ObjectID;
            m.Text = Text;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    // 背包整理结果：服务器整理完整体下发背包数组（含空槽）。
    // 序列化与 UserInformation.Inventory 同模板：长度 + 每格 [bool 非空][UserItem.Save]。
    public sealed class RefreshInventory : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RefreshInventory; }
        }

        public override bool Observable => false;

        public UserItem[] Inventory;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RefreshInventory.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Inventory = new UserItem[m.InventoryLength]; foreach (var slot in m.Inventory) { if (slot.Slot >= 0 && slot.Slot < Inventory.Length) Inventory[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RefreshInventory();            m.InventoryLength = Inventory == null ? 0 : Inventory.Length; if (Inventory != null) { for (int __i = 0; __i < Inventory.Length; __i++) { if (Inventory[__i] == null) continue; m.Inventory.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(Inventory[__i]) }); } }

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NewChatItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewChatItem; }
        }

        public UserItem Item;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewChatItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Item = ProtoBridge.FromProtoUserItem(m.Item);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewChatItem();
            m.Item = ProtoBridge.ToProtoUserItem(Item);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MoveItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.MoveItem; }
        }

        public MirGridType Grid;
        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MoveItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Grid = ((MirGridType)m.Grid);
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MoveItem();
            m.Grid = ((int)Grid);
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class EquipItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.EquipItem; }
        }

        public MirGridType Grid;
        public ulong UniqueID;
        public int To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.EquipItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            To = m.To;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.EquipItem();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.To = To;
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MergeItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.MergeItem; }
        }

        public MirGridType GridFrom, GridTo;
        public ulong IDFrom, IDTo;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MergeItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            GridTo = (MirGridType)m.GridTo;
            GridFrom = (MirGridType)m.GridFrom;
            IDFrom = m.IDFrom;
            IDTo = m.IDTo;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MergeItem();
            m.Success = Success;            m.GridFrom = ((int)GridFrom);
            m.IDFrom = IDFrom;
            m.IDTo = IDTo;            m.GridTo = ((int)GridTo);


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RemoveItem; }
        }

        public MirGridType Grid;
        public ulong UniqueID;
        public int To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RemoveItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            To = m.To;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RemoveItem();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.To = To;
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveSlotItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RemoveSlotItem; }
        }

        public MirGridType Grid;
        public MirGridType GridTo;
        public ulong UniqueID;
        public int To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RemoveSlotItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            GridTo = ((MirGridType)m.GridTo);
            UniqueID = m.UniqueID;
            To = m.To;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RemoveSlotItem();
            m.Grid = ((int)Grid);
            m.GridTo = ((int)GridTo);
            m.UniqueID = UniqueID;
            m.To = To;
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TakeBackItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.TakeBackItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TakeBackItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TakeBackItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StoreItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.StoreItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.StoreItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.StoreItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DepositRefineItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DepositRefineItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DepositRefineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DepositRefineItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RetrieveRefineItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RetrieveRefineItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RetrieveRefineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RetrieveRefineItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RefineCancel : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RefineCancel; }
        }

        public bool Unlock;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RefineCancel.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Unlock = m.Unlock;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RefineCancel();
            m.Unlock = Unlock;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RefineItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RefineItem; }
        }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RefineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RefineItem();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DepositTradeItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DepositTradeItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DepositTradeItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DepositTradeItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RetrieveTradeItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RetrieveTradeItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RetrieveTradeItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RetrieveTradeItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SplitItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.SplitItem; }
        }

        public UserItem Item;
        public MirGridType Grid;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SplitItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Item = ProtoBridge.FromProtoUserItem(m.Item);
            Grid = ((MirGridType)m.Grid);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SplitItem();
            m.Item = ProtoBridge.ToProtoUserItem(Item);
            m.Grid = ((int)Grid);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SplitItem1 : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.SplitItem1; }
        }

        public MirGridType Grid;
        public ulong UniqueID;
        public ushort Count;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SplitItem1.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SplitItem1();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UseItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UseItem; }
        }

        public ulong UniqueID;
        public bool Success;
        public MirGridType Grid;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UseItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Success = m.Success;
            Grid = ((MirGridType)m.Grid);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UseItem();
            m.UniqueID = UniqueID;
            m.Success = Success;
            m.Grid = ((int)Grid);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DropItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DropItem; }
        }

        public ulong UniqueID;
        public ushort Count;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DropItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DropItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class PlayerUpdate : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.PlayerUpdate; }
        }

        public uint ObjectID;
        public byte Light;
		public short Weapon, WeaponEffect, Armour;
		public byte WingEffect;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.PlayerUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Weapon = (short)m.Weapon;
            WeaponEffect = (short)m.WeaponEffect;
            Armour = (short)m.Armour;
            ObjectID = m.ObjectID;
            Light = ((byte)m.Light);
            WingEffect = ((byte)m.WingEffect);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.PlayerUpdate();
            m.ObjectID = ObjectID;
            m.Light = ((int)Light);
            m.WingEffect = ((int)WingEffect);            m.Weapon = ((int)Weapon);
            m.WeaponEffect = ((int)WeaponEffect);
            m.Armour = ((int)Armour);

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class PlayerInspect : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.PlayerInspect; }
        }

        public override bool Observable
        {
            get { return false; }
        }

        public string Name = string.Empty;
        public string GuildName = string.Empty;
        public string GuildRank = string.Empty;
        public UserItem[] Equipment;
        public MirClass Class;
        public MirGender Gender;
        public byte Hair;
        public ushort Level;
        public string LoverName;
        public bool AllowObserve;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.PlayerInspect.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            GuildName = m.GuildName;
            GuildRank = m.GuildRank;
            Equipment = m.Equipment.Select(x => ProtoBridge.FromProtoUserItem(x)).ToArray();
            Class = ((MirClass)m.Class);
            Gender = ((MirGender)m.Gender);
            Hair = ((byte)m.Hair);
            Level = ((ushort)m.Level);
            LoverName = m.LoverName;
            AllowObserve = m.AllowObserve;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.PlayerInspect();
            m.Name = Name;
            m.GuildName = GuildName;
            m.GuildRank = GuildRank;
            m.Equipment.AddRange(Equipment.Select(x => ProtoBridge.ToProtoUserItem(x)).ToList());
            m.Class = ((int)Class);
            m.Gender = ((int)Gender);
            m.Hair = ((int)Hair);
            m.Level = ((int)Level);
            m.LoverName = LoverName;
            m.AllowObserve = AllowObserve;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MarriageRequest : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MarriageRequest; } }

        public string Name;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MarriageRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MarriageRequest();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DivorceRequest : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.DivorceRequest; } }

        public string Name;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DivorceRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DivorceRequest();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MentorRequest : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MentorRequest; } }

        public string Name;
        public ushort Level;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MentorRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Level = ((ushort)m.Level);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MentorRequest();
            m.Name = Name;
            m.Level = ((int)Level);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class TradeRequest : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.TradeRequest; } }

        public string Name;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TradeRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TradeRequest();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeAccept : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.TradeAccept; } }

        public string Name;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TradeAccept.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TradeAccept();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeGold : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.TradeGold; }
        }

        public uint Amount;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TradeGold.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TradeGold();
            m.Amount = Amount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.TradeItem; }
        }

        public UserItem[] TradeItems;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TradeItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            TradeItems = new UserItem[m.TradeItemsLength]; foreach (var slot in m.TradeItems) { if (slot.Slot >= 0 && slot.Slot < TradeItems.Length) TradeItems[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TradeItem();            m.TradeItemsLength = TradeItems == null ? 0 : TradeItems.Length; if (TradeItems != null) { for (int __i = 0; __i < TradeItems.Length; __i++) { if (TradeItems[__i] == null) continue; m.TradeItems.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(TradeItems[__i]) }); } }

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeConfirm : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.TradeConfirm; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TradeConfirm.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TradeConfirm();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeCancel : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.TradeCancel; }
        }

        public bool Unlock;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TradeCancel.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Unlock = m.Unlock;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TradeCancel();
            m.Unlock = Unlock;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class LogOutSuccess : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LogOutSuccess; }
        }

        public override bool Observable => false;

        public List<SelectInfo> Characters = new List<SelectInfo>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LogOutSuccess.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Characters = m.Characters.Select(x => ProtoBridge.FromProtoSelectInfo(x)).ToList();
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LogOutSuccess();
            m.Characters.AddRange(Characters.Select(x => ProtoBridge.ToProtoSelectInfo(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LogOutFailed : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LogOutFailed; }
        }

        public override bool Observable => false;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LogOutFailed.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LogOutFailed();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ReturnToLogin : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ReturnToLogin; }
        }

        public override bool Observable => false;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ReturnToLogin.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ReturnToLogin();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class TimeOfDay : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.TimeOfDay; }
        }

        public LightSetting Lights;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TimeOfDay.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Lights = ((LightSetting)m.Lights);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TimeOfDay();
            m.Lights = ((int)Lights);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChangeAMode : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ChangeAMode; }
        }

        public AttackMode Mode;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ChangeAMode.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Mode = ((AttackMode)m.Mode);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ChangeAMode();
            m.Mode = ((int)Mode);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChangePMode : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ChangePMode; }
        }

        public PetMode Mode;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ChangePMode.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Mode = ((PetMode)m.Mode);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ChangePMode();
            m.Mode = ((int)Mode);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectItem; }
        }

        public uint ObjectID;
        public string Name = string.Empty;
        public Color NameColour;
        public Point Location;
        public ushort Image;
        public ItemGrade grade;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Name = m.Name;
            NameColour = ProtoBridge.ColorFromUInt(m.NameColour);
            Location = new Point(m.Location.X, m.Location.Y);
            Image = ((ushort)m.Image);
            grade = ((ItemGrade)m.Grade);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectItem();
            m.ObjectID = ObjectID;
            m.Name = Name;
            m.NameColour = ProtoBridge.ColorToUInt(NameColour);
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Image = ((int)Image);
            m.Grade = ((int)grade);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectGold : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectGold; }
        }

        public uint ObjectID;
        public uint Gold;
        public Point Location;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectGold.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Gold = m.Gold;
            Location = new Point(m.Location.X, m.Location.Y);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectGold();
            m.ObjectID = ObjectID;
            m.Gold = Gold;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GainedItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GainedItem; }
        }

        public UserItem Item;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GainedItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Item = ProtoBridge.FromProtoUserItem(m.Item);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GainedItem();
            m.Item = ProtoBridge.ToProtoUserItem(Item);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GainedGold : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GainedGold; }
        }

        public uint Gold;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GainedGold.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Gold = m.Gold;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GainedGold();
            m.Gold = Gold;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LoseGold : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LoseGold; }
        }

        public uint Gold;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LoseGold.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Gold = m.Gold;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LoseGold();
            m.Gold = Gold;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GainedCredit : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GainedCredit; }
        }

        public uint Credit;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GainedCredit.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Credit = m.Credit;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GainedCredit();
            m.Credit = Credit;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LoseCredit : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LoseCredit; }
        }

        public uint Credit;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LoseCredit.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Credit = m.Credit;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LoseCredit();
            m.Credit = Credit;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GainedLegendCoin : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GainedLegendCoin; }
        }

        public uint LegendCoin;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GainedLegendCoin.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            LegendCoin = m.LegendCoin;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GainedLegendCoin();
            m.LegendCoin = LegendCoin;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LoseLegendCoin : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LoseLegendCoin; }
        }

        public uint LegendCoin;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LoseLegendCoin.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            LegendCoin = m.LegendCoin;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LoseLegendCoin();
            m.LegendCoin = LegendCoin;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectMonster : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectMonster; }
        }

        public uint ObjectID;
        public string Name = string.Empty;
        public Color NameColour;
        public Point Location;
        public Monster Image;
        public MirDirection Direction;
        public byte Effect, AI, Light;
        public bool Dead, Skeleton;
        public PoisonType Poison;
        public bool Hidden, Extra;
        public byte ExtraByte;
        public long ShockTime;
        public bool BindingShotCenter;
        public uint MasterObjectId;
        public MonsterType Rarity;

        public List<BuffType> Buffs = new List<BuffType>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectMonster.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Extra = m.Extra;
            Hidden = m.Hidden;
            Light = (byte)m.Light;
            Effect = (byte)m.Effect;
            AI = (byte)m.AI;
            Dead = m.Dead;
            Skeleton = m.Skeleton;
            ObjectID = m.ObjectID;
            Name = m.Name;
            NameColour = ProtoBridge.ColorFromUInt(m.NameColour);
            Location = new Point(m.Location.X, m.Location.Y);
            Image = ((Monster)m.Image);
            Direction = ((MirDirection)m.Direction);
            Poison = ((PoisonType)m.Poison);
            ExtraByte = ((byte)m.ExtraByte);
            ShockTime = m.ShockTime;
            BindingShotCenter = m.BindingShotCenter;
            MasterObjectId = m.MasterObjectId;
            Rarity = ((MonsterType)m.Rarity);
            Buffs = m.Buffs.Select(x => ((BuffType)x)).ToList();
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectMonster();
            m.ObjectID = ObjectID;
            m.Name = Name;
            m.NameColour = ProtoBridge.ColorToUInt(NameColour);
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Image = ((int)Image);
            m.Direction = ((int)Direction);
            m.Poison = ((int)Poison);
            m.ExtraByte = ((int)ExtraByte);
            m.ShockTime = ShockTime;
            m.BindingShotCenter = BindingShotCenter;
            m.MasterObjectId = MasterObjectId;
            m.Rarity = ((int)Rarity);
            m.Buffs.AddRange(Buffs.Select(x => ((int)x)).ToList());            m.AI = ((int)AI);
            m.Dead = Dead;
            m.Skeleton = Skeleton;            m.Effect = ((int)Effect);            m.Light = ((int)Light);            m.Hidden = Hidden;            m.Extra = Extra;





            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }
    public sealed class ObjectAttack : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectAttack; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;
        public Spell Spell;
        public byte Level;
        public byte Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectAttack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Spell = ((Spell)m.Spell);
            Level = ((byte)m.Level);
            Type = ((byte)m.Type);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectAttack();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Spell = ((int)Spell);
            m.Level = ((int)Level);
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Struck : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.Struck; }
        }

        public uint AttackerID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Struck.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AttackerID = m.AttackerID;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Struck();
            m.AttackerID = AttackerID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectStruck : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectStruck; }
        }

        public uint ObjectID;
        public uint AttackerID;
        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectStruck.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            AttackerID = m.AttackerID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectStruck();
            m.ObjectID = ObjectID;
            m.AttackerID = AttackerID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DamageIndicator : Packet
    {
        public int Damage;
        public DamageType Type;
        public uint ObjectID;
        public int DamageId;

        public override short Index
        {
            get { return (short)ServerPacketIds.DamageIndicator; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DamageIndicator.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Damage = m.Damage;
            Type = ((DamageType)m.Type);
            ObjectID = m.ObjectID;
            DamageId = m.DamageId;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DamageIndicator();
            m.Damage = Damage;
            m.Type = ((int)Type);
            m.ObjectID = ObjectID;
            m.DamageId = DamageId;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DuraChanged : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DuraChanged; }
        }

        public ulong UniqueID;
        public ushort CurrentDura;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DuraChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            CurrentDura = ((ushort)m.CurrentDura);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DuraChanged();
            m.UniqueID = UniqueID;
            m.CurrentDura = ((int)CurrentDura);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class HealthChanged : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.HealthChanged; }
        }

        public int HP, MP;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.HealthChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MP = m.MP;
            HP = m.HP;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.HealthChanged();            m.HP = HP;            m.MP = MP;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DeleteItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DeleteItem; }
        }

        public ulong UniqueID;
        public ushort Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DeleteItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DeleteItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Death : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.Death; }
        }

        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Death.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Death();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectDied : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectDied; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;
        public byte Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectDied.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Type = ((byte)m.Type);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectDied();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ColourChanged : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ColourChanged; }
        }

        public Color NameColour;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ColourChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            NameColour = ProtoBridge.ColorFromUInt(m.NameColour);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ColourChanged();
            m.NameColour = ProtoBridge.ColorToUInt(NameColour);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectColourChanged : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectColourChanged; }
        }

        public uint ObjectID;
        public Color NameColour;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectColourChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            NameColour = ProtoBridge.ColorFromUInt(m.NameColour);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectColourChanged();
            m.ObjectID = ObjectID;
            m.NameColour = ProtoBridge.ColorToUInt(NameColour);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectGuildNameChanged : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectGuildNameChanged; }
        }

        public uint ObjectID;
        public string GuildName;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectGuildNameChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            GuildName = m.GuildName;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectGuildNameChanged();
            m.ObjectID = ObjectID;
            m.GuildName = GuildName;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GainExperience : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GainExperience; }
        }

        public uint Amount;
        // 10倍经验点带来的额外经验（原始传奇 8003 包的 extraExp），追加在包尾不改原有线序。
        public uint ExtraExp;
        public uint SExp; // 本次结算后的 10倍经验点剩余数量

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GainExperience.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
            ExtraExp = m.ExtraExp;
            SExp = m.SExp;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GainExperience();
            m.Amount = Amount;
            m.ExtraExp = ExtraExp;
            m.SExp = SExp;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class LevelChanged : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LevelChanged; }
        }

        public ushort Level;
        public long Experience, MaxExperience;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LevelChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MaxExperience = m.MaxExperience;
            Experience = m.Experience;
            Level = ((ushort)m.Level);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LevelChanged();
            m.Level = ((int)Level);            m.Experience = Experience;            m.MaxExperience = MaxExperience;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectLeveled : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectLeveled; }
        }

        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectLeveled.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectLeveled();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectHarvest : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectHarvest; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectHarvest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectHarvest();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectHarvested : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectHarvested; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectHarvested.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectHarvested();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }
    public sealed class ObjectNPC : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectNpc; }
        }

        public uint ObjectID;
        public string Name = string.Empty;
        public string NameUI = string.Empty;

        public Color NameColour;
        public ushort Image;
        public Color Colour;
        public Point Location;
        public MirDirection Direction;
        public int ConfigIndex;
        public List<int> QuestIDs = new List<int>();

        /// <summary>原始页游 NPC 显示缩放（NPCInfoTable.OriginSettings.ScalePercent / 100，默认 1）。客户端按此倍率绘制。</summary>
        public float Scale = 1f;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectNPC.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Name = m.Name;
            NameUI = m.NameUI;
            NameColour = ProtoBridge.ColorFromUInt(m.NameColour);
            Image = ((ushort)m.Image);
            Colour = ProtoBridge.ColorFromUInt(m.Colour);
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            ConfigIndex = m.ConfigIndex;
            QuestIDs = m.QuestIDs.Select(x => x).ToList();
            Scale = m.Scale;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectNPC();
            m.ObjectID = ObjectID;
            m.Name = Name;
            m.NameUI = NameUI;
            m.NameColour = ProtoBridge.ColorToUInt(NameColour);
            m.Image = ((int)Image);
            m.Colour = ProtoBridge.ColorToUInt(Colour);
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.ConfigIndex = ConfigIndex;
            m.QuestIDs.AddRange(QuestIDs.Select(x => x).ToList());
            m.Scale = Scale;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCResponse : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCResponse; } }

        public List<string> Page;

        // 原始传奇 checknpcTaskDialog：服务端判定时打开「NPC 任务面板」而非普通对话面板。
        public bool OpenQuestPanel;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCResponse.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Page = m.Page.Select(x => x).ToList();
            OpenQuestPanel = m.OpenQuestPanel;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCResponse();
            m.Page.AddRange(Page.Select(x => x).ToList());
            m.OpenQuestPanel = OpenQuestPanel;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectHide : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectHide; } }

        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectHide.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectHide();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectShow : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectShow; } }

        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectShow.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectShow();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Poisoned : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.Poisoned; } }

        public PoisonType Poison;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Poisoned.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Poison = ((PoisonType)m.Poison);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Poisoned();
            m.Poison = ((int)Poison);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectPoisoned : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectPoisoned; } }

        public uint ObjectID;
        public PoisonType Poison;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectPoisoned.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Poison = ((PoisonType)m.Poison);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectPoisoned();
            m.ObjectID = ObjectID;
            m.Poison = ((int)Poison);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MapChanged : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.MapChanged; }
        }

        public int MapIndex;
        public string FileName = string.Empty;
        public string Title = string.Empty;
        public ushort MiniMap, BigMap, Music;
        public LightSetting Lights;
        public Point Location;
        public MirDirection Direction;
        public byte MapDarkLight;
        public WeatherSetting Weather = WeatherSetting.None;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MapChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MiniMap = (ushort)m.MiniMap;
            BigMap = (ushort)m.BigMap;
            Music = (ushort)m.Music;
            MapIndex = m.MapIndex;
            FileName = m.FileName;
            Title = m.Title;
            Lights = ((LightSetting)m.Lights);
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            MapDarkLight = ((byte)m.MapDarkLight);
            Weather = ((WeatherSetting)m.Weather);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MapChanged();
            m.MapIndex = MapIndex;
            m.FileName = FileName;
            m.Title = Title;
            m.Lights = ((int)Lights);
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.MapDarkLight = ((int)MapDarkLight);
            m.Weather = ((int)Weather);            m.MiniMap = ((int)MiniMap);
            m.BigMap = ((int)BigMap);
            m.Music = ((int)Music);

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectTeleportOut : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectTeleportOut; } }

        public uint ObjectID;
        public byte Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectTeleportOut.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Type = ((byte)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectTeleportOut();
            m.ObjectID = ObjectID;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectTeleportIn : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectTeleportIn; } }

        public uint ObjectID;
        public byte Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectTeleportIn.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Type = ((byte)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectTeleportIn();
            m.ObjectID = ObjectID;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TeleportIn : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.TeleportIn; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TeleportIn.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TeleportIn();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCGoods : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCGoods; } }
        public override bool Compressed => true;

        public List<UserItem> List = new List<UserItem>();
        public float Rate;
        public PanelType Type;
        public bool HideAddedStats;

        // 原始传奇商店价格：与 List 等长，0=金币(Gold)/1=元宝(Credit)/2=其它特殊货币
        public List<byte> CurrencyTypes = new List<byte>();
        public List<uint> Prices = new List<uint>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCGoods.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            List = m.List.Select(x => ProtoBridge.FromProtoUserItem(x)).ToList();
            Rate = m.Rate;
            Type = ((PanelType)m.Type);
            HideAddedStats = m.HideAddedStats;
            CurrencyTypes = m.CurrencyTypes.Select(x => ((byte)x)).ToList();
            Prices = m.Prices.Select(x => x).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCGoods();
            m.List.AddRange(List.Select(x => ProtoBridge.ToProtoUserItem(x)).ToList());
            m.Rate = Rate;
            m.Type = ((int)Type);
            m.HideAddedStats = HideAddedStats;
            m.CurrencyTypes.AddRange(CurrencyTypes.Select(x => ((int)x)).ToList());
            m.Prices.AddRange(Prices.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCSell : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCSell; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCSell.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCSell();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCRepair : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCRepair; } }
        public float Rate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCRepair.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Rate = m.Rate;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCRepair();
            m.Rate = Rate;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCSRepair : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCSRepair; } }

        public float Rate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCSRepair.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Rate = m.Rate;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCSRepair();
            m.Rate = Rate;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCRefine : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCRefine; } }

        public float Rate;
        public bool Refining;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCRefine.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Rate = m.Rate;
            Refining = m.Refining;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCRefine();
            m.Rate = Rate;
            m.Refining = Refining;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCCheckRefine : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCCheckRefine; } }


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCCheckRefine.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCCheckRefine();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCCollectRefine : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCCollectRefine; } }

        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCCollectRefine.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Success = m.Success;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCCollectRefine();
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCReplaceWedRing : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCReplaceWedRing; } }

        public float Rate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCReplaceWedRing.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Rate = m.Rate;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCReplaceWedRing();
            m.Rate = Rate;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCStorage : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCStorage; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCStorage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCStorage();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SellItem : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SellItem; } }

        public ulong UniqueID;
        public ushort Count;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SellItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
            Success = m.Success;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SellItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RepairItem : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.RepairItem; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RepairItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RepairItem();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ItemRepaired : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ItemRepaired; } }

        public ulong UniqueID;
        public ushort MaxDura, CurrentDura;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemRepaired.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CurrentDura = (ushort)m.CurrentDura;
            MaxDura = (ushort)m.MaxDura;
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemRepaired();
            m.UniqueID = UniqueID;            m.MaxDura = ((int)MaxDura);            m.CurrentDura = ((int)CurrentDura);


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemSlotSizeChanged : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ItemSlotSizeChanged; } }

        public ulong UniqueID;
        public int SlotSize;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemSlotSizeChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            SlotSize = m.SlotSize;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemSlotSizeChanged();
            m.UniqueID = UniqueID;
            m.SlotSize = SlotSize;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemSealChanged : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ItemSealChanged; } }

        public ulong UniqueID;
        public DateTime ExpiryDate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemSealChanged.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            ExpiryDate = DateTime.FromBinary(m.ExpiryDate);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemSealChanged();
            m.UniqueID = UniqueID;
            m.ExpiryDate = ExpiryDate.ToBinary();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class NewMagic : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewMagic; }
        }

        public ClientMagic Magic;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewMagic.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Magic = ProtoBridge.FromProtoClientMagic(m.Magic);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewMagic();
            m.Magic = ProtoBridge.ToProtoClientMagic(Magic);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveMagic : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RemoveMagic; }
        }

        public int PlaceId;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RemoveMagic.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            PlaceId = m.PlaceId;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RemoveMagic();
            m.PlaceId = PlaceId;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }
    public sealed class MagicLeveled : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.MagicLeveled; }
        }

        public uint ObjectID;
        public Spell Spell;
        public byte Level;
        public ushort Experience;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MagicLeveled.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Spell = ((Spell)m.Spell);
            Level = ((byte)m.Level);
            Experience = ((ushort)m.Experience);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MagicLeveled();
            m.ObjectID = ObjectID;
            m.Spell = ((int)Spell);
            m.Level = ((int)Level);
            m.Experience = ((int)Experience);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Magic : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.Magic; } }

        public Spell Spell;
        public uint TargetID;
        public Point Target;
        public bool Cast;
        public byte Level;

        public List<uint> SecondaryTargetIDs = new List<uint>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Magic.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Spell = ((Spell)m.Spell);
            TargetID = m.TargetID;
            Target = new Point(m.Target.X, m.Target.Y);
            Cast = m.Cast;
            Level = ((byte)m.Level);
            SecondaryTargetIDs = m.SecondaryTargetIDs.Select(x => x).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Magic();
            m.Spell = ((int)Spell);
            m.TargetID = TargetID;
            m.Target = new Web_Mir2.Shared.Protocol.Models.Point { X = Target.X, Y = Target.Y };
            m.Cast = Cast;
            m.Level = ((int)Level);
            m.SecondaryTargetIDs.AddRange(SecondaryTargetIDs.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MagicDelay : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MagicDelay; } }

        public uint ObjectID;
        public Spell Spell;
        public long Delay;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MagicDelay.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Spell = ((Spell)m.Spell);
            Delay = m.Delay;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MagicDelay();
            m.ObjectID = ObjectID;
            m.Spell = ((int)Spell);
            m.Delay = Delay;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MagicCast : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MagicCast; } }

        public Spell Spell;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MagicCast.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Spell = ((Spell)m.Spell);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MagicCast();
            m.Spell = ((int)Spell);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectMagic : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectMagic; } }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;

        public Spell Spell;
        public uint TargetID;
        public Point Target;
        public bool Cast;
        public byte Level;
        public bool SelfBroadcast = false;
        public List<uint> SecondaryTargetIDs = new List<uint>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectMagic.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Spell = ((Spell)m.Spell);
            TargetID = m.TargetID;
            Target = new Point(m.Target.X, m.Target.Y);
            Cast = m.Cast;
            Level = ((byte)m.Level);
            SelfBroadcast = m.SelfBroadcast;
            SecondaryTargetIDs = m.SecondaryTargetIDs.Select(x => x).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectMagic();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Spell = ((int)Spell);
            m.TargetID = TargetID;
            m.Target = new Web_Mir2.Shared.Protocol.Models.Point { X = Target.X, Y = Target.Y };
            m.Cast = Cast;
            m.Level = ((int)Level);
            m.SelfBroadcast = SelfBroadcast;
            m.SecondaryTargetIDs.AddRange(SecondaryTargetIDs.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }



    public sealed class ObjectEffect : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectEffect; } }

        public uint ObjectID;
        public SpellEffect Effect;
        public uint EffectType;
        public uint DelayTime = 0;
        public uint Time = 0;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectEffect.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Effect = ((SpellEffect)m.Effect);
            EffectType = m.EffectType;
            DelayTime = m.DelayTime;
            Time = m.Time;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectEffect();
            m.ObjectID = ObjectID;
            m.Effect = ((int)Effect);
            m.EffectType = EffectType;
            m.DelayTime = DelayTime;
            m.Time = Time;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectProjectile : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectProjectile; } }

        public Spell Spell;
        public uint Source;
        public uint Destination;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectProjectile.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Spell = ((Spell)m.Spell);
            Source = m.Source;
            Destination = m.Destination;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectProjectile();
            m.Spell = ((int)Spell);
            m.Source = Source;
            m.Destination = Destination;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RangeAttack : Packet //ArcherTest
    {
        public override short Index { get { return (short)ServerPacketIds.RangeAttack; } }

        public uint TargetID;
        public Point Target;
        public Spell Spell;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RangeAttack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            TargetID = m.TargetID;
            Target = new Point(m.Target.X, m.Target.Y);
            Spell = ((Spell)m.Spell);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RangeAttack();
            m.TargetID = TargetID;
            m.Target = new Web_Mir2.Shared.Protocol.Models.Point { X = Target.X, Y = Target.Y };
            m.Spell = ((int)Spell);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Pushed : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.Pushed; }
        }

        public Point Location;
        public MirDirection Direction;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Pushed.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Pushed();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectPushed : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectPushed; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectPushed.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectPushed();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectName : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectName; } }

        public uint ObjectID;
        public string Name = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectName.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectName();
            m.ObjectID = ObjectID;
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UserStorage : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.UserStorage; } }

        public UserItem[] Storage;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserStorage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Storage = new UserItem[m.StorageLength]; foreach (var slot in m.Storage) { if (slot.Slot >= 0 && slot.Slot < Storage.Length) Storage[slot.Slot] = ProtoBridge.FromProtoUserItem(slot.Item); }
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserStorage();            m.StorageLength = Storage == null ? 0 : Storage.Length; if (Storage != null) { for (int __i = 0; __i < Storage.Length; __i++) { if (Storage[__i] == null) continue; m.Storage.Add(new Web_Mir2.Shared.Protocol.Models.PUserItemSlot { Slot = __i, Item = ProtoBridge.ToProtoUserItem(Storage[__i]) }); } }

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SwitchGroup : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SwitchGroup; } }

        public bool AllowGroup;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SwitchGroup.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AllowGroup = m.AllowGroup;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SwitchGroup();
            m.AllowGroup = AllowGroup;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DeleteGroup : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.DeleteGroup; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DeleteGroup.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DeleteGroup();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DeleteMember : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.DeleteMember; } }

        public string Name = string.Empty;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DeleteMember.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DeleteMember();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GroupInvite : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GroupInvite; } }

        public string Name = string.Empty;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GroupInvite.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GroupInvite();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class AddMember : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.AddMember; } }

        public string Name = string.Empty;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.AddMember.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.AddMember();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GroupMembersMap : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GroupMembersMap; } }

        public string PlayerName = string.Empty;
        public string PlayerMap = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GroupMembersMap.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            PlayerName = m.PlayerName;
            PlayerMap = m.PlayerMap;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GroupMembersMap();
            m.PlayerName = PlayerName;
            m.PlayerMap = PlayerMap;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SendMemberLocation : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SendMemberLocation; } }

        public string MemberName;
        public Point MemberLocation;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SendMemberLocation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MemberName = m.MemberName;
            MemberLocation = new Point(m.MemberLocation.X, m.MemberLocation.Y);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SendMemberLocation();
            m.MemberName = MemberName;
            m.MemberLocation = new Web_Mir2.Shared.Protocol.Models.Point { X = MemberLocation.X, Y = MemberLocation.Y };
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Revived : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.Revived; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Revived.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Revived();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectRevived : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectRevived; } }
        public uint ObjectID;
        public bool Effect;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectRevived.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Effect = m.Effect;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectRevived();
            m.ObjectID = ObjectID;
            m.Effect = Effect;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SpellToggle : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SpellToggle; } }
        public uint ObjectID;
        public Spell Spell;
        public bool CanUse;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SpellToggle.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Spell = ((Spell)m.Spell);
            CanUse = m.CanUse;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SpellToggle();
            m.ObjectID = ObjectID;
            m.Spell = ((int)Spell);
            m.CanUse = CanUse;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectHealth : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectHealth; } }
        public uint ObjectID;
        public byte Percent, Expire;
        public int HP, MaxHP; // 精确血量（客户端血条显示 "当前/总"，原始传奇 txt_value=truehp/maxHp）

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectHealth.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Percent = (byte)m.Percent;
            Expire = (byte)m.Expire;
            HP = m.HP;
            MaxHP = m.MaxHP;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectHealth();
            m.ObjectID = ObjectID;
            m.Percent = ((int)Percent);
            m.Expire = ((int)Expire);
            m.HP = HP;
            m.MaxHP = MaxHP;

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectMana : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectMana; } }
        public uint ObjectID;
        public byte Percent;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectMana.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Percent = ((byte)m.Percent);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectMana();
            m.ObjectID = ObjectID;
            m.Percent = ((int)Percent);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MapEffect : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MapEffect; } }

        public Point Location;
        public SpellEffect Effect;
        public byte Value;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MapEffect.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Effect = ((SpellEffect)m.Effect);
            Value = ((byte)m.Value);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MapEffect();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Effect = ((int)Effect);
            m.Value = ((int)Value);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class AllowObserve : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.AllowObserve; }
        }

        public bool Allow;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.AllowObserve.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Allow = m.Allow;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.AllowObserve();
            m.Allow = Allow;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectRangeAttack : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectRangeAttack; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;
        public uint TargetID;
        public Point Target;
        public byte Type;
        public Spell Spell;
        public byte Level;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectRangeAttack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            TargetID = m.TargetID;
            Target = new Point(m.Target.X, m.Target.Y);
            Type = ((byte)m.Type);
            Spell = ((Spell)m.Spell);
            Level = ((byte)m.Level);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectRangeAttack();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.TargetID = TargetID;
            m.Target = new Web_Mir2.Shared.Protocol.Models.Point { X = Target.X, Y = Target.Y };
            m.Type = ((int)Type);
            m.Spell = ((int)Spell);
            m.Level = ((int)Level);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class AddBuff : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.AddBuff; } }

        public ClientBuff Buff;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.AddBuff.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Buff = ProtoBridge.FromProtoClientBuff(m.Buff);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.AddBuff();
            m.Buff = ProtoBridge.ToProtoClientBuff(Buff);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveBuff : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.RemoveBuff; } }

        public BuffType Type;
        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RemoveBuff.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Type = ((BuffType)m.Type);
            ObjectID = m.ObjectID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RemoveBuff();
            m.Type = ((int)Type);
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class PauseBuff : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.PauseBuff; } }

        public BuffType Type;
        public uint ObjectID;
        public bool Paused;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.PauseBuff.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Type = ((BuffType)m.Type);
            ObjectID = m.ObjectID;
            Paused = m.Paused;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.PauseBuff();
            m.Type = ((int)Type);
            m.ObjectID = ObjectID;
            m.Paused = Paused;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectHidden : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectHidden; } }
        public uint ObjectID;
        public bool Hidden;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectHidden.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Hidden = m.Hidden;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectHidden();
            m.ObjectID = ObjectID;
            m.Hidden = Hidden;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RefreshItem : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.RefreshItem; } }
        public UserItem Item;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RefreshItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Item = ProtoBridge.FromProtoUserItem(m.Item);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RefreshItem();
            m.Item = ProtoBridge.ToProtoUserItem(Item);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectSpell : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectSpell; }
        }

        public uint ObjectID;
        public Point Location;
        public Spell Spell;
        public MirDirection Direction;
        public bool Param;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectSpell.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Spell = ((Spell)m.Spell);
            Direction = ((MirDirection)m.Direction);
            Param = m.Param;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectSpell();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Spell = ((int)Spell);
            m.Direction = ((int)Direction);
            m.Param = Param;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UserDash : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserDash; }
        }

        public Point Location;
        public MirDirection Direction;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserDash.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserDash();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectDash : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectDash; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectDash.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectDash();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UserDashFail : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserDashFail; }
        }

        public Point Location;
        public MirDirection Direction;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserDashFail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserDashFail();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectDashFail : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectDashFail; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectDashFail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectDashFail();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveDelayedExplosion : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.RemoveDelayedExplosion; } }

        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RemoveDelayedExplosion.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RemoveDelayedExplosion();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCConsign : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCConsign; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCConsign.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCConsign();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCMarket : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCMarket; } }

        public List<ClientAuction> Listings = new List<ClientAuction>();
        public int Pages;
        public bool UserMode;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCMarket.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Listings = m.Listings.Select(x => ProtoBridge.FromProtoClientAuction(x)).ToList();
            Pages = m.Pages;
            UserMode = m.UserMode;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCMarket();
            m.Listings.AddRange(Listings.Select(x => ProtoBridge.ToProtoClientAuction(x)).ToList());
            m.Pages = Pages;
            m.UserMode = UserMode;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCMarketPage : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCMarketPage; } }

        public List<ClientAuction> Listings = new List<ClientAuction>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCMarketPage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Listings = m.Listings.Select(x => ProtoBridge.FromProtoClientAuction(x)).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCMarketPage();
            m.Listings.AddRange(Listings.Select(x => ProtoBridge.ToProtoClientAuction(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildTerritoryPage : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildTerritoryPage; } }

        public List<ClientGTMap> Listings = new List<ClientGTMap>();
        public int length;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildTerritoryPage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Listings = m.Listings.Select(x => ProtoBridge.FromProtoClientGTMap(x)).ToList();
            length = m.Length;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildTerritoryPage();
            m.Listings.AddRange(Listings.Select(x => ProtoBridge.ToProtoClientGTMap(x)).ToList());
            m.Length = length;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ConsignItem : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ConsignItem; } }

        public ulong UniqueID;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ConsignItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Success = m.Success;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ConsignItem();
            m.UniqueID = UniqueID;
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketFail : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MarketFail; } }

        public byte Reason;

        /*
         * 0: Dead.
         * 1: Not talking to TrustMerchant.
         * 2: Already Sold.
         * 3: Expired.
         * 4: Not enough Gold.
         * 5: Not enough bag space.
         * 6: You cannot buy your own items.
         * 7: Trust Merchant is too far.
         * 8: Too much Gold.
         */

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MarketFail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Reason = ((byte)m.Reason);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MarketFail();
            m.Reason = ((int)Reason);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketSuccess : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MarketSuccess; } }

        public string Message = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MarketSuccess.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Message = m.Message;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MarketSuccess();
            m.Message = Message;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectSitDown : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectSitDown; } }
        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;
        public bool Sitting;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectSitDown.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Sitting = m.Sitting;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectSitDown();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Sitting = Sitting;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class InTrapRock : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.InTrapRock; } }
        public bool Trapped;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.InTrapRock.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Trapped = m.Trapped;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.InTrapRock();
            m.Trapped = Trapped;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class BaseStatsInfo : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.BaseStatsInfo; }
        }

        public BaseStats Stats;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.BaseStatsInfo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Stats = ProtoBridge.FromProtoBaseStats(m.Stats);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.BaseStatsInfo();
            m.Stats = ProtoBridge.ToProtoBaseStats(Stats);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UserName : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.UserName; } }
        public uint Id;
        public string Name;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserName.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Id = m.Id;
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserName();
            m.Id = Id;
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChatItemStats : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ChatItemStats; } }
        public ulong ChatItemId;
        public UserItem Stats;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ChatItemStats.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ChatItemId = m.ChatItemId;
            Stats = ProtoBridge.FromProtoUserItem(m.Stats);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ChatItemStats();
            m.ChatItemId = ChatItemId;
            m.Stats = ProtoBridge.ToProtoUserItem(Stats);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GuildNoticeChange : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GuildNoticeChange; }
        }
        public int update = 0;
        public List<string> notice = new List<string>();
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildNoticeChange.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            update = m.Update;
            notice = m.Notice.Select(x => x).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildNoticeChange();
            m.Update = update;
            m.Notice.AddRange(notice.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GuildMemberChange : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GuildMemberChange; }
        }
        public string Name = string.Empty;
        public byte Status = 0;
        public byte RankIndex = 0;
        public List<GuildRank> Ranks = new List<GuildRank>();
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildMemberChange.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Status = ((byte)m.Status);
            RankIndex = ((byte)m.RankIndex);
            Ranks = m.Ranks.Select(x => ProtoBridge.FromProtoGuildRank(x)).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildMemberChange();
            m.Name = Name;
            m.Status = ((int)Status);
            m.RankIndex = ((int)RankIndex);
            m.Ranks.AddRange(Ranks.Select(x => ProtoBridge.ToProtoGuildRank(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GuildStatus : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GuildStatus; }
        }
        public string GuildName = string.Empty;
        public string GuildRankName = string.Empty;
        public byte Level;
        public long Experience;
        public long MaxExperience;
        public uint Gold;
        public byte SparePoints;
        public int MemberCount;
        public int MaxMembers;
        public bool Voting;
        public byte ItemCount;
        public byte BuffCount;
        public GuildRankOptions MyOptions;
        public int MyRankId;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildStatus.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            GuildName = m.GuildName;
            GuildRankName = m.GuildRankName;
            Level = ((byte)m.Level);
            Experience = m.Experience;
            MaxExperience = m.MaxExperience;
            Gold = m.Gold;
            SparePoints = ((byte)m.SparePoints);
            MemberCount = m.MemberCount;
            MaxMembers = m.MaxMembers;
            Voting = m.Voting;
            ItemCount = ((byte)m.ItemCount);
            BuffCount = ((byte)m.BuffCount);
            MyOptions = ((GuildRankOptions)m.MyOptions);
            MyRankId = m.MyRankId;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildStatus();
            m.GuildName = GuildName;
            m.GuildRankName = GuildRankName;
            m.Level = ((int)Level);
            m.Experience = Experience;
            m.MaxExperience = MaxExperience;
            m.Gold = Gold;
            m.SparePoints = ((int)SparePoints);
            m.MemberCount = MemberCount;
            m.MaxMembers = MaxMembers;
            m.Voting = Voting;
            m.ItemCount = ((int)ItemCount);
            m.BuffCount = ((int)BuffCount);
            m.MyOptions = ((int)MyOptions);
            m.MyRankId = MyRankId;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildInvite : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildInvite; } }

        public string Name = string.Empty;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildInvite.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildInvite();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildExpGain : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildExpGain; } }

        public uint Amount = 0;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildExpGain.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildExpGain();
            m.Amount = Amount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildNameRequest : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildNameRequest; } }
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildNameRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildNameRequest();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GuildStorageGoldChange : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildStorageGoldChange; } }
        public uint Amount = 0;
        public byte Type = 0;
        public string Name = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildStorageGoldChange.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
            Type = ((byte)m.Type);
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildStorageGoldChange();
            m.Amount = Amount;
            m.Type = ((int)Type);
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildStorageItemChange : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildStorageItemChange; } }
        public int User = 0;
        public byte Type = 0;
        public int To = 0;
        public int From = 0;
        public GuildStorageItem Item = null;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildStorageItemChange.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            User = m.User;
            Type = ((byte)m.Type);
            To = m.To;
            From = m.From;
            Item = ProtoBridge.FromProtoGuildStorageItem(m.Item);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildStorageItemChange();
            m.User = User;
            m.Type = ((int)Type);
            m.To = To;
            m.From = From;
            m.Item = ProtoBridge.ToProtoGuildStorageItem(Item);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildStorageList : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GuildStorageList; }
        }
        public GuildStorageItem[] Items;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildStorageList.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Items = m.Items.Select(x => ProtoBridge.FromProtoGuildStorageItem(x)).ToArray();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildStorageList();
            m.Items.AddRange(Items.Select(x => ProtoBridge.ToProtoGuildStorageItem(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }
    public sealed class GuildRequestWar : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildRequestWar; } }
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildRequestWar.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildRequestWar();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DefaultNPC : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.DefaultNPC; } }

        public uint ObjectID;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DefaultNPC.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DefaultNPC();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCUpdate : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCUpdate; } }

        public uint NPCID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            NPCID = m.NPCID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCUpdate();
            m.NPCID = NPCID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class NPCImageUpdate : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCImageUpdate; } }

        public uint ObjectID;
        public ushort Image;
        public Color Colour;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCImageUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Image = ((ushort)m.Image);
            Colour = ProtoBridge.ColorFromUInt(m.Colour);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCImageUpdate();
            m.ObjectID = ObjectID;
            m.Image = ((int)Image);
            m.Colour = ProtoBridge.ColorToUInt(Colour);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MountUpdate : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MountUpdate; } }

        public uint ObjectID;
        public short MountType;
        public bool RidingMount;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MountUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            MountType = ((short)m.MountType);
            RidingMount = m.RidingMount;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MountUpdate();
            m.ObjectID = ObjectID;
            m.MountType = ((int)MountType);
            m.RidingMount = RidingMount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class TransformUpdate : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.TransformUpdate; } }

        public uint ObjectID;
        public short TransformType;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TransformUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            TransformType = ((short)m.TransformType);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TransformUpdate();
            m.ObjectID = ObjectID;
            m.TransformType = ((int)TransformType);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class EquipSlotItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.EquipSlotItem; }
        }

        public MirGridType Grid;
        public ulong UniqueID;
        public int To;
        public bool Success;
        public MirGridType GridTo;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.EquipSlotItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            To = m.To;
            Success = m.Success;
            GridTo = ((MirGridType)m.GridTo);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.EquipSlotItem();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.To = To;
            m.Success = Success;
            m.GridTo = ((int)GridTo);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class FishingUpdate : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.FishingUpdate; } }

        public uint ObjectID;
        public bool Fishing;
        public int ProgressPercent;
        public int ChancePercent;
        public Point FishingPoint;
        public bool FoundFish;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.FishingUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Fishing = m.Fishing;
            ProgressPercent = m.ProgressPercent;
            ChancePercent = m.ChancePercent;
            FishingPoint = new Point(m.FishingPoint.X, m.FishingPoint.Y);
            FoundFish = m.FoundFish;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.FishingUpdate();
            m.ObjectID = ObjectID;
            m.Fishing = Fishing;
            m.ProgressPercent = ProgressPercent;
            m.ChancePercent = ChancePercent;
            m.FishingPoint = new Web_Mir2.Shared.Protocol.Models.Point { X = FishingPoint.X, Y = FishingPoint.Y };
            m.FoundFish = FoundFish;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    //public sealed class UpdateQuests : Packet
    //{
    //    public override short Index
    //    {
    //        get { return (short)ServerPacketIds.UpdateQuests; }
    //    }

    //    public List<ClientQuestProgress> CurrentQuests = new List<ClientQuestProgress>();
    //    public List<int> CompletedQuests = new List<int>();

    //    protected override void ReadPacket(BinaryReader reader)
    //    {
    //        int count = reader.ReadInt32();
    //        for (var i = 0; i < count; i++)
    //            CurrentQuests.Add(new ClientQuestProgress(reader));

    //        count = reader.ReadInt32();
    //        for (var i = 0; i < count; i++)
    //            CompletedQuests.Add(reader.ReadInt32());
    //    }
    //    protected override void WritePacket(BinaryWriter writer)
    //    {
    //        writer.Write(CurrentQuests.Count);
    //        foreach (var q in CurrentQuests)
    //            q.Save(writer);

    //        writer.Write(CompletedQuests.Count);
    //        foreach (int q in CompletedQuests)
    //            writer.Write(q);
    //    }
    //}


    public sealed class ChangeQuest : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ChangeQuest; }
        }

        public ClientQuestProgress Quest = new ClientQuestProgress();
        public QuestState QuestState;
        public bool TrackQuest;
        // 自动接龙引导：仅当该任务由“完成上一环后自动接取”时置 true，
        // 客户端据此自动寻路走到该任务关联的 NPC（发放 NPC）。
        public bool AutoGuide;

        // 合并进来的完成列表载荷；普通 Add/Update/Remove 时用默认值即可。
        public List<int> CompletedQuests = new List<int>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ChangeQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Quest = ProtoBridge.FromProtoClientQuestProgress(m.Quest);
            QuestState = ((QuestState)m.QuestState);
            TrackQuest = m.TrackQuest;
            AutoGuide = m.AutoGuide;
            CompletedQuests = m.CompletedQuests.Select(x => x).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ChangeQuest();
            m.Quest = ProtoBridge.ToProtoClientQuestProgress(Quest);
            m.QuestState = ((int)QuestState);
            m.TrackQuest = TrackQuest;
            m.AutoGuide = AutoGuide;
            m.CompletedQuests.AddRange(CompletedQuests.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    /// <summary>服务器确认某个任务的跟踪状态（客户端据此更新任务跟踪栏，不再本地保存）。</summary>
    public sealed class TrackQuest : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.TrackQuest; } }

        public int QuestIndex;
        public bool Track;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.TrackQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            QuestIndex = m.QuestIndex;
            Track = m.Track;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.TrackQuest();
            m.QuestIndex = QuestIndex;
            m.Track = Track;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CompleteQuest : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.CompleteQuest; }
        }

        public List<int> CompletedQuests = new List<int>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.CompleteQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CompletedQuests = m.CompletedQuests.Select(x => x).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.CompleteQuest();
            m.CompletedQuests.AddRange(CompletedQuests.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ShareQuest : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ShareQuest; }
        }

        public int QuestIndex;
        public string SharerName;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ShareQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            QuestIndex = m.QuestIndex;
            SharerName = m.SharerName;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ShareQuest();
            m.QuestIndex = QuestIndex;
            m.SharerName = SharerName;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class GainedQuestItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GainedQuestItem; }
        }

        public UserItem Item;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GainedQuestItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Item = ProtoBridge.FromProtoUserItem(m.Item);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GainedQuestItem();
            m.Item = ProtoBridge.ToProtoUserItem(Item);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DeleteQuestItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DeleteQuestItem; }
        }

        public ulong UniqueID;
        public ushort Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DeleteQuestItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DeleteQuestItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GameShopInfo : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GameShopInfo; }
        }

        public PacketGameShopItem Item;
        public int StockLevel;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GameShopInfo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Item = ProtoBridge.FromProtoPacketGameShopItem(m.Item);
            StockLevel = m.StockLevel;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GameShopInfo();
            m.Item = ProtoBridge.ToProtoPacketGameShopItem(Item);
            m.StockLevel = StockLevel;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GameShopStock : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GameShopStock; }
        }

        public int GIndex;
        public int StockLevel;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GameShopStock.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            GIndex = m.GIndex;
            StockLevel = m.StockLevel;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GameShopStock();
            m.GIndex = GIndex;
            m.StockLevel = StockLevel;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CancelReincarnation : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.CancelReincarnation; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.CancelReincarnation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.CancelReincarnation();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RequestReincarnation : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.RequestReincarnation; } }


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RequestReincarnation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RequestReincarnation();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

    }

    public sealed class UserBackStep : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserBackStep; }
        }

        public Point Location;
        public MirDirection Direction;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserBackStep.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserBackStep();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectBackStep : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectBackStep; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;
        public int Distance;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectBackStep.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Distance = m.Distance;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectBackStep();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Distance = Distance;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UserDashAttack : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserDashAttack; }
        }

        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserDashAttack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserDashAttack();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectDashAttack : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectDashAttack; }
        }

        public uint ObjectID;
        public Point Location;
        public MirDirection Direction;
        public int Distance;


        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectDashAttack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
            Distance = m.Distance;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectDashAttack();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            m.Distance = Distance;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UserAttackMove : Packet // 旧协议占位：逐日剑法已改为原地剑气，不再发位移包
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UserAttackMove; }
        }


        public Point Location;
        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UserAttackMove.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
            Direction = ((MirDirection)m.Direction);
        }


        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UserAttackMove();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CombineItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.CombineItem; }
        }

        public MirGridType Grid;
        public ulong IDFrom, IDTo;
        public bool Success;
        public bool Destroy;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.CombineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            IDFrom = m.IDFrom;
            IDTo = m.IDTo;
            Grid = ((MirGridType)m.Grid);
            Success = m.Success;
            Destroy = m.Destroy;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.CombineItem();
            m.Grid = ((int)Grid);
            m.Success = Success;
            m.Destroy = Destroy;            m.IDFrom = IDFrom;
            m.IDTo = IDTo;

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemUpgraded : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ItemUpgraded; }
        }

        public UserItem Item;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemUpgraded.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Item = ProtoBridge.FromProtoUserItem(m.Item);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemUpgraded();
            m.Item = ProtoBridge.ToProtoUserItem(Item);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SetConcentration : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SetConcentration; } }

        public uint ObjectID;
        public bool Enabled;
        public bool Interrupted;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SetConcentration.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Enabled = m.Enabled;
            Interrupted = m.Interrupted;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SetConcentration();
            m.ObjectID = ObjectID;
            m.Enabled = Enabled;
            m.Interrupted = Interrupted;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    
    public sealed class SetElemental : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SetElemental; } }

        public uint ObjectID;
        public bool Enabled;
        public bool Casted;
        public uint Value;
        public uint ElementType;
        public uint ExpLast;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SetElemental.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Enabled = m.Enabled;
            Casted = m.Casted;
            Value = m.Value;
            ElementType = m.ElementType;
            ExpLast = m.ExpLast;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SetElemental();
            m.ObjectID = ObjectID;
            m.Enabled = Enabled;
            m.Casted = Casted;
            m.Value = Value;
            m.ElementType = ElementType;
            m.ExpLast = ExpLast;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectDeco : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ObjectDeco; }
        }

        public uint ObjectID;
        public Point Location;
        public int Image;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectDeco.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Location = new Point(m.Location.X, m.Location.Y);
            Image = m.Image;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectDeco();
            m.ObjectID = ObjectID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.Image = Image;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ObjectSneaking : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectSneaking; } }
        public uint ObjectID;
        public bool SneakingActive;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectSneaking.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            SneakingActive = m.SneakingActive;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectSneaking();
            m.ObjectID = ObjectID;
            m.SneakingActive = SneakingActive;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ObjectLevelEffects : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ObjectLevelEffects; } }

        public uint ObjectID;
        public LevelEffects LevelEffects;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ObjectLevelEffects.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            LevelEffects = ((LevelEffects)m.LevelEffects);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ObjectLevelEffects();
            m.ObjectID = ObjectID;
            m.LevelEffects = ((int)LevelEffects);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SetBindingShot : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SetBindingShot; } }

        public uint ObjectID;
        public bool Enabled;
        public long Value;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SetBindingShot.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Enabled = m.Enabled;
            Value = m.Value;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SetBindingShot();
            m.ObjectID = ObjectID;
            m.Enabled = Enabled;
            m.Value = Value;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SendOutputMessage : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SendOutputMessage; } }

        public string Message;
        public OutputMessageType Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SendOutputMessage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Message = m.Message;
            Type = ((OutputMessageType)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SendOutputMessage();
            m.Message = Message;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCAwakening : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCAwakening; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCAwakening.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCAwakening();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCDisassemble : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCDisassemble; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCDisassemble.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCDisassemble();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCDowngrade : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCDowngrade; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCDowngrade.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCDowngrade();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NPCReset : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCReset; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCReset.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCReset();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class AwakeningNeedMaterials : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.AwakeningNeedMaterials; } }

        public ItemInfoTable[] Materials;
        public byte[] MaterialsCount;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.AwakeningNeedMaterials.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MaterialsCount = m.MaterialsCount.ToByteArray();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.AwakeningNeedMaterials();
            m.MaterialsCount = Google.Protobuf.ByteString.CopyFrom(MaterialsCount);

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AwakeningLockedItem : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.AwakeningLockedItem; } }

        public ulong UniqueID;
        public bool Locked;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.AwakeningLockedItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Locked = m.Locked;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.AwakeningLockedItem();
            m.UniqueID = UniqueID;
            m.Locked = Locked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Awakening : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.Awakening; } }

        public int result;
        public long removeID = -1;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Awakening.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            result = m.Result;
            removeID = m.RemoveID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Awakening();
            m.Result = result;
            m.RemoveID = removeID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ReceiveMail : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ReceiveMail; }
        }

        public List<ClientMail> Mail = new List<ClientMail>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ReceiveMail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Mail = m.Mail.Select(x => ProtoBridge.FromProtoClientMail(x)).ToList();
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ReceiveMail();
            m.Mail.AddRange(Mail.Select(x => ProtoBridge.ToProtoClientMail(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MailLockedItem : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.MailLockedItem; } }

        public ulong UniqueID;
        public bool Locked;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MailLockedItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Locked = m.Locked;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MailLockedItem();
            m.UniqueID = UniqueID;
            m.Locked = Locked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MailSent : Packet
    {
        public sbyte Result;

        public override short Index
        {
            get { return (short)ServerPacketIds.MailSent; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MailSent.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((sbyte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MailSent();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MailSendRequest : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.MailSendRequest; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MailSendRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MailSendRequest();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ParcelCollected : Packet
    {
        public sbyte Result;

        public override short Index
        {
            get { return (short)ServerPacketIds.ParcelCollected; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ParcelCollected.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Result = ((sbyte)m.Result);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ParcelCollected();
            m.Result = ((int)Result);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MailCost : Packet
    {
        public uint Cost;

        public override short Index
        {
            get { return (short)ServerPacketIds.MailCost; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MailCost.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Cost = m.Cost;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MailCost();
            m.Cost = Cost;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ResizeInventory : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ResizeInventory; } }

        public int Size;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ResizeInventory.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Size = m.Size;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ResizeInventory();
            m.Size = Size;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ResizeStorage : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ResizeStorage; } }

        public int Size;
        public bool HasExpandedStorage;
        public DateTime ExpiryTime;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ResizeStorage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Size = m.Size;
            HasExpandedStorage = m.HasExpandedStorage;
            ExpiryTime = DateTime.FromBinary(m.ExpiryTime);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ResizeStorage();
            m.Size = Size;
            m.HasExpandedStorage = HasExpandedStorage;
            m.ExpiryTime = ExpiryTime.ToBinary();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NewIntelligentCreature : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewIntelligentCreature; }
        }

        public ClientIntelligentCreature Creature;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewIntelligentCreature.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Creature = ProtoBridge.FromProtoClientIntelligentCreature(m.Creature);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewIntelligentCreature();
            m.Creature = ProtoBridge.ToProtoClientIntelligentCreature(Creature);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UpdateIntelligentCreatureList : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UpdateIntelligentCreatureList; }
        }

        public List<ClientIntelligentCreature> CreatureList = new List<ClientIntelligentCreature>();
        public bool CreatureSummoned = false;
        public IntelligentCreatureType SummonedCreatureType = IntelligentCreatureType.None;
        public int PearlCount = 0;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UpdateIntelligentCreatureList.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CreatureList = m.CreatureList.Select(x => ProtoBridge.FromProtoClientIntelligentCreature(x)).ToList();
            CreatureSummoned = m.CreatureSummoned;
            SummonedCreatureType = ((IntelligentCreatureType)m.SummonedCreatureType);
            PearlCount = m.PearlCount;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UpdateIntelligentCreatureList();
            m.CreatureList.AddRange(CreatureList.Select(x => ProtoBridge.ToProtoClientIntelligentCreature(x)).ToList());
            m.CreatureSummoned = CreatureSummoned;
            m.SummonedCreatureType = ((int)SummonedCreatureType);
            m.PearlCount = PearlCount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class IntelligentCreatureEnableRename : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.IntelligentCreatureEnableRename; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.IntelligentCreatureEnableRename.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.IntelligentCreatureEnableRename();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class IntelligentCreaturePickup : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.IntelligentCreaturePickup; }
        }

        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.IntelligentCreaturePickup.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.IntelligentCreaturePickup();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCPearlGoods : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCPearlGoods; } }

        public List<UserItem> List = new List<UserItem>();
        public float Rate;
        public PanelType Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCPearlGoods.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            List = m.List.Select(x => ProtoBridge.FromProtoUserItem(x)).ToList();
            Rate = m.Rate;
            Type = ((PanelType)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCPearlGoods();
            m.List.AddRange(List.Select(x => ProtoBridge.ToProtoUserItem(x)).ToList());
            m.Rate = Rate;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class FriendUpdate : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.FriendUpdate; }
        }

        public List<ClientFriend> Friends = new List<ClientFriend>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.FriendUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Friends = m.Friends.Select(x => ProtoBridge.FromProtoClientFriend(x)).ToList();
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.FriendUpdate();
            m.Friends.AddRange(Friends.Select(x => ProtoBridge.ToProtoClientFriend(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GuildBuffList : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.GuildBuffList; } }

        public byte Remove = 0;
        public List<GuildBuff> ActiveBuffs = new List<GuildBuff>();
        public List<GuildBuffInfo> GuildBuffs = new List<GuildBuffInfo>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GuildBuffList.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Remove = ((byte)m.Remove);
            ActiveBuffs = m.ActiveBuffs.Select(x => ProtoBridge.FromProtoGuildBuff(x)).ToList();
            GuildBuffs = m.GuildBuffs.Select(x => ProtoBridge.FromProtoGuildBuffInfo(x)).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GuildBuffList();
            m.Remove = ((int)Remove);
            m.ActiveBuffs.AddRange(ActiveBuffs.Select(x => ProtoBridge.ToProtoGuildBuff(x)).ToList());
            m.GuildBuffs.AddRange(GuildBuffs.Select(x => ProtoBridge.ToProtoGuildBuffInfo(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LoverUpdate : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.LoverUpdate; }
        }

        public string Name;
        public DateTime Date;
        public string MapName;
        public short MarriedDays;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.LoverUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Date = DateTime.FromBinary(m.Date);
            MapName = m.MapName;
            MarriedDays = ((short)m.MarriedDays);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.LoverUpdate();
            m.Name = Name;
            m.Date = Date.ToBinary();
            m.MapName = MapName;
            m.MarriedDays = ((int)MarriedDays);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MentorUpdate : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.MentorUpdate; }
        }

        public string Name;
        public ushort Level;
        public bool Online;
        public long MenteeEXP;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.MentorUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Level = ((ushort)m.Level);
            Online = m.Online;
            MenteeEXP = m.MenteeEXP;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.MentorUpdate();
            m.Name = Name;
            m.Level = ((int)Level);
            m.Online = Online;
            m.MenteeEXP = MenteeEXP;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCRequestInput : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.NPCRequestInput; } }

        public uint NPCID;
        public string PageName;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NPCRequestInput.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            NPCID = m.NPCID;
            PageName = m.PageName;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NPCRequestInput();
            m.NPCID = NPCID;
            m.PageName = PageName;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Rankings : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.Rankings; } }
        public override bool Observable
        {
            get { return false; }
        }

        public byte RankType = 0;
        public int MyRank = 0;
        public List<RankCharacterInfo> ListingDetails = new List<RankCharacterInfo>();
        public List<long> Listings = new List<long>();
        public int Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Rankings.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            RankType = ((byte)m.RankType);
            MyRank = m.MyRank;
            ListingDetails = m.ListingDetails.Select(x => ProtoBridge.FromProtoRankCharacterInfo(x)).ToList();
            Listings = m.Listings.Select(x => x).ToList();
            Count = m.Count;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Rankings();
            m.RankType = ((int)RankType);
            m.MyRank = MyRank;
            m.ListingDetails.AddRange(ListingDetails.Select(x => ProtoBridge.ToProtoRankCharacterInfo(x)).ToList());
            m.Listings.AddRange(Listings.Select(x => x).ToList());
            m.Count = Count;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Opendoor : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.Opendoor; } }

        public bool Close = false;
        public byte DoorIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Opendoor.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Close = m.Close;
            DoorIndex = ((byte)m.DoorIndex);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Opendoor();
            m.Close = Close;
            m.DoorIndex = ((int)DoorIndex);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GetRentedItems : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.GetRentedItems; }
        }

        public List<ItemRentalInformation> RentedItems = new List<ItemRentalInformation>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.GetRentedItems.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            RentedItems = m.RentedItems.Select(x => ProtoBridge.FromProtoItemRentalInformation(x)).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.GetRentedItems();
            m.RentedItems.AddRange(RentedItems.Select(x => ProtoBridge.ToProtoItemRentalInformation(x)).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalRequest : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ItemRentalRequest; } }

        public string Name;
        public bool Renting;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemRentalRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Renting = m.Renting;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemRentalRequest();
            m.Name = Name;
            m.Renting = Renting;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalFee : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ItemRentalFee; }
        }

        public uint Amount;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemRentalFee.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemRentalFee();
            m.Amount = Amount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalPeriod : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ItemRentalPeriod; }
        }

        public uint Days;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemRentalPeriod.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Days = m.Days;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemRentalPeriod();
            m.Days = Days;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DepositRentalItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.DepositRentalItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.DepositRentalItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.DepositRentalItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RetrieveRentalItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.RetrieveRentalItem; }
        }

        public int From, To;
        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.RetrieveRentalItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Success = m.Success;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.RetrieveRentalItem();
            m.Success = Success;            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UpdateRentalItem : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UpdateRentalItem; }
        }

        public bool HasData;
        public UserItem LoanItem;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UpdateRentalItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            HasData = m.HasData;
            LoanItem = ProtoBridge.FromProtoUserItem(m.LoanItem);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UpdateRentalItem();
            m.HasData = HasData;
            m.LoanItem = ProtoBridge.ToProtoUserItem(LoanItem);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CancelItemRental : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.CancelItemRental; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.CancelItemRental.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.CancelItemRental();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalLock : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ItemRentalLock; }
        }

        public bool Success;
        public bool GoldLocked;
        public bool ItemLocked;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemRentalLock.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Success = m.Success;
            GoldLocked = m.GoldLocked;
            ItemLocked = m.ItemLocked;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemRentalLock();
            m.Success = Success;
            m.GoldLocked = GoldLocked;
            m.ItemLocked = ItemLocked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalPartnerLock : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ItemRentalPartnerLock; }
        }

        public bool GoldLocked;
        public bool ItemLocked;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ItemRentalPartnerLock.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            GoldLocked = m.GoldLocked;
            ItemLocked = m.ItemLocked;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ItemRentalPartnerLock();
            m.GoldLocked = GoldLocked;
            m.ItemLocked = ItemLocked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CanConfirmItemRental : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.CanConfirmItemRental; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.CanConfirmItemRental.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.CanConfirmItemRental();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ConfirmItemRental : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.ConfirmItemRental; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ConfirmItemRental.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ConfirmItemRental();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class NewRecipeInfo : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.NewRecipeInfo; }
        }

        public ClientRecipeInfo Info;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.NewRecipeInfo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Info = ProtoBridge.FromProtoClientRecipeInfo(m.Info);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.NewRecipeInfo();
            m.Info = ProtoBridge.ToProtoClientRecipeInfo(Info);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class CraftItem : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.CraftItem; } }

        public bool Success;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.CraftItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Success = m.Success;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.CraftItem();
            m.Success = Success;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class OpenBrowser : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.OpenBrowser; }
        }

        public string Url;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.OpenBrowser.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Url = m.Url;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.OpenBrowser();
            m.Url = Url;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class PlaySound : Packet
    {
        public int Sound;

        public override short Index
        {
            get { return (short)ServerPacketIds.PlaySound; }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.PlaySound.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Sound = m.Sound;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.PlaySound();
            m.Sound = Sound;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SetTimer : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SetTimer; } }

        public string Key;
        public byte Type;
        public int Seconds;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SetTimer.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Key = m.Key;
            Type = ((byte)m.Type);
            Seconds = m.Seconds;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SetTimer();
            m.Key = Key;
            m.Type = ((int)Type);
            m.Seconds = Seconds;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ExpireTimer : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.ExpireTimer; } }

        public string Key;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.ExpireTimer.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Key = m.Key;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.ExpireTimer();
            m.Key = Key;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UpdateNotice : Packet
    {
        public override short Index
        {
            get { return (short)ServerPacketIds.UpdateNotice; }
        }

        public Notice Notice = new Notice();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.UpdateNotice.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Notice = ProtoBridge.FromProtoNotice(m.Notice);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.UpdateNotice();
            m.Notice = ProtoBridge.ToProtoNotice(Notice);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Roll : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.Roll; } }

        public int Type;
        public string Page;
        public int Result;
        public bool AutoRoll;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.Roll.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Type = m.Type;
            Page = m.Page;
            Result = m.Result;
            AutoRoll = m.AutoRoll;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.Roll();
            m.Type = Type;
            m.Page = Page;
            m.Result = Result;
            m.AutoRoll = AutoRoll;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class SetCompass : Packet
    {
        public override short Index { get { return (short)ServerPacketIds.SetCompass; } }

        public Point Location;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Server.SetCompass.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Location = new Point(m.Location.X, m.Location.Y);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Server.SetCompass();
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

}