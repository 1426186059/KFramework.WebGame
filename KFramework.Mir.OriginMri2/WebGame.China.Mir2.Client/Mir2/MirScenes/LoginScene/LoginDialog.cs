using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using System.Text.RegularExpressions;
using WebGame.Mir2.MonoGame.Client;
namespace Client.MirScenes
{
    public sealed partial class LoginScene
    {
        public sealed class LoginDialog : MirImageControl
        {
            public MirLabel TitleLabel, AccountIDLabel, PassLabel;
            public MirButton AccountButton, CloseButton, OKButton, PassButton, ViewKeyButton;
            public MirTextBox AccountIDTextBox, PasswordTextBox;
            private bool _accountIDValid, _passwordValid;

            public LoginDialog()
            {
                // 布局照 FGUI「登录_LoginUI.xml」(460x400)：底图自带标题与账号/密码字样，
                // 原本的纯色面板、边框、文字标签让位给美术图（标签实例保留，只是不显示）。
                AutoSize = false;
                Size = LoginSceneLayout.LoginPanel;
                BackColour = CommonColor.FromArgb(0, 0, 0, 0);
                Border = false;
                PixelDetect = false;
                LoginSceneLayout.SetPanel(this, LoginSceneLayout.BgLogin, LoginSceneLayout.LoginPanel);

                TitleLabel = new MirLabel
                {
                    Text = "登录",
                    AutoSize = true,
                    ForeColour = CommonColor.Gold,
                    Parent = this,
                    Visible = false,
                };

                AccountIDLabel = new MirLabel
                {
                    Text = "账号",
                    AutoSize = true,
                    ForeColour = CommonColor.White,
                    Parent = this,
                    Visible = false,
                };

                PassLabel = new MirLabel
                {
                    Text = "密码",
                    AutoSize = true,
                    ForeColour = CommonColor.White,
                    Parent = this,
                    Visible = false,
                };

                // FGUI displayList：DBtnLoginOK(264,238)、DBtnNewUser(50,303)、
                // DBtnChangPasswd(210,303)、DBtnLoginUIClose(379,55)，尺寸见各自组件 XML。
                OKButton = new LoginArtButton(LoginSceneLayout.BtnLoginUp, LoginSceneLayout.BtnLoginDown,
                    LoginSceneLayout.LoginOkAt, LoginSceneLayout.LoginOkSz, this);
                OKButton.Click += (o, e) => Login();

                AccountButton = new LoginArtButton(LoginSceneLayout.BtnNewUserUp, LoginSceneLayout.BtnNewUserDown,
                    LoginSceneLayout.LoginNewUserAt, LoginSceneLayout.LoginNewUserSz, this);

                PassButton = new LoginArtButton(LoginSceneLayout.BtnChangePwdUp, LoginSceneLayout.BtnChangePwdDown,
                    LoginSceneLayout.LoginChangePwdAt, LoginSceneLayout.LoginChangePwdSz, this);

                // FGUI：DEditPasswd(156,199,211x26)、DEditAccount(156,142,211x32)。
                PasswordTextBox = new MirTextBox
                {
                    Location = LoginSceneLayout.LoginPasswordAt,
                    Parent = this,
                    Password = true,
                    Size = LoginSceneLayout.LoginPasswordSz,
                    MaxLength = Globals.MaxPasswordLength
                };

                PasswordTextBox.TextBox.TextChanged += PasswordTextBox_TextChanged;
                PasswordTextBox.TextBox.KeyPress += TextBox_KeyPress;
                PasswordTextBox.Text = Settings.Password;

                AccountIDTextBox = new MirTextBox
                {
                    Location = LoginSceneLayout.LoginAccountAt,
                    Parent = this,
                    Size = LoginSceneLayout.LoginAccountSz,
                    MaxLength = Globals.MaxAccountIDLength
                };

                AccountIDTextBox.TextBox.TextChanged += AccountIDTextBox_TextChanged;
                AccountIDTextBox.TextBox.KeyPress += TextBox_KeyPress;
                AccountIDTextBox.Text = Settings.AccountID;

                // 账号密码记忆加固：LoginDialog 作为 MirScene.ActiveScene 的静态初始化一部分，
                // 可能在 CMain.Init 的 await Settings.Load() 完成之前就构造，此时 Settings.AccountID/Password
                // 还是空，构造期预填会落空。故在首次显示（Draw 触发 OnShown→Shown，必晚于 Settings.Load）
                // 时再带出一次已保存值，保证“记住账号密码”生效。Shown 仅触发一次，不干扰后续手动输入。
                Shown += (s, e) =>
                {
                    if (AccountIDTextBox != null) AccountIDTextBox.Text = Settings.AccountID;
                    if (PasswordTextBox != null) PasswordTextBox.Text = Settings.Password;
                    // 恢复存档后强制按当前文本重算有效性与登录按钮状态：
                    // Text 赋值在 text==value 时会提前返回、不触发 TextChanged，导致 _valid 仍是初始 false、
                    // 按钮停留在禁用态（需增删一字再恢复才生效）。这里直接重算一次，保证开局即可点击登录。
                    AccountIDTextBox_TextChanged(AccountIDTextBox, EventArgs.Empty);
                    PasswordTextBox_TextChanged(PasswordTextBox, EventArgs.Empty);
                };

                // 尺寸由 FGUI 布局常量固定（不再依赖贴图库真实尺寸），底图异步到位后再重算一次锚点。
                Anchor = EAnchorType.MiddleCenter;
                AnchorPos = new Point(0, 0);
                ApplyAnchor();
            }


