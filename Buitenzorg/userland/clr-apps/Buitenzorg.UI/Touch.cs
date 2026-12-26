// Touch input (Sulur S1): contacts, gestures and manipulations.
//
// The kernel sends a window that asked for touch (WIN_CTL TOUCH, turned on for
// every Buitenzorg.UI window) TOUCH_DOWN/MOVE/UP/CANCEL per finger and GESTURE
// events it recognised; the first finger also arrives as an ordinary pointer
// (marked "from touch"), so every control works with a finger as it does with a
// mouse. On top of that:
//   * Control.OnTouch / Touched -- raw contacts, routed to the control under the
//     finger (it keeps the finger until it lifts) and bubbling up;
//   * Control.OnGesture / GestureRecognized -- tap, double tap, long press,
//     swipe, pinch, rotate, two-finger pan from the kernel;
//   * manipulations: a control with IsManipulationEnabled gets pan / zoom /
//     rotate deltas computed from the contacts, and inertia after a flick.
//     Once a manipulation starts (the finger moved, or a second one came) the
//     pressed control loses its press without a click, and the rest of the
//     touch is no longer delivered as a pointer. ScrollViewer uses it to scroll
//     by dragging.
using System;
using System.Collections.Generic;

namespace Buitenzorg.UI;

public enum TouchAction { Down, Move, Up, Cancel }

public sealed class TouchEventArgs
{
    public TouchAction Action { get; internal set; }
    /// <summary>The contact (0-9), the same from its Down to its Up.</summary>
    public int Id { get; internal set; }
    public int X { get; internal set; }
    public int Y { get; internal set; }
    /// <summary>Contacts down after this event.</summary>
    public int Count { get; internal set; }
    /// <summary>Set to stop bubbling; a handled Down also keeps the touch away from the pointer.</summary>
    public bool Handled { get; set; }
    public Control? Source { get; internal set; }
}

public enum GestureKind { None = 0, Tap = 1, DoubleTap = 2, LongPress = 3, Swipe = 4, Pinch = 5, Rotate = 6, Pan = 7, EdgeSwipe = 8 }
public enum GesturePhase { Begin = 0, Update = 1, End = 2 }
public enum SwipeDirection { Right = 0, Left = 1, Down = 2, Up = 3 }

public sealed class GestureEventArgs
{
    public GestureKind Kind { get; internal set; }
    public GesturePhase Phase { get; internal set; }
    /// <summary>The kernel's parameter: per mille for a pinch, degrees for a rotation,
    /// direction | speed &lt;&lt; 4 for a swipe, milliseconds for a long press.</summary>
    public int Parameter { get; internal set; }
    public int X { get; internal set; }
    public int Y { get; internal set; }
    public double Scale => Kind == GestureKind.Pinch ? Parameter / 1000.0 : 1.0;
    public int Angle => Kind == GestureKind.Rotate ? Parameter : 0;
    public SwipeDirection Direction => (SwipeDirection)(Parameter & 3);
    /// <summary>Swipe speed in pixels per second.</summary>
    public int Speed => Kind == GestureKind.Swipe ? (Parameter >> 4) * 100 : 0;
    public bool Handled { get; set; }
    public Control? Source { get; internal set; }
}

public sealed class ManipulationDeltaEventArgs
{
    /// <summary>Movement since the last delta (pixels).</summary>
    public double DeltaX { get; internal set; }
    public double DeltaY { get; internal set; }
    /// <summary>Zoom since the last delta (1 = none) and rotation (degrees, clockwise).</summary>
    public double Scale { get; internal set; } = 1;
    public double Rotation { get; internal set; }
    /// <summary>Totals since the manipulation started.</summary>
    public double TotalX { get; internal set; }
    public double TotalY { get; internal set; }
    public double TotalScale { get; internal set; } = 1;
    public double TotalRotation { get; internal set; }
    /// <summary>The centre of the contacts, in window coordinates.</summary>
    public double OriginX { get; internal set; }
    public double OriginY { get; internal set; }
    /// <summary>The fingers are off: this delta comes from the inertia after a flick.</summary>
    public bool IsInertial { get; internal set; }
    public int Contacts { get; internal set; }
}

public sealed class ManipulationCompletedEventArgs
{
    public double TotalX { get; internal set; }
    public double TotalY { get; internal set; }
    public double TotalScale { get; internal set; } = 1;
    public double TotalRotation { get; internal set; }
    /// <summary>Velocity when the fingers lifted (pixels per second).</summary>
    public double VelocityX { get; internal set; }
    public double VelocityY { get; internal set; }
    /// <summary>True when this ends the inertia (not the lift itself).</summary>
    public bool AfterInertia { get; internal set; }
}

