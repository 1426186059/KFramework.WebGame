using Client.MirGraphics;
using WebGame.Mir2.MonoGame.Client;

namespace Client.MirControls
{
    public sealed class MirTextBox : MirControl
    {
        // 当前激活的引擎 TextBox：仅作为 TextBox.ActiveTextBoxResolver 的退化兜底
        //（引擎 _active 为 null 时仍能路由控制键/IME）。状态由 MirTextBox 自己持有，
        // 不再挂在 CMain.Instance 上做 object 占位，避免两套焦点状态各自维护。
        public static KFramework.MonoGame.TextBox ActiveTextBox { get; set; }

        // 每个文本框持有自己独立的 TextBox 实例：整合后的光标状态（TextBox.Caret 部分）即“每框一支光标”，互不串闪烁相位 / 可见性。
        private readonly KFramework.MonoGame.TextBox _caretBox = new KFramework.MonoGame.TextBox();

        protected override void OnBackColourChanged()
        {
            base.OnBackColourChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                TextBox.BackColor = BackColour;
        }



        protected override void OnEnabledChanged()
        {
            base.OnEnabledChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                TextBox.Enabled = Enabled;
        }



        protected override void OnForeColourChanged()
        {
            base.OnForeColourChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                TextBox.ForeColor = ForeColour;
        }



        protected override void OnLocationChanged()
        {
            base.OnLocationChanged();
            ApplyNativeTextBoxState();
            TextureValid = false;
            Redraw();
        }



