using System.Drawing;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms;

partial class LogsForm
{
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _menu.Dispose();
            _logFont.Dispose();
            _emptyFont.Dispose();
        }
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(860, 534);
        Name = "LogsForm";
        ResumeLayout(false);
    }
}
