using Client.MirControls;
namespace Client.MirScenes
{
    public sealed partial class GameScene : MirScene
    {
        public override void ProcessPacket(Packet p)
        {
            switch (p.Index)
            {
                case (short)ServerPacketIds.KeepAlive:
                    KeepAlive((global::Web_Mir2.Shared.Protocol.sc_KeepAlive)p);
                    break;
                case (short)ServerPacketIds.MapInformation: //MapInfo
                    MapInformation((global::Web_Mir2.Shared.Protocol.sc_MapInformation)p);
                    break;
                case (short)ServerPacketIds.NewMapInfo:
                    NewMapInfo((global::Web_Mir2.Shared.Protocol.sc_NewMapInfo)p);
                    break;
                case (short)ServerPacketIds.WorldMapSetup:
                    WorldMapSetup((global::Web_Mir2.Shared.Protocol.sc_WorldMapSetupInfo)p);
                    break;
                case (short)ServerPacketIds.SearchMapResult:
                    SearchMapResult((global::Web_Mir2.Shared.Protocol.sc_SearchMapResult)p);
                    break;
                case (short)ServerPacketIds.UserInformation:
                    UserInformation((global::Web_Mir2.Shared.Protocol.sc_UserInformation)p);
                    break;
                case (short)ServerPacketIds.UserSlotsRefresh:
                    UserSlotsRefresh((global::Web_Mir2.Shared.Protocol.sc_UserSlotsRefresh)p);
                    break;
                case (short)ServerPacketIds.UserLocation:
                    UserLocation((global::Web_Mir2.Shared.Protocol.sc_UserLocation)p);
                    break;
                case (short)ServerPacketIds.ObjectPlayer:
                    ObjectPlayer((global::Web_Mir2.Shared.Protocol.sc_ObjectPlayer)p);
                    break;
                case (short)ServerPacketIds.ObjectRemove:
                    ObjectRemove((global::Web_Mir2.Shared.Protocol.sc_ObjectRemove)p);
                    break;
                case (short)ServerPacketIds.ObjectTurn:
                    ObjectTurn((global::Web_Mir2.Shared.Protocol.sc_ObjectTurn)p);
                    break;
                case (short)ServerPacketIds.ObjectWalk:
                    ObjectWalk((global::Web_Mir2.Shared.Protocol.sc_ObjectWalk)p);
                    break;
                case (short)ServerPacketIds.ObjectRun:
                    ObjectRun((global::Web_Mir2.Shared.Protocol.sc_ObjectRun)p);
                    break;
                case (short)ServerPacketIds.Chat:
                    ReceiveChat((global::Web_Mir2.Shared.Protocol.sc_Chat)p);
                    break;
                case (short)ServerPacketIds.ObjectChat:
                    ObjectChat((global::Web_Mir2.Shared.Protocol.sc_ObjectChat)p);
                    break;
                case (short)ServerPacketIds.MoveItem:
                    MoveItem((global::Web_Mir2.Shared.Protocol.sc_MoveItem)p);
                    break;
                case (short)ServerPacketIds.RefreshInventory:
                    ApplyRefreshedInventory((global::Web_Mir2.Shared.Protocol.sc_RefreshInventory)p);
                    break;
                case (short)ServerPacketIds.EquipItem:
                    EquipItem((global::Web_Mir2.Shared.Protocol.sc_EquipItem)p);
                    break;
                case (short)ServerPacketIds.MergeItem:
                    MergeItem((global::Web_Mir2.Shared.Protocol.sc_MergeItem)p);
                    break;
                case (short)ServerPacketIds.RemoveItem:
                    RemoveItem((global::Web_Mir2.Shared.Protocol.sc_RemoveItem)p);
                    break;
                case (short)ServerPacketIds.RemoveSlotItem:
                    RemoveSlotItem((global::Web_Mir2.Shared.Protocol.sc_RemoveSlotItem)p);
                    break;
                case (short)ServerPacketIds.TakeBackItem:
                    TakeBackItem((global::Web_Mir2.Shared.Protocol.sc_TakeBackItem)p);
                    break;
                case (short)ServerPacketIds.StoreItem:
                    StoreItem((global::Web_Mir2.Shared.Protocol.sc_StoreItem)p);
                    break;
                case (short)ServerPacketIds.DepositRefineItem:
                    DepositRefineItem((global::Web_Mir2.Shared.Protocol.sc_DepositRefineItem)p);
                    break;
                case (short)ServerPacketIds.RetrieveRefineItem:
                    RetrieveRefineItem((global::Web_Mir2.Shared.Protocol.sc_RetrieveRefineItem)p);
                    break;
                case (short)ServerPacketIds.RefineCancel:
                    RefineCancel((global::Web_Mir2.Shared.Protocol.sc_RefineCancel)p);
                    break;
                case (short)ServerPacketIds.RefineItem:
                    RefineItem((global::Web_Mir2.Shared.Protocol.sc_RefineItem)p);
                    break;
                case (short)ServerPacketIds.DepositTradeItem:
                    DepositTradeItem((global::Web_Mir2.Shared.Protocol.sc_DepositTradeItem)p);
                    break;
                case (short)ServerPacketIds.RetrieveTradeItem:
                    RetrieveTradeItem((global::Web_Mir2.Shared.Protocol.sc_RetrieveTradeItem)p);
                    break;
                case (short)ServerPacketIds.SplitItem:
                    SplitItem((global::Web_Mir2.Shared.Protocol.sc_SplitItem)p);
                    break;
                case (short)ServerPacketIds.SplitItem1:
                    SplitItem1((global::Web_Mir2.Shared.Protocol.sc_SplitItem1)p);
                    break;
                case (short)ServerPacketIds.UseItem:
                    UseItem((global::Web_Mir2.Shared.Protocol.sc_UseItem)p);
                    break;
                case (short)ServerPacketIds.DropItem:
                    DropItem((global::Web_Mir2.Shared.Protocol.sc_DropItem)p);
                    break;
                case (short)ServerPacketIds.PlayerUpdate:
                    PlayerUpdate((global::Web_Mir2.Shared.Protocol.sc_PlayerUpdate)p);
                    break;
                case (short)ServerPacketIds.PlayerInspect:
                    PlayerInspect((global::Web_Mir2.Shared.Protocol.sc_PlayerInspect)p);
                    break;
                case (short)ServerPacketIds.LogOutSuccess:
                    LogOutSuccess((global::Web_Mir2.Shared.Protocol.sc_LogOutSuccess)p);
                    break;
                case (short)ServerPacketIds.LogOutFailed:
                    LogOutFailed((global::Web_Mir2.Shared.Protocol.sc_LogOutFailed)p);
                    break;
                case (short)ServerPacketIds.ReturnToLogin:
                    ReturnToLogin((global::Web_Mir2.Shared.Protocol.sc_ReturnToLogin)p);
                    break;
                case (short)ServerPacketIds.ChangeAMode:
                    ChangeAMode((global::Web_Mir2.Shared.Protocol.sc_ChangeAMode)p);
                    break;
                case (short)ServerPacketIds.ChangePMode:
                    ChangePMode((global::Web_Mir2.Shared.Protocol.sc_ChangePMode)p);
                    break;
                case (short)ServerPacketIds.ObjectItem:
                    ObjectItem((global::Web_Mir2.Shared.Protocol.sc_ObjectItem)p);
                    break;
                case (short)ServerPacketIds.ObjectGold:
                    ObjectGold((global::Web_Mir2.Shared.Protocol.sc_ObjectGold)p);
                    break;
                case (short)ServerPacketIds.GainedItem:
                    GainedItem((global::Web_Mir2.Shared.Protocol.sc_GainedItem)p);
                    break;
                case (short)ServerPacketIds.GainedGold:
                    GainedGold((global::Web_Mir2.Shared.Protocol.sc_GainedGold)p);
                    break;
                case (short)ServerPacketIds.LoseGold:
                    LoseGold((global::Web_Mir2.Shared.Protocol.sc_LoseGold)p);
                    break;
                case (short)ServerPacketIds.GainedCredit:
                    GainedCredit((global::Web_Mir2.Shared.Protocol.sc_GainedCredit)p);
                    break;
                case (short)ServerPacketIds.LoseCredit:
                    LoseCredit((global::Web_Mir2.Shared.Protocol.sc_LoseCredit)p);
                    break;
                case (short)ServerPacketIds.GainedLegendCoin:
                    GainedLegendCoin((global::Web_Mir2.Shared.Protocol.sc_GainedLegendCoin)p);
                    break;
                case (short)ServerPacketIds.LoseLegendCoin:
                    LoseLegendCoin((global::Web_Mir2.Shared.Protocol.sc_LoseLegendCoin)p);
                    break;
                case (short)ServerPacketIds.ObjectMonster:
                    ObjectMonster((global::Web_Mir2.Shared.Protocol.sc_ObjectMonster)p);
                    break;
                case (short)ServerPacketIds.ObjectAttack:
                    ObjectAttack((global::Web_Mir2.Shared.Protocol.sc_ObjectAttack)p);
                    break;
                case (short)ServerPacketIds.Struck:
                    Struck((global::Web_Mir2.Shared.Protocol.sc_Struck)p);
                    break;
                case (short)ServerPacketIds.DamageIndicator:
                    DamageIndicator((global::Web_Mir2.Shared.Protocol.sc_DamageIndicator)p);
                    break;
                case (short)ServerPacketIds.ObjectStruck:
                    ObjectStruck((global::Web_Mir2.Shared.Protocol.sc_ObjectStruck)p);
                    break;
                case (short)ServerPacketIds.DuraChanged:
                    DuraChanged((global::Web_Mir2.Shared.Protocol.sc_DuraChanged)p);
                    break;
                case (short)ServerPacketIds.HealthChanged:
                    HealthChanged((global::Web_Mir2.Shared.Protocol.sc_HealthChanged)p);
                    break;
                case (short)ServerPacketIds.DeleteItem:
                    DeleteItem((global::Web_Mir2.Shared.Protocol.sc_DeleteItem)p);
                    break;
                case (short)ServerPacketIds.Death:
                    Death((global::Web_Mir2.Shared.Protocol.sc_Death)p);
                    break;
                case (short)ServerPacketIds.ObjectDied:
                    ObjectDied((global::Web_Mir2.Shared.Protocol.sc_ObjectDied)p);
                    break;
                case (short)ServerPacketIds.ColourChanged:
                    ColourChanged((global::Web_Mir2.Shared.Protocol.sc_ColourChanged)p);
                    break;
                case (short)ServerPacketIds.ObjectColourChanged:
                    ObjectColourChanged((global::Web_Mir2.Shared.Protocol.sc_ObjectColourChanged)p);
                    break;
                case (short)ServerPacketIds.ObjectGuildNameChanged:
                    ObjectGuildNameChanged((global::Web_Mir2.Shared.Protocol.sc_ObjectGuildNameChanged)p);
                    break;
                case (short)ServerPacketIds.GainExperience:
                    GainExperience((global::Web_Mir2.Shared.Protocol.sc_GainExperience)p);
                    break;
                case (short)ServerPacketIds.LevelChanged:
                    LevelChanged((global::Web_Mir2.Shared.Protocol.sc_LevelChanged)p);
                    break;
                case (short)ServerPacketIds.ObjectLeveled:
                    ObjectLeveled((global::Web_Mir2.Shared.Protocol.sc_ObjectLeveled)p);
                    break;
                case (short)ServerPacketIds.ObjectHarvest:
                    ObjectHarvest((global::Web_Mir2.Shared.Protocol.sc_ObjectHarvest)p);
                    break;
                case (short)ServerPacketIds.ObjectHarvested:
                    ObjectHarvested((global::Web_Mir2.Shared.Protocol.sc_ObjectHarvested)p);
                    break;
                case (short)ServerPacketIds.ObjectNpc:
                    ObjectNPC((global::Web_Mir2.Shared.Protocol.sc_ObjectNPC)p);
                    break;
                case (short)ServerPacketIds.NPCResponse:
                    NPCResponse((global::Web_Mir2.Shared.Protocol.sc_NPCResponse)p);
                    break;
                case (short)ServerPacketIds.ObjectHide:
                    ObjectHide((global::Web_Mir2.Shared.Protocol.sc_ObjectHide)p);
                    break;
                case (short)ServerPacketIds.ObjectShow:
                    ObjectShow((global::Web_Mir2.Shared.Protocol.sc_ObjectShow)p);
                    break;
                case (short)ServerPacketIds.Poisoned:
                    Poisoned((global::Web_Mir2.Shared.Protocol.sc_Poisoned)p);
                    break;
                case (short)ServerPacketIds.ObjectPoisoned:
                    ObjectPoisoned((global::Web_Mir2.Shared.Protocol.sc_ObjectPoisoned)p);
                    break;
                case (short)ServerPacketIds.MapChanged:
                    MapChanged((global::Web_Mir2.Shared.Protocol.sc_MapChanged)p);
                    break;
                case (short)ServerPacketIds.ObjectTeleportOut:
                    ObjectTeleportOut((global::Web_Mir2.Shared.Protocol.sc_ObjectTeleportOut)p);
                    break;
                case (short)ServerPacketIds.ObjectTeleportIn:
                    ObjectTeleportIn((global::Web_Mir2.Shared.Protocol.sc_ObjectTeleportIn)p);
                    break;
                case (short)ServerPacketIds.TeleportIn:
                    TeleportIn();
                    break;
                case (short)ServerPacketIds.NPCGoods:
                    NPCGoods((global::Web_Mir2.Shared.Protocol.sc_NPCGoods)p);
                    break;
                case (short)ServerPacketIds.NPCSell:
                    NPCSell();
                    break;
                case (short)ServerPacketIds.NPCRepair:
                    NPCRepair((global::Web_Mir2.Shared.Protocol.sc_NPCRepair)p);
                    break;
                case (short)ServerPacketIds.NPCSRepair:
                    NPCSRepair((global::Web_Mir2.Shared.Protocol.sc_NPCSRepair)p);
                    break;
                case (short)ServerPacketIds.NPCRefine:
                    NPCRefine((global::Web_Mir2.Shared.Protocol.sc_NPCRefine)p);
                    break;
                case (short)ServerPacketIds.NPCCheckRefine:
                    NPCCheckRefine((global::Web_Mir2.Shared.Protocol.sc_NPCCheckRefine)p);
                    break;
                case (short)ServerPacketIds.NPCCollectRefine:
                    NPCCollectRefine((global::Web_Mir2.Shared.Protocol.sc_NPCCollectRefine)p);
                    break;
                case (short)ServerPacketIds.NPCReplaceWedRing:
                    NPCReplaceWedRing((global::Web_Mir2.Shared.Protocol.sc_NPCReplaceWedRing)p);
                    break;
                case (short)ServerPacketIds.NPCStorage:
                    NPCStorage();
                    break;
                case (short)ServerPacketIds.StorageUnlockResult:
                    StorageUnlockResult((global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult)p);
                    break;
                case (short)ServerPacketIds.StoragePasswordResult:
                    StoragePasswordResult((global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult)p);
                    break;
                case (short)ServerPacketIds.NPCRequestInput:
                    NPCRequestInput((global::Web_Mir2.Shared.Protocol.sc_NPCRequestInput)p);
                    break;
                case (short)ServerPacketIds.SellItem:
                    SellItem((global::Web_Mir2.Shared.Protocol.sc_SellItem)p);
                    break;
                case (short)ServerPacketIds.CraftItem:
                    CraftItem((global::Web_Mir2.Shared.Protocol.sc_CraftItem)p);
                    break;
                case (short)ServerPacketIds.RepairItem:
                    RepairItem((global::Web_Mir2.Shared.Protocol.sc_RepairItem)p);
                    break;
                case (short)ServerPacketIds.ItemRepaired:
                    ItemRepaired((global::Web_Mir2.Shared.Protocol.sc_ItemRepaired)p);
                    break;
                case (short)ServerPacketIds.ItemSlotSizeChanged:
                    ItemSlotSizeChanged((global::Web_Mir2.Shared.Protocol.sc_ItemSlotSizeChanged)p);
                    break;
                case (short)ServerPacketIds.ItemSealChanged:
                    ItemSealChanged((global::Web_Mir2.Shared.Protocol.sc_ItemSealChanged)p);
                    break;
                case (short)ServerPacketIds.NewMagic:
                    NewMagic((global::Web_Mir2.Shared.Protocol.sc_NewMagic)p);
                    break;
                case (short)ServerPacketIds.MagicLeveled:
                    MagicLeveled((global::Web_Mir2.Shared.Protocol.sc_MagicLeveled)p);
                    break;
                case (short)ServerPacketIds.Magic:
                    Magic((global::Web_Mir2.Shared.Protocol.sc_Magic)p);
                    break;
                case (short)ServerPacketIds.MagicDelay:
                    MagicDelay((global::Web_Mir2.Shared.Protocol.sc_MagicDelay)p);
                    break;
                case (short)ServerPacketIds.MagicCast:
                    MagicCast((global::Web_Mir2.Shared.Protocol.sc_MagicCast)p);
                    break;
                case (short)ServerPacketIds.ObjectMagic:
                    ObjectMagic((global::Web_Mir2.Shared.Protocol.sc_ObjectMagic)p);
                    break;
                case (short)ServerPacketIds.ObjectProjectile:
                    ObjectProjectile((global::Web_Mir2.Shared.Protocol.sc_ObjectProjectile)p);
                    break;
                case (short)ServerPacketIds.ObjectEffect:
                    ObjectEffect((global::Web_Mir2.Shared.Protocol.sc_ObjectEffect)p);
                    break;
                case (short)ServerPacketIds.RangeAttack:
                    RangeAttack((global::Web_Mir2.Shared.Protocol.sc_RangeAttack)p);
                    break;
                case (short)ServerPacketIds.Pushed:
                    Pushed((global::Web_Mir2.Shared.Protocol.sc_Pushed)p);
                    break;
                case (short)ServerPacketIds.ObjectPushed:
                    ObjectPushed((global::Web_Mir2.Shared.Protocol.sc_ObjectPushed)p);
                    break;
                case (short)ServerPacketIds.ObjectName:
                    ObjectName((global::Web_Mir2.Shared.Protocol.sc_ObjectName)p);
                    break;
                case (short)ServerPacketIds.UserStorage:
                    UserStorage((global::Web_Mir2.Shared.Protocol.sc_UserStorage)p);
                    break;
                case (short)ServerPacketIds.SwitchGroup:
                    SwitchGroup((global::Web_Mir2.Shared.Protocol.sc_SwitchGroup)p);
                    break;
                case (short)ServerPacketIds.DeleteGroup:
                    DeleteGroup();
                    break;
                case (short)ServerPacketIds.DeleteMember:
                    DeleteMember((global::Web_Mir2.Shared.Protocol.sc_DeleteMember)p);
                    break;
                case (short)ServerPacketIds.GroupInvite:
                    GroupInvite((global::Web_Mir2.Shared.Protocol.sc_GroupInvite)p);
                    break;
                case (short)ServerPacketIds.AddMember:
                    AddMember((global::Web_Mir2.Shared.Protocol.sc_AddMember)p);
                    break;
                case (short)ServerPacketIds.GroupMembersMap:
                    GroupMembersMap((global::Web_Mir2.Shared.Protocol.sc_GroupMembersMap)p);
                    break;
                case (short)ServerPacketIds.SendMemberLocation:
                    SendMemberLocation((global::Web_Mir2.Shared.Protocol.sc_SendMemberLocation)p);
                    break;
                case (short)ServerPacketIds.Revived:
                    Revived();
                    break;
                case (short)ServerPacketIds.ObjectRevived:
                    ObjectRevived((global::Web_Mir2.Shared.Protocol.sc_ObjectRevived)p);
                    break;
                case (short)ServerPacketIds.SpellToggle:
                    SpellToggle((global::Web_Mir2.Shared.Protocol.sc_SpellToggle)p);
                    break;
                case (short)ServerPacketIds.ObjectHealth:
                    ObjectHealth((global::Web_Mir2.Shared.Protocol.sc_ObjectHealth)p);
                    break;
                case (short)ServerPacketIds.ObjectMana:
                    ObjectMana((global::Web_Mir2.Shared.Protocol.sc_ObjectMana)p);
                    break;
                case (short)ServerPacketIds.MapEffect:
                    MapEffect((global::Web_Mir2.Shared.Protocol.sc_MapEffect)p);
                    break;
                case (short)ServerPacketIds.AllowObserve:
                    AllowObserve = ((global::Web_Mir2.Shared.Protocol.sc_AllowObserve)p).Allow;
                    break;
                case (short)ServerPacketIds.ObjectRangeAttack:
                    ObjectRangeAttack((global::Web_Mir2.Shared.Protocol.sc_ObjectRangeAttack)p);
                    break;
                case (short)ServerPacketIds.AddBuff:
                    AddBuff((global::Web_Mir2.Shared.Protocol.sc_AddBuff)p);
                    break;
                case (short)ServerPacketIds.RemoveBuff:
                    RemoveBuff((global::Web_Mir2.Shared.Protocol.sc_RemoveBuff)p);
                    break;
                case (short)ServerPacketIds.PauseBuff:
                    PauseBuff((global::Web_Mir2.Shared.Protocol.sc_PauseBuff)p);
                    break;
                case (short)ServerPacketIds.ObjectHidden:
                    ObjectHidden((global::Web_Mir2.Shared.Protocol.sc_ObjectHidden)p);
                    break;
                case (short)ServerPacketIds.RefreshItem:
                    RefreshItem((global::Web_Mir2.Shared.Protocol.sc_RefreshItem)p);
                    break;
                case (short)ServerPacketIds.ObjectSpell:
                    ObjectSpell((global::Web_Mir2.Shared.Protocol.sc_ObjectSpell)p);
                    break;
                case (short)ServerPacketIds.UserDash:
                    UserDash((global::Web_Mir2.Shared.Protocol.sc_UserDash)p);
                    break;
                case (short)ServerPacketIds.ObjectDash:
                    ObjectDash((global::Web_Mir2.Shared.Protocol.sc_ObjectDash)p);
                    break;
                case (short)ServerPacketIds.UserDashFail:
                    UserDashFail((global::Web_Mir2.Shared.Protocol.sc_UserDashFail)p);
                    break;
                case (short)ServerPacketIds.ObjectDashFail:
                    ObjectDashFail((global::Web_Mir2.Shared.Protocol.sc_ObjectDashFail)p);
                    break;
                case (short)ServerPacketIds.NPCConsign:
                    NPCConsign();
                    break;
                case (short)ServerPacketIds.NPCMarket:
                    NPCMarket((global::Web_Mir2.Shared.Protocol.sc_NPCMarket)p);
                    break;
                case (short)ServerPacketIds.NPCMarketPage:
                    NPCMarketPage((global::Web_Mir2.Shared.Protocol.sc_NPCMarketPage)p);
                    break;
                case (short)ServerPacketIds.ConsignItem:
                    ConsignItem((global::Web_Mir2.Shared.Protocol.sc_ConsignItem)p);
                    break;
                case (short)ServerPacketIds.MarketFail:
                    MarketFail((global::Web_Mir2.Shared.Protocol.sc_MarketFail)p);
                    break;
                case (short)ServerPacketIds.MarketSuccess:
                    MarketSuccess((global::Web_Mir2.Shared.Protocol.sc_MarketSuccess)p);
                    break;
                case (short)ServerPacketIds.ObjectSitDown:
                    ObjectSitDown((global::Web_Mir2.Shared.Protocol.sc_ObjectSitDown)p);
                    break;
                case (short)ServerPacketIds.InTrapRock:
                    global::Web_Mir2.Shared.Protocol.sc_InTrapRock packetdata = (global::Web_Mir2.Shared.Protocol.sc_InTrapRock)p;
                    User.InTrapRock = packetdata.Trapped;
                    break;
                case (short)ServerPacketIds.RemoveMagic:
                    RemoveMagic((global::Web_Mir2.Shared.Protocol.sc_RemoveMagic)p);
                    break;
                case (short)ServerPacketIds.BaseStatsInfo:
                    BaseStatsInfo((global::Web_Mir2.Shared.Protocol.sc_BaseStatsInfo)p);
                    break;
                case (short)ServerPacketIds.UserName:
                    UserName((global::Web_Mir2.Shared.Protocol.sc_UserName)p);
                    break;
                case (short)ServerPacketIds.ChatItemStats:
                    ChatItemStats((global::Web_Mir2.Shared.Protocol.sc_ChatItemStats)p);
                    break;
                case (short)ServerPacketIds.GuildInvite:
                    GuildInvite((global::Web_Mir2.Shared.Protocol.sc_GuildInvite)p);
                    break;
                case (short)ServerPacketIds.GuildMemberChange:
                    GuildMemberChange((global::Web_Mir2.Shared.Protocol.sc_GuildMemberChange)p);
                    break;
                case (short)ServerPacketIds.GuildNoticeChange:
                    GuildNoticeChange((global::Web_Mir2.Shared.Protocol.sc_GuildNoticeChange)p);
                    break;
                case (short)ServerPacketIds.GuildStatus:
                    GuildStatus((global::Web_Mir2.Shared.Protocol.sc_GuildStatus)p);
                    break;
                case (short)ServerPacketIds.GuildExpGain:
                    GuildExpGain((global::Web_Mir2.Shared.Protocol.sc_GuildExpGain)p);
                    break;
                case (short)ServerPacketIds.GuildNameRequest:
                    GuildNameRequest((global::Web_Mir2.Shared.Protocol.sc_GuildNameRequest)p);
                    break;
                case (short)ServerPacketIds.GuildStorageGoldChange:
                    GuildStorageGoldChange((global::Web_Mir2.Shared.Protocol.sc_GuildStorageGoldChange)p);
                    break;
                case (short)ServerPacketIds.GuildStorageItemChange:
                    GuildStorageItemChange((global::Web_Mir2.Shared.Protocol.sc_GuildStorageItemChange)p);
                    break;
                case (short)ServerPacketIds.GuildStorageList:
                    GuildStorageList((global::Web_Mir2.Shared.Protocol.sc_GuildStorageList)p);
                    break;
                case (short)ServerPacketIds.GuildRequestWar:
                    GuildRequestWar((global::Web_Mir2.Shared.Protocol.sc_GuildRequestWar)p);
                    break;
                case (short)ServerPacketIds.DefaultNPC:
                    DefaultNPC((global::Web_Mir2.Shared.Protocol.sc_DefaultNPC)p);
                    break;
                case (short)ServerPacketIds.NPCUpdate:
                    NPCUpdate((global::Web_Mir2.Shared.Protocol.sc_NPCUpdate)p);
                    break;
                case (short)ServerPacketIds.NPCImageUpdate:
                    NPCImageUpdate((global::Web_Mir2.Shared.Protocol.sc_NPCImageUpdate)p);
                    break;
                case (short)ServerPacketIds.MarriageRequest:
                    MarriageRequest((global::Web_Mir2.Shared.Protocol.sc_MarriageRequest)p);
                    break;
                case (short)ServerPacketIds.DivorceRequest:
                    DivorceRequest((global::Web_Mir2.Shared.Protocol.sc_DivorceRequest)p);
                    break;
                case (short)ServerPacketIds.MentorRequest:
                    MentorRequest((global::Web_Mir2.Shared.Protocol.sc_MentorRequest)p);
                    break;
                case (short)ServerPacketIds.TradeRequest:
                    TradeRequest((global::Web_Mir2.Shared.Protocol.sc_TradeRequest)p);
                    break;
                case (short)ServerPacketIds.TradeAccept:
                    TradeAccept((global::Web_Mir2.Shared.Protocol.sc_TradeAccept)p);
                    break;
                case (short)ServerPacketIds.TradeGold:
                    TradeGold((global::Web_Mir2.Shared.Protocol.sc_TradeGold)p);
                    break;
                case (short)ServerPacketIds.TradeItem:
                    TradeItem((global::Web_Mir2.Shared.Protocol.sc_TradeItem)p);
                    break;
                case (short)ServerPacketIds.TradeConfirm:
                    TradeConfirm();
                    break;
                case (short)ServerPacketIds.TradeCancel:
                    TradeCancel((global::Web_Mir2.Shared.Protocol.sc_TradeCancel)p);
                    break;
                case (short)ServerPacketIds.MountUpdate:
                    MountUpdate((global::Web_Mir2.Shared.Protocol.sc_MountUpdate)p);
                    break;
                case (short)ServerPacketIds.TransformUpdate:
                    TransformUpdate((global::Web_Mir2.Shared.Protocol.sc_TransformUpdate)p);
                    break;
                case (short)ServerPacketIds.EquipSlotItem:
                    EquipSlotItem((global::Web_Mir2.Shared.Protocol.sc_EquipSlotItem)p);
                    break;
                case (short)ServerPacketIds.FishingUpdate:
                    FishingUpdate((global::Web_Mir2.Shared.Protocol.sc_FishingUpdate)p);
                    break;
                case (short)ServerPacketIds.ChangeQuest:
                    ChangeQuest((global::Web_Mir2.Shared.Protocol.sc_ChangeQuest)p);
                    break;
                case (short)ServerPacketIds.GainedQuestItem:
                    GainedQuestItem((global::Web_Mir2.Shared.Protocol.sc_GainedQuestItem)p);
                    break;
                case (short)ServerPacketIds.DeleteQuestItem:
                    DeleteQuestItem((global::Web_Mir2.Shared.Protocol.sc_DeleteQuestItem)p);
                    break;
                case (short)ServerPacketIds.CancelReincarnation:
                    User.ReincarnationStopTime = 0;
                    break;
                case (short)ServerPacketIds.RequestReincarnation:
                    if (!User.Dead) return;
                    RequestReincarnation();
                    break;
                case (short)ServerPacketIds.UserBackStep:
                    UserBackStep((global::Web_Mir2.Shared.Protocol.sc_UserBackStep)p);
                    break;
                case (short)ServerPacketIds.ObjectBackStep:
                    ObjectBackStep((global::Web_Mir2.Shared.Protocol.sc_ObjectBackStep)p);
                    break;
                case (short)ServerPacketIds.UserDashAttack:
                    UserDashAttack((global::Web_Mir2.Shared.Protocol.sc_UserDashAttack)p);
                    break;
                case (short)ServerPacketIds.ObjectDashAttack:
                    ObjectDashAttack((global::Web_Mir2.Shared.Protocol.sc_ObjectDashAttack)p);
                    break;
                case (short)ServerPacketIds.UserAttackMove://Warrior Skill - SlashingBurst
                    UserAttackMove((global::Web_Mir2.Shared.Protocol.sc_UserAttackMove)p);
                    break;
                case (short)ServerPacketIds.CombineItem:
                    CombineItem((global::Web_Mir2.Shared.Protocol.sc_CombineItem)p);
                    break;
                case (short)ServerPacketIds.ItemUpgraded:
                    ItemUpgraded((global::Web_Mir2.Shared.Protocol.sc_ItemUpgraded)p);
                    break;
                case (short)ServerPacketIds.SetConcentration:
                    SetConcentration((global::Web_Mir2.Shared.Protocol.sc_SetConcentration)p);
                    break;
                case (short)ServerPacketIds.SetElemental:
                    SetElemental((global::Web_Mir2.Shared.Protocol.sc_SetElemental)p);
                    break;
                case (short)ServerPacketIds.RemoveDelayedExplosion:
                    RemoveDelayedExplosion((global::Web_Mir2.Shared.Protocol.sc_RemoveDelayedExplosion)p);
                    break;
                case (short)ServerPacketIds.ObjectDeco:
                    ObjectDeco((global::Web_Mir2.Shared.Protocol.sc_ObjectDeco)p);
                    break;
                case (short)ServerPacketIds.ObjectSneaking:
                    ObjectSneaking((global::Web_Mir2.Shared.Protocol.sc_ObjectSneaking)p);
                    break;
                case (short)ServerPacketIds.ObjectLevelEffects:
                    ObjectLevelEffects((global::Web_Mir2.Shared.Protocol.sc_ObjectLevelEffects)p);
                    break;
                case (short)ServerPacketIds.SetBindingShot:
                    SetBindingShot((global::Web_Mir2.Shared.Protocol.sc_SetBindingShot)p);
                    break;
                case (short)ServerPacketIds.SendOutputMessage:
                    SendOutputMessage((global::Web_Mir2.Shared.Protocol.sc_SendOutputMessage)p);
                    break;
                case (short)ServerPacketIds.NPCAwakening:
                    NPCAwakening();
                    break;
                case (short)ServerPacketIds.NPCDisassemble:
                    NPCDisassemble();
                    break;
                case (short)ServerPacketIds.NPCDowngrade:
                    NPCDowngrade();
                    break;
                case (short)ServerPacketIds.NPCReset:
                    NPCReset();
                    break;
                case (short)ServerPacketIds.AwakeningNeedMaterials:
                    AwakeningNeedMaterials((global::Web_Mir2.Shared.Protocol.sc_AwakeningNeedMaterials)p);
                    break;
                case (short)ServerPacketIds.AwakeningLockedItem:
                    AwakeningLockedItem((global::Web_Mir2.Shared.Protocol.sc_AwakeningLockedItem)p);
                    break;
                case (short)ServerPacketIds.Awakening:
                    Awakening((global::Web_Mir2.Shared.Protocol.sc_Awakening)p);
                    break;
                case (short)ServerPacketIds.ReceiveMail:
                    ReceiveMail((global::Web_Mir2.Shared.Protocol.sc_ReceiveMail)p);
                    break;
                case (short)ServerPacketIds.MailLockedItem:
                    MailLockedItem((global::Web_Mir2.Shared.Protocol.sc_MailLockedItem)p);
                    break;
                case (short)ServerPacketIds.MailSent:
                    MailSent((global::Web_Mir2.Shared.Protocol.sc_MailSent)p);
                    break;
                case (short)ServerPacketIds.MailSendRequest:
                    MailSendRequest((global::Web_Mir2.Shared.Protocol.sc_MailSendRequest)p);
                    break;
                case (short)ServerPacketIds.ParcelCollected:
                    ParcelCollected((global::Web_Mir2.Shared.Protocol.sc_ParcelCollected)p);
                    break;
                case (short)ServerPacketIds.MailCost:
                    MailCost((global::Web_Mir2.Shared.Protocol.sc_MailCost)p);
                    break;
                case (short)ServerPacketIds.ResizeInventory:
                    ResizeInventory((global::Web_Mir2.Shared.Protocol.sc_ResizeInventory)p);
                    break;
                case (short)ServerPacketIds.ResizeStorage:
                    ResizeStorage((global::Web_Mir2.Shared.Protocol.sc_ResizeStorage)p);
                    break;
                case (short)ServerPacketIds.NewIntelligentCreature:
                    NewIntelligentCreature((global::Web_Mir2.Shared.Protocol.sc_NewIntelligentCreature)p);
                    break;
                case (short)ServerPacketIds.UpdateIntelligentCreatureList:
                    UpdateIntelligentCreatureList((global::Web_Mir2.Shared.Protocol.sc_UpdateIntelligentCreatureList)p);
                    break;
                case (short)ServerPacketIds.IntelligentCreatureEnableRename:
                    IntelligentCreatureEnableRename((global::Web_Mir2.Shared.Protocol.sc_IntelligentCreatureEnableRename)p);
                    break;
                case (short)ServerPacketIds.IntelligentCreaturePickup:
                    IntelligentCreaturePickup((global::Web_Mir2.Shared.Protocol.sc_IntelligentCreaturePickup)p);
                    break;
                case (short)ServerPacketIds.NPCPearlGoods:
                    NPCPearlGoods((global::Web_Mir2.Shared.Protocol.sc_NPCPearlGoods)p);
                    break;
                case (short)ServerPacketIds.FriendUpdate:
                    FriendUpdate((global::Web_Mir2.Shared.Protocol.sc_FriendUpdate)p);
                    break;
                case (short)ServerPacketIds.LoverUpdate:
                    LoverUpdate((global::Web_Mir2.Shared.Protocol.sc_LoverUpdate)p);
                    break;
                case (short)ServerPacketIds.MentorUpdate:
                    MentorUpdate((global::Web_Mir2.Shared.Protocol.sc_MentorUpdate)p);
                    break;
                case (short)ServerPacketIds.GuildBuffList:
                    GuildBuffList((global::Web_Mir2.Shared.Protocol.sc_GuildBuffList)p);
                    break;
                case (short)ServerPacketIds.GameShopInfo:
                    GameShopUpdate((global::Web_Mir2.Shared.Protocol.sc_GameShopInfo)p);
                    break;
                case (short)ServerPacketIds.GameShopStock:
                    GameShopStock((global::Web_Mir2.Shared.Protocol.sc_GameShopStock)p);
                    break;
                case (short)ServerPacketIds.Rankings:
                    Rankings((global::Web_Mir2.Shared.Protocol.sc_Rankings)p);
                    break;
                case (short)ServerPacketIds.Opendoor:
                    Opendoor((global::Web_Mir2.Shared.Protocol.sc_Opendoor)p);
                    break;
                case (short)ServerPacketIds.GetRentedItems:
                    RentedItems((global::Web_Mir2.Shared.Protocol.sc_GetRentedItems)p);
                    break;
                case (short)ServerPacketIds.ItemRentalRequest:
                    ItemRentalRequest((global::Web_Mir2.Shared.Protocol.sc_ItemRentalRequest)p);
                    break;
                case (short)ServerPacketIds.ItemRentalFee:
                    ItemRentalFee((global::Web_Mir2.Shared.Protocol.sc_ItemRentalFee)p);
                    break;
                case (short)ServerPacketIds.ItemRentalPeriod:
                    ItemRentalPeriod((global::Web_Mir2.Shared.Protocol.sc_ItemRentalPeriod)p);
                    break;
                case (short)ServerPacketIds.DepositRentalItem:
                    DepositRentalItem((global::Web_Mir2.Shared.Protocol.sc_DepositRentalItem)p);
                    break;
                case (short)ServerPacketIds.RetrieveRentalItem:
                    RetrieveRentalItem((global::Web_Mir2.Shared.Protocol.sc_RetrieveRentalItem)p);
                    break;
                case (short)ServerPacketIds.UpdateRentalItem:
                    UpdateRentalItem((global::Web_Mir2.Shared.Protocol.sc_UpdateRentalItem)p);
                    break;
                case (short)ServerPacketIds.CancelItemRental:
                    CancelItemRental((global::Web_Mir2.Shared.Protocol.sc_CancelItemRental)p);
                    break;
                case (short)ServerPacketIds.ItemRentalLock:
                    ItemRentalLock((global::Web_Mir2.Shared.Protocol.sc_ItemRentalLock)p);
                    break;
                case (short)ServerPacketIds.ItemRentalPartnerLock:
                    ItemRentalPartnerLock((global::Web_Mir2.Shared.Protocol.sc_ItemRentalPartnerLock)p);
                    break;
                case (short)ServerPacketIds.CanConfirmItemRental:
                    CanConfirmItemRental((global::Web_Mir2.Shared.Protocol.sc_CanConfirmItemRental)p);
                    break;
                case (short)ServerPacketIds.ConfirmItemRental:
                    ConfirmItemRental((global::Web_Mir2.Shared.Protocol.sc_ConfirmItemRental)p);
                    break;
                case (short)ServerPacketIds.OpenBrowser:
                    OpenBrowser((global::Web_Mir2.Shared.Protocol.sc_OpenBrowser)p);
                    break;
                case (short)ServerPacketIds.PlaySound:
                    PlaySound((global::Web_Mir2.Shared.Protocol.sc_PlaySound)p);
                    break;
                case (short)ServerPacketIds.SetTimer:
                    SetTimer((global::Web_Mir2.Shared.Protocol.sc_SetTimer)p);
                    break;
                case (short)ServerPacketIds.ExpireTimer:
                    ExpireTimer((global::Web_Mir2.Shared.Protocol.sc_ExpireTimer)p);
                    break;
                case (short)ServerPacketIds.UpdateNotice:
                    ShowWelcomeNotice((global::Web_Mir2.Shared.Protocol.sc_UpdateNotice)p);
                    break;
                case (short)ServerPacketIds.Roll:
                    Roll((global::Web_Mir2.Shared.Protocol.sc_Roll)p);
                    break;
                case (short)ServerPacketIds.SetCompass:
                    SetCompass((global::Web_Mir2.Shared.Protocol.sc_SetCompass)p);
                    break;
                case (short)ServerPacketIds.GuildTerritoryPage:
                    GuildTerritoryPage((global::Web_Mir2.Shared.Protocol.sc_GuildTerritoryPage)p);
                    break;
                case (short)ServerPacketIds.GMStatus:
                    GMStatus((global::Web_Mir2.Shared.Protocol.sc_GMStatus)p);
                    break;
                default:
                    base.ProcessPacket(p);
                    break;
            }
        }

        private void GMStatus(global::Web_Mir2.Shared.Protocol.sc_GMStatus p)
        {
            IsGM = p.IsGM;

            if (GmButton != null)
            {
                GmButton.Visible = IsGM;
            }

            if (!IsGM && GMDialog != null && GMDialog.Visible)
            {
                GMDialog.Hide();
            }
        }
    }
}