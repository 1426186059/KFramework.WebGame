using Client.MirControls;
using Client.MirSounds;
using KFramework.MonoGame;
using System;
using System.Collections.Generic;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// 原始传奇 5 页签设置面板（设置/保护/战斗/拾取/快捷）的公共框架：
    /// 主面板、页签按钮、滚动列表、行控件。每页的具体设置项放在同名的 5 个 partial 文件里。
    /// 资源用 CDN 原始图集（y_common-sheet），设置项走本地 Settings 的 OriginSetting 存储。
    /// 原始传奇 UI ID=579 SystemSetPop，主皮肤 PopCommonSkin 818x536，子面板 730x445。
    /// </summary>
    public sealed partial class SystemSettingDialog : MirImageControl
    {
        private enum EPage { JiChu, BaoHu, ZDong, ShiQu, KuaiJie }

        private sealed class SettingRow
        {
            public int Key;
            public string Label;
            public bool Check;        // true=复选框行，false=纯标签/说明行
            public bool Slider;       // 是否带滑块（值 0~100）
            public int DefaultValue;  // 滑块默认值
        }

        private const int PanelW = 818;
        private const int PanelH = 536;
        private const int PageX = 16;
        private const int PageY = 52;
        private const int PageW = 750;
        private const int PageH = 445;
        private const int RowH = 28;

        // 页签：与背包右侧竖排页签同款（com_btn_page0/1），间隔 70px。
        private const int TabX = 776;
        private const int TabFirstY = 50;
        private const int TabStepY = 70;

        private static readonly string[] PageNames = { "设置", "保护", "战斗", "拾取", "快捷" };
        private static readonly EPage[] PageOrder = { EPage.JiChu, EPage.BaoHu, EPage.ZDong, EPage.ShiQu, EPage.KuaiJie };

        private MirButton _closeButton;
        private readonly MirButton[] _tabButtons = new MirButton[5];
        private readonly MirButton[] _tabSelected = new MirButton[5];
        private MirScrollView2 _list;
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

            _closeButton = new MirButton
            {
                Parent = this,
                Location = new Point(PanelW - 42, 8),
                Size = new Size(28, 28),
                Sound = SoundList.ButtonA,
                AtlasNameKey = "y_common-sheet#com_btn_close0",
                PressedAtlasFrame = "com_btn_close1",
            };
            _closeButton.Click += (o, e) => Hide();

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
                _tabButtons[i] = tab;

                // 选中态覆盖层：与背包 Bag1SelectButton 同款（com_btn_page1，白字，偏移 -5px，NotControl）。
                var selected = new MirButton
                {
                    Location = new Point(tabLocation.X - 5, tabLocation.Y),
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

            _list = new MirScrollView2
            {
                Parent = this,
                Location = new Point(PageX, PageY),
                Size = new Size(PageW, PageH),
            };

            ShowPage(EPage.JiChu);
        }

        private SettingRow[] RowsOf(EPage page)
        {
            switch (page)
            {
                case EPage.JiChu: return GetJiChuRows();
                case EPage.BaoHu: return GetBaoHuRows();
                case EPage.ZDong: return GetZDongRows();
                case EPage.ShiQu: return GetShiQuRows();
                case EPage.KuaiJie: return GetKuaiJieRows();
                default: throw new InvalidOperationException("未知设置页: " + page);
            }
        }

        private void ShowPage(EPage page)
        {
            _currentPage = page;
            for (int i = 0; i < PageOrder.Length; i++)
            {
                _tabSelected[i].Visible = PageOrder[i] == page;
            }

            SettingRow[] rows = RowsOf(page);
            _list.SetDataSource(rows.Length, RowH, CreateRow, (row, index) => BindRow(row, rows[index]));
        }

        private MirControl CreateRow()
        {
            return new SettingRowView();
        }

        private void BindRow(MirControl view, SettingRow row)
        {
            SettingRowView sv = (SettingRowView)view;
            sv.Bind(row);
        }

        /// <summary>一行设置项：左侧复选框（hide_select/hide_unselect）+ 中文标签 + 可选滑块。</summary>
        private sealed class SettingRowView : MirControl
        {
            private readonly MirImageControl _uncheck;
            private readonly MirImageControl _check;
            private readonly MirLabel _label;
            private readonly MirSlider _slider;
            private SettingRow _row;

            public SettingRowView()
            {
                Size = new Size(PageW, RowH);

                _uncheck = new MirImageControl
                {
                    Parent = this,
                    Location = new Point(4, 2),
                    Size = new Size(22, 22),
                    AtlasNameKey = "y_common-sheet#hide_unselect",
                };
                _uncheck.Click += (o, e) => SetChecked(true);

                _check = new MirImageControl
                {
                    Parent = this,
                    Location = _uncheck.Location,
                    Size = _uncheck.Size,
                    AtlasNameKey = "y_common-sheet#hide_select",
                    Visible = false,
                };
                _check.Click += (o, e) => SetChecked(false);

                _label = new MirLabel
                {
                    Parent = this,
                    Location = new Point(34, 5),
                    Size = new Size(360, 20),
                    Font = FontConst.F12,
                    ForeColour = CommonColor.White,
                    OutLine = true,
                    OutLineColour = CommonColor.Black,
                };

                _slider = new MirSlider
                {
                    Parent = this,
                    Horizontal = true,
                    Location = new Point(420, 4),
                    Size = new Size(260, 20),
                    Visible = false,
                };
                _slider.ValueChanged += (s, percent) =>
                {
                    if (_row == null)
                    {
                        return;
                    }

                    int value = (int)Math.Round(percent * 100);
                    Settings.SetOriginSettingValue(_row.Key, value);
                    _label.Text = _row.Label.Replace("X", value.ToString());
                };
            }

            public void Bind(SettingRow row)
            {
                _row = row;
                bool hasKey = row.Key > 0;
                _uncheck.Visible = hasKey && row.Check && !Settings.GetOriginSettingState(row.Key);
                _check.Visible = hasKey && row.Check && Settings.GetOriginSettingState(row.Key);
                _label.Text = row.Label;

                bool showSlider = hasKey && row.Slider;
                _slider.Visible = showSlider;
                if (showSlider)
                {
                    int value = Settings.GetOriginSettingValue(row.Key, row.DefaultValue);
                    _slider.SetState(true, value / 100f);
                    _label.Text = row.Label.Replace("X", value.ToString());
                }
            }

            private void SetChecked(bool value)
            {
                if (_row == null || _row.Key <= 0)
                {
                    return;
                }

                Settings.SetOriginSettingState(_row.Key, value);
                _uncheck.Visible = !value;
                _check.Visible = value;
            }
        }
    }
}
