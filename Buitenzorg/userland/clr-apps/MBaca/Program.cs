// Baca -- Multi-format document & e-book reader: PDF (native parser with
// FlateDecode), EPUB (.EPU/.EPUB), Comics (.CBZ), Markdown (.MD), HTML, and
// plain text (.TXT). Features Paginated & Continuous Scroll view modes, 3 paper
// themes (Sepia / Terang / Malam), text scale, distraction-free sidebar toggle,
// in-book search, and saved reading bookmarks (/disk/BACA.CFG).

using Buitenzorg.UI;
using MWeb;
using Files = Buitenzorg.App.Files;

namespace MBaca;

public enum PaperTheme { Sepia, Light, Night }
public enum ReadMode { Paginated, Continuous }

public sealed class Book
{
    public string Title = "";
    public string Author = "";
    public string Format = "";
    public readonly List<string> ChapterTitles = new();
    public readonly List<string> ChapterHtml = new();
    public string Error = "";
    public byte[]? Zip;
    public readonly List<string> ComicPages = new();
    public bool IsComic => ComicPages.Count > 0;

    static class Native
    {
        [System.Runtime.InteropServices.DllImport("buitenzorg")] internal static extern string ZipList(byte[] zip);
        [System.Runtime.InteropServices.DllImport("buitenzorg")] internal static extern string ZipText(byte[] zip, string name);
        [System.Runtime.InteropServices.DllImport("buitenzorg")] internal static extern int ZipEntrySize(byte[] zip, string name);
        [System.Runtime.InteropServices.DllImport("buitenzorg")] internal static extern int ZipEntryInto(byte[] zip, string name, byte[] buffer);
    }

    public static byte[]? Entry(byte[] zip, string name)
    {
        if (!_managedZip)
        {
            try
            {
                int n = Native.ZipEntrySize(zip, name);
                if (n < 0) return null;
                var buf = new byte[n];
                return Native.ZipEntryInto(zip, name, buf) == n ? buf : null;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _managedZip = true; }
        }
        return StoredZip.Bytes(zip, name);
    }

    static Book Comic(byte[] zip, string name)
    {
        var book = new Book { Title = BaseName(name), Format = "CBZ", Zip = zip };
        var pics = new List<string>();
        foreach (var n in List(zip))
            if (!n.EndsWith("/") && Buitenzorg.Media.Picture.IsPictureName(n)) pics.Add(n);
        pics.Sort((a, b) => Ordinal(NaturalKey(a), NaturalKey(b)));
        foreach (var n in pics)
        {
            book.ComicPages.Add(n);
            book.ChapterTitles.Add("Halaman " + book.ComicPages.Count + "  " + BaseName("/" + n));
            book.ChapterHtml.Add("");
        }
        if (pics.Count == 0) book.Error = "CBZ tanpa gambar";
        return book;
    }

