using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;

/*
 * 原始传奇「圣域幻境」类 NPC 的独立传送点面板（NpcDeliverAndWaygetSkin 的下半部分）。
 * 面板直接复用购买界面（NPCGoodsDialog / NpcStoreSkin）的样式：
 *   npc_storebg.png 背景 335x433，列表区 x=10 y=10 317x390。
 * 列表里每个传送点是一个带名字的按钮（com_z_btn_5 / com_z_btn_5_1，115x37），2 列 N 行，
 * 点击后复用 cs_CallNPC "@deliver:ID" 由服务端 3config.deliver 结算传送。
 * 顶部的标题/正文仍由普通 NPC 面板（NPCDialog）承担，本面板固定贴在它下面。
 */
namespace Client.MirScenes.Dialogs
{
    public sealed class NPC_ShengYuHuanJingPanel : MirImageControl
    {
        private const string BackgroundKey = "resource/assets/gameui4/jpg/npc_storebg.png";
        private const string CommonSheet = "y_common-sheet";    // com_btn_close0 / btn_npcfh_03
        private const string ButtonSheet = "gamestart-sheet";   // com_z_btn_5 / com_z_btn_5_1
        private const int HeaderHeight = 179;                   // 上方 NPCDialog 的 y_task_bg 高度

        private const int PanelWidth = 335;
        private const int PanelHeight = 433;

        // 列表区与购买界面一致：x=10 y=10 317x390。
        private const int ListX = 10;
        private const int ListY = 10;
        private const int ListWidth = 317;
        private const int ListHeight = 390;

        // 每个传送点一个按钮，2 列 × N 行（列距/行距沿用原版 list_deliver 的 40/38）。
        private const int Columns = 2;
        private const int CellWidth = 115;
        private const int CellHeight = 37;
        private const int ColumnGap = 40;
        private const int RowGap = 38;

        // 获取途径行（原版 wayGet，本 NPC 是「幻境时间」）：位于普通面板底部、本面板上方。
        private const int WayGetX = 40;
        private const int WayGetY = -55;

        private static readonly KFramework.MonoGame.Color CellTextColour = CommonColor.FromArgb(255, 248, 230, 198); // textstyle 108

        private readonly MirScrollView _scroll;
        private readonly MirButton _closeButton;
        private readonly MirImageControl _wayGetIcon;
        private readonly MirLabel _wayGetLabel;
        private readonly List<MirButton> _rows = new List<MirButton>();

        public NPC_ShengYuHuanJingPanel()
        {
            _ = SetManifestImageAsync(BackgroundKey);
            Size = new Size(PanelWidth, PanelHeight);
            Sort = true;
            Movable = true;

            _scroll = new MirScrollView
            {
                Parent = this,
                Location = new Point(ListX, ListY),
                Size = new Size(ListWidth, ListHeight),
            };
            _scroll.ShowScrollBar = false;

            _wayGetIcon = new MirImageControl
            {
                AtlasNameKey = CommonSheet + "#btn_npcfh_03",
                Parent = this,
                Location = new Point(WayGetX, WayGetY + 2),
                SizeScale = new KFramework.MonoGame.Vector2(0.875f, 0.875f),
                Visible = false,
            };

            _wayGetLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(WayGetX + 28, WayGetY),
                AutoSize = true,
                ForeColour = CommonColor.FromArgb(255, 255, 228, 0), // textstyle 57 / 194 的 #ffe400
                Font = FontConst.F12,
                Visible = false,
            };

            _closeButton = new MirButton
            {
                AtlasNameKey = CommonSheet + "#com_btn_close0",
                PressedAtlasFrame = "com_btn_close1",
                Parent = this,
                Location = new Point(PanelWidth, 3),
                Sound = SoundList.ButtonA,
            };
            _closeButton.Click += (o, e) => ClosePanel();

            _closeButton.BringToFront();
        }

