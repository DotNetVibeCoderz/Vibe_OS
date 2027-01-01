// Buitenzorg.UI -- Window (the root: layout/render passes, pointer and
// keyboard routing, focus + Tab navigation, the popup/overlay layer for
// flyouts, menus, dropdowns and tooltips), Application (theme + styles + the
// event loop) and DispatcherTimer.

namespace Buitenzorg.UI;

/// <summary>A light-dismiss overlay (Avalonia Popup): flyouts, menus, dropdowns, tooltips.</summary>
public sealed class Popup
{
    public Control Child { get; }
    public Control? PlacementTarget { get; set; }
    public PlacementMode Placement { get; set; } = PlacementMode.Bottom;
    public bool IsLightDismiss { get; set; } = true;
    /// <summary>Pointer position for <see cref="PlacementMode.Pointer"/>.</summary>
    public Point PointerPosition { get; set; }
    public bool IsOpen { get; internal set; }
    public event Action? Closed;
    internal Window? Host;

    public Popup(Control child) { Child = child; }

    public void Open(Window w) => w.OpenPopup(this);
    public void Close() => Host?.ClosePopup(this);
    internal void RaiseClosed() => Closed?.Invoke();
}

public sealed partial class Window : Control
{
    public static readonly StyledProperty<string> TitleProperty = UIProperties.Register("Title", "");

    readonly int _id;
    readonly List<Popup> _popups = new List<Popup>();
    Control? _content;
    Control? _hover;
    Control? _captured;
    Control? _focused;
    bool _layoutDirty = true;
    bool _renderDirty = true;
    long _pressAt;
    Point _pressPos;
    bool _holdFired;
    Control? _tipOwner;
    long _tipSince;
    Popup? _tip;
    Point _pointer;

    public int ClientWidth { get; private set; }
    public int ClientHeight { get; private set; }
    /// <summary>Raised after the client area changed size: an edge was dragged, the window was
    /// maximized or restored. <see cref="Control.SizeChanged"/> says from what to what.</summary>
    public event Action? Resized;
    /// <summary>The window got the keyboard, or lost it to another one.</summary>
    public event Action? Activated;
    public event Action? Deactivated;
    public bool IsActive { get; private set; } = true;
    public bool IsClosed { get; private set; }
    public Control? FocusedControl => _focused;
    public IReadOnlyList<Popup> Popups => _popups;
    public int Frames { get; private set; }
    public int LastFrameOps { get; private set; }
    /// <summary>Raised for keys nobody handled (shortcuts).</summary>
    public event Action<KeyEventArgs>? UnhandledKey;
    public event Action? Closing;

    /// <summary>A window with a client area of <paramref name="width"/> x <paramref name="height"/>.
    /// <paramref name="headless"/> renders nowhere (tests).</summary>
    public Window(string title, int width, int height, bool headless = false)
    {
        ClientWidth = width;
        ClientHeight = height;
        // the user's "large touch targets" (a kiosk, a shaky hand): buttons and rows >= 48 px
        try { Control.TouchTarget = Buitenzorg.App.Settings.LargeTouchTargets ? 48 : 0; } catch { }
        SetValue(TitleProperty, title);
        _id = headless ? 0 : Native.WinCreateEx(title, width, height, 1);
        if (!headless && _id == 0) throw new InvalidOperationException("Buitenzorg.UI: no desktop to open a window on");
        // the layout fills any size: let maximize / restore resize the window
        // (an older kernel answers NOSYS and the window keeps its size)
        if (_id != 0) { try { Native.WinCtl(6 | ((long)_id << 8), 1); } catch (Exception) { } }
        // the close button (and a shutdown) send a CLOSE event instead of
        // ending the program: Closing handlers get to save first
        if (_id != 0) { try { Native.WinCtl(8 | ((long)_id << 8), 1); } catch (Exception) { } }
        // the right and the middle button (an older kernel keeps them to itself)
        if (_id != 0) { try { Native.WinCtl(11 | ((long)_id << 8), 1); } catch (Exception) { } }
        // two fingers on a touch pad in pixels, and the keyboard coming and going
        if (_id != 0) { try { Native.WinCtl(12 | ((long)_id << 8), 3); } catch (Exception) { } }
        // touch contacts + gestures as their own events (Touch.cs)
        if (_id != 0) { try { Native.WinCtl(9 | ((long)_id << 8), 1); } catch (Exception) { } }
        Attach(this);
        Classes.Add("window");
    }

    public int Id => _id;