    static int Ordinal(string a, string b)
    {
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++) if (a[i] != b[i]) return a[i] - b[i];
        return a.Length - b.Length;
    }

    static string NaturalKey(string n)
    {
        var sb = new System.Text.StringBuilder();
        int i = 0;
        string u = n.ToUpperInvariant();
        while (i < u.Length)
        {
            if (char.IsDigit(u[i]))
            {
                int j = i;
                while (j < u.Length && char.IsDigit(u[j])) j++;
                for (int z = j - i; z < 8; z++) sb.Append('0');
                sb.Append(u.Substring(i, j - i));
                i = j;
            }
            else sb.Append(u[i++]);
        }
        return sb.ToString();
    }

    static bool _managedZip;

    static List<string> List(byte[] zip)
    {
        var names = new List<string>();
        if (!_managedZip)
        {
            try { foreach (var n in Native.ZipList(zip).Split('\n')) if (n.Length > 0) names.Add(n); return names; }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _managedZip = true; }
        }
        return StoredZip.Names(zip);
    }

    static string Text(byte[] zip, string name)
    {
        if (!_managedZip)
        {
            try { return Native.ZipText(zip, name); }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _managedZip = true; }
        }
        return StoredZip.Text(zip, name);
    }

    public static Book Load(string path)
    {
        var b = Files.ReadAllBytes(path);
        if (b == null) return new Book { Error = "berkas tidak terbaca" };
        return FromBytes(b, path);
    }

    public static Book FromBytes(byte[] data, string name)
    {
        if (PdfReader.IsPdf(data)) return Pdf(data, name);
        if (data.Length > 4 && data[0] == 'P' && data[1] == 'K')
            return name.ToUpperInvariant().EndsWith(".CBZ") ? Comic(data, name) : Epub(data, name);
        string u = name.ToUpperInvariant();
        string text = System.Text.Encoding.UTF8.GetString(data);
        if (u.EndsWith(".MD")) return Markdown(text, name);
        if (u.EndsWith(".HTM") || u.EndsWith(".HTML"))
        {
            var b = new Book { Title = BaseName(name), Format = "HTML" };
            string t = Html.Decode(Element(text, "title"));
            if (t.Length > 0) b.Title = t;
            b.ChapterTitles.Add(b.Title);
            b.ChapterHtml.Add(text);
            return b;
        }
        return Plain(text, name);
    }

    public static Book Pdf(byte[] data, string name)
    {
        var parsed = PdfReader.Parse(data);
        var book = new Book
        {
            Title = parsed.Title.Length > 0 ? parsed.Title : BaseName(name),
            Author = parsed.Author,
            Format = "PDF",
            Error = parsed.Error,
        };
        for (int i = 0; i < parsed.Pages.Count; i++)
        {
            book.ChapterTitles.Add("Halaman " + (i + 1));
            var sb = new System.Text.StringBuilder();
            sb.Append("<h2>Halaman ").Append(i + 1).Append("</h2>");
            foreach (var para in parsed.Pages[i].Split('\n'))
            {
                string tr = para.Trim();
                if (tr.Length > 0) sb.Append("<p>").Append(Escape(tr)).Append("</p>");
            }
            book.ChapterHtml.Add(sb.ToString());
        }
        return book;
    }

    public static Book Markdown(string md, string name)
    {
        var book = new Book { Title = BaseName(name), Format = "Markdown" };
        var sb = new System.Text.StringBuilder();
        bool inCode = false;
        foreach (var raw in md.Replace("\r", "").Split('\n'))
        {
            string t = raw.Trim();
            if (t.StartsWith("```")) { inCode = !inCode; sb.Append(inCode ? "<pre>" : "</pre>"); continue; }
            if (inCode) { sb.Append(Escape(raw)).Append('\n'); continue; }
            if (t.Length == 0) continue;
            if (t == "---" || t == "***") sb.Append("<hr/>");
            else if (t.StartsWith("### ")) sb.Append("<h3>").Append(Escape(t.Substring(4))).Append("</h3>");
            else if (t.StartsWith("## ")) sb.Append("<h2>").Append(Escape(t.Substring(3))).Append("</h2>");
            else if (t.StartsWith("# "))
            {
                string h = t.Substring(2).Trim();
                if (book.Title == BaseName(name)) book.Title = h;
                sb.Append("<h1>").Append(Escape(h)).Append("</h1>");
            }
            else if (t.StartsWith("- ") || t.StartsWith("* ")) sb.Append("<p>• ").Append(Escape(t.Substring(2))).Append("</p>");
            else if (t.StartsWith("> ")) sb.Append("<blockquote>").Append(Escape(t.Substring(2))).Append("</blockquote>");
            else sb.Append("<p>").Append(Escape(t)).Append("</p>");
        }
        book.ChapterTitles.Add(book.Title);
        book.ChapterHtml.Add(sb.ToString());
        return book;
    }

    public static Book Plain(string text, string name)
    {
        var book = new Book { Title = BaseName(name), Format = "TXT" };
        var sb = new System.Text.StringBuilder();
        var cur = new System.Text.StringBuilder();
        foreach (var line in text.Replace("\r", "").Split('\n'))
        {
            if (line.Trim().Length == 0)
            {
                if (cur.Length > 0) { sb.Append("<p>").Append(Escape(cur.ToString())).Append("</p>"); cur.Clear(); }
                continue;
            }
            if (cur.Length > 0) cur.Append(' ');
            cur.Append(line.Trim());
        }
        if (cur.Length > 0) sb.Append("<p>").Append(Escape(cur.ToString())).Append("</p>");
        book.ChapterTitles.Add(book.Title);
        book.ChapterHtml.Add(sb.ToString());
        return book;
    }

    static Book Epub(byte[] zip, string name)
    {
        var book = new Book { Title = BaseName(name), Format = "EPUB" };
        var names = List(zip);
        string container = Text(zip, "META-INF/container.xml");
        string opfPath = Attr(container, "rootfile", "full-path");
        if (opfPath.Length == 0) { book.Error = "bukan EPUB (META-INF/container.xml tidak ada)"; return book; }
        string opf = Text(zip, opfPath);
        string dir = opfPath.IndexOf('/') >= 0 ? opfPath.Substring(0, opfPath.LastIndexOf('/') + 1) : "";
        string t = Element(opf, "dc:title");
        if (t.Length > 0) book.Title = Html.Decode(t);
        book.Author = Html.Decode(Element(opf, "dc:creator"));
        var hrefs = new Dictionary<string, string>();
        int p = 0;
        while ((p = opf.IndexOf("<item ", p)) >= 0)
        {
            int end = opf.IndexOf('>', p);
            string tag = opf.Substring(p, end - p);
            hrefs[AttrIn(tag, "id")] = AttrIn(tag, "href");
            p = end;
        }
        p = 0;
        while ((p = opf.IndexOf("<itemref", p)) >= 0)
        {
            int end = opf.IndexOf('>', p);
            string id = AttrIn(opf.Substring(p, end - p), "idref");
            p = end;
            if (!hrefs.TryGetValue(id, out var href)) continue;
            string html = Text(zip, dir + href);
            if (html.Length == 0) continue;
            string title = Html.Decode(Element(html, "title"));
            book.ChapterTitles.Add(title.Length > 0 ? title : "Bab " + (book.ChapterHtml.Count + 1));
            book.ChapterHtml.Add(html);
        }
        if (book.ChapterHtml.Count == 0) book.Error = "EPUB tanpa bab yang terbaca (" + names.Count + " berkas di arsip)";
        return book;
    }

    static string Element(string xml, string tag)
    {
        int a = xml.IndexOf("<" + tag);
        if (a < 0) return "";
        a = xml.IndexOf('>', a) + 1;
        int b = xml.IndexOf("</" + tag, a);
        return b > a ? xml.Substring(a, b - a).Trim() : "";
    }

    static string Attr(string xml, string tag, string attr)
    {
        int a = xml.IndexOf("<" + tag + " ");
        if (a < 0) return "";
        int b = xml.IndexOf('>', a);
        return AttrIn(xml.Substring(a, b - a), attr);
    }

    static string AttrIn(string tag, string attr)
    {
        int a = tag.IndexOf(" " + attr + "=\"");
        if (a < 0) return "";
        a += attr.Length + 3;
        int b = tag.IndexOf('"', a);
        return b > a ? tag.Substring(a, b - a) : "";
    }

    public static string BaseName(string path)
    {
        int s = path.LastIndexOf('/'), d = path.LastIndexOf('.');
        return d > s ? path.Substring(s + 1, d - s - 1) : path.Substring(s + 1);
    }

    public static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}

