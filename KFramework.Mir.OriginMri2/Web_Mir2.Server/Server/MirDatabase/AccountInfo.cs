using Server.MirNetwork;
using Server.MirEnvir;
using Server.Utils;
namespace Server.MirDatabase
{
    public class AccountInfo
    {       
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }
        protected static MessageQueue MessageQueue => MessageQueue.Instance;

        public int Index;

        public string AccountID = string.Empty;

        private string password = string.Empty;
        public string Password
        {
            get { return password; }
            set
            {                
                Salt = Crypto.GenerateSalt();
                password = Crypto.HashPassword(value, Salt);
                
            }
        }

        public byte[] Salt = new byte[24];

        private string storagePassword = string.Empty;
        public string StoragePassword
        {
            get { return storagePassword; }
            set
            {
                StorageSalt = Crypto.GenerateSalt();
                storagePassword = Crypto.HashPassword(value, StorageSalt);
            }
        }

        public byte[] StorageSalt = new byte[24];
        public bool HasStoragePassword => !string.IsNullOrEmpty(storagePassword);
        public DateTime StoragePasswordLastSet = DateTime.MinValue;

        public string UserName = string.Empty;
        public DateTime BirthDate;
        public string SecretQuestion = string.Empty;
        public string SecretAnswer = string.Empty;
        public string EMailAddress = string.Empty;

        public string CreationIP = string.Empty;
        public DateTime CreationDate;

        public bool Banned;
        public bool RequirePasswordChange;
        public string BanReason = string.Empty;
        public DateTime ExpiryDate;
        public int WrongPasswordCount;

        public string LastIP = string.Empty;
        public DateTime LastDate;

        public List<CharacterInfo> Characters = new List<CharacterInfo>();

        public UserItem[] Storage = new UserItem[80];
        public bool HasExpandedStorage;
        public DateTime ExpandedStorageExpiryDate;
        // 货币已改为角色级（CharacterInfo.Gold/Credit/LegendCoin），账号不再持有货币。

        public MirConnection Connection;
        
        public LinkedList<AuctionInfo> Auctions = new LinkedList<AuctionInfo>();
        public bool AdminAccount;

        public AccountInfo()
        {

        }

