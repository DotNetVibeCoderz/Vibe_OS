// The store's own pictures and cards. Every item brings its own colour: the
// tile behind an icon (and the band of its page) is mixed from the icon
// itself, so a shelf of cards looks like a stall of different goods without
// anybody having picked a colour for them.

using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;
using Files = Buitenzorg.App.Files;

namespace MPasar;

/// <summary>Icons: a PNG of the repository, the kernel's icon pack for what came with the
/// image, or a glyph on a colour of the item's own.</summary>
public static class Art
{
    static readonly Dictionary<string, (int[] Pixels, int Size)> _source = new();
    static readonly Dictionary<string, int> _tint = new();
    static readonly Dictionary<string, Bitmap> _drawn = new();
    static byte[]? _pack;
    static Dictionary<string, int>? _packAt;
    static int _packSize;

    static readonly int[] Own = { 0x7CC4A4, 0xE9B44C, 0x7FB2D9, 0xD98C6B, 0xA9C46C, 0xC59BD1, 0x5FB7B0, 0xD9B77F };

    /// <summary>Forget the pictures (a new index may bring other ones).</summary>
    public static void Clear() { _source.Clear(); _tint.Clear(); _drawn.Clear(); }

    static string PackName(string n) => n switch
    {
        "mnotes" => "editor", "mcalc" => "calc", "mfiles" => "files", "m2048" => "2048", "mxox" => "xox", "mclock" => "clock",
        "mtasks" => "taskmgr", "mimage" => "imgview", "mpiano" => "piano", "mpaint" => "paint", _ => n,
    };

    static void OpenPack()
    {
        if (_packAt != null) return;
        _packAt = new();
        try { _pack = Files.ReadAllBytes("/disk/ICONS.BIN"); } catch (Exception) { return; }
        if (_pack == null || _pack.Length < 8 || _pack[0] != 'B' || _pack[1] != 'Z' || _pack[2] != 'I' || _pack[3] != 'C') return;
        _packSize = _pack[6];
        int one = 12 + (_pack[6] * _pack[6] + _pack[7] * _pack[7]) * 4;
        for (int i = 0, at = 8; i < _pack[5] && at + one <= _pack.Length; i++, at += one)
            _packAt[System.Text.Encoding.ASCII.GetString(_pack, at, 12).TrimEnd('\0', ' ').ToLowerInvariant()] = at + 12;
    }

    /// <summary>The icon as 0xAARRGGBB, or null when it has none.</summary>
    static (int[] Pixels, int Size)? Source(Item i)
    {
        if (_source.TryGetValue(i.Name, out var have)) return have.Size > 0 ? have : null;
        (int[], int) got = (Array.Empty<int>(), 0);
        if (i.IconFile.Length > 0)
        {
            var p = Picture.Load(i.IconFile);
            // over black and over white: what differs is transparent
            if (p != null)
            {
                int s = 96;
                var dark = new int[s * s];
                var light = new int[s * s];
                if (p.Render(0, dark, s, s, 0, 0, p.Width, p.Height, 0, 0) >= 0 && p.Render(0, light, s, s, 0, 0, p.Width, p.Height, 0xFFFFFF, 0xFFFFFF) >= 0)
                {
                    for (int k = 0; k < dark.Length; k++)
                    {
                        int a = 255 - ((light[k] >> 8 & 255) - (dark[k] >> 8 & 255));
                        int C(int shift) => a <= 0 ? 0 : Math.Min(255, (dark[k] >> shift & 255) * 255 / a);
                        dark[k] = Math.Clamp(a, 0, 255) << 24 | C(16) << 16 | C(8) << 8 | C(0);
                    }
                    got = (dark, s);
                }
            }
        }
        else if (i.Origin == "bawaan")
        {
            OpenPack();
            if (_packAt!.TryGetValue(PackName(i.Name), out int at))
            {
                var px = new int[_packSize * _packSize];
                Buffer.BlockCopy(_pack!, at, px, 0, px.Length * 4);
                got = (px, _packSize);
            }
        }
        _source[i.Name] = got;
        return got.Item2 > 0 ? got : null;
    }