static class StoredZip
{
    static int U16(byte[] d, int o) => d[o] | d[o + 1] << 8;
    static int U32(byte[] d, int o) => d[o] | d[o + 1] << 8 | d[o + 2] << 16 | d[o + 3] << 24;

    static IEnumerable<(string Name, int Method, int Start, int Size)> Walk(byte[] d)
    {
        int p = 0;
        while (p + 30 <= d.Length && d[p] == 'P' && d[p + 1] == 'K' && d[p + 2] == 3 && d[p + 3] == 4)
        {
            int method = U16(d, p + 8), size = U32(d, p + 18), nlen = U16(d, p + 26), xlen = U16(d, p + 28);
            string name = System.Text.Encoding.UTF8.GetString(d, p + 30, nlen);
            int start = p + 30 + nlen + xlen;
            yield return (name, method, start, size);
            p = start + size;
        }
    }

    public static List<string> Names(byte[] d) { var l = new List<string>(); foreach (var e in Walk(d)) l.Add(e.Name); return l; }
    public static string Text(byte[] d, string name)
    {
        foreach (var e in Walk(d))
            if (e.Name == name && e.Method == 0) return System.Text.Encoding.UTF8.GetString(d, e.Start, e.Size);
        return "";
    }
    public static byte[]? Bytes(byte[] d, string name)
    {
        foreach (var e in Walk(d))
            if (e.Name == name && e.Method == 0) { var b = new byte[e.Size]; Array.Copy(d, e.Start, b, 0, e.Size); return b; }
        return null;
    }

    public static byte[] Build(params (string Name, string Text)[] parts)
    {
        var raw = new (string, byte[])[parts.Length];
        for (int i = 0; i < parts.Length; i++) raw[i] = (parts[i].Name, System.Text.Encoding.UTF8.GetBytes(parts[i].Text));
        return BuildBytes(raw);
    }

    public static byte[] BuildBytes(params (string Name, byte[] Data)[] parts)
    {
        var o = new List<byte>();
        var cd = new List<byte>();
        void W16(List<byte> l, int v) { l.Add((byte)v); l.Add((byte)(v >> 8)); }
        void W32(List<byte> l, int v) { W16(l, v); W16(l, v >> 16); }
        foreach (var (name, data) in parts)
        {
            var nb = System.Text.Encoding.UTF8.GetBytes(name);
            int offset = o.Count;
            o.Add((byte)'P'); o.Add((byte)'K'); o.Add(3); o.Add(4);
            W16(o, 20); W16(o, 0); W16(o, 0); W16(o, 0); W16(o, 0); W32(o, 0); W32(o, data.Length); W32(o, data.Length); W16(o, nb.Length); W16(o, 0);
            o.AddRange(nb); o.AddRange(data);
            cd.Add((byte)'P'); cd.Add((byte)'K'); cd.Add(1); cd.Add(2);
            W16(cd, 20); W16(cd, 20); W16(cd, 0); W16(cd, 0); W16(cd, 0); W16(cd, 0); W32(cd, 0); W32(cd, data.Length); W32(cd, data.Length);
            W16(cd, nb.Length); W16(cd, 0); W16(cd, 0); W16(cd, 0); W16(cd, 0); W32(cd, 0); W32(cd, offset);
            cd.AddRange(nb);
        }
        int cdOffset = o.Count;
        o.AddRange(cd);
        o.Add((byte)'P'); o.Add((byte)'K'); o.Add(5); o.Add(6);
        W16(o, 0); W16(o, 0); W16(o, parts.Length); W16(o, parts.Length); W32(o, cd.Count); W32(o, cdOffset); W16(o, 0);
        return o.ToArray();
    }
}

