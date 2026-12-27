// The look: a travel poster of the 1930s, when the botanical garden was what
// people came to Buitenzorg for. Flat gouache pictures, five inks, one display
// face (Josefin Sans) used only for titles; everything else is quiet.

using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;

namespace MTanam;

public static class Look
{
    public const int Night = 0x0E1D17, Shade = 0x15291F, Cream = 0xF3EBD6, Dim = 0xBCC7B4, Faint = 0x8FA394;
    public const int Turmeric = 0xF2C25B, TurmericHi = 0xF7D27C, Brick = 0xC8553D, BrickText = 0xF0907A, Sea = 0x4E86A6;
    public const int Leaf = 0x5FAE86, LeafLight = 0x8FD0A9, LeafDeep = 0x4A9470, LeafShade = 0x377A5A;

    /// <summary>The toolkit in the poster's inks.</summary>
    public static void Inks(ThemeVariant _)
    {
        Theme.Bg = Night; Theme.BgBottom = Night;
        Theme.Surface = 0x1B3328; Theme.SurfaceHi = 0x254536; Theme.SurfaceLo = 0x10211A;
        Theme.Stroke = 0x48685A; Theme.StrokeSoft = 0x2C4A3C;
        Theme.Text = Cream; Theme.TextMuted = Dim; Theme.TextFaint = Faint;
        Theme.Accent = Turmeric; Theme.AccentHi = TurmericHi; Theme.AccentLo = 0xC99A3C; Theme.OnAccent = 0x231A08;
        Theme.Sun = Turmeric; Theme.Danger = Brick; Theme.FocusRing = Turmeric;
    }

    static int _title;
    static long _seen = -1;

    /// <summary>The display face, or 0 when it is not there.</summary>
    public static int TitleFont
    {
        get
        {
            if (_seen != Fonts.Generation) { _seen = Fonts.Generation; _title = Fonts.Find("Josefin Sans", true); }
            return _title;
        }
    }
}

/// <summary>A title in the display face, one line for each line of its text.</summary>
public sealed class Title : Control
{
    string _text;
    readonly int _px;
    public Title(string text, int px = 46) { _text = text; _px = px; IsHitTestVisible = false; }
    public string Text { get => _text; set { if (_text == value) return; _text = value; InvalidateMeasure(); InvalidateVisual(); } }
    int Line => _px * 104 / 100;

    static int Wide(string s, int px) => Look.TitleFont > 0 ? Fonts.MeasureIn(Look.TitleFont, px, s) : Fonts.Measure(s, 2);

    /// <summary>The size that fits: long titles get smaller on a narrow screen.</summary>
    int Fit(int width)
    {
        int px = _px;
        foreach (var l in _text.Split('\n')) while (px > 22 && Wide(l, px) > width) px -= 2;
        return px;
    }

    protected override Size MeasureOverride(Size available)
    {
        int px = Fit(available.Width), w = 0, n = 0;
        foreach (var l in _text.Split('\n')) { w = Math.Max(w, Wide(l, px)); n++; }
        return new Size(Math.Min(w + 2, available.Width), n * (px * 104 / 100) + px / 6);
    }

    public override void Render(DrawingContext dc)
    {
        int px = Fit(Bounds.Width), y = Bounds.Y;
        foreach (var l in _text.Split('\n'))
        {
            if (Look.TitleFont > 0) dc.TextIn(Bounds.X, y, l, Look.Cream, Look.TitleFont, px);
            else dc.Text(Bounds.X, y, l, Look.Cream, 2);
            y += px * 104 / 100;
        }
    }
}

/// <summary>A choice with a sentence under it; the chosen one has a seed in its circle.</summary>
public sealed class Choice : Control
{
    readonly string _title, _text;
    readonly bool _warn;
    bool _on;
    List<string> _lines = new();
    int _for = -1;
    public event Action<Choice>? Chosen;

    public Choice(string title, string text, bool warn = false)
    {
        _title = title; _text = text; _warn = warn;
        Focusable = true;
        Cursor = PointerCursor.Hand;
    }

    public bool IsOn { get => _on; set { _on = value; InvalidateVisual(); } }

    protected override Size MeasureOverride(Size available)
    {
        int w = Math.Min(available.Width, 640);
        if (_for != w) { _for = w; _lines = _text.Length == 0 ? new() : TextBlock.WrapPx(_text, w - 62, 0, true); }
        return new Size(w, 14 + 20 + _lines.Count * 20 + 12);
    }

    public override void Render(DrawingContext dc)
    {
        var r = Bounds;
        dc.BlendRoundRect(r, 8, _on ? 0x2B4A3A : Look.Night, _on ? 235 : IsPointerOver ? 190 : 140);
        dc.StrokeRoundRect(r, 8, _on ? Look.Turmeric : IsFocused || IsPointerOver ? Look.Faint : Theme.StrokeSoft, _on ? 2 : 1);
        var seed = new Rect(r.X + 17, r.Y + 15, 16, 16);
        dc.Ellipse(seed, _on ? Look.Turmeric : Look.Faint, false);
        if (_on) dc.Ellipse(seed.Inflate(-4), Look.Turmeric, true);
        dc.Text(r.X + 46, r.Y + 14, _title, IsEnabled ? Look.Cream : Look.Faint, 1);
        int y = r.Y + 36;
        foreach (var l in _lines) { dc.Text(r.X + 46, y, l, _warn ? Look.BrickText : Look.Dim); y += 20; }
        if (IsFocused && _on) dc.StrokeRoundRect(r.Inflate(3), 10, Look.Turmeric);
    }

    void Choose() { if (IsEnabled) Chosen?.Invoke(this); }
    protected override void OnPointerReleased(PointerEventArgs e) { if (Bounds.Contains(e.X, e.Y)) Choose(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is ' ' || e.Key == Keys.Enter && !_on) { e.Handled = true; Choose(); }
    }
}