        public AccountInfo(global::Web_Mir2.Shared.Protocol.cs_NewAccount p)
        {
            AccountID = p.AccountID;

            Password = p.Password;
            UserName = p.UserName;
            SecretQuestion = p.SecretQuestion;
            SecretAnswer = p.SecretAnswer;
            EMailAddress = p.EMailAddress;

            BirthDate = System.DateTime.FromBinary(p.BirthDate);
            CreationDate = Envir.Now;
        }
        public AccountInfo(BinaryReader reader)
        {
            Index = reader.ReadInt32();

            AccountID = reader.ReadString();
            if (Envir.LoadVersion < 94)
                Password = reader.ReadString();
            else
                password = reader.ReadString();

            if (Envir.LoadVersion > 93)
                Salt = reader.ReadBytes(reader.ReadInt32());

            if (Envir.LoadVersion > 97)
                RequirePasswordChange = reader.ReadBoolean();

            if (Envir.LoadVersion >= 117)
            {
                storagePassword = reader.ReadString();
                StorageSalt = reader.ReadBytes(reader.ReadInt32());
                StoragePasswordLastSet = DateTime.FromBinary(reader.ReadInt64());
            }

            UserName = reader.ReadString();
            BirthDate = DateTime.FromBinary(reader.ReadInt64());
            SecretQuestion = reader.ReadString();
            SecretAnswer = reader.ReadString();
            EMailAddress = reader.ReadString();

            CreationIP = reader.ReadString();
            CreationDate = DateTime.FromBinary(reader.ReadInt64());

            Banned = reader.ReadBoolean();
            BanReason = reader.ReadString();
            ExpiryDate = DateTime.FromBinary(reader.ReadInt64());

            LastIP = reader.ReadString();
            LastDate = DateTime.FromBinary(reader.ReadInt64());

            int count = reader.ReadInt32();

            for (int i = 0; i < count; i++)
            {
                var info = new CharacterInfo(reader, Envir.LoadVersion, Envir.LoadCustomVersion) { AccountInfo = this };

                if (info.Deleted && info.DeleteDate.AddMonths(Settings.ArchiveDeletedCharacterAfterMonths) <= Envir.Now)
                {
                    MessageQueue.Enqueue(string.Format("Player {0} has been archived due to {1} month deletion.", info.Name, Settings.ArchiveDeletedCharacterAfterMonths));
                    Envir.SaveArchivedCharacter(info);
                    continue;
                }

                if (info.LastLoginDate == DateTime.MinValue && info.CreationDate.AddMonths(Settings.ArchiveInactiveCharacterAfterMonths) <= Envir.Now)
                {
                    MessageQueue.Enqueue(string.Format("Player {0} has been archived due to no login after {1} months.", info.Name, Settings.ArchiveInactiveCharacterAfterMonths));
                    Envir.SaveArchivedCharacter(info);
                    continue;
                }
                
                if (info.LastLoginDate > DateTime.MinValue && info.LastLoginDate.AddMonths(Settings.ArchiveInactiveCharacterAfterMonths) <= Envir.Now)
                {
                    MessageQueue.Enqueue(string.Format("Player {0} has been archived due to {1} months inactivity.", info.Name, Settings.ArchiveInactiveCharacterAfterMonths));
                    Envir.SaveArchivedCharacter(info);
                    continue;
                }

                Characters.Add(info);
            }

            if (Envir.LoadVersion > 75)
            {
                HasExpandedStorage = reader.ReadBoolean();
                ExpandedStorageExpiryDate = DateTime.FromBinary(reader.ReadInt64());
            }
            
            count = reader.ReadInt32();

            Array.Resize(ref Storage, count);

            for (int i = 0; i < count; i++)
            {
                if (!reader.ReadBoolean()) continue;
                UserItem item = new UserItem(reader, Envir.LoadVersion, Envir.LoadCustomVersion);
                if (Envir.BindItem(item) && i < Storage.Length)
                    Storage[i] = item;
            }

            if (Envir.LoadVersion >= 10) AdminAccount = reader.ReadBoolean();
            if (!AdminAccount)
            {
                for (int i = 0; i < Characters.Count; i++)
                {
                    if (Characters[i] == null) continue;
                    if (Characters[i].Deleted) continue;
                    if ((Envir.Now - Characters[i].LastLogoutDate).TotalDays > 13) continue;
                    Envir.CheckRankUpdate(Characters[i]);
                }
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(AccountID);
            writer.Write(Password);
            writer.Write(Salt.Length);
            writer.Write(Salt);
            writer.Write(RequirePasswordChange);

            writer.Write(storagePassword);
            writer.Write(StorageSalt.Length);
            writer.Write(StorageSalt);
            writer.Write(StoragePasswordLastSet.ToBinary());

            writer.Write(UserName);
            writer.Write(BirthDate.ToBinary());
            writer.Write(SecretQuestion);
            writer.Write(SecretAnswer);
            writer.Write(EMailAddress);

            writer.Write(CreationIP);
            writer.Write(CreationDate.ToBinary());

            writer.Write(Banned);
            writer.Write(BanReason);
            writer.Write(ExpiryDate.ToBinary());

            writer.Write(LastIP);
            writer.Write(LastDate.ToBinary());

            writer.Write(Characters.Count);
            for (int i = 0; i < Characters.Count; i++)
            {
                Characters[i].Save(writer);
            }

            writer.Write(HasExpandedStorage);
            writer.Write(ExpandedStorageExpiryDate.ToBinary());
            writer.Write(Storage.Length);
            for (int i = 0; i < Storage.Length; i++)
            {
                writer.Write(Storage[i] != null);
                if (Storage[i] == null) continue;

                Storage[i].Save(writer);
            }
            writer.Write(AdminAccount);
        }

        public void FillSelectInfo(Google.Protobuf.Collections.RepeatedField<global::Web_Mir2.Shared.Protocol.PSelectInfo> dest)
        {
            for (int i = 0; i < Characters.Count; i++)
            {
                if (Characters[i].Deleted)
                {
                    continue;
                }

                dest.Add(Characters[i].ToSelectInfo());
                if (dest.Count >= Globals.MaxCharacterCount)
                {
                    break;
                }
            }
        }

        public global::Web_Mir2.Shared.Protocol.sc_LoginSuccess CreateLoginSuccessPacket()
        {
            global::Web_Mir2.Shared.Protocol.sc_LoginSuccess packet = new global::Web_Mir2.Shared.Protocol.sc_LoginSuccess();
            packet.Characters.Clear();
            FillSelectInfo(packet.Characters);
            return packet;
        }

        public global::Web_Mir2.Shared.Protocol.sc_LogOutSuccess CreateLogOutSuccessPacket()
        {
            global::Web_Mir2.Shared.Protocol.sc_LogOutSuccess packet = new global::Web_Mir2.Shared.Protocol.sc_LogOutSuccess();
            packet.Characters.Clear();
            FillSelectInfo(packet.Characters);
            return packet;
        }

        public int ExpandStorage()
        {
            if (!HasExpandedStorage)
            {
                if (Storage.Length == Globals.StorageGridSize)
                    Array.Resize(ref Storage, Storage.Length + Globals.StorageGridSize);
            }

            return Storage.Length;
        }

        public bool IsValidStorageIndex(int index)
        {
            if (index >= Globals.StorageGridSize)
            {
                var level = index / Globals.StorageGridSize;
                if (level > (HasExpandedStorage ? 1 : 0))
                    return false;
            }
            return true;
        }

        public bool ValidateStoragePassword(string rawPassword)
        {
            if (string.IsNullOrEmpty(storagePassword)) return false;

            var hashed = Crypto.HashPassword(rawPassword, StorageSalt);
            return string.CompareOrdinal(storagePassword, hashed) == 0;
        }

        public void ClearStoragePassword()
        {
            storagePassword = string.Empty;
            StoragePasswordLastSet = DateTime.MinValue;
        }
    }
}
