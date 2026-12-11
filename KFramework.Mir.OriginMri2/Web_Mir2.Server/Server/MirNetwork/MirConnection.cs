using System.Collections.Concurrent;
using System.Net.Sockets;
using System.IO;
using Web_Mir2.Shared;
using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirObjects;
using System.Text.RegularExpressions;
using Server.Utils;
using Server.MirDatabase;

namespace Server.MirNetwork
{
    public enum GameStage { None, Login, Select, Game, Observer, Disconnected }

    public class MirConnection
    {
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        protected static MessageQueue MessageQueue
        {
            get { return MessageQueue.Instance; }
        }

        public readonly int SessionID;
        public readonly string IPAddress;

        public GameStage Stage;

        private Stream _stream;
        private ConcurrentQueue<Packet> _receiveList;
        private ConcurrentQueue<Packet> _sendList; 
        private Queue<Packet> _retryList;

        private bool _disconnecting;
        public bool Connected;
        public bool Disconnecting
        {
            get { return _disconnecting; }
            set
            {
                if (_disconnecting == value) return;
                _disconnecting = value;
                TimeOutTime = Envir.Time + 500;
            }
        }
        public readonly long TimeConnected;
        public long TimeDisconnected, TimeOutTime;

        // 单条 WebSocket 消息超 64KB 的诊断日志节流（Envir.Time，毫秒），避免进游戏时连续几帧刷屏。
        private long _lastLargeSendLogTime;

        NetBufferCache _receiveBuffer = new NetBufferCache(8 * 1024);
        // 每个连接独立发送缓冲：把本帧 _sendList 的所有包 WriteFrom 进去，一次 BeginWrite 发出。
        // 上限 4MB 必须是 2 的幂；NetBufferCache 按需 Realloc，不会一次性占用这么大内存。
        private const int NetBufferMaxSize = 1024 * 1024 * 4;
        readonly NetBufferCache _sendBuffer = new NetBufferCache(1024, NetBufferMaxSize);
        byte[] _rawBytes = new byte[8 * 1024];

        public AccountInfo Account;
        public PlayerObject Player;

        public List<MirConnection> Observers = new List<MirConnection>();
        public MirConnection Observing;

        public List<ItemInfoRunItem> SentItemInfo = new List<ItemInfoRunItem>();
        public List<MonsterInfoRunItem> SentMonsterInfo = new List<MonsterInfoRunItem>();
        public List<NPCInfoRunItem> SentNPCInfo = new List<NPCInfoRunItem>();
        public List<QuestInfoRunItem> SentQuestInfo = new List<QuestInfoRunItem>();
        public List<RecipeInfo> SentRecipeInfo = new List<RecipeInfo>();
        public List<UserItem> SentChatItem = new List<UserItem>(); //TODO - Add Expiry time
        public List<MapInfoRunItem> SentMapInfo = new List<MapInfoRunItem>();
        public bool WorldMapSetupSent;
        public bool StorageSent;
        public Dictionary<long, DateTime> SentRankings = new Dictionary<long, DateTime>();

        private DateTime _dataCounterReset;
        private int _dataCounter;
        private FixedSizedQueue<Packet> _lastPackets;

        public MirConnection(int sessionID, Stream stream, string ipAddress)
        {
            SessionID = sessionID;
            IPAddress = ipAddress;

            Envir.UpdateIPBlock(IPAddress, TimeSpan.FromSeconds(Settings.IPBlockSeconds));

            MessageQueue.Enqueue(string.Format("{0}, Connected.", IPAddress));

            _stream = stream;

            TimeConnected = Envir.Time;
            TimeOutTime = TimeConnected + Settings.TimeOut;

            _lastPackets = new FixedSizedQueue<Packet>(10);

            _receiveList = new ConcurrentQueue<Packet>();
            _sendList = new ConcurrentQueue<Packet>();
            _sendList.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_Connected());
            _retryList = new Queue<Packet>();

            Connected = true;
            BeginReceive();
        }

        public void AddObserver(MirConnection c)
        {
            Observers.Add(c);

            if (c.Observing != null)
                c.Observing.Observers.Remove(c);
            c.Observing = this;

            c.Stage = GameStage.Observer;
        }

        private void BeginReceive()
        {
            if (!Connected) return;

            try
            {
                _stream.BeginRead(_rawBytes, 0, _rawBytes.Length, ReceiveData, _rawBytes);
            }
            catch
            {
                Disconnecting = true;
            }
        }

        private void ReceiveData(IAsyncResult result)
        {
            if (!Connected) return;

            int dataRead;

            try
            {
                dataRead = _stream.EndRead(result);
            }
            catch
            {
                Disconnecting = true;
                return;
            }

            if (dataRead == 0)
            {
                Disconnecting = true;
                return;
            }

            if (_dataCounterReset < Envir.Now)
            {
                _dataCounterReset = Envir.Now.AddSeconds(5);
                _dataCounter = 0;
            }

            _dataCounter++;

            try
            {
                byte[] rawBytes = result.AsyncState as byte[];

                _receiveBuffer.WriteFrom(rawBytes.AsSpan(0, dataRead));

                Packet p;

                while ((p = Packet.ReceivePacket(_receiveBuffer)) != null)
                    _receiveList.Enqueue(p);
            }
            catch
            {
                Envir.UpdateIPBlock(IPAddress, TimeSpan.FromHours(24));

                MessageQueue.Enqueue(string.Format("{0} Disconnected, Invalid packet.", IPAddress));

                Disconnecting = true;
                return;
            }

            if (_dataCounter > Settings.MaxPacket)
            {
                Envir.UpdateIPBlock(IPAddress, TimeSpan.FromHours(24));

                List<string> packetList = new List<string>();

                while (_lastPackets.Count > 0)
                {
                    _lastPackets.TryDequeue(out Packet pkt);

                    Enum.TryParse<ClientPacketIds>((pkt?.Index ?? 0).ToString(), out ClientPacketIds cPacket);

                    packetList.Add(cPacket.ToString());
                }

                MessageQueue.Enqueue(string.Format("{0} Disconnected, Large amount of Packets. LastPackets: {1}", IPAddress, String.Join(",", packetList.Distinct())));

                Disconnecting = true;
                return;
            }

            BeginReceive();
        }
        private void BeginSend(ReadOnlySpan<byte> data)
        {
            if (!Connected || data.Length == 0) return;

            // Stream.BeginWrite 只接受 byte[]，这里做整批唯一一次拷贝；
            // 调用方已用 NetBufferCache 累积，不再每包 ToArray。
            byte[] bytes = data.ToArray();

            try
            {
                _stream.BeginWrite(bytes, 0, bytes.Length, SendData, Disconnecting);
            }
            catch
            {
                Disconnecting = true;
            }
        }
        private void SendData(IAsyncResult result)
        {
            try
            {
                _stream.EndWrite(result);
            }
            catch
            { }
        }
        
        public void Enqueue(Packet p)
        {
            if (p == null) return;
            if (_sendList != null && p != null)
                _sendList.Enqueue(p);

            if (!p.Observable) return;
            foreach (MirConnection c in Observers)
                c.Enqueue(p);
        }