    /// <summary>The colour an item is known by: the mean of its icon's livelier pixels.</summary>
    public static int Tint(Item i)
    {
        if (_tint.TryGetValue(i.Name, out int t)) return t;
        long r = 0, g = 0, b = 0, n = 0;
        if (Source(i) is { } s)
            for (int k = 0; k < s.Pixels.Length; k += 7)
            {
                int c = s.Pixels[k];
                if ((c >>> 24) < 200) continue;
                int cr = c >> 16 & 255, cg = c >> 8 & 255, cb = c & 255;
                int life = Math.Max(cr, Math.Max(cg, cb)) - Math.Min(cr, Math.Min(cg, cb)) + 8;
                r += cr * life; g += cg * life; b += cb * life; n += life;
            }
        if (n > 0) t = (int)(r / n) << 16 | (int)(g / n) << 8 | (int)(b / n);
        else
        {
            int h = 0;
            foreach (char c in i.Name) h = h * 31 + c;
            t = Own[(h & 0x7FFFFFFF) % Own.Length];
        }
        return _tint[i.Name] = t;
    }

    /// <summary>The colour of the tile behind an item's icon.</summary>
    public static int Tile(Item i) => Color.Mix(Theme.Surface, Tint(i), Theme.Variant == ThemeVariant.Dark ? 96 : 70);

    /// <summary>Draw an item's icon, <paramref name="size"/> pixels wide, on <paramref name="tile"/>.</summary>
    public static void Draw(DrawingContext dc, Item i, int x, int y, int size, int tile)
    {
        if (Source(i) is not { } s)
        {
            int tint = Tint(i);
            dc.FillGradient(new Rect(x, y, size, size), size / 5, Color.Lighten(tint, 30), Color.Darken(tint, 40));
            var kind = i.Kind switch { "theme" => IconKind.Moon, "wallpaper" => IconKind.Sun, "model" => IconKind.Cpu, _ => i.IsGame ? IconKind.Play : IconKind.Leaf };
            int g = size * 9 / 20;
            Icon.Draw(dc, kind, new Rect(x + (size - g) / 2, y + (size - g) / 2, g, g), 0x0B1A12);
            return;
        }
        string key = i.Name + "/" + size + "/" + tile;
        if (!_drawn.TryGetValue(key, out var b))
        {
            if (_drawn.Count > 400) _drawn.Clear();
            b = new Bitmap(size, size);
            for (int dy = 0; dy < size; dy++)
                for (int dx = 0; dx < size; dx++) b.Pixels[dy * size + dx] = Sample(s.Pixels, s.Size, dx, dy, size, tile);
            _drawn[key] = b;
        }
        Blit(dc, b, x, y);
    }

    /// <summary>The mean of the source pixels under one pixel of the picture, over the tile.</summary>
    static int Sample(int[] src, int n, int dx, int dy, int size, int tile)
    {
        int x0 = dx * n / size, x1 = Math.Max(x0 + 1, (dx + 1) * n / size), y0 = dy * n / size, y1 = Math.Max(y0 + 1, (dy + 1) * n / size);
        int r = 0, g = 0, b = 0, count = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++, count++)
            {
                int c = src[y * n + x], a = c >>> 24;
                r += (c >> 16 & 255) * a + (tile >> 16 & 255) * (255 - a);
                g += (c >> 8 & 255) * a + (tile >> 8 & 255) * (255 - a);
                b += (c & 255) * a + (tile & 255) * (255 - a);
            }
        count *= 255;
        return r / count << 16 | g / count << 8 | b / count;
    }

    /// <summary>Blit the part of a picture inside the clip (the kernel takes whole blits only).</summary>
    static void Blit(DrawingContext dc, Bitmap b, int x, int y)
    {
        var c = dc.Clip;
        int x0 = Math.Max(x, c.X), y0 = Math.Max(y, c.Y), x1 = Math.Min(x + b.Width, c.Right), y1 = Math.Min(y + b.Height, c.Bottom);
        if (x1 <= x0 || y1 <= y0) return;
        if (x1 - x0 == b.Width && y1 - y0 == b.Height) { dc.Blit(x, y, b.Width, b.Height, b.Pixels); return; }
        int w = x1 - x0, h = y1 - y0;
        var part = new int[w * h];
        for (int row = 0; row < h; row++) Array.Copy(b.Pixels, (y0 - y + row) * b.Width + x0 - x, part, row * w, w);
        dc.Blit(x0, y0, w, h, part);
    }
}

/// <summary>One item on a shelf: its icon on its own colour, name, maker, and what it is. Opens its page.</summary>
public sealed class ItemCard : Button
{
    public const int CardHeight = 104, TileWidth = 88;
    public Item Item { get; }

    public ItemCard(Item item, Action<Item> open)
    {
        Item = item;
        Name = "item-" + item.Name;
        Click += _ => open(Item);
    }