    /// <summary>The client area is now <paramref name="width"/> x <paramref name="height"/>
    /// (the kernel's RESIZE event; tests call it directly): lay out and draw again.</summary>
    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0 || (width == ClientWidth && height == ClientHeight)) return;
        ClientWidth = width;
        ClientHeight = height;
        InvalidateSubtree();
        InvalidateLayout();
        foreach (var p in _popups) PlacePopup(p);
        UpdateLayout();
        Resized?.Invoke();
        int sc = SizeClass;
        foreach (var a in _adaptive)
            if (a.Last != sc) { a.Last = sc; a.Apply(sc); }
    }

    /// <summary>All of the screen without title, taskbar or frame, or back again.
    /// False when the desktop refuses (and off the device).</summary>
    public bool SetFullscreen(bool on)
    {
        if (_id == 0) return false;
        long r;
        try { r = Native.WinCtl((long)_id << 8, on ? 1 : 0); } catch (Exception) { return false; }
        if (r <= 0 || r > 0xFFFFFFFFL) return false;
        IsFullscreen = on;
        Resize((int)(r & 0xFFFF), (int)(r >> 16));
        return true;
    }

    public bool IsFullscreen { get; private set; }

    // ---- adaptive layouts (Sulur S8)

    /// <summary>Width classes: Compact (a phone upright, a watch: &lt; 600 px), Medium
    /// (&lt; 1000), Expanded (a desktop window, a tablet or TV landscape).</summary>
    public const int Compact = 0, Medium = 1, Expanded = 2;
    public int SizeClass => ClientWidth < 600 ? Compact : ClientWidth < 1000 ? Medium : Expanded;

    sealed class AdaptiveRule { public Action<int> Apply = null!; public int Last; }
    readonly List<AdaptiveRule> _adaptive = new();

    /// <summary>Run <paramref name="apply"/> with the window's size class now and again
    /// whenever a resize (maximize, rotation, a phone shell fitting the window) changes it.</summary>
    public void Adaptive(Action<int> apply)
    {
        var r = new AdaptiveRule { Apply = apply, Last = SizeClass };
        _adaptive.Add(r);
        apply(r.Last);
    }

    public Control? Content
    {
        get => _content;
        set
        {
            if (_content != null) RemoveVisualChild(_content);
            _content = value;
            if (value != null) AddVisualChild(value);
        }
    }

    public void InvalidateLayout() { _layoutDirty = true; _renderDirty = true; }
    public new void InvalidateVisual() { _renderDirty = true; }
    public bool NeedsRender => _renderDirty || _layoutDirty;

    static long _fontGen = long.MinValue;
    /// <summary>Lay out again when the fonts or the text scale changed (Settings), so text
    /// is measured in the size it is now drawn in.</summary>
    internal void CheckFonts()
    {
        long g = Fonts.Generation;
        if (g != _fontGen)
        {
            bool first = _fontGen == long.MinValue;
            _fontGen = g;
            if (!first) FontEpoch++;
        }
        if (_seenEpoch == FontEpoch) return;
        _seenEpoch = FontEpoch;
        InvalidateSubtree();
        foreach (var p in _popups) p.Child.InvalidateSubtree();
        InvalidateLayout();
    }
    int _seenEpoch;

    public void Close()
    {
        if (IsClosed) return;
        Closing?.Invoke();
        IsClosed = true;
    }

    /// <summary>The user asked to close the window (its close button, a
    /// shutdown or restart): <see cref="CloseRequested"/> handlers may cancel
    /// by setting it false (an app asking "save changes?"); otherwise the
    /// window closes after <see cref="Closing"/> ran.</summary>
    public void RequestClose()
    {
        bool allow = true;
        if (CloseRequested != null) allow = CloseRequested();
        if (allow) Close();
    }

    /// <summary>Raised by <see cref="RequestClose"/>; return false to keep the window open.</summary>
    public event Func<bool>? CloseRequested;

    /// <summary>Tests: what the kernel's CLOSE event does.</summary>
    public void SimulateCloseRequest() => RequestClose();

    // ---- layout + render
    public void UpdateLayout()
    {
        if (StyleVersion != Styles.Version) RestyleAll();
        // a virtualized list learns its rows' heights while it is arranged, and
        // then wants another pass for its extent
        for (int pass = 0; _layoutDirty && pass < 3; pass++)
        {
            _layoutDirty = false;
            Measure(new Size(ClientWidth, ClientHeight));
            Arrange(new Rect(0, 0, ClientWidth, ClientHeight));
            foreach (var p in _popups) PlacePopup(p);
        }
        RaiseSizes();
    }

    readonly List<(Control Who, Size Old)> _sized = new();
    internal void NoteSize(Control c, Size old)
    {
        foreach (var s in _sized) if (s.Who == c) return; // the first old size counts
        _sized.Add((c, old));
    }

    // after the layout, so that a handler sees where everything is and may change it
    void RaiseSizes()
    {
        if (_sized.Count == 0) return;
        var all = _sized.ToArray();
        _sized.Clear();
        foreach (var s in all) s.Who.RaiseSizeChanged(s.Old);
    }

    /// <summary>Lay out if needed, draw everything, and present the window.</summary>
    public void RenderFrame()
    {
        UpdateLayout();
        var dc = new DrawingContext(_id, ClientWidth, ClientHeight);
        dc.Clear(Background >= 0 ? Background : 0);
        if (Background >= 0 && BackgroundBottom >= 0) dc.FillGradient(new Rect(0, 0, ClientWidth, ClientHeight), 0, Background, BackgroundBottom);
        RenderChildren(dc);
        if (_focused != null && _focused.PseudoClasses.Contains(":focus-visible")) RenderFocusRing(dc, _focused);
        foreach (var p in _popups) p.Child.RenderTree(dc);
        if (_id != 0) Native.WinPresent(_id);
        _renderDirty = false;
        Frames++;
        LastFrameOps = dc.Ops;
    }

    void RenderFocusRing(DrawingContext dc, Control c)
    {
        var r = c.Bounds.Inflate(2);
        // Keep all four sides inside the client clip so the amber focus border is never cut off at a window edge.
        int x0 = Math.Max(1, r.X);
        int y0 = Math.Max(1, r.Y);
        int x1 = Math.Min(ClientWidth - 1, r.Right);
        int y1 = Math.Min(ClientHeight - 1, r.Bottom);
        if (x1 - x0 < 6 || y1 - y0 < 6) return;
        dc.StrokeRoundRect(new Rect(x0, y0, x1 - x0, y1 - y0), c.CornerRadius + 2, Theme.FocusRing, 2);
    }

    public override void Render(DrawingContext dc) { }

    /// <summary>Re-apply styles to the whole tree (after the style set or theme changed).</summary>
    public void RestyleAll()
    {
        ApplyStyles(false);
        foreach (var d in Descendants()) d.ApplyStyles(false);
        InvalidateSubtree();
        InvalidateLayout();
    }

    // ---- popups
    internal void OpenPopup(Popup p)
    {
        if (p.IsOpen) return;
        p.Host = this;
        p.IsOpen = true;
        _popups.Add(p);
        AddVisualChild(p.Child);
        // popups are rendered by the window after the tree, not as normal children
        VisualChildren.Remove(p.Child);
        VisualChildren.Add(p.Child);
        InvalidateLayout();
    }

    internal void ClosePopup(Popup p)
    {
        if (!p.IsOpen) return;
        p.IsOpen = false;
        _popups.Remove(p);
        RemoveVisualChild(p.Child);
        if (_hover != null && !_hover.IsAttached) _hover = null;
        if (_focused != null && !_focused.IsAttached) _focused = null;
        p.RaiseClosed();
        InvalidateLayout();
    }

    protected override void RenderChildren(DrawingContext dc)
    {
        foreach (var c in VisualChildren)
            if (!IsPopupChild(c)) c.RenderTree(dc);
    }

    bool IsPopupChild(Control c)
    {
        foreach (var p in _popups) if (p.Child == c) return true;
        return false;
    }

    protected override Size MeasureOverride(Size available)
    {
        _content?.Measure(available);
        return available;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        _content?.Arrange(bounds);
    }

    void PlacePopup(Popup p)
    {
        var c = p.Child;
        c.Measure(new Size(ClientWidth, ClientHeight));
        int w = Math.Min(c.DesiredSize.Width, ClientWidth), h = Math.Min(c.DesiredSize.Height, ClientHeight);
        var t = p.PlacementTarget?.Bounds ?? new Rect(p.PointerPosition.X, p.PointerPosition.Y, 0, 0);
        int x, y;
        switch (p.Placement)
        {
            case PlacementMode.Top: x = t.X; y = t.Y - h - 4; break;
            case PlacementMode.Right: x = t.Right + 2; y = t.Y; break;
            case PlacementMode.Left: x = t.X - w - 2; y = t.Y; break;
            case PlacementMode.Pointer: x = p.PointerPosition.X + 8; y = p.PointerPosition.Y + 16; break;
            case PlacementMode.Center: x = (ClientWidth - w) / 2; y = (ClientHeight - h) / 2; break;
            default: x = t.X; y = t.Bottom + 4; break;
        }
        if (p.Placement == PlacementMode.Bottom && y + h > ClientHeight) y = t.Y - h - 4;
        x = Math.Max(2, Math.Min(x, ClientWidth - w - 2));
        y = Math.Max(2, Math.Min(y, ClientHeight - h - 2));
        c.Arrange(new Rect(x, y, w, h));
    }

    // ---- input routing
    Control? Hit(int x, int y)
    {
        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            if (_popups[i] == _tip) continue;
            var h = _popups[i].Child.HitTest(x, y);
            if (h != null) return h;
        }
        return _content?.HitTest(x, y);
    }

    static Control? Enabled(Control? c)
    {
        // a disabled control and its children do not take input; the nearest enabled ancestor does
        while (c != null && !c.IsEffectivelyEnabled) c = c.Parent;
        return c;
    }

    void SetHover(Control? target)
    {
        if (target == _hover) return;
        // ancestors of the new target keep :pointerover
        var keep = new List<Control>();
        for (var c = target; c != null; c = c.Parent) keep.Add(c);
        for (var c = _hover; c != null; c = c.Parent)
            if (!keep.Contains(c)) { c.SetPseudo(":pointerover", false); c.OnPointerExited(); }
        for (int i = keep.Count - 1; i >= 0; i--)
            if (!keep[i].IsPointerOver) { keep[i].SetPseudo(":pointerover", true); keep[i].OnPointerEntered(); }
        _hover = target;
    }

    static void Bubble(Control? c, PointerEventArgs e, int kind)
    {
        e.Source = c;
        for (; c != null && !e.Handled; c = c.Parent)
        {
            if (kind == 0) c.OnPointerPressed(e);
            else if (kind == 1) c.OnPointerReleased(e);
            else if (kind == 4) c.OnOtherButtonPressed(e);
            else if (kind == 5) c.OnOtherButtonReleased(e);
            else if (kind == 6) c.OnContextRequested(e);
            else if (kind == 3) c.OnPointerWheelChanged(e);
            else c.OnPointerMoved(e);
        }
    }

    enum Mouse { Down, Up, Move, Wheel, Click, DoubleClick, Tapped, DoubleTapped, RightTapped }

    /// <summary>The Mouse* and *Tapped events: apart from the Pointer ones, which a button
    /// or a list handles for itself, so that a window can still count clicks.</summary>
    static void Raise(Control? c, PointerEventArgs from, Mouse what)
    {
        var e = new PointerEventArgs
        {
            X = from.X, Y = from.Y, Button = from.Button, ClickCount = from.ClickCount, Modifiers = from.Modifiers, IsTouch = from.IsTouch,
            LeftButton = from.LeftButton, RightButton = from.RightButton, MiddleButton = from.MiddleButton, WheelDelta = from.WheelDelta, Source = c,
        };
        for (; c != null && !e.Handled; c = c.Parent)
            switch (what)
            {
                case Mouse.Down: c.OnMouseDown(e); break;
                case Mouse.Up: c.OnMouseUp(e); break;
                case Mouse.Move: c.OnMouseMove(e); break;
                case Mouse.Wheel: c.OnMouseWheel(e); break;
                case Mouse.Click: c.OnMouseClick(e); break;
                case Mouse.DoubleClick: c.OnMouseDoubleClick(e); break;
                case Mouse.Tapped: c.OnTapped(e); break;
                case Mouse.DoubleTapped: c.OnDoubleTapped(e); break;
                default: c.OnRightTapped(e); break;
            }
    }

    // the last press: presses near it in time and place count on
    PointerButton _lastButton;
    long _lastPress = -10000;
    Point _lastPressAt;
    int _clicks;

    int CountPress(PointerButton b, int x, int y, bool touch)
    {
        int near = touch ? 24 : 5;
        bool again = b == _lastButton && Clock.Event - _lastPress <= 450 && Math.Abs(x - _lastPressAt.X) <= near && Math.Abs(y - _lastPressAt.Y) <= near;
        _clicks = again ? _clicks + 1 : 1;
        _lastButton = b;
        _lastPress = Clock.Event;
        _lastPressAt = new Point(x, y);
        return _clicks;
    }

    /// <summary>Pressed and released over <paramref name="c"/>.</summary>
    void Clicked(Control c, PointerEventArgs e)
    {
        Raise(c, e, Mouse.Click);
        if (e.ClickCount == 2) Raise(c, e, Mouse.DoubleClick);
        int near = e.IsTouch ? 12 : 5;
        if (Math.Abs(e.X - _lastPressAt.X) > near || Math.Abs(e.Y - _lastPressAt.Y) > near) return; // dragged
        if (e.Button == PointerButton.Right) Raise(c, e, Mouse.RightTapped);
        else if (e.Button == PointerButton.Left) Raise(c, e, e.ClickCount == 2 ? Mouse.DoubleTapped : Mouse.Tapped);
    }

    /// <summary>The wheel turned over (x, y): bubbles from the control under the pointer
    /// until a scrollable one takes it (bz-abi pointer_event WHEEL).</summary>
    /// <summary>Relative pointer mode on / off (games: mouse look). While on and the
    /// window has the focus, the kernel hides the cursor and holds it at the
    /// window's centre; motion reaches the focused control's
    /// <see cref="Control.OnRelativeMotion"/> (and <see cref="RelativeMotion"/>).
    /// False when the kernel refused (an older one answers NOSYS).</summary>
    public bool SetPointerLock(bool on)
    {
        if (_id != 0)
        {
            try { if (Native.WinCtl(7 | ((long)_id << 8), on ? 1 : 0) != 0) return false; }
            catch (Exception) { return false; }
        }
        PointerLocked = on;
        return true;
    }

    public bool PointerLocked { get; private set; }

    /// <summary>Movement in relative pointer mode (dx, dy in pixels of mouse motion).</summary>
    public event Action<int, int>? RelativeMotion;

    /// <summary>Hand relative motion to the focused control and its ancestors (tests call it directly).</summary>
    public void DispatchRelative(int dx, int dy)
    {
        RelativeMotion?.Invoke(dx, dy);
        for (var c = _focused; c != null; c = c.Parent)
            if (c.OnRelativeMotion(dx, dy)) break;
        UpdateLayout();
    }

    public void DispatchWheel(int x, int y, int notches)
    {
        _pointer = new Point(x, y);
        HideTip();
        var at = Enabled(Hit(x, y));
        // Ctrl and the wheel: a tenth larger or smaller a notch, if somebody wants to zoom
        if ((Held & KeyModifiers.Ctrl) != 0 && notches != 0 && DispatchZoom(x, y, Math.Pow(1.1, notches), false)) return;
        var e = new PointerEventArgs { X = x, Y = y, WheelDelta = notches, Modifiers = Held };
        Bubble(at, e, 3);
        Raise(at, e, Mouse.Wheel);
        UpdateLayout();
    }

    int _scrolled;

    /// <summary>Two fingers moved on a touch pad (bz-abi pointer_event SCROLL). What no control
    /// takes by the pixel arrives as notches of the wheel.</summary>
    public void DispatchScroll(int x, int y, int dx, int dy)
    {
        _pointer = new Point(x, y);
        HideTip();
        var e = new ScrollEventArgs { X = x, Y = y, DeltaX = dx, DeltaY = dy };
        var c = Enabled(Hit(x, y));
        e.Source = c;
        for (; c != null && !e.Handled; c = c.Parent) c.OnScrollGesture(e);
        if (e.Handled) { _scrolled = 0; UpdateLayout(); return; }
        _scrolled += dy;
        int notches = _scrolled / 48;
        _scrolled -= notches * 48;
        if (notches != 0) DispatchWheel(x, y, notches);
    }

    /// <summary>Asks for another size, from the control at (x, y) outwards. True = somebody zoomed.</summary>
    public bool DispatchZoom(int x, int y, double factor, bool pinch)
    {
        var e = new ZoomEventArgs { X = x, Y = y, Factor = factor, IsPinch = pinch };
        var c = Enabled(Hit(x, y));
        e.Source = c;
        for (; c != null && !e.Handled; c = c.Parent) c.OnZoomRequested(e);
        if (e.Handled) UpdateLayout();
        return e.Handled;
    }

    /// <summary>Shift, Alt and Ctrl of the event being handled (tests set it).</summary>
    public KeyModifiers Held { get; set; }

    /// <summary>The window has the keyboard, or lost it.</summary>
    public void SetActive(bool on)
    {
        if (on == IsActive) return;
        IsActive = on;
        if (on) Activated?.Invoke(); else Deactivated?.Invoke();
    }

    /// <summary>Handle a packed pointer event (bz-abi pointer_event).</summary>
    public void DispatchPointer(int kind, int x, int y, bool left) => DispatchPointer(kind, x, y, left, false);

    void DispatchPointer(int kind, int x, int y, bool left, bool touch)
    {
        _pointer = new Point(x, y);
        var e = new PointerEventArgs { X = x, Y = y, LeftButton = left, IsTouch = touch, RightButton = _right, MiddleButton = _middle, Modifiers = Held };
        switch (kind)
        {
            case 1: // move
            {
                if (_captured != null)
                {
                    if (Math.Abs(x - _pressPos.X) + Math.Abs(y - _pressPos.Y) > 4) _pressAt = 0;
                    var held = _captured;
                    Bubble(held, e, 2);
                    Raise(held, e, Mouse.Move);
                    break;
                }
                var t = Enabled(Hit(x, y));
                SetHover(t);
                HideTip();
                _tipOwner = FindTipOwner(t);
                _tipSince = Clock.Now;
                Bubble(t, e, 2);
                Raise(t, e, Mouse.Move);
                break;
            }
            case 2: // down
            {
                HideTip();
                _tipOwner = null;
                var t = Enabled(Hit(x, y));
                // a press outside the top light-dismiss popup closes it and is consumed
                if (_popups.Count > 0)
                {
                    var top = _popups[_popups.Count - 1];
                    if (top.IsLightDismiss && !IsInside(t, top.Child))
                    {
                        CloseLightDismissFrom(t);
                        if (t == null || !IsInsideAnyPopup(t)) return;
                    }
                }
                SetHover(t);
                _captured = t;
                _pressAt = Clock.Now;
                _pressPos = new Point(x, y);
                _holdFired = false;
                for (var c = t; c != null; c = c.Parent)
                    if (c.Focusable && c.IsEffectivelyEnabled) { SetFocus(c, false); break; }
                e.ClickCount = CountPress(PointerButton.Left, x, y, touch);
                Bubble(t, e, 0);
                Raise(t, e, Mouse.Down);
                break;
            }
            case 3: // up
            {
                var c = _captured;
                _captured = null;
                _pressAt = 0;
                e.ClickCount = _clicks;
                if (c != null && !_holdFired)
                {
                    Bubble(c, e, 1);
                    Raise(c, e, Mouse.Up);
                    if (IsInside(Hit(x, y), c)) Clicked(c, e);
                }
                SetHover(Enabled(Hit(x, y)));
                break;
            }
            case 4: // leave
                SetHover(null);
                HideTip();
                _tipOwner = null;
                break;
        }
        SyncCursor();
    }

    Control? _otherCaptured;
    bool _right, _middle;

    /// <summary>The right or the middle button went down or up (bz-abi BUTTON_DOWN / BUTTON_UP).
    /// A right click that nothing used asks for the context menu.</summary>
    public void DispatchButton(PointerButton button, bool down, int x, int y)
    {
        _pointer = new Point(x, y);
        HideTip();
        if (button == PointerButton.Right) _right = down; else if (button == PointerButton.Middle) _middle = down;
        var e = new PointerEventArgs { X = x, Y = y, Button = button, RightButton = _right, MiddleButton = _middle, Modifiers = Held, ClickCount = _clicks };
        if (down)
        {
            var t = Enabled(Hit(x, y));
            if (_popups.Count > 0)
            {
                // like the left button outside a menu: the menu goes, a dialog stays
                CloseLightDismissFrom(t);
                t = Enabled(Hit(x, y));
                if (_popups.Count > 0 && (t == null || !IsInsideAnyPopup(t))) return;
            }
            SetHover(t);
            _otherCaptured = t;
            for (var c = t; c != null; c = c.Parent)
                if (c.Focusable && c.IsEffectivelyEnabled) { SetFocus(c, false); break; }
            e.ClickCount = CountPress(button, x, y, false);
            Bubble(t, e, 4);
            Raise(t, e, Mouse.Down);
            return;
        }
        var held = _otherCaptured;
        if (!_right && !_middle) _otherCaptured = null;
        if (held == null) return;
        Bubble(held, e, 5);
        Raise(held, e, Mouse.Up);
        if (IsInside(Hit(x, y), held)) Clicked(held, e);
        // released where it was pressed: a click
        if (!e.Handled && button == PointerButton.Right && IsInside(Enabled(Hit(x, y)), held)) RequestContext(held, x, y);
    }

    /// <summary>Ask for the menu of a control (or of the nearest one around it that has one).</summary>
    public bool RequestContext(Control? c, int x, int y)
    {
        var e = new PointerEventArgs { X = x, Y = y, Button = PointerButton.Right };
        Bubble(c, e, 6);
        return e.Handled;
    }

    void CloseLightDismissFrom(Control? target)
    {
        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            var p = _popups[i];
            if (!p.IsLightDismiss || IsInside(target, p.Child)) break;
            ClosePopup(p);
        }
    }

    bool IsInsideAnyPopup(Control t)
    {
        foreach (var p in _popups) if (IsInside(t, p.Child)) return true;
        return false;
    }

    static bool IsInside(Control? c, Control? root)
    {
        if (root == null) return false;
        for (; c != null; c = c.Parent) if (c == root) return true;
        return false;
    }

    /// <summary>A key from KEY_READ: to the focused control (bubbling), then Tab / Escape / shortcuts.</summary>
    /// <summary>Games: deliver key presses and releases (KEY_EVENT) to the focused
    /// control's <see cref="Control.OnKeyEvent"/> instead of characters.</summary>
    public bool RawKeys { get; set; }

    readonly HashSet<int> _down = new HashSet<int>();

    /// <summary>Whether a raw key is held (from the events this window got).</summary>
    public bool IsKeyDown(int code) => _down.Contains(code);

    /// <summary>A raw key press / release (the device's KEY_EVENT, or a test).</summary>
    public void DispatchKeyEvent(int code, bool pressed)
    {
        if (pressed) _down.Add(code); else _down.Remove(code);
        var e = new RawKeyEventArgs { Code = code, Pressed = pressed };
        for (var c = _focused; c != null && !e.Handled; c = c.Parent) c.OnKeyEvent(e);
    }

    /// <summary>Tests: press and release keys by character ("aa d").</summary>
    public void SimulateKeyEvents(string keys)
    {
        foreach (char k in keys) { int code = RawKey.FromChar(k); DispatchKeyEvent(code, true); DispatchKeyEvent(code, false); }
    }

    public void DispatchKey(char key)
    {
        if (key == Keys.Rubout) key = Keys.Delete;
        if (key == '\r') key = Keys.Enter;
        HideTip();
        var e = new KeyEventArgs { Key = key, Source = _focused };
        if (_focused != null && (key != Keys.Tab || _focused.AcceptsTab))
        {
            if (!_focused.PseudoClasses.Contains(":focus-visible") && !Keys.IsPrintable(key)) _focused.SetPseudo(":focus-visible", true);
            for (var c = _focused; c != null && !e.Handled; c = c.Parent) c.OnKeyDown(e);
        }
        if (e.Handled) return;
        if (key == Keys.Menu)
        {
            var b = (_focused ?? this).Bounds;
            RequestContext(_focused ?? _content, b.X + Math.Min(b.Width / 2, 60), b.Y + Math.Min(b.Height / 2, 40));
            return;
        }
        if (key == Keys.Tab) { MoveFocus(); return; }
        if (key == Keys.Escape && _popups.Count > 0) { ClosePopup(_popups[_popups.Count - 1]); return; }
        UnhandledKey?.Invoke(e);
        // XY focus last: an app that wants the arrows keeps them
        if (!e.Handled && XYFocus && (key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right)) MoveFocus(key);
    }

    internal void SetFocus(Control? c, bool keyboard)
    {
        if (c == _focused) { if (keyboard) c?.SetPseudo(":focus-visible", true); return; }
        var old = _focused;
        _focused = c;
        old?.OnLostFocus();
        if (c != null)
        {
            c.OnGotFocus();
            if (keyboard) c.SetPseudo(":focus-visible", true);
        }
        _renderDirty = true;
        SyncTextInput();
    }

    /// <summary>Tab navigation: the next focusable control in tree order (popups first when open).</summary>
    public void MoveFocus()
    {
        Control root = _popups.Count > 0 ? _popups[_popups.Count - 1].Child : (Control?)_content ?? this;
        var order = new List<Control>();
        if (root.Focusable) order.Add(root);
        foreach (var d in root.Descendants())
            if (d.Focusable && d.IsVisible && d.IsEffectivelyEnabled && !d.Bounds.IsEmpty && IsShown(d)) order.Add(d);
        if (order.Count == 0) return;
        int i = _focused == null ? -1 : order.IndexOf(_focused);
        SetFocus(order[(i + 1) % order.Count], true);
    }

    /// <summary>XY focus (TV remotes, game pads, keyboards): an arrow key the focused
    /// control did not use moves the focus to the nearest focusable control in that
    /// direction. On by default; a game turns it off.</summary>
    public bool XYFocus { get; set; } = true;

    /// <summary>Move the focus in a direction (Keys.Up/Down/Left/Right). False when
    /// nothing lies that way (the focus stays).</summary>
    public bool MoveFocus(char direction)
    {
        Control root = _popups.Count > 0 ? _popups[_popups.Count - 1].Child : (Control?)_content ?? this;
        var all = new List<Control>();
        foreach (var d in root.Descendants())
            if (d.Focusable && d.IsVisible && d.IsEffectivelyEnabled && !d.Bounds.IsEmpty && IsShown(d)) all.Add(d);
        if (all.Count == 0) return false;
        if (_focused == null || !all.Contains(_focused)) { SetFocus(all[0], true); return true; }
        var f = _focused.Bounds;
        Control? best = null;
        long bestScore = long.MaxValue;
        foreach (var c in all)
        {
            if (c == _focused) continue;
            var b = c.Bounds;
            int primary, perp;
            bool overlap;
            switch (direction)
            {
                case Keys.Right: primary = b.X - f.Right; overlap = b.Y < f.Bottom && b.Bottom > f.Y; perp = Gap(b.Y, b.Bottom, f.Y, f.Bottom); if (b.X + b.Width / 2 <= f.X + f.Width / 2) continue; break;
                case Keys.Left: primary = f.X - b.Right; overlap = b.Y < f.Bottom && b.Bottom > f.Y; perp = Gap(b.Y, b.Bottom, f.Y, f.Bottom); if (b.X + b.Width / 2 >= f.X + f.Width / 2) continue; break;
                case Keys.Down: primary = b.Y - f.Bottom; overlap = b.X < f.Right && b.Right > f.X; perp = Gap(b.X, b.Right, f.X, f.Right); if (b.Y + b.Height / 2 <= f.Y + f.Height / 2) continue; break;
                default: primary = f.Y - b.Bottom; overlap = b.X < f.Right && b.Right > f.X; perp = Gap(b.X, b.Right, f.X, f.Right); if (b.Y + b.Height / 2 >= f.Y + f.Height / 2) continue; break;
            }
            // in line first, then near: a control straight ahead beats a closer one off to the side
            long score = (overlap ? 0 : 1_000_000L) + Math.Max(0, primary) * 4L + perp * 3L;
            if (score < bestScore) { bestScore = score; best = c; }
        }
        if (best == null) return false;
        SetFocus(best, true);
        best.BringIntoView();
        return true;
    }

    static int Gap(int a0, int a1, int b0, int b1) => a1 <= b0 ? b0 - a1 : b1 <= a0 ? a0 - b1 : 0;

    static bool IsShown(Control c)
    {
        for (var p = c; p != null; p = p.Parent) if (!p.IsVisible) return false;
        return true;
    }

    internal void OnControlDetached(Control c)
    {
        if (_hover == c) _hover = null;
        if (_captured == c) _captured = null;
        if (_otherCaptured == c) _otherCaptured = null;
        if (_focused == c) _focused = null;
        if (_tipOwner == c) _tipOwner = null;
    }

    // ---- tooltips + press-and-hold
    static Control? FindTipOwner(Control? c)
    {
        for (; c != null; c = c.Parent)
            if (ToolTip.GetTip(c) != null) return c;
        return null;
    }

    void HideTip()
    {
        if (_tip != null) { var t = _tip; _tip = null; ClosePopup(t); }
    }

    /// <summary>Timed work of the window (called by the event loop).</summary>
    internal void Tick()
    {
        long now = Clock.Now;
        if (_tipOwner != null && _tip == null && _captured == null && now - _tipSince > 700)
        {
            var tip = ToolTip.GetTip(_tipOwner);
            if (tip != null)
            {
                _tip = new Popup(new ToolTip { Content = tip }) { Placement = PlacementMode.Pointer, PointerPosition = _pointer, IsLightDismiss = false };
                OpenPopup(_tip);
            }
            _tipOwner = null;
        }
        if (_captured != null && _pressAt != 0 && !_holdFired && now - _pressAt > 650)
        {
            _holdFired = true;
            var e = new PointerEventArgs { X = _pressPos.X, Y = _pressPos.Y, LeftButton = true, Source = _captured };
            for (var c = _captured; c != null && !e.Handled; c = c.Parent) c.OnHold(e);
            if (!e.Handled) e.Handled = RequestContext(_captured, _pressPos.X, _pressPos.Y);
            if (!e.Handled) _holdFired = false;
        }
        TickTouch(now);
        SyncTextInput(); // a focused control detached or disabled
    }

    // ---- simulated input (self-tests drive the real routing with these)
    public void SimulatePointer(int kind, int x, int y) => DispatchPointer(kind, x, y, kind == 2 || kind == 1 && _captured != null);

    /// <summary>Move to, press and release over the centre of a control.</summary>
    public void SimulateClick(Control c)
    {
        UpdateLayout();
        var p = c.Bounds.Center;
        DispatchPointer(1, p.X, p.Y, false);
        DispatchPointer(2, p.X, p.Y, true);
        DispatchPointer(3, p.X, p.Y, false);
        UpdateLayout();
    }

    /// <summary>Press and release the right button over the centre of a control.</summary>
    public void SimulateRightClick(Control c)
    {
        UpdateLayout();
        var p = c.Bounds.Center;
        DispatchButton(PointerButton.Right, true, p.X, p.Y);
        DispatchButton(PointerButton.Right, false, p.X, p.Y);
        UpdateLayout();
    }

    public void SimulateClickAt(int x, int y)
    {
        UpdateLayout();
        DispatchPointer(1, x, y, false);
        DispatchPointer(2, x, y, true);
        DispatchPointer(3, x, y, false);
        UpdateLayout();
    }

    public void SimulateKeys(string keys)
    {
        foreach (char k in keys) DispatchKey(k);
        UpdateLayout();
    }

    internal bool PumpEvents()
    {
        bool any = false;
        if (_id != 0)
        {
            for (int n = 0; n < 32; n++)
            {
                long ev = Native.WinEvent(_id);
                if (ev == 0) break;
                any = true;
                int kind = (int)((ev >> 56) & 0xFF);
                int x = (short)(ev & 0xFFFF), y = (short)((ev >> 16) & 0xFFFF);
                bool left = ((ev >> 32) & 1) != 0;
                Clock.Handling(kind is 2 or 3 or 14 or 15 ? Native.WinCtl(15 | ((long)_id << 8), 0) : -1);
                if (kind == 5) Held = (KeyModifiers)((ev >> 32) & 7);
                else if (kind <= 3 || kind == 14 || kind == 15) Held = (KeyModifiers)((ev >> 40) & 7);
                if (kind == 5) DispatchWheel(x, y, (short)((ev >> 40) & 0xFFFF));
                else if (kind == 16) DispatchScroll(x, y, (int)((ev >> 32) & 0xFFF) << 20 >> 20, (int)((ev >> 44) & 0xFFF) << 20 >> 20);
                else if (kind == 17) SetActive(x != 0);
                else if (kind == 6) Resize(x, y);
                else if (kind == 7) DispatchRelative(x, y);
                else if (kind == 8) RequestClose();
                else if (kind >= 9 && kind <= 12)
                    DispatchTouch((TouchAction)(kind - 9), (int)((ev >> 32) & 0xFF), x, y, (int)((ev >> 40) & 0xFF));
                else if (kind == 14 || kind == 15)
                    DispatchButton(((ev >> 32) & 0xFF) == 4 ? PointerButton.Middle : PointerButton.Right, kind == 14, x, y);
                else if (kind == 13)
                    DispatchGesture((GestureKind)((ev >> 32) & 15), (GesturePhase)((ev >> 36) & 3), (short)((ev >> 40) & 0xFFFF), x, y);
                else
                {
                    bool touch = ((ev >> 39) & 1) != 0;
                    if (!DropTouchPointer(touch)) DispatchPointer(kind, x, y, left, touch);
                }
            }
            Clock.Handling(-1);
            if (RawKeys)
            {
                for (int n = 0; n < 32; n++)
                {
                    int ev = Native.KeyEvent();
                    if (ev == 0) break;
                    any = true;
                    DispatchKeyEvent(ev & 0xFFFF, (ev & 0x10000) != 0);
                }
                // a release that went elsewhere (focus moved): ask the device
                if (_down.Count > 0)
                    foreach (var code in _down.ToArray())
                        if (Native.KeyState(code) == 0) DispatchKeyEvent(code, false);
            }
            else
                for (int n = 0; n < 32; n++)
                {
                    int k = Native.KeyRead();
                    if (k == 0) break;
                    any = true;
                    DispatchKey((char)k);
                }
        }
        return any;
    }
}