        public void Process()
        {
            if (_stream == null)
            {
                Disconnect(20);
                return;
            }

            while (!_receiveList.IsEmpty && !Disconnecting)
            {
                Packet p;
                if (!_receiveList.TryDequeue(out p)) continue;

                _lastPackets.Enqueue(p);

                TimeOutTime = Envir.Time + Settings.TimeOut;
                try
                {
                    ProcessPacket(p);
                }
                catch (Exception ex)
                {
                    MessageQueue.Enqueue(string.Format("{0} 处理数据包(Index={1})时抛出异常，已忽略以免断连：", IPAddress, p != null ? p.Index : -1));
                    MessageQueue.Enqueue(ex);
                }

                if (_receiveList == null)
                    return;
            }

            while (_retryList.Count > 0)
                _receiveList.Enqueue(_retryList.Dequeue());

            if (Envir.Time > TimeOutTime)
            {
                MessageQueue.Enqueue(string.Format("{0} 心跳超时断开连接：超过 {1}ms 未收到任何数据包（TimeOutTime={2}, 当前 Envir.Time={3}）。", IPAddress, Settings.TimeOut, TimeOutTime, Envir.Time));
                Disconnect(21);
                return;
            }

            if (_sendList == null || _sendList.Count <= 0) return;

            _sendBuffer.Clear();

            // —— 大包诊断（只统计，不拆分）——
            // 这里把整个 _sendList 合并成【一条】WebSocket 消息，一次 BeginSend 发出。
            // 客户端 NetBufferCache 已扩到 4MB，245KB 消息可完整接收。
            // 切勿按 64KB 分帧发送：WebSocketStream.BeginWrite 底层是 WebSocket.SendAsync，
            // 同一 socket 并发 SendAsync 会造成帧交错，客户端解析出 Format_Bad7BitInt。
            // 超阈值时只记录「哪个包把累计量推过 64KB」和按类型聚合 Top8，供后续压缩 / 按需下发优化。
            const int LargeSendThreshold = 64 * 1024;
            var typeStats = new Dictionary<string, (int Count, long Bytes)>();
            var oversizedSingles = new List<string>();
            int packetNo = 0, crossingPacketNo = -1;
            string crossingPacket = "无";

            while (!_sendList.IsEmpty)
            {
                Packet p;
                if (!_sendList.TryDequeue(out p) || p == null) continue;

                packetNo++;
                string name = p.GetType().Name;

                // GetPacketSpan() 直接写入连接级 NetBufferCache，省掉每包一次 ToArray + List 扩容。
                int before = _sendBuffer.Length;
                _sendBuffer.WriteFrom(p.GetPacketSpan());
                int len = _sendBuffer.Length - before;

                typeStats.TryGetValue(name, out var stat);
                typeStats[name] = (stat.Count + 1, stat.Bytes + len);

                if (crossingPacketNo < 0 && before < LargeSendThreshold && _sendBuffer.Length >= LargeSendThreshold)
                {
                    crossingPacketNo = packetNo;
                    crossingPacket = $"{name}(Index={p.Index}, {len} 字节, 累计 {before} → {_sendBuffer.Length})";
                }
                if (len >= LargeSendThreshold)
                    oversizedSingles.Add($"{name}(Index={p.Index}, {len} 字节)");
            }

            // 每秒最多一条，只在真正超阈值时输出；正常帧零开销（仅上面几个计数/字典）。
            if (_sendBuffer.Length >= LargeSendThreshold && Envir.Time - _lastLargeSendLogTime >= 1000)
            {
                _lastLargeSendLogTime = Envir.Time;
                var top = string.Join("; ", typeStats.OrderByDescending(kv => kv.Value.Bytes).Take(8)
                    .Select(kv => $"{kv.Key} x{kv.Value.Count} = {kv.Value.Bytes} 字节"));
                MessageQueue.Enqueue(
                    $"[网络][大包] 单条 WS 消息 {_sendBuffer.Length} 字节 / {packetNo} 个包，超过 64KB 阈值，IP={IPAddress}；" +
                    $"推过阈值的是第 {crossingPacketNo} 个包 {crossingPacket}；" +
                    $"单包超阈值: {(oversizedSingles.Count > 0 ? string.Join("; ", oversizedSingles) : "无")}；" +
                    $"按类型占用 Top8: {top}");
            }

            if (_sendBuffer.Length > 0) BeginSend(_sendBuffer.GetSpan());
        }
        private void ProcessPacket(Packet p)
        {
            if (p == null || Disconnecting) return;

            switch (p.Index)
            {
                case (short)ClientPacketIds.ClientVersion:
                    ClientVersion((global::Web_Mir2.Shared.Protocol.cs_ClientVersion) p);
                    break;
                case (short)ClientPacketIds.Disconnect:
                    Disconnect(22);
                    break;
                case (short)ClientPacketIds.KeepAlive: // Keep Alive
                    ClientKeepAlive((global::Web_Mir2.Shared.Protocol.cs_KeepAlive)p);
                    break;
                case (short)ClientPacketIds.NewAccount:
                    NewAccount((global::Web_Mir2.Shared.Protocol.cs_NewAccount) p);
                    break;
                case (short)ClientPacketIds.ChangePassword:
                    ChangePassword((global::Web_Mir2.Shared.Protocol.cs_ChangePassword) p);
                    break;
                case (short)ClientPacketIds.UnlockStorage:
                    UnlockStorage((global::Web_Mir2.Shared.Protocol.cs_UnlockStorage)p);
                    break;
                case (short)ClientPacketIds.SetStoragePassword:
                    SetStoragePassword((global::Web_Mir2.Shared.Protocol.cs_SetStoragePassword)p);
                    break;
                case (short)ClientPacketIds.RemoveStoragePassword:
                    RemoveStoragePassword((global::Web_Mir2.Shared.Protocol.cs_RemoveStoragePassword)p);
                    break;
                case (short)ClientPacketIds.Login:
                    Login((global::Web_Mir2.Shared.Protocol.cs_Login) p);
                    break;
                case (short)ClientPacketIds.NewCharacter:
                    NewCharacter((global::Web_Mir2.Shared.Protocol.cs_NewCharacter) p);
                    break;
                case (short)ClientPacketIds.DeleteCharacter:
                    DeleteCharacter((global::Web_Mir2.Shared.Protocol.cs_DeleteCharacter) p);
                    break;
                case (short)ClientPacketIds.StartGame:
                    StartGame((global::Web_Mir2.Shared.Protocol.cs_StartGame) p);
                    break;
                case (short)ClientPacketIds.LogOut:
                    LogOut();
                    break;
                case (short)ClientPacketIds.Turn:
                    Turn((global::Web_Mir2.Shared.Protocol.cs_Turn) p);
                    break;
                case (short)ClientPacketIds.Walk:
                    Walk((global::Web_Mir2.Shared.Protocol.cs_Walk) p);
                    break;
                case (short)ClientPacketIds.Run:
                    Run((global::Web_Mir2.Shared.Protocol.cs_Run) p);
                    break;
                case (short)ClientPacketIds.Chat:
                    Chat((global::Web_Mir2.Shared.Protocol.cs_Chat) p);
                    break;
                case (short)ClientPacketIds.GMCommand:
                    GMCommand((global::Web_Mir2.Shared.Protocol.cs_GMCommand) p);
                    break;
                case (short)ClientPacketIds.SortInventory:
                    SortInventory((global::Web_Mir2.Shared.Protocol.cs_SortInventory) p);
                    break;
                case (short)ClientPacketIds.MoveItem:
                    MoveItem((global::Web_Mir2.Shared.Protocol.cs_MoveItem) p);
                    break;
                case (short)ClientPacketIds.StoreItem:
                    StoreItem((global::Web_Mir2.Shared.Protocol.cs_StoreItem) p);
                    break;
                case (short)ClientPacketIds.DepositRefineItem:
                    DepositRefineItem((global::Web_Mir2.Shared.Protocol.cs_DepositRefineItem)p);
                    break;
                case (short)ClientPacketIds.RetrieveRefineItem:
                    RetrieveRefineItem((global::Web_Mir2.Shared.Protocol.cs_RetrieveRefineItem)p);
                    break;
                case (short)ClientPacketIds.RefineCancel:
                    RefineCancel((global::Web_Mir2.Shared.Protocol.cs_RefineCancel)p);
                    break;
                case (short)ClientPacketIds.RefineItem:
                    RefineItem((global::Web_Mir2.Shared.Protocol.cs_RefineItem)p);
                    break;
                case (short)ClientPacketIds.CheckRefine:
                    CheckRefine((global::Web_Mir2.Shared.Protocol.cs_CheckRefine)p);
                    break;
                case (short)ClientPacketIds.ReplaceWedRing:
                    ReplaceWedRing((global::Web_Mir2.Shared.Protocol.cs_ReplaceWedRing)p);
                    break;
                case (short)ClientPacketIds.DepositTradeItem:
                    DepositTradeItem((global::Web_Mir2.Shared.Protocol.cs_DepositTradeItem)p);
                    break;
                case (short)ClientPacketIds.RetrieveTradeItem:
                    RetrieveTradeItem((global::Web_Mir2.Shared.Protocol.cs_RetrieveTradeItem)p);
                    break;
                case (short)ClientPacketIds.TakeBackItem:
                    TakeBackItem((global::Web_Mir2.Shared.Protocol.cs_TakeBackItem) p);
                    break;
                case (short)ClientPacketIds.MergeItem:
                    MergeItem((global::Web_Mir2.Shared.Protocol.cs_MergeItem) p);
                    break;
                case (short)ClientPacketIds.EquipItem:
                    EquipItem((global::Web_Mir2.Shared.Protocol.cs_EquipItem) p);
                    break;
                case (short)ClientPacketIds.RemoveItem:
                    RemoveItem((global::Web_Mir2.Shared.Protocol.cs_RemoveItem) p);
                    break;
                case (short)ClientPacketIds.RemoveSlotItem:
                    RemoveSlotItem((global::Web_Mir2.Shared.Protocol.cs_RemoveSlotItem)p);
                    break;
                case (short)ClientPacketIds.SplitItem:
                    SplitItem((global::Web_Mir2.Shared.Protocol.cs_SplitItem) p);
                    break;
                case (short)ClientPacketIds.UseItem:
                    UseItem((global::Web_Mir2.Shared.Protocol.cs_UseItem) p);
                    break;
                case (short)ClientPacketIds.DropItem:
                    DropItem((global::Web_Mir2.Shared.Protocol.cs_DropItem) p);
                    break;
                case (short)ClientPacketIds.DropGold:
                    DropGold((global::Web_Mir2.Shared.Protocol.cs_DropGold) p);
                    break;
                case (short)ClientPacketIds.PickUp:
                    PickUp();
                    break;
                case (short)ClientPacketIds.RequestMapInfo:
                    RequestMapInfo((global::Web_Mir2.Shared.Protocol.cs_RequestMapInfo)p);
                    break;
                case (short)ClientPacketIds.TeleportToNPC:
                    TeleportToNPC((global::Web_Mir2.Shared.Protocol.cs_TeleportToNPC)p);
                    break;
                case (short)ClientPacketIds.TeleportToQuestTarget:
                    TeleportToQuestTarget((global::Web_Mir2.Shared.Protocol.cs_TeleportToQuestTarget)p);
                    break;
                case (short)ClientPacketIds.SearchMap:
                    SearchMap((global::Web_Mir2.Shared.Protocol.cs_SearchMap)p);
                    break;
                case (short)ClientPacketIds.Inspect:
                    Inspect((global::Web_Mir2.Shared.Protocol.cs_Inspect)p);
                    break;
                case (short)ClientPacketIds.Observe:
                    Observe((global::Web_Mir2.Shared.Protocol.cs_Observe)p);
                    break;
                case (short)ClientPacketIds.ChangeAMode:
                    ChangeAMode((global::Web_Mir2.Shared.Protocol.cs_ChangeAMode)p);
                    break;
                case (short)ClientPacketIds.ChangePMode:
                    ChangePMode((global::Web_Mir2.Shared.Protocol.cs_ChangePMode)p);
                    break;
                case (short)ClientPacketIds.ChangeTrade:
                    ChangeTrade((global::Web_Mir2.Shared.Protocol.cs_ChangeTrade)p);
                    break;
                case (short)ClientPacketIds.RangeAttack:
                    RangeAttack((global::Web_Mir2.Shared.Protocol.cs_RangeAttack)p);
                    break;
                case (short)ClientPacketIds.Harvest:
                    Harvest((global::Web_Mir2.Shared.Protocol.cs_Harvest)p);
                    break;
                case (short)ClientPacketIds.CallNPC:
                    CallNPC((global::Web_Mir2.Shared.Protocol.cs_CallNPC)p);
                    break;
                case (short)ClientPacketIds.BuyItem:
                    BuyItem((global::Web_Mir2.Shared.Protocol.cs_BuyItem)p);
                    break;
                case (short)ClientPacketIds.CraftItem:
                    CraftItem((global::Web_Mir2.Shared.Protocol.cs_CraftItem)p);
                    break;
                case (short)ClientPacketIds.SellItem:
                    SellItem((global::Web_Mir2.Shared.Protocol.cs_SellItem)p);
                    break;
                case (short)ClientPacketIds.RepairItem:
                    RepairItem((global::Web_Mir2.Shared.Protocol.cs_RepairItem)p);
                    break;
                case (short)ClientPacketIds.BuyItemBack:
                    BuyItemBack((global::Web_Mir2.Shared.Protocol.cs_BuyItemBack)p);
                    break;
                case (short)ClientPacketIds.SRepairItem:
                    SRepairItem((global::Web_Mir2.Shared.Protocol.cs_SRepairItem)p);
                    break;
                case (short)ClientPacketIds.MagicKey:
                    MagicKey((global::Web_Mir2.Shared.Protocol.cs_MagicKey)p);
                    break;
                case (short)ClientPacketIds.SwitchGroup:
                    SwitchGroup((global::Web_Mir2.Shared.Protocol.cs_SwitchGroup)p);
                    return;
                case (short)ClientPacketIds.AddMember:
                    AddMember((global::Web_Mir2.Shared.Protocol.cs_AddMember)p);
                    return;
                case (short)ClientPacketIds.DellMember:
                    DelMember((global::Web_Mir2.Shared.Protocol.cs_DelMember)p);
                    return;
                case (short)ClientPacketIds.GroupInvite:
                    GroupInvite((global::Web_Mir2.Shared.Protocol.cs_GroupInvite)p);
                    return;
                case (short)ClientPacketIds.TownRevive:
                    TownRevive();
                    return;
                case (short)ClientPacketIds.SpellToggle:
                    SpellToggle((global::Web_Mir2.Shared.Protocol.cs_SpellToggle)p);
                    return;
                case (short)ClientPacketIds.ConsignItem:
                    ConsignItem((global::Web_Mir2.Shared.Protocol.cs_ConsignItem)p);
                    return;
                case (short)ClientPacketIds.MarketSearch:
                    MarketSearch((global::Web_Mir2.Shared.Protocol.cs_MarketSearch)p);
                    return;
                case (short)ClientPacketIds.MarketRefresh:
                    MarketRefresh();
                    return;
                case (short)ClientPacketIds.MarketPage:
                    MarketPage((global::Web_Mir2.Shared.Protocol.cs_MarketPage) p);
                    return;
                case (short)ClientPacketIds.MarketBuy:
                    MarketBuy((global::Web_Mir2.Shared.Protocol.cs_MarketBuy)p);
                    return;
                case (short)ClientPacketIds.MarketGetBack:
                    MarketGetBack((global::Web_Mir2.Shared.Protocol.cs_MarketGetBack)p);
                    return;
                case (short)ClientPacketIds.MarketSellNow:
                    MarketSellNow((global::Web_Mir2.Shared.Protocol.cs_MarketSellNow)p);
                    return;
                case (short)ClientPacketIds.RequestUserName:
                    RequestUserName((global::Web_Mir2.Shared.Protocol.cs_RequestUserName)p);
                    return;
                case (short)ClientPacketIds.RequestChatItem:
                    RequestChatItem((global::Web_Mir2.Shared.Protocol.cs_RequestChatItem)p);
                    return;
                case (short)ClientPacketIds.EditGuildMember:
                    EditGuildMember((global::Web_Mir2.Shared.Protocol.cs_EditGuildMember)p);
                    return;
                case (short)ClientPacketIds.EditGuildNotice:
                    EditGuildNotice((global::Web_Mir2.Shared.Protocol.cs_EditGuildNotice)p);
                    return;
                case (short)ClientPacketIds.GuildInvite:
                    GuildInvite((global::Web_Mir2.Shared.Protocol.cs_GuildInvite)p);
                    return;
                case (short)ClientPacketIds.RequestGuildInfo:
                    RequestGuildInfo((global::Web_Mir2.Shared.Protocol.cs_RequestGuildInfo)p);
                    return;
                case (short)ClientPacketIds.GuildNameReturn:
                    GuildNameReturn((global::Web_Mir2.Shared.Protocol.cs_GuildNameReturn)p);
                    return;
                case (short)ClientPacketIds.GuildStorageGoldChange:
                    GuildStorageGoldChange((global::Web_Mir2.Shared.Protocol.cs_GuildStorageGoldChange)p);
                    return;
                case (short)ClientPacketIds.GuildStorageItemChange:
                    GuildStorageItemChange((global::Web_Mir2.Shared.Protocol.cs_GuildStorageItemChange)p);
                    return;
                case (short)ClientPacketIds.GuildWarReturn:
                    GuildWarReturn((global::Web_Mir2.Shared.Protocol.cs_GuildWarReturn)p);
                    return;
                case (short)ClientPacketIds.MarriageRequest:
                    MarriageRequest((global::Web_Mir2.Shared.Protocol.cs_MarriageRequest)p);
                    return;
                case (short)ClientPacketIds.MarriageReply:
                    MarriageReply((global::Web_Mir2.Shared.Protocol.cs_MarriageReply)p);
                    return;
                case (short)ClientPacketIds.ChangeMarriage:
                    ChangeMarriage((global::Web_Mir2.Shared.Protocol.cs_ChangeMarriage)p);
                    return;
                case (short)ClientPacketIds.DivorceRequest:
                    DivorceRequest((global::Web_Mir2.Shared.Protocol.cs_DivorceRequest)p);
                    return;
                case (short)ClientPacketIds.DivorceReply:
                    DivorceReply((global::Web_Mir2.Shared.Protocol.cs_DivorceReply)p);
                    return;
                case (short)ClientPacketIds.AddMentor:
                    AddMentor((global::Web_Mir2.Shared.Protocol.cs_AddMentor)p);
                    return;
                case (short)ClientPacketIds.MentorReply:
                    MentorReply((global::Web_Mir2.Shared.Protocol.cs_MentorReply)p);
                    return;
                case (short)ClientPacketIds.AllowMentor:
                    AllowMentor((global::Web_Mir2.Shared.Protocol.cs_AllowMentor)p);
                    return;
                case (short)ClientPacketIds.CancelMentor:
                    CancelMentor((global::Web_Mir2.Shared.Protocol.cs_CancelMentor)p);
                    return;
                case (short)ClientPacketIds.TradeRequest:
                    TradeRequest((global::Web_Mir2.Shared.Protocol.cs_TradeRequest)p);
                    return;
                case (short)ClientPacketIds.TradeGold:
                    TradeGold((global::Web_Mir2.Shared.Protocol.cs_TradeGold)p);
                    return;
                case (short)ClientPacketIds.TradeReply:
                    TradeReply((global::Web_Mir2.Shared.Protocol.cs_TradeReply)p);
                    return;
                case (short)ClientPacketIds.TradeConfirm:
                    TradeConfirm((global::Web_Mir2.Shared.Protocol.cs_TradeConfirm)p);
                    return;
                case (short)ClientPacketIds.TradeCancel:
                    TradeCancel((global::Web_Mir2.Shared.Protocol.cs_TradeCancel)p);
                    return;
                case (short)ClientPacketIds.EquipSlotItem:
                    EquipSlotItem((global::Web_Mir2.Shared.Protocol.cs_EquipSlotItem)p);
                    break;
                case (short)ClientPacketIds.FishingCast:
                    FishingCast((global::Web_Mir2.Shared.Protocol.cs_FishingCast)p);
                    break;
                case (short)ClientPacketIds.FishingChangeAutocast:
                    FishingChangeAutocast((global::Web_Mir2.Shared.Protocol.cs_FishingChangeAutocast)p);
                    break;
                case (short)ClientPacketIds.QuestCmd:
                    QuestCmd((global::Web_Mir2.Shared.Protocol.cs_QuestCmd)p);
                    break;
                case (short)ClientPacketIds.AcceptReincarnation:
                    AcceptReincarnation();
                    break;
                case (short)ClientPacketIds.CancelReincarnation:
                     CancelReincarnation();
                    break;
                case (short)ClientPacketIds.CombineItem:
                    CombineItem((global::Web_Mir2.Shared.Protocol.cs_CombineItem)p);
                    break;
                case (short)ClientPacketIds.AwakeningNeedMaterials:
                    AwakeningNeedMaterials((global::Web_Mir2.Shared.Protocol.cs_AwakeningNeedMaterials)p);
                    break;
                case (short)ClientPacketIds.AwakeningLockedItem:
                    Enqueue(new global::Web_Mir2.Shared.Protocol.sc_AwakeningLockedItem { UniqueID = ((global::Web_Mir2.Shared.Protocol.cs_AwakeningLockedItem)p).UniqueID, Locked = ((global::Web_Mir2.Shared.Protocol.cs_AwakeningLockedItem)p).Locked });
                    break;
                case (short)ClientPacketIds.Awakening:
                    Awakening((global::Web_Mir2.Shared.Protocol.cs_Awakening)p);
                    break;
                case (short)ClientPacketIds.DisassembleItem:
                    DisassembleItem((global::Web_Mir2.Shared.Protocol.cs_DisassembleItem)p);
                    break;
                case (short)ClientPacketIds.DowngradeAwakening:
                    DowngradeAwakening((global::Web_Mir2.Shared.Protocol.cs_DowngradeAwakening)p);
                    break;
                case (short)ClientPacketIds.ResetAddedItem:
                    ResetAddedItem((global::Web_Mir2.Shared.Protocol.cs_ResetAddedItem)p);
                    break;
                case (short)ClientPacketIds.SendMail:
                    SendMail((global::Web_Mir2.Shared.Protocol.cs_SendMail)p);
                    break;
                case (short)ClientPacketIds.ReadMail:
                    ReadMail((global::Web_Mir2.Shared.Protocol.cs_ReadMail)p);
                    break;
                case (short)ClientPacketIds.CollectParcel:
                    CollectParcel((global::Web_Mir2.Shared.Protocol.cs_CollectParcel)p);
                    break;
                case (short)ClientPacketIds.DeleteMail:
                    DeleteMail((global::Web_Mir2.Shared.Protocol.cs_DeleteMail)p);
                    break;
                case (short)ClientPacketIds.LockMail:
                    LockMail((global::Web_Mir2.Shared.Protocol.cs_LockMail)p);
                    break;
                case (short)ClientPacketIds.MailLockedItem:
                    Enqueue(new global::Web_Mir2.Shared.Protocol.sc_MailLockedItem { UniqueID = ((global::Web_Mir2.Shared.Protocol.cs_MailLockedItem)p).UniqueID, Locked = ((global::Web_Mir2.Shared.Protocol.cs_MailLockedItem)p).Locked });
                    break;
                case (short)ClientPacketIds.MailCost:
                    MailCost((global::Web_Mir2.Shared.Protocol.cs_MailCost)p);
                    break;
                case (short)ClientPacketIds.RequestIntelligentCreatureUpdates:
                    RequestIntelligentCreatureUpdates((global::Web_Mir2.Shared.Protocol.cs_RequestIntelligentCreatureUpdates)p);
                    break;
                case (short)ClientPacketIds.UpdateIntelligentCreature:
                    UpdateIntelligentCreature((global::Web_Mir2.Shared.Protocol.cs_UpdateIntelligentCreature)p);
                    break;
                case (short)ClientPacketIds.IntelligentCreaturePickup:
                    IntelligentCreaturePickup((global::Web_Mir2.Shared.Protocol.cs_IntelligentCreaturePickup)p);
                    break;
                case (short)ClientPacketIds.AddFriend:
                    AddFriend((global::Web_Mir2.Shared.Protocol.cs_AddFriend)p);
                    break;
                case (short)ClientPacketIds.RemoveFriend:
                    RemoveFriend((global::Web_Mir2.Shared.Protocol.cs_RemoveFriend)p);
                    break;
                case (short)ClientPacketIds.RefreshFriends:
                    {
                        if (Stage != GameStage.Game) return;
                        Player.GetFriends();
                        break;
                    }
                case (short)ClientPacketIds.AddMemo:
                    AddMemo((global::Web_Mir2.Shared.Protocol.cs_AddMemo)p);
                    break;
                case (short)ClientPacketIds.GuildBuffUpdate:
                    GuildBuffUpdate((global::Web_Mir2.Shared.Protocol.cs_GuildBuffUpdate)p);
                    break;
                case (short)ClientPacketIds.GameshopBuy:
                    GameshopBuy((global::Web_Mir2.Shared.Protocol.cs_GameshopBuy)p);
                    return;
                case (short)ClientPacketIds.NPCConfirmInput:
                    NPCConfirmInput((global::Web_Mir2.Shared.Protocol.cs_NPCConfirmInput)p);
                    break;
                case (short)ClientPacketIds.ReportIssue:
                    ReportIssue((global::Web_Mir2.Shared.Protocol.cs_ReportIssue)p);
                    break;
                case (short)ClientPacketIds.GetRanking:
                    GetRanking((global::Web_Mir2.Shared.Protocol.cs_GetRanking)p);
                    break;
                // 【门已移除】原 ClientPacketIds.Opendoor 分支删除（不再处理开门包）。
                case (short)ClientPacketIds.GetRentedItems:
                    GetRentedItems();
                    break;
                case (short)ClientPacketIds.ItemRentalRequest:
                    ItemRentalRequest();
                    break;
                case (short)ClientPacketIds.ItemRentalFee:
                    ItemRentalFee((global::Web_Mir2.Shared.Protocol.cs_ItemRentalFee)p);
                    break;
                case (short)ClientPacketIds.ItemRentalPeriod:
                    ItemRentalPeriod((global::Web_Mir2.Shared.Protocol.cs_ItemRentalPeriod)p);
                    break;
                case (short)ClientPacketIds.DepositRentalItem:
                    DepositRentalItem((global::Web_Mir2.Shared.Protocol.cs_DepositRentalItem)p);
                    break;
                case (short)ClientPacketIds.RetrieveRentalItem:
                    RetrieveRentalItem((global::Web_Mir2.Shared.Protocol.cs_RetrieveRentalItem)p);
                    break;
                case (short)ClientPacketIds.CancelItemRental:
                    CancelItemRental();
                    break;
                case (short)ClientPacketIds.ItemRentalLockFee:
                    ItemRentalLockFee();
                    break;
                case (short)ClientPacketIds.ItemRentalLockItem:
                    ItemRentalLockItem();
                    break;
                case (short)ClientPacketIds.ConfirmItemRental:
                    ConfirmItemRental();
                    break;
                case (short)ClientPacketIds.GuildTerritoryPage:
                    GuildTerritoryPage((global::Web_Mir2.Shared.Protocol.cs_GuildTerritoryPage)p);
                    return;
                case (short)ClientPacketIds.PurchaseGuildTerritory:
                    PurchaseGuildTerritory((global::Web_Mir2.Shared.Protocol.cs_PurchaseGuildTerritory)p);
                    return;
                case (short)ClientPacketIds.DeleteItem:
                    DeleteItem((global::Web_Mir2.Shared.Protocol.cs_DeleteItem)p);
                    break;
                case (short)ClientPacketIds.UseSkill:
                    UseSkill((global::Web_Mir2.Shared.Protocol.cs_UseSkill)p);
                    break;
                default:
                    MessageQueue.Enqueue(string.Format("Invalid packet received. Index : {0}", p.Index));
                    break;
            }
        }