        public int MaxLength
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.MaxLength;
                return -1;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    TextBox.MaxLength = value;
            }
        }



        protected override void OnParentChanged()
        {
            base.OnParentChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                ApplyNativeTextBoxState();
        }



        public bool Password
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.UseSystemPasswordChar;
                return false;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    TextBox.UseSystemPasswordChar = value;
            }
        }



        public Font Font
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return (Font)TextBox.Font;
                return null;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    TextBox.Font = ScaleFont(value);
            }
        }



        protected override void OnSizeChanged()
        {
            TextBox.Size = Size;

            DisposeTexture();

            _size = Size;

            if (TextBox != null && !TextBox.IsDisposed)
                base.OnSizeChanged();
        }

        public bool CanLoseFocus;
        public readonly TextBox TextBox;

        private static Point HiddenTextBoxLocation
        {
            get { return new Point(-32000, -32000); }
        }

        private void ApplyNativeTextBoxState()
        {
            if (TextBox == null || TextBox.IsDisposed) return;
            TextBox.Location = HiddenTextBoxLocation;
            TextBox.Visible = Visible && TextBox.Parent != null;
        }


        public string Text
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.Text;
                return null;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                {
                    TextBox.Text = value;
                    TextBox_NeedRedraw(this, EventArgs.Empty);
                }
            }
        }
        public string[] MultiText
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.Lines;
                return null;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                {
                    TextBox.Lines = value;
                    TextBox_NeedRedraw(this, EventArgs.Empty);
                }
            }
        }



        public override bool Visible
        {
            get
            {
                return base.Visible;
            }
            set
            {
                base.Visible = value;
                OnVisibleChanged();
            }
        }

        protected override void OnVisibleChanged()
        {
            base.OnVisibleChanged();

            // 登录框等"创建即可见"的文本框，Parent 由 MirTextBox_Shown 在首帧 Draw 时挂上；
            // 但聊天框这类初始 Visible=false 的框从未被绘制，Shown 不会触发，Parent 一直是 null，
            // 于是 ApplyNativeTextBoxState 里 TextBox.Visible = Visible && Parent != null 恒为 false，
            // SetFocus() 转入的延迟链（等待 VisibleChanged）永远等不到，表现为"按 Enter 唤起了却无法输入"。
            // 故在此补齐 Parent（与 MirTextBox_Shown 一致），使隐藏后再显示也能立即进入可聚焦状态。
            if (Visible && TextBox != null && !TextBox.IsDisposed && TextBox.Parent == null && CMain.Instance != null)
                TextBox.Parent = CMain.Instance;

            ApplyNativeTextBoxState();

            // 文本框隐藏（如所在对话框关闭）时，收回原生输入覆盖层与焦点（引擎 Blur 收起 IME）。
            if (!Visible)
                TextBox.Blur();
        }
        private void TextBox_VisibleChanged(object sender, EventArgs e)
        {
            DialogChanged();

            // 框重新可见且还没有激活框时补上，供引擎 Resolver 兜底。
            if (TextBox.Visible && TextBox.CanFocus && ActiveTextBox == null)
            {
                ActiveTextBox = TextBox;
            }

            // 隐藏时清掉，否则 Resolver 会持续把 Enter 转发给残留的隐藏框，
            // 导致“第三次按 Enter 唤不醒聊天框”。
            if (!TextBox.Visible)
            {
                ActiveTextBox = null;
            }
        }
        private void SetFocus(object sender, EventArgs e)
        {
            if (TextBox.Visible)
                TextBox.VisibleChanged -= SetFocus;
            if (TextBox.Parent != null)
                TextBox.ParentChanged -= SetFocus;

            if (TextBox.CanFocus) TextBox.Focus();
            else if (TextBox.Visible && TextBox.Parent != null)
                ActiveTextBox = TextBox;


        }



        public override void MultiLine()
        {
            TextBox.Multiline = true;
            TextBox.Size = Size;

            DisposeTexture();
            Redraw();
        }


        public MirTextBox()
        {
            BackColour = CommonColor.Black;

            DrawControlTexture = true;
            TextureValid = false;

            TextBox = new TextBox
            {
                BackColor = BackColour,
                Font = new Font(Settings.FontName, 10F * 96f / FontDpiX),
                ForeColor = ForeColour,
                Location = DisplayLocation,
                Size = Size,
                Visible = Visible,
                Tag = this,
            };

            TextBox.VisibleChanged += TextBox_VisibleChanged;
            TextBox.ParentChanged += TextBox_VisibleChanged;
            TextBox.KeyPress += TextBox_KeyPress;
            TextBox.KeyPress += TextBox_NeedRedraw;
            TextBox.KeyUp += TextBox_NeedRedraw;
            TextBox.TextChanged += TextBox_NeedRedraw;
            TextBox.MouseDown += TextBox_NeedRedraw;
            TextBox.MouseUp += TextBox_NeedRedraw;
            TextBox.LostFocus += TextBox_NeedRedraw;
            TextBox.GotFocus += TextBox_NeedRedraw;
            TextBox.MouseWheel += TextBox_NeedRedraw;

            Shown += MirTextBox_Shown;
            TextBox.MouseMove += (s, e) => CMain.CMain_MouseMove(s, new MouseEventArgs(e.Button, e.Clicks, e.X, e.Y, e.Delta));
        }
        
        private void TextBox_NeedRedraw(object sender, EventArgs e)
        {
            TextureValid = false;
            Redraw();
        }
        
        protected internal override void DrawControl()
        {
            base.DrawControl();
            if (TextBox.IsFocused)
            {
                TextureValid = false;
                Redraw();
            }
        }

        protected override void CreateTexture()
        {
            if (Size.IsEmpty)
                return;

            if (TextureSize != Size)
                DisposeTexture();

            if (ControlTexture == null || ControlTexture.Disposed)
            {
                DXManager.ControlList.Add(this);

                ControlTexture = DXManager.CreateRenderTarget(Size.Width, Size.Height);
                TextureSize = Size;
            }

            Font font = (Font)TextBox.Font ?? FontConst.F8;
            Color fore = TextBox.ForeColor != CommonColor.Empty ? TextBox.ForeColor : CommonColor.White;
            Color back = (TextBox.BackColor != CommonColor.Empty && TextBox.BackColor.A > 0) ? TextBox.BackColor : CommonColor.Empty;
            string drawText = TextBox.Text ?? "";
            if (TextBox.UseSystemPasswordChar) drawText = new string('●', drawText.Length);
            string drawComp = TextBox.CompositionString ?? "";
            if (TextBox.UseSystemPasswordChar) drawComp = new string('●', drawComp.Length);
            {
                var saved = DXManager.CurrentSurface;
                DXManager.SetSurface(new DXManager.Surface(ControlTexture));
                DXManager.GDevice.Clear(back);
                try
                {
                    DXManager.BeginSprite(MirBlend.Normal);
                    _caretBox.DrawTextBox(
                        DXManager.Batch, DXManager.GDevice, font, drawText,
                        new KFramework.MonoGame.Rectangle(0, 0, Size.Width, Size.Height),
                        fore,
                        TextBox.SelectionStart, !TextBox.Multiline, TextBox.Focused,
                        KFramework.MonoGame.TextBox.DefaultPadLeft, drawComp,
                        TextBox.SelectionStart, TextBox.SelectionLength);
                    DXManager.EndSprite();
                }
                finally
                {
                    DXManager.SetSurface(saved);
                }
            }

            TextureValid = true;
        }

        public override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (!Enabled || TextBox == null || TextBox.IsDisposed)
            {
                return;
            }

            // 点到本框区域就应该能输入、并显示插入光标。底层 TextBox 由于在弹窗/父容器隐藏时
            // 会被 DialogChanged 设成 Visible=false，且父容器 Hide/Show 不会触发子框的
            // OnVisibleChanged 来恢复，所以这里先补齐 Parent 并恢复可见，避免直接 return 导致
            // "点输入框没光标、也打不了字"。
            if (TextBox.Parent == null && CMain.Instance != null)
            {
                TextBox.Parent = CMain.Instance;
            }
            ApplyNativeTextBoxState();

            if (e.Button == MouseButtons.Left)
            {
                Point localPoint = new Point(e.X - DisplayLocation.X, e.Y - DisplayLocation.Y);
                // 交给引擎 TextBox 自带的点击逻辑：双击=全选、单击=取消全选并把光标移到点击处。
                // 引擎全局鼠标路由(OnGlobalMouseDown)因底层 TextBox 被藏到屏幕外(-32000,-32000)而命中不到本框，
                // 故这里直接在 MirTextBox 的鼠标路径里转交，复用 SelectAll / ClearSelection。
                TextBox.HandleClick(localPoint);
            }

            SetFocus();

            if (TextBox.CanFocus)
            {
                ActiveTextBox = TextBox;
            }

            // 聚焦状态变了要立刻用新的 Focused 重画纹理，否则缓存的仍是无光标那一帧。
            TextureValid = false;
            Redraw();
        }

        void TextBox_KeyPress(object sender, TextBoxKeyPressEventArgs e)
        {
            base.OnKeyPress(new KeyPressEventArgs(e.KeyCode));

            if (e.KeyCode == Keys.Escape)
            {
                ActiveTextBox = null;
                e.Handled = true;
            }
        }

        void MirTextBox_Shown(object sender, EventArgs e)
        {
            TextBox.Parent = CMain.Instance;
            ApplyNativeTextBoxState();
            CMain.Ctrl = false;
            CMain.Shift = false;
            CMain.Alt = false;
            CMain.Tilde = false;

            TextureValid = false;
            SetFocus();
        }

        public void SetFocus()
        {
            if (!TextBox.Visible)
                TextBox.VisibleChanged += SetFocus;
            else if (TextBox.Parent == null)
                TextBox.ParentChanged += SetFocus;
            else
                TextBox.Focus();
        }

        // 文本框是否位于某个弹窗的子树内。弹窗里的输入框常常不是弹窗的直接子控件，
        // 而是套在一层背景面板里（如 MirInputBox 的 mBg），只看直接 Parent 会把它误判成
        // 「弹窗外的文本框」→ TextBox.Visible=false → 引擎 Focus() 因 visible=false 不打开
        // DOM/IME 覆盖层，字符只能走全局键盘 ASCII 兜底（全小写、中文进不来）。
        private bool IsInside(MirControl dialog)
        {
            if (dialog == null) return false;
            for (MirControl p = Parent; p != null; p = p.Parent)
                if (ReferenceEquals(p, dialog)) return true;
            return false;
        }

        public void DialogChanged()
        {
            MirMessageBox box1 = null;
            MirInputBox box2 = null;
            MirAmountBox box3 = null;

            if (MirScene.ActiveScene != null && MirScene.ActiveScene.Controls.Count > 0)
            {
                box1 = (MirMessageBox) MirScene.ActiveScene.Controls.FirstOrDefault(ob => ob is MirMessageBox);
                box2 = (MirInputBox) MirScene.ActiveScene.Controls.FirstOrDefault(O => O is MirInputBox);
                box3 = (MirAmountBox) MirScene.ActiveScene.Controls.FirstOrDefault(ob => ob is MirAmountBox);
            }


            if ((box1 != null && !IsInside(box1)) || (box2 != null && !IsInside(box2))  || (box3 != null && !IsInside(box3)))
                TextBox.Visible = false;
            else
                ApplyNativeTextBoxState();
        }



        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing)
            {
                return;
            }

            if (!TextBox.IsDisposed)
            {
                TextBox.Blur();
            }

            if (!TextBox.IsDisposed)
            {
                TextBox.Dispose();
            }
        }


    }
}
