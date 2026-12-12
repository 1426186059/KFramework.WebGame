using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;

namespace Client.MirScenes.Dialogs
{
    public class ChatOptionDialog : MirImageControl
    {
        public MirButton FilterTabButton, ChatTabButton;
        public MirButton CloseButton;

        public MirButton AllButton, GeneralButton, WhisperButton, ShoutButton, SystemButton, GroupButton, GuildButton;
        public MirButton TransparencyOnButton, TransparencyOffButton;

        public bool AllFiltersOff = true;

        public ChatOptionDialog()
        {
            Size = new Size(224, 180);
            Movable = true;
            Sort = true;
            Location = new Point((Settings.ScreenWidth - Size.Width) / 2, (Settings.ScreenHeight - Size.Height) / 2);

            BeforeDraw += ChatFilterPanel_BeforeDraw;

            FilterTabButton = new MirButton
            {
                Parent = this,
                Sound = SoundList.ButtonA,
                Location = new Point(8, 8)
            };
            FilterTabButton.Click += (o, e) => SwitchTab(0);

            ChatTabButton = new MirButton
            {
                Parent = this,
                Sound = SoundList.ButtonA,
                Location = new Point(78, 8)
            };
            ChatTabButton.Click += (o, e) => SwitchTab(1);

            CloseButton = new MirButton
            {
                Location = new Point(198, 3),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            CloseButton.Click += (o, e) => Hide();


            AllButton = new MirButton
            {
                Parent = this,
                Location = new Point(74, 47),
                Sound = SoundList.ButtonA,
                Size = new Size(16, 12)
            };
            AllButton.Click += (o, e) => ToggleAllFilters();

            GeneralButton = new MirButton
            {
                Parent = this,
                Location = new Point(40, 69),
                Sound = SoundList.ButtonA
            };
            GeneralButton.Click += (o, e) =>
            {
                Settings.FilterNormalChat = !Settings.FilterNormalChat;
                CheckAllFilters();
            };

            WhisperButton = new MirButton
            {
                Parent = this,
                Location = new Point(40, 92),
                Sound = SoundList.ButtonA
            };
            WhisperButton.Click += (o, e) =>
            {
                Settings.FilterWhisperChat = !Settings.FilterWhisperChat;
                CheckAllFilters();
            };

            ShoutButton = new MirButton
            {
                Parent = this,
                Location = new Point(40, 115),
                Sound = SoundList.ButtonA
            };
            ShoutButton.Click += (o, e) =>
            {
                Settings.FilterShoutChat = !Settings.FilterShoutChat;
                CheckAllFilters();
            };

            SystemButton = new MirButton
            {
                Parent = this,
                Location = new Point(40, 138),
                Sound = SoundList.ButtonA
            };
            SystemButton.Click += (o, e) =>
            {
                Settings.FilterSystemChat = !Settings.FilterSystemChat;
                CheckAllFilters();
            };

            GroupButton = new MirButton
            {
                Parent = this,
                Location = new Point(135, 115),
                Sound = SoundList.ButtonA
            };
            GroupButton.Click += (o, e) =>
            {
                Settings.FilterGroupChat = !Settings.FilterGroupChat;
                CheckAllFilters();
            };

            GuildButton = new MirButton
            {
                Parent = this,
                Location = new Point(135, 138),
                Sound = SoundList.ButtonA
            };
            GuildButton.Click += (o, e) =>
            {
                Settings.FilterGuildChat = !Settings.FilterGuildChat;
                CheckAllFilters();
            };



            TransparencyOffButton = new MirButton
            {
                Location = new Point(45, 90),
                Parent = this,
                Sound = SoundList.ButtonA,
                Visible = false
            };
            TransparencyOffButton.Click += (o, e) =>
            {
                Settings.TransparentChat = false;
                UpdateTransparency();
            };

            TransparencyOnButton = new MirButton
            {
                Location = new Point(115, 90),
                Parent = this,
                Sound = SoundList.ButtonA,
                Visible = false
            };
            TransparencyOnButton.Click += (o, e) =>
            {
                Settings.TransparentChat = true;
                UpdateTransparency();
            };


            CheckAllFilters();
            UpdateTransparency();
        }

        private void ChatFilterPanel_BeforeDraw(object sender, EventArgs e)
        {

        }

        private void SwitchTab(int tab = 0)
        {
            if(tab == 0)
            {

                //Show all buttons on filter tab
                AllButton.Visible = true;
                GeneralButton.Visible = true;
                WhisperButton.Visible = true;
                ShoutButton.Visible = true;
                SystemButton.Visible = true;
                GroupButton.Visible = true;
                GuildButton.Visible = true;

                //hide all transparency buttons
                TransparencyOffButton.Visible = false;
                TransparencyOnButton.Visible = false;
            }
            else if(tab == 1)
            {

                //Hide all buttons on filter tab
                AllButton.Visible = false;
                GeneralButton.Visible = false;
                WhisperButton.Visible = false;
                ShoutButton.Visible = false;
                SystemButton.Visible = false;
                GroupButton.Visible = false;
                GuildButton.Visible = false;

                //show all transparency buttons
                TransparencyOffButton.Visible = true;
                TransparencyOnButton.Visible = true;
            }
        }

        private void CheckAllFilters()
        {
            if (!Settings.FilterNormalChat && !Settings.FilterWhisperChat 
                && !Settings.FilterShoutChat && !Settings.FilterSystemChat
                && !Settings.FilterGroupChat && !Settings.FilterGuildChat)
            {
                AllFiltersOff = true;
            }
            else
            {
                AllFiltersOff = false;
            }

            GameScene.Scene.ChatDialog.Update();
        }
        private void ToggleAllFilters()
        {
            if(AllFiltersOff)
            {
                //turn all filters on
                Settings.FilterNormalChat = true;
                Settings.FilterWhisperChat = true;
                Settings.FilterShoutChat = true;
                Settings.FilterSystemChat = true;
                Settings.FilterGroupChat = true;
                Settings.FilterGuildChat = true;

            }
            else
            {
                //turn all filters off
                Settings.FilterNormalChat = false;
                Settings.FilterWhisperChat = false;
                Settings.FilterShoutChat = false;
                Settings.FilterSystemChat = false;
                Settings.FilterGroupChat = false;
                Settings.FilterGuildChat = false;

            }

            AllFiltersOff = !AllFiltersOff;

            GameScene.Scene.ChatDialog.Update();
        }

        private void UpdateTransparency()
        {
            if (Settings.TransparentChat)
            {
                GameScene.Scene.ChatDialog.ForeColour = CommonColor.FromArgb(15, 0, 0);
                GameScene.Scene.ChatDialog.BackColour = CommonColor.FromArgb(15, 0, 0);
                GameScene.Scene.ChatDialog.Opacity = 0.8f;


            }
            else
            {
                GameScene.Scene.ChatDialog.ForeColour = CommonColor.White;
                GameScene.Scene.ChatDialog.BackColour = CommonColor.White;
                GameScene.Scene.ChatDialog.Opacity = 1;


            }
        }

        public void Toggle()
        {
            if (!Visible)
                Show();
            else
                Hide();
        }
    }
}
