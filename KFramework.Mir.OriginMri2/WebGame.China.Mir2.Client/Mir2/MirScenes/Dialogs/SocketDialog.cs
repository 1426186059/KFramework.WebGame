using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;

namespace Client.MirScenes.Dialogs
{
    public sealed class SocketDialog : MirImageControl
    {
        public MirItemCell[] Grid;
        public MirButton CloseButton;

        public SocketDialog()
        {
            // 经典 .Lib 面板图已移除：尺寸按镶嵌槽布局算，避免 0×0 面板与关不掉的关闭按钮。
            Size = SocketDialogSize(1);
            Movable = true;
            Sort = true;
            Location = new Point(0, 0);

            Grid = new MirItemCell[6 * 2];

            for (int x = 0; x < 6; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    int idx = 6 * y + x;

                    Grid[idx] = new MirItemCell
                    {
                        ItemSlot = idx,
                        GridType = MirGridType.Socket,
                        Parent = this,
                        Location = new Point(x * 36 + 23 + x, y * 33 + 15 + y),
                    };
                }
            }

            CloseButton = new MirButton
            {
                Location = new Point(Size.Width - 23, 3),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            CloseButton.Click += (o, e) => Hide();
        }

        /// <summary>槽位均为 36×33、间距 1px（见构造里的 Grid 定位），面板尺寸由槽数决定。</summary>
        private static Size SocketDialogSize(int slots)
        {
            if (slots < 1)
            {
                slots = 1;
            }
            return new Size(23 + slots * 37 + 20, 18 + 33 + 24);
        }

        private void BindGrid()
        {
            int count = 0;

            if (GameScene.SelectedItem != null)
            {
                count = GameScene.SelectedItem.Slots.Length;
            }

            for (int x = 0; x < 6; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    int idx = 6 * y + x;

                    Grid[idx].Visible = idx < count;
                }
            }
        }

        public MirItemCell GetCell(ulong id)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].Item == null || Grid[i].Item.UniqueID != id) continue;
                return Grid[i];
            }
            return null;
        }

        public override void Hide()
        {
            GameScene.SelectedItem = null;
            base.Hide();
        }

        public void Show(MirGridType grid, UserItem item)
        {
            if (item.Slots.Length == 0)
            {
                GameScene.SelectedItem = null;
                Visible = false;
                return;
            }

            GameScene.SelectedItem = item;

            Size = SocketDialogSize(GameScene.SelectedItem.Slots.Length);

            BindGrid();

            CloseButton.Location = new Point(Size.Width - 23, 3);

            switch (grid)
            {
                case MirGridType.Inventory:
                    Location = new Point(
                        GameScene.Scene.InventoryDialog.Location.X + ((GameScene.Scene.InventoryDialog.Size.Width - Size.Width) / 2),
                        GameScene.Scene.InventoryDialog.Location.Y + GameScene.Scene.InventoryDialog.Size.Height + 5);
                    break;
                case MirGridType.Equipment:
                    Location = new Point(
                        GameScene.Scene.CharacterDialog.Location.X + ((GameScene.Scene.CharacterDialog.Size.Width - Size.Width) / 2),
                        GameScene.Scene.CharacterDialog.Location.Y + GameScene.Scene.CharacterDialog.Size.Height + 5);
                    break;
            }

            Visible = true;
        }
    }

}
