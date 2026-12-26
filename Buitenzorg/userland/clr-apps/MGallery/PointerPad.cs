// The gallery's page for the pointer: a bed that is moved, turned larger and
// clicked, beside it every event as it comes. The quickest way to see what a
// touch pad, a mouse or a finger sends on a machine.

using Buitenzorg.UI;

namespace MGallery;

/// <summary>A bed of plants on squared paper: two fingers or the wheel move it, a pinch or
/// Ctrl + wheel makes it larger, clicks leave a mark in the colour of the button.</summary>
public sealed class PointerPad : Control
{
    /// <summary>The newest first; an event that repeats counts up.</summary>
    public readonly List<string> Log = new();
    public double Zoom { get; private set; } = 1;
    public double Left { get; private set; }
    public double Top { get; private set; }
    public event Action? Changed;
    readonly List<(double X, double Y, PointerButton Button)> _marks = new();
    readonly bool[] _down = new bool[3];
    string _last = "";
    int _times;

    public PointerPad() { Focusable = true; Height = 300; }
    protected override Size MeasureOverride(Size a) => new(a.Width, 300);

    /// <summary>One line in the log; <paramref name="kind"/> says what may be counted together.</summary>
    void Note(string kind, string text)
    {
        if (kind == _last && Log.Count > 0) { _times++; Log[0] = text + "  x" + _times; }
        else { _last = kind; _times = 1; Log.Insert(0, text); }
        if (Log.Count > 14) Log.RemoveAt(14);
        InvalidateVisual();
        Changed?.Invoke();
    }

    static string With(KeyModifiers m) => m == KeyModifiers.None ? "" : "  + " + m;
    static string Name(PointerButton b) => b == PointerButton.Right ? "kanan" : b == PointerButton.Middle ? "tengah" : "kiri";

