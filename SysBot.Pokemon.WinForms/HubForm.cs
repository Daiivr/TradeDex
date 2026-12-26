using FontAwesome.Sharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.WinForms.Helpers;

namespace SysBot.Pokemon.WinForms;

public partial class HubForm : Form
{
    private readonly object _hubConfig;
    private readonly WorkspaceToolbar _toolbar;
    private readonly FancyButton _categories = new() { Glyph = IconChar.LayerGroup };
    private readonly FancyButton _alphabetical = new() { Glyph = IconChar.ArrowDownAZ, Text = "A–Z" };
    private readonly FancyButton _collapse = new() { Glyph = IconChar.AnglesUp };
    private readonly WorkspaceSurface _surface = new();
    private AppLanguage? _language;
    private int _match;

    public HubForm(object selectedObject)
    {
        InitializeComponent();
        _hubConfig = selectedObject;
        Padding = WorkspaceToolbar.Insets;
        _toolbar = new WorkspaceToolbar(_categories, _alphabetical, _collapse);
        _surface.Controls.Add(PG_Hub);
        Controls.Add(_surface);
        Controls.Add(_toolbar);

        _categories.Click += (_, _) => ChangeSort(PropertySort.Categorized);
        _alphabetical.Click += (_, _) => ChangeSort(PropertySort.Alphabetical);
        _collapse.Click += (_, _) =>
        {
            _toolbar.Search.Clear();
            PG_Hub.CollapseAllGridItems();
        };
        _toolbar.Search.TextChanged += (_, _) => FindSetting(0);
        PG_Hub.PropertySort = PropertySort.Categorized;
        DarkScrollHelper.ApplyScrollBarsRecursive(PG_Hub);
        ApplyLocalization();
        ApplyTheme();

        FormClosed += (_, _) =>
        {
            PG_Hub.Refresh();
            Main.Instance?.SaveCurrentConfig();
        };
    }

    public void ApplyLocalization()
    {
        // The shell also asks for a refresh on hover. Keep the open editor intact.
        if (_language == AppLocalization.Language)
            return;
        _language = AppLocalization.Language;
        Text = AppLocalization.Get(LocalizationKeys.NavHub);
        _categories.Text = AppLocalization.Get(LocalizationKeys.HubCategories);
        _collapse.Text = AppLocalization.Get(LocalizationKeys.HubCollapse);
        _toolbar.Localize(LocalizationKeys.HubFind);
        LocalizedPropertyGrid.RefreshObject(_hubConfig);
        PG_Hub.SelectedObject = null;
        PG_Hub.SelectedObject = _hubConfig;
        FindSetting(0);
    }

    public void ApplyTheme()
    {
        var colors = ThemeManager.CurrentColors;
        BackColor = colors.Background;
        _surface.ApplyTheme();
        _toolbar.ApplyTheme();
        PG_Hub.BackColor = PG_Hub.ViewBackColor = colors.PanelBase;
        PG_Hub.ViewForeColor = PG_Hub.CommandsForeColor = PG_Hub.HelpForeColor = colors.ForeColor;
        PG_Hub.DisabledItemForeColor = colors.Muted;
        PG_Hub.LineColor = colors.Shadow;
        PG_Hub.CategoryForeColor = ThemeManager.GameAccent;
        PG_Hub.CategorySplitterColor = ThemeManager.Blend(colors.Shadow, ThemeManager.GameAccent, .12f);
        PG_Hub.ViewBorderColor = colors.PanelBase;
        PG_Hub.SelectedItemWithFocusBackColor = ThemeManager.Blend(colors.PanelBase, ThemeManager.GameAccent, .22f);
        PG_Hub.SelectedItemWithFocusForeColor = colors.ForeColor;
        PG_Hub.CommandsBackColor = colors.PanelBase;
        PG_Hub.CommandsLinkColor = PG_Hub.CommandsActiveLinkColor = ThemeManager.GameAccent;
        PG_Hub.CommandsDisabledLinkColor = colors.Muted;
        PG_Hub.HelpBackColor = ThemeManager.Blend(colors.PanelBase, colors.Hover, .7f);
        PG_Hub.CommandsBorderColor = PG_Hub.HelpBorderColor = PG_Hub.CategorySplitterColor;
        UpdateSortButtons();
    }

    private void ChangeSort(PropertySort sort)
    {
        PG_Hub.PropertySort = sort;
        UpdateSortButtons();
        FindSetting(0);
    }

