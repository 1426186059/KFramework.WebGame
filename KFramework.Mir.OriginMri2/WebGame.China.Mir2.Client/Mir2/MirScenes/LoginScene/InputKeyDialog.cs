using Client.MirControls;
using Client.MirGraphics;
using WebGame.Mir2.MonoGame.Client;

namespace Client.MirScenes
{
    public sealed partial class LoginScene
    {
        public sealed class InputKeyDialog : MirImageControl
        {
            public readonly MirButton KeyEscButton, KeyDelButton, KeyRandButton, KeyEnterButton;

            private LoginDialog _loginDialog;

            private List<MirButton> _buttons = new List<MirButton>();

            private char[] _letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();
            private char[] _numbers = "0123456789".ToCharArray();

            public InputKeyDialog(LoginDialog loginDialog)
            {
                _loginDialog = loginDialog;

                // FGUI 登录模块没有对应软键盘，这里保留咱们自己的纯色面板（不套 FGUI 底图）。
                Visible = true;
                BackColour = CommonColor.FromArgb(235, 24, 24, 34);
                Border = true;
                BorderColour = CommonColor.FromArgb(160, 190, 170, 120);

                KeyEscButton = new MirButton
                {
                    Text = LanguageMgr.Get("BtnEsc"),
                    Location = new Point(12, 12),
                    Parent = this,
                    CenterText = true
                };
                KeyEscButton.Click += (o, e) => Dispose();

                KeyDelButton = new MirButton
                {
                    Text = LanguageMgr.Get("BtnDelete"),
                    Location = new Point(140, 76),
                    Parent = this,
                    CenterText = true
                };
                KeyDelButton.Click += (o, e) => SecureKeyDelete();

                KeyEnterButton = new MirButton
                {
                    Text = LanguageMgr.Get("BtnEnter"),
                    Location = new Point(140, 236),
                    Parent = this,
                    CenterText = true

                };
                KeyEnterButton.Click += (o, e) =>
                {
                    TextBoxKeyPressEventArgs arg = new TextBoxKeyPressEventArgs(Keys.Enter);

                    _loginDialog.TextBox_KeyPress(o, arg);
                };

                KeyRandButton = new MirButton
                {
                    Text = LanguageMgr.Get("BtnRandom"),
                    Location = new Point(76, 236),
                    Parent = this,
                    CenterText = true
                };
                KeyRandButton.Click += (o, e) =>
                {
                    _letters = new string(_letters.OrderBy(s => Guid.NewGuid()).ToArray()).ToCharArray();
                    _numbers = new string(_numbers.OrderBy(s => Guid.NewGuid()).ToArray()).ToCharArray();

                    UpdateKeys();
                };

                UpdateKeys();

                // 尺寸按软键盘按键包围盒固定，不依赖贴图库真实尺寸。
                AutoSize = false;
                Size = new Size(220, 290);

                Anchor = EAnchorType.MiddleCenter;
                AnchorPos = new Point(285, 150);
                ApplyAnchor();
            }


            private void DisposeKeys()
            {
                foreach (MirButton button in _buttons)
                {
                    if (button != null && !button.IsDisposed) button.Dispose();
                }
            }

            private void UpdateKeys()
            {
                DisposeKeys();

                for (int i = 0; i < _numbers.Length; i++)
                {
                    char key = _numbers[i];

                    MirButton numButton = new MirButton
                    {
                        Size = new Size(32, 30),
                        Location = new Point(12 + (i % 6 * 32), 44 + (i / 6 * 32)),
                        Parent = this,
                        Text = _numbers[i].ToString(),
                        CenterText = true
                    };
                    numButton.Click += (o, e) => SecureKeyPress(key);

                    _buttons.Add(numButton);
                }

                for (int i = 0; i < _letters.Length; i++)
                {
                    char key = _letters[i];

                    MirButton alphButton = new MirButton
                    {
                        Size = new Size(32, 30),
                        Location = new Point(12 + (i % 6 * 32), 108 + (i / 6 * 32)),
                        Parent = this,
                        Text = _letters[i].ToString(),
                        CenterText = true
                    };

                    alphButton.Click += (o, e) => SecureKeyPress(key);

                    _buttons.Add(alphButton);
                }
            }

            private void SecureKeyPress(char chr)
            {
                MirTextBox currentTextBox = GetFocussedTextBox();

                string keyToAdd = chr.ToString();

                if (CMain.IsKeyLocked(Keys.CapsLock))
                    keyToAdd = keyToAdd.ToUpper();
                else
                    keyToAdd = keyToAdd.ToLower();

                currentTextBox.Text += keyToAdd;
                currentTextBox.TextBox.SelectionLength = 0;
                currentTextBox.TextBox.SelectionStart = currentTextBox.Text.Length;
            }

            private void SecureKeyDelete()
            {
                MirTextBox currentTextBox = GetFocussedTextBox();

                if (currentTextBox.TextBox.SelectionLength > 0)
                {
                    currentTextBox.Text = currentTextBox.Text.Remove(currentTextBox.TextBox.SelectionStart, currentTextBox.TextBox.SelectionLength);
                }
                else if (currentTextBox.Text.Length > 0)
                {
                    currentTextBox.Text = currentTextBox.Text.Remove(currentTextBox.Text.Length - 1);
                }

                currentTextBox.TextBox.SelectionStart = currentTextBox.Text.Length;
            }

            private MirTextBox GetFocussedTextBox()
            {
                if (_loginDialog.AccountIDTextBox.TextBox.Focused)
                    return _loginDialog.AccountIDTextBox;
                else
                    return _loginDialog.PasswordTextBox;
            }

            protected override void Dispose(bool disposing)
            {

                base.Dispose(disposing);

                DisposeKeys();
            }
        }
    }
}
