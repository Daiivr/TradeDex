#nullable enable
using SysBot.Pokemon.Localization;
using System.Drawing;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms;

partial class BotController
{
    private readonly System.ComponentModel.IContainer components = new System.ComponentModel.Container();
    private Label lblStatus = null!;
    private Label lblConnectionInfo = null!;
    private Label lblLastLogTime = null!;
    private Label lblConnectionName = null!;
    private Label lblBotMeta = null!;
    private Button btnActions = null!;
    private ContextMenuStrip RCMenu = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AppLocalization.LanguageChanged -= OnLanguageChanged;
            if (RCMenu is { IsDisposed: false }) ClearCommands();
            components.Dispose();
            if (_pikachu is not null)
            {
                var image = _pikachu.Image;
                _pikachu.Image = null;
                image?.Dispose();
            }
            _pikachuStream?.Dispose();
            foreach (Font font in _rowFonts)
                font.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        Name = "BotController";
        Size = new Size(S(700), S(108));
        Margin = new Padding(0, 0, 0, S(10));
        Padding = Padding.Empty;
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.ListItem;

        lblConnectionName = RowLabel("lblConnectionName", "Segoe UI Semibold", 13.5F);
        lblConnectionName.TextChanged += (_, _) => AccessibleName = lblConnectionName.Text;
        lblStatus = RowLabel("lblStatus", "Segoe UI", 8.5F, FontStyle.Bold);
        lblStatus.TextChanged += (_, _) => AccessibleDescription = lblStatus.Text;
        lblBotMeta = RowLabel("lblBotMeta", "Segoe UI Semibold", 9.5F);
        lblLastLogTime = RowLabel("lblLastLogTime", "Segoe UI", 9.5F);
        lblConnectionInfo = RowLabel("lblConnectionInfo", "Segoe UI", 9.5F);

        btnActions = new ActionButton
        {
            Name = "btnActions",
            Font = RowFont("Segoe UI Semibold", 9.5F),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            AccessibleRole = AccessibleRole.ButtonMenu,
            TabIndex = 0,
        };
        btnActions.Click += BtnActions_Click;
        btnActions.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Down) return;
            e.SuppressKeyPress = true;
            BtnActions_Click(btnActions, e);
        };
        Controls.Add(btnActions);

        RCMenu = new ContextMenuStrip(components)
        {
            Name = "RCMenu",
            Font = btnActions.Font,
            Renderer = new CommandMenuRenderer(),
            ImageScalingSize = new Size(S(16), S(16)),
        };
        RCMenu.Opening += RcMenuOnOpening;
        ContextMenuStrip = RCMenu;
        ResumeLayout(false);
    }

    private readonly System.Collections.Generic.List<Font> _rowFonts = [];

    private Font RowFont(string family, float size, FontStyle style = FontStyle.Regular)
    {
        var font = new Font(family, size, style);
        _rowFonts.Add(font);
        return font;
    }

    private Label RowLabel(string name, string family, float size, FontStyle style = FontStyle.Regular)
    {
        var label = new Label
        {
            Name = name,
            Font = RowFont(family, size, style),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false,
            Cursor = Cursors.Hand,
            TabStop = false,
        };
        label.Click += SelectRow;
        label.TextChanged += (_, _) => PerformLayout();
        Controls.Add(label);
        return label;
    }
}