public partial class Control
{
    /// <summary>Pan / zoom / rotate this control with fingers: <see cref="OnManipulationDelta"/>
    /// gets the movement, with inertia after a flick when <see cref="InertiaEnabled"/>.</summary>
    public bool IsManipulationEnabled { get; set; }
    public bool InertiaEnabled { get; set; } = true;
    /// <summary>Raw touch contacts over this control.</summary>
    public event Action<Control, TouchEventArgs>? Touched;
    public event Action<Control, GestureEventArgs>? GestureRecognized;
    public event Action<Control, ManipulationDeltaEventArgs>? ManipulationDelta;
    public event Action<Control, ManipulationCompletedEventArgs>? ManipulationCompleted;
    protected internal virtual void OnTouch(TouchEventArgs e) => Touched?.Invoke(this, e);
    protected internal virtual void OnGesture(GestureEventArgs e) => GestureRecognized?.Invoke(this, e);
    protected internal virtual void OnManipulationDelta(ManipulationDeltaEventArgs e) => ManipulationDelta?.Invoke(this, e);
    protected internal virtual void OnManipulationCompleted(ManipulationCompletedEventArgs e) => ManipulationCompleted?.Invoke(this, e);
}

public sealed partial class Window
{
    /// <summary>Movement (px) before a touch on a manipulable control becomes a manipulation.</summary>
    public const int ManipulationSlop = 10;

    readonly Dictionary<int, Control?> _touchTarget = new Dictionary<int, Control?>();
    readonly Dictionary<int, (double X, double Y)> _contacts = new Dictionary<int, (double X, double Y)>();
    bool _touchOwnsPointer;
    Control? _manipCandidate, _manip;
    (double X, double Y) _manipStart;
    double _totX, _totY, _totScale = 1, _totRot, _velX, _velY;
    long _lastMoveAt, _inertiaAt;
    bool _inertia;

    /// <summary>Contacts down now (window coordinates).</summary>
    public int TouchCount => _contacts.Count;
    /// <summary>The control being manipulated (or in inertia), if any.</summary>
    public Control? ManipulationTarget => _manip;

    /// <summary>A pointer event from the first finger: dropped once the touch belongs to
    /// a control (it handled the Down) or to a manipulation.</summary>
    internal bool DropTouchPointer(bool fromTouch) => fromTouch && _touchOwnsPointer;

    /// <summary>A contact went down, moved, lifted or was cancelled (window coordinates).</summary>
    public void DispatchTouch(TouchAction action, int id, int x, int y, int count)
    {
        if (action == TouchAction.Cancel)
        {
            foreach (var kv in _touchTarget)
                Bubble(kv.Value, new TouchEventArgs { Action = TouchAction.Cancel, Id = kv.Key, Count = 0 });
            _touchTarget.Clear();
            _contacts.Clear();
            EndManipulation(false);
            _captured = null;
            _pressAt = 0;
            UpdateLayout();
            return;
        }
        if (action == TouchAction.Down)
        {
            if (_contacts.Count == 0)
            {
                _touchOwnsPointer = false;
                StopInertia();
                _manipCandidate = null;
                for (var c = Enabled(Hit(x, y)); c != null; c = c.Parent)
                    if (c.IsManipulationEnabled) { _manipCandidate = c; break; }
                _manipStart = (x, y);
            }
            var t = Enabled(Hit(x, y));
            _touchTarget[id] = t;
            var prevCentre = Centre();
            _contacts[id] = (x, y);
            var e = new TouchEventArgs { Action = action, Id = id, X = x, Y = y, Count = count };
            Bubble(t, e);
            if (e.Handled && count == 1) _touchOwnsPointer = true;
            if (_manip == null && _manipCandidate != null && _contacts.Count >= 2) StartManipulation();
            _lastMoveAt = TouchNow;
            UpdateLayout();
            return;
        }
        _touchTarget.TryGetValue(id, out var target);
        if (action == TouchAction.Move)
        {
            if (!_contacts.ContainsKey(id)) return;
            var before = Snapshot();
            _contacts[id] = (x, y);
            Bubble(target, new TouchEventArgs { Action = action, Id = id, X = x, Y = y, Count = count });
            if (_manip == null && _manipCandidate != null && Math.Abs(x - _manipStart.X) + Math.Abs(y - _manipStart.Y) > ManipulationSlop)
            {
                StartManipulation();
                before = Snapshot(); // the delta counts from here
                _contacts[id] = (x, y);
            }
            if (_manip != null) Deliver(before, Snapshot());
            UpdateLayout();
            return;
        }
        // up
        _touchTarget.Remove(id);
        _contacts.Remove(id);
        Bubble(target, new TouchEventArgs { Action = action, Id = id, X = x, Y = y, Count = count });
        if (_contacts.Count == 0)
        {
            if (_manip != null)
            {
                // a finger resting before the lift is no flick
                if (TouchNow - _lastMoveAt > 100) { _velX = 0; _velY = 0; }
                EndManipulation(_manip.InertiaEnabled && Math.Abs(_velX) + Math.Abs(_velY) > 150);
            }
            _manipCandidate = null;
        }
        UpdateLayout();
    }

