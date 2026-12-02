// partial 文件：PlayerObject 功能拆分（原 PlayerObject.cs 原样迁入）。
using System.Drawing;
using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirNetwork;
using System.Text.RegularExpressions;
using Timer = Server.MirEnvir.Timer;
using Server.MirDatabase;

namespace Server.MirObjects
{
    public partial class PlayerObject
    {
        #region Gameshop

        public void GameShopStock(GameShopItemRunItem item)
        {
            int purchased;
            int StockLevel;

            if (item.iStock) //Invididual Stock
            {
                Info.GSpurchases.TryGetValue(item.Item.Index, out purchased);
            }
            else //Server Stock
            {
                Envir.GameshopLog.TryGetValue(item.Item.Index, out purchased);
            }

            if (item.Stock - purchased >= 0)
            {
                StockLevel = item.Stock - purchased;
                Enqueue(new global::Web_Mir2.Shared.Protocol.sc_GameShopStock { GIndex = item.Item.Index, StockLevel = StockLevel });
            }

        }

        public void GameshopBuy(int GIndex, byte Quantity, int PType)
        {
            if (Quantity < 1 || Quantity > 99) return;

            List<GameShopItemRunItem> shopList = Envir.GameShopList;
            GameShopItemRunItem Product = null;

            int purchased;
            bool stockAvailable = false;
            bool canAfford = false;
            uint CreditCost = 0;
            uint GoldCost = 0;

            List<UserItem> mailItems = new List<UserItem>();

            for (int i = 0; i < shopList.Count; i++)
            {
                if (shopList[i].GIndex == GIndex)
                {
                    Product = shopList[i];
                    break;
                }
            }

            if (Product == null)
            {
                ReceiveChat(LanguageMgr.Get("YouBuyItemNotInShop"), ChatType.System);
                MessageQueue.EnqueueDebugging(LanguageMgr.Get("PlayerBuyNonexistentItem", Info.Name));
                return;
            }

            if (((decimal)(Quantity * Product.Count) / Product.Item.StackSize) > 5) return;

            if (Product.Stock != 0)
            {

                if (Product.iStock) //Invididual Stock
                {
                    Info.GSpurchases.TryGetValue(Product.Item.Index, out purchased);
                }
                else //Server Stock
                {
                    Envir.GameshopLog.TryGetValue(Product.Item.Index, out purchased);
                }

                if (Product.Stock - purchased - Quantity >= 0)
                {
                    stockAvailable = true;
                }
                else
                {
                    ReceiveChat(LanguageMgr.Get("YouBuyMoreThanAvailable"), ChatType.System);
                    GameShopStock(Product);
                    MessageQueue.EnqueueDebugging(LanguageMgr.Get("PlayerBuyItemStockUnavailable", Info.Name, Product.Item.FriendlyName, Quantity));
                    return;
                }
            }
            else
            {
                stockAvailable = true;
            }

            if (stockAvailable)
            {
                MessageQueue.EnqueueDebugging(LanguageMgr.Get("PlayerBuyItemStockAvailable", Info.Name, Product.Item.FriendlyName, Quantity));

                if (PType == 0)
                {
                    var cost = Product.CreditPrice * Quantity;
                    if (Product.CanBuyCredit && cost <= Info.Credit)
                    {
                        canAfford = true;
                        CreditCost = cost;
                    }
                }
                else if (PType == 1)
                {
                    var goldcost = Product.GoldPrice * Quantity;
                    if (Product.CanBuyGold && goldcost <= Info.Gold)
                    {
                        canAfford = true;
                        GoldCost = goldcost;
                    }
                }
                else
                {
                    ReceiveChat(LanguageMgr.Get("YouDontHaveEnoughCurrency"), ChatType.System);
                    MessageQueue.EnqueueDebugging(LanguageMgr.Get("PlayerBuyItemNotEnoughCurrency", Info.Name, Product.Item.FriendlyName, Quantity));
                    return;
                }
            }
            else
            {
                return;
            }

            if (canAfford)
            {
                MessageQueue.EnqueueDebugging(LanguageMgr.Get("PlayerBuyItemEnoughCurrency", Info.Name, Product.Item.FriendlyName, Quantity, PType));
                if (PType == 0)
                {
                    Info.Credit -= CreditCost;
                    Report.CreditChanged(CreditCost, true, Product.Item.FriendlyName);
                    if (CreditCost != 0) Enqueue(new global::Web_Mir2.Shared.Protocol.sc_LoseCredit { Credit = CreditCost });

                }
                if (PType == 1)
                {
                    Info.Gold -= GoldCost;
                    Report.GoldChanged(GoldCost, true, Product.Item.FriendlyName);
                    if (GoldCost != 0) Enqueue(new global::Web_Mir2.Shared.Protocol.sc_LoseGold { Gold = GoldCost });
                }

                if (Product.iStock && Product.Stock != 0)
                {
                    Info.GSpurchases.TryGetValue(Product.Item.Index, out purchased);
                    if (purchased == 0)
                    {
                        Info.GSpurchases[Product.GIndex] = Quantity;
                    }
                    else
                    {
                        Info.GSpurchases[Product.GIndex] += Quantity;
                    }
                }

                Envir.GameshopLog.TryGetValue(Product.Item.Index, out purchased);
                if (purchased == 0)
                {
                    Envir.GameshopLog[Product.GIndex] = Quantity;
                }
                else
                {
                    Envir.GameshopLog[Product.GIndex] += Quantity;
                }

                if (Product.Stock != 0) GameShopStock(Product);
            }
            else
            {
                return;
            }

            Report.ItemGSBought(Product, Quantity, CreditCost, GoldCost);

            ushort quantity = (ushort)(Quantity * Product.Count);

            if (Product.Item.StackSize <= 1 || quantity == 1)
            {
                for (int i = 0; i < Quantity; i++)
                {
                    UserItem mailItem = Envir.CreateFreshItem(Envir.GetItemInfo(Product.Item.Index));

                    mailItems.Add(mailItem);
                }
            }
            else
            {
                while (quantity > 0)
                {
                    UserItem mailItem = Envir.CreateFreshItem(Envir.GetItemInfo(Product.Item.Index));
                    mailItem.Count = 0;
                    for (int i = 0; i < mailItem.Info.StackSize; i++)
                    {
                        mailItem.Count++;
                        quantity--;
                        if (quantity == 0) break;
                    }
                    if (mailItem.Count == 0) break;

                    mailItems.Add(mailItem);

                }
            }

            MailInfo mail = new MailInfo(Info.Index)
            {
                MailID = ++Envir.NextMailID,
                Sender = "Gameshop",
                Message = LanguageMgr.Get("ThankYouPurchaseGameshop"),
                Items = mailItems,
            };
            mail.Send();

            MessageQueue.EnqueueDebugging(LanguageMgr.Get("PlayerBuyingItemsSent", Info.Name, Product.Item.FriendlyName, Quantity));
            ReceiveChat(LanguageMgr.Get("PurchasesSentMailbox"), ChatType.System);
        }

