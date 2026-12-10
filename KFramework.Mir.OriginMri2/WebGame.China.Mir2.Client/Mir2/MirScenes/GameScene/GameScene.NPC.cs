using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirScenes.Dialogs;
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;
using Effect = Client.MirObjects.Effect;
namespace Client.MirScenes
{
    public sealed partial class GameScene : MirScene
    {
        private void ObjectNPC(global::Web_Mir2.Shared.Protocol.sc_ObjectNPC p)
        {
            NPCObject ob = new NPCObject(p.ObjectID);
            ob.Load(p);
        }
        private void NPCResponse(global::Web_Mir2.Shared.Protocol.sc_NPCResponse p)
        {
            NPCTime = 0;
            NPCDialog.BigButtons.Clear();
            NPCDialog.BigButtonDialog.Hide();
            if (NPCTeleporterDialog.SuppressNpcDialog)
            {
                // 自定义传送对话框模式：发 @Main 仅为在服务端“开起”与传送员的对话（设置 NPCObjectID/NPCScriptID），
                // 其回包（原菜单文本）须忽略，否则会弹出原始 NPC 菜单并覆盖自定义框。
                NPCTeleporterDialog.SuppressNpcDialog = false;
                NPC_ShengYuHuanJingPanel.Hide();
                return;
            }
            NPCTeleporterDialog.Hide();

            // 打开 NPC 对话/任务面板时停止自动战斗与自动寻路，避免玩家在看对话/任务时被自动拉走或继续打怪。
            MapControl.AutoFight = false;
            MapControl.AutoPath = false;

            NPCDialog.NewText(System.Linq.Enumerable.ToList(p.Page));

            // NPC 有可接/可交任务：直接弹任务面板，不再弹 NPC 菜单（省得玩家多一步点击）
            bool npcHasQuest = false;
            try
            {
                var npcForQuest = NPCID != 0 ? MapControl.GetObject(NPCID) as NPCObject : null;
                if (npcForQuest != null && npcForQuest.GetAvailableQuests().Count > 0)
                    npcHasQuest = true;
            }
            catch { npcHasQuest = false; }

            // 原始传奇 checknpcTaskDialog：服务端判定任务待接/待交且点的是该任务 NPC 时，
            // 直接弹 NPC 任务面板，不再看 NPC 有没有对话/商店内容。
            // 有对话/商店脚本（书店老板等）则优先普通 NPC 面板，让玩家能直接购买。
            bool hasNpcContent = p.Page.Count > 0 || NPCDialog.BigButtons.Count > 0;
            // 服务端已按 checknpcTaskDialog 判定该弹任务面板时直接弹；不再被本地 npcHasQuest 挡掉
            // （商店 NPC 打开购买面板后本地任务绑定可能尚未刷新，导致买了药任务推进却不切面板）。
            bool showQuestPanel = p.OpenQuestPanel || (npcHasQuest && !hasNpcContent);
            if (showQuestPanel)
            {
                NPCDialog.Hide();
                if (p.OpenQuestPanel)
                    QuestListDialog.ShowForced(NPCID);
                else
                    QuestListDialog.Show();
            }
            else if (hasNpcContent)
            {
                NPCDialog.Show();
            }
            else
            {
                NPCDialog.Hide();
            }

            NPCGoodsDialog.Hide();
            NPCSubGoodsDialog.Hide();
            NPCCraftGoodsDialog.Hide();
            NPCDropDialog.Hide();
            StorageDialog.Hide();
            NPCAwakeDialog.Hide();
            RefineDialog.Hide();
            StorageDialog.Hide();
            TrustMerchantDialog.Hide();
            // 显示普通 NPC 面板时收起任务面板，否则两层面板叠加。
            if (!showQuestPanel)
                QuestListDialog.Hide();

            // 圣域幻境这类带 npc.deliver 的 NPC：普通 NPC 面板下方额外弹出独立的传送点面板
            // （原始传奇 NpcDeliverAndWaygetSkin 的 179 以下那块 335x433 列表）。
            if (!showQuestPanel && p.Deliver.Count > 0)
            {
                NPC_ShengYuHuanJingPanel.ShowList(p.Deliver, p.WayGetName, NPCID);
            }
            else
            {
                NPC_ShengYuHuanJingPanel.Hide();
            }
        }

        private void NPCUpdate(global::Web_Mir2.Shared.Protocol.sc_NPCUpdate p)
        {
            GameScene.NPCID = p.NPCID; //Updates the client with the correct NPC ID if it's manually called from the client
        }

