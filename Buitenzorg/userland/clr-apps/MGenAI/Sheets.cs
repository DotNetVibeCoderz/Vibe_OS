// Galeri GenAI -- the drawn parts: a herbarium.
//
// Every result is a *specimen*: a cream sheet of paper on the greenhouse
// table, the generated thing mounted on it, and in the corner the label a
// botanist writes -- what it is, who grew it, where, how long it took, and
// a stamp saying whether it grew on this machine (green, free) or in a paid
// cloud (amber). All drawn with kernel draw ops (rounded rects, text, one
// blit per picture).

using Buitenzorg.AI;
using Buitenzorg.UI;

namespace MGenAI;

/// <summary>The palette and the two typefaces.</summary>
public static class Ink
{
    public const int Table = 0x0F1F1A;     // the greenhouse table (window background)
    public const int Bench = 0x17302A;     // panels, the rail
    public const int BenchLine = 0x24443B;
    public const int Paper = 0xE9E4D4;     // a specimen sheet
    public const int PaperEdge = 0xCFC8B2;
    public const int Text = 0x2B2A24;      // ink on paper
    public const int TextSoft = 0x6E6A5C;
    public const int Leaf = 0x7CC4A4;      // grown here
    public const int LeafInk = 0x2F7A58;
    public const int Amber = 0xE0A458;     // grown in a paid cloud
    public const int AmberInk = 0x9A5B12;
    public const int Mist = 0xC9D8CF;      // text on the dark table
    public const int MistSoft = 0x86A096;

    static int _sans = 0, _sansBold = 0, _mono = 0;
    public static int Sans => _sans != 0 ? _sans : _sans = Fonts.Find("Plus Jakarta Sans");
    public static int SansBold => _sansBold != 0 ? _sansBold : _sansBold = Fonts.Find("Plus Jakarta Sans", true);
    public static int Mono => _mono != 0 ? _mono : _mono = Fonts.Find("JetBrains Mono");

    /// <summary>Text in a face at a size; falls back to the UI styles off the device.</summary>
    public static void Write(DrawingContext dc, int x, int y, string s, int color, int face, int px)
    {
        if (face > 0) dc.TextIn(x, y, s, color, face, px);
        else dc.Text(x, y, s, color, px >= 20 ? 2 : face == SansBold ? 1 : 0);
    }

    public static int Width(string s, int face, int px) => face > 0 ? Fonts.MeasureIn(face, px, s) : Fonts.Measure(s, px >= 20 ? 2 : 0);

    /// <summary>Lines of at most <paramref name="width"/> pixels (word wrap; long words are cut).</summary>
    public static List<string> Wrap(string text, int width, int face, int px, int maxLines = 99)
    {
        var lines = new List<string>();
        foreach (var para in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in para.Split(' '))
            {
                if (word.Length == 0) continue;
                string next = line.Length == 0 ? word : line + " " + word;
                if (Width(next, face, px) <= width) { line = next; continue; }
                if (line.Length > 0) lines.Add(line);
                line = word;
                while (Width(line, face, px) > width && line.Length > 1)
                {
                    int n = line.Length - 1;
                    while (n > 1 && Width(line.Substring(0, n), face, px) > width) n--;
                    lines.Add(line.Substring(0, n));
                    line = line.Substring(n);
                }
            }
            lines.Add(line);
            if (lines.Count >= maxLines) break;
        }
        if (lines.Count > maxLines)
        {
            lines.RemoveRange(maxLines, lines.Count - maxLines);
        }
        if (lines.Count == maxLines && lines[maxLines - 1].Length > 3) lines[maxLines - 1] = lines[maxLines - 1].TrimEnd() + " ...";
        return lines;
    }

    /// <summary>A sheet of paper: soft shadow, the paper, a thin darker edge.</summary>
    public static void Sheet(DrawingContext dc, Rect r)
    {
        dc.Shadow(r, 4, new BoxShadow(0, 6, 14, 0x000000, 90));
        dc.FillRoundRect(r, 3, Paper);
        dc.StrokeRoundRect(r, 3, PaperEdge);
    }

    /// <summary>Two strips of paper tape holding a mounted thing at its top corners.</summary>
    public static void Tape(DrawingContext dc, Rect r)
    {
        dc.BlendRoundRect(new Rect(r.X - 8, r.Y - 6, 34, 12), 2, 0xF4EFDF, 200);
        dc.BlendRoundRect(new Rect(r.Right - 26, r.Y - 6, 34, 12), 2, 0xF4EFDF, 200);
    }

    /// <summary>The stamp: GRATIS (grown here) or BERBAYAR (a paid cloud).</summary>
    public static void Stamp(DrawingContext dc, int x, int y, bool local)
    {
        string s = local ? "LOKAL - GRATIS" : "AWAN - BERBAYAR";
        int c = local ? LeafInk : AmberInk;
        int w = Width(s, Mono, 10) + 14;
        dc.StrokeRoundRect(new Rect(x, y, w, 18), 3, c);
        dc.StrokeRoundRect(new Rect(x + 2, y + 2, w - 4, 14), 2, c);
        Write(dc, x + 7, y + 3, s, c, Mono, 10);
    }
}

