using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SysBot.Pokemon.WinForms.Controls;

namespace SysBot.Pokemon.WinForms;

// App-local WinForms cursors. No changes to the Windows pointer scheme.
internal static class GameCursors
{
    private sealed record Pair(Cursor Arrow, Cursor Hand);
    private static readonly Pair SystemPair = new(Cursors.Default, Cursors.Hand);
    private static readonly Dictionary<ProgramMode, Pair> Cache = [];

    internal static Cursor Hand => Current.Hand;

    private static Pair Current
    {
        get
        {
            if (SystemInformation.HighContrast)
                return SystemPair;

            var mode = Main.Config.Mode;
            if (Cache.TryGetValue(mode, out var pair))
                return pair;

            // TradeDex runs SystemAware. Generate both at the system scale once per game.
            int size = Math.Max(SystemInformation.CursorSize.Width, DesktopPaint.Px(32));
            Cursor? arrow = null;
            try
            {
                arrow = Create(mode, size, hand: false);
                pair = new Pair(arrow, Create(mode, size, hand: true));
            }
            catch (Exception ex) when (ex is Win32Exception or ExternalException or ArgumentException)
            {
                if (arrow != null) Release(arrow);
                pair = SystemPair;
            }
            return Cache[mode] = pair;
        }
    }

    internal static void Apply(Form window)
    {
        window.SystemColorsChanged -= Refresh;
        window.SystemColorsChanged += Refresh;
        ApplyTree(window, Current);
    }

    private static void Refresh(object? sender, EventArgs e)
    {
        if (sender is Form window) ApplyTree(window, Current);
    }

    private static void ChildAdded(object? sender, ControlEventArgs e)
    {
        if (e.Control is { } child) ApplyTree(child, Current);
    }

    private static void ApplyTree(Control control, Pair pair)
    {
        // Ordinary descendants inherit the form arrow. Preserve text, resize and drag cursors.
        if (control is Form)
            control.Cursor = pair.Arrow;
        else if (control is ButtonBase or FlatComboBox || IsHand(control.Cursor))
            control.Cursor = pair.Hand;

        if (control.ContextMenuStrip is { } menu)
            menu.Cursor = pair.Hand;

        // Rows, tab pages and dialog buttons may be created after the initial theme pass.
        control.ControlAdded -= ChildAdded;
        control.ControlAdded += ChildAdded;
        foreach (Control child in control.Controls)
            ApplyTree(child, pair);
    }

    private static bool IsHand(Cursor cursor)
    {
        if (cursor == Cursors.Hand) return true;
        foreach (var pair in Cache.Values)
            if (ReferenceEquals(cursor, pair.Hand)) return true;
        return false;
    }

    private static Cursor Create(ProgramMode mode, int size, bool hand)
    {
        using var pixels = GameCursorArtwork.Render(mode, size, hand);
        var info = new IconInfo
        {
            HotX = (int)Math.Round((hand ? 10 : 1) * size / 32f),
            HotY = (int)Math.Round(size / 32f),
        };
        try
        {
            info.Color = pixels.GetHbitmap(Color.FromArgb(0));
            info.Mask = CreateBitmap(size, size, 1, 1, new byte[((size + 15) / 16) * 2 * size]);
            if (info.Mask == 0) throw new Win32Exception();
            nint handle = CreateIconIndirect(ref info);
            if (handle == 0) throw new Win32Exception();
            return new Cursor(handle);
        }
        finally
        {
            // CreateIconIndirect copies both bitmaps.
            if (info.Color != 0) DeleteObject(info.Color);
            if (info.Mask != 0) DeleteObject(info.Mask);
        }
    }

    internal static void Shutdown()
    {
        foreach (var pair in Cache.Values)
        {
            if (ReferenceEquals(pair, SystemPair)) continue;
            Release(pair.Arrow);
            Release(pair.Hand);
        }
        Cache.Clear();
    }

    private static void Release(Cursor cursor)
    {
        // Cursor(IntPtr) borrows the handle. Only our generated cursors are owned here.
        nint handle = cursor.Handle;
        cursor.Dispose();
        DestroyIcon(handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int IsIcon, HotX, HotY;
        public nint Mask, Color;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint CreateIconIndirect(ref IconInfo info);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateBitmap(int width, int height, uint planes, uint bits, byte[] data);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint bitmap);
}