    /// <summary>A gesture the kernel recognised: to the control under it, bubbling.</summary>
    public void DispatchGesture(GestureKind kind, GesturePhase phase, int parameter, int x, int y)
    {
        var e = new GestureEventArgs { Kind = kind, Phase = phase, Parameter = parameter, X = x, Y = y };
        var c = Enabled(Hit(x, y));
        e.Source = c;
        for (; c != null && !e.Handled; c = c.Parent) c.OnGesture(e);
        if (kind == GestureKind.Pinch)
        {
            // by how much since the last one
            if (phase == GesturePhase.Begin) _pinched = 1000;
            if (!e.Handled && parameter > 0 && parameter != _pinched) DispatchZoom(x, y, (double)parameter / _pinched, true);
            if (parameter > 0) _pinched = parameter;
        }
        UpdateLayout();
    }
    int _pinched = 1000;

    static void Bubble(Control? c, TouchEventArgs e)
    {
        e.Source = c;
        for (; c != null && !e.Handled; c = c.Parent) c.OnTouch(e);
    }

    (double X, double Y) Centre()
    {
        if (_contacts.Count == 0) return (0, 0);
        double sx = 0, sy = 0;
        foreach (var p in _contacts.Values) { sx += p.X; sy += p.Y; }
        return (sx / _contacts.Count, sy / _contacts.Count);
    }

    // centre, plus distance and angle of the two lowest contact ids (when two are down)
    (double Cx, double Cy, double Dist, double Angle, int N, int A, int B) Snapshot()
    {
        var c = Centre();
        int a = -1, b = -1;
        foreach (var id in _contacts.Keys)
        {
            if (a < 0 || id < a) { b = a; a = id; }
            else if (b < 0 || id < b) b = id;
        }
        if (b < 0) return (c.X, c.Y, 0, 0, _contacts.Count, a, b);
        var p = _contacts[a];
        var q = _contacts[b];
        double dx = q.X - p.X, dy = q.Y - p.Y;
        return (c.X, c.Y, Math.Sqrt(dx * dx + dy * dy), Math.Atan2(dy, dx) * 180 / Math.PI, _contacts.Count, a, b);
    }

    void StartManipulation()
    {
        _manip = _manipCandidate;
        _touchOwnsPointer = true;
        _totX = _totY = _totRot = 0;
        _totScale = 1;
        _velX = _velY = 0;
        _lastMoveAt = TouchNow;
        // the pressed control loses its press without a click
        if (_captured != null) { _captured = null; _pressAt = 0; SetHover(null); }
    }

    void Deliver((double Cx, double Cy, double Dist, double Angle, int N, int A, int B) a,
                 (double Cx, double Cy, double Dist, double Angle, int N, int A, int B) b)
    {
        double dx = b.Cx - a.Cx, dy = b.Cy - a.Cy, scale = 1, rot = 0;
        // the same contacts on both sides: the change is movement; a contact
        // that came or went only moves the centre, which is not a pan
        if (a.N != b.N || a.A != b.A || a.B != b.B) { dx = 0; dy = 0; }
        else if (b.N >= 2 && a.Dist > 0)
        {
            scale = b.Dist / a.Dist;
            rot = b.Angle - a.Angle;
            if (rot > 180) rot -= 360;
            if (rot < -180) rot += 360;
        }
        if (dx == 0 && dy == 0 && scale == 1 && rot == 0) return;
        long now = TouchNow;
        double dt = Math.Max(1, now - _lastMoveAt);
        _lastMoveAt = now;
        // velocity in px/s, smoothed over the last few moves
        _velX = _velX * 0.4 + dx * 1000 / dt * 0.6;
        _velY = _velY * 0.4 + dy * 1000 / dt * 0.6;
        Send(dx, dy, scale, rot, b.Cx, b.Cy, false, b.N);
    }