        /// <summary>填充并显示：entries=服务端下发的 npc.deliver 列表，wayGetName=npc.wayGet 的途径名。</summary>
        public void ShowList(IEnumerable<global::Web_Mir2.Shared.Protocol.PNPCDeliverEntry> entries, string wayGetName, uint npcId)
        {
            foreach (var row in _rows)
            {
                row.Dispose();
            }
            _rows.Clear();

            int count = 0;
            if (entries != null)
            {
                // 2 列等宽按钮整体居中（317 内放 2*115 + 40）。
                int startX = (ListWidth - (CellWidth * Columns + ColumnGap * (Columns - 1))) / 2;

                foreach (var entry in entries)
                {
                    int index = count++;
                    int row = index / Columns;
                    int column = index % Columns;

                    MirButton button = new MirButton
                    {
                        Parent = _scroll.Content,
                        Location = new Point(startX + column * (CellWidth + ColumnGap), row * (CellHeight + RowGap)),
                        Size = new Size(CellWidth, CellHeight),
                        AtlasNameKey = ButtonSheet,
                        AtlasFrame = "com_z_btn_5",
                        PressedAtlasFrame = "com_z_btn_5_1",
                        CenterText = true,
                        Text = entry.ShowName,
                        FontColour = entry.Usable ? CellTextColour : CommonColor.Gray,
                        Sound = SoundList.ButtonA,
                    };

                    // 原版用 FILTER_GRAY 表示条件不满足（仍可点击，条件只在服务端/展示层体现）。
                    if (!entry.Usable)
                    {
                        button.GrayScale = true;
                    }

                    int deliverId = entry.DeliverId;
                    button.Click += (o, e) => DeliverClicked(deliverId);
                    _rows.Add(button);
                }
            }

            _scroll.UpdateContentSize();
            _scroll.SetScrollOffset(Point.Zero);
            _scroll.Visible = count > 0;

            bool hasWayGet = !string.IsNullOrEmpty(wayGetName);
            _wayGetIcon.Visible = hasWayGet;
            _wayGetLabel.Visible = hasWayGet;
            _wayGetLabel.Text = hasWayGet ? wayGetName : "";

            _currentNPCID = npcId;

            // 贴在普通 NPC 面板下方：面板上沿与 NPCDialog 下沿对齐，左边缘对齐（原版 bg1 x=0）。
            Point dialogLocation = GameScene.Scene != null ? GameScene.Scene.NPCDialog.Location : Point.Zero;
            int dialogHeight = GameScene.Scene != null ? GameScene.Scene.NPCDialog.Size.Height : HeaderHeight;
            Location = new Point(dialogLocation.X, Math.Max(HeaderHeight, dialogHeight));
            Visible = true;
            BringToFront();
        }

        private uint _currentNPCID;

        /// <summary>关闭整块面板：本面板和上面的普通 NPC 面板一起关（原版 closeTip）。</summary>
        private void ClosePanel()
        {
            GameScene.Scene?.NPCDialog?.Hide();
            Hide();
        }

        /// <summary>点击传送点：复用既有 cs_CallNPC "@deliver:ID"，由服务端 3config.deliver 结算传送。</summary>
        private void DeliverClicked(int deliverId)
        {
            if (CMain.Time <= GameScene.NPCTime)
            {
                return;
            }
            GameScene.NPCTime = CMain.Time + 2000;

            Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_CallNPC { ObjectID = _currentNPCID != 0 ? _currentNPCID : GameScene.NPCID, Key = "@deliver:" + deliverId });
            ClosePanel();
        }

        /// <summary>鼠标在面板任意位置都可滚动列表。</summary>
        public override void OnMouseWheel(MouseEventArgs e)
        {
            int notches = Math.Abs(e.Delta) >= 120 ? e.Delta / 120 : e.Delta;
            if (notches != 0)
            {
                _scroll.ScrollBy(new Point(0, notches * 30));
            }
            e.Handled = true;
            base.OnMouseWheel(e);
        }
    }
}