        public void GetGameShop()
        {
            int purchased;
            int stockLevel;

            for (int i = 0; i < Envir.GameShopList.Count; i++)
            {
                var item = Envir.GameShopList[i];

                if (item.Stock != 0)
                {
                    if (item.iStock) //Individual Stock
                    {
                        Info.GSpurchases.TryGetValue(item.Item.Index, out purchased);
                    }
                    else //Server Stock
                    {
                        Envir.GameshopLog.TryGetValue(item.Item.Index, out purchased);
                    }

                    if (item.Stock - purchased >= 0)
                    {
                        stockLevel = item.Stock - purchased;
                        Enqueue(new global::Web_Mir2.Shared.Protocol.sc_GameShopInfo { Item = ProtoBridge.ToProtoPacketGameShopItem(item), StockLevel = stockLevel });
                    }
                }
                else
                {
                    Enqueue(new global::Web_Mir2.Shared.Protocol.sc_GameShopInfo { Item = ProtoBridge.ToProtoPacketGameShopItem(item), StockLevel = item.Stock });
                }
            }
        }

        #endregion

        #region ConquestWall
        public void CheckConquest(bool checkPalace = false)
        {
            if (CurrentMap.tempConquest == null && CurrentMap.Conquest != null)
            {
                ConquestObject swi = CurrentMap.GetConquest(CurrentLocation);
                if (swi != null)
                    EnterSabuk();
                else
                    LeaveSabuk();
            }
            else if (CurrentMap.tempConquest != null)
            {
                if (checkPalace && CurrentMap.Info.Index == CurrentMap.tempConquest.PalaceMap.Info.Index && CurrentMap.tempConquest.GameType == ConquestGame.CapturePalace)
                    CurrentMap.tempConquest.TakeConquest(this);

                EnterSabuk();
            }
        }
        public void EnterSabuk()
        {
            if (WarZone) return;
            WarZone = true;
            RefreshNameColour();
        }

        public void LeaveSabuk()
        {
            if (!WarZone) return;
            WarZone = false;
            RefreshNameColour();
        }
        #endregion
    }
}
