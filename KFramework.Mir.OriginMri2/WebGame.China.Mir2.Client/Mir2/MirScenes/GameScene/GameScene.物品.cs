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
        private void MoveItem(global::Web_Mir2.Shared.Protocol.sc_MoveItem p)
        {
            MirItemCell toCell, fromCell;

            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    fromCell = p.From < User.BeltIdx ? BeltDialog.Grid[p.From] : InventoryDialog.Grid[p.From - User.BeltIdx];
                    break;
                case (int)MirGridType.Storage:
                    fromCell = StorageDialog.Grid[p.From];
                    break;
                case (int)MirGridType.Trade:
                    fromCell = TradeDialog.Grid[p.From];
                    break;
                case (int)MirGridType.Refine:
                    fromCell = RefineDialog.Grid[p.From];
                    break;
                default:
                    return;
            }

            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];
                    break;
                case (int)MirGridType.Storage:
                    toCell = StorageDialog.Grid[p.To];
                    break;
                case (int)MirGridType.Trade:
                    toCell = TradeDialog.Grid[p.To];
                    break;
                case (int)MirGridType.Refine:
                    toCell = RefineDialog.Grid[p.To];
                    break;
                default:
                    return;
            }

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if ((int)p.Grid == (int)MirGridType.Trade)
                TradeDialog.ChangeLockState(false);

            if (!p.Success) return;

            UserItem i = fromCell.Item;
            fromCell.Item = toCell.Item;
            toCell.Item = i;

            User.RefreshStats();
        }

        // 背包整理结果：服务器已完成「同类合并 + 排序 + 紧凑使用前面空格子」，
        // 客户端整体替换背包数组、重建 Info 绑定并刷新所有格子（含快捷栏，快捷栏本身未被整理）。
        private void ApplyRefreshedInventory(global::Web_Mir2.Shared.Protocol.sc_RefreshInventory p)
        {
            if (p.Inventory == null) return;

            User.Inventory = ProtoConv.UserItemArray(p.Inventory);
            for (int i = 0; i < User.Inventory.Length; i++)
                if (User.Inventory[i] != null) Bind(User.Inventory[i]);

            // 合并会删物品、改数量，旧的选中/拖拽态与悬浮框一律清掉
            SelectedCell = null;
            DisposeItemLabel();

            // 触发背包格与快捷栏格重绘（MirItemCell 的 Item setter 会 Redraw + SetEffect）
            foreach (var cell in InventoryDialog.Grid)
                if (cell != null) cell.Item = cell.Item;
            foreach (var cell in BeltDialog.Grid)
                if (cell != null) cell.Item = cell.Item;

            User.RefreshStats();
        }
        private void EquipItem(global::Web_Mir2.Shared.Protocol.sc_EquipItem p)
        {
            MirItemCell fromCell, toCell;

            toCell = CharacterDialog.Grid[p.To];

            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    fromCell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);
                    break;
                case (int)MirGridType.Storage:
                    fromCell = StorageDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);
                    break;
                default:
                    return;
            }

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;

            UserItem i = fromCell.Item;
            fromCell.Item = toCell.Item;
            toCell.Item = i;
            User.RefreshStats();
        }
        private void EquipSlotItem(global::Web_Mir2.Shared.Protocol.sc_EquipSlotItem p)
        {
            MirItemCell fromCell;
            MirItemCell toCell;

            switch (p.GridTo)
            {
                case (int)MirGridType.Socket:
                    toCell = SocketDialog.Grid[p.To];
                    break;
                case (int)MirGridType.Mount:
                    toCell = MountDialog.Grid[p.To];
                    break;
                case (int)MirGridType.Fishing:
                    toCell = FishingDialog.Grid[p.To];
                    break;
                default:
                    return;
            }

            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    fromCell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);
                    break;
                case (int)MirGridType.Storage:
                    fromCell = StorageDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);
                    break;
                default:
                    return;
            }

            //if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;

            UserItem i = fromCell.Item;
            fromCell.Item = null;
            toCell.Item = i;
            User.RefreshStats();
        }

        private void CombineItem(global::Web_Mir2.Shared.Protocol.sc_CombineItem p)
        {
            MirItemCell fromCell = null;
            MirItemCell toCell = null;
            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    fromCell = InventoryDialog.GetCell(p.IDFrom) ?? BeltDialog.GetCell(p.IDFrom);
                    toCell = InventoryDialog.GetCell(p.IDTo) ?? BeltDialog.GetCell(p.IDTo);
                    break;
            }

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (p.Destroy) toCell.Item = null;

            if (!p.Success) return;

            if (fromCell.Item.Count > 1)
                fromCell.Item.Count--;
            else
                fromCell.Item = null;

            User.RefreshStats();
        }

        private void MergeItem(global::Web_Mir2.Shared.Protocol.sc_MergeItem p)
        {
            MirItemCell toCell, fromCell;

            switch (p.GridFrom)
            {
                case (int)MirGridType.Inventory:
                    fromCell = InventoryDialog.GetCell(p.IDFrom) ?? BeltDialog.GetCell(p.IDFrom);
                    break;
                case (int)MirGridType.Storage:
                    fromCell = StorageDialog.GetCell(p.IDFrom);
                    break;
                case (int)MirGridType.Equipment:
                    fromCell = CharacterDialog.GetCell(p.IDFrom);
                    break;
                case (int)MirGridType.Trade:
                    fromCell = TradeDialog.GetCell(p.IDFrom);
                    break;
                case (int)MirGridType.Fishing:
                    fromCell = FishingDialog.GetCell(p.IDFrom);
                    break;
                default:
                    return;
            }

            switch (p.GridTo)
            {
                case (int)MirGridType.Inventory:
                    toCell = InventoryDialog.GetCell(p.IDTo) ?? BeltDialog.GetCell(p.IDTo);
                    break;
                case (int)MirGridType.Storage:
                    toCell = StorageDialog.GetCell(p.IDTo);
                    break;
                case (int)MirGridType.Equipment:
                    toCell = CharacterDialog.GetCell(p.IDTo);
                    break;
                case (int)MirGridType.Trade:
                    toCell = TradeDialog.GetCell(p.IDTo);
                    break;
                case (int)MirGridType.Fishing:
                    toCell = FishingDialog.GetCell(p.IDTo);
                    break;
                default:
                    return;
            }

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if ((int)p.GridFrom == (int)MirGridType.Trade || (int)p.GridTo == (int)MirGridType.Trade)
                TradeDialog.ChangeLockState(false);

            if (!p.Success) return;
            if (fromCell.Item.Count <= toCell.Item.Info.StackSize - toCell.Item.Count)
            {
                toCell.Item.Count += fromCell.Item.Count;
                fromCell.Item = null;
            }
            else
            {
                fromCell.Item.Count -= (ushort)(toCell.Item.Info.StackSize - toCell.Item.Count);
                toCell.Item.Count = (ushort)Math.Min(toCell.Item.Info.StackSize, ushort.MaxValue);
            }

            User.RefreshStats();
        }
        private void RemoveItem(global::Web_Mir2.Shared.Protocol.sc_RemoveItem p)
        {
            MirItemCell toCell;

            int index = -1;
            MirItemCell fromCell = null;
            for (int i = 0; i < MapObject.User.Equipment.Length; i++)
            {
                if (MapObject.User.Equipment[i] == null || MapObject.User.Equipment[i].UniqueID != p.UniqueID) continue;
                index = i;
                fromCell = CharacterDialog.Grid[index];
                break;
            }

            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];
                    break;
                case (int)MirGridType.Storage:
                    toCell = StorageDialog.Grid[p.To];
                    break;
                default:
                    return;
            }

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();

        }
        private void RemoveSlotItem(global::Web_Mir2.Shared.Protocol.sc_RemoveSlotItem p)
        {
            MirItemCell fromCell;
            MirItemCell toCell;

            switch (p.Grid)
            {
                case (int)MirGridType.Socket:
                    fromCell = SocketDialog.GetCell(p.UniqueID);
                    break;
                case (int)MirGridType.Mount:
                    fromCell = MountDialog.GetCell(p.UniqueID);
                    break;
                case (int)MirGridType.Fishing:
                    fromCell = FishingDialog.GetCell(p.UniqueID);
                    break;
                default:
                    return;
            }

            switch (p.GridTo)
            {
                case (int)MirGridType.Inventory:
                    toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];
                    break;
                case (int)MirGridType.Storage:
                    toCell = StorageDialog.Grid[p.To];
                    break;
                default:
                    return;
            }

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();
        }
        private void TakeBackItem(global::Web_Mir2.Shared.Protocol.sc_TakeBackItem p)
        {
            MirItemCell fromCell = StorageDialog.Grid[p.From];

            MirItemCell toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();
        }
        private void StoreItem(global::Web_Mir2.Shared.Protocol.sc_StoreItem p)
        {
            MirItemCell fromCell = p.From < User.BeltIdx ? BeltDialog.Grid[p.From] : InventoryDialog.Grid[p.From - User.BeltIdx];

            MirItemCell toCell = StorageDialog.Grid[p.To];

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();
        }
        private void DepositRefineItem(global::Web_Mir2.Shared.Protocol.sc_DepositRefineItem p)
        {
            MirItemCell fromCell = p.From < User.BeltIdx ? BeltDialog.Grid[p.From] : InventoryDialog.Grid[p.From - User.BeltIdx];

            MirItemCell toCell = RefineDialog.Grid[p.To];

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();
        }

        private void RetrieveRefineItem(global::Web_Mir2.Shared.Protocol.sc_RetrieveRefineItem p)
        {
            MirItemCell fromCell = RefineDialog.Grid[p.From];
            MirItemCell toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();
        }

        private void RefineCancel(global::Web_Mir2.Shared.Protocol.sc_RefineCancel p)
        {
            RefineDialog.RefineReset();
        }

        private void RefineItem(global::Web_Mir2.Shared.Protocol.sc_RefineItem p)
        {
            RefineDialog.RefineReset();
            for (int i = 0; i < User.Inventory.Length; i++)
            {
                if (User.Inventory[i] != null && User.Inventory[i].UniqueID == p.UniqueID)
                {
                    User.Inventory[i] = null;
                    break;
                }
            }
            NPCDialog.Hide();
        }
        private void DepositTradeItem(global::Web_Mir2.Shared.Protocol.sc_DepositTradeItem p)
        {
            MirItemCell fromCell = p.From < User.BeltIdx ? BeltDialog.Grid[p.From] : InventoryDialog.Grid[p.From - User.BeltIdx];

            MirItemCell toCell = TradeDialog.Grid[p.To];

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;
            TradeDialog.ChangeLockState(false);

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();
        }
        private void RetrieveTradeItem(global::Web_Mir2.Shared.Protocol.sc_RetrieveTradeItem p)
        {
            MirItemCell fromCell = TradeDialog.Grid[p.From];
            MirItemCell toCell = p.To < User.BeltIdx ? BeltDialog.Grid[p.To] : InventoryDialog.Grid[p.To - User.BeltIdx];

            if (toCell == null || fromCell == null) return;

            toCell.Locked = false;
            fromCell.Locked = false;
            TradeDialog.ChangeLockState(false);

            if (!p.Success) return;
            toCell.Item = fromCell.Item;
            fromCell.Item = null;
            User.RefreshStats();
        }
        private void SplitItem(global::Web_Mir2.Shared.Protocol.sc_SplitItem p)
        {
            Bind(ProtoBridge.FromProtoUserItem(p.Item));

            UserItem[] array;
            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    array = MapObject.User.Inventory;
                    break;
                case (int)MirGridType.Storage:
                    array = Storage;
                    break;
                default:
                    return;
            }

            if ((int)p.Grid == (int)MirGridType.Inventory && (ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Potion || ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Scroll || ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Amulet || (ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Script && ProtoBridge.FromProtoUserItem(p.Item).Info.Effect == 1)))
            {
                if (ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Potion || ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Scroll || (ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Script && ProtoBridge.FromProtoUserItem(p.Item).Info.Effect == 1))
                {
                    for (int i = 0; i < 4; i++)
                    {
                        if (array[i] != null) continue;
                        array[i] = ProtoBridge.FromProtoUserItem(p.Item);
                        User.RefreshStats();
                        return;
                    }
                }
                else if (ProtoBridge.FromProtoUserItem(p.Item).Info.Type == ItemType.Amulet)
                {
                    for (int i = 4; i < GameScene.User.BeltIdx; i++)
                    {
                        if (array[i] != null) continue;
                        array[i] = ProtoBridge.FromProtoUserItem(p.Item);
                        User.RefreshStats();
                        return;
                    }
                }
            }

            for (int i = GameScene.User.BeltIdx; i < array.Length; i++)
            {
                if (array[i] != null) continue;
                array[i] = ProtoBridge.FromProtoUserItem(p.Item);
                User.RefreshStats();
                return;
            }

            for (int i = 0; i < GameScene.User.BeltIdx; i++)
            {
                if (array[i] != null) continue;
                array[i] = ProtoBridge.FromProtoUserItem(p.Item);
                User.RefreshStats();
                return;
            }
        }

        private void SplitItem1(global::Web_Mir2.Shared.Protocol.sc_SplitItem1 p)
        {
            MirItemCell cell;

            switch (p.Grid)
            {
                case (int)MirGridType.Inventory:
                    cell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);
                    break;
                case (int)MirGridType.Storage:
                    cell = StorageDialog.GetCell(p.UniqueID);
                    break;
                default:
                    return;
            }

            if (cell == null) return;

            cell.Locked = false;

            if (!p.Success) return;
            cell.Item.Count -= (ushort)p.Count;
            User.RefreshStats();
        }
        private void UseItem(global::Web_Mir2.Shared.Protocol.sc_UseItem p)
        {
            MirItemCell cell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);

            if (cell == null)
            {
                return;
            }

            cell.Locked = false;

            if (!p.Success)
            {
                return;
            }
            if (cell.Item.Count > 1)
            {
                cell.Item.Count--;
            }
            else
            {
                cell.Item = null;
            }
            User.RefreshStats();
        }
        private void DropItem(global::Web_Mir2.Shared.Protocol.sc_DropItem p)
        {
            MirItemCell cell = InventoryDialog.GetCell(p.UniqueID) ?? BeltDialog.GetCell(p.UniqueID);

            if (cell == null)
            {
                return;
            }

            cell.Locked = false;

            if (!p.Success)
            {
                return;
            }

            if (p.Count == cell.Item.Count)
            {
                cell.Item = null;
            }
            else
            {
                cell.Item.Count -= (ushort)p.Count;
            }

            User.RefreshStats();
        }

        private void MountUpdate(global::Web_Mir2.Shared.Protocol.sc_MountUpdate p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob))
            {
                if (ob is PlayerObject player)
                    player.MountUpdate(p);
            }

            if (p.ObjectID != User.ObjectID) return;

            CanRun = false;

            User.RefreshStats();

            MountDialog.RefreshDialog();
            Redraw();
        }

        private void TransformUpdate(global::Web_Mir2.Shared.Protocol.sc_TransformUpdate p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out MapObject ob))
                if (ob is PlayerObject player)
                    player.TransformType = (short)(p.TransformType);
        }

        private void FishingUpdate(global::Web_Mir2.Shared.Protocol.sc_FishingUpdate p)
        {
            if (MapControl.Objects.TryGetValue(p.ObjectID, out var ob) && ob is PlayerObject player)
                player.FishingUpdate(p);

            if (p.ObjectID != User.ObjectID) return;

            FishingStatusDialog.ProgressPercent = p.ProgressPercent;
            FishingStatusDialog.ChancePercent = p.ChancePercent;
            FishingStatusDialog.ChanceLabel.Text = string.Format("{0}%", FishingStatusDialog.ChancePercent);

            if (p.Fishing)
                FishingStatusDialog.Show();
            else
                FishingStatusDialog.Hide();

            Redraw();
        }

    }
}
