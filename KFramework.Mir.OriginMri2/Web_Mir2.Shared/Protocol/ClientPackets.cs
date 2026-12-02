using Google.Protobuf;

namespace ClientPackets
{
    public sealed class ClientVersion : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.ClientVersion; }
        }

        public byte[] VersionHash;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ClientVersion.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            VersionHash = m.VersionHash.ToByteArray();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ClientVersion();
            m.VersionHash = Google.Protobuf.ByteString.CopyFrom(VersionHash);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Disconnect : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.Disconnect; }
        }
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Disconnect.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Disconnect();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class KeepAlive : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.KeepAlive; }
        }
        public long Time;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.KeepAlive.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Time = m.Time;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.KeepAlive();
            m.Time = Time;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NewAccount: Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.NewAccount; }
        }

        public string AccountID = string.Empty;
        public string Password = string.Empty;
        public DateTime BirthDate;
        public string UserName = string.Empty;
        public string SecretQuestion = string.Empty;
        public string SecretAnswer = string.Empty;
        public string EMailAddress = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.NewAccount.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AccountID = m.AccountID;
            Password = m.Password;
            BirthDate = DateTime.FromBinary(m.BirthDate);
            UserName = m.UserName;
            SecretQuestion = m.SecretQuestion;
            SecretAnswer = m.SecretAnswer;
            EMailAddress = m.EMailAddress;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.NewAccount();
            m.AccountID = AccountID;
            m.Password = Password;
            m.BirthDate = BirthDate.ToBinary();
            m.UserName = UserName;
            m.SecretQuestion = SecretQuestion;
            m.SecretAnswer = SecretAnswer;
            m.EMailAddress = EMailAddress;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChangePassword: Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.ChangePassword; }
        }

        public string AccountID = string.Empty;
        public string CurrentPassword = string.Empty;
        public string NewPassword = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ChangePassword.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AccountID = m.AccountID;
            CurrentPassword = m.CurrentPassword;
            NewPassword = m.NewPassword;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ChangePassword();
            m.AccountID = AccountID;
            m.CurrentPassword = CurrentPassword;
            m.NewPassword = NewPassword;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UnlockStorage : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.UnlockStorage; }
        }

        public string Password = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.UnlockStorage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Password = m.Password;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.UnlockStorage();
            m.Password = Password;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SetStoragePassword : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.SetStoragePassword; }
        }

        public string CurrentPassword = string.Empty;
        public string NewPassword = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SetStoragePassword.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CurrentPassword = m.CurrentPassword;
            NewPassword = m.NewPassword;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SetStoragePassword();
            m.CurrentPassword = CurrentPassword;
            m.NewPassword = NewPassword;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveStoragePassword : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.RemoveStoragePassword; }
        }

        public string CurrentPassword = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RemoveStoragePassword.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CurrentPassword = m.CurrentPassword;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RemoveStoragePassword();
            m.CurrentPassword = CurrentPassword;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Login : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.Login; }
        }

        public string AccountID = string.Empty;
        public string Password = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Login.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AccountID = m.AccountID;
            Password = m.Password;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Login();
            m.AccountID = AccountID;
            m.Password = Password;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class NewCharacter : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.NewCharacter; } }

        public string Name = string.Empty;
        public MirGender Gender;
        public MirClass Class;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.NewCharacter.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Gender = ((MirGender)m.Gender);
            Class = ((MirClass)m.Class);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.NewCharacter();
            m.Name = Name;
            m.Gender = ((int)Gender);
            m.Class = ((int)Class);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DeleteCharacter : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DeleteCharacter; } }

        public int CharacterIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DeleteCharacter.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CharacterIndex = m.CharacterIndex;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DeleteCharacter();
            m.CharacterIndex = CharacterIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StartGame : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.StartGame; } }

        public int CharacterIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.StartGame.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CharacterIndex = m.CharacterIndex;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.StartGame();
            m.CharacterIndex = CharacterIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class LogOut : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.LogOut; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.LogOut.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.LogOut();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Turn : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.Turn; } }

        public MirDirection Direction;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Turn.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Direction = ((MirDirection)m.Direction);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Turn();
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Walk : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.Walk; } }

        public MirDirection Direction;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Walk.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Direction = ((MirDirection)m.Direction);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Walk();
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Run : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.Run; } }

        public MirDirection Direction;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Run.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Direction = ((MirDirection)m.Direction);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Run();
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Chat : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.Chat; } }

        public string Message = string.Empty;
        public List<ChatItem> LinkedItems = new List<ChatItem>();
        // 显式频道:取代消息文本里的路由前缀(!/!!/!~/等),服务端据此路由。
        public ChatType Type = ChatType.Nearby;
        // 私聊目标角色ID:非私聊时为 0;有值时服务端按 ID 精确投递。
        public uint PrivateChatTargetId = 0;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Chat.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Message = m.Message;
            LinkedItems = m.LinkedItems.Select(x => ProtoBridge.FromProtoChatItem(x)).ToList();
            Type = ((ChatType)m.Type);
            PrivateChatTargetId = m.PrivateChatTargetId;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Chat();
            m.Message = Message;
            m.LinkedItems.AddRange(LinkedItems.Select(x => ProtoBridge.ToProtoChatItem(x)).ToList());
            m.Type = ((int)Type);
            m.PrivateChatTargetId = PrivateChatTargetId;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GMCommand : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GMCommand; } }

        public string Message = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GMCommand.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Message = m.Message;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GMCommand();
            m.Message = Message;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    // 背包整理请求（空包）：服务器收到后排序 Info.Inventory 并发 S.MoveItem 序列同步。
    public sealed class SortInventory : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SortInventory; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SortInventory.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SortInventory();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MoveItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MoveItem; } }

        public MirGridType Grid;
        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MoveItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Grid = ((MirGridType)m.Grid);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MoveItem();
            m.Grid = ((int)Grid);            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class StoreItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.StoreItem; } }

        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.StoreItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.StoreItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DepositRefineItem : Packet
    {

        public override short Index { get { return (short)ClientPacketIds.DepositRefineItem; } }

        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DepositRefineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DepositRefineItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RetrieveRefineItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RetrieveRefineItem; } }

        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RetrieveRefineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RetrieveRefineItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RefineCancel : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RefineCancel; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RefineCancel.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RefineCancel();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RefineItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RefineItem; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RefineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RefineItem();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CheckRefine : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CheckRefine; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CheckRefine.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CheckRefine();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ReplaceWedRing : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ReplaceWedRing; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ReplaceWedRing.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ReplaceWedRing();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class DepositTradeItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DepositTradeItem; } }

        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DepositTradeItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DepositTradeItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RetrieveTradeItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RetrieveTradeItem; } }

        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RetrieveTradeItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RetrieveTradeItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TakeBackItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TakeBackItem; } }

        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TakeBackItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TakeBackItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MergeItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MergeItem; } }

        public MirGridType GridFrom, GridTo;
        public ulong IDFrom, IDTo;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MergeItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            GridTo = (MirGridType)m.GridTo;
            GridFrom = (MirGridType)m.GridFrom;
            IDFrom = m.IDFrom;
            IDTo = m.IDTo;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MergeItem();            m.GridFrom = ((int)GridFrom);
            m.IDFrom = IDFrom;
            m.IDTo = IDTo;            m.GridTo = ((int)GridTo);


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class EquipItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.EquipItem; } }

        public MirGridType Grid;
        public ulong UniqueID;
        public int To;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.EquipItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            To = m.To;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.EquipItem();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.To = To;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RemoveItem; } }

        public MirGridType Grid;
        public ulong UniqueID;
        public int To;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RemoveItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            To = m.To;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RemoveItem();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.To = To;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RemoveSlotItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RemoveSlotItem; } }

        public MirGridType Grid;
        public MirGridType GridTo;
        public ulong UniqueID;
        public int To;
        public ulong FromUniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RemoveSlotItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            GridTo = ((MirGridType)m.GridTo);
            UniqueID = m.UniqueID;
            To = m.To;
            FromUniqueID = m.FromUniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RemoveSlotItem();
            m.Grid = ((int)Grid);
            m.GridTo = ((int)GridTo);
            m.UniqueID = UniqueID;
            m.To = To;
            m.FromUniqueID = FromUniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SplitItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SplitItem; } }

        public MirGridType Grid;
        public ulong UniqueID;
        public ushort Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SplitItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SplitItem();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UseItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.UseItem; } }

        public ulong UniqueID;
        public MirGridType Grid;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.UseItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Grid = ((MirGridType)m.Grid);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.UseItem();
            m.UniqueID = UniqueID;
            m.Grid = ((int)Grid);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DropItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DropItem; } }

        public ulong UniqueID;
        public ushort Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DropItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DropItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DropGold : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DropGold; } }

        public uint Amount;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DropGold.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DropGold();
            m.Amount = Amount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class PickUp : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.PickUp; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.PickUp.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.PickUp();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Inspect : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.Inspect; }
        }

        public uint ObjectID;
        public bool Ranking = false;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Inspect.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Ranking = m.Ranking;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Inspect();
            m.ObjectID = ObjectID;
            m.Ranking = Ranking;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Observe : Packet
    {
        public override short Index
        {
            get { return (short)ClientPacketIds.Observe; }
        }

        public string Name;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Observe.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Observe();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChangeAMode : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ChangeAMode; } }

        public AttackMode Mode;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ChangeAMode.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Mode = ((AttackMode)m.Mode);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ChangeAMode();
            m.Mode = ((int)Mode);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChangePMode : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ChangePMode; } }

        public PetMode Mode;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ChangePMode.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Mode = ((PetMode)m.Mode);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ChangePMode();
            m.Mode = ((int)Mode);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ChangeTrade : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ChangeTrade; } }

        public bool AllowTrade;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ChangeTrade.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AllowTrade = m.AllowTrade;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ChangeTrade();
            m.AllowTrade = AllowTrade;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RangeAttack : Packet //ArcherTest
    {
        public override short Index { get { return (short)ClientPacketIds.RangeAttack; } }

        public MirDirection Direction;
        public Point Location;
        public uint TargetID;
        public Point TargetLocation;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RangeAttack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Direction = ((MirDirection)m.Direction);
            Location = new Point(m.Location.X, m.Location.Y);
            TargetID = m.TargetID;
            TargetLocation = new Point(m.TargetLocation.X, m.TargetLocation.Y);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RangeAttack();
            m.Direction = ((int)Direction);
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.TargetID = TargetID;
            m.TargetLocation = new Web_Mir2.Shared.Protocol.Models.Point { X = TargetLocation.X, Y = TargetLocation.Y };
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class Harvest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.Harvest; } }

        public MirDirection Direction;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Harvest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Direction = ((MirDirection)m.Direction);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Harvest();
            m.Direction = ((int)Direction);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class CallNPC : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CallNPC; } }

        public uint ObjectID;
        public string Key = string.Empty;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CallNPC.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
            Key = m.Key;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CallNPC();
            m.ObjectID = ObjectID;
            m.Key = Key;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class BuyItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.BuyItem; } }

        public ulong ItemIndex;
        public ushort Count;
        public PanelType Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.BuyItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ItemIndex = m.ItemIndex;
            Count = ((ushort)m.Count);
            Type = ((PanelType)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.BuyItem();
            m.ItemIndex = ItemIndex;
            m.Count = ((int)Count);
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SellItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SellItem; } }

        public ulong UniqueID;
        public ushort Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SellItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SellItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class CraftItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CraftItem; } }

        public ulong UniqueID;
        public ushort Count;
        public int[] Slots;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CraftItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
            Slots = m.Slots.Select(x => x).ToArray();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CraftItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            m.Slots.AddRange(Slots.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RepairItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RepairItem; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RepairItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RepairItem();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class BuyItemBack : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.BuyItemBack; } }

        public ulong UniqueID;
        public ushort Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.BuyItemBack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.BuyItemBack();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SRepairItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SRepairItem; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SRepairItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SRepairItem();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RequestMapInfo : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RequestMapInfo; } }

        public int MapIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RequestMapInfo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MapIndex = m.MapIndex;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RequestMapInfo();
            m.MapIndex = MapIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class TeleportToNPC : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TeleportToNPC; } }

        public uint ObjectID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TeleportToNPC.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ObjectID = m.ObjectID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TeleportToNPC();
            m.ObjectID = ObjectID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class TeleportToQuestTarget : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TeleportToQuestTarget; } }

        public uint MapIndex;
        public int X;
        public int Y;
        public uint MonsterIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TeleportToQuestTarget.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MapIndex = m.MapIndex;
            X = m.X;
            Y = m.Y;
            MonsterIndex = m.MonsterIndex;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TeleportToQuestTarget();
            m.MapIndex = MapIndex;
            m.X = X;
            m.Y = Y;
            m.MonsterIndex = MonsterIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SearchMap : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SearchMap; } }

        public string Text;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SearchMap.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Text = m.Text;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SearchMap();
            m.Text = Text;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MagicKey : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MagicKey; } }

        public Spell Spell;
        public byte Key, OldKey;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MagicKey.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Key = (byte)m.Key;
            OldKey = (byte)m.OldKey;
            Spell = ((Spell)m.Spell);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MagicKey();
            m.Spell = ((int)Spell);            m.OldKey = ((int)OldKey);            m.Key = ((int)Key);


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class UseSkill : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.UseSkill; } }

        public Spell Spell;
        public MirDirection Direction;
        public uint TargetID;
        public Point Location;
        public uint ObjectID;
        public bool SpellTargetLock;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.UseSkill.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Spell = ((Spell)m.Spell);
            Direction = ((MirDirection)m.Direction);
            TargetID = m.TargetID;
            Location = new Point(m.Location.X, m.Location.Y);
            ObjectID = m.ObjectID;
            SpellTargetLock = m.SpellTargetLock;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.UseSkill();
            m.Spell = ((int)Spell);
            m.Direction = ((int)Direction);
            m.TargetID = TargetID;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            m.ObjectID = ObjectID;
            m.SpellTargetLock = SpellTargetLock;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SwitchGroup : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SwitchGroup; } }

        public bool AllowGroup;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SwitchGroup.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AllowGroup = m.AllowGroup;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SwitchGroup();
            m.AllowGroup = AllowGroup;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class AddMember : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AddMember; } }

        public string Name = string.Empty;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AddMember.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AddMember();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class DelMember : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DellMember; } }

        public string Name = string.Empty;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DelMember.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DelMember();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GroupInvite : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GroupInvite; } }

        public bool AcceptInvite;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GroupInvite.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AcceptInvite = m.AcceptInvite;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GroupInvite();
            m.AcceptInvite = AcceptInvite;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MarriageRequest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarriageRequest; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarriageRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarriageRequest();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MarriageReply : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarriageReply; } }

        public bool AcceptInvite;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarriageReply.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AcceptInvite = m.AcceptInvite;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarriageReply();
            m.AcceptInvite = AcceptInvite;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ChangeMarriage : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ChangeMarriage; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ChangeMarriage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ChangeMarriage();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DivorceRequest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DivorceRequest; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DivorceRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DivorceRequest();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DivorceReply : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DivorceReply; } }

        public bool AcceptInvite;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DivorceReply.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AcceptInvite = m.AcceptInvite;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DivorceReply();
            m.AcceptInvite = AcceptInvite;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AddMentor : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AddMentor; } }

        public string Name;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AddMentor.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AddMentor();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MentorReply : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MentorReply; } }

        public bool AcceptInvite;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MentorReply.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AcceptInvite = m.AcceptInvite;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MentorReply();
            m.AcceptInvite = AcceptInvite;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AllowMentor : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AllowMentor; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AllowMentor.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AllowMentor();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CancelMentor : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CancelMentor; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CancelMentor.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CancelMentor();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class TradeReply : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TradeReply; } }

        public bool AcceptInvite;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TradeReply.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AcceptInvite = m.AcceptInvite;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TradeReply();
            m.AcceptInvite = AcceptInvite;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeRequest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TradeRequest; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TradeRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TradeRequest();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class TradeGold : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TradeGold; } }

        public uint Amount;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TradeGold.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TradeGold();
            m.Amount = Amount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeConfirm : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TradeConfirm; } }

        public bool Locked;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TradeConfirm.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Locked = m.Locked;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TradeConfirm();
            m.Locked = Locked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TradeCancel : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TradeCancel; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TradeCancel.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TradeCancel();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class TownRevive : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TownRevive; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TownRevive.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TownRevive();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class SpellToggle : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SpellToggle; } }
        public Spell Spell;
        public SpellToggleState canUse = SpellToggleState.None;
        public bool CanUse
        {
            get { return Convert.ToBoolean(canUse); }
            set
            {
                canUse = (SpellToggleState)Convert.ToSByte(value);
            }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SpellToggle.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Spell = ((Spell)m.Spell);
            canUse = ((SpellToggleState)m.CanUse);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SpellToggle();
            m.Spell = ((int)Spell);
            m.CanUse = ((int)canUse);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class ConsignItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ConsignItem; } }

        public ulong UniqueID;
        public uint Price;
        public MarketPanelType Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ConsignItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Price = m.Price;
            Type = ((MarketPanelType)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ConsignItem();
            m.UniqueID = UniqueID;
            m.Price = Price;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GuildTerritoryPage : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GuildTerritoryPage; } }
        public int Page;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GuildTerritoryPage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Page = m.Page;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GuildTerritoryPage();
            m.Page = Page;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class PurchaseGuildTerritory : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.PurchaseGuildTerritory; } }
        public string Owner;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.PurchaseGuildTerritory.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Owner = m.Owner;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.PurchaseGuildTerritory();
            m.Owner = Owner;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketSearch : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarketSearch; } }

        public string Match = string.Empty;
        public ItemType Type = 0;
        public bool Usermode = false;
        public short MinShape = 0, MaxShape = 5000;
        public MarketPanelType MarketType = MarketPanelType.Market;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarketSearch.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Match = m.Match;
            Type = ((ItemType)m.Type);
            Usermode = m.Usermode;
            MinShape = ((short)m.MinShape);
            MarketType = ((MarketPanelType)m.MarketType);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarketSearch();
            m.Match = Match;
            m.Type = ((int)Type);
            m.Usermode = Usermode;
            m.MinShape = ((int)MinShape);
            m.MarketType = ((int)MarketType);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketRefresh : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarketRefresh; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarketRefresh.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarketRefresh();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketPage : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarketPage; } }
        public int Page;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarketPage.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Page = m.Page;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarketPage();
            m.Page = Page;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketBuy : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarketBuy; } }

        public ulong AuctionID;
        public uint BidPrice;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarketBuy.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AuctionID = m.AuctionID;
            BidPrice = m.BidPrice;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarketBuy();
            m.AuctionID = AuctionID;
            m.BidPrice = BidPrice;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketSellNow : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarketSellNow; } }

        public ulong AuctionID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarketSellNow.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AuctionID = m.AuctionID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarketSellNow();
            m.AuctionID = AuctionID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class MarketGetBack : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MarketGetBack; } }

        public MarketCollectionMode Mode;
        public ulong AuctionID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MarketGetBack.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Mode = ((MarketCollectionMode)m.Mode);
            AuctionID = m.AuctionID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MarketGetBack();
            m.Mode = ((int)Mode);
            m.AuctionID = AuctionID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RequestUserName : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RequestUserName; } }

        public uint UserID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RequestUserName.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UserID = m.UserID;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RequestUserName();
            m.UserID = UserID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RequestChatItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RequestChatItem; } }

        public ulong ChatItemID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RequestChatItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ChatItemID = m.ChatItemID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RequestChatItem();
            m.ChatItemID = ChatItemID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class EditGuildMember : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.EditGuildMember; } }

        public byte ChangeType = 0;
        public byte RankIndex = 0;
        public string Name = "";
        public string RankName = "";

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.EditGuildMember.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            ChangeType = ((byte)m.ChangeType);
            RankIndex = ((byte)m.RankIndex);
            Name = m.Name;
            RankName = m.RankName;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.EditGuildMember();
            m.ChangeType = ((int)ChangeType);
            m.RankIndex = ((int)RankIndex);
            m.Name = Name;
            m.RankName = RankName;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class EditGuildNotice : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.EditGuildNotice; } }

        public List<string> notice = new List<string>();

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.EditGuildNotice.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            notice = m.Notice.Select(x => x).ToList();
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.EditGuildNotice();
            m.Notice.AddRange(notice.Select(x => x).ToList());
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildInvite : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GuildInvite; } }

        public bool AcceptInvite;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GuildInvite.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AcceptInvite = m.AcceptInvite;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GuildInvite();
            m.AcceptInvite = AcceptInvite;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class RequestGuildInfo : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RequestGuildInfo; } }

        public byte Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RequestGuildInfo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Type = ((byte)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RequestGuildInfo();
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildNameReturn : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GuildNameReturn; } }

        public string Name;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GuildNameReturn.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GuildNameReturn();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildWarReturn : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GuildWarReturn; } }

        public string Name;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GuildWarReturn.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GuildWarReturn();
            m.Name = Name;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildStorageGoldChange: Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GuildStorageGoldChange; } }

        public byte Type = 0;
        public uint Amount = 0;      
        
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GuildStorageGoldChange.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Type = ((byte)m.Type);
            Amount = m.Amount;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GuildStorageGoldChange();
            m.Type = ((int)Type);
            m.Amount = Amount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GuildStorageItemChange: Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GuildStorageItemChange; } }

        public byte Type = 0;
        public int From, To;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GuildStorageItemChange.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
            Type = ((byte)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GuildStorageItemChange();
            m.Type = ((int)Type);            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class EquipSlotItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.EquipSlotItem; } }

        public MirGridType Grid;
        public ulong UniqueID;
        public int To;
        public MirGridType GridTo;
        public ulong ToUniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.EquipSlotItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Grid = ((MirGridType)m.Grid);
            UniqueID = m.UniqueID;
            To = m.To;
            GridTo = ((MirGridType)m.GridTo);
            ToUniqueID = m.ToUniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.EquipSlotItem();
            m.Grid = ((int)Grid);
            m.UniqueID = UniqueID;
            m.To = To;
            m.GridTo = ((int)GridTo);
            m.ToUniqueID = ToUniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class FishingCast : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.FishingCast; } }

        public bool CastOut;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.FishingCast.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CastOut = m.CastOut;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.FishingCast();
            m.CastOut = CastOut;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class FishingChangeAutocast : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.FishingChangeAutocast; } }

        public bool AutoCast;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.FishingChangeAutocast.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            AutoCast = m.AutoCast;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.FishingChangeAutocast();
            m.AutoCast = AutoCast;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AcceptQuest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AcceptQuest; } }

        public uint NPCIndex;
        public int QuestIndex;
        public bool Navigate;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AcceptQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            NPCIndex = m.NPCIndex;
            QuestIndex = m.QuestIndex;
            Navigate = m.Navigate;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AcceptQuest();
            m.NPCIndex = NPCIndex;
            m.QuestIndex = QuestIndex;
            m.Navigate = Navigate;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    /// <summary>客户端勾选/取消任务跟踪栏条目。跟踪状态由服务器持久化到角色存档。</summary>
    public sealed class TrackQuest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.TrackQuest; } }

        public int QuestIndex;
        public bool Track;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.TrackQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            QuestIndex = m.QuestIndex;
            Track = m.Track;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.TrackQuest();
            m.QuestIndex = QuestIndex;
            m.Track = Track;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    /// <summary>合并后的任务操作包：Offered/Accept/Finish 全走这一条。
    /// 跟踪由服务器自动记录，点击任务目标传送走独立的 C.TeleportToQuestTarget。</summary>
    public sealed class QuestCmd : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.QuestCmd; } }

        /// <summary>操作类型，取值见 QuestCmdType：
        /// 0=Offered 待接任务（点击「寻找 NPC」，寻路接取）；
        /// 1=Accept 接取任务（NPC 面板）；2=Finish 完成任务/领取奖励。</summary>
        public byte Action;
        public int QuestIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.QuestCmd.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Action = ((byte)m.Action);
            QuestIndex = m.QuestIndex;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.QuestCmd();
            m.Action = ((int)Action);
            m.QuestIndex = QuestIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class FinishQuest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.FinishQuest; } }

        public int QuestIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.FinishQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            QuestIndex = m.QuestIndex;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.FinishQuest();
            m.QuestIndex = QuestIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ShareQuest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ShareQuest; } }

        public int QuestIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ShareQuest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            QuestIndex = m.QuestIndex;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ShareQuest();
            m.QuestIndex = QuestIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AcceptReincarnation : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AcceptReincarnation; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AcceptReincarnation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AcceptReincarnation();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CancelReincarnation : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CancelReincarnation; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CancelReincarnation.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CancelReincarnation();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CombineItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CombineItem; } }

        public MirGridType Grid;
        public ulong IDFrom, IDTo;
        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CombineItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            IDFrom = m.IDFrom;
            IDTo = m.IDTo;
            Grid = ((MirGridType)m.Grid);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CombineItem();
            m.Grid = ((int)Grid);            m.IDFrom = IDFrom;
            m.IDTo = IDTo;

            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AwakeningNeedMaterials : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AwakeningNeedMaterials; } }

        public ulong UniqueID;
        public AwakeType Type;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AwakeningNeedMaterials.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Type = ((AwakeType)m.Type);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AwakeningNeedMaterials();
            m.UniqueID = UniqueID;
            m.Type = ((int)Type);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AwakeningLockedItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AwakeningLockedItem; } }

        public ulong UniqueID;
        public bool Locked;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AwakeningLockedItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Locked = m.Locked;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AwakeningLockedItem();
            m.UniqueID = UniqueID;
            m.Locked = Locked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Awakening : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.Awakening; } }

        public ulong UniqueID;
        public AwakeType Type;
        public uint PositionIdx;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Awakening.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Type = ((AwakeType)m.Type);
            PositionIdx = m.PositionIdx;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Awakening();
            m.UniqueID = UniqueID;
            m.Type = ((int)Type);
            m.PositionIdx = PositionIdx;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DisassembleItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DisassembleItem; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DisassembleItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DisassembleItem();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DowngradeAwakening : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DowngradeAwakening; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DowngradeAwakening.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DowngradeAwakening();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ResetAddedItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ResetAddedItem; } }

        public ulong UniqueID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ResetAddedItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ResetAddedItem();
            m.UniqueID = UniqueID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class SendMail : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.SendMail; } }

        public string Name;
        public string Message;
        public uint Gold;
        public ulong[] ItemsIdx = new ulong[5];
        public bool Stamped;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.SendMail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Message = m.Message;
            Gold = m.Gold;
            ItemsIdx = m.ItemsIdx.Select(x => x).ToArray();
            Stamped = m.Stamped;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.SendMail();
            m.Name = Name;
            m.Message = Message;
            m.Gold = Gold;
            m.ItemsIdx.AddRange(ItemsIdx.Select(x => x).ToList());
            m.Stamped = Stamped;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ReadMail : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ReadMail; } }

        public ulong MailID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ReadMail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MailID = m.MailID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ReadMail();
            m.MailID = MailID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CollectParcel : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CollectParcel; } }

        public ulong MailID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CollectParcel.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MailID = m.MailID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CollectParcel();
            m.MailID = MailID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DeleteMail : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DeleteMail; } }

        public ulong MailID;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DeleteMail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MailID = m.MailID;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DeleteMail();
            m.MailID = MailID;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class LockMail : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.LockMail; } }

        public ulong MailID;
        public bool Lock;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.LockMail.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MailID = m.MailID;
            Lock = m.Lock;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.LockMail();
            m.MailID = MailID;
            m.Lock = Lock;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MailLockedItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MailLockedItem; } }

        public ulong UniqueID;
        public bool Locked;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MailLockedItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Locked = m.Locked;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MailLockedItem();
            m.UniqueID = UniqueID;
            m.Locked = Locked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class MailCost : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.MailCost; } }

        public uint Gold;
        public ulong[] ItemsIdx = new ulong[5];
        public bool Stamped;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.MailCost.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Gold = m.Gold;
            ItemsIdx = m.ItemsIdx.Select(x => x).ToArray();
            Stamped = m.Stamped;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.MailCost();
            m.Gold = Gold;
            m.ItemsIdx.AddRange(ItemsIdx.Select(x => x).ToList());
            m.Stamped = Stamped;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RequestIntelligentCreatureUpdates : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RequestIntelligentCreatureUpdates; } }

        public bool Update = false;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RequestIntelligentCreatureUpdates.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Update = m.Update;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RequestIntelligentCreatureUpdates();
            m.Update = Update;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class UpdateIntelligentCreature : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.UpdateIntelligentCreature; } }


        public ClientIntelligentCreature Creature;
        public bool SummonMe = false;
        public bool UnSummonMe = false;
        public bool ReleaseMe = false;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.UpdateIntelligentCreature.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Creature = ProtoBridge.FromProtoClientIntelligentCreature(m.Creature);
            SummonMe = m.SummonMe;
            UnSummonMe = m.UnSummonMe;
            ReleaseMe = m.ReleaseMe;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.UpdateIntelligentCreature();
            m.Creature = ProtoBridge.ToProtoClientIntelligentCreature(Creature);
            m.SummonMe = SummonMe;
            m.UnSummonMe = UnSummonMe;
            m.ReleaseMe = ReleaseMe;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class IntelligentCreaturePickup : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.IntelligentCreaturePickup; } }

        public bool MouseMode = false;
        public Point Location = new Point(0,0);

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.IntelligentCreaturePickup.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            MouseMode = m.MouseMode;
            Location = new Point(m.Location.X, m.Location.Y);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.IntelligentCreaturePickup();
            m.MouseMode = MouseMode;
            m.Location = new Web_Mir2.Shared.Protocol.Models.Point { X = Location.X, Y = Location.Y };
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class AddFriend : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AddFriend; } }

        public string Name;
        public bool Blocked;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AddFriend.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Name = m.Name;
            Blocked = m.Blocked;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AddFriend();
            m.Name = Name;
            m.Blocked = Blocked;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RemoveFriend : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RemoveFriend; } }

        public int CharacterIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RemoveFriend.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CharacterIndex = m.CharacterIndex;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RemoveFriend();
            m.CharacterIndex = CharacterIndex;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RefreshFriends : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RefreshFriends; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RefreshFriends.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RefreshFriends();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }


    public sealed class AddMemo : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.AddMemo; } }

        public int CharacterIndex;
        public string Memo;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.AddMemo.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            CharacterIndex = m.CharacterIndex;
            Memo = m.Memo;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.AddMemo();
            m.CharacterIndex = CharacterIndex;
            m.Memo = Memo;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GuildBuffUpdate : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GuildBuffUpdate; } }

        public byte Action = 0; //0 = request list, 1 = request a buff to be enabled, 2 = request a buff to be activated
        public int Id;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GuildBuffUpdate.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Action = ((byte)m.Action);
            Id = m.Id;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GuildBuffUpdate();
            m.Action = ((int)Action);
            m.Id = Id;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class GameshopBuy : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GameshopBuy; } }

        public int GIndex;
        public byte Quantity;
        public int PType;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GameshopBuy.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            GIndex = m.GIndex;
            Quantity = ((byte)m.Quantity);
            PType = m.PType;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GameshopBuy();
            m.GIndex = GIndex;
            m.Quantity = ((int)Quantity);
            m.PType = PType;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class NPCConfirmInput : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.NPCConfirmInput; } }

        public uint NPCID;
        public string PageName;
        public string Value;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.NPCConfirmInput.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            NPCID = m.NPCID;
            PageName = m.PageName;
            Value = m.Value;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.NPCConfirmInput();
            m.NPCID = NPCID;
            m.PageName = PageName;
            m.Value = Value;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ReportIssue : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ReportIssue; } }

        public byte[] Image;
        public int ImageSize;
        public int ImageChunk;

        public string Message;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ReportIssue.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Image = m.Image.ToByteArray();
            ImageSize = m.ImageSize;
            ImageChunk = m.ImageChunk;
            Message = m.Message;
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ReportIssue();
            m.Image = Google.Protobuf.ByteString.CopyFrom(Image);
            m.ImageSize = ImageSize;
            m.ImageChunk = ImageChunk;
            m.Message = Message;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
    public sealed class GetRanking : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.GetRanking; } }
        public byte RankType;
        public int RankIndex;
        public bool OnlineOnly;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GetRanking.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            RankType = ((byte)m.RankType);
            RankIndex = m.RankIndex;
            OnlineOnly = m.OnlineOnly;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GetRanking();
            m.RankType = ((int)RankType);
            m.RankIndex = RankIndex;
            m.OnlineOnly = OnlineOnly;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class Opendoor : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.Opendoor; } }
        public byte DoorIndex;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.Opendoor.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            DoorIndex = ((byte)m.DoorIndex);
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.Opendoor();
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
            get
            {
                return (short)ClientPacketIds.GetRentedItems;
            }
        }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.GetRentedItems.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.GetRentedItems();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalRequest : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ItemRentalRequest; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ItemRentalRequest.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ItemRentalRequest();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalFee : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ItemRentalFee; } }

        public uint Amount;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ItemRentalFee.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Amount = m.Amount;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ItemRentalFee();
            m.Amount = Amount;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalPeriod : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ItemRentalPeriod; } }

        public uint Days;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ItemRentalPeriod.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            Days = m.Days;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ItemRentalPeriod();
            m.Days = Days;
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DepositRentalItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DepositRentalItem; } }

        public int From, To;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DepositRentalItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DepositRentalItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class RetrieveRentalItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.RetrieveRentalItem; } }

        public int From, To;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.RetrieveRentalItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            To = m.To;
            From = m.From;
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.RetrieveRentalItem();            m.From = From;            m.To = To;


            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class CancelItemRental : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.CancelItemRental; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.CancelItemRental.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.CancelItemRental();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalLockFee : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ItemRentalLockFee; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ItemRentalLockFee.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ItemRentalLockFee();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ItemRentalLockItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ItemRentalLockItem; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ItemRentalLockItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ItemRentalLockItem();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class ConfirmItemRental : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.ConfirmItemRental; } }

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.ConfirmItemRental.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
        }

        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.ConfirmItemRental();
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }

    public sealed class DeleteItem : Packet
    {
        public override short Index { get { return (short)ClientPacketIds.DeleteItem; } }

        public ulong UniqueID;
        public ushort Count;

        protected override void ReadPacket(BinaryReader reader)
        {
            var m = Web_Mir2.Shared.Protocol.Client.DeleteItem.Parser.ParseFrom(reader.ReadBytes(reader.ReadInt32()));
            UniqueID = m.UniqueID;
            Count = ((ushort)m.Count);
        }
        protected override void WritePacket(BinaryWriter writer)
        {
            var m = new Web_Mir2.Shared.Protocol.Client.DeleteItem();
            m.UniqueID = UniqueID;
            m.Count = ((int)Count);
            var bytes = m.ToByteArray();
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
}
