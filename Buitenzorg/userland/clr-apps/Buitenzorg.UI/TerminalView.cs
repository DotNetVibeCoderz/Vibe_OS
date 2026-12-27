// A terminal in a window: the system draws it and knows what is in it
// (Buitenzorg.App.Terminal); this control passes on size, keys and pointer.

using Buitenzorg.App;

namespace Buitenzorg.UI;

/// <summary>Shows a <see cref="Buitenzorg.App.Terminal"/>. Put it in any window; Konsol is
/// a few tabs around it.</summary>
public sealed class TerminalView : Control
{
    readonly DispatcherTimer _watch = new(33);
    Terminal? _terminal;
    long _seen = -1;
    bool _dragging;
    int _rest;

    /// <summary>The one that is shown; others go on working unseen.</summary>
    public Terminal? Terminal
    {
        get => _terminal;
        set
        {
            if (_terminal == value) return;
            _terminal?.Focus(false);
            _terminal = value;
            _seen = -1;
            _dragging = false;
            Fit();
            if (IsFocused) _terminal?.Focus(true);
            InvalidateVisual();
        }
    }

    /// <summary>A key before the terminal gets it; true = taken.</summary>
    public Func<char, KeyModifiers, bool>? KeyFilter { get; set; }
    /// <summary>A link was clicked with Ctrl. Without a handler the browser opens it.</summary>
    public event Action<string>? LinkOpened;
    /// <summary>Something in it changed.</summary>
    public event Action<TerminalView>? Changed;

    public TerminalView()
    {
        Focusable = true;
        AcceptsTab = true;
        Cursor = PointerCursor.Text;
        _watch.Tick += Watch;
    }

    /// <summary>The on-screen keyboard shows while this has the focus.</summary>
    public override InputScope TextInputScope => InputScope.Text;

    protected override void OnAttached() { base.OnAttached(); _watch.Start(); }

    void Watch()
    {
        if (!IsAttached) { _watch.Stop(); return; }
        if (_terminal == null) return;
        long now = _terminal.Generation;
        if (now == _seen) return;
        _seen = now;
        InvalidateVisual();
        Changed?.Invoke(this);
    }

    protected override Size MeasureOverride(Size a) => new(Math.Min(a.Width, 640), Math.Min(a.Height, 400));

    protected override void ArrangeOverride(Rect bounds) { base.ArrangeOverride(bounds); Fit(); }

    void Fit()
    {
        if (_terminal != null && Bounds.Width > 0 && Bounds.Height > 0) _terminal.Resize(Bounds.Width, Bounds.Height);
    }

    public override void Render(DrawingContext dc)
    {
        if (_terminal == null) return;
        dc.DrawTerminal(_terminal, Bounds.X, Bounds.Y);
    }

    protected internal override void OnGotFocus() { base.OnGotFocus(); _terminal?.Focus(true); }
    protected internal override void OnLostFocus() { base.OnLostFocus(); _terminal?.Focus(false); }

    protected internal override void OnKeyDown(KeyEventArgs e)
    {
        if (_terminal != null && !e.Handled)
        {
            if (KeyFilter?.Invoke(e.Key, e.Modifiers) != true) _terminal.Key(e.Key, (int)e.Modifiers);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    void Pointer(int kind, PointerEventArgs e)
    {
        if (_terminal == null) return;
        int button = e.Button == PointerButton.Right ? 2 : e.Button == PointerButton.Middle ? 1 : 0;
        var asked = _terminal.Pointer(kind, kind == 2 ? 0 : button, e.X - Bounds.X, e.Y - Bounds.Y, (int)e.Modifiers);
        if ((asked & TerminalAsk.OpenLink) != 0)
        {
            string link = _terminal.Link;
            if (LinkOpened != null) LinkOpened(link);
            else try { Programs.Start("peramban", Programs.Quote(link)); } catch (Exception) { }
        }
        e.Handled = true;
    }

    protected internal override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        _dragging = true;
        Pointer(0, e);
        base.OnPointerPressed(e);
    }

    protected internal override void OnPointerMoved(PointerEventArgs e)
    {
        // a program may want to know where the mouse is; else only a selection does
        if (_dragging || (_terminal?.Flags ?? 0).HasFlag(TerminalFlags.Mouse) || (e.Modifiers & KeyModifiers.Ctrl) != 0) Pointer(2, e);
        base.OnPointerMoved(e);
    }

    protected internal override void OnPointerReleased(PointerEventArgs e)
    {
        if (_dragging) Pointer(1, e);
        _dragging = false;
        base.OnPointerReleased(e);
    }

    protected internal override void OnOtherButtonPressed(PointerEventArgs e) { Focus(); Pointer(0, e); base.OnOtherButtonPressed(e); }
    protected internal override void OnOtherButtonReleased(PointerEventArgs e) { Pointer(1, e); base.OnOtherButtonReleased(e); }

    protected internal override void OnPointerWheelChanged(PointerEventArgs e)
    {
        _terminal?.Wheel(e.WheelDelta, e.X - Bounds.X, e.Y - Bounds.Y, (int)e.Modifiers);
        e.Handled = true;
        base.OnPointerWheelChanged(e);
    }

    /// <summary>Two fingers: the history row by row. A program that has the screen gets the wheel.</summary>
    protected internal override void OnScrollGesture(ScrollEventArgs e)
    {
        base.OnScrollGesture(e);
        if (e.Handled || _terminal == null || (_terminal.Flags & (TerminalFlags.Alternate | TerminalFlags.Mouse)) != 0) return;
        _rest += e.DeltaY;
        int rows = _rest / _terminal.CellHeight;
        _rest -= rows * _terminal.CellHeight;
        if (rows != 0) _terminal.Scroll(rows);
        e.Handled = true;
    }

    int _zoom;
    /// <summary>Ctrl and the wheel, or a pinch: the font's size, for every terminal.</summary>
    protected internal override void OnZoomRequested(ZoomEventArgs e)
    {
        base.OnZoomRequested(e);
        if (e.Handled || _terminal == null) return;
        _zoom += (int)(Math.Log(e.Factor) * 1000);
        if (Math.Abs(_zoom) >= 90)
        {
            int px = Math.Clamp(_terminal.FontPx + Math.Sign(_zoom), 8, 40);
            _zoom = 0;
            TerminalStyle.Set("huruf", px.ToString());
        }
        e.Handled = true;
    }
}
