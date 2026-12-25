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
    static readonly Dictionary<string, AppPicture?> _source = new();
    static byte[]? _pack;
    static Dictionary<string, int>? _packAt;
    static int _packSize;

    /// <summary>Forget the pictures (a new index may bring other ones).</summary>
    public static void Clear() => _source.Clear();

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

    /// <summary>The icon, or null when it has none.</summary>
    static AppPicture? Source(Item i)
    {
        if (_source.TryGetValue(i.Name, out var have)) return have;
        AppPicture? got = null;
        if (i.IconFile.Length > 0) got = AppPicture.Load(i.IconFile);
        else if (i.Origin == "bawaan")
        {
            OpenPack();
            if (_packAt!.TryGetValue(PackName(i.Name), out int at))
            {
                var px = new int[_packSize * _packSize];
                Buffer.BlockCopy(_pack!, at, px, 0, px.Length * 4);
                got = new AppPicture(px, _packSize);
            }
        }
        return _source[i.Name] = got;
    }

    /// <summary>The colour an item is known by.</summary>
    public static int Tint(Item i) => Source(i)?.Tint ?? AppPicture.TintOf(i.Name);

    /// <summary>The colour of the tile behind an item's icon.</summary>
    public static int Tile(Item i) => AppPicture.Tile(Tint(i));

    /// <summary>Draw an item's icon, <paramref name="size"/> pixels wide, on <paramref name="tile"/>.</summary>
    public static void Draw(DrawingContext dc, Item i, int x, int y, int size, int tile)
    {
        if (Source(i) is { } s) s.Draw(dc, x, y, size, tile);
        else if (i.Kind is "theme" or "wallpaper" or "model") AppPicture.DrawGlyph(dc, i.Kind switch { "theme" => IconKind.Moon, "wallpaper" => IconKind.Sun, _ => IconKind.Cpu }, Tint(i), x, y, size);
        else AppPicture.DrawInitial(dc, i.Title, Tint(i), x, y, size);
    }

    /// <summary>The head of an item's page.</summary>
    public static AppBand Band(Item i) => new(i.Title, i.Author.Length > 0 ? i.KindName + " dari " + i.Author : i.KindName, ItemCard.Mark(i).Item1, Tint(i), (dc, x, y, size, tile) => Draw(dc, i, x, y, size, tile));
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
        void Line(string s, int color, int style) { dc.Text(x, y, AppBand.Trim(s, right - x, style), color, style); y += Fonts.LineHeight(style) + 1; }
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
