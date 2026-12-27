// A disk, drawn as one long bed: every partition as wide as it is large (but
// never too narrow to hit), what is new in turmeric and green, free ground dotted.

using Buitenzorg.App;
using Buitenzorg.UI;

namespace MTanam;

public sealed class DiskBar : Control
{
    readonly Func<DiskPlan?> _plan;
    /// <summary>Partitions can be chosen.</summary>
    public bool CanChoose;
    public long Selected = -1;
    long _over = -1;
    public event Action<PlanPart>? Chosen;

    const int Bed = 46;

    public DiskBar(Func<DiskPlan?> plan) { _plan = plan; Focusable = true; }

    public static int ColorOf(PlanPart p)
    {
        if (p.IsTarget) return Look.Leaf;
        if (p.IsFree) return Look.Shade;
        if (p.IsNew) return 0xB98A2E;
        if (p.P.Os.StartsWith("Windows")) return Look.Sea;
        if (p.P.Os == "macOS") return 0x7D8894;
        if (p.P.Os.Length > 0 && p.P.Os != "Boot Windows") return 0xA05A7C;
        return p.P.Use is "data" or "linux" or "apple" ? 0x5C7F86 : 0x51625B;
    }

    /// <summary>Where each part is drawn.</summary>
    public List<(PlanPart Part, Rect Where)> Layout()
    {
        var all = new List<(PlanPart, Rect)>();
        if (_plan() is not { } plan || plan.Parts.Count == 0) return all;
        int n = plan.Parts.Count, w = Bounds.Width - (n - 1) * 3, least = Math.Min(24, w / Math.Max(1, n));
        double total = 0;
        foreach (var p in plan.Parts) total += p.P.Sectors;
        // give the small ones their least width, the rest by size
        var wide = new double[n];
        double left = w, share = total;
        for (int i = 0; i < n; i++) if (plan.Parts[i].P.Sectors / total * w < least) { wide[i] = least; left -= least; share -= plan.Parts[i].P.Sectors; }
        double x = Bounds.X;
        for (int i = 0; i < n; i++)
        {
            if (wide[i] == 0) wide[i] = Math.Max(least, share <= 0 ? least : plan.Parts[i].P.Sectors / share * left);
            int from = (int)Math.Round(x), to = i == n - 1 ? Bounds.Right : (int)Math.Round(x + wide[i]);
            all.Add((plan.Parts[i], new Rect(from, Bounds.Y, Math.Max(4, to - from), Bed)));
            x += wide[i] + 3;
        }
        return all;
    }

    protected override Size MeasureOverride(Size available) => new(available.Width, Bed + 42);

    public override void Render(DrawingContext dc)
    {
        int legend = Bounds.X;
        foreach (var (p, r) in Layout())
        {
            bool chosen = CanChoose && p.P.Start == Selected;
            if (p.IsFree)
            {
                dc.BlendRoundRect(r, 6, Look.Night, 150);
                dc.StrokeRoundRect(r, 6, Theme.Stroke);
                for (int x = r.X + 9; x < r.Right - 6; x += 10) dc.FillRect(new Rect(x, r.Y + Bed / 2, 2, 2), Look.Faint);
            }
            else dc.FillRoundRect(r, 6, ColorOf(p));
            if (p.Format && !p.IsNew) dc.StrokeRoundRect(r, 6, Look.Brick, 2);
            if (chosen) dc.StrokeRoundRect(r.Inflate(2), 8, Look.Turmeric, 2);
            else if (CanChoose && _over == p.P.Start) dc.StrokeRoundRect(r, 6, Look.Cream);
            string name = p.IsTarget ? "Buitenzorg" : DiskPlan.Name(p.P), size = Disks.SizeText(p.P.Bytes, Words.English ? '.' : ',');
            if (Fonts.Measure(name, 1) + 18 <= r.Width && !p.IsFree)
            {
                dc.Text(r.X + 9, r.Y + 6, name, p.IsTarget ? Look.Night : Look.Cream, 1);
                if (Fonts.Measure(size, 0) + 18 <= r.Width) dc.Text(r.X + 9, r.Y + 24, size, p.IsTarget ? Look.Night : 0xE3DFCB);
            }
        }
        // the names below, for those that had no room and for free ground
        foreach (var (p, r) in Layout())
        {
            string label = (p.IsTarget ? "Buitenzorg" : DiskPlan.Name(p.P)) + " " + Disks.SizeText(p.P.Bytes, Words.English ? '.' : ',');
            int w = Fonts.Measure(label, 0) + 18;
            if (legend + w > Bounds.Right) break;
            dc.FillRoundRect(new Rect(legend, Bounds.Y + Bed + 17, 9, 9), 3, p.IsFree ? Look.Faint : ColorOf(p));
            dc.Text(legend + 14, Bounds.Y + Bed + 13, label, Look.Dim);
            legend += w + 14;
        }
    }

    PlanPart? At(int x, int y)
    {
        foreach (var (p, r) in Layout()) if (r.Contains(x, y)) return p;
        return null;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        long over = CanChoose ? At(e.X, e.Y)?.P.Start ?? -1 : -1;
        if (over != _over) { _over = over; Cursor = over < 0 ? PointerCursor.Arrow : PointerCursor.Hand; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (CanChoose && At(e.X, e.Y) is { } p) Choose(p);
    }

    public void Choose(PlanPart p) { Selected = p.P.Start; InvalidateVisual(); Chosen?.Invoke(p); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!CanChoose || e.Key != Keys.Left && e.Key != Keys.Right || _plan() is not { } plan || plan.Parts.Count == 0) return;
        int i = plan.Parts.FindIndex(p => p.P.Start == Selected);
        i = Math.Clamp(i + (e.Key == Keys.Left ? -1 : 1), 0, plan.Parts.Count - 1);
        e.Handled = true;
        Choose(plan.Parts[i]);
    }
}