public sealed class ReaderView : Control
{
    public List<Item> Items = new();
    public readonly List<int> PageTops = new();
    public int Page;
    public int ScrollY;
    public int TotalHeight;
    public ReadMode Mode = ReadMode.Paginated;
    public int TextScale; // 0 normal, 1 bold/medium, 2 large
    public string HighlightQuery = "";
    public Palette Pal = PaletteFor(PaperTheme.Sepia);
    public event Action<int>? Turn;
    public string Footer = "";
    public Buitenzorg.Media.Picture? Picture;
    int[] _buf = Array.Empty<int>();

    public static Palette PaletteFor(PaperTheme t) => t switch
    {
        PaperTheme.Light => new Palette { Text = 0x1A221E, Link = 0x1D5FB8, Heading = 0x1D6E4C, Muted = 0x627068, Rule = 0xD6DFD9, Back = 0xFFFFFF },
        PaperTheme.Night => new Palette { Text = 0xE6EFE8, Link = 0x7FB8E8, Heading = 0x8CD6B4, Muted = 0x7A9987, Rule = 0x264435, Back = 0x112018 },
        _ => new Palette { Text = 0x2A2418, Link = 0x1565C0, Heading = 0x3B5A2A, Muted = 0x7A6F5C, Rule = 0xD8CDB8, Back = 0xFAF5E8 },
    };

    public ReaderView() { Focusable = true; }

    protected override Size MeasureOverride(Size a) => new Size(Math.Max(200, a.Width), Math.Max(150, a.Height));

    public int PageHeight => Math.Max(60, Bounds.Height - 40);
    public int LayoutWidth => Math.Max(160, Bounds.Width - 44);

    public void Paginate(List<Item> items)
    {
        Items = items;
        PageTops.Clear();
        int top = 0, h = PageHeight;
        PageTops.Add(0);
        TotalHeight = 0;
        foreach (var it in items)
        {
            TotalHeight = Math.Max(TotalHeight, it.Y + it.H);
            if (it.Y + it.H > top + h && it.Y > top)
            {
                top = it.Y;
                PageTops.Add(top);
            }
        }
        Page = Math.Clamp(Page, 0, PageTops.Count - 1);
        ScrollY = Math.Clamp(ScrollY, 0, Math.Max(0, TotalHeight - PageHeight));
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        dc.FillRoundRect(b, 8, Pal.Back);
        dc.StrokeRoundRect(b, 8, Pal.Rule);
        if (Picture != null)
        {
            var area = new Rect(b.X + 12, b.Y + 10, b.Width - 24, PageHeight);
            var (dw, dh) = Picture.FitSize(area.Width, area.Height, allowUp: true);
            if (dw > 0 && dh > 0)
            {
                if (_buf.Length != dw * dh) _buf = new int[dw * dh];
                Picture.Render(0, _buf, dw, dh, 0, 0, Picture.Width, Picture.Height);
                dc.Blit(area.X + (area.Width - dw) / 2, area.Y + (area.Height - dh) / 2, dw, dh, _buf);
            }
            dc.Text(b.X + 20, b.Bottom - 24, Footer, Pal.Muted);
            return;
        }
        if (PageTops.Count == 0) return;

        int top = Mode == ReadMode.Continuous ? ScrollY : PageTops[Page];
        int bottom = Mode == ReadMode.Continuous ? ScrollY + PageHeight + 20 : (Page + 1 < PageTops.Count ? PageTops[Page + 1] : int.MaxValue);
        var clip = new Rect(b.X, b.Y + 8, b.Width, PageHeight + 4);
        dc.PushClip(clip);
        foreach (var it in Items)
        {
            if (it.Y + it.H < top || it.Y >= bottom) continue;
            int x = b.X + 22 + it.X - 12, y = b.Y + 12 + it.Y - top;
            if (it.Kind == ItemKind.Text)
            {
                int st = Math.Min(2, it.Style + TextScale);
                if (HighlightQuery.Length > 0 && it.Text.Contains(HighlightQuery, StringComparison.OrdinalIgnoreCase))
                    dc.FillRoundRect(new Rect(x - 2, y - 1, Fonts.Measure(it.Text, st) + 4, Fonts.LineHeight(st) + 2), 3, 0xF2C25B);
                dc.Text(x, y, it.Text, it.Color, st);
            }
            else if (it.Kind == ItemKind.Rule) dc.FillRect(new Rect(x, y, it.W, 1), it.Color);
            else if (it.Kind == ItemKind.Image) dc.FillRect(new Rect(x, y, it.W, it.H), Pal.Rule);
        }
        dc.PopClip();
        dc.Text(b.X + 20, b.Bottom - 24, Footer, Pal.Muted);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        if (Mode == ReadMode.Paginated) Turn?.Invoke(e.X < Bounds.X + Bounds.Width / 3 ? -1 : 1);
        e.Handled = true;
    }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        if (Mode == ReadMode.Continuous && Picture == null)
        {
            ScrollY = Math.Clamp(ScrollY - e.WheelDelta * 48, 0, Math.Max(0, TotalHeight - PageHeight));
            InvalidateVisual();
        }
        else Turn?.Invoke(e.WheelDelta > 0 ? -1 : 1);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Mode == ReadMode.Continuous && Picture == null)
        {
            if (e.Key == Keys.Down || e.Key == Keys.PageDown || e.Key == ' ') ScrollY = Math.Clamp(ScrollY + (e.Key == Keys.Down ? 40 : PageHeight - 40), 0, Math.Max(0, TotalHeight - PageHeight));
            else if (e.Key == Keys.Up || e.Key == Keys.PageUp) ScrollY = Math.Clamp(ScrollY - (e.Key == Keys.Up ? 40 : PageHeight - 40), 0, Math.Max(0, TotalHeight - PageHeight));
            else if (e.Key == Keys.Right) Turn?.Invoke(1);
            else if (e.Key == Keys.Left) Turn?.Invoke(-1);
            else return;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (e.Key == Keys.Right || e.Key == Keys.PageDown || e.Key == ' ' || e.Key == Keys.Down) Turn?.Invoke(1);
        else if (e.Key == Keys.Left || e.Key == Keys.PageUp || e.Key == Keys.Up) Turn?.Invoke(-1);
        else return;
        e.Handled = true;
    }
}

