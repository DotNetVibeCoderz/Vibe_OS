// Buitenzorg.UI -- long lists: a stack that has controls only for the rows on
// screen. ItemsControl, ListBox and DataGrid switch to it by themselves from
// VirtualizeFrom rows on; a list of 100,000 rows then costs a few dozen.
//
// Rows may differ in height. A row that was never shown counts with the height
// of the first one measured; when its real height turns out different while it
// lies above the view, the scroll offset moves along, so what is on screen
// stays where it is.

namespace Buitenzorg.UI;

public sealed class VirtualizingStackPanel : StackPanel
{
    Func<int, Control>? _make;
    int _count;
    int[] _height = new int[0];   // -1 = never measured
    int[] _tree = new int[1];     // Fenwick sums over the rows' heights + spacing
    int _guess = -1;
    int _first;                   // the row VisualChildren[0] shows
    int _width = -1, _epoch = -1;
    bool _busy;

    /// <summary>Rows kept ready above and below the view.</summary>
    const int Ahead = 2;

    public bool IsVirtual => _make != null;
    public int RowCount => _count;
    /// <summary>The rows that have a control now.</summary>
    public int RealizedCount => IsVirtual ? VisualChildren.Count : 0;

    /// <summary>Show <paramref name="count"/> rows; <paramref name="make"/> builds one when it comes into view.</summary>
    internal void Virtualize(int count, Func<int, Control> make)
    {
        Drop(0, VisualChildren.Count);
        _make = make;
        _count = count;
        _first = 0;
        Forget();
        InvalidateMeasure();
    }

    /// <summary>Back to an ordinary stack (with no children).</summary>
    internal void Devirtualize()
    {
        if (!IsVirtual) return;
        Drop(0, VisualChildren.Count);
        _make = null;
        _count = 0;
        InvalidateMeasure();
    }

    /// <summary>Row <paramref name="i"/>'s control, or null while it is out of view.</summary>
    internal Control? Row(int i) => i >= _first && i < _first + VisualChildren.Count ? VisualChildren[i - _first] : null;

    /// <summary>A row was added at the end.</summary>
    internal void Append()
    {
        int n = _count++;
        if (_height.Length < _count)
        {
            Array.Resize(ref _height, Math.Max(_count, _height.Length * 2));
            Array.Resize(ref _tree, _height.Length + 1);
        }
        _height[n] = -1;
        if (_guess >= 0) Extend(n);
        InvalidateMeasure();
    }

    /// <summary>A row was inserted (or removed): the rows after it moved.</summary>
    internal void Shift(int index, bool inserted)
    {
        Drop(0, VisualChildren.Count);
        var h = new int[_count + (inserted ? 1 : -1)];
        Array.Copy(_height, h, index);
        if (inserted) { h[index] = -1; Array.Copy(_height, index, h, index + 1, _count - index); }
        else Array.Copy(_height, index + 1, h, index, _count - index - 1);
        _height = h;
        _count = h.Length;
        Sum();
        InvalidateMeasure();
    }

    /// <summary>Row <paramref name="i"/> shows something else now.</summary>
    internal void Renew(int i)
    {
        if (Row(i) == null) return;
        Drop(0, VisualChildren.Count);
        InvalidateMeasure();
    }

    /// <summary>Where a row is in the stack: its top and height (guessed when never shown).</summary>
    internal (int Top, int Height) Extent(int i) => (Before(i), HeightOf(i) - Spacing);

    // ---- heights

    void Forget()
    {
        _height = new int[_count];
        Array.Fill(_height, -1);
        _guess = -1;
        _tree = new int[_count + 1];
    }

    int HeightOf(int i) => (_height[i] >= 0 ? _height[i] : Math.Max(0, _guess)) + Spacing;

    void Sum()
    {
        int n = _count;
        _tree = new int[_height.Length + 1];
        for (int i = 1; i <= n; i++)
        {
            _tree[i] += HeightOf(i - 1);
            int up = i + (i & -i);
            if (up <= n) _tree[up] += _tree[i];
        }
    }

    // the sum of a new last row: its own height and the blocks it closes
    void Extend(int n)
    {
        int i = n + 1, sum = HeightOf(n);
        for (int step = 1; step < (i & -i); step <<= 1) sum += _tree[i - step];
        _tree[i] = sum;
    }

    void Set(int i, int h)
    {
        int d = h + Spacing - HeightOf(i);
        _height[i] = h;
        if (d == 0) return;
        for (int k = i + 1; k <= _count; k += k & -k) _tree[k] += d;
    }

    /// <summary>The height of the first <paramref name="i"/> rows.</summary>
    int Before(int i)
    {
        int s = 0;
        for (; i > 0; i -= i & -i) s += _tree[i];
        return s;
    }

    /// <summary>The row that covers <paramref name="y"/>.</summary>
    int At(int y)
    {
        int pos = 0, bit = 1;
        while (bit * 2 <= _count) bit *= 2;
        for (; bit > 0; bit >>= 1)
            if (pos + bit <= _count && _tree[pos + bit] <= y) { pos += bit; y -= _tree[pos]; }
        return Math.Min(pos, _count - 1);
    }

    int Total => _count == 0 ? 0 : Before(_count) - Spacing;