/// <summary>A timer ticking on the UI loop (Avalonia DispatcherTimer).</summary>
public sealed class DispatcherTimer
{
    static readonly List<DispatcherTimer> _active = new List<DispatcherTimer>();
    long _next;

    public int IntervalMs { get; set; }
    public bool IsEnabled { get; private set; }
    public event Action? Tick;

    public DispatcherTimer(int intervalMs) { IntervalMs = intervalMs; }

    public void Start()
    {
        if (IsEnabled) return;
        IsEnabled = true;
        _next = Clock.Now + IntervalMs;
        _active.Add(this);
    }

    public void Stop()
    {
        IsEnabled = false;
        _active.Remove(this);
    }

    /// <summary>Call <paramref name="action"/> once after <paramref name="ms"/> milliseconds.</summary>
    public static DispatcherTimer RunOnce(int ms, Action action)
    {
        var t = new DispatcherTimer(ms);
        t.Tick += () => { t.Stop(); action(); };
        t.Start();
        return t;
    }

    internal static long NextDue()
    {
        long due = long.MaxValue;
        foreach (var t in _active) due = Math.Min(due, t._next);
        return due;
    }

    internal static void RunDue()
    {
        long now = Clock.Now;
        var due = new List<DispatcherTimer>();
        foreach (var t in _active) if (t._next <= now) due.Add(t);
        foreach (var t in due)
        {
            t._next = now + Math.Max(1, t.IntervalMs);
            t.Tick?.Invoke();
        }
    }
}