/// <summary>One result of any kind.</summary>
public sealed class Specimen
{
    public int Number;
    public AiProvider Provider = AiProviders.LocalChat;
    public string Prompt = "";
    public string Text = "";          // a chat answer, a caption, an error
    public bool Failed;
    public bool Pending = true;
    public double Seconds;
    public string Detail = "";        // tokens, size, what the local generator chose
    // a picture: pixels already fitted to the sheet's mount
    public int[]? Pixels;
    public string SourceSize = "";
    public int PixW, PixH;
    public byte[]? Png;               // the original bytes (for the caption lab)
    // a sound
    public byte[]? Audio;
    public string AudioType = "";
    public int[] Peaks = new int[0];  // 0..100 per bar
    public double AudioSeconds;
    // a decision
    public DecisionResponse? Decision;
    public List<DecisionQuestion>? Questions;
    public string Kind = "";
}

/// <summary>Toggle chips, one per provider: leaf-green outline for local, amber for cloud.</summary>
public sealed class ChipRow : Control
{
    public readonly List<AiProvider> Providers = new List<AiProvider>();
    public readonly HashSet<string> On = new HashSet<string>();
    readonly List<Rect> _hits = new List<Rect>();
    public event Action? Changed;

    public void Set(IEnumerable<AiProvider> providers, int firstOn = 2)
    {
        Providers.Clear();
        Providers.AddRange(providers);
        On.Clear();
        foreach (var p in Providers.Where(p => p.HasKey).Take(firstOn)) On.Add(p.Name);
        InvalidateMeasure();
        InvalidateVisual();
    }

    public List<AiProvider> Selected => Providers.Where(p => On.Contains(p.Name)).ToList();

    public void Toggle(string name)
    {
        var p = Providers.FirstOrDefault(x => x.Name == name);
        if (p == null || !p.HasKey) return;
        if (!On.Remove(name)) On.Add(name);
        InvalidateVisual();
        Changed?.Invoke();
    }

    protected override Size MeasureOverride(Size a) => new Size(a.Width, Layout(a.Width, 0, 0, null));

    int Layout(int width, int ox, int oy, DrawingContext? dc)
    {
        int x = 0, y = 0;
        if (dc == null) _hits.Clear();
        foreach (var p in Providers)
        {
            string label = p.Label.Length > 0 ? p.Label : p.Name;
            int w = Ink.Width(label, Ink.Sans, 13) + 34;
            if (x > 0 && x + w > width) { x = 0; y += 36; }
            var r = new Rect(ox + x, oy + y, w, 28);
            if (dc == null) _hits.Add(new Rect(x, y, w, 28));
            else Draw(dc, r, p, label);
            x += w + 8;
        }
        return y + 30;
    }

