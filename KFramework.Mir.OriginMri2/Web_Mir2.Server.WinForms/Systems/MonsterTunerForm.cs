using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirObjects;

namespace Server.MirForms.Systems
{
    public partial class MonsterTunerForm : Form
    {
        public Envir Envir => SMain.Envir;

        public MonsterTunerForm()
        {
            InitializeComponent();
            
            for (int i = 0; i < Envir.MonsterInfoList.Count; i++)
            {
                SelectMonsterComboBox.Items.Add(Envir.MonsterInfoList[i]);
            }
        }

        private void SelectMonsterComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            ComboBox comboBox = (ComboBox)sender;

            MonsterInfoRunItem monster = (MonsterInfoRunItem)comboBox.SelectedItem;

            if (monster == null) return;

            MonsterNameTextBox.Text = monster.Name;
            HPTextBox.Text = monster.Stats[(int)Stat.HP].ToString();
            EffectTextBox.Text = monster.Effect.ToString();
            LevelTextBox.Text = monster.Level.ToString();
            ViewRangeTextBox.Text = monster.ViewRange.ToString();
            CoolEyeTextBox.Text = monster.CoolEye.ToString();
            MinACTextBox.Text = monster.Stats[(int)Stat.MinAC].ToString();
            MaxACTextBox.Text = monster.Stats[(int)Stat.MaxAC].ToString();
            MinMACTextBox.Text = monster.Stats[(int)Stat.MinMAC].ToString();
            MaxMACTextBox.Text = monster.Stats[(int)Stat.MaxMAC].ToString();
            MinDCTextBox.Text = monster.Stats[(int)Stat.MinDC].ToString();
            MaxDCTextBox.Text = monster.Stats[(int)Stat.MaxDC].ToString();
            MinMCTextBox.Text = monster.Stats[(int)Stat.MinMC].ToString();
            MaxMCTextBox.Text = monster.Stats[(int)Stat.MaxMC].ToString();
            MinSCTextBox.Text = monster.Stats[(int)Stat.MinSC].ToString();
            MaxSCTextBox.Text = monster.Stats[(int)Stat.MaxSC].ToString();
            AccuracyTextBox.Text = monster.Stats[(int)Stat.Accuracy].ToString();
            AgilityTextBox.Text = monster.Stats[(int)Stat.Agility].ToString();
            ASpeedTextBox.Text = monster.AttackSpeed.ToString();
            MSpeedTextBox.Text = monster.MoveSpeed.ToString();
        }

        private void updateButton_Click(object sender, EventArgs e)
        {
            MonsterInfoRunItem monster = (MonsterInfoRunItem)SelectMonsterComboBox.SelectedItem;

            if (monster == null) return;

            try
            {
                monster.Stats[(int)Stat.HP] = int.Parse(HPTextBox.Text);
                monster.Info.Effect = byte.Parse(EffectTextBox.Text);
                monster.Info.Level = ushort.Parse(LevelTextBox.Text);
                monster.Info.ViewRange = byte.Parse(ViewRangeTextBox.Text);
                monster.Info.CoolEye = byte.Parse(CoolEyeTextBox.Text);
                monster.Stats[(int)Stat.MinAC] = ushort.Parse(MinACTextBox.Text);
                monster.Stats[(int)Stat.MaxAC] = ushort.Parse(MaxACTextBox.Text);
                monster.Stats[(int)Stat.MinMAC] = ushort.Parse(MinMACTextBox.Text);
                monster.Stats[(int)Stat.MaxMAC] = ushort.Parse(MaxMACTextBox.Text);
                monster.Stats[(int)Stat.MinDC] = ushort.Parse(MinDCTextBox.Text);
                monster.Stats[(int)Stat.MaxDC] = ushort.Parse(MaxDCTextBox.Text);
                monster.Stats[(int)Stat.MinMC] = ushort.Parse(MinMCTextBox.Text);
                monster.Stats[(int)Stat.MaxMC] = ushort.Parse(MaxMCTextBox.Text);
                monster.Stats[(int)Stat.MinSC] = ushort.Parse(MinSCTextBox.Text);
                monster.Stats[(int)Stat.MaxSC] = ushort.Parse(MaxSCTextBox.Text);
                monster.Stats[(int)Stat.Accuracy] = byte.Parse(AccuracyTextBox.Text);
                monster.Stats[(int)Stat.Agility] = byte.Parse(AgilityTextBox.Text);
                monster.Info.AttackSpeed = ushort.Parse(ASpeedTextBox.Text);
                monster.Info.MoveSpeed = ushort.Parse(MSpeedTextBox.Text);
            }
            catch
            {
                MessageBox.Show("Value validation failed. Please correct before updating", "Notice",
                MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                return;
            }

            foreach (var item in Envir.Objects)
            {
                if (item.Race != ObjectType.Monster) continue;

                MonsterObject mob = (MonsterObject)item;

                mob.RefreshAll();
            }
        }

        private void SaveButton_Click(object sender, EventArgs e)
        {
            for (int i = 0; i < SelectMonsterComboBox.Items.Count; i++)
            {
                MonsterInfoRunItem mob = (MonsterInfoRunItem)SelectMonsterComboBox.Items[i];

                if (mob == null) continue;

                if (Envir.MonsterInfoList[i].Index != mob.Index) break;

                Envir.MonsterInfoList[i] = mob;
            }

        }
    }
}