    void Send(double dx, double dy, double scale, double rot, double ox, double oy, bool inertial, int n)
    {
        if (_manip == null) return;
        _totX += dx;
        _totY += dy;
        _totScale *= scale;
        _totRot += rot;
        _manip.OnManipulationDelta(new ManipulationDeltaEventArgs
        {
            DeltaX = dx, DeltaY = dy, Scale = scale, Rotation = rot,
            TotalX = _totX, TotalY = _totY, TotalScale = _totScale, TotalRotation = _totRot,
            OriginX = ox, OriginY = oy, IsInertial = inertial, Contacts = n,
        });
    }

    void EndManipulation(bool withInertia)
    {
        if (_manip == null) return;
        _manip.OnManipulationCompleted(new ManipulationCompletedEventArgs
        {
            TotalX = _totX, TotalY = _totY, TotalScale = _totScale, TotalRotation = _totRot,
            VelocityX = _velX, VelocityY = _velY,
        });
        if (withInertia) { _inertia = true; _inertiaAt = Clock.Now; }
        else _manip = null;
    }

    void StopInertia()
    {
        if (!_inertia) return;
        _inertia = false;
        var m = _manip;
        _manip = null;
        m?.OnManipulationCompleted(new ManipulationCompletedEventArgs { TotalX = _totX, TotalY = _totY, TotalScale = _totScale, TotalRotation = _totRot, AfterInertia = true });
    }

    /// <summary>Inertia after a flick: the velocity decays (to 1/e in ~0.33 s); `Tick` runs it.</summary>
    public void StepInertia(long elapsedMs)
    {
        if (!_inertia || _manip == null) return;
        double dt = Math.Max(1, elapsedMs);
        double decay = Math.Exp(-dt / 330.0);
        double dx = _velX * dt / 1000, dy = _velY * dt / 1000;
        _velX *= decay;
        _velY *= decay;
        Send(dx, dy, 1, 0, 0, 0, true, 0);
        if (Math.Abs(_velX) + Math.Abs(_velY) < 20) StopInertia();
        UpdateLayout();
    }

    /// <summary>True while a flick is still coasting.</summary>
    public bool InInertia => _inertia;

    void TickTouch(long now)
    {
        if (!_inertia) return;
        long dt = now - _inertiaAt;
        if (dt < 15) return;
        _inertiaAt = now;
        StepInertia(dt);
    }

    // ---- simulated touch (self-tests): what the kernel sends for a finger,
    //      including the pointer events of the first contact
    //      `at` (ms, optional) stands in for the clock, so a velocity does not
    //      depend on how fast the test itself runs (an interpreter is slow)
    long _simNow = -1;
    long TouchNow => _simNow >= 0 ? _simNow : Clock.Now;

    public void SimulateTouchDown(int id, int x, int y, long at = -1)
    {
        _simNow = at;
        DispatchTouch(TouchAction.Down, id, x, y, _contacts.Count + 1);
        _simNow = -1;
        if (_contacts.Count == 1 && !DropTouchPointer(true)) DispatchPointer(2, x, y, true);
    }

    public void SimulateTouchMove(int id, int x, int y, long at = -1)
    {
        bool first = PrimaryContact() == id;
        _simNow = at;
        DispatchTouch(TouchAction.Move, id, x, y, _contacts.Count);
        _simNow = -1;
        if (first && !DropTouchPointer(true)) DispatchPointer(1, x, y, true);
    }

    public void SimulateTouchUp(int id, int x, int y, long at = -1)
    {
        bool first = PrimaryContact() == id;
        _simNow = at;
        DispatchTouch(TouchAction.Up, id, x, y, Math.Max(0, _contacts.Count - 1));
        _simNow = -1;
        if (first && !DropTouchPointer(true)) DispatchPointer(3, x, y, false);
    }

    int _primary = -1;
    int PrimaryContact()
    {
        if (_contacts.Count == 0) return -1;
        if (!_contacts.ContainsKey(_primary)) foreach (var k in _contacts.Keys) { _primary = k; break; }
        return _primary;
    }
}
