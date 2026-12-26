using FontAwesome.Sharp;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.WinForms.Helpers;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms;

public partial class LogsForm : Form
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public RichTextBox LogsBox { get; } = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        HideSelection = false,
        BorderStyle = BorderStyle.None,
        WordWrap = true,
        ScrollBars = RichTextBoxScrollBars.Vertical,
    };

    private readonly FancyButton _previous = new() { Glyph = IconChar.ArrowUp };
    private readonly FancyButton _next = new() { Glyph = IconChar.ArrowDown };
    private readonly FancyButton _clear = new() { Glyph = IconChar.Xmark };
    private readonly WorkspaceToolbar _toolbar;
    private readonly WorkspaceSurface _surface = new();
    private readonly Label _empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
    private readonly ContextMenuStrip _menu = new() { ShowImageMargin = false, Renderer = new LogMenuRenderer() };
    private readonly Font _logFont = new("Consolas", 10.5F);
    private readonly Font _emptyFont = new("Segoe UI Semibold", 11F);
    private readonly List<int> _matches = [];
    private int _current = -1;
    private int _styledLength;
    private bool _formatting;
    private AppLanguage? _language;

    public LogsForm()
    {
        InitializeComponent();
        Padding = WorkspaceToolbar.Insets;
        _toolbar = new WorkspaceToolbar(_previous, _next, _clear);
        _toolbar.Search.TextChanged += (_, _) =>
        {
            // Native RichEdit reports background-color changes as TextChanged.
            // Keep highlighting from recursively styling the whole log per hit.
            _formatting = true;
            try { FindMatches(); }
            finally { _formatting = false; }
        };
        _previous.Click += (_, _) => MoveToMatch(-1);
        _next.Click += (_, _) => MoveToMatch(1);
        _clear.Click += (_, _) =>
        {
            _toolbar.Search.Clear();
            _toolbar.Search.Focus();
        };
        _menu.Items.Add(string.Empty, null, (_, _) => LogsBox.Copy());
        _menu.Items.Add(string.Empty, null, (_, _) => LogsBox.Clear());
        _menu.Items.Add(string.Empty, null, (_, _) => LogsBox.SelectAll());
        foreach (ToolStripItem item in _menu.Items)
            item.Padding = new Padding(DpiHelper.Scale(12), DpiHelper.Scale(6), DpiHelper.Scale(12), DpiHelper.Scale(6));
        LogsBox.ContextMenuStrip = _menu;
        LogsBox.Font = _logFont;
        LogsBox.TextChanged += (_, _) => RefreshLog();
        _empty.Font = _emptyFont;
        _empty.Paint += (_, e) =>
        {
            int icon = DpiHelper.Scale(32);
            DesktopPaint.Icon(e.Graphics, IconChar.Terminal, icon, ThemeManager.GameAccent,
                (_empty.Width - icon) / 2, _empty.Height / 2 - DpiHelper.Scale(55));
        };
        _surface.Controls.Add(_empty);
        _surface.Controls.Add(LogsBox);
        Controls.Add(_surface);
        Controls.Add(_toolbar);
        DarkScrollHelper.Apply(LogsBox);
        ApplyLocalization();
        ApplyTheme();
    }

    public void ApplyTheme()
    {
        var colors = ThemeManager.CurrentColors;
        BackColor = colors.Background;
        _toolbar.ApplyTheme();
        _surface.ApplyTheme();
        _empty.ForeColor = colors.Muted;
        _menu.BackColor = _empty.BackColor = LogsBox.BackColor = colors.PanelBase;
        _menu.ForeColor = LogsBox.ForeColor = colors.ForeColor;
        int selected = _current;
        _styledLength = 0;
        RefreshLog();
        if (selected >= 0 && selected < _matches.Count)
        {
            _current = selected;
            UpdateResult();
        }
    }

    public void ApplyLocalization()
    {
        if (_language == AppLocalization.Language)
            return;
        _language = AppLocalization.Language;
        Text = AppLocalization.Get(LocalizationKeys.NavLogs);
        _empty.Text = AppLocalization.Get(LocalizationKeys.LogsNothingLogged);
        _toolbar.Localize(LocalizationKeys.LogsSearchPlaceholder);
        _previous.Text = ButtonText(LocalizationKeys.LogsPrevious);
        _next.Text = ButtonText(LocalizationKeys.LogsNext);
        _clear.Text = ButtonText(LocalizationKeys.LogsClear);
        _menu.Items[0].Text = AppLocalization.Get(LocalizationKeys.ContextCopy);
        _menu.Items[1].Text = AppLocalization.Get(LocalizationKeys.ContextClear);
        _menu.Items[2].Text = AppLocalization.Get(LocalizationKeys.ContextSelectAll);
        UpdateResult();
    }

    private static string ButtonText(string key)
    {
        var text = AppLocalization.Get(key);
        return AppLocalization.Culture.TextInfo.ToTitleCase(text.ToLower(AppLocalization.Culture));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        => _toolbar.HandleShortcut(keyData, MoveToMatch) || base.ProcessCmdKey(ref msg, keyData);

    private void RefreshLog()
    {
        if (_formatting)
            return;
        _empty.Visible = LogsBox.TextLength == 0;
        if (LogsBox.TextLength == 0)
        {
            _styledLength = 0;
            _matches.Clear();
            _current = -1;
            UpdateResult();
            return;
        }

        // LogTextBoxForwarder appends "[timestamp] [source] message" lines.
        // Tint only the newly appended prefixes. Keep the text and clipboard intact.
        _formatting = true;
        int start = LogsBox.SelectionStart;
        int length = LogsBox.SelectionLength;
        try
        {
            var text = LogsBox.Text;
            var colors = ThemeManager.CurrentColors;
            int first = text.Length > _styledLength ? _styledLength : 0;
            LogsBox.Select(first, text.Length - first);
            LogsBox.SelectionColor = colors.ForeColor;
            LogsBox.SelectionBackColor = colors.PanelBase;
            for (int offset = first; offset < text.Length;)
            {
                int end = text.IndexOf('\n', offset);
                if (end < 0)
                    end = text.Length;
                var line = text.AsSpan(offset, end - offset);
                int source = line.IndexOf("] [", StringComparison.Ordinal);
                if (line.StartsWith("[", StringComparison.Ordinal) && source > 0)
                {
                    LogsBox.Select(offset, source + 1);
                    LogsBox.SelectionColor = colors.Muted;
                    source += 2;
                    int close = line[source..].IndexOf(']');
                    if (close > 0)
                    {
                        LogsBox.Select(offset + source, close + 1);
                        LogsBox.SelectionColor = ThemeManager.GameAccent;
                    }
                }
                offset = end + 1;
            }
            _styledLength = text.Length;
            if (_toolbar.Search.TextLength > 0)
                FindMatches(appendFrom: first);
        }
        finally
        {
            LogsBox.Select(start, length);
            _formatting = false;
        }
    }

    private void FindMatches(int appendFrom = -1)
    {
        string term = _toolbar.Search.Text;
        if (appendFrom <= 0)
        {
            if (_matches.Count > 0 && LogsBox.TextLength > 0)
            {
                LogsBox.SelectAll();
                LogsBox.SelectionBackColor = LogsBox.BackColor;
                LogsBox.DeselectAll();
            }
            _matches.Clear();
            _current = -1;
        }

        if (!string.IsNullOrWhiteSpace(term))
        {
            var colors = ThemeManager.CurrentColors;
            var highlight = ThemeManager.Blend(colors.PanelBase, ThemeManager.GameAccent, .22f);
            var text = LogsBox.Text;
            int start = Math.Max(0, appendFrom);
            while ((start = text.IndexOf(term, start, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                _matches.Add(start);
                LogsBox.Select(start, term.Length);
                LogsBox.SelectionBackColor = highlight;
                start += term.Length;
            }
        }

        if (_matches.Count > 0 && _current < 0)
        {
            _current = 0;
            if (appendFrom < 0)
            {
                MoveToMatch(0);
                return;
            }
        }
        UpdateResult();
    }

    private void MoveToMatch(int step)
    {
        if (_matches.Count == 0)
        {
            _toolbar.Search.Focus();
            return;
        }
        _current = (_current + step + _matches.Count) % _matches.Count;
        LogsBox.Select(_matches[_current], _toolbar.Search.TextLength);
        LogsBox.ScrollToCaret();
        UpdateResult();
    }

    private sealed class LogMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            => e.Graphics.Clear(ThemeManager.CurrentColors.PanelBase);

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var border = new Pen(ThemeManager.CurrentColors.Shadow);
            e.Graphics.DrawRectangle(border, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected)
                return;
            DesktopPaint.MenuSelection(e.Graphics, new Rectangle(1, 1, e.Item.Width - 2, e.Item.Height - 2));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var colors = ThemeManager.CurrentColors;
            e.TextColor = e.Item.Enabled ? colors.ForeColor : colors.Muted;
            base.OnRenderItemText(e);
        }
    }

    private void UpdateResult()
    {
        _previous.Enabled = _next.Enabled = _matches.Count > 0;
        _clear.Enabled = _toolbar.Search.TextLength > 0;
        string result = string.IsNullOrWhiteSpace(_toolbar.Search.Text) ? string.Empty :
            _matches.Count == 0 ? AppLocalization.Get(LocalizationKeys.LogsNoMatches) :
            AppLocalization.Format(LocalizationKeys.LogsMatchCount, _current + 1, _matches.Count);
        _toolbar.SetResult(result);
    }
}