        public void SoftDisconnect(byte reason)
        {
            Stage = GameStage.Disconnected;
            TimeDisconnected = Envir.Time;
            
            lock (Envir.AccountLock)
            {
                if (Player != null)
                    Player.StopGame(reason);

                if (Account != null && Account.Connection == this)
                    Account.Connection = null;
            }

            Account = null;
        }
        public void Disconnect(byte reason)
        {
            if (!Connected) return;

            Connected = false;
            Stage = GameStage.Disconnected;
            TimeDisconnected = Envir.Time;

            lock (Envir.Connections)
                Envir.Connections.Remove(this);

            lock (Envir.AccountLock)
            {
                if (Player != null)
                    Player.StopGame(reason);

                if (Account != null && Account.Connection == this)
                    Account.Connection = null;
            }

            if (Observing != null)
                Observing.Observers.Remove(this);            

            Account = null;

            _sendList = null;
            _receiveList = null;
            _retryList = null;
            _receiveBuffer.Dispose();
            _sendBuffer.Dispose();

            if (_stream != null)
            {
                try { _stream.Dispose(); } catch { }
            }
            _stream = null;
        }
        public void SendDisconnect(byte reason)
        {
            if (!Connected)
            {
                Disconnecting = true;
                SoftDisconnect(reason);
                return;
            }
            
            Disconnecting = true;

            BeginSend(new global::Web_Mir2.Shared.Protocol.sc_Disconnect { Reason = reason }.GetPacketSpan());
            SoftDisconnect(reason);
        }
        public void CleanObservers()
        {
            foreach (MirConnection c in Observers)
            {
                c.Stage = GameStage.Login;
                c.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_ReturnToLogin());
            }
        }

        private void ClientVersion(global::Web_Mir2.Shared.Protocol.cs_ClientVersion p)
        {
            if (Stage != GameStage.None) return;

            if (Settings.CheckVersion)
            {
                bool match = false;

                foreach (var hash in Settings.VersionHashes)
                {
                    if (Functions.CompareBytes(hash, p.VersionHash.ToByteArray()))
                    {
                        match = true;
                        break;
                    }
                }

                if (!match)
                {
                    Disconnecting = true;

                    BeginSend(new global::Web_Mir2.Shared.Protocol.sc_ClientVersion { Result = 0 }.GetPacketSpan());
                    SoftDisconnect(10);
                    MessageQueue.Enqueue(string.Format("{0}, Disconnnected - Wrong Client Version.", SessionID));
                    return;
                }
            }

            MessageQueue.Enqueue(string.Format("{0}, {1}, Client version matched.", SessionID, IPAddress));
            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_ClientVersion { Result = 1 });

            Stage = GameStage.Login;
        }
        private void ClientKeepAlive(global::Web_Mir2.Shared.Protocol.cs_KeepAlive p)
        {
            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_KeepAlive
            {
                Time = p.Time
            });
        }
        private void NewAccount(global::Web_Mir2.Shared.Protocol.cs_NewAccount p)
        {
            if (Stage != GameStage.Login) return;

            MessageQueue.Enqueue(string.Format("{0}, {1}, New account being created.", SessionID, IPAddress));
            Envir.NewAccount(p, this);
        }
        private void ChangePassword(global::Web_Mir2.Shared.Protocol.cs_ChangePassword p)
        {
            if (Stage != GameStage.Login) return;

            MessageQueue.Enqueue(string.Format("{0}, {1}, Password being changed.", SessionID, IPAddress));
            Envir.ChangePassword(p, this);
        }
        private void UnlockStorage(global::Web_Mir2.Shared.Protocol.cs_UnlockStorage p)
        {
            if (Stage != GameStage.Game || Player == null || Account == null)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult { Result = 3, HasPassword = Account != null && Account.HasStoragePassword });
                return;
            }

            if (!CanAccessStorageNpc())
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult { Result = 3, HasPassword = Account.HasStoragePassword });
                return;
            }

            if (!Account.HasStoragePassword)
            {
                Player.SetStorageUnlocked(true);
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult { Result = 4, HasPassword = false });
                return;
            }

            if (!Envir.IsPasswordValid(p.Password))
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult { Result = 1, HasPassword = true });
                return;
            }

            if (!Account.ValidateStoragePassword(p.Password))
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult { Result = 2, HasPassword = true });
                return;
            }

            Player.SetStorageUnlocked(true);
            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult { Result = 0, HasPassword = true });
            Player.SendStorage();
        }
        private void SetStoragePassword(global::Web_Mir2.Shared.Protocol.cs_SetStoragePassword p)
        {
            if (Stage != GameStage.Game || Player == null || Account == null)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 0, Removing = false, HasPassword = Account != null && Account.HasStoragePassword, LastSetTime = (Account?.StoragePasswordLastSet ?? DateTime.MinValue ).ToBinary()});
                return;
            }

            if (!CanAccessStorageNpc())
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 0, Removing = false, HasPassword = Account.HasStoragePassword, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
                return;
            }

            if (!Envir.IsPasswordValid(p.NewPassword))
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 3, Removing = false, HasPassword = Account.HasStoragePassword, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
                return;
            }

            if (Account.HasStoragePassword)
            {
                if (!Envir.IsPasswordValid(p.CurrentPassword))
                {
                    Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 1, Removing = false, HasPassword = true, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
                    return;
                }

                if (!Account.ValidateStoragePassword(p.CurrentPassword))
                {
                    Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 2, Removing = false, HasPassword = true, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
                    return;
                }
            }

            Account.StoragePassword = p.NewPassword;
            Account.StoragePasswordLastSet = Envir.Now;
            Player.SetStorageUnlocked(true);
            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 4, Removing = false, HasPassword = true, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
        }
        private void RemoveStoragePassword(global::Web_Mir2.Shared.Protocol.cs_RemoveStoragePassword p)
        {
            if (Stage != GameStage.Game || Player == null || Account == null)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 0, Removing = true, HasPassword = Account != null && Account.HasStoragePassword, LastSetTime = (Account?.StoragePasswordLastSet ?? DateTime.MinValue ).ToBinary()});
                return;
            }

            if (!CanAccessStorageNpc())
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 0, Removing = true, HasPassword = Account.HasStoragePassword, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
                return;
            }

            if (!Account.HasStoragePassword)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 5, Removing = true, HasPassword = false, LastSetTime = (DateTime.MinValue ).ToBinary()});
                return;
            }

            if (!Envir.IsPasswordValid(p.CurrentPassword))
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 1, Removing = true, HasPassword = true, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
                return;
            }

            if (!Account.ValidateStoragePassword(p.CurrentPassword))
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 2, Removing = true, HasPassword = true, LastSetTime = (Account.StoragePasswordLastSet ).ToBinary()});
                return;
            }

            Account.ClearStoragePassword();
            Player.SetStorageUnlocked(true);
            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult { Result = 4, Removing = true, HasPassword = false, LastSetTime = (DateTime.MinValue ).ToBinary()});
        }
        private bool CanAccessStorageNpc()
        {
            if (Player == null) return false;

            if (Player.NPCPage == null || !String.Equals(Player.NPCPage.Key, NPCScript.StorageKey, StringComparison.CurrentCultureIgnoreCase))
                return false;

            NPCObject ob = null;
            for (int i = 0; i < Player.CurrentMap.NPCs.Count; i++)
            {
                if (Player.CurrentMap.NPCs[i].ObjectID != Player.NPCObjectID) continue;
                ob = Player.CurrentMap.NPCs[i];
                break;
            }

            return ob != null && Functions.InRange(ob.CurrentLocation, Player.CurrentLocation, Globals.DataRange);
        }
        private void Login(global::Web_Mir2.Shared.Protocol.cs_Login p)
        {
            if (Stage != GameStage.Login) return;

            MessageQueue.Enqueue(string.Format("{0}, {1}, User logging in.", SessionID, IPAddress));
            Envir.Login(p, this);
        }
        private void NewCharacter(global::Web_Mir2.Shared.Protocol.cs_NewCharacter p)
        {
            if (Stage != GameStage.Select) return;

            Envir.NewCharacter(p, this, Account.AdminAccount);
        }
        private void DeleteCharacter(global::Web_Mir2.Shared.Protocol.cs_DeleteCharacter p)
        {
            if (Stage != GameStage.Select) return;
            
            if (!Settings.AllowDeleteCharacter)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_DeleteCharacter { Result = 0 });
                return;
            }

            CharacterInfo temp = null;
            

            for (int i = 0; i < Account.Characters.Count; i++)
			{
			    if (Account.Characters[i].Index != p.CharacterIndex) continue;

			    temp = Account.Characters[i];
			    break;
			}

            if (temp == null)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_DeleteCharacter { Result = 1 });
                return;
            }

            temp.Deleted = true;
            temp.DeleteDate = Envir.Now;
            Envir.RemoveRank(temp);
            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_DeleteCharacterSuccess { CharacterIndex = temp.Index });
        }
        private void StartGame(global::Web_Mir2.Shared.Protocol.cs_StartGame p)
        {
            if (Stage != GameStage.Select) return;

            if (!Settings.AllowStartGame && (Account == null || (Account != null && !Account.AdminAccount)))
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StartGame { Result = 0 });
                return;
            }

            if (Account == null)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StartGame { Result = 1 });
                return;
            }


            CharacterInfo info = null;

            for (int i = 0; i < Account.Characters.Count; i++)
            {
                if (Account.Characters[i].Index != p.CharacterIndex) continue;

                info = Account.Characters[i];
                break;
            }
            if (info == null)
            {
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StartGame { Result = 2 });
                return;
            }

            if (info.Banned)
            {
                if (info.ExpiryDate > Envir.Now)
                {
                    Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StartGameBanned { Reason = info.BanReason, ExpiryDate = (info.ExpiryDate ).ToBinary()});
                    return;
                }
                info.Banned = false;
            }
            info.BanReason = string.Empty;
            info.ExpiryDate = DateTime.MinValue;

            long delay = (long) (Envir.Now - info.LastLogoutDate).TotalMilliseconds;


            //if (delay < Settings.RelogDelay)
            //{
            //    Enqueue(new global::Web_Mir2.Shared.Protocol.sc_StartGameDelay { Milliseconds = Settings.RelogDelay - delay });
            //    return;
            //}

            Player = new PlayerObject(info, this);
            Player.StartGame();
        }

        public void LogOut()
        {
            if (Stage == GameStage.Game)
            {
                // Quit Button 直接退回选人界面，不再受战斗 LogTime 限制。
                Player.StopGame(23);

                Stage = GameStage.Select;
                Player = null;

                Enqueue(Account.CreateLogOutSuccessPacket());
            }
            else if (Stage == GameStage.Observer)
            {
                if (Observing != null)
                    Observing.Observers.Remove(this);

                Observing = null;
                Stage = GameStage.Select;

                Enqueue(Account.CreateLogOutSuccessPacket());
            }
        }

        private void Turn(global::Web_Mir2.Shared.Protocol.cs_Turn p)
        {
            if (Stage != GameStage.Game) return;

            if (Player.ActionTime > Envir.Time)
                _retryList.Enqueue(p);
            else
                Player.Turn((MirDirection)(p.Direction));
        }
        private void Walk(global::Web_Mir2.Shared.Protocol.cs_Walk p)
        {
            if (Stage != GameStage.Game) return;

            if (Player.ActionTime > Envir.Time)
                _retryList.Enqueue(p);
            else
                Player.Walk((MirDirection)(p.Direction));
        }
        private void Run(global::Web_Mir2.Shared.Protocol.cs_Run p)
        {
            if (Stage != GameStage.Game) return;

            if (Player.ActionTime > Envir.Time)
                _retryList.Enqueue(p);
            else
                Player.Run((MirDirection)(p.Direction));
        }
        
        private void Chat(global::Web_Mir2.Shared.Protocol.cs_Chat p)
        {
            if (p.Message.Length > Globals.MaxChatLength)
            {
                SendDisconnect(2);
                return;
            }

            if (Stage == GameStage.Game)
            {
                Player.Chat(p.Message, System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(p.LinkedItems, ProtoBridge.FromProtoChatItem)), (ChatType)(p.Type), p.PrivateChatTargetId);
            }
        }

        private void GMCommand(global::Web_Mir2.Shared.Protocol.cs_GMCommand p)
        {
            if (p.Message.Length > Globals.MaxChatLength)
            {
                SendDisconnect(2);
                return;
            }

            if (Stage == GameStage.Game)
            {
                Player.GMCommand(p.Message);
            }
            else if (Stage == GameStage.Observer)
            {
                if (!p.Message.StartsWith("@")) return;

                string message = p.Message.Remove(0, 1);
                string[] parts = message.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return;

                if (string.Equals(parts[0], "OBSERVE", StringComparison.OrdinalIgnoreCase))
                {
                    if (parts.Length < 2) return;

                    PlayerObject player = Envir.GetPlayer(parts[1]);
                    if (player == null) return;
                    if ((!player.AllowObserve || !Settings.AllowObserve) &&
                        (Account == null || !Account.AdminAccount)) return;

                    player.AddObserver(this);
                }
            }
        }

        private void SortInventory(global::Web_Mir2.Shared.Protocol.cs_SortInventory p)
        {
            if (Stage != GameStage.Game) return;
            Player.SortInventory();
        }

        private void MoveItem(global::Web_Mir2.Shared.Protocol.cs_MoveItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.MoveItem((MirGridType)(p.Grid), p.From, p.To);
        }
        private void StoreItem(global::Web_Mir2.Shared.Protocol.cs_StoreItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.StoreItem(p.From, p.To);
        }

        private void DepositRefineItem(global::Web_Mir2.Shared.Protocol.cs_DepositRefineItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.DepositRefineItem(p.From, p.To);
        }

        private void RetrieveRefineItem(global::Web_Mir2.Shared.Protocol.cs_RetrieveRefineItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RetrieveRefineItem(p.From, p.To);
        }

        private void RefineCancel(global::Web_Mir2.Shared.Protocol.cs_RefineCancel p)
        {
            if (Stage != GameStage.Game) return;

            Player.RefineCancel();
        }

        private void RefineItem(global::Web_Mir2.Shared.Protocol.cs_RefineItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RefineItem(p.UniqueID);
        }

        private void CheckRefine(global::Web_Mir2.Shared.Protocol.cs_CheckRefine p)
        {
            if (Stage != GameStage.Game) return;

            Player.CheckRefine(p.UniqueID);
        }

        private void ReplaceWedRing(global::Web_Mir2.Shared.Protocol.cs_ReplaceWedRing p)
        {
            if (Stage != GameStage.Game) return;

            Player.ReplaceWeddingRing(p.UniqueID);
        }

        private void DepositTradeItem(global::Web_Mir2.Shared.Protocol.cs_DepositTradeItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.DepositTradeItem(p.From, p.To);
        }
        
        private void RetrieveTradeItem(global::Web_Mir2.Shared.Protocol.cs_RetrieveTradeItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RetrieveTradeItem(p.From, p.To);
        }
        private void TakeBackItem(global::Web_Mir2.Shared.Protocol.cs_TakeBackItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.TakeBackItem(p.From, p.To);
        }
        private void MergeItem(global::Web_Mir2.Shared.Protocol.cs_MergeItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.MergeItem((MirGridType)(p.GridFrom), (MirGridType)(p.GridTo), p.IDFrom, p.IDTo);
        }
        private void EquipItem(global::Web_Mir2.Shared.Protocol.cs_EquipItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.EquipItem((MirGridType)(p.Grid), p.UniqueID, p.To);
        }
        private void RemoveItem(global::Web_Mir2.Shared.Protocol.cs_RemoveItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RemoveItem((MirGridType)(p.Grid), p.UniqueID, p.To);
        }
        private void RemoveSlotItem(global::Web_Mir2.Shared.Protocol.cs_RemoveSlotItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RemoveSlotItem((MirGridType)(p.Grid), p.UniqueID, p.To, (MirGridType)(p.GridTo), p.FromUniqueID);
        }
        private void SplitItem(global::Web_Mir2.Shared.Protocol.cs_SplitItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.SplitItem((MirGridType)(p.Grid), p.UniqueID, (ushort)(p.Count));
        }
        private void UseItem(global::Web_Mir2.Shared.Protocol.cs_UseItem p)
        {
            if (Stage != GameStage.Game) return;

            if (p.Grid == (int)MirGridType.Inventory)
            {
                Player.UseItem(p.UniqueID);
            }
        }
        private void DropItem(global::Web_Mir2.Shared.Protocol.cs_DropItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.DropItem(p.UniqueID, (ushort)(p.Count));
        }

        private void DropGold(global::Web_Mir2.Shared.Protocol.cs_DropGold p)
        {
            if (Stage != GameStage.Game) return;

            Player.DropGold(p.Amount);
        }
        private void PickUp()
        {
            if (Stage != GameStage.Game) return;

            Player.PickUp();
        }

        private void RequestMapInfo(global::Web_Mir2.Shared.Protocol.cs_RequestMapInfo p)
        {
            if (Stage != GameStage.Game) return;

            Player.RequestMapInfo(p.MapIndex);
        }

        private void TeleportToNPC(global::Web_Mir2.Shared.Protocol.cs_TeleportToNPC p)
        {
            if (Stage != GameStage.Game) return;

            Player.TeleportToNPC(p.ObjectID);
        }

        private void TeleportToQuestTarget(global::Web_Mir2.Shared.Protocol.cs_TeleportToQuestTarget p)
        {
            MessageQueue.Enqueue($"[传送诊断] 派发收到 TeleportToQuestTarget map={p.MapIndex} x={p.X} y={p.Y} Stage={Stage}");
            if (Stage != GameStage.Game)
            {
                MessageQueue.Enqueue($"[传送诊断] Stage != Game, 不放行 (当前 Stage={Stage})");
                return;
            }

            Player.TeleportToQuestTarget(p.MapIndex, p.X, p.Y, p.TableID);
        }

        private void SearchMap(global::Web_Mir2.Shared.Protocol.cs_SearchMap p)
        {
            if (Stage != GameStage.Game) return;

            Player.SearchMap(p.Text);
        }
        private void Inspect(global::Web_Mir2.Shared.Protocol.cs_Inspect p)
        {
            if (Stage != GameStage.Game && Stage != GameStage.Observer) return;

            if (p.Ranking)
            {
                Envir.Inspect(this, (int)p.ObjectID);
            }
            else
            {
                Envir.Inspect(this, p.ObjectID);
            } 
        }
        private void Observe(global::Web_Mir2.Shared.Protocol.cs_Observe p)
        {
            if (Stage != GameStage.Game && Stage != GameStage.Observer) return;

            Envir.Observe(this, p.Name);
        }
        private void ChangeAMode(global::Web_Mir2.Shared.Protocol.cs_ChangeAMode p)
        {
            if (Stage != GameStage.Game) return;

            Player.AMode = (AttackMode)(p.Mode);

            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_ChangeAMode {Mode = (int)(Player.AMode)});
        }
        private void ChangePMode(global::Web_Mir2.Shared.Protocol.cs_ChangePMode p)
        {
            if (Stage != GameStage.Game) return;

            Player.PMode = (PetMode)(p.Mode);

            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_ChangePMode { Mode = (int)(Player.PMode )});
        }
        private void ChangeTrade(global::Web_Mir2.Shared.Protocol.cs_ChangeTrade p)
        {
            if (Stage != GameStage.Game) return;

            Player.AllowTrade = p.AllowTrade;
        }
        private void UseSkill(global::Web_Mir2.Shared.Protocol.cs_UseSkill p)
        {
            if (Stage != GameStage.Game)
            {
                return;
            }

            HumanObject actor = Player;
            if (actor.Dead)
            {
                return;
            }

            bool followAttack = false;
            if (p.Spell != (int)Spell.无)
            {
                MagicInfoRunItem magic = actor.GetMagic((Spell)(p.Spell));
                if (magic == null)
                {
                    // 未学/未知技能属于客户端无效请求，不是服务端配置异常；直接忽略，避免伪造包刷异常日志。
                    return;
                }

                if (magic.Info == null)
                {
                    // 玩家已持有该技能但配置缺失，属于服务端数据异常，必须暴露。
                    throw new InvalidOperationException($"[技能 {p.Spell}] 缺少 5config.skill 配置");
                }

                if (magic.Info.passive == 1)
                {
                    // 被动技能不接受客户端自行发起：只有攻杀在服务端授权 Slaying 后可随这一刀结算。
                    if (p.Spell == (int)Spell.攻杀剑术 && actor.Slaying)
                    {
                        followAttack = true;
                    }
                    else
                    {
                        p.Spell = (int)(Spell.无);
                    }
                }
                else if (p.Spell == (int)Spell.刺杀剑术
                         || p.Spell == (int)Spell.烈火剑法
                         || p.Spell == (int)Spell.半月弯刀
                         || p.Spell == (int)Spell.开天斩
                         || p.Spell == (int)Spell.逐日剑法
                         || p.Spell == (int)Spell.十步一杀)
                {
                    // 与客户端 IsNextAttackSpell / HumanObject.Attack 的 switch 一一对应。
                    // 野蛮冲撞/神龙系列虽也是 action=0，但走 Magic() 的独立结算，不能塞进 Attack。
                    followAttack = true;
                }
            }

            if (p.Spell == (int)Spell.无 || followAttack)
            {
                if (actor.ActionTime > Envir.Time || actor.AttackTime > Envir.Time)
                {
                    _retryList.Enqueue(p);
                    return;
                }

                actor.Attack((MirDirection)(p.Direction), (Spell)(p.Spell));
                return;
            }

            if (actor.ActionTime > Envir.Time || actor.SpellTime > Envir.Time)
            {
                _retryList.Enqueue(p);
                return;
            }

            // 野蛮冲撞（客户端 PlayerObject.动作.cs 的 Spell.野蛮冲撞 分支）只上报方向和目标，不带坐标，
            // p.Location 为 null 时直接解引用会 NRE。这种包按"未指定坐标"传 Point.Empty：
            // HumanObject.Magic 里 (0,0) 视为无效坐标并跳过坐标校验，野蛮冲撞用方向 + areaDis 结算，
            // 其他技能靠 targetID 的真实坐标校验距离。
            System.Drawing.Point castLocation = p.Location == null ? System.Drawing.Point.Empty : p.Location.ToDrawingPoint();
            actor.BeginMagic((Spell)(p.Spell), (MirDirection)(p.Direction), p.TargetID, castLocation, p.SpellTargetLock);
        }
        private void RangeAttack(global::Web_Mir2.Shared.Protocol.cs_RangeAttack p)
        {
            if (Stage != GameStage.Game) return;

            if (!Player.Dead && (Player.ActionTime > Envir.Time || Player.AttackTime > Envir.Time))
                _retryList.Enqueue(p);
            else
                Player.RangeAttack((MirDirection)(p.Direction), (p.TargetLocation).ToDrawingPoint(), p.TargetID);
        }
        private void Harvest(global::Web_Mir2.Shared.Protocol.cs_Harvest p)
        {
            if (Stage != GameStage.Game) return;

            if (!Player.Dead && Player.ActionTime > Envir.Time)
                _retryList.Enqueue(p);
            else
                Player.Harvest((MirDirection)(p.Direction));
        }

        private void CallNPC(global::Web_Mir2.Shared.Protocol.cs_CallNPC p)
        {
            if (Stage != GameStage.Game) return;

            if (p.Key.Length > 30) //No NPC Key should be that long.
            {
                SendDisconnect(2);
                return;
            }

            if (p.ObjectID == Envir.DefaultNPC.LoadedObjectID && Player.NPCObjectID == Envir.DefaultNPC.LoadedObjectID)
            {
                Player.CallDefaultNPC(p.Key);
                return;
            }

            if (p.ObjectID == uint.MaxValue)
            {
                Player.CallDefaultNPC(DefaultNPCType.Client, null);
                return;
            }

            // 玩家直接点击 NPC（[@Main] 对话）时，服务端自动判定该 NPC 是否正是当前任务的发放/交付 NPC：
            //  - 是：global::Web_Mir2.Shared.Protocol.sc_NPCResponse.OpenQuestPanel = true，客户端直接弹 NPC 任务面板（可在面板内接取/领奖）；
            //  - 否：保持普通 NPC 对话面板。
            // 这是早期（原版）行为的恢复，也保证与"任务追踪面板传送到 NPC"入口一致——
            // 那一路由 PlayerObject.TeleportToQuestTarget 显式传 openQuestPanel=true，这里靠服务端判定。
            // 只判 [@Main]：商店/仓库/传送等其它功能页不需要也不应该弹任务面板。
            bool openQuestPanel = false;
            if (string.Equals(p.Key, NPCScript.MainKey, StringComparison.OrdinalIgnoreCase))
            {
                // 用 ObjectID 找到当前地图上的具体 NPC 摆放实例，再由 PlayerHasQuestAt 判定任务关联。
                NPCObject questNPC = Envir.NPCs.FirstOrDefault(n => n != null && n.ObjectID == p.ObjectID);
                openQuestPanel = questNPC != null && NPCScript.PlayerHasQuestAt(Player, questNPC);
            }

            Player.CallNPC(p.ObjectID, p.Key, openQuestPanel);
        }

        private void BuyItem(global::Web_Mir2.Shared.Protocol.cs_BuyItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.BuyItem(p.ItemIndex, (ushort)(p.Count), (PanelType)(p.Type));
        }
        private void CraftItem(global::Web_Mir2.Shared.Protocol.cs_CraftItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.CraftItem(p.UniqueID, (ushort)(p.Count), System.Linq.Enumerable.ToArray(p.Slots));
        }
        private void SellItem(global::Web_Mir2.Shared.Protocol.cs_SellItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.SellItem(p.UniqueID, (ushort)(p.Count));
        }
        private void RepairItem(global::Web_Mir2.Shared.Protocol.cs_RepairItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RepairItem(p.UniqueID);
        }
        private void BuyItemBack(global::Web_Mir2.Shared.Protocol.cs_BuyItemBack p)
        {
            if (Stage != GameStage.Game) return;

           // Player.BuyItemBack(p.UniqueID, p.Count);
        }
        private void SRepairItem(global::Web_Mir2.Shared.Protocol.cs_SRepairItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RepairItem(p.UniqueID, true);
        }
        private void MagicKey(global::Web_Mir2.Shared.Protocol.cs_MagicKey p)
        {
            if (Stage != GameStage.Game) return;

            HumanObject actor = Player;

            for (int i = 0; i < actor.Info.Magics.Count; i++)
            {
                MagicInfoRunItem magic = actor.Info.Magics[i];
                if (magic.Spell != (Spell)p.Spell)
                {
                    if (magic.Key == p.Key)
                        magic.Key = 0;
                    continue;
                }

                magic.Key = (byte)(p.Key);
            }
        }
        private void SwitchGroup(global::Web_Mir2.Shared.Protocol.cs_SwitchGroup p)
        {
            if (Stage != GameStage.Game) return;

            Player.SwitchGroup(p.AllowGroup);
        }
        private void AddMember(global::Web_Mir2.Shared.Protocol.cs_AddMember p)
        {
            if (Stage != GameStage.Game) return;

            Player.AddMember(p.Name);
        }
        private void DelMember(global::Web_Mir2.Shared.Protocol.cs_DelMember p)
        {
            if (Stage != GameStage.Game) return;

            Player.DelMember(p.Name);
        }
        private void GroupInvite(global::Web_Mir2.Shared.Protocol.cs_GroupInvite p)
        {
            if (Stage != GameStage.Game) return;

            Player.GroupInvite(p.AcceptInvite);
        }

        private void TownRevive()
        {
            if (Stage != GameStage.Game) return;

            Player.TownRevive();
        }

        private void SpellToggle(global::Web_Mir2.Shared.Protocol.cs_SpellToggle p)
        {
            if (Stage != GameStage.Game) return;

            if (p.canUse > (int)SpellToggleState.None)
            {
                Player.SpellToggle((Spell)(p.Spell), (SpellToggleState)(p.canUse));
            }
        }
        private void ConsignItem(global::Web_Mir2.Shared.Protocol.cs_ConsignItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.ConsignItem(p.UniqueID, p.Price, (MarketPanelType)(p.Type));
        }
        private void GuildTerritoryPage(global::Web_Mir2.Shared.Protocol.cs_GuildTerritoryPage p)
        {
            if (Stage != GameStage.Game) return;

            Player.GetGuildTerritories(p.Page);
        }

        private void PurchaseGuildTerritory(global::Web_Mir2.Shared.Protocol.cs_PurchaseGuildTerritory p)
        {
            if (Stage != GameStage.Game) return;

            Player.PurchaseGuildTerritory(p.Owner);
        }
        private void MarketSearch(global::Web_Mir2.Shared.Protocol.cs_MarketSearch p)
        {
            if (Stage != GameStage.Game) return;

            Player.UserMatch = p.Usermode;
            Player.MinShapes = (short)(p.MinShape);
            // MaxShape 为客户端本地字段，未纳入 protobuf 序列化，保持服务端默认
            Player.MarketPanelType = (MarketPanelType)(p.MarketType);

            Player.MarketSearch(p.Match, (ItemType)(p.Type));
        }
        private void MarketRefresh()
        {
            if (Stage != GameStage.Game) return;

            Player.MarketSearch(string.Empty, Player.MatchType);
        }

        private void MarketPage(global::Web_Mir2.Shared.Protocol.cs_MarketPage p)
        {
            if (Stage != GameStage.Game) return;

            Player.MarketPage(p.Page);
        }
        private void MarketBuy(global::Web_Mir2.Shared.Protocol.cs_MarketBuy p)
        {
            if (Stage != GameStage.Game) return;

            Player.MarketBuy(p.AuctionID, p.BidPrice);
        }
        private void MarketSellNow(global::Web_Mir2.Shared.Protocol.cs_MarketSellNow p)
        {
            if (Stage != GameStage.Game) return;

            Player.MarketSellNow(p.AuctionID);
        }

        private void MarketGetBack(global::Web_Mir2.Shared.Protocol.cs_MarketGetBack p)
        {
            if (Stage != GameStage.Game) return;

            Player.MarketGetBack((MarketCollectionMode)(p.Mode), p.AuctionID);
        }
        private void RequestUserName(global::Web_Mir2.Shared.Protocol.cs_RequestUserName p)
        {
            if (Stage != GameStage.Game) return;

            Player.RequestUserName(p.UserID);
        }
        private void RequestChatItem(global::Web_Mir2.Shared.Protocol.cs_RequestChatItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.RequestChatItem(p.ChatItemID);
        }
        private void EditGuildMember(global::Web_Mir2.Shared.Protocol.cs_EditGuildMember p)
        {
            if (Stage != GameStage.Game) return;
            Player.EditGuildMember(p.Name,p.RankName,(byte)(p.RankIndex),(byte)(p.ChangeType));
        }
        private void EditGuildNotice(global::Web_Mir2.Shared.Protocol.cs_EditGuildNotice p)
        {
            if (Stage != GameStage.Game) return;
            Player.EditGuildNotice(System.Linq.Enumerable.ToList(p.Notice));
        }
        private void GuildInvite(global::Web_Mir2.Shared.Protocol.cs_GuildInvite p)
        {
            if (Stage != GameStage.Game) return;

            Player.GuildInvite(p.AcceptInvite);
        }
        private void RequestGuildInfo(global::Web_Mir2.Shared.Protocol.cs_RequestGuildInfo p)
        {
            if (Stage != GameStage.Game) return;
            Player.RequestGuildInfo((byte)(p.Type));
        }
        private void GuildNameReturn(global::Web_Mir2.Shared.Protocol.cs_GuildNameReturn p)
        {
            if (Stage != GameStage.Game) return;
            Player.GuildNameReturn(p.Name);
        }
        private void GuildStorageGoldChange(global::Web_Mir2.Shared.Protocol.cs_GuildStorageGoldChange p)
        {
            if (Stage != GameStage.Game) return;
            Player.GuildStorageGoldChange((byte)(p.Type), p.Amount);
        }
        private void GuildStorageItemChange(global::Web_Mir2.Shared.Protocol.cs_GuildStorageItemChange p)
        {
            if (Stage != GameStage.Game) return;
            Player.GuildStorageItemChange((byte)(p.Type), p.From, p.To);
        }
        private void GuildWarReturn(global::Web_Mir2.Shared.Protocol.cs_GuildWarReturn p)
        {
            if (Stage != GameStage.Game) return;
            Player.GuildWarReturn(p.Name);
        }


        private void MarriageRequest(global::Web_Mir2.Shared.Protocol.cs_MarriageRequest p)
        {
            if (Stage != GameStage.Game) return;

            Player.MarriageRequest();
        }

        private void MarriageReply(global::Web_Mir2.Shared.Protocol.cs_MarriageReply p)
        {
            if (Stage != GameStage.Game) return;

            Player.MarriageReply(p.AcceptInvite);
        }

        private void ChangeMarriage(global::Web_Mir2.Shared.Protocol.cs_ChangeMarriage p)
        {
            if (Stage != GameStage.Game) return;

            if (Player.Info.Married == 0)
            {
                Player.AllowMarriage = !Player.AllowMarriage;
                if (Player.AllowMarriage)
                    Player.ReceiveChat(LanguageMgr.Get("YouAllowMarriageRequests"), ChatType.System);
                else
                    Player.ReceiveChat(LanguageMgr.Get("YouBlockMarriageRequests"), ChatType.System);
            }
            else
            {
                Player.AllowLoverRecall = !Player.AllowLoverRecall;
                if (Player.AllowLoverRecall)
                    Player.ReceiveChat(LanguageMgr.Get("YouAllowRecallFromLover"), ChatType.System);
                else
                    Player.ReceiveChat(LanguageMgr.Get("YouBlockRecallFromLover"), ChatType.System);
            }
        }

        private void DivorceRequest(global::Web_Mir2.Shared.Protocol.cs_DivorceRequest p)
        {
            if (Stage != GameStage.Game) return;

            Player.DivorceRequest();
        }

        private void DivorceReply(global::Web_Mir2.Shared.Protocol.cs_DivorceReply p)
        {
            if (Stage != GameStage.Game) return;

            Player.DivorceReply(p.AcceptInvite);
        }

        private void AddMentor(global::Web_Mir2.Shared.Protocol.cs_AddMentor p)
        {
            if (Stage != GameStage.Game) return;

            Player.AddMentor(p.Name);
        }

        private void MentorReply(global::Web_Mir2.Shared.Protocol.cs_MentorReply p)
        {
            if (Stage != GameStage.Game) return;

            Player.MentorReply(p.AcceptInvite);
        }

        private void AllowMentor(global::Web_Mir2.Shared.Protocol.cs_AllowMentor p)
        {
            if (Stage != GameStage.Game) return;

                Player.AllowMentor = !Player.AllowMentor;
                if (Player.AllowMentor)
                Player.ReceiveChat(LanguageMgr.Get("AllowingMentorRequests"), ChatType.System);
                else
                    Player.ReceiveChat(LanguageMgr.Get("BlockingMentorRequests"), ChatType.System);
        }

        private void CancelMentor(global::Web_Mir2.Shared.Protocol.cs_CancelMentor p)
        {
            if (Stage != GameStage.Game) return;

            Player.MentorBreak(true);
        }

        private void TradeRequest(global::Web_Mir2.Shared.Protocol.cs_TradeRequest p)
        {
            if (Stage != GameStage.Game) return;

            Player.TradeRequest();
        }
        private void TradeGold(global::Web_Mir2.Shared.Protocol.cs_TradeGold p)
        {
            if (Stage != GameStage.Game) return;

            Player.TradeGold(p.Amount);
        }
        private void TradeReply(global::Web_Mir2.Shared.Protocol.cs_TradeReply p)
        {
            if (Stage != GameStage.Game) return;

            Player.TradeReply(p.AcceptInvite);
        }
        private void TradeConfirm(global::Web_Mir2.Shared.Protocol.cs_TradeConfirm p)
        {
            if (Stage != GameStage.Game) return;

            Player.TradeConfirm(p.Locked);
        }
        private void TradeCancel(global::Web_Mir2.Shared.Protocol.cs_TradeCancel p)
        {
            if (Stage != GameStage.Game) return;

            Player.TradeCancel();
        }
        private void EquipSlotItem(global::Web_Mir2.Shared.Protocol.cs_EquipSlotItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.EquipSlotItem((MirGridType)(p.Grid), p.UniqueID, p.To, (MirGridType)(p.GridTo), p.ToUniqueID);
        }

        private void FishingCast(global::Web_Mir2.Shared.Protocol.cs_FishingCast p)
        {
            if (Stage != GameStage.Game) return;

            Player.FishingCast(p.CastOut, true);
        }

        private void FishingChangeAutocast(global::Web_Mir2.Shared.Protocol.cs_FishingChangeAutocast p)
        {
            if (Stage != GameStage.Game) return;

            Player.FishingChangeAutocast(p.AutoCast);
        }

        private void AcceptQuest(global::Web_Mir2.Shared.Protocol.cs_AcceptQuest p)
        {
            if (Stage != GameStage.Game) return;

            Player.AcceptQuest(p.QuestTableID, p.Navigate); // NPC 配置 ID 客户端已不再传
        }

        /// <summary>任务操作统一入口：所有客户端任务行为都通过 global::Web_Mir2.Shared.Protocol.cs_QuestCmd 进来。</summary>
        private void QuestCmd(global::Web_Mir2.Shared.Protocol.cs_QuestCmd p)
        {
            if (Stage != GameStage.Game) return;

            switch ((QuestCmdType)p.Action)
            {
                case QuestCmdType.Offered:
                    // 待接任务：点击「寻找 NPC」，服务端寻路并接取。
                    Player.AcceptQuest(p.TableID, true);
                    break;
                case QuestCmdType.Accept:
                    Player.AcceptQuest(p.TableID, false);
                    break;
                case QuestCmdType.Finish:
                    Player.FinishQuest(p.TableID);
                    break;
            }
        }

        private void FinishQuest(global::Web_Mir2.Shared.Protocol.cs_FinishQuest p)
        {
            if (Stage != GameStage.Game) return;

            Player.FinishQuest(p.TableID);
        }

        private void AcceptReincarnation()
        {
            if (Stage != GameStage.Game) return;

            if (Player.ReincarnationHost != null && Player.ReincarnationHost.ReincarnationReady)
            {
                Player.Revive(Player.Stats[Stat.HP] / 2, true);
                Player.ReincarnationHost = null;
                return;
            }

            Player.ReceiveChat(LanguageMgr.Get("ReincarnationFailed"), ChatType.System);
        }

        private void CancelReincarnation()
        {
            if (Stage != GameStage.Game) return;
            Player.ReincarnationExpireTime = Envir.Time;

        }

        private void CombineItem(global::Web_Mir2.Shared.Protocol.cs_CombineItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.CombineItem((MirGridType)(p.Grid), p.IDFrom, p.IDTo);
        }

        private void Awakening(global::Web_Mir2.Shared.Protocol.cs_Awakening p)
        {
            if (Stage != GameStage.Game) return;

            Player.Awakening(p.UniqueID, (AwakeType)(p.Type));
        }

        private void AwakeningNeedMaterials(global::Web_Mir2.Shared.Protocol.cs_AwakeningNeedMaterials p)
        {
            if (Stage != GameStage.Game) return;

            Player.AwakeningNeedMaterials(p.UniqueID, (AwakeType)(p.Type));
        }

        private void DisassembleItem(global::Web_Mir2.Shared.Protocol.cs_DisassembleItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.DisassembleItem(p.UniqueID);
        }

        private void DowngradeAwakening(global::Web_Mir2.Shared.Protocol.cs_DowngradeAwakening p)
        {
            if (Stage != GameStage.Game) return;

            Player.DowngradeAwakening(p.UniqueID);
        }

        private void ResetAddedItem(global::Web_Mir2.Shared.Protocol.cs_ResetAddedItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.ResetAddedItem(p.UniqueID);
        }

        public void SendMail(global::Web_Mir2.Shared.Protocol.cs_SendMail p)
        {
            if (Stage != GameStage.Game) return;

            if (p.Gold > 0 || p.ItemsIdx.Count > 0)
            {
                Player.SendMail(p.Name, p.Message, p.Gold, System.Linq.Enumerable.ToArray(p.ItemsIdx), p.Stamped);
            }
            else
            {
                Player.SendMail(p.Name, p.Message);
            }
        }

        public void ReadMail(global::Web_Mir2.Shared.Protocol.cs_ReadMail p)
        {
            if (Stage != GameStage.Game) return;

            Player.ReadMail(p.MailID);
        }

        public void CollectParcel(global::Web_Mir2.Shared.Protocol.cs_CollectParcel p)
        {
            if (Stage != GameStage.Game) return;

            Player.CollectMail(p.MailID);
        }

        public void DeleteMail(global::Web_Mir2.Shared.Protocol.cs_DeleteMail p)
        {
            if (Stage != GameStage.Game) return;

            Player.DeleteMail(p.MailID);
        }

        public void LockMail(global::Web_Mir2.Shared.Protocol.cs_LockMail p)
        {
            if (Stage != GameStage.Game) return;

            Player.LockMail(p.MailID, p.Lock);
        }

        public void MailCost(global::Web_Mir2.Shared.Protocol.cs_MailCost p)
        {
            if (Stage != GameStage.Game) return;

            uint cost = Player.GetMailCost(System.Linq.Enumerable.ToArray(p.ItemsIdx), p.Gold, p.Stamped);

            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_MailCost { Cost = cost });
        }

        private void RequestIntelligentCreatureUpdates(global::Web_Mir2.Shared.Protocol.cs_RequestIntelligentCreatureUpdates p)
        {
            if (Stage != GameStage.Game) return;

            Player.SendIntelligentCreatureUpdates = p.Update;
        }

        private void UpdateIntelligentCreature(global::Web_Mir2.Shared.Protocol.cs_UpdateIntelligentCreature p)
        {
            if (Stage != GameStage.Game) return;

            ClientIntelligentCreature petUpdate = ProtoBridge.FromProtoClientIntelligentCreature(p.Creature);
            if (petUpdate == null) return;

            if (p.ReleaseMe)
            {
                Player.ReleaseIntelligentCreature(petUpdate.PetType);
                return;
            }
            else if (p.SummonMe)
            {
                Player.SummonIntelligentCreature(petUpdate.PetType);
                return;
            }
            else if (p.UnSummonMe)
            {
                Player.UnSummonIntelligentCreature(petUpdate.PetType);
                return;
            }
            else
            {
                //Update the creature info
                for (int i = 0; i < Player.Info.IntelligentCreatures.Count; i++)
                {
                    if (Player.Info.IntelligentCreatures[i].PetType == petUpdate.PetType)
                    {
                        var reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinCharacterNameLength + "," + Globals.MaxCharacterNameLength + "}$");

                        if (reg.IsMatch(petUpdate.CustomName))
                        {
                            Player.Info.IntelligentCreatures[i].CustomName = petUpdate.CustomName;
                        }

                        Player.Info.IntelligentCreatures[i].SlotIndex = petUpdate.SlotIndex;
                        Player.Info.IntelligentCreatures[i].Filter = petUpdate.Filter;
                        Player.Info.IntelligentCreatures[i].petMode = petUpdate.petMode;
                    }
                    else continue;
                }

                if (Player.CreatureSummoned)
                {
                    if (Player.SummonedCreatureType == petUpdate.PetType)
                        Player.UpdateSummonedCreature(petUpdate.PetType);
                }
            }
        }

        private void IntelligentCreaturePickup(global::Web_Mir2.Shared.Protocol.cs_IntelligentCreaturePickup p)
        {
            if (Stage != GameStage.Game) return;

            Player.IntelligentCreaturePickup(p.MouseMode, (p.Location).ToDrawingPoint());
        }

        private void AddFriend(global::Web_Mir2.Shared.Protocol.cs_AddFriend p)
        {
            if (Stage != GameStage.Game) return;

            Player.AddFriend(p.Name, p.Blocked);
        }

        private void RemoveFriend(global::Web_Mir2.Shared.Protocol.cs_RemoveFriend p)
        {
            if (Stage != GameStage.Game) return;

            Player.RemoveFriend(p.CharacterIndex);
        }

        private void AddMemo(global::Web_Mir2.Shared.Protocol.cs_AddMemo p)
        {
            if (Stage != GameStage.Game) return;

            Player.AddMemo(p.CharacterIndex, p.Memo);
        }
        private void GuildBuffUpdate(global::Web_Mir2.Shared.Protocol.cs_GuildBuffUpdate p)
        {
            if (Stage != GameStage.Game) return;
            Player.GuildBuffUpdate((byte)(p.Action),p.Id);
        }
        private void GameshopBuy(global::Web_Mir2.Shared.Protocol.cs_GameshopBuy p)
        {
            if (Stage != GameStage.Game) return;
            Player.GameshopBuy(p.GIndex, (byte)(p.Quantity), p.PType);
        }

        private void NPCConfirmInput(global::Web_Mir2.Shared.Protocol.cs_NPCConfirmInput p)
        {
            if (Stage != GameStage.Game) return;

            Player.NPCData["NPCInputStr"] = p.Value;

            if (p.NPCID == Envir.DefaultNPC.LoadedObjectID && Player.NPCObjectID == Envir.DefaultNPC.LoadedObjectID)
            {
                Player.CallDefaultNPC(p.PageName);
                return;
            }

            Player.CallNPC(Player.NPCObjectID, p.PageName);
        }

        public List<byte[]> Image = new List<byte[]>();
        
        private void ReportIssue(global::Web_Mir2.Shared.Protocol.cs_ReportIssue p)
        {
            if (Stage != GameStage.Game) return;

            return;

            // Image.Add(p.Image);

            // if (p.ImageChunk >= p.ImageSize)
            // {
            //     System.Drawing.Image image = Functions.ByteArrayToImage(Functions.CombineArray(Image));
            //     image.Save("Reported-" + Player.Name + "-" + DateTime.Now.ToString("yyMMddHHmmss") + ".jpg");
            //     Image.Clear();
            // }
        }
        private void GetRanking(global::Web_Mir2.Shared.Protocol.cs_GetRanking p)
        {
            if (Stage != GameStage.Game && Stage != GameStage.Observer) return;
            Envir.GetRanking(this, (byte)(p.RankType), p.RankIndex, p.OnlineOnly);
        }

        // 【门已移除】原 Opendoor(global::Web_Mir2.Shared.Protocol.cs_Opendoor) 处理删除。

        private void GetRentedItems()
        {
            if (Stage != GameStage.Game)
                return;

            Player.GetRentedItems();
        }

        private void ItemRentalRequest()
        {
            if (Stage != GameStage.Game)
                return;

            Player.ItemRentalRequest();
        }

        private void ItemRentalFee(global::Web_Mir2.Shared.Protocol.cs_ItemRentalFee p)
        {
            if (Stage != GameStage.Game)
                return;

            Player.SetItemRentalFee(p.Amount);
        }

        private void ItemRentalPeriod(global::Web_Mir2.Shared.Protocol.cs_ItemRentalPeriod p)
        {
            if (Stage != GameStage.Game)
                return;

            Player.SetItemRentalPeriodLength(p.Days);
        }

        private void DepositRentalItem(global::Web_Mir2.Shared.Protocol.cs_DepositRentalItem p)
        {
            if (Stage != GameStage.Game)
                return;

            Player.DepositRentalItem(p.From, p.To);
        }

        private void RetrieveRentalItem(global::Web_Mir2.Shared.Protocol.cs_RetrieveRentalItem p)
        {
            if (Stage != GameStage.Game)
                return;

            Player.RetrieveRentalItem(p.From, p.To);
        }

        private void CancelItemRental()
        {
            if (Stage != GameStage.Game)
                return;

            Player.CancelItemRental();
        }

        private void ItemRentalLockFee()
        {
            if (Stage != GameStage.Game)
                return;

            Player.ItemRentalLockFee();
        }

        private void ItemRentalLockItem()
        {
            if (Stage != GameStage.Game)
                return;

            Player.ItemRentalLockItem();
        }

        private void ConfirmItemRental()
        {
            if (Stage != GameStage.Game)
                return;

            Player.ConfirmItemRental();
        }

        // 物品配置表已完全由客户端本地 ItemInfo.json 提供，服务端不再下发配置包。
        // 保留签名是因为 CheckItem 等大量调用点还在传物品实例（实例数据走 RefreshInventory 等包）。
        public void CheckItemInfo(ItemInfoRunItem info, bool dontLoop = false)
        {
        }

        public void CheckItem(UserItem item)
        {
            CheckItemInfo(item.Info);

            for (int i = 0; i < item.Slots.Length; i++)
            {
                if (item.Slots[i] == null) continue;

                CheckItemInfo(item.Slots[i].Info);
            }
        }

        private void DeleteItem(global::Web_Mir2.Shared.Protocol.cs_DeleteItem p)
        {
            if (Stage != GameStage.Game) return;

            Player.DeleteItem(p.UniqueID, (ushort)(p.Count));
        }
    }

    public class MirConnectionLog {
        public string IPAddress = "";
        public List<long> AccountsMade = new List<long>();
        public List<long> CharactersMade = new List<long>();
    }
}