    private void UpdateSortButtons()
    {
        _categories.Primary = PG_Hub.PropertySort == PropertySort.Categorized;
        _alphabetical.Primary = !_categories.Primary;
        _toolbar.Invalidate(true);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        => _toolbar.HandleShortcut(keyData, FindSetting) || base.ProcessCmdKey(ref msg, keyData);

    private void FindSetting(int step)
    {
        var query = _toolbar.Search.Text.Trim();
        var root = PG_Hub.SelectedGridItem;
        if (query.Length == 0 || root == null)
        {
            _toolbar.SetResult(string.Empty);
            return;
        }
        while (root.Parent != null)
            root = root.Parent;

        // Navigate the real grid so collection editors, converters, help and the
        // underlying settings instance remain attached while moving between hits.
        List<GridItem> matches = [];
        FindNames(root, query, matches, 0);
        if (matches.Count == 0)
        {
            _toolbar.SetResult(AppLocalization.Get(LocalizationKeys.LogsNoMatches));
            return;
        }
        _match = step == 0 ? 0 : (_match + matches.Count + step) % matches.Count;
        var hit = matches[_match];
        var search = _toolbar.Search;
        bool typing = search.Focused;
        int start = search.SelectionStart;
        int length = search.SelectionLength;
        ExpandParents(hit);
        PG_Hub.SelectedGridItem = hit;
        if (typing && !search.Focused)
        {
            search.Focus();
            search.Select(start, length);
        }
        _toolbar.SetResult($"{_match + 1} / {matches.Count}");
    }

    private static void ExpandParents(GridItem item)
    {
        if (item.Parent is not { } parent || parent.GridItemType == GridItemType.Root)
            return;
        ExpandParents(parent);
        if (parent.Expandable && !parent.Expanded)
            parent.Expanded = true;
    }

    private static void FindNames(GridItem parent, string query, List<GridItem> matches, int depth)
    {
        // Search labels only. Never search, cache or echo private setting values.
        var comparer = AppLocalization.Culture.CompareInfo;
        foreach (GridItem item in parent.GridItems)
        {
            if (item.Label is { } label && comparer.IndexOf(label, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                matches.Add(item);
            // Bound traversal even if a custom settings type references itself.
            if (depth < 5 && item.Expandable && item.GridItemType != GridItemType.ArrayValue)
                FindNames(item, query, matches, depth + 1);
        }
    }
}

// Shared by the settings and log views. All text input and buttons remain native
// controls, with the painted outline, magnifier and match count outside the text.
internal sealed class WorkspaceToolbar : Panel
{
    public static Padding Insets => new(S(24), S(18), S(24), S(20));
    internal TextBox Search { get; } = new() { BorderStyle = BorderStyle.None, TabIndex = 0 };
    private readonly Label _result = new() { TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true };
    private readonly Label _placeholder = new() { TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Cursor = Cursors.IBeam };
    private readonly FancyButton[] _buttons;
    private readonly Font _searchFont = new("Segoe UI", 10F);
    private readonly Font _hintFont = new("Segoe UI Semibold", 9F);
    private Rectangle _field;
    private bool _hover;
    private static int S(int value) => DpiHelper.Scale(value);

    public WorkspaceToolbar(params FancyButton[] buttons)
    {
        _buttons = buttons;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Dock = DockStyle.Top;
        Height = S(54);
        TabIndex = 0;
        Search.Font = _searchFont;
        _result.Font = _hintFont;
        _result.Click += (_, _) => Search.Focus();
        _placeholder.Font = _searchFont;
        _placeholder.Click += (_, _) => Search.Focus();
        Search.GotFocus += (_, _) => PerformLayout();
        Search.LostFocus += (_, _) => PerformLayout();
        Search.TextChanged += (_, _) => PerformLayout();
        // Follow the pointer across the native edit, placeholder and match label.
        foreach (var part in new Control[] { this, Search, _placeholder, _result })
        {
            part.MouseEnter += TrackPointer;
            part.MouseLeave += TrackPointer;
        }
        MouseMove += TrackPointer;
        Controls.AddRange([_placeholder, Search, _result]);
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].TabIndex = i + 1;
            Controls.Add(buttons[i]);
        }
    }

    private void TrackPointer(object? sender, EventArgs e)
    {
        bool hover = _field.Contains(PointToClient(MousePosition));
        if (_hover == hover)
            return;
        _hover = hover;
        Invalidate(_field);
    }

    internal void Localize(string placeholder)
    {
        Search.AccessibleName = _placeholder.Text = AppLocalization.Get(placeholder);
        PerformLayout();
    }

    internal void SetResult(string result)
    {
        _result.Text = result.Length == 0 ? "Ctrl + F" : result;
        _result.ForeColor = result.Length == 0 ? ThemeManager.CurrentColors.Muted : ThemeManager.GameAccent;
        PerformLayout();
    }

    internal void ApplyTheme()
    {
        var colors = ThemeManager.CurrentColors;
        BackColor = colors.Background;
        Search.BackColor = _result.BackColor = _placeholder.BackColor = colors.PanelBase;
        Search.ForeColor = colors.ForeColor;
        _placeholder.ForeColor = colors.Muted;
        _result.ForeColor = Search.TextLength == 0 ? colors.Muted : ThemeManager.GameAccent;
        foreach (var button in _buttons)
            button.ForeColor = colors.ForeColor;
        Invalidate(true);
    }

    internal bool HandleShortcut(Keys keyData, Action<int> navigate)
    {
        if (keyData == (Keys.Control | Keys.F))
        {
            Search.Focus();
            Search.SelectAll();
            return true;
        }
        if (Search.Focused && keyData == Keys.Escape)
        {
            Search.Clear();
            return true;
        }
        if (keyData == Keys.F3 || keyData == (Keys.Shift | Keys.F3) ||
            (Search.Focused && (keyData == Keys.Enter || keyData == (Keys.Shift | Keys.Enter))))
        {
            if (string.IsNullOrWhiteSpace(Search.Text))
                Search.Focus();
            else
                navigate((keyData & Keys.Shift) == 0 ? 1 : -1);
            return true;
        }
        return false;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_buttons is null)
            return;
        int x = ClientSize.Width;
        int height = S(40);
        for (int i = _buttons.Length - 1; i >= 0; i--)
        {
            var button = _buttons[i];
            int width = TextRenderer.MeasureText(button.Text, button.Font).Width + S(Main.Config.Mode == ProgramMode.SWSH ? 66 : 50);
            button.SetBounds(x - width, 0, width, height);
            x -= width + S(8);
        }
        _field = new Rectangle(0, 0, Math.Max(S(80), x - S(5)), height);
        int hint = Math.Min(_field.Width / 2, TextRenderer.MeasureText(_result.Text, _hintFont).Width + S(14));
        bool showHint = _field.Width >= S(222) || Search.TextLength != 0;
        _result.Visible = showHint;
        int end = _field.Right - S(18);
        _result.SetBounds(end - hint, (height - _hintFont.Height) / 2, hint, _hintFont.Height + 1);
        if (showHint)
            end -= hint + S(6);
        bool empty = !Search.Focused && Search.TextLength == 0;
        _placeholder.Visible = empty;
        _placeholder.SetBounds(S(39), (height - _searchFont.Height) / 2, Math.Max(1, end - S(39)), _searchFont.Height + 1);
        Search.SetBounds(empty ? S(37) : S(42), (height - Search.PreferredHeight) / 2, empty ? 1 : Math.Max(1, end - S(42)), Search.PreferredHeight);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (_field.Contains(e.Location))
            Search.Focus();
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var colors = ThemeManager.CurrentColors;
        var bounds = new Rectangle(1, 1, _field.Width - 3, _field.Height - 3);
        if (bounds.Width < 2 || bounds.Height < 2)
            return;
        DesktopPaint.EntrySurface(e.Graphics, bounds, colors.PanelBase, Search.Focused, _hover);
        DesktopPaint.Icon(e.Graphics, IconChar.MagnifyingGlass, S(18), Search.Focused || _hover ? ThemeManager.GameAccent : colors.Muted, S(15), S(11));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _searchFont.Dispose();
            _hintFont.Dispose();
        }
    }
}

internal sealed class WorkspaceSurface : Panel
{
    public WorkspaceSurface()
    {
        TabIndex = 1;
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Padding = new Padding(DpiHelper.Scale(14));
    }

    public void ApplyTheme()
    {
        BackColor = ThemeManager.CurrentColors.Background;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var colors = ThemeManager.CurrentColors;
        if (Width > 1 && Height > 1)
            DesktopPaint.PanelSurface(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), colors.PanelBase, colors.Shadow);
    }
}