    protected override Size MeasureOverride(Size a) => new Size(Math.Min(a.Width, 420), CardHeight);

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        int tile = Art.Tile(Item);
        if (IsPointerOver) tile = Color.Lighten(tile, 14);
        dc.FillRoundRect(b, 12, IsPointerOver ? Theme.SurfaceHi : Theme.Surface);
        dc.FillRoundRect(new Rect(b.X, b.Y, TileWidth, b.Height), 12, tile);
        dc.FillRect(new Rect(b.X + TileWidth - 12, b.Y, 12, b.Height), tile);
        Art.Draw(dc, Item, b.X + (TileWidth - 56) / 2, b.Y + (b.Height - 56) / 2 + (IsPressed ? 1 : 0), 56, tile);

        int x = b.X + TileWidth + 12, right = b.Right - 12, y = b.Y + 10;
        void Line(string s, int color, int style) { dc.Text(x, y, Trim(s, right - x, style), color, style); y += Fonts.LineHeight(style) + 1; }
        Line(Item.Title, Theme.Text, 1);
        Line(Item.Author.Length > 0 ? Item.Author : Item.KindName, Theme.TextFaint, 0);
        var (mark, markColor) = Mark(Item);
        int lines = mark.Length > 0 ? 1 : 2;
        foreach (var l in TextBlock.WrapPx(Item.Description, right - x, 0, true))
        {
            if (lines-- == 0) break;
            Line(l, Theme.TextMuted, 0);
        }
        if (mark.Length > 0) dc.Text(x, b.Bottom - 10 - Fonts.LineHeight(0), mark, markColor, 0);
        if (IsFocused) dc.StrokeRoundRect(b, 12, Theme.FocusRing, 2);
    }

    public static (string, int) Mark(Item i) => i.State switch
    {
        ItemState.Installed => ("Terpasang", Theme.Accent),
        ItemState.InUse => ("Sedang dipakai", Theme.Accent),
        ItemState.HasUpdate => ("Ada versi " + i.Version, Theme.Sun),
        ItemState.Downloading => ("Mengunduh " + i.Percent + "%", Theme.Info),
        _ => ("", 0),
    };

    public static string Trim(string s, int width, int style)
    {
        if (Fonts.Measure(s, style) <= width) return s;
        int n = Fonts.Fit(s, width - Fonts.Measure("...", style), style);
        return s.Substring(0, Math.Max(0, n)).TrimEnd() + "...";
    }
}

/// <summary>Cards in as many equal columns as fit.</summary>
public sealed class Shelf : Panel
{
    const int Gap = 12, Narrowest = 270;
    int Columns(int width) => Math.Max(1, (width + Gap) / (Narrowest + Gap));

    protected override Size MeasureOverride(Size a)
    {
        int cols = Columns(a.Width), w = (a.Width - Gap * (cols - 1)) / cols, n = 0;
        foreach (var c in Children) { c.Measure(new Size(w, ItemCard.CardHeight)); n++; }
        int rows = (n + cols - 1) / cols;
        return new Size(a.Width, rows * (ItemCard.CardHeight + Gap) - (rows > 0 ? Gap : 0));
    }

    protected override void ArrangeOverride(Rect b)
    {
        int cols = Columns(b.Width), w = (b.Width - Gap * (cols - 1)) / cols, i = 0;
        foreach (var c in Children)
        {
            c.Arrange(new Rect(b.X + i % cols * (w + Gap), b.Y + i / cols * (ItemCard.CardHeight + Gap), w, ItemCard.CardHeight));
            i++;
        }
    }
}

/// <summary>The head of an item's page: its colour, its icon, its name.</summary>
public sealed class Band : Control
{
    readonly Item _i;
    public Band(Item i) { _i = i; IsHitTestVisible = false; }
    protected override Size MeasureOverride(Size a) => new Size(a.Width, 132);

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        int tile = Art.Tile(_i);
        dc.FillRoundRect(b, 14, tile);
        Art.Draw(dc, _i, b.X + 18, b.Y + 18, 96, tile);
        int x = b.X + 132, y = b.Y + 28, w = b.Right - 16 - x;
        dc.Text(x, y, ItemCard.Trim(_i.Title, w, 2), Theme.Text, 2);
        y += Fonts.LineHeight(2) + 4;
        dc.Text(x, y, ItemCard.Trim(_i.Author.Length > 0 ? _i.KindName + " dari " + _i.Author : _i.KindName, w, 0), Theme.Text, 0);
        var (mark, _) = ItemCard.Mark(_i);
        dc.Text(x, y + Fonts.LineHeight(0) + 4, mark, Theme.Text, 1);
    }
}
