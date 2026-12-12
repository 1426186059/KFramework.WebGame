using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;

namespace Client.MirScenes.Dialogs
{
    public sealed class ReportDialog : MirImageControl
    {
        MirDropDownBox ReportType;
        MirButton SendButton, CloseButton;
        MirTextBox MessageArea;

        public ReportDialog()
        {
            Movable = true;
            Sort = true;
            Location = Center;

            CloseButton = new MirButton
            {
                Location = new Point(336, 3),
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            CloseButton.Click += (o, e) => Hide();

            ReportType = new MirDropDownBox()
            {
                Parent = this,
                Location = new Point(12, 35),
                Size = new Size(170, 14),
                ForeColour = CommonColor.White,
                Visible = true,
                Enabled = true,
            };
            ReportType.Items.Add(LanguageMgr.Get("SelectReportType"));
            ReportType.Items.Add(LanguageMgr.Get("SubmitBug"));
            ReportType.Items.Add(LanguageMgr.Get("ReportPlayer"));

            MessageArea = new MirTextBox
            {
                Parent = this,
                Location = new Point(12, 57),
                Size = new Size(330, 150),
                Font = FontConst.F8,
            };

            MessageArea.MultiLine();

            SendButton = new MirButton
            {
                Parent = this,
                Sound = SoundList.ButtonA,
                Location = new Point(260, 219)
            };
            SendButton.Click += SendButton_Click;

        }

        void SendButton_Click(object sender, EventArgs e)
        {
            throw new NotImplementedException();
        }
    }
}
