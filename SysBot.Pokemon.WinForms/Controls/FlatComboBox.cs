using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms.Controls;

// Native keyboard selection and drop-down behavior with theme-aware chrome.
public sealed class FlatComboBox : ComboBox
{
    private const int WM_PAINT = 0x000F;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(36, 38, 42);

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color ArrowColor { get; set; } = Color.FromArgb(180, 184, 192);

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FocusBorderColor { get; set; } = Color.FromArgb(96, 165, 250);

    private bool _hover;
    private bool _focused;

    public FlatComboBox()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        DrawMode = DrawMode.OwnerDrawFixed;
        // The collapsed control height ≈ ItemHeight + ~6px of vertical chrome padding.
        // 24 produces a ~30px tall control matching the FlatTextBox / FlatNumericUpDown
        // Panel wrappers used elsewhere in the BotsForm row.
        ItemHeight = 24;
        MaxDropDownItems = 12;
        Font = new Font("Segoe UI", 9F, FontStyle.Regular);
        BackColor = Color.FromArgb(30, 32, 36);
        ForeColor = Color.FromArgb(232, 234, 238);
        DrawItem += OnDrawItem;
        MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        MouseLeave += (_, _) => { _hover = false; Invalidate(); };
        GotFocus += (_, _) => { _focused = true; Invalidate(); };
        DropDown += (_, _) => Invalidate();
        DropDownClosed += (_, _) => Invalidate();
        LostFocus += (_, _) => { _focused = false; Invalidate(); };
    }

    // The popup list is a separate Win32 window and doesn't inherit Control.Cursor.
    private PopupCursor? _popupCursor;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var info = new ComboBoxInfo { Size = Marshal.SizeOf<ComboBoxInfo>() };
        if (GetComboBoxInfo(Handle, ref info) && info.List != 0)
        {
            _popupCursor = new PopupCursor(this);
            _popupCursor.AssignHandle(info.List);
        }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        _popupCursor?.ReleaseHandle();
        _popupCursor = null;
        base.OnHandleDestroyed(e);
    }

    private sealed class PopupCursor(FlatComboBox owner) : NativeWindow
    {
        protected override void WndProc(ref Message m)
        {
            const int WM_SETCURSOR = 0x0020, HTCLIENT = 1;
            if (m.Msg == WM_SETCURSOR && (m.LParam & 0xffff) == HTCLIENT)
            {
                Cursor.Current = owner.Cursor;
                m.Result = 1;
                return;
            }
            base.WndProc(ref m);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ComboBoxInfo
    {
        public int Size;
        public Rectangle Item, Button;
        public uint State;
        public nint Combo, Edit, List;
    }

    [DllImport("user32.dll")]
    private static extern bool GetComboBoxInfo(nint combo, ref ComboBoxInfo info);

    private void OnDrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;

        var colors = ThemeManager.CurrentColors;
        string text = GetItemText(Items[e.Index]) ?? string.Empty;
        bool drawingSelectedValue = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color bg = drawingSelectedValue ? BackColor : colors.PanelBase;
        Color fg = colors.ForeColor;

        using (var b = new SolidBrush(bg))
            e.Graphics.FillRectangle(b, e.Bounds);

        if (!drawingSelectedValue && ShouldDrawSeparatorBefore(text, e.Index))
        {
            int y = e.Bounds.Top;
            using var separatorPen = new Pen(ThemeManager.Shade(colors.Shadow, 0.28f), 1);
            e.Graphics.DrawLine(separatorPen, e.Bounds.Left + 6, y, e.Bounds.Right - 6, y);
        }

        if (selected && !drawingSelectedValue)
            DesktopPaint.MenuSelection(e.Graphics, e.Bounds);

        int pad = DesktopPaint.Px(18);
        var textRect = new Rectangle(e.Bounds.X + pad, e.Bounds.Y, e.Bounds.Width - pad - DesktopPaint.Px(6), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, text, e.Font ?? Font, textRect, fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    private static bool ShouldDrawSeparatorBefore(string text, int index)
        => index > 0 && string.Equals(text, "Cute", StringComparison.OrdinalIgnoreCase);

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if ((m.Msg == 0x0317 || m.Msg == 0x0318) && m.WParam != IntPtr.Zero) // print / print client
        {
            using var dc = Graphics.FromHdc(m.WParam);
            PaintChrome(dc);
        }
        else if (m.Msg == WM_PAINT)
        {
            using var g = Graphics.FromHwnd(Handle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PaintChrome(g);
        }
    }

    private void PaintChrome(Graphics g)
    {
        var colors = ThemeManager.CurrentColors;
        int arrowAreaWidth = DesktopPaint.FieldButtonInset;
        DesktopPaint.Field(g, this, _focused, _hover, DesktopPaint.FieldButtons.Dropdown, expanded: DroppedDown);
        int pad = DesktopPaint.Px(12);
        var textBounds = new Rectangle(pad, 0, Width - arrowAreaWidth - pad, Height);
        TextRenderer.DrawText(g, Text, Font, textBounds, Enabled ? ForeColor : colors.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}
