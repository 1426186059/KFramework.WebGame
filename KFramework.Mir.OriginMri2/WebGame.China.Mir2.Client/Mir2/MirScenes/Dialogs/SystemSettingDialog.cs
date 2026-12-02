using Client.MirControls;
using Client.MirSounds;
using KFramework.MonoGame;
using System;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// 原始传奇 5 页签设置面板（设置/保护/战斗/拾取/快捷）的公共框架：
    /// 主面板、右侧竖排页签、5 个内容容器，以及各页共用的勾选框/滑条/按钮/标题控件。
    /// 每页的具体布局放在同名的 5 个 partial 文件里，坐标全部来自 gameEui.json + 原始传奇 JS。
    /// 资源用 CDN 原始图集（y_common-sheet），设置项走本地 Settings 的 OriginSetting 存储。
    /// 原始传奇 UI ID=579 SystemSetPop，主皮肤 PopCommonSkin 818x536，子面板 730x445。
    /// </summary>
    public sealed partial class SystemSettingDialog : MirImageControl
    {
        private enum EPage { JiChu, BaoHu, ZDong, ShiQu, KuaiJie }

        private const int PanelW = 818;
        private const int PanelH = 536;
        private const int PageX = 16;
        private const int PageY = 52;
        private const int PageW = 750;
        private const int PageH = 445;

        // 页签：与背包右侧竖排页签同款（com_btn_page0/1），间隔 70px。
        private const int TabX = 780;
        private const int TabFirstY = 70;
        private const int TabStepY = 70;

        private static readonly string[] PageNames = { "设置", "保护", "战斗", "拾取", "快捷" };
        private static readonly EPage[] PageOrder = { EPage.JiChu, EPage.BaoHu, EPage.ZDong, EPage.ShiQu, EPage.KuaiJie };

        private readonly MirButton[] _tabSelected = new MirButton[5];
        private readonly MirControl[] _pagePanels = new MirControl[5];
        private EPage _currentPage = EPage.JiChu;

        public SystemSettingDialog()
        {
            Movable = true;
            Sort = true;
            Visible = false;
            Size = new Size(PanelW, PanelH);
            Location = new Point((Settings.ScreenWidth - PanelW) / 2, (Settings.ScreenHeight - PanelH) / 2);
            DrawImage = false;

            var background = new MirImageControl
            {
                Parent = this,
                ImageKey = "resource/assets/gameui4/jpg/common_bg.png",
                NotControl = true,
                Size = new Size(PanelW, PanelH),
                Location = new Point(0, 0),
            };

            var closeButton = new MirButton
            {
                Parent = this,
                Location = new Point(780, 10),
                Size = new Size(28, 28),
                Sound = SoundList.ButtonA,
                AtlasNameKey = "y_common-sheet#com_btn_close0",
                PressedAtlasFrame = "com_btn_close1",
            };
            closeButton.Click += (o, e) => Hide();

            for (int i = 0; i < PageNames.Length; i++)
            {
                int pageIndex = i;
                Point tabLocation = new Point(TabX, TabFirstY + i * TabStepY);

                // 未选中页签：与背包 Bag1Button 同款（com_btn_page0，灰字）。
                var tab = new MirButton
                {
                    Location = tabLocation,
                    Parent = this,
                    Sound = SoundList.ButtonA,
                    AtlasNameKey = "y_common-sheet",
                    AtlasFrame = "com_btn_page0",
                    Size = new Size(27, 79),
                };
                tab.Label.Text = PageNames[i];
                tab.Label.OutLine = true;
                tab.Label.ForeColour = CommonColor.Gray;
                tab.Label.Location = new Point(0, 10);
                tab.Click += (o, e) => ShowPage(PageOrder[pageIndex]);
            }

            for (int i = 0; i < PageNames.Length; i++)
            {
                int pageIndex = i;
                Point tabLocation = new Point(TabX, TabFirstY + i * TabStepY);

                // 选中态覆盖层：与背包 Bag1SelectButton 同款（com_btn_page1，白字，偏移 -5px，NotControl）。
                var selected = new MirButton
                {
                    Location = new Point(tabLocation.X, tabLocation.Y),
                    Parent = this,
                    Sound = SoundList.ButtonA,
                    AtlasNameKey = "y_common-sheet",
                    AtlasFrame = "com_btn_page1",
                    Size = new Size(34, 92),
                    NotControl = true,
                    Visible = false,
                };
                selected.Label.Text = PageNames[i];
                selected.Label.OutLine = true;
                selected.Label.ForeColour = CommonColor.White;
                selected.Label.Location = new Point(5, 10);
                selected.Label.Size = new Size(20, 92);
                _tabSelected[i] = selected;
            }

            // 每个页签一个内容容器（730x445，对应原始 guajiSkin* 子面板）。
            for (int i = 0; i < PageOrder.Length; i++)
            {
                var panel = new MirControl
                {
                    Parent = this,
                    Location = new Point(PageX, PageY),
                    Size = new Size(PageW, PageH),
                    Visible = false,
                };
                _pagePanels[i] = panel;
            }

            BuildJiChuPanel(_pagePanels[0]);
            BuildBaoHuPanel(_pagePanels[1]);
            BuildZDongPanel(_pagePanels[2]);
            BuildShiQuPanel(_pagePanels[3]);
            BuildKuaiJiePanel(_pagePanels[4]);

            ShowPage(EPage.JiChu);
        }

        private void ShowPage(EPage page)
        {
            _currentPage = page;
            for (int i = 0; i < PageOrder.Length; i++)
            {
                bool active = PageOrder[i] == page;
                _tabSelected[i].Visible = active;
                _pagePanels[i].Visible = active;
            }
        }

        // ---- 5 页共用的控件工厂（全部用 CDN 原始图集 y_common-sheet）----

        /// <summary>分组大标题（gameEui style='80'）。</summary>
        private static MirLabel CreateTitle(MirControl parent, string text, int x, int y)
        {
            return new MirLabel
            {
                Parent = parent,
                Location = new Point(x, y),
                Size = new Size(260, 26),
                Font = FontConst.F14Bold,
                ForeColour = CommonColor.White,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                Text = text,
            };
        }

        /// <summary>普通说明文字（gameEui style='46'）。</summary>
        private static MirLabel CreateText(MirControl parent, string text, int x, int y, int width)
        {
            return new MirLabel
            {
                Parent = parent,
                Location = new Point(x, y),
                Size = new Size(width, 20),
                Font = FontConst.F12,
                ForeColour = CommonColor.White,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                Text = text,
            };
        }

        /// <summary>分隔线 com_line_h。</summary>
        private static MirImageControl CreateLine(MirControl parent, int x, int y, int width)
        {
            return new MirImageControl
            {
                Parent = parent,
                Location = new Point(x, y),
                Size = new Size(width, 2),
                AtlasNameKey = "y_common-sheet#com_line_h",
                NotControl = true,
            };
        }

        /// <summary>
        /// 原始传奇 SetSelectItem：勾选图 + 右侧文字。text 为空时只画勾选框（保护页/拾取页用）。
        /// 点击写入本地 Settings；key &lt;= 0 时只作展示。
        /// </summary>
        private static SettingCheckItem CreateCheck(MirControl parent, int key, string text, int x, int y, int width)
        {
            return new SettingCheckItem(key, text, width)
            {
                Parent = parent,
                Location = new Point(x, y),
            };
        }

        /// <summary>原始 HSliderSkin3 同款滑条（MirSlider2），值变化写本地 Settings。</summary>
        private static MirSlider2 CreateSlider(MirControl parent, int key, int x, int y, int width, int defaultValue, Action<int> onChanged)
        {
            var slider = new MirSlider2
            {
                Parent = parent,
                Location = new Point(x, y),
                Size = new Size(width, 20),
            };
            slider.Value = Settings.GetOriginSettingValue(key, defaultValue);
            slider.ValueChanged += (s, value) =>
            {
                Settings.SetOriginSettingValue(key, value);
                if (onChanged != null)
                {
                    onChanged(value);
                }
            };
            return slider;
        }

        /// <summary>原始 Button23Skin 按钮（com_z_btn_1 / com_z_btn_1_1）。</summary>
        private static MirButton CreateButton(MirControl parent, string text, int x, int y, int width, int height, Action onClick)
        {
            var btn = new MirButton
            {
                Parent = parent,
                Location = new Point(x, y),
                Size = new Size(width, height),
                Sound = SoundList.ButtonA,
                AtlasNameKey = "y_common-sheet#com_z_btn_1",
                PressedAtlasFrame = "com_z_btn_1_1",
            };
            btn.Label.Text = text;
            btn.Label.ForeColour = CommonColor.White;
            btn.Label.OutLine = true;
            btn.Click += (o, e) =>
            {
                if (onClick != null)
                {
                    onClick();
                }
            };
            return btn;
        }

        /// <summary>原始传奇 SetSelectItem：hide_unselect / hide_select 两帧互斥 + 可选文字。</summary>
        private sealed class SettingCheckItem : MirControl
        {
            private readonly int _key;
            private readonly MirImageControl _uncheck;
            private readonly MirImageControl _check;

            public SettingCheckItem(int key, string text, int width)
            {
                _key = key;
                Size = new Size(width, 30);

                _uncheck = new MirImageControl
                {
                    Parent = this,
                    Location = new Point(0, 4),
                    Size = new Size(22, 22),
                    AtlasNameKey = "y_common-sheet#hide_unselect",
                };
                _uncheck.Click += (o, e) => SetChecked(true);

                _check = new MirImageControl
                {
                    Parent = this,
                    Location = new Point(0, 4),
                    Size = new Size(22, 22),
                    AtlasNameKey = "y_common-sheet#hide_select",
                    Visible = false,
                };
                _check.Click += (o, e) => SetChecked(false);

                if (!string.IsNullOrEmpty(text))
                {
                    new MirLabel
                    {
                        Parent = this,
                        Location = new Point(28, 5),
                        Size = new Size(width - 28, 20),
                        Font = FontConst.F12,
                        ForeColour = CommonColor.White,
                        OutLine = true,
                        OutLineColour = CommonColor.Black,
                        Text = text,
                    };
                }

                bool on = key > 0 && Settings.GetOriginSettingState(key);
                _uncheck.Visible = !on;
                _check.Visible = on;
            }

            public void SetChecked(bool value)
            {
                if (_key <= 0)
                {
                    return;
                }

                Settings.SetOriginSettingState(_key, value);
                _uncheck.Visible = !value;
                _check.Visible = value;
            }
        }
    }
}
