using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms.Controls;

// Minimalist numeric input. Implemented as a Panel + plain TextBox instead of wrapping
// .NET's NumericUpDown, because the latter's UpDownBase parent reserves an internal
// "spinner area" that paints a dark rectangle next to the digits — even when the native
// spinner is hidden — and overriding the relevant clamps requires non-virtual members.
// We re-implement Value / Minimum / Maximum / increment / decrement manually here so the
// public surface that callers expect (Value as decimal, clamped to Min/Max) is preserved.
public sealed class FlatNumericUpDown : Panel
{
    private readonly TextBox _editor;
    private decimal _value;
    private decimal _minimum;
    private decimal _maximum = 100m;
    private decimal _increment = 1m;
    private bool _syncing;

    public event EventHandler? ValueChanged;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TextBox Inner => _editor;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(36, 38, 42);

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FocusBorderColor { get; set; } = Color.FromArgb(96, 165, 250);

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color ChevronColor { get; set; } = Color.FromArgb(180, 184, 192);

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color ChevronHoverColor { get; set; } = Color.FromArgb(232, 234, 238);

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Value
    {
        get => _value;
        set
        {
            var clamped = Clamp(value);
            if (clamped == _value) { SyncTextFromValue(); return; }
            _value = clamped;
            SyncTextFromValue();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_minimum > _maximum) _maximum = _minimum;
            Value = Clamp(_value);
        }
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value;
            if (_maximum < _minimum) _minimum = _maximum;
            Value = Clamp(_value);
        }
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Increment
    {
        get => _increment;
        set => _increment = value <= 0 ? 1m : value;
    }

    private bool _hover;
    private int _hotStep;
    private int _pressedStep;

    public FlatNumericUpDown()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

        BackColor = Color.FromArgb(30, 32, 36);
        ForeColor = Color.FromArgb(232, 234, 238);
        Cursor = Cursors.IBeam;
        Padding = new Padding(0);

        _editor = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = BackColor,
            ForeColor = ForeColor,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
            TextAlign = HorizontalAlignment.Center,
            Margin = new Padding(0),
        };
        Controls.Add(_editor);

        _editor.FontChanged += (_, _) => LayoutEditor();
        _editor.GotFocus += (_, _) => Invalidate();
        _editor.LostFocus += (_, _) => { CommitTextToValue(); Invalidate(); };
        _editor.KeyDown += OnEditorKeyDown;
        _editor.KeyPress += OnEditorKeyPress;
        _editor.TextChanged += OnEditorTextChanged;
        _editor.MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        _editor.MouseLeave += (_, _) => { _hover = false; Invalidate(); };
        MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        MouseLeave += (_, _) =>
        {
            _hover = false; _hotStep = 0;
            Cursor = Cursors.IBeam;
            Invalidate();
        };

        SyncTextFromValue();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        LayoutEditor();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        LayoutEditor();
    }

    private void LayoutEditor()
    {
        if (_editor == null) return;
        _editor.Bounds = DesktopPaint.NumberBounds(ClientSize, _editor.PreferredHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        DesktopPaint.Field(e.Graphics, this, _editor.Focused, _hover, DesktopPaint.FieldButtons.Stepper, _hotStep,
            pressed: _pressedStep != 0 && _pressedStep == _hotStep);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int step = DesktopPaint.StepAt(ClientSize, e.Location);
        if (step == _hotStep) return;
        _hotStep = step;
        Cursor = step == 0 ? Cursors.IBeam : GameCursors.Hand;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _editor.Focus();
        if (e.Button != MouseButtons.Left) return;
        int step = DesktopPaint.StepAt(ClientSize, e.Location);
        _pressedStep = _hotStep = step;
        Invalidate();
        if (step > 0) Increment_Value();
        else if (step < 0) Decrement_Value();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _pressedStep = 0;
        Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture || _pressedStep == 0) return;
        _pressedStep = 0;
        Invalidate();
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Up) { Increment_Value(); e.Handled = true; e.SuppressKeyPress = true; }
        else if (e.KeyCode == Keys.Down) { Decrement_Value(); e.Handled = true; e.SuppressKeyPress = true; }
        else if (e.KeyCode == Keys.Enter) { CommitTextToValue(); e.Handled = true; e.SuppressKeyPress = true; }
    }

    private void OnEditorKeyPress(object? sender, KeyPressEventArgs e)
    {
        // Allow control characters (backspace, etc.), digits, and a leading minus when
        // negative values are valid.
        if (char.IsControl(e.KeyChar)) return;
        if (char.IsDigit(e.KeyChar)) return;
        if (e.KeyChar == '-' && Minimum < 0 && _editor.SelectionStart == 0 && !_editor.Text.Contains('-')) return;
        e.Handled = true;
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        // Don't fully commit here (lets the user type freely), but parse-best-effort so
        // bound consumers see the in-progress value if they peek before blur.
        if (decimal.TryParse(_editor.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            var clamped = Clamp(v);
            if (clamped != _value)
            {
                _value = clamped;
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private void CommitTextToValue()
    {
        if (decimal.TryParse(_editor.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
            Value = v;
        else
            SyncTextFromValue();
    }

    private void Increment_Value()
    {
        Value = _value + _increment;
        _editor.SelectionStart = _editor.Text.Length;
    }

    private void Decrement_Value()
    {
        Value = _value - _increment;
        _editor.SelectionStart = _editor.Text.Length;
    }

    private void SyncTextFromValue()
    {
        if (_editor == null) return;
        _syncing = true;
        _editor.Text = _value.ToString(CultureInfo.InvariantCulture);
        _syncing = false;
    }

    private decimal Clamp(decimal v)
    {
        if (v < _minimum) return _minimum;
        if (v > _maximum) return _maximum;
        return v;
    }

    protected override void OnForeColorChanged(EventArgs e)
    {
        base.OnForeColorChanged(e);
        if (_editor != null) _editor.ForeColor = ForeColor;
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        if (_editor != null) _editor.BackColor = BackColor;
    }
}
