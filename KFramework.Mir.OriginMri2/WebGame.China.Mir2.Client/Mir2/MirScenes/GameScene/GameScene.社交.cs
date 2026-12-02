using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirScenes.Dialogs;
using Client.MirSounds;
using SlimDX;
using WebGame.Mir2.MonoGame.Client;
using Effect = Client.MirObjects.Effect;
namespace Client.MirScenes
{
    public sealed partial class GameScene : MirScene
    {
        private void SendOutputMessage(global::Web_Mir2.Shared.Protocol.sc_SendOutputMessage p)
        {
            OutputMessage(p.Message, (OutputMessageType)(p.Type));
        }

        private void NPCConsign()
        {
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.Consign;
            NPCDropDialog.Show();
        }
        private void NPCMarket(global::Web_Mir2.Shared.Protocol.sc_NPCMarket p)
        {
            for (int i = 0; i < p.Listings.Count; i++)
                Bind(ProtoBridge.FromProtoUserItem(p.Listings[i].Item));

            TrustMerchantDialog.Show();
            TrustMerchantDialog.UserMode = p.UserMode;
            TrustMerchantDialog.Listings = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(p.Listings, ProtoBridge.FromProtoClientAuction));
            TrustMerchantDialog.Page = 0;
            TrustMerchantDialog.PageCount = p.Pages;
            TrustMerchantDialog.UpdateInterface();
        }
        private void NPCMarketPage(global::Web_Mir2.Shared.Protocol.sc_NPCMarketPage p)
        {
            if (!TrustMerchantDialog.Visible) return;

            for (int i = 0; i < p.Listings.Count; i++)
                Bind(ProtoBridge.FromProtoUserItem(p.Listings[i].Item));

            TrustMerchantDialog.Listings.AddRange(System.Linq.Enumerable.Select(p.Listings, ProtoBridge.FromProtoClientAuction));
            TrustMerchantDialog.Page = (TrustMerchantDialog.Listings.Count - 1) / 10;
            TrustMerchantDialog.UpdateInterface();
        }
        private void ConsignItem(global::Web_Mir2.Shared.Protocol.sc_ConsignItem p)
        {
            MirItemCell cell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);

            if (cell == null) return;

            cell.Locked = false;

            if (!p.Success) return;

            cell.Item = null;