public sealed class ReaderApp
{
    public Window W { get; }
    public readonly ReaderView View = new();
    public readonly List<string> Paths = new();
    public readonly List<string> Names = new();
    readonly ListBox _books;
    readonly ListBox _chapters;
    readonly DockPanel _side;
    readonly TextBlock _title = new("Baca");
    readonly TextBox _searchBox = new() { Watermark = "Cari di buku...", Width = 150 };
    readonly TextBlock _searchStatus = new("");
    readonly Button _modeBtn;
    public PaperTheme CurrentPaper { get; private set; } = PaperTheme.Sepia;
    public Book? Current { get; private set; }
    public string CurrentPath = "";
    public int Chapter { get; private set; }
    Page? _page;
    public const string Bookmarks = "/disk/BACA.CFG";

    public ReaderApp(bool headless)
    {
        W = new Window("Baca", 920, 620, headless);
        Scan();
        _books = new ListBox { ItemsSource = Names, Height = 160 };
        _books.SelectionChanged += l => { if (l.SelectedIndex >= 0 && (l.SelectedIndex >= Paths.Count || Paths[l.SelectedIndex] != CurrentPath)) Open(l.SelectedIndex); };
        _chapters = new ListBox { ItemsSource = new List<string>() };
        _chapters.SelectionChanged += l => { if (l.SelectedIndex >= 0 && l.SelectedIndex != Chapter) ShowChapter(l.SelectedIndex, 0); };
        View.Turn += d => { if (d > 0) Next(); else Prev(); };

        // ---- Reading Comfort Toolbar
        var bar = new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Margin = new Thickness(0, 0, 0, 8) };
        bar.Children.Add(new Button("Panel", _ => { _side.IsVisible = !_side.IsVisible; W.UpdateLayout(); if (Current != null) ShowChapter(Chapter, View.Page); }) { Padding = new Thickness(8, 4) }.WithClass("subtle"));
        bar.Children.Add(new Button("Kertas", _ => SetPaper(PaperTheme.Sepia)) { Padding = new Thickness(8, 4), Tag = "paper:sepia" }.WithClass("subtle"));
        bar.Children.Add(new Button("Terang", _ => SetPaper(PaperTheme.Light)) { Padding = new Thickness(8, 4), Tag = "paper:light" }.WithClass("subtle"));
        bar.Children.Add(new Button("Malam", _ => SetPaper(PaperTheme.Night)) { Padding = new Thickness(8, 4), Tag = "paper:night" }.WithClass("subtle"));
        _modeBtn = new Button("Mode: Halaman", _ => ToggleReadMode()) { Name = "modeBtn", Padding = new Thickness(8, 4) }.WithClass("subtle");
        bar.Children.Add(_modeBtn);
        bar.Children.Add(new Button("A-", _ => { View.TextScale = Math.Max(0, View.TextScale - 1); View.InvalidateVisual(); }) { Padding = new Thickness(7, 4) }.WithClass("subtle"));
        bar.Children.Add(new Button("A+", _ => { View.TextScale = Math.Min(1, View.TextScale + 1); View.InvalidateVisual(); }) { Padding = new Thickness(7, 4) }.WithClass("subtle"));
        bar.Children.Add(_searchBox);
        bar.Children.Add(new Button("Cari", _ => SearchInBook(_searchBox.Text)) { Name = "searchBtn", Padding = new Thickness(8, 4) }.WithClass("accent"));
        bar.Children.Add(_searchStatus.WithClass("faint"));
        _searchBox.KeyDown += (_, e) => { if (e.Key == Keys.Enter) { SearchInBook(_searchBox.Text); e.Handled = true; } };

        _side = new DockPanel { Width = 216, Margin = new Thickness(0, 0, 12, 0) };
        _side.Children.Add(new TextBlock("PUSTAKA (PDF/EPUB/CBZ/MD)").WithClass("eyebrow").DockTo(Dock.Top));
        _side.Children.Add(_books.DockTo(Dock.Top));
        _side.Children.Add(new TextBlock("DAFTAR ISI / HALAMAN") { Margin = new Thickness(0, 8, 0, 4) }.WithClass("eyebrow").DockTo(Dock.Top));
        _side.Children.Add(_chapters);

