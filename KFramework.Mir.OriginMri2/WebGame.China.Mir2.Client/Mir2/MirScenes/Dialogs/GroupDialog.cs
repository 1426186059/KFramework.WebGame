using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
namespace Client.MirScenes.Dialogs
{
    public sealed class GroupDialog : MirImageControl
    {
        public static bool AllowGroup;
        public static List<string> GroupList = new List<string>();
        public static Dictionary<string, string> GroupMembersMap = new Dictionary<string, string>();

        public MirImageControl TitleLabel;
        public MirButton SwitchButton, CloseButton, AddButton, DelButton;
        public MirLabel[] GroupMembers;

        public GroupDialog()
        {
            // 经典 .Lib 面板图已移除，尺寸显式给出（原尺寸来自图集帧 120）。
            Size = new Size(224, 252);
            Movable = true;
            Sort = true;
            Location = Center;

            GroupMembers = new MirLabel[Globals.MaxGroup];

            GroupMembers[0] = new MirLabel
            {
                AutoSize = true,
                Location = new Point(16, 33),
                Parent = this,
                NotControl = false,
            };

            for (int i = 1; i < GroupMembers.Length; i++)
            {
                GroupMembers[i] = new MirLabel
                {
                    AutoSize = true,
                    Location = new Point(((i + 1) % 2) * 100 + 16, 55 + ((i - 1) / 2) * 20),
                    Parent = this,
                    NotControl = false,
                };
            }

            TitleLabel = new MirImageControl
            {
                Location = new Point(18, 8),
                Parent = this
            };

            CloseButton = new MirButton
            {
                Location = new Point(206, 3),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            CloseButton.Click += (o, e) => Hide();

            SwitchButton = new MirButton
            {
                Location = new Point(25, 219),
                Parent = this,
                Sound = SoundList.ButtonA,
                Hint = LanguageMgr.Get("GroupSwitch")};
            SwitchButton.Click += (o, e) => Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_SwitchGroup { AllowGroup = !AllowGroup });

            AddButton = new MirButton
            {
                Location = new Point(70, 219),
                Parent = this,
                Sound = SoundList.ButtonA,
                Hint = LanguageMgr.Get("GroupAdd")};
            AddButton.Click += (o, e) => AddMember();

            DelButton = new MirButton
            {
                Location = new Point(140, 219),
                Parent = this,
                Sound = SoundList.ButtonA,
                Hint = LanguageMgr.Get("GroupRemove")};
            DelButton.Click += (o, e) => DelMember();

            BeforeDraw += GroupPanel_BeforeDraw;

            GroupList.Clear();
        }

        private void GroupPanel_BeforeDraw(object sender, EventArgs e)
        {
            if (GroupList.Count == 0)
            {
            }
            else
            {
            }
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User.Name)
            {
                AddButton.Visible = false;
                DelButton.Visible = false;
            }
            else
            {
                AddButton.Visible = true;
                DelButton.Visible = true;
            }

            if (AllowGroup)
            {
            }
            else
            {
            }

            for (int i = 0; i < GroupMembers.Length; i++)
                GroupMembers[i].Text = i >= GroupList.Count ? string.Empty : GroupList[i];

            foreach (var player in GroupMembersMap)
            {
                for (int i = 0; i < GroupMembers.Length; i++)
                {
                    string playersName = GroupMembers[i].Text;

                    if (player.Key == playersName)
                        GroupMembers[i].Hint = player.Value;
                }
            }


        }

        public void AddMember(string name)
        {
            if (GroupList.Count >= Globals.MaxGroup)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(LanguageMgr.Get("GroupHasMaxMembers"), ChatType.System);
                return;
            }
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User.Name)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(LanguageMgr.Get("YouAreNotGroupLeader"), ChatType.System);
                return;
            }

            Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_AddMember { Name = name });
        }

        private void AddMember()
        {
            if (GroupList.Count >= Globals.MaxGroup)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(LanguageMgr.Get("GroupHasMaxMembers"), ChatType.System);
                return;
            }
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User.Name)
            {

                GameScene.Scene.ChatDialog.ReceiveChat(LanguageMgr.Get("YouAreNotGroupLeader"), ChatType.System);
                return;
            }

            MirInputBox inputBox = new MirInputBox(LanguageMgr.Get("GroupAddEnterName"));

            inputBox.OKButton.Click += (o, e) =>
            {
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_AddMember { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }
        private void DelMember()
        {
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User.Name)
            {

                GameScene.Scene.ChatDialog.ReceiveChat(LanguageMgr.Get("YouAreNotGroupLeader"), ChatType.System);
                return;
            }

            MirInputBox inputBox = new MirInputBox(LanguageMgr.Get("GroupRemoveEnterName"));

            inputBox.OKButton.Click += (o, e) =>
            {
                Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_DelMember { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }
    }
}
