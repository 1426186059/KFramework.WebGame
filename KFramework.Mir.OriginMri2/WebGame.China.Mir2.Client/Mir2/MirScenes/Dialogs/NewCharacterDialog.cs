using System.Text.RegularExpressions;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;

namespace Client.MirScenes.Dialogs
{
    public sealed class NewCharacterDialog : MirImageControl
    {
        private static readonly Regex Reg = new Regex(@"^[A-Za-z0-9]|[\u4e00-\u9fa5]{" + Globals.MinCharacterNameLength + "," + Globals.MaxCharacterNameLength + "}$");

        public MirImageControl TitleLabel;
        public MirAnimatedControl CharacterDisplay;

        public MirButton OKButton,
            CancelButton,
            WarriorButton,
            WizardButton,
            TaoistButton,
            AssassinButton,
            ArcherButton,
            MaleButton,
            FemaleButton;

        public MirTextBox NameTextBox;

        public MirLabel Description;

        public MirClass Class;
        public MirGender Gender;


        public readonly string WarriorDescription = LanguageMgr.Get("WarriorsDescription");

        public readonly string WizardDescription = LanguageMgr.Get("WizardsDescription");

        public readonly string TaoistDescription = LanguageMgr.Get("TaoistsDescription");

        public readonly string AssassinDescription = LanguageMgr.Get("AssassinsDescription");

        public readonly string ArcherDescription = LanguageMgr.Get("ArchersDescription");


        public NewCharacterDialog()
        {
            Location = new Point((Settings.ScreenWidth - Size.Width) / 2, (Settings.ScreenHeight - Size.Height) / 2);
            Modal = true;

            TitleLabel = new MirImageControl
            {
                Location = new Point(206, 11),
                Parent = this,
            };

            CancelButton = new MirButton
            {
                Location = new Point(425, 425),
                Parent = this,
            };
            CancelButton.Click += (o, e) => Hide();

            OKButton = new MirButton
            {
                Enabled = false,
                Location = new Point(160, 425),
                Parent = this,
            };
            OKButton.Click += (o, e) => CreateCharacter();

            NameTextBox = new MirTextBox
            {
                Location = new Point(325, 268),
                Parent = this,
                Size = new Size(240, 20),
                MaxLength = Globals.MaxCharacterNameLength
            };
            NameTextBox.TextBox.KeyPress += TextBox_KeyPress;
            NameTextBox.TextBox.TextChanged += CharacterNameTextBox_TextChanged;
            NameTextBox.SetFocus();

            CharacterDisplay = new MirAnimatedControl
            {
                Animated = true,
                AnimationCount = 16,
                AnimationDelay = 250,
                Location = new Point(120, 250),
                Parent = this,
                UseOffSet = true,
            };


            WarriorButton = new MirButton
            {
                Location = new Point(323, 296),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            WarriorButton.Click += (o, e) =>
            {
                Class = MirClass.Warrior;
                UpdateInterface();
            };


            WizardButton = new MirButton
            {
                Location = new Point(373, 296),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            WizardButton.Click += (o, e) =>
            {
                Class = MirClass.Wizard;
                UpdateInterface();
            };


            TaoistButton = new MirButton
            {
                Location = new Point(423, 296),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            TaoistButton.Click += (o, e) =>
            {
                Class = MirClass.Taoist;
                UpdateInterface();
            };

            AssassinButton = new MirButton
            {
                Location = new Point(473, 296),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            AssassinButton.Click += (o, e) =>
            {
                Class = MirClass.Assassin;
                UpdateInterface();
            };

            ArcherButton = new MirButton
            {
                Location = new Point(523, 296),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            ArcherButton.Click += (o, e) =>
            {
                Class = MirClass.Archer;
                UpdateInterface();
            };


            MaleButton = new MirButton
            {
                Location = new Point(323, 343),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            MaleButton.Click += (o, e) =>
            {
                Gender = MirGender.Male;
                UpdateInterface();
            };

            FemaleButton = new MirButton
            {
                Location = new Point(373, 343),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            FemaleButton.Click += (o, e) =>
            {
                Gender = MirGender.Female;
                UpdateInterface();
            };

            Description = new MirLabel
            {
                Border = true,
                Location = new Point(279, 70),
                Parent = this,
                Size = new Size(278, 170),
                Text = WarriorDescription,
            };
        }

        public override void Show()
        {
            base.Show();

            Class = MirClass.Warrior;
            Gender = MirGender.Male;
            NameTextBox.Text = string.Empty;

            UpdateInterface();
        }

        private void TextBox_KeyPress(object sender, TextBoxKeyPressEventArgs e)
        {
            if (sender == null) return;
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;

            if (OKButton.Enabled)
                OKButton.InvokeMouseClick(null);
        }

        private void CharacterNameTextBox_TextChanged(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(NameTextBox.Text))
            {
                OKButton.Enabled = false;
                NameTextBox.Border = false;
            }
            else if (!Reg.IsMatch(NameTextBox.Text))
            {
                OKButton.Enabled = false;
                NameTextBox.Border = true;
                NameTextBox.BorderColour = CommonColor.Red;
            }
            else
            {
                OKButton.Enabled = true;
                NameTextBox.Border = true;
                NameTextBox.BorderColour = CommonColor.Green;
            }
        }

        public event EventHandler OnCreateCharacter;

        private void CreateCharacter()
        {
            OKButton.Enabled = false;

            if (OnCreateCharacter != null)
                OnCreateCharacter.Invoke(this, EventArgs.Empty);
        }

        private void UpdateInterface()
        {


            switch (Gender)
            {
                case MirGender.Male:
                    break;
                case MirGender.Female:
                    break;
            }

            switch (Class)
            {
                case MirClass.Warrior:
                    Description.Text = WarriorDescription;
                    break;
                case MirClass.Wizard:
                    Description.Text = WizardDescription;
                    break;
                case MirClass.Taoist:
                    Description.Text = TaoistDescription;
                    break;
                case MirClass.Assassin:
                    Description.Text = AssassinDescription;
                    break;
                case MirClass.Archer:
                    Description.Text = ArcherDescription;
                    break;
            }

            //CharacterDisplay.Index = ((byte)_class + 1) * 20 + (byte)_gender * 280;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            OnCreateCharacter = null;
        }
    }
}