        var root = new DockPanel { Margin = new Thickness(14) };
        root.Children.Add(Kit.Header("Pustaka", "Baca", IconKind.File, 0xD9B77E, _title).DockTo(Dock.Top));
        root.Children.Add(bar.DockTo(Dock.Top));
        root.Children.Add(_side.DockTo(Dock.Left));
        root.Children.Add(View);
        W.Content = root;
        Application.Current?.Apply(W);
        W.UpdateLayout();
        if (Paths.Count > 0) Open(0); else _title.Text = "Salin berkas .PDF, .EPU (EPUB), .CBZ, .MD atau .TXT ke /disk";
        View.Focus();
    }

    public void SetPaper(PaperTheme t)
    {
        CurrentPaper = t;
        View.Pal = ReaderView.PaletteFor(t);
        if (Current != null && !Current.IsComic) ShowChapter(Chapter, View.Page);
        else View.InvalidateVisual();
    }

    public void ToggleReadMode()
    {
        View.Mode = View.Mode == ReadMode.Paginated ? ReadMode.Continuous : ReadMode.Paginated;
        View.ScrollY = 0;
        _modeBtn.Content = View.Mode == ReadMode.Paginated ? "Mode: Halaman" : "Mode: Gulir";
        Refresh();
    }

    public bool SearchInBook(string q)
    {
        q = (q ?? "").Trim();
        View.HighlightQuery = q;
        if (Current == null || q.Length == 0 || Current.IsComic) { _searchStatus.Text = ""; View.InvalidateVisual(); return false; }
        for (int offset = 0; offset < Current.ChapterHtml.Count; offset++)
        {
            int ch = (Chapter + offset) % Current.ChapterHtml.Count;
            if (Current.ChapterHtml[ch].Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                ShowChapter(ch, 0);
                // Jump to page containing query
                for (int p = 0; p < View.PageTops.Count; p++)
                {
                    int top = View.PageTops[p], bot = p + 1 < View.PageTops.Count ? View.PageTops[p + 1] : int.MaxValue;
                    if (View.Items.Exists(it => it.Y >= top && it.Y < bot && it.Text.Contains(q, StringComparison.OrdinalIgnoreCase)))
                    {
                        View.Page = p;
                        View.ScrollY = top;
                        break;
                    }
                }
                _searchStatus.Text = $"Ditemukan di {Current.ChapterTitles[ch]}";
                Refresh();
                return true;
            }
        }
        _searchStatus.Text = "Tidak ditemukan";
        View.InvalidateVisual();
        return false;
    }

    public void Scan()
    {
        Paths.Clear(); Names.Clear();
        var dirs = Files.ScratchDirectory == "/disk" ? new[] { "/disk", "/disk/DOCS" } : new[] { "/disk", "/disk/DOCS", Files.ScratchDirectory };
        foreach (var d in dirs)
        {
            List<Buitenzorg.App.FileEntry> files;
            try { files = Files.List(d); } catch (Exception) { continue; }
            foreach (var f in files)
            {
                string n = f.Name.ToUpperInvariant();
                bool doc = n.EndsWith(".PDF") || n.EndsWith(".EPU") || n.EndsWith(".EPUB") || n.EndsWith(".CBZ") || n.EndsWith(".MD");
                bool text = n.EndsWith(".TXT") && Files.Size(f.Path) > 1024;
                if (!f.IsDirectory && (doc || text)) { Paths.Add(f.Path); Names.Add(f.Name); }
            }
        }
    }

    public bool OpenFile(string path)
    {
        int i = Paths.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        if (i >= 0) return Open(i);
        var book = Book.Load(path);
        return Show(book, path);
    }

    public bool Open(int i) => Show(Book.Load(Paths[i]), Paths[i]);

    public bool Show(Book book, string path)
    {
        Current = book;
        CurrentPath = path;
        if (book.Error.Length > 0 || book.ChapterHtml.Count == 0) { _title.Text = Book.BaseName(path) + ": " + (book.Error.Length > 0 ? book.Error : "kosong"); return false; }
        string tag = book.Format.Length > 0 ? "[" + book.Format + "] " : "";
        _title.Text = tag + book.Title + (book.Author.Length > 0 ? "  ·  " + book.Author : "");
        _chapters.ItemsSource = book.ChapterTitles;
        var (ch, pg) = LoadMark(path);
        ShowChapter(Math.Clamp(ch, 0, book.ChapterHtml.Count - 1), pg);
        return true;
    }

    public int Pages => View.PageTops.Count;
    public int PageIndex => View.Page;

    public void ShowChapter(int ch, int page)
    {
        if (Current == null || ch < 0 || ch >= Current.ChapterHtml.Count) return;
        Chapter = ch;
        if (Current.IsComic)
        {
            var bytes = Book.Entry(Current.Zip!, Current.ComicPages[ch]);
            View.Picture = bytes == null ? null : Buitenzorg.Media.Picture.FromBytes(bytes);
            View.Page = 0;
            View.Paginate(new List<Item>());
            _chapters.SelectedIndex = ch;
            Refresh();
            return;
        }
        View.Picture = null;
        if (_page != null) Html.Free(_page);
        _page = Html.Parse(Current.ChapterHtml[ch]);
        var (items, _) = Html.Layout(_page, View.LayoutWidth, View.Pal);
        View.Page = page < 0 ? int.MaxValue : page;
        View.ScrollY = 0;
        View.Paginate(items);
        _chapters.SelectedIndex = ch;
        Refresh();
    }

    public void Next()
    {
        if (Current == null) return;
        if (View.Mode == ReadMode.Paginated && View.Page + 1 < View.PageTops.Count) { View.Page++; Refresh(); }
        else if (Chapter + 1 < Current.ChapterHtml.Count) ShowChapter(Chapter + 1, 0);
    }

    public void Prev()
    {
        if (Current == null) return;
        if (View.Mode == ReadMode.Paginated && View.Page > 0) { View.Page--; Refresh(); }
        else if (Chapter > 0) ShowChapter(Chapter - 1, -1);
    }

    void Refresh()
    {
        if (Current == null) return;
        View.Footer = Current.IsComic
            ? "Halaman " + (Chapter + 1) + "/" + Current.ComicPages.Count + "   (panah / Spasi / klik untuk membalik)"
            : (Current.Format == "PDF" ? "Halaman " : "Bab ") + (Chapter + 1) + "/" + Current.ChapterHtml.Count
              + (View.Mode == ReadMode.Paginated ? "   ·   hal " + (View.Page + 1) + "/" + View.PageTops.Count : "   ·   mode gulir")
              + "   (panah / Spasi / klik)";
        View.InvalidateVisual();
        SaveMark();
    }

    static List<string> MarkLines()
    {
        var l = new List<string>();
        try { foreach (var s in Files.ReadAllText(Bookmarks).Split('\n')) if (s.Trim().Length > 0) l.Add(s.TrimEnd('\r')); } catch (Exception) { }
        return l;
    }

    public static (int, int) LoadMark(string path)
    {
        foreach (var line in MarkLines())
        {
            var f = line.Split('\t');
            if (f.Length == 3 && f[0] == path && int.TryParse(f[1], out var c) && int.TryParse(f[2], out var p)) return (c, p);
        }
        return (0, 0);
    }

    void SaveMark()
    {
        var lines = MarkLines();
        for (int k = lines.Count - 1; k >= 0; k--) if (lines[k].StartsWith(CurrentPath + "\t")) lines.RemoveAt(k);
        lines.Add(CurrentPath + "\t" + Chapter + "\t" + View.Page);
        if (lines.Count > 50) lines.RemoveAt(0);
        try { Files.WriteAllText(Bookmarks, string.Join("\n", lines) + "\n"); } catch (Exception) { }
    }

    static byte[] Bmp(int w, int h, int rgb)
    {
        int row = (w * 3 + 3) & ~3;
        var b = new byte[54 + row * h];
        b[0] = (byte)'B'; b[1] = (byte)'M';
        void Put(int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
        Put(2, b.Length); Put(10, 54); Put(14, 40); Put(18, w); Put(22, h);
        b[26] = 1; b[28] = 24;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int o = 54 + y * row + x * 3;
                b[o] = (byte)rgb; b[o + 1] = (byte)(rgb >> 8); b[o + 2] = (byte)(rgb >> 16);
            }
        return b;
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Baca");
        var zip = StoredZip.Build(
            ("mimetype", "application/epub+zip"),
            ("META-INF/container.xml", "<container><rootfiles><rootfile full-path=\"OPS/book.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>"),
            ("OPS/book.opf", "<package><metadata><dc:title>Uji &amp; Coba</dc:title><dc:creator>Penguji</dc:creator></metadata><manifest><item id=\"a\" href=\"a.xhtml\"/><item id=\"b\" href=\"b.xhtml\"/></manifest><spine><itemref idref=\"b\"/><itemref idref=\"a\"/></spine></package>"),
            ("OPS/a.xhtml", "<html><head><title>Kedua</title></head><body><h1>Kedua</h1>" + string.Concat(Enumerable.Repeat("<p>Paragraf yang cukup panjang untuk mengisi beberapa halaman pembaca kecil ini.</p>", 40)) + "</body></html>"),
            ("OPS/b.xhtml", "<html><head><title>Pertama</title></head><body><h1>Pertama</h1><p>Halo.</p></body></html>"));
        var book = Book.FromBytes(zip, "/ram/UJI.EPU");
        c.That(book.Error.Length == 0 && book.Title == "Uji & Coba" && book.Author == "Penguji", "EPUB metadata: " + book.Title + " / " + book.Author + book.Error);
        c.That(book.ChapterTitles.Count == 2 && book.ChapterTitles[0] == "Pertama" && book.ChapterTitles[1] == "Kedua", "chapters in spine order");
        var txt = Book.Plain("Satu dua.\n\nTiga & empat.\r\n\r\nLima.", "/disk/CATATAN.TXT");
        c.That(txt.ChapterHtml[0] == "<p>Satu dua.</p><p>Tiga &amp; empat.</p><p>Lima.</p>" && txt.Title == "CATATAN", "text file -> paragraphs");

        // PDF (raw + FlateDecode compressed) & Markdown tests
        var rawPdf = PdfReader.BuildSamplePdf("Panduan Kebun", "Gravicode", new[] { "Selamat datang di Buitenzorg OS.\nSistem hibrida Rust dan C#.", "Bab Dua: Peramban dan Studio." }, compress: false);
        var pdfBook = Book.FromBytes(rawPdf, "/ram/PANDUAN.PDF");
        c.That(pdfBook.Error.Length == 0 && pdfBook.Format == "PDF" && pdfBook.Title == "Panduan Kebun" && pdfBook.Author == "Gravicode"
            && pdfBook.ChapterHtml.Count == 2 && pdfBook.ChapterHtml[0].Contains("Buitenzorg OS") && pdfBook.ChapterHtml[1].Contains("Bab Dua"),
            "PDF uncompressed parsed: " + pdfBook.Title + ", " + pdfBook.ChapterHtml.Count + " pages");
        var flatePdf = PdfReader.BuildSamplePdf("PDF Kompresi", "Buitenzorg", new[] { "Halaman terkompresi FlateDecode terbaca utuh." }, compress: true);
        var flateBook = Book.FromBytes(flatePdf, "/ram/FLATE.PDF");
        c.That(flateBook.Error.Length == 0 && flateBook.ChapterHtml.Count == 1 && flateBook.ChapterHtml[0].Contains("FlateDecode"),
            "PDF FlateDecode (zlib inflate) parsed");
        var mdBook = Book.FromBytes(System.Text.Encoding.UTF8.GetBytes("# Judul MD\n\n- Poin satu\n> Kutipan"), "/ram/DOC.MD");
        c.That(mdBook.Title == "Judul MD" && mdBook.Format == "Markdown" && mdBook.ChapterHtml[0].Contains("<blockquote>"), "Markdown document parsed");

        var app = new ReaderApp(headless: true);
        app.Show(book, "/ram/UJI.EPU");
        c.That(app.Chapter == 0 && app.Pages == 1, "chapter 1 fits one page");
        app.Next();
        c.That(app.Chapter == 1 && app.PageIndex == 0 && app.Pages > 2, "next opens chapter 2 (" + app.Pages + " pages)");
        app.Next(); app.Next();
        c.That(app.PageIndex == 2, "turning pages");
        app.Prev();
        c.That(app.PageIndex == 1, "and back");
        var (ch, pg) = LoadMark("/ram/UJI.EPU");
        c.That(ch == 1 && pg == 1, "position saved");

        // Paper themes, continuous scroll, in-book search
        app.SetPaper(PaperTheme.Night);
        app.ToggleReadMode();
        c.That(app.CurrentPaper == PaperTheme.Night && app.View.Mode == ReadMode.Continuous, "night theme + continuous scroll mode");
        app.W.RenderFrame();
        app.ToggleReadMode();
        app.SetPaper(PaperTheme.Sepia);
        c.That(app.SearchInBook("Halo") && app.Chapter == 0, "in-book search jumped to 'Halo' in chapter 1");

        app.ShowChapter(0, 0);
        app.Prev();
        c.That(app.Chapter == 0 && app.PageIndex == 0, "no page before first");
        app.W.RenderFrame();
        c.That(app.W.LastFrameOps > 5, "page drew " + app.W.LastFrameOps + " ops");

        var cbz = StoredZip.BuildBytes(("p10.bmp", Bmp(3, 2, 0x204060)), ("p2.bmp", Bmp(4, 3, 0xC08020)), ("info.txt", new byte[] { 65 }));
        var comic = Book.FromBytes(cbz, "/ram/KOMIK.CBZ");
        c.That(comic.IsComic && comic.ComicPages.Count == 2 && comic.ComicPages[0] == "p2.bmp", "CBZ natural order");
        app.Show(comic, "/ram/KOMIK.CBZ");
        app.ShowChapter(0, 0);
        c.That(app.View.Picture != null && app.View.Picture.Width == 4, "first comic page 4x3");
        app.Next();
        c.That(app.Chapter == 1 && app.View.Picture != null && app.View.Picture.Width == 3, "next comic page 3x2");
        app.W.RenderFrame();
        app.ShowChapter(0, 0);

        int benih = app.Names.FindIndex(n => n.ToUpperInvariant() == "BENIH.EPU");
        if (benih >= 0)
        {
            var b = Book.Load(app.Paths[benih]);
            c.That(b.Error.Length == 0 && b.Title == "Benih dari Kebun Raya" && b.ChapterHtml.Count == 4, "BENIH.EPU opened");
        }
        return c;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = ReaderApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var r = new ReaderApp(headless: false);
        if (args.Length > 0 && !args[0].StartsWith("--")) r.OpenFile(args[0]);
        app.Run(r.W);
        return 0;
    }
}