/// <summary>Work posted to the UI loop from other threads (Avalonia Dispatcher.UIThread.Post).</summary>
public static class Dispatcher
{
    static readonly object _lock = new object();
    static readonly List<Action> _queue = new List<Action>();

    public static void Post(Action a)
    {
        lock (_lock) _queue.Add(a);
    }

    internal static bool RunPending()
    {
        List<Action>? work = null;
        lock (_lock)
        {
            if (_queue.Count == 0) return false;
            work = new List<Action>(_queue);
            _queue.Clear();
        }
        foreach (var a in work) a();
        return true;
    }
}

/// <summary>The application: theme variant, global styles, the event loop.</summary>
public class Application
{
    public static Application? Current { get; private set; }

    public Styles Styles { get; } = new Styles();
    /// <summary>Templates by type for every window (see <see cref="DataTemplates"/>).</summary>
    public DataTemplates DataTemplates { get; } = new DataTemplates();
    public ThemeVariant ThemeVariant { get; private set; }
    readonly List<Window> _windows = new List<Window>();

    public Application(ThemeVariant variant = ThemeVariant.Dark)
    {
        Current = this;
        SetTheme(variant);
    }

    /// <summary>True on the live desktop; false during the headless boot self-tests.</summary>
    public static bool IsInteractive
    {
        get { try { return Native.IsInteractive() != 0; } catch (Exception) { return false; } }
    }