        private void NPCImageUpdate(global::Web_Mir2.Shared.Protocol.sc_NPCImageUpdate p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob) && ob is NPCObject npc && ob.Race == ObjectType.Merchant)
            {
                // 模型号是本地 NPCIcon.json 配置数据，不随包下发；这里只同步运行期染色（攻城旗帜色）。
                npc.Colour = KFramework.MonoGame.Color.FromArgb(p.Colour);
            }
        }

        private void DefaultNPC(global::Web_Mir2.Shared.Protocol.sc_DefaultNPC p)
        {
            GameScene.DefaultNPCID = p.ObjectID; //Updates the client with the correct Default NPC ID
        }


        private void ObjectHide(global::Web_Mir2.Shared.Protocol.sc_ObjectHide p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Hide, Direction = ob.Direction, Location = ob.CurrentLocation });
        }

        private void ObjectShow(global::Web_Mir2.Shared.Protocol.sc_ObjectShow p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.ActionFeed.Add(new QueuedAction { Action = MirAction.Show, Direction = ob.Direction, Location = ob.CurrentLocation });
        }

        private void Poisoned(global::Web_Mir2.Shared.Protocol.sc_Poisoned p)
        {
            var previousPoisons = User.Poison;

            User.Poison = (PoisonType)(p.Poison);
            if (((PoisonType)p.Poison).HasFlag(PoisonType.Stun) || ((PoisonType)p.Poison).HasFlag(PoisonType.Dazed) || ((PoisonType)p.Poison).HasFlag(PoisonType.Frozen) || ((PoisonType)p.Poison).HasFlag(PoisonType.Paralysis) || ((PoisonType)p.Poison).HasFlag(PoisonType.LRParalysis))
            {
                User.ClearMagic();
            }

            if (previousPoisons.HasFlag(PoisonType.Blindness) && !User.Poison.HasFlag(PoisonType.Blindness))
            {
                User.BlindCount = 0;
            }
        }

        private void ObjectPoisoned(global::Web_Mir2.Shared.Protocol.sc_ObjectPoisoned p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
                ob.Poison = (PoisonType)(p.Poison);
        }

        private void ObjectTeleportOut(global::Web_Mir2.Shared.Protocol.sc_ObjectTeleportOut p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                Effect effect = null;

                bool playDefaultSound = true;

                switch (p.Type)
                {
                    case 1: //Yimoogi
                        {
                            effect = new Effect(Libraries.Magic2, 1300, 10, 500, ob.CurrentLocation);
                            break;
                        }
                    case 2: //RedFoxman
                        {
                            effect = new Effect(Libraries.Monsters[(ushort)Monster.RedFoxman], 243, 10, 500, ob.CurrentLocation);
                            break;
                        }
                    case 4: //MutatedManWorm
                        {
                            effect = new Effect(Libraries.Monsters[(ushort)Monster.MutatedManworm], 272, 6, 500, ob.CurrentLocation);

                            SoundManager.PlaySound(((ushort)Monster.MutatedManworm) * 10 + 7);
                            playDefaultSound = false;
                            break;
                        }
                    case 5: //WitchDoctor
                        {
                            effect = new Effect(Libraries.Monsters[(ushort)Monster.WitchDoctor], 328, 20, 1000, ob.CurrentLocation);
                            SoundManager.PlaySound(((ushort)Monster.WitchDoctor) * 10 + 7);
                            playDefaultSound = false;
                            break;
                        }
                    case 6: //TurtleKing
                        {
                            effect = new Effect(Libraries.Monsters[(ushort)Monster.TurtleKing], 946, 10, 500, ob.CurrentLocation);
                            break;
                        }
                    case 7: //Mandrill
                        {
                            effect = new Effect(Libraries.Monsters[(ushort)Monster.Mandrill], 280, 10, 1000, ob.CurrentLocation);
                            SoundManager.PlaySound(((ushort)Monster.Mandrill) * 10 + 6);
                            playDefaultSound = false;
                            break;
                        }
                    case 8: //DarkCaptain
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.DarkCaptain], 1224, 10, 1000, ob.CurrentLocation));
                            SoundManager.PlaySound(((ushort)Monster.DarkCaptain) * 10 + 8);
                            playDefaultSound = false;
                            break;
                        }
                    case 9: //Doe
                        {
                            effect = new Effect(Libraries.Monsters[(ushort)Monster.Doe], 208, 10, 1000, ob.CurrentLocation);
                            SoundManager.PlaySound(((ushort)Monster.Doe) * 10 + 7);
                            playDefaultSound = false;
                            break;
                        }
                    case 10: //HornedCommander
                        {
                            MapControl.Effects.Add(effect = new Effect(Libraries.Monsters[(ushort)Monster.HornedCommander], 928, 10, 1000, ob.CurrentLocation));
                            SoundManager.PlaySound(8455);
                            playDefaultSound = false;
                            break;
                        }
                    case 11: //SnowWolfKing
                        {
                            MapControl.Effects.Add(effect = new Effect(Libraries.Monsters[(ushort)Monster.SnowWolfKing], 561, 10, 1000, ob.CurrentLocation));
                            SoundManager.PlaySound(8455);
                            playDefaultSound = false;
                            break;
                        }
                    default:
                        {
                            effect = new Effect(Libraries.Magic, 250, 10, 500, ob.CurrentLocation);
                            break;
                        }
                }

                MapControl.Effects.Add(effect);

                if (playDefaultSound)
                    SoundManager.PlaySound(SoundList.Teleport);
            }
        }
        private void ObjectTeleportIn(global::Web_Mir2.Shared.Protocol.sc_ObjectTeleportIn p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob))
            {
                bool playDefaultSound = true;

                switch (p.Type)
                {
                    case 1: //Yimoogi
                        {
                            ob.Effects.Add(new Effect(Libraries.Magic2, 1310, 10, 500, ob));
                            break;
                        }
                    case 2: //RedFoxman
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.RedFoxman], 253, 10, 500, ob));
                            break;
                        }
                    case 4: //MutatedManWorm
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.MutatedManworm], 278, 7, 500, ob));
                            SoundManager.PlaySound(((ushort)Monster.MutatedManworm) * 10 + 7);
                            playDefaultSound = false;
                            break;
                        }
                    case 5: //WitchDoctor
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.WitchDoctor], 348, 20, 1000, ob));
                            SoundManager.PlaySound(((ushort)Monster.WitchDoctor) * 10 + 7);
                            playDefaultSound = false;
                            break;
                        }
                    case 6: //TurtleKing
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.TurtleKing], 956, 10, 500, ob));
                            break;
                        }
                    case 7: //Mandrill
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.Mandrill], 290, 10, 1000, ob));
                            SoundManager.PlaySound(((ushort)Monster.Mandrill) * 10 + 6);
                            playDefaultSound = false;
                            break;
                        }
                    case 8: //DarkCaptain
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.DarkCaptain], 1224, 10, 1000, ob));
                            SoundManager.PlaySound(((ushort)Monster.DarkCaptain) * 10 + 9);
                            playDefaultSound = false;
                            break;
                        }
                    case 9: //Doe
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.Doe], 208, 10, 1000, ob));
                            SoundManager.PlaySound(((ushort)Monster.Doe) * 10 + 7);
                            playDefaultSound = false;
                            break;
                        }
                    case 10: //HornedCommander
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.HornedCommander], 928, 10, 1000, ob));
                            SoundManager.PlaySound(8455);
                            playDefaultSound = false;
                            break;
                        }
                    case 11: //SnowWolfKing
                        {
                            ob.Effects.Add(new Effect(Libraries.Monsters[(ushort)Monster.SnowWolfKing], 571, 10, 1000, ob));
                            SoundManager.PlaySound(8455);
                            playDefaultSound = false;
                            break;
                        }
                    default:
                        {
                            ob.Effects.Add(new Effect(Libraries.Magic, 260, 10, 500, ob));
                            break;
                        }
                }

                if (p.ObjectID == User.ObjectID)
                    User.TargetID = User.LastTargetObjectId;

                if (playDefaultSound)
                    SoundManager.PlaySound(SoundList.Teleport);
            }
        }

        private void NPCGoods(global::Web_Mir2.Shared.Protocol.sc_NPCGoods p)
        {
            // 收到商店商品包说明服务端已确认商店请求，清掉购买链接的节流，保证关闭后可再次打开
            NPCTime = 0;
            for (int i = 0; i < p.List.Count; i++)
            {
                ProtoBridge.FromProtoUserItem(p.List[i]).Info = GetItemInfo(p.List[i].TableID);
                // 原始传奇商店价格：从包里的并行数组填入
                if (i < p.CurrencyTypes.Count && i < p.Prices.Count)
                {
                    p.List[i].ShopCurrencyType = p.CurrencyTypes[i];
                    p.List[i].ShopPrice = p.Prices[i];
                }
            }

            NPCRate = p.Rate;
            NPCPanelType = (PanelType)(p.Type);
            HideAddedStoreStats = p.HideAddedStats;

            // 原始传奇商店：服务端对 @BuySell 故意抑制了 global::Web_Mir2.Shared.Protocol.sc_NPCResponse，主对话框并不一定会保持可见，
            // 不能再以 NPCDialog.Visible 为前提静默丢掉商品包，否则点击"购买"表现为完全没反应。
            switch (NPCPanelType)
            {
                case PanelType.Buy:
                    NPCGoodsDialog.UsePearls = false;
                    NPCGoodsDialog.NewGoods(System.Linq.Enumerable.Select(p.List, ProtoBridge.FromProtoUserItem));
                    NPCGoodsDialog.Show();
                    break;
                case PanelType.BuySub:
                    NPCSubGoodsDialog.UsePearls = false;
                    NPCSubGoodsDialog.NewGoods(System.Linq.Enumerable.Select(p.List, ProtoBridge.FromProtoUserItem));
                    NPCSubGoodsDialog.Show();
                    break;
                case PanelType.Craft:
                    NPCCraftGoodsDialog.UsePearls = false;
                    NPCCraftGoodsDialog.NewGoods(System.Linq.Enumerable.Select(p.List, ProtoBridge.FromProtoUserItem));
                    NPCCraftGoodsDialog.Show();
                    CraftDialog.Show();
                    break;
            }
        }
        private void NPCPearlGoods(global::Web_Mir2.Shared.Protocol.sc_NPCPearlGoods p)
        {
            for (int i = 0; i < p.List.Count; i++)
            {
                ProtoBridge.FromProtoUserItem(p.List[i]).Info = GetItemInfo(p.List[i].TableID);
            }

            NPCRate = p.Rate;
            NPCPanelType = (PanelType)(p.Type);

            if (!NPCDialog.Visible) return;

            NPCGoodsDialog.UsePearls = true;
            NPCGoodsDialog.NewGoods(System.Linq.Enumerable.Select(p.List, ProtoBridge.FromProtoUserItem));
            NPCGoodsDialog.Show();
        }

        private void NPCSell()
        {
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.Sell;
            NPCDropDialog.Show();
        }
        private void NPCRepair(global::Web_Mir2.Shared.Protocol.sc_NPCRepair p)
        {
            NPCRate = p.Rate;
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.Repair;
            NPCDropDialog.Show();
        }
        private void NPCStorage()
        {
            if (NPCDialog.Visible)
                StorageDialog.Show();
        }
        private void StorageUnlockResult(global::Web_Mir2.Shared.Protocol.sc_StorageUnlockResult p)
        {
            StorageDialog?.HandleStorageUnlockResult(p);
        }
        private void StoragePasswordResult(global::Web_Mir2.Shared.Protocol.sc_StoragePasswordResult p)
        {
            StorageDialog?.HandleStoragePasswordResult(p);
        }
        private void NPCRequestInput(global::Web_Mir2.Shared.Protocol.sc_NPCRequestInput p)
        {
            MirInputBox inputBox = new MirInputBox(LanguageMgr.Get("PleaseEnterRequiredInformation"));

            inputBox.OKButton.Click += (o1, e1) =>
            {
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_NPCConfirmInput { Value = inputBox.InputTextBox.Text, NPCID = p.NPCID, PageName = p.PageName });
                inputBox.Dispose();
            };
            inputBox.Show();
        }

        private void NPCSRepair(global::Web_Mir2.Shared.Protocol.sc_NPCSRepair p)
        {
            NPCRate = p.Rate;
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.SpecialRepair;
            NPCDropDialog.Show();
        }

        private void NPCRefine(global::Web_Mir2.Shared.Protocol.sc_NPCRefine p)
        {
            NPCRate = p.Rate;
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.Refine;
            if (p.Refining)
            {
                NPCDropDialog.Hide();
                NPCDialog.Hide();
            }
            else
                NPCDropDialog.Show();
        }

        private void NPCCheckRefine(global::Web_Mir2.Shared.Protocol.sc_NPCCheckRefine p)
        {
            if (!NPCDialog.Visible) return;
            NPCDropDialog.PType = PanelType.CheckRefine;
            NPCDropDialog.Show();
        }

        private void NPCCollectRefine(global::Web_Mir2.Shared.Protocol.sc_NPCCollectRefine p)
        {
            if (!NPCDialog.Visible) return;
            NPCDialog.Hide();
        }

        private void NPCReplaceWedRing(global::Web_Mir2.Shared.Protocol.sc_NPCReplaceWedRing p)
        {
            if (!NPCDialog.Visible) return;
            NPCRate = p.Rate;
            NPCDropDialog.PType = PanelType.ReplaceWedRing;
            NPCDropDialog.Show();
        }


        private void SellItem(global::Web_Mir2.Shared.Protocol.sc_SellItem p)
        {
            MirItemCell cell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);

            if (cell == null) return;

            cell.Locked = false;

            if (!p.Success) return;

            if (p.Count == cell.Item.Count)
                cell.Item = null;
            else
                cell.Item.Count -= (ushort)p.Count;

            User.RefreshStats();
        }
        private void RepairItem(global::Web_Mir2.Shared.Protocol.sc_RepairItem p)
        {
            MirItemCell cell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);

            if (cell == null) return;

            cell.Locked = false;
        }
        private void CraftItem(global::Web_Mir2.Shared.Protocol.sc_CraftItem p)
        {
            if (!p.Success) return;

            CraftDialog.UpdateCraftCells();
            User.RefreshStats();
        }
        private void ItemRepaired(global::Web_Mir2.Shared.Protocol.sc_ItemRepaired p)
        {
            UserItem item = null;
            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (User.Inventory[i] != null && User.Inventory[i].UniqueID == p.UniqueID)
                {
                    item = User.Inventory[i];
                    break;
                }
            }

            if (item == null)
            {
                for (int i = 0; i < User.Equipment.Length; i++)
                {
                    if (User.Equipment[i] != null && User.Equipment[i].UniqueID == p.UniqueID)
                    {
                        item = User.Equipment[i];
                        break;
                    }
                }
            }

            if (item == null) return;

            item.MaxDura = (ushort)(p.MaxDura);
            item.CurrentDura = (ushort)(p.CurrentDura);

            if (HoverItem == item)
            {
                DisposeItemLabel();
                CreateItemLabel(item);
            }
        }

        private void ItemSlotSizeChanged(global::Web_Mir2.Shared.Protocol.sc_ItemSlotSizeChanged p)
        {
            UserItem item = null;
            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (User.Inventory[i] != null && User.Inventory[i].UniqueID == p.UniqueID)
                {
                    item = User.Inventory[i];
                    break;
                }
            }

            if (item == null)
            {
                for (int i = 0; i < User.Equipment.Length; i++)
                {
                    if (User.Equipment[i] != null && User.Equipment[i].UniqueID == p.UniqueID)
                    {
                        item = User.Equipment[i];
                        break;
                    }
                }
            }

            if (item == null) return;

            item.SetSlotSize(p.SlotSize);
        }

        private void ItemSealChanged(global::Web_Mir2.Shared.Protocol.sc_ItemSealChanged p)
        {
            UserItem item = null;
            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (User.Inventory[i] != null && User.Inventory[i].UniqueID == p.UniqueID)
                {
                    item = User.Inventory[i];
                    break;
                }
            }

            if (item == null)
            {
                for (int i = 0; i < User.Equipment.Length; i++)
                {
                    if (User.Equipment[i] != null && User.Equipment[i].UniqueID == p.UniqueID)
                    {
                        item = User.Equipment[i];
                        break;
                    }
                }
            }

            if (item == null) return;

            item.SealedInfo = new SealedInfo { ExpiryDate = System.DateTime.FromBinary(p.ExpiryDate )};

            if (HoverItem == item)
            {
                DisposeItemLabel();
                CreateItemLabel(item);
            }
        }

        private void ItemUpgraded(global::Web_Mir2.Shared.Protocol.sc_ItemUpgraded p)
        {
            UserItem item = null;
            MirGridType grid = MirGridType.Inventory;
            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (User.Inventory[i] != null && User.Inventory[i].UniqueID == p.Item.UniqueID)
                {
                    item = User.Inventory[i];
                    break;
                }
            }

            if (item == null) return;

            item.AddedStats.Clear();
            item.AddedStats.Add(p.Item.AddedStats);

            item.MaxDura = (ushort)(p.Item.MaxDura);
            item.RefineAdded = (byte)(p.Item.RefineAdded);

            switch (grid)
            {
                case MirGridType.Inventory:
                    InventoryDialog.DisplayItemGridEffect(item.UniqueID, 0);
                    break;
            }


            if (HoverItem == item)
            {
                DisposeItemLabel();
                CreateItemLabel(item);
            }
        }

    }
}