    protected override void OnMouseDown(PointerEventArgs e) { base.OnMouseDown(e); _down[(int)e.Button % 3] = true; Note("d" + e.Button + e.ClickCount, "MouseDown " + Name(e.Button) + "  klik ke-" + e.ClickCount + With(e.Modifiers)); Focus(); }
    protected override void OnMouseUp(PointerEventArgs e) { base.OnMouseUp(e); _down[(int)e.Button % 3] = false; Note("u" + e.Button, "MouseUp " + Name(e.Button)); }
    protected override void OnMouseMove(PointerEventArgs e) { base.OnMouseMove(e); Note("m", "MouseMove " + (e.X - Bounds.X) + ", " + (e.Y - Bounds.Y)); }
    protected override void OnMouseClick(PointerEventArgs e)
    {
        base.OnMouseClick(e);
        _marks.Add(((e.X - Bounds.X - Left) / Zoom, (e.Y - Bounds.Y - Top) / Zoom, e.Button));
        if (_marks.Count > 40) _marks.RemoveAt(0);
        Note("c" + e.Button, "MouseClick " + Name(e.Button) + With(e.Modifiers));
    }
    protected override void OnMouseDoubleClick(PointerEventArgs e) { base.OnMouseDoubleClick(e); Note("dc", "MouseDoubleClick " + Name(e.Button)); }
    protected override void OnTapped(PointerEventArgs e) { base.OnTapped(e); Note("t", "Tapped"); }
    protected override void OnRightTapped(PointerEventArgs e) { base.OnRightTapped(e); Note("rt", "RightTapped"); }
    protected override void OnHold(PointerEventArgs e) { base.OnHold(e); Note("h", "Hold"); e.Handled = true; }
    protected override void OnPointerExited() { base.OnPointerExited(); Note("x", "PointerExited"); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key == Keys.Tab) return;
        Note("k" + e.Key, "KeyDown " + (e.Key > ' ' && e.Key < '\uE000' ? e.Key.ToString() : "U+" + ((int)e.Key).ToString("X4")) + With(e.Modifiers));
    }

    protected override void OnMouseWheel(PointerEventArgs e)
    {
        base.OnMouseWheel(e);
        Top += e.WheelDelta * 36;
        Note("w", "MouseWheel " + e.WheelDelta);
        e.Handled = true;
    }
    protected override void OnPointerWheelChanged(PointerEventArgs e) { base.OnPointerWheelChanged(e); e.Handled = true; }
    protected override void OnScrollGesture(ScrollEventArgs e)
    {
        base.OnScrollGesture(e);
        Left += e.DeltaX;
        Top += e.DeltaY;
        Note("s", "ScrollGesture " + e.DeltaX + ", " + e.DeltaY);
        e.Handled = true;
    }
    protected override void OnZoomRequested(ZoomEventArgs e)
    {
        base.OnZoomRequested(e);
        double was = Zoom;
        Zoom = Math.Clamp(Zoom * e.Factor, 0.25, 6);
        // what is under the pointer stays there
        double x = e.X - Bounds.X, y = e.Y - Bounds.Y;
        Left = x - (x - Left) * Zoom / was;
        Top = y - (y - Top) * Zoom / was;
        Note("z", "ZoomRequested " + e.Factor.ToString("0.00"));
        e.Handled = true;
    }
    protected override void OnGotFocus() { base.OnGotFocus(); InvalidateVisual(); }
    protected override void OnLostFocus() { base.OnLostFocus(); InvalidateVisual(); }

    static int ColorOf(PointerButton b) => b == PointerButton.Right ? 0xE8735F : b == PointerButton.Middle ? 0xC792EA : 0xE9B44C;

    public override void Render(DrawingContext dc)
    {
        var r = Bounds;
        dc.FillRoundRect(r, 8, Theme.SurfaceLo);
        dc.PushClip(new Rect(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2));
        double step = 48 * Zoom;
        for (double x = Left % step; x < r.Width; x += step) if (x > 0) dc.Line(r.X + (int)x, r.Y, r.X + (int)x, r.Bottom, Theme.Stroke);
        for (double y = Top % step; y < r.Height; y += step) if (y > 0) dc.Line(r.X, r.Y + (int)y, r.Right, r.Y + (int)y, Theme.Stroke);
        // the bed: a leaf in every fourth square
        int size = Math.Max(3, (int)(10 * Zoom));
        for (int i = 0; i < 24; i++)
        {
            int x = r.X + (int)(Left + ((i % 6) * 96 + 72) * Zoom), y = r.Y + (int)(Top + ((i / 6) * 96 + 72) * Zoom);
            if (x > r.Right || y > r.Bottom || x < r.X - 2 * size || y < r.Y - 2 * size) continue;
            dc.Ellipse(new Rect(x - size, y - size / 2, 2 * size, size), i % 5 == 0 ? 0x8ED08A : 0x4F8F72, true);
        }
        foreach (var (mx, my, button) in _marks)
        {
            int x = r.X + (int)(Left + mx * Zoom), y = r.Y + (int)(Top + my * Zoom);
            dc.Ellipse(new Rect(x - 5, y - 5, 11, 11), ColorOf(button), true);
        }
        // the three buttons, and how large
        for (int b = 0; b < 3; b++)
        {
            var box = new Rect(r.X + 12 + b * 22, r.Bottom - 32, 18, 20);
            var which = b == 0 ? PointerButton.Left : b == 1 ? PointerButton.Middle : PointerButton.Right;
            if (_down[(int)which % 3]) dc.FillRoundRect(box, 5, ColorOf(which));
            dc.StrokeRoundRect(box, 5, ColorOf(which));
        }
        dc.Text(r.X + 86, r.Bottom - 32, (Zoom * 100).ToString("0") + " %", Theme.Text);
        dc.PopClip();
        dc.StrokeRoundRect(r, 8, IsFocused ? Theme.Accent : Theme.Stroke);
    }
}