    // ---- rows

    void Drop(int from, int n)
    {
        if (n <= 0) return;
        for (int i = from; i < from + n; i++) RemoveQuietly(VisualChildren[i]);
        VisualChildren.RemoveRange(from, n);
        InheritEpoch++;
        if (from == 0) _first += n;
        if (VisualChildren.Count == 0) _first = 0;
    }

    /// <summary>Build row <paramref name="i"/> next to the ones there are, and measure it.</summary>
    void Make(int i)
    {
        var c = _make!(i);
        bool front = VisualChildren.Count > 0 && i < _first;
        if (front || VisualChildren.Count == 0) _first = i;
        AddQuietly(c, front ? 0 : VisualChildren.Count);
        MeasureRow(i, c);
    }

    void MeasureRow(int i, Control c)
    {
        c.Measure(new Size(_width, Size.Infinite));
        int h = c.DesiredSize.Height;
        if (_guess < 0) { _guess = h; _height[i] = h; Sum(); }
        else Set(i, h);
    }

    protected override Size MeasureOverride(Size a)
    {
        if (!IsVirtual) return base.MeasureOverride(a);
        var pad = Padding;
        int w = Math.Max(0, a.Width - pad.Horizontal);
        if (w != _width || _epoch != FontEpoch)
        {
            // other text widths wrap differently: every known height is stale
            _width = w;
            _epoch = FontEpoch;
            Array.Fill(_height, -1);
            _guess = -1;
        }
        Quietly(() =>
        {
            // before the first arrangement: enough rows for a width and a height to go by
            if (VisualChildren.Count == 0)
                for (int i = 0; i < _count && i < 12; i++) Make(i);
            else
                for (int i = 0; i < VisualChildren.Count; i++) MeasureRow(_first + i, VisualChildren[i]);
        });
        int wide = 0;
        foreach (var c in VisualChildren) wide = Math.Max(wide, c.DesiredSize.Width);
        return new Size(wide + pad.Horizontal, Total + pad.Vertical);
    }

    protected override void ArrangeOverride(Rect b)
    {
        if (IsVirtual) Place(b); else base.ArrangeOverride(b);
    }

    internal override void Translate(int dx, int dy)
    {
        base.Translate(dx, dy);
        if (IsVirtual) Place(Bounds);
    }

    /// <summary>The part of the window this stack can be seen through.</summary>
    Rect View()
    {
        var w = Window;
        var r = w != null ? new Rect(0, 0, w.ClientWidth, w.ClientHeight) : new Rect(Bounds.X, Bounds.Y, Bounds.Width, 600);
        for (var p = Parent; p != null; p = p.Parent)
            if (p is ScrollViewer sv) r = r.Intersect(sv.Bounds);
        return r;
    }

    /// <summary>Make the rows in view, drop the ones far from it, and put them in their places.</summary>
    void Place(Rect bounds)
    {
        if (_busy || _count == 0) return;
        _busy = true;
        try { PlaceRows(bounds); } finally { _busy = false; }
    }

    void PlaceRows(Rect bounds)
    {
        int total = Total, moved = 0;
        var r = bounds.Deflate(Padding);
        var view = View();
        int y0 = view.Y - r.Y, y1 = view.Bottom - r.Y;
        Quietly(() =>
        {
            if (view.Height <= 0 || y1 <= 0 || y0 >= total) return; // not on screen: keep what there is
            int top = At(Math.Max(0, y0));
            int from = Math.Max(0, top - Ahead);
            int have = VisualChildren.Count;
            // far away from the rows there are (a jump): start over
            if (have > 0 && (from >= _first + have || At(Math.Min(total - 1, y1)) + Ahead < _first)) Drop(0, have);
            if (VisualChildren.Count == 0) Make(top);
            // upwards: a row that is not as high as guessed must not move the ones in view
            while (_first > from)
            {
                int was = HeightOf(_first - 1);
                Make(_first - 1);
                moved += HeightOf(_first) - was;
            }
            int extra = 0;
            while (_first + VisualChildren.Count < _count)
            {
                int next = _first + VisualChildren.Count;
                if (Before(next) - moved >= y1 && ++extra > Ahead) break;
                Make(next);
            }
            // rows more than a view away go
            int far = Math.Max(view.Height, 1);
            int n = 0;
            while (n < VisualChildren.Count - 1 && _first + n < from && Before(_first + n + 1) - moved < y0 - far) n++;
            Drop(0, n);
            n = 0;
            while (n < VisualChildren.Count - 1 && Before(_first + VisualChildren.Count - 1 - n) - moved > y1 + far) n++;
            Drop(VisualChildren.Count - n, n);
        });
        if (moved != 0) Scroller()?.Follow(moved);
        for (int i = 0; i < VisualChildren.Count; i++)
        {
            int k = _first + i;
            VisualChildren[i].Arrange(new Rect(r.X, r.Y - moved + Before(k), r.Width, HeightOf(k) - Spacing));
        }
        if (Total != total) InvalidateMeasure(); // the scroll bar, and whatever is below
    }

    ScrollViewer? Scroller()
    {
        for (var p = Parent; p != null; p = p.Parent) if (p is ScrollViewer sv) return sv;
        return null;
    }
}