    /// <summary>Switch light/dark: rebuild the theme styles and restyle every open window.</summary>
    public void SetTheme(ThemeVariant variant)
    {
        ThemeVariant = variant;
        Theme.Use(variant);
        // keep app styles added after the theme
        var extra = new List<Style>();
        foreach (var s in Styles) if (!Theme.IsThemeStyle(s)) extra.Add(s);
        Styles.Clear();
        Styles.AddRange(Theme.BuildStyles());
        Styles.AddRange(extra);
        foreach (var w in _windows) w.RestyleAll();
    }

    internal void Register(Window w)
    {
        if (!_windows.Contains(w)) _windows.Add(w);
    }

    /// <summary>Track a window (theme switches restyle it).</summary>
    public void Apply(Window w) => Register(w);

    /// <summary>One iteration of the loop: input, timers, animations, layout, render.</summary>
    public bool RunOnce(Window w)
    {
        Register(w);
        bool any = w.PumpEvents();
        any |= Dispatcher.RunPending();
        DispatcherTimer.RunDue();
        if (Animator.Active) { Animator.Tick(); any = true; }
        w.Tick();
        w.CheckFonts();
        if (w.NeedsRender) w.RenderFrame();
        return any;
    }

    /// <summary>Run the event loop until the window closes.</summary>
    public void Run(Window w)
    {
        Register(w);
        w.RenderFrame();
        while (!w.IsClosed)
        {
            bool busy = RunOnce(w);
            if (!busy && !Animator.Active)
            {
                long wait = Math.Min(16, Math.Max(0, DispatcherTimer.NextDue() - Clock.Now));
                Thread.Sleep((int)Math.Max(5, wait));
            }
        }
    }
}