    void Draw(DrawingContext dc, Rect r, AiProvider p, string label)
    {
        bool on = On.Contains(p.Name), usable = p.HasKey;
        int tint = p.IsLocal ? Ink.Leaf : Ink.Amber;
        if (on) dc.FillRoundRect(r, 14, tint);
        else dc.StrokeRoundRect(r, 14, usable ? tint : Ink.BenchLine);
        // the dot: a seed (filled = selected)
        var dot = new Rect(r.X + 10, r.Y + 10, 8, 8);
        dc.Ellipse(dot, on ? Ink.Table : usable ? tint : Ink.MistSoft, true);
        Ink.Write(dc, r.X + 24, r.Y + 6, label, on ? Ink.Table : usable ? Ink.Mist : Ink.MistSoft, Ink.Sans, 13);
    }

    public override void Render(DrawingContext dc)
    {
        Layout(Bounds.Width, Bounds.X, Bounds.Y, dc);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        for (int i = 0; i < _hits.Count && i < Providers.Count; i++)
        {
            var h = _hits[i];
            if (e.X >= Bounds.X + h.X && e.X < Bounds.X + h.Right && e.Y >= Bounds.Y + h.Y && e.Y < Bounds.Y + h.Bottom)
            {
                Toggle(Providers[i].Name);
                e.Handled = true;
                return;
            }
        }
    }
}

/// <summary>The left rail: the herbarium's drawers (sections) and the providers' status.</summary>
public sealed class Rail : Control
{
    public static readonly string[] Sections = { "Gambar", "Obrolan", "Suara", "Keputusan", "Baca gambar" };
    static readonly string[] Hints = { "teks jadi gambar", "satu tanya, banyak jawab", "suara, efek, musik", "ya/tidak, pilihan, skor", "gambar jadi kata" };
    public int Selected;
    public int[] Counts = new int[5];
    public List<AiProvider> Providers = new List<AiProvider>();
    public event Action<int>? SectionChanged;

    protected override Size MeasureOverride(Size a) => new Size(210, a.Height);

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        dc.FillRect(b, Ink.Bench);
        dc.FillRect(new Rect(b.Right - 1, b.Y, 1, b.Height), Ink.BenchLine);
        int x = b.X + 20, y = b.Y + 20;
        // the title: an eyebrow in mono, the name in the display face
        Ink.Write(dc, x, y, "HERBARIUM", Ink.Leaf, Ink.Mono, 11);
        Ink.Write(dc, x, y + 16, "Galeri GenAI", 0xEFEBDD, Ink.SansBold, 22);
        y += 64;
        for (int i = 0; i < Sections.Length; i++)
        {
            var r = new Rect(b.X + 10, y, b.Width - 20, 48);
            if (i == Selected)
            {
                dc.FillRoundRect(r, 8, 0x1F3D35);
                dc.FillRoundRect(new Rect(r.X, r.Y + 10, 3, 28), 2, Ink.Leaf);
            }
            Ink.Write(dc, r.X + 14, r.Y + 6, Sections[i], i == Selected ? 0xEFEBDD : Ink.Mist, i == Selected ? Ink.SansBold : Ink.Sans, 15);
            Ink.Write(dc, r.X + 14, r.Y + 26, Hints[i], Ink.MistSoft, Ink.Sans, 11);
            if (Counts[i] > 0)
            {
                string n = Counts[i].ToString();
                int w = Ink.Width(n, Ink.Mono, 11) + 12;
                dc.StrokeRoundRect(new Rect(r.Right - w - 8, r.Y + 14, w, 20), 10, Ink.BenchLine);
                Ink.Write(dc, r.Right - w - 2, r.Y + 17, n, Ink.Mist, Ink.Mono, 11);
            }
            y += 52;
        }
        // providers, bottom up
        int py = b.Bottom - 22 - Providers.Count * 19;
        Ink.Write(dc, x, py - 22, "PENYEDIA", Ink.MistSoft, Ink.Mono, 10);
        foreach (var p in Providers)
        {
            int c = p.IsLocal ? Ink.Leaf : p.HasKey ? Ink.Amber : 0x4A5E57;
            dc.Ellipse(new Rect(x, py + 5, 7, 7), c, true);
            string name = p.Label.Length > 0 ? p.Label : p.Name;
            if (Ink.Width(name, Ink.Sans, 11) > b.Width - 52) name = name.Substring(0, Math.Min(name.Length, 22)) + "...";
            Ink.Write(dc, x + 14, py, name, p.HasKey ? Ink.Mist : Ink.MistSoft, Ink.Sans, 11);
            py += 19;
        }
    }

    public void Select(int i)
    {
        if (i < 0 || i >= Sections.Length) return;
        Selected = i;
        InvalidateVisual();
        SectionChanged?.Invoke(i);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        int i = (e.Y - Bounds.Y - 84) / 52;
        if (e.Y - Bounds.Y >= 84 && i >= 0 && i < Sections.Length) { Select(i); e.Handled = true; }
    }
}