            User.RefreshStats();
        }
        private void MarketFail(global::Web_Mir2.Shared.Protocol.sc_MarketFail p)
        {
            TrustMerchantDialog.MarketTime = 0;
            switch (p.Reason)
            {
                case 0:
                    MirMessageBox.Show(LanguageMgr.Get("YouCannotUseTrustMerchantWhenDead"));
                    break;
                case 1:
                    MirMessageBox.Show(LanguageMgr.Get("YouCannotBuyFromTrustMerchantWithoutUsing"));
                    break;
                case 2:
                    MirMessageBox.Show(LanguageMgr.Get("ItemHasBeenSold"));
                    break;
                case 3:
                    MirMessageBox.Show(LanguageMgr.Get("ItemExpiredCannotBeBought"));
                    break;
                case 4:
                    MirMessageBox.Show(LanguageMgr.Get("LowGold"));
                    break;
                case 5:
                    MirMessageBox.Show(LanguageMgr.Get("NotEnoughWeightOrSpaceToBuyItem"));
                    break;
                case 6:
                    MirMessageBox.Show(LanguageMgr.Get("CannotBuyOwnItems"));
                    break;
                case 7:
                    MirMessageBox.Show(LanguageMgr.Get("TooFarFromTrustMerchant"));
                    break;
                case 8:
                    MirMessageBox.Show(LanguageMgr.Get("CannotHoldGoldForSale"));
                    break;
                case 9:
                    MirMessageBox.Show(LanguageMgr.Get("ItemNotMetMinimumBid"));
                    break;
                case 10:
                    MirMessageBox.Show(LanguageMgr.Get("AuctionAlreadyEndedForItem"));
                    break;
            }

        }
        private void MarketSuccess(global::Web_Mir2.Shared.Protocol.sc_MarketSuccess p)
        {
            TrustMerchantDialog.MarketTime = 0;
            MirMessageBox.Show(p.Message);
        }
        private void ObjectSitDown(global::Web_Mir2.Shared.Protocol.sc_ObjectSitDown p)
        {
            if (p.ObjectID == User.ObjectID) return;

            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob) && ob.Race == ObjectType.Monster)
            {
                ob.SitDown = p.Sitting;
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.SitDown, Direction = (MirDirection)(p.Direction), Location = (p.Location ).ToDrawingPoint()});
            }
        }

        private void BaseStatsInfo(global::Web_Mir2.Shared.Protocol.sc_BaseStatsInfo p)
        {
            User.CoreStats = ProtoBridge.FromProtoBaseStats(p.Stats);
            User.RefreshStats();
        }

        private void UserName(global::Web_Mir2.Shared.Protocol.sc_UserName p)
        {
            for (int i = 0; i < UserIdList.Count; i++)
                if (UserIdList[i].Id == p.Id)
                {
                    UserIdList[i].UserName = p.Name;
                    break;
                }
            DisposeItemLabel();
            HoverItem = null;
        }

        private void ChatItemStats(global::Web_Mir2.Shared.Protocol.sc_ChatItemStats p)
        {
            //for (int i = 0; i < ChatItemList.Count; i++)
            //    if (ChatItemList[i].ID == p.ChatItemId)
            //    {
            //        ChatItemList[i].ItemStats = p.Stats;
            //        ChatItemList[i].RecievedTick = CMain.Time;
            //    }
        }

        private void GuildInvite(global::Web_Mir2.Shared.Protocol.sc_GuildInvite p)
        {
            MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("JoinGuildPrompt", p.Name), MirMessageBoxButtons.YesNo);

            messageBox.YesButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_GuildInvite { AcceptInvite = true });
            messageBox.NoButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_GuildInvite { AcceptInvite = false });

            messageBox.Show();
        }

        private void GuildNameRequest(global::Web_Mir2.Shared.Protocol.sc_GuildNameRequest p)
        {
            MirInputBox inputBox = new MirInputBox(LanguageMgr.Get("EnterGuildNameLengthLimit"));
            inputBox.InputTextBox.TextBox.KeyPress += (o, e) =>
            {
                // 只允许字母 / 数字 / 退格（KeyPress 现在给键码，大小写由 Shift 位体现，故按键码放行全部字母）
                Keys k = e.KeyCode;
                bool letter = k >= Keys.KeyA && k <= Keys.KeyZ;
                bool digit = (k >= Keys.Digit0 && k <= Keys.Digit9) || (k >= Keys.Numpad0 && k <= Keys.Numpad9);
                if (!letter && !digit && k != Keys.Backspace)
                    e.Handled = true;
            };
            inputBox.OKButton.Click += (o, e) =>
            {
                if (inputBox.InputTextBox.Text.Contains('\\'))
                {
                    ChatDialog.ReceiveChat(LanguageMgr.Get("CannotUseBackslashInGuildName"), ChatType.System);
                    inputBox.InputTextBox.Text = "";
                }
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_GuildNameReturn { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }

        private void GuildRequestWar(global::Web_Mir2.Shared.Protocol.sc_GuildRequestWar p)
        {
            MirInputBox inputBox = new MirInputBox(LanguageMgr.Get("EnterGuildToWarWith"));

            inputBox.OKButton.Click += (o, e) =>
            {
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_GuildWarReturn { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }

        private void GuildNoticeChange(global::Web_Mir2.Shared.Protocol.sc_GuildNoticeChange p)
        {
            if (p.update == -1)
                GuildDialog.NoticeChanged = true;
            else
                GuildDialog.NoticeChange(System.Linq.Enumerable.ToList(p.Notice));
        }
        private void GuildMemberChange(global::Web_Mir2.Shared.Protocol.sc_GuildMemberChange p)
        {
            switch (p.Status)
            {
                case 0: // logged of
                    GuildDialog.MemberStatusChange(p.Name, false);
                    break;
                case 1: // logged on
                    ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerLoggedOn", p.Name), ChatType.Guild);
                    GuildDialog.MemberStatusChange(p.Name, true);
                    break;
                case 2: //new member
                    ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerJoinedGuild", p.Name), ChatType.Guild);
                    GuildDialog.MemberCount++;
                    GuildDialog.MembersChanged = true;
                    break;
                case 3: //kicked member
                    ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerRemovedFromGuild", p.Name), ChatType.Guild);
                    GuildDialog.MemberCount = Math.Max(0, GuildDialog.MemberCount - 1);
                    GuildDialog.MembersChanged = true;
                    break;
                case 4: //member left
                    ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerLeftGuild", p.Name), ChatType.Guild);
                    GuildDialog.MemberCount = Math.Max(0, GuildDialog.MemberCount - 1);
                    GuildDialog.MembersChanged = true;
                    break;
                case 5://rank change (name or different rank)
                    GuildDialog.MembersChanged = true;
                    break;
                case 6: //new rank
                    if (p.Ranks.Count > 0)
                        GuildDialog.NewRankRecieved(ProtoBridge.FromProtoGuildRank(p.Ranks[0]));
                    break;
                case 7: //rank option changed
                    if (p.Ranks.Count > 0)
                        GuildDialog.RankChangeRecieved(ProtoBridge.FromProtoGuildRank(p.Ranks[0]));
                    break;
                case 8: //my rank changed
                    if (p.Ranks.Count > 0)
                        GuildDialog.MyRankChanged(ProtoBridge.FromProtoGuildRank(p.Ranks[0]));
                    break;
                case 255:
                    GuildDialog.NewMembersList(System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(p.Ranks, ProtoBridge.FromProtoGuildRank)));
                    break;
            }
        }

        private void GuildStatus(global::Web_Mir2.Shared.Protocol.sc_GuildStatus p)
        {
            if ((User.GuildName == "") && (p.GuildName != ""))
            {
                GuildDialog.NoticeChanged = true;
                GuildDialog.MembersChanged = true;
            }
            if (p.GuildName == "")
            {
                GuildDialog.Hide();
            }

            if ((User.GuildName == p.GuildName) && (GuildDialog.Level < p.Level))
            {
                //guild leveled
            }
            bool GuildChange = User.GuildName != p.GuildName;
            User.GuildName = p.GuildName;
            User.GuildRankName = p.GuildRankName;
            GuildDialog.Level = (byte)(p.Level);
            GuildDialog.Experience = p.Experience;
            GuildDialog.MaxExperience = p.MaxExperience;
            GuildDialog.Gold = p.Gold;
            GuildDialog.SparePoints = (byte)(p.SparePoints);
            GuildDialog.MemberCount = p.MemberCount;
            GuildDialog.MaxMembers = p.MaxMembers;
            GuildDialog.Voting = p.Voting;
            GuildDialog.ItemCount = (byte)(p.ItemCount);
            GuildDialog.BuffCount = (byte)(p.BuffCount);
            GuildDialog.StatusChanged((GuildRankOptions)(p.MyOptions));
            GuildDialog.MyRankId = p.MyRankId;
            GuildDialog.UpdateMembers();
            //reset guildbuffs
            if (GuildChange)
            {
                GuildDialog.EnabledBuffs.Clear();
                GuildDialog.UpdateActiveStats();
                RemoveBuff(new global::Web_Mir2.Shared.Protocol.sc_RemoveBuff { ObjectID = User.ObjectID, Type = (int)(BuffType.Guild )});
                User.RefreshStats();
            }
        }

        private void GuildExpGain(global::Web_Mir2.Shared.Protocol.sc_GuildExpGain p)
        {
            //OutputMessage(string.Format("Guild Experience Gained {0}.", p.Amount));
            GuildDialog.Experience += p.Amount;
        }

        private void GuildStorageGoldChange(global::Web_Mir2.Shared.Protocol.sc_GuildStorageGoldChange p)
        {
            switch (p.Type)
            {
                case 0:
                    ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerDonatedGoldToGuildFunds", p.Name, p.Amount), ChatType.Guild);
                    GuildDialog.Gold += p.Amount;
                    break;
                case 1:
                    ChatDialog.ReceiveChat(LanguageMgr.Get("PlayerRetrievedGoldFromGuildFunds", p.Name, p.Amount), ChatType.Guild);
                    if (GuildDialog.Gold > p.Amount)
                        GuildDialog.Gold -= p.Amount;
                    else
                        GuildDialog.Gold = 0;
                    break;
                case 2:
                    if (GuildDialog.Gold > p.Amount)
                        GuildDialog.Gold -= p.Amount;
                    else
                        GuildDialog.Gold = 0;
                    break;
                case 3:
                    GuildDialog.Gold += p.Amount;
                    break;
            }
        }

        private void GuildStorageItemChange(global::Web_Mir2.Shared.Protocol.sc_GuildStorageItemChange p)
        {
            MirItemCell fromCell = null;
            MirItemCell toCell = null;
            switch (p.Type)
            {
                case 0://store
                    toCell = GuildDialog.StorageGrid[p.To];

                    if (toCell == null) return;

                    toCell.Locked = false;
                    toCell.Item = ProtoBridge.FromProtoUserItem(p.Item.Item);
                    Bind(toCell.Item);
                    if (p.User != User.Id) return;
                    fromCell = p.From < User.BeltIdx ? BeltDialog.Grid[p.From] : InventoryDialog.Grid[p.From - User.BeltIdx];
                    fromCell.Locked = false;
                    if (fromCell != null)
                        fromCell.Item = null;
                    User.RefreshStats();
                    break;
                case 1://retrieve
                    fromCell = GuildDialog.StorageGrid[p.From];

                    if (fromCell == null) return;
                    fromCell.Locked = false;

                    if (p.User != User.Id)
                    {
                        fromCell.Item = null;
                        return;
                    }
                    toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];
                    if (toCell == null) return;
                    toCell.Locked = false;
                    toCell.Item = fromCell.Item;
                    fromCell.Item = null;
                    break;

                case 2:
                    toCell = GuildDialog.StorageGrid[p.To];
                    fromCell = GuildDialog.StorageGrid[p.From];

                    if (toCell == null || fromCell == null) return;

                    toCell.Locked = false;
                    fromCell.Locked = false;
                    fromCell.Item = toCell.Item;
                    toCell.Item = ProtoBridge.FromProtoUserItem(p.Item.Item);

                    Bind(toCell.Item);
                    if (fromCell.Item != null)
                        Bind(fromCell.Item);
                    break;
                case 3://failstore
                    fromCell = p.From < User.BeltIdx ? BeltDialog.Grid[p.From] : InventoryDialog.Grid[p.From - User.BeltIdx];
                    toCell = GuildDialog.StorageGrid[p.To];

                    if (toCell == null || fromCell == null) return;

                    toCell.Locked = false;
                    fromCell.Locked = false;
                    break;
                case 4://failretrieve
                    toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];
                    fromCell = GuildDialog.StorageGrid[p.From];

                    if (toCell == null || fromCell == null) return;

                    toCell.Locked = false;
                    fromCell.Locked = false;
                    break;
                case 5://failmove
                    fromCell = GuildDialog.StorageGrid[p.To];
                    toCell = GuildDialog.StorageGrid[p.From];

                    if (toCell == null || fromCell == null) return;

                    GuildDialog.StorageGrid[p.From].Locked = false;
                    GuildDialog.StorageGrid[p.To].Locked = false;
                    break;
            }
        }
        private void GuildStorageList(global::Web_Mir2.Shared.Protocol.sc_GuildStorageList p)
        {
            for (int i = 0; i < p.Items.Count; i++)
            {
                if (i >= GuildDialog.StorageGrid.Length) break;
                if (p.Items[i] == null)
                {
                    GuildDialog.StorageGrid[i].Item = null;
                    continue;
                }
                GuildDialog.StorageGrid[i].Item = ProtoBridge.FromProtoUserItem(p.Items[i].Item);
                Bind(GuildDialog.StorageGrid[i].Item);
            }
        }
        private void GuildTerritoryPage(global::Web_Mir2.Shared.Protocol.sc_GuildTerritoryPage p)
        {
            if (!GuildTerritoryDialog.Visible)
            {
                GuildTerritoryDialog.Show();
            }

            GuildTerritoryDialog.GTMapList = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(p.Listings, ProtoBridge.FromProtoClientGTMap));
            GuildTerritoryDialog.Lenght = p.length;
            GuildTerritoryDialog.UpdateInterface();
        }


        private void MarriageRequest(global::Web_Mir2.Shared.Protocol.sc_MarriageRequest p)
        {
            MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("PlayerAskedForMarriage", p.Name), MirMessageBoxButtons.YesNo);

            messageBox.YesButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_MarriageReply { AcceptInvite = true });
            messageBox.NoButton.Click += (o, e) => { Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_MarriageReply { AcceptInvite = false }); messageBox.Dispose(); };

            messageBox.Show();
        }

        private void DivorceRequest(global::Web_Mir2.Shared.Protocol.sc_DivorceRequest p)
        {
            MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("PlayerRequestedDivorce", p.Name), MirMessageBoxButtons.YesNo);

            messageBox.YesButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_DivorceReply { AcceptInvite = true });
            messageBox.NoButton.Click += (o, e) => { Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_DivorceReply { AcceptInvite = false }); messageBox.Dispose(); };

            messageBox.Show();
        }

        private void MentorRequest(global::Web_Mir2.Shared.Protocol.sc_MentorRequest p)
        {
            MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("PlayerRequestedTeachClass", p.Name, p.Level, GameScene.User.Class.ToString()),
                MirMessageBoxButtons.YesNo);

            messageBox.YesButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_MentorReply { AcceptInvite = true });
            messageBox.NoButton.Click += (o, e) => { Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_MentorReply { AcceptInvite = false }); messageBox.Dispose(); };

            messageBox.Show();
        }

        private bool UpdateGuildBuff(GuildBuff buff, bool Remove = false)
        {
            for (int i = 0; i < GuildDialog.EnabledBuffs.Count; i++)
            {
                if (GuildDialog.EnabledBuffs[i].Id == buff.Id)
                {
                    if (Remove)
                    {
                        GuildDialog.EnabledBuffs.RemoveAt(i);
                    }
                    else
                        GuildDialog.EnabledBuffs[i] = buff;
                    return true;
                }
            }
            return false;
        }

        private void GuildBuffList(global::Web_Mir2.Shared.Protocol.sc_GuildBuffList p)
        {
            //getting the list of all guildbuffs on server?
            if (p.GuildBuffs.Count > 0)
                GuildDialog.GuildBuffInfos.Clear();
            for (int i = 0; i < p.GuildBuffs.Count; i++)
            {
                GuildDialog.GuildBuffInfos.Add(ProtoBridge.FromProtoGuildBuffInfo(p.GuildBuffs[i]));
            }
            //getting the list of all active/removedbuffs?
            for (int i = 0; i < p.ActiveBuffs.Count; i++)
            {
                //if (p.ActiveBuffs[i].ActiveTimeRemaining > 0)
                //    p.ActiveBuffs[i].ActiveTimeRemaining = Convert.ToInt32(CMain.Time / 1000) + (p.ActiveBuffs[i].ActiveTimeRemaining * 60);
                if (UpdateGuildBuff(ProtoBridge.FromProtoGuildBuff(p.ActiveBuffs[i]), p.Remove == 1)) continue;
                if (!(p.Remove == 1))
                {
                    GuildDialog.EnabledBuffs.Add(ProtoBridge.FromProtoGuildBuff(p.ActiveBuffs[i]));
                    //CreateGuildBuff(p.ActiveBuffs[i]);
                }
            }

            for (int i = 0; i < GuildDialog.EnabledBuffs.Count; i++)
            {
                if (GuildDialog.EnabledBuffs[i].Info == null)
                {
                    GuildDialog.EnabledBuffs[i].Info = GuildDialog.FindGuildBuffInfo(GuildDialog.EnabledBuffs[i].Id);
                }
            }

            ClientBuff buff = BuffsDialog.Buffs.FirstOrDefault(e => e.Type == BuffType.Guild);

            if (GuildDialog.EnabledBuffs.Any(e => e.Active))
            {
                if (buff == null)
                {
                    buff = new ClientBuff { Type = BuffType.Guild, ObjectID = User.ObjectID, Caster = LanguageMgr.Get("Guild"), Infinite = true, Values = new int[0] };

                    BuffsDialog.Buffs.Add(buff);
                    BuffsDialog.CreateBuff(buff);
                }

                GuildDialog.UpdateActiveStats();
            }
            else
            {
                RemoveBuff(new global::Web_Mir2.Shared.Protocol.sc_RemoveBuff { ObjectID = User.ObjectID, Type = (int)(BuffType.Guild )});
            }

            User.RefreshStats();
        }

        private void TradeRequest(global::Web_Mir2.Shared.Protocol.sc_TradeRequest p)
        {
            MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("PlayerRequestedTrade", p.Name), MirMessageBoxButtons.YesNo);

            messageBox.YesButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_TradeReply { AcceptInvite = true });
            messageBox.NoButton.Click += (o, e) => { Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_TradeReply { AcceptInvite = false }); messageBox.Dispose(); };

            messageBox.Show();
        }
        private void TradeAccept(global::Web_Mir2.Shared.Protocol.sc_TradeAccept p)
        {
            GuestTradeDialog.GuestName = p.Name;
            TradeDialog.TradeAccept();
        }
        private void TradeGold(global::Web_Mir2.Shared.Protocol.sc_TradeGold p)
        {
            GuestTradeDialog.GuestGold = p.Amount;
            TradeDialog.ChangeLockState(false);
            TradeDialog.RefreshInterface();
        }
        private void TradeItem(global::Web_Mir2.Shared.Protocol.sc_TradeItem p)
        {
            GuestTradeDialog.GuestItems = ProtoConv.UserItemArray(p.TradeItems);
            TradeDialog.ChangeLockState(false);
            TradeDialog.RefreshInterface();
        }
        private void TradeConfirm()
        {
            TradeDialog.TradeReset();
        }
        private void TradeCancel(global::Web_Mir2.Shared.Protocol.sc_TradeCancel p)
        {
            if (p.Unlock)
            {
                TradeDialog.ChangeLockState(false);
            }
            else
            {
                TradeDialog.TradeReset();

                MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("DealCancelledMustFace"), MirMessageBoxButtons.OK);
                messageBox.Show();
            }
        }
        private void NPCAwakening()
        {
            if (NPCAwakeDialog.Visible != true)
                NPCAwakeDialog.Show();
        }
        private void NPCDisassemble()
        {
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.Disassemble;
            NPCDropDialog.Show();
        }
        private void NPCDowngrade()
        {
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.Downgrade;
            NPCDropDialog.Show();
        }
        private void NPCReset()
        {
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.Reset;
            NPCDropDialog.Show();
        }
        private void AwakeningNeedMaterials(global::Web_Mir2.Shared.Protocol.sc_AwakeningNeedMaterials p)
        {
            NPCAwakeDialog.setNeedItems(null, System.Linq.Enumerable.ToArray(p.MaterialsCount));
        }
        private void AwakeningLockedItem(global::Web_Mir2.Shared.Protocol.sc_AwakeningLockedItem p)
        {
            MirItemCell cell = InventoryDialog.GetCell(p.UniqueID);
            if (cell != null)
                cell.Locked = p.Locked;
        }

        private void Awakening(global::Web_Mir2.Shared.Protocol.sc_Awakening p)
        {
            if (NPCAwakeDialog.Visible)
                NPCAwakeDialog.Hide();
            if (InventoryDialog.Visible)
                InventoryDialog.Hide();

            MirItemCell cell = InventoryDialog.GetCell((ulong)p.removeID);
            if (cell != null)
            {
                cell.Locked = false;
                cell.Item = null;
            }

            for (int i = 0; i < InventoryDialog.Grid.Length; i++)
            {
                if (InventoryDialog.Grid[i].Locked == true)
                {
                    InventoryDialog.Grid[i].Locked = false;

                    //if (InventoryDialog.Grid[i].Item.UniqueID == (ulong)p.removeID)
                    //{
                    //    InventoryDialog.Grid[i].Item = null;
                    //}
                }
            }

            for (int i = 0; i < NPCAwakeDialog.ItemsIdx.Length; i++)
            {
                NPCAwakeDialog.ItemsIdx[i] = 0;
            }

            MirMessageBox messageBox = null;

            switch (p.result)
            {
                case -4:
                    messageBox = new MirMessageBox(LanguageMgr.Get("NotEnoughMaterials"), MirMessageBoxButtons.OK);
                    MapControl.AwakeningAction = false;
                    break;
                case -3:
                    messageBox = new MirMessageBox(LanguageMgr.Get("LowGold"), MirMessageBoxButtons.OK);
                    MapControl.AwakeningAction = false;
                    break;
                case -2:
                    messageBox = new MirMessageBox(LanguageMgr.Get("AwakeningMaxLevel"), MirMessageBoxButtons.OK);
                    MapControl.AwakeningAction = false;
                    break;
                case -1:
                    messageBox = new MirMessageBox(LanguageMgr.Get("CannotAwakenItem"), MirMessageBoxButtons.OK);
                    MapControl.AwakeningAction = false;
                    break;
                case 0:
                    //messageBox = new MirMessageBox("Upgrade Failed.", MirMessageBoxButtons.OK);
                    break;
                case 1:
                    //messageBox = new MirMessageBox("Upgrade Success.", MirMessageBoxButtons.OK);
                    break;

            }

            if (messageBox != null) messageBox.Show();
        }

        private void ReceiveMail(global::Web_Mir2.Shared.Protocol.sc_ReceiveMail p)
        {
            NewMail = false;
            NewMailCounter = 0;
            User.Mail.Clear();

            User.Mail = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderByDescending(System.Linq.Enumerable.Select(p.Mail, ProtoBridge.FromProtoClientMail), e => !e.Locked));

            foreach (ClientMail mail in User.Mail)
            {
                foreach (UserItem itm in mail.Items)
                {
                    Bind(itm);
                }
            }

            //display new mail received
            if (User.Mail.Any(e => e.Opened == false))
            {
                NewMail = true;
            }

            GameScene.Scene.MailListDialog.UpdateInterface();
        }

        private void MailLockedItem(global::Web_Mir2.Shared.Protocol.sc_MailLockedItem p)
        {
            MirItemCell cell = InventoryDialog.GetCell(p.UniqueID);
            if (cell != null)
                cell.Locked = p.Locked;
        }

        private void MailSendRequest(global::Web_Mir2.Shared.Protocol.sc_MailSendRequest p)
        {
            MirInputBox inputBox = new MirInputBox(LanguageMgr.Get("EnterMailRecipientName"));

            inputBox.OKButton.Click += (o1, e1) =>
            {
                GameScene.Scene.MailComposeParcelDialog.ComposeMail(inputBox.InputTextBox.Text);
                GameScene.Scene.InventoryDialog.Show();

                //open letter dialog, pass in name
                inputBox.Dispose();
            };

            inputBox.Show();
        }

        private void MailSent(global::Web_Mir2.Shared.Protocol.sc_MailSent p)
        {
            for (int i = 0; i < InventoryDialog.Grid.Length; i++)
            {
                if (InventoryDialog.Grid[i].Locked == true)
                {
                    InventoryDialog.Grid[i].Locked = false;
                }
            }

            for (int i = 0; i < BeltDialog.Grid.Length; i++)
            {
                if (BeltDialog.Grid[i].Locked == true)
                {
                    BeltDialog.Grid[i].Locked = false;
                }
            }

            GameScene.Scene.MailComposeParcelDialog.Hide();
        }

        private void ParcelCollected(global::Web_Mir2.Shared.Protocol.sc_ParcelCollected p)
        {
            switch (p.Result)
            {
                case -1:
                    MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("NoParcelsToCollect"), MirMessageBoxButtons.OK);
                    messageBox.Show();
                    break;
                case 0:
                    messageBox = new MirMessageBox(LanguageMgr.Get("AllParcelsCollected"), MirMessageBoxButtons.OK);
                    messageBox.Show();
                    break;
                case 1:
                    GameScene.Scene.MailReadParcelDialog.Hide();
                    break;
            }
        }

        private void ResizeInventory(global::Web_Mir2.Shared.Protocol.sc_ResizeInventory p)
        {
            Array.Resize(ref User.Inventory, p.Size);
            InventoryDialog.RefreshInventory2();
        }

        private void ResizeStorage(global::Web_Mir2.Shared.Protocol.sc_ResizeStorage p)
        {
            Array.Resize(ref Storage, p.Size);
            User.HasExpandedStorage = p.HasExpandedStorage;
            User.ExpandedStorageExpiryTime = System.DateTime.FromBinary(p.ExpiryTime);

            StorageDialog.RefreshStorage2();
        }

        private void MailCost(global::Web_Mir2.Shared.Protocol.sc_MailCost p)
        {
            if (GameScene.Scene.MailComposeParcelDialog.Visible)
            {
                if (p.Cost > 0)
                    SoundManager.PlaySound(SoundList.Gold);

                GameScene.Scene.MailComposeParcelDialog.ParcelCostLabel.Text = p.Cost.ToString();
            }
        }

        public void AddQuestItem(UserItem item)
        {
            Redraw();

            if (item.Info.StackSize > 1) //Stackable
            {
                for (int i = 0; i < User.QuestInventory.Length; i++)
                {
                    UserItem temp = User.QuestInventory[i];
                    if (temp == null || item.Info != temp.Info || temp.Count >= temp.Info.StackSize) continue;

                    if (item.Count + temp.Count <= temp.Info.StackSize)
                    {
                        temp.Count += item.Count;
                        return;
                    }
                    item.Count -= (ushort)(temp.Info.StackSize - temp.Count);
                    temp.Count = (ushort)Math.Min(temp.Info.StackSize, ushort.MaxValue);
                }
            }

            for (int i = 0; i < User.QuestInventory.Length; i++)
            {
                if (User.QuestInventory[i] != null) continue;
                User.QuestInventory[i] = item;
                return;
            }
        }

        private void RequestReincarnation()
        {
            if (CMain.Time > User.DeadTime && User.CurrentAction == MirAction.Dead)
            {
                MirMessageBox messageBox = new MirMessageBox(LanguageMgr.Get("WouldYouLikeToBeRevived"), MirMessageBoxButtons.YesNo);

                messageBox.YesButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_AcceptReincarnation());

                messageBox.Show();
            }
        }

        private void NewIntelligentCreature(global::Web_Mir2.Shared.Protocol.sc_NewIntelligentCreature p)
        {
            User.IntelligentCreatures.Add(ProtoBridge.FromProtoClientIntelligentCreature(p.Creature));

            MirInputBox inputBox = new MirInputBox(LanguageMgr.Get("PleaseGiveYourCreatureName"));
            inputBox.InputTextBox.Text = GameScene.User.IntelligentCreatures[User.IntelligentCreatures.Count - 1].CustomName;
            inputBox.OKButton.Click += (o1, e1) =>
            {
                if (IntelligentCreatureDialog.Visible) IntelligentCreatureDialog.Update();//refresh changes
                GameScene.User.IntelligentCreatures[User.IntelligentCreatures.Count - 1].CustomName = inputBox.InputTextBox.Text;
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_UpdateIntelligentCreature { Creature = ProtoBridge.ToProtoClientIntelligentCreature(GameScene.User.IntelligentCreatures[User.IntelligentCreatures.Count - 1]) });
                inputBox.Dispose();
            };
            inputBox.Show();
        }

        private void UpdateIntelligentCreatureList(global::Web_Mir2.Shared.Protocol.sc_UpdateIntelligentCreatureList p)
        {
            User.CreatureSummoned = p.CreatureSummoned;
            User.SummonedCreatureType = (IntelligentCreatureType)(p.SummonedCreatureType);
            User.PearlCount = p.PearlCount;
            if (p.CreatureList.Count != User.IntelligentCreatures.Count)
            {
                User.IntelligentCreatures.Clear();
                for (int i = 0; i < p.CreatureList.Count; i++)
                    User.IntelligentCreatures.Add(ProtoBridge.FromProtoClientIntelligentCreature(p.CreatureList[i]));

                for (int i = 0; i < IntelligentCreatureDialog.CreatureButtons.Length; i++)
                    IntelligentCreatureDialog.CreatureButtons[i].Clear();

                IntelligentCreatureDialog.Hide();
            }
            else
            {
                for (int i = 0; i < p.CreatureList.Count; i++)
                    User.IntelligentCreatures[i] = ProtoBridge.FromProtoClientIntelligentCreature(p.CreatureList[i]);
                if (IntelligentCreatureDialog.Visible) IntelligentCreatureDialog.Update();
            }
        }

        private void IntelligentCreatureEnableRename(global::Web_Mir2.Shared.Protocol.sc_IntelligentCreatureEnableRename p)
        {
            IntelligentCreatureDialog.CreatureRenameButton.Visible = true;
            if (IntelligentCreatureDialog.Visible) IntelligentCreatureDialog.Update();
        }

        private void IntelligentCreaturePickup(global::Web_Mir2.Shared.Protocol.sc_IntelligentCreaturePickup p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob) && ob is MonsterObject monOb)
                monOb.PlayPickupSound();
        }


        private void FriendUpdate(global::Web_Mir2.Shared.Protocol.sc_FriendUpdate p)
        {
            FriendDialog.Friends = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(p.Friends, ProtoBridge.FromProtoClientFriend));

            if (FriendDialog.Visible)
                FriendDialog.Update(false);
        }

        private void LoverUpdate(global::Web_Mir2.Shared.Protocol.sc_LoverUpdate p)
        {
            RelationshipDialog.LoverName = p.Name;
            RelationshipDialog.Date = System.DateTime.FromBinary(p.Date);
            RelationshipDialog.MapName = p.MapName;
            RelationshipDialog.MarriedDays = (short)(p.MarriedDays);
            RelationshipDialog.UpdateInterface();
        }

        private void MentorUpdate(global::Web_Mir2.Shared.Protocol.sc_MentorUpdate p)
        {
            MentorDialog.MentorName = p.Name;
            MentorDialog.MentorLevel = (ushort)(p.Level);
            MentorDialog.MentorOnline = p.Online;
            MentorDialog.MenteeEXP = p.MenteeEXP;
            MentorDialog.UpdateInterface();
        }

        private void GameShopUpdate(global::Web_Mir2.Shared.Protocol.sc_GameShopInfo p)
        {
            // StockLevel 未纳入 protobuf，忽略
            GameShopInfoList.Add(ProtoBridge.FromProtoPacketGameShopItem(p.Item));
            // Date 未纳入 protobuf，忽略
        }

        private void GameShopStock(global::Web_Mir2.Shared.Protocol.sc_GameShopStock p)
        {
            for (int i = 0; i < GameShopInfoList.Count; i++)
            {
                if (GameShopInfoList[i].GIndex == p.GIndex)
                {
                    if (p.StockLevel == 0) GameShopInfoList.Remove(GameShopInfoList[i]);
                    else GameShopInfoList[i].Stock = p.StockLevel;

                    if (GameShopDialog.Visible) GameShopDialog.UpdateShop();
                }
            }
        }
        public void AddItem(UserItem item)
        {
            Redraw();

            if (item.Info.StackSize > 1) //Stackable
            {
                for (int i = 0; i < User.Inventory.Length; i++)
                {
                    UserItem temp = User.Inventory[i];
                    if (temp == null || item.Info != temp.Info || temp.Count >= temp.Info.StackSize) continue;

                    if (item.Count + temp.Count <= temp.Info.StackSize)
                    {
                        temp.Count += item.Count;
                        return;
                    }
                    item.Count -= (ushort)(temp.Info.StackSize - temp.Count);
                    temp.Count = (ushort)Math.Min(temp.Info.StackSize, ushort.MaxValue);
                }
            }

            if (item.Info.Type == ItemType.Potion || item.Info.Type == ItemType.Scroll || (item.Info.Type == ItemType.Script && item.Info.Effect == 1))
            {
                for (int i = 0; i < User.BeltIdx - 2; i++)
                {
                    if (User.Inventory[i] != null) continue;
                    User.Inventory[i] = item;
                    return;
                }
            }
            else if (item.Info.Type == ItemType.Amulet)
            {
                for (int i = 4; i < User.BeltIdx; i++)
                {
                    if (User.Inventory[i] != null) continue;
                    User.Inventory[i] = item;
                    return;
                }
            }
            else
            {
                for (int i = User.BeltIdx; i < User.Inventory.Length; i++)
                {
                    if (User.Inventory[i] != null) continue;
                    User.Inventory[i] = item;
                    return;
                }
            }

            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (User.Inventory[i] != null) continue;
                User.Inventory[i] = item;
                return;
            }
        }
        public static void Bind(UserItem item)
        {
            // ItemInfoList 现在是本地全量表的引用，直接按 Index 查；查不到说明配置表数据异常。
            if (!ExcelTableMgr.TryGetItem(item.ItemIndex, out ItemInfoTable found) || found == null)
            {
                return;
            }

            item.Info = found;
            if (item.Info.Image > 0) Mir2OriginObjectLibrary.PreLoadItemIcon((int)item.Info.Image);

            for (int s = 0; s < item.Slots.Length; s++)
            {
                if (item.Slots[s] == null) continue;

                Bind(item.Slots[s]);
            }
        }

        public ItemInfoTable GetItemInfo(int index)
        {
            if (!ExcelTableMgr.TryGetItem(index, out ItemInfoTable info) || info == null)
            {
                return null;
            }
            if (info.Image > 0)
            {
                Mir2OriginObjectLibrary.PreLoadItemIcon((int)info.Image);
            }
            return info;
        }

        public static void BindQuest(ClientQuestProgress quest)
        {
            quest.QuestInfo = GetQuestInfo(quest.Id);
        }

        public Color GradeNameColor(ItemGrade grade)
        {
            switch (grade)
            {
                case ItemGrade.Common:
                    return CommonColor.Yellow;
                case ItemGrade.Rare:
                    return CommonColor.DeepSkyBlue;
                case ItemGrade.Legendary:
                    return CommonColor.DarkOrange;
                case ItemGrade.Mythical:
                    return CommonColor.Plum;
                case ItemGrade.Heroic:
                    return CommonColor.Red;
                default:
                    return CommonColor.Yellow;
            }
        }

        public void DisposeItemLabel()
        {
            if (ItemLabel != null && !ItemLabel.IsDisposed)
                ItemLabel.Dispose();
            ItemLabel = null;
        }
        public void DisposeMailLabel()
        {
            if (MailLabel != null && !MailLabel.IsDisposed)
                MailLabel.Dispose();
            MailLabel = null;
        }
        public void DisposeMemoLabel()
        {
            if (MemoLabel != null && !MemoLabel.IsDisposed)
                MemoLabel.Dispose();
            MemoLabel = null;
        }
        public void DisposeGuildBuffLabel()
        {
            if (GuildBuffLabel != null && !GuildBuffLabel.IsDisposed)
                GuildBuffLabel.Dispose();
            GuildBuffLabel = null;
        }

    }
}
