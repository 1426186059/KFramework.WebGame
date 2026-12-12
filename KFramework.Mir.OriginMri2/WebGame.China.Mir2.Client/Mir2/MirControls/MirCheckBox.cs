using Client.MirSounds;

namespace Client.MirControls
{
    public class MirCheckBox : MirButton
    {

        private bool _checked;
        public bool Checked
        {
            get { return _checked; }
            set { _checked = value; Redraw(); }
        }

        private new MirLabel _label;

        private new bool _center;
        public bool CenterLabelText
        {
            get
            {
                return _center;
            }
            set
            {
                _center = value;
                if (_center)
                {
                    _label.Size = Size;
                    _label.DrawFormat = new TextStyle(TextAnchor.MiddleCenter);
                }
                else
                    _label.AutoSize = true;
            }
        }

        public string LabelText
        {
            set
            {
                if (_label == null || _label.IsDisposed)
                    return;
                _label.Text = value;
                _label.Visible = !string.IsNullOrEmpty(value);
            }
        }

        public MirCheckBox()
        {
            Sound = SoundList.ButtonB;
            Click += MirCheckBox_Click;

            _label = new MirLabel
            {
                AutoSize = true,
                NotControl = true,
                Location = new Point(15, -2),
                Parent = this
            };
        }

        private void MirCheckBox_Click(object sender, EventArgs e)
        {
            Checked = !Checked;
            Redraw();
        }
    }
}
