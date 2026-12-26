using System.Drawing;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms;

partial class HubForm
{
    private readonly Font _gridFont = new("Segoe UI", 10.5F);
    private readonly Font _compactGridFont = new("Segoe UI", 9.5F);
    private PropertyGrid PG_Hub = null!;

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _gridFont.Dispose();
            _compactGridFont.Dispose();
        }
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        PG_Hub = new PropertyGrid
        {
            Name = "PG_Hub",
            Dock = DockStyle.Fill,
            Font = _gridFont,
            ToolbarVisible = false,
            HelpVisible = true,
            TabIndex = 0,
        };
        PG_Hub.SizeChanged += (_, _) =>
        {
            var font = PG_Hub.Width < DesktopPaint.Px(705) ? _compactGridFont : _gridFont;
            if (PG_Hub.Font != font) PG_Hub.Font = font;
        };
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(860, 534);
        Name = "HubForm";
        ResumeLayout(false);
    }
}