            private void AccountIDTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg =
                    new Regex(@"^[A-Za-z0-9]{" + Globals.MinAccountIDLength + "," + Globals.MaxAccountIDLength + "}$");

                if (string.IsNullOrEmpty(AccountIDTextBox.Text) || !reg.IsMatch(AccountIDTextBox.TextBox.Text))
                {
                    _accountIDValid = false;
                    AccountIDTextBox.Border = !string.IsNullOrEmpty(AccountIDTextBox.Text);
                    AccountIDTextBox.BorderColour = CommonColor.Red;
                }
                else
                {
                    _accountIDValid = true;
                    AccountIDTextBox.Border = true;
                    AccountIDTextBox.BorderColour = CommonColor.Green;
                }
                // 登录按钮可用态取决于账号与密码两者，账号变化也需刷新按钮（之前只在密码框变更时刷新）。
                RefreshLoginButton();
            }
            private void PasswordTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg =
                    new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");

                if (string.IsNullOrEmpty(PasswordTextBox.TextBox.Text) || !reg.IsMatch(PasswordTextBox.TextBox.Text))
                {
                    _passwordValid = false;
                    PasswordTextBox.Border = !string.IsNullOrEmpty(PasswordTextBox.TextBox.Text);
                    PasswordTextBox.BorderColour = CommonColor.Red;
                }
                else
                {
                    _passwordValid = true;
                    PasswordTextBox.Border = true;
                    PasswordTextBox.BorderColour = CommonColor.Green;
                }

                RefreshLoginButton();
            }
            public void TextBox_KeyPress(object sender, TextBoxKeyPressEventArgs e)
            {
                if (sender == null || e.KeyCode != Keys.Enter) return;

                e.Handled = true;

                if (!_accountIDValid)
                {
                    AccountIDTextBox.SetFocus();
                    return;
                }
                if (!_passwordValid)
                {
                    PasswordTextBox.SetFocus();
                    return;
                }

                if (OKButton.Enabled)
                    OKButton.InvokeMouseClick(null);
            }
            private void RefreshLoginButton()
            {
                // 无 Lib 依赖的默认登录界面：始终允许点击登录，凭据合法性交由服务端校验。
                // 否则在本地正则不通过（或没有已保存凭据）时按钮会停在禁用态、点击“没反应”。
                OKButton.Enabled = true;
            }

            private async void Login()
            {
                OKButton.Enabled = false;
                // 记住账号密码：写回 Settings 并持久化到浏览器 IndexedDB（下次启动自动预填）。
                Settings.AccountID = AccountIDTextBox.Text;
                Settings.Password = PasswordTextBox.Text;
                await Settings.Save();
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_Login { AccountID = AccountIDTextBox.Text, Password = PasswordTextBox.Text });
            }

            public override void Show()
            {
                if (Visible) return;
                Visible = true;
                AccountIDTextBox.SetFocus();

                //2026-09-20 我现在不让他自动登陆
                //if (Settings.Password != string.Empty && Settings.AccountID != string.Empty)
                //{
                //    Login();
                //}
            }

            /// <summary>注册成功后回到登录框：带出新账号、清空密码，并重算有效性，
            /// 玩家补完密码按回车/点登录即可。必须显式重算：Text 赋值相同值时不会触发 TextChanged，
            /// 有效性停在旧状态会让回车被 TextBox_KeyPress 拦下。</summary>
            public void PrefillNewAccount(string accountID)
            {
                AccountIDTextBox.Text = accountID;
                PasswordTextBox.Text = string.Empty;
                AccountIDTextBox_TextChanged(AccountIDTextBox, EventArgs.Empty);
                PasswordTextBox_TextChanged(PasswordTextBox, EventArgs.Empty);
            }
            public void Clear()
            {
                AccountIDTextBox.Text = string.Empty;
                PasswordTextBox.Text = string.Empty;
            }


            protected override void Dispose(bool disposing)
            {

                if (disposing)
                {
                    TitleLabel = null;
                    AccountIDLabel = null;
                    PassLabel = null;
                    AccountButton = null;
                    CloseButton = null;
                    OKButton = null;
                    PassButton = null;
                    AccountIDTextBox = null;
                    PasswordTextBox = null;

                }

                base.Dispose(disposing);
            }

        }
    }
}