/// <summary>A grid of specimen sheets (any kind), newest first.</summary>
public sealed class SheetBoard : Control
{
    public readonly List<Specimen> Items = new List<Specimen>();
    public int Columns = 3;
    public int SheetHeight = 330;
    public string Empty = "";
    public Func<int>? Phase;                 // animation phase for pending sheets
    public event Action<Specimen>? Clicked;
    readonly List<(Rect, Specimen)> _hits = new List<(Rect, Specimen)>();

    public static int MountW(int sheetW) => sheetW - 28;

    protected override Size MeasureOverride(Size a)
    {
        int rows = Math.Max(1, (Items.Count + Columns - 1) / Columns);
        return new Size(a.Width, Items.Count == 0 ? 220 : rows * (SheetHeight + 22) + 8);
    }

    public int SheetWidth(int width) => (width - 8 - (Columns - 1) * 20) / Columns;

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        _hits.Clear();
        if (Items.Count == 0)
        {
            var r = new Rect(b.X + 4, b.Y + 8, b.Width - 8, 190);
            dc.StrokeRoundRect(r, 6, Ink.BenchLine);
            int y = r.Y + 70;
            foreach (var line in Ink.Wrap(Empty, r.Width - 80, Ink.Sans, 14, 3))
            {
                Ink.Write(dc, r.X + (r.Width - Ink.Width(line, Ink.Sans, 14)) / 2, y, line, Ink.MistSoft, Ink.Sans, 14);
                y += 22;
            }
            return;
        }
        int sw = SheetWidth(b.Width);
        for (int i = 0; i < Items.Count; i++)
        {
            int col = i % Columns, row = i / Columns;
            var r = new Rect(b.X + 4 + col * (sw + 20), b.Y + 8 + row * (SheetHeight + 22), sw, SheetHeight);
            _hits.Add((r, Items[i]));
            DrawSheet(dc, r, Items[i]);
        }
    }

    void DrawSheet(DrawingContext dc, Rect r, Specimen s)
    {
        Ink.Sheet(dc, r);
        int x = r.X + 14, w = r.Width - 28;
        // header: number + kind
        Ink.Write(dc, x, r.Y + 10, "No. " + s.Number.ToString("D4"), Ink.TextSoft, Ink.Mono, 11);
        string kind = s.Kind.ToUpperInvariant();
        Ink.Write(dc, r.Right - 14 - Ink.Width(kind, Ink.Mono, 11), r.Y + 10, kind, Ink.TextSoft, Ink.Mono, 11);
        var body = new Rect(x, r.Y + 32, w, r.Height - 32 - 92);
        if (s.Pending) DrawPending(dc, body, s);
        else if (s.Failed) DrawText(dc, body, "Tidak tumbuh: " + s.Text, Ink.AmberInk, 13);
        else if (s.Pixels != null) DrawPicture(dc, body, s);
        else if (s.Decision != null) DrawDecision(dc, body, s);
        else if (s.Audio != null) DrawSound(dc, body, s);
        else DrawText(dc, body, s.Text, Ink.Text, 14);
        DrawLabel(dc, new Rect(x, r.Bottom - 84, w, 72), s);
    }

    void DrawPending(DrawingContext dc, Rect body, Specimen s)
    {
        int ph = Phase?.Invoke() ?? 0;
        dc.StrokeRoundRect(body, 4, Ink.PaperEdge);
        // a seedling growing: three leaves appear in turn
        int cx = body.X + body.Width / 2, cy = body.Y + body.Height / 2 + 20;
        dc.FillRect(new Rect(cx - 1, cy - 40, 3, 40), Ink.LeafInk);
        int leaves = ph % 4;
        if (leaves > 0) dc.Ellipse(new Rect(cx - 22, cy - 30, 20, 10), Ink.LeafInk, true);
        if (leaves > 1) dc.Ellipse(new Rect(cx + 3, cy - 40, 20, 10), Ink.LeafInk, true);
        if (leaves > 2) dc.Ellipse(new Rect(cx - 8, cy - 52, 16, 12), Ink.Leaf, true);
        string t = "sedang tumbuh di " + s.Provider.Where;
        Ink.Write(dc, cx - Ink.Width(t, Ink.Sans, 12) / 2, cy + 12, t, Ink.TextSoft, Ink.Sans, 12);
    }

    void DrawText(DrawingContext dc, Rect body, string text, int color, int px)
    {
        int y = body.Y + 4;
        int max = Math.Max(1, (body.Height - 4) / (px + 7));
        foreach (var line in Ink.Wrap(text, body.Width, Ink.Sans, px, max))
        {
            Ink.Write(dc, body.X, y, line, color, Ink.Sans, px);
            y += px + 7;
        }
    }

    void DrawPicture(DrawingContext dc, Rect body, Specimen s)
    {
        int x = body.X + (body.Width - s.PixW) / 2, y = body.Y + (body.Height - s.PixH) / 2;
        var frame = new Rect(x - 1, y - 1, s.PixW + 2, s.PixH + 2);
        dc.FillRect(frame, Ink.Text);
        dc.Blit(x, y, s.PixW, s.PixH, s.Pixels!);
        Ink.Tape(dc, frame);
    }

    void DrawSound(DrawingContext dc, Rect body, Specimen s)
    {
        // the waveform as a pressed stem: ink bars around a centre line
        // the prompt takes the top two lines, the play row the bottom 36 px
        int top = body.Y + 40, bottom = body.Bottom - 38;
        int n = s.Peaks.Length, mid = (top + bottom) / 2;
        dc.FillRect(new Rect(body.X, mid, body.Width, 1), Ink.PaperEdge);
        if (n > 0)
        {
            int bw = Math.Max(2, body.Width / n - 1);
            int half = Math.Max(4, (bottom - top) / 2);
            for (int i = 0; i < n; i++)
            {
                int h = Math.Max(1, s.Peaks[i] * half / 100);
                dc.FillRect(new Rect(body.X + i * (bw + 1), mid - h, bw, 2 * h), s.Provider.IsLocal ? Ink.LeafInk : Ink.Text);
            }
        }
        // play button
        var btn = new Rect(body.X, body.Bottom - 30, 30, 30);
        dc.Ellipse(btn, Ink.Text, true);
        dc.Line(btn.X + 12, btn.Y + 9, btn.X + 12, btn.Y + 21, Ink.Paper);
        dc.Line(btn.X + 12, btn.Y + 9, btn.X + 21, btn.Y + 15, Ink.Paper);
        dc.Line(btn.X + 12, btn.Y + 21, btn.X + 21, btn.Y + 15, Ink.Paper);
        string len = s.AudioSeconds > 0 ? s.AudioSeconds.ToString("0.0") + " dtk" : "";
        Ink.Write(dc, btn.Right + 10, btn.Y + 7, (s.Kind == "suara" ? "dengar" : "putar") + "  " + len, Ink.Text, Ink.Sans, 13);
        var lines = Ink.Wrap("\u201C" + s.Prompt + "\u201D", body.Width, Ink.Sans, 12, 2);
        int ty = body.Y;
        foreach (var l in lines) { Ink.Write(dc, body.X, ty, l, Ink.TextSoft, Ink.Sans, 12); ty += 17; }
    }

    void DrawDecision(DrawingContext dc, Rect body, Specimen s)
    {
        int y = body.Y;
        foreach (var l in Ink.Wrap("\u201C" + s.Prompt + "\u201D", body.Width, Ink.Sans, 13, 3)) { Ink.Write(dc, body.X, y, l, Ink.Text, Ink.Sans, 13); y += 19; }
        y += 8;
        foreach (var q in s.Questions ?? new List<DecisionQuestion>())
        {
            var a = s.Decision![q.Name];
            if (a == null) continue;
            if (y > body.Bottom - 30) break;
            Ink.Write(dc, body.X, y, q.Instructions, Ink.TextSoft, Ink.Sans, 11);
            y += 17;
            if (q.Kind == DecisionKind.YesNo) { Ruler(dc, body.X, y, body.Width, a.Value, a.Value >= 0.5 ? "ya" : "tidak", a.Value >= 0.5); y += 26; }
            else if (q.Kind == DecisionKind.Score)
            {
                int levels = Math.Max(1, q.Criteria.Count - 1);
                string lvl = q.Criteria.Count > 0 ? q.Criteria[Math.Clamp((int)Math.Round(a.Value), 0, q.Criteria.Count - 1)].Key : "";
                Ruler(dc, body.X, y, body.Width, a.Value / levels, lvl, true);
                y += 26;
            }
            else
            {
                foreach (var p in a.Probabilities.OrderByDescending(p => p.Value).Take(3))
                {
                    Ruler(dc, body.X, y, body.Width, p.Value, p.Key, p.Key == a.Choice);
                    y += 22;
                }
                y += 4;
            }
        }
    }

    /// <summary>A ruler with ticks and an ink bar up to <paramref name="v"/> (0..1).</summary>
    static void Ruler(DrawingContext dc, int x, int y, int w, double v, string label, bool strong)
    {
        int lw = 92, bx = x + lw, bw = w - lw - 46;
        Ink.Write(dc, x, y + 1, label.Length > 14 ? label.Substring(0, 14) : label, strong ? Ink.Text : Ink.TextSoft, strong ? Ink.SansBold : Ink.Sans, 12);
        dc.FillRect(new Rect(bx, y + 14, bw, 1), Ink.PaperEdge);
        for (int t = 0; t <= 10; t++) dc.FillRect(new Rect(bx + t * bw / 10, y + (t % 5 == 0 ? 8 : 11), 1, t % 5 == 0 ? 7 : 4), Ink.PaperEdge);
        int fill = (int)(Math.Clamp(v, 0, 1) * bw);
        if (fill > 0) dc.FillRect(new Rect(bx, y + 4, fill, 8), strong ? Ink.LeafInk : 0xA9B8A6);
        string pct = (int)Math.Round(Math.Clamp(v, 0, 1) * 100) + "%";
        Ink.Write(dc, bx + bw + 8, y + 1, pct, Ink.Text, Ink.Mono, 11);
    }

    /// <summary>The botanist's label: the provider, the model, where, time, and the stamp.</summary>
    void DrawLabel(DrawingContext dc, Rect r, Specimen s)
    {
        dc.FillRect(new Rect(r.X, r.Y, r.Width, 1), Ink.PaperEdge);
        string name = s.Provider.Label.Length > 0 ? s.Provider.Label : s.Provider.Name;
        Ink.Write(dc, r.X, r.Y + 8, name, Ink.Text, Ink.SansBold, 13);
        string where = s.Provider.Where + (s.Pending ? "" : "  " + s.Seconds.ToString("0.0") + " dtk");
        while (where.Length > 4 && Ink.Width(where, Ink.Mono, 10) > r.Width) where = where.Substring(0, where.Length - 4) + "..";
        Ink.Write(dc, r.X, r.Y + 28, where, Ink.TextSoft, Ink.Mono, 10);
        if (s.Detail.Length > 0)
        {
            string d = s.Detail;
            while (d.Length > 4 && Ink.Width(d, Ink.Mono, 10) > r.Width) d = d.Substring(0, d.Length - 4) + "..";
            Ink.Write(dc, r.X, r.Y + 43, d, Ink.TextSoft, Ink.Mono, 10);
        }
        Ink.Stamp(dc, r.Right - Ink.Width(s.Provider.IsLocal ? "LOKAL - GRATIS" : "AWAN - BERBAYAR", Ink.Mono, 10) - 14, r.Bottom - 18, s.Provider.IsLocal);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        foreach (var (r, s) in _hits)
            if (e.X >= r.X && e.X < r.Right && e.Y >= r.Y && e.Y < r.Bottom) { Clicked?.Invoke(s); e.Handled = true; return; }
    }
}
