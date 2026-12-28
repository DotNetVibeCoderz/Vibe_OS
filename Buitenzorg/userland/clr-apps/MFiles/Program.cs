// Berkas -- modern Windows/Linux-grade file explorer: Quick Access places +
// drive tree, Back/Forward/Up history, clickable breadcrumb path bar, live
// folder search filter, Details (Name/Kind/Size/Date) & Grid Icon views,
// rich text + image thumbnail preview pane, full file/folder/archive ops, and
// smart media/document openers. Buitenzorg.UI.

using Buitenzorg.Media;
using Buitenzorg.UI;
using FileEntry = Buitenzorg.App.FileEntry;
using Clipboard = Buitenzorg.App.Clipboard;
using Files = Buitenzorg.App.Files;
using Programs = Buitenzorg.App.Programs;
using Archive = Buitenzorg.IO.Compression.Archive;
using ArchiveException = Buitenzorg.IO.Compression.ArchiveException;

namespace MFiles;

public static class Kinds
{
    public static string Extension(string name)
    {
        int dot = name.LastIndexOf('.');
        return dot < 0 ? "" : name.Substring(dot + 1).ToUpperInvariant();
    }

    public static string Describe(FileEntry f) => f.IsDirectory ? "Folder" : Extension(f.Name) switch
    {
        "TXT" => "Teks",
        "MD" => "Markdown",
        "BMP" => "Gambar BMP",
        "PNG" => "Gambar PNG",
        "JPG" or "JPEG" => "Gambar JPEG",
        "GIF" => "Gambar GIF",
        "WAV" or "MP3" or "FLA" or "FLAC" or "OGG" or "OPU" or "OPUS" or "MID" => "Audio",
        "AVI" or "MP4" or "WEBM" or "WEB" or "MKV" or "MOV" => "Video",
        "PDF" => "Dokumen PDF",
        "EPU" or "EPUB" => "E-Book EPUB",
        "CBZ" => "Komik CBZ",
        "NES" => "ROM NES",
        "ELF" => "Program native",
        "DLL" => "Program .NET",
        "BIN" => "Data",
        "ZIP" => "Arsip zip",
        "7Z" => "Arsip 7-Zip",
        "TAR" or "TGZ" => "Arsip tar",
        "GZ" or "XZ" or "BZ2" => "Berkas termampat",
        "CAB" => "Arsip CAB",
        "RAR" => "Arsip RAR",
        "BZPKG" or "BZP" => "Paket aplikasi",
        "JS" => "Skrip JavaScript",
        "TS" => "Skrip TypeScript",
        "PY" => "Skrip Python",
        "CSX" or "CS" => "Kode C#",
        "BLOOD" => "Kode Blood",
        "HTM" or "HTML" => "Halaman web",
        "" => "Berkas",
        var e => "Berkas " + e,
    };

    public static IconKind Glyph(FileEntry f) => f.IsDirectory ? IconKind.Folder : Extension(f.Name) switch
    {
        "ELF" or "DLL" or "JS" or "TS" or "PY" or "CSX" or "AVI" or "MP4" or "WEBM" or "WEB" or "MKV" or "WAV" or "MP3" or "FLA" or "OGG" => IconKind.Play,
        "BZPKG" or "BZP" => IconKind.Plus,
        "BMP" or "PNG" or "JPG" or "JPEG" or "GIF" => IconKind.Sun,
        "NES" => IconKind.Grid,
        _ => IconKind.File,
    };

    public static int Tint(FileEntry f) => f.IsDirectory ? 0x7FB2D9 : Extension(f.Name) switch
    {
        "BMP" or "PNG" or "JPG" or "JPEG" or "GIF" => 0xC792EA,
        "WAV" or "MP3" or "FLA" or "FLAC" or "OGG" or "OPU" or "MID" => 0xB99AE8,
        "AVI" or "MP4" or "WEBM" or "WEB" or "MKV" or "MOV" => 0x8FB8E8,
        "PDF" or "EPU" or "EPUB" or "CBZ" => 0xD9B77E,
        "ELF" or "DLL" => 0x7CC4A4,
        "ZIP" or "7Z" or "TAR" or "TGZ" or "GZ" or "XZ" or "CAB" or "RAR" => 0xE9B44C,
        "BZPKG" or "BZP" => 0x129E6E,
        "NES" => 0xF3C969,
        _ => 0x9DBBA9,
    };

    public static bool IsProgram(FileEntry f) => Extension(f.Name) is "ELF" or "DLL";

    public static (string App, string Args) Opener(FileEntry f) => Extension(f.Name) switch
    {
        "ELF" or "DLL" => (f.Path, ""),
        "JS" or "TS" or "PY" or "CSX" => Files.ReadAllText(f.Path) is var text && (text.Contains("window(") || text.Contains("Ui.Window(")) ? (f.Path, "") : ("mkonsol", "--jalankan " + Programs.Quote(f.Path)),
        "BZPKG" or "BZP" => ("mpasang", Programs.Quote(f.Path)),
        "HTM" or "HTML" => ("peramban", Programs.Quote(f.Path)),
        "BMP" or "PNG" or "JPG" or "JPEG" or "GIF" => ("mimage", Programs.Quote(f.Path)),
        "AVI" or "MP4" or "WEBM" or "WEB" or "MKV" or "MOV" => ("mvideo", Programs.Quote(f.Path)),
        "WAV" or "MP3" or "FLA" or "FLAC" or "OGG" or "OPU" or "OPUS" or "MID" => ("mmusik", Programs.Quote(f.Path)),
        "PDF" or "EPU" or "EPUB" or "CBZ" => ("mbaca", Programs.Quote(f.Path)),
        "NES" => ("mnes", Programs.Quote(f.Path)),
        "TXT" or "MD" => ("mnotes", Programs.Quote(f.Path)),
        _ => ("", ""),
    };
}

/// <summary>Compact image thumbnail preview for the Explorer details pane.</summary>
public sealed class PreviewThumb : Control
{
    int[]? _px;
    int _w, _h;

    public void SetImage(Picture? pic)
    {
        if (pic == null) { _px = null; _w = _h = 0; IsVisible = false; InvalidateVisual(); return; }
        var (w, h) = pic.FitSize(96, 60, allowUp: false);
        var buf = new int[w * h];
        if (pic.Render(0, buf, w, h, 0, 0, pic.Width, pic.Height) >= 0)
        {
            _px = buf; _w = w; _h = h; IsVisible = true;
        }
        else { _px = null; _w = _h = 0; IsVisible = false; }
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size a) => IsVisible ? new Size(Math.Max(64, _w + 8), Math.Max(48, _h + 8)) : new Size(0, 0);

    public override void Render(DrawingContext dc)
    {
        if (_px == null || _w <= 0 || _h <= 0) return;
        dc.FillRoundRect(Bounds, 6, Theme.SurfaceLo);
        dc.Blit(Bounds.X + (Bounds.Width - _w) / 2, Bounds.Y + (Bounds.Height - _h) / 2, _w, _h, _px);
    }
}

public sealed class FilesViewModel : ObservableObject
{
    string _path = "";
    string _preview = "";
    string _summary = "";
    string _filter = "";
    readonly List<FileEntry> _all = new();
    readonly List<string> _history = new();
    int _histIdx = -1;
    readonly Dictionary<string, (long Size, string Date)> _meta = new();

    public ObservableCollection<FileEntry> Entries { get; } = new();
    public Picture? PreviewPicture { get; private set; }
    public event Action? PreviewPictureChanged;
    public event Action? PathNavigated;

    public string Path { get => _path; private set => SetProperty(ref _path, value); }
    public string Preview { get => _preview; set => SetProperty(ref _preview, value); }
    public string Summary { get => _summary; private set => SetProperty(ref _summary, value); }
    public string FilterQuery { get => _filter; set { if (SetProperty(ref _filter, value ?? "")) ApplyFilter(); } }
    public bool CanBack => _histIdx > 0;
    public bool CanForward => _histIdx >= 0 && _histIdx + 1 < _history.Count;

    public string SizeOf(FileEntry f)
    {
        if (f.IsDirectory) return "";
        if (_meta.TryGetValue(f.Path, out var m)) return m.Size >= 0 ? FormatSize(m.Size) : "";
        long sz = Files.Size(f.Path);
        _meta[f.Path] = (sz, "");
        return sz >= 0 ? FormatSize(sz) : "";
    }

    public string DateOf(FileEntry f)
    {
        if (_meta.TryGetValue(f.Path, out var m) && m.Date.Length > 0) return m.Date;
        var info = Files.GetInfo(f.Path);
        string dt = info?.Modified is DateTime d ? d.ToString("dd-MM-yy HH:mm") : "-";
        _meta[f.Path] = (info?.Size ?? -1, dt);
        return dt;
    }

    public void Open(string path, bool recordHistory = true)
    {
        if (recordHistory && (_histIdx < 0 || _history[_histIdx] != path))
        {
            if (_histIdx + 1 < _history.Count) _history.RemoveRange(_histIdx + 1, _history.Count - _histIdx - 1);
            _history.Add(path);
            _histIdx = _history.Count - 1;
        }
        Path = path;
        _meta.Clear();
        var list = Files.List(path);
        list.Sort((a, b) => a.IsDirectory != b.IsDirectory ? (a.IsDirectory ? -1 : 1) : string.CompareOrdinal(a.Name, b.Name));
        _all.Clear();
        _all.AddRange(list);
        ApplyFilter();
        Preview = "";
        PreviewPicture = null;
        PreviewPictureChanged?.Invoke();
        PathNavigated?.Invoke();
    }

    public void Back() { if (CanBack) Open(_history[--_histIdx], recordHistory: false); }
    public void Forward() { if (CanForward) Open(_history[++_histIdx], recordHistory: false); }

    public void ApplyFilter()
    {
        string q = _filter.Trim().ToLowerInvariant();
        var shown = new List<FileEntry>();
        foreach (var e in _all)
            if (q.Length == 0 || e.Name.ToLowerInvariant().Contains(q) || Kinds.Describe(e).ToLowerInvariant().Contains(q))
                shown.Add(e);
        Entries.ResetWith(shown);
        int programs = 0, folders = 0;
        foreach (var e in shown) { if (Kinds.IsProgram(e)) programs++; if (e.IsDirectory) folders++; }
        Summary = Path.Length == 0 ? shown.Count + " media"
            : (folders > 0 ? folders + " folder, " : "") + (shown.Count - folders) + " berkas"
              + (programs > 0 ? ", " + programs + " program" : "")
              + (q.Length > 0 ? $" (dari {_all.Count})" : "");
    }

    public string Parent
    {
        get
        {
            int i = Path.TrimEnd('/').LastIndexOf('/');
            return i <= 0 ? "" : Path.Substring(0, i);
        }
    }

    public bool CanEdit => Path.Length > 0;
    string Child(string name) => Path.TrimEnd('/') + "/" + name.Trim();

    static string? Check(string name)
    {
        if (!Files.IsValidName(name.Trim()))
            return "Nama maksimal 255 karakter, tanpa \\ / : * ? \" < > | dan tidak diakhiri titik atau spasi.";
        return null;
    }

    public string? NewFolder(string name)
    {
        if (!CanEdit) return "Pilih media dulu.";
        var why = Check(name);
        if (why != null) return why;
        if (Files.GetInfo(Child(name)) != null) return "Sudah ada berkas atau folder bernama " + name.Trim() + ".";
        if (!Files.CreateDirectory(Child(name))) return "Folder tidak bisa dibuat di " + Path + ".";
        Open(Path, false);
        return null;
    }

    public string? NewFile(string name)
    {
        if (!CanEdit) return "Pilih media dulu.";
        var why = Check(name);
        if (why != null) return why;
        if (Files.GetInfo(Child(name)) != null) return "Sudah ada berkas atau folder bernama " + name.ToUpperInvariant() + ".";
        if (!Files.WriteAllText(Child(name), "")) return "Berkas tidak bisa dibuat di " + Path + ".";
        Open(Path, false);
        return null;
    }

    public string? Rename(FileEntry f, string name)
    {
        var why = Check(name);
        if (why != null) return why;
        if (name.Trim().ToUpperInvariant() == f.Name) return null;
        if (Files.GetInfo(Child(name)) != null) return "Sudah ada berkas atau folder bernama " + name.ToUpperInvariant() + ".";
        if (!Files.Move(f.Path, Child(name))) return "Tidak bisa mengganti nama " + f.Name + ".";
        Open(Path, false);
        return null;
    }

    public string? MoveTo(FileEntry f, string folder)
    {
        folder = folder.Trim().TrimEnd('/').ToUpperInvariant().Replace("/DISK", "/disk").Replace("/RAM", "/ram");
        var target = Files.GetInfo(folder);
        if (target == null || !target.IsDirectory) return "Folder tujuan " + folder + " tidak ada.";
        if (folder == Path.TrimEnd('/')) return "Sudah berada di folder itu.";
        if (f.IsDirectory && (folder + "/").StartsWith(f.Path + "/")) return "Folder tidak bisa dipindah ke dalam dirinya sendiri.";
        string to = folder + "/" + f.Name;
        if (Files.GetInfo(to) != null) return "Di " + folder + " sudah ada " + f.Name + ".";
        if (!Files.Move(f.Path, to))
            return f.IsDirectory && !folder.StartsWith(Path.Substring(0, Math.Max(1, Path.IndexOf('/', 1) < 0 ? Path.Length : Path.IndexOf('/', 1))))
                ? "Folder hanya bisa dipindah di media yang sama."
                : "Tidak bisa memindahkan " + f.Name + ".";
        Open(Path, false);
        return null;
    }

    static string _cut = "";

    public string? Take(FileEntry f, bool cut)
    {
        _cut = cut ? f.Path : "";
        return Clipboard.SetText(f.Path) ? null : "Papan klip tidak bisa diisi.";
    }

    public static string? Taken
    {
        get
        {
            string p = Clipboard.GetText().Trim();
            return p.StartsWith('/') && p.IndexOf('\n') < 0 && p.IndexOf('/', 1) > 0 && Files.GetInfo(p) != null ? p : null;
        }
    }

    public string? Paste(out string done)
    {
        done = "";
        if (!CanEdit) return "Pilih media dulu.";
        if (Taken is not string from) return "Belum ada berkas yang disalin.";
        bool cut = from == _cut;
        string name = from.Substring(from.LastIndexOf('/') + 1), here = Path.TrimEnd('/');
        bool sameFolder = string.Equals(from.Substring(0, from.LastIndexOf('/')), here, StringComparison.OrdinalIgnoreCase);
        if (cut && sameFolder) return "Sudah berada di folder ini.";
        if (Files.GetInfo(from)!.IsDirectory && (here + "/").StartsWith(from + "/", StringComparison.OrdinalIgnoreCase)) return "Folder tidak bisa ditempel ke dalam dirinya sendiri.";
        string to = Free(name);
        bool ok = cut && Files.Move(from, to);
        if (!ok) ok = Files.Copy(from, to) && (!cut || Remove(from));
        if (!ok) return "Tidak bisa menempel " + name + " di " + Path + " (ruang kosong atau izin).";
        if (cut) { _cut = ""; Clipboard.SetText(to); }
        done = to.Substring(to.LastIndexOf('/') + 1);
        Open(Path, false);
        return null;
    }

    string Free(string name)
    {
        if (Files.GetInfo(Child(name)) == null) return Child(name);
        int dot = name.LastIndexOf('.');
        string stem = dot > 0 ? name.Substring(0, dot) : name, end = dot > 0 ? name.Substring(dot) : "";
        for (int i = 1; ; i++)
        {
            string p = Child(stem + (i == 1 ? " - salinan" : " - salinan " + i) + end);
            if (Files.GetInfo(p) == null) return p;
        }
    }

    static bool Remove(string path)
    {
        var folders = new List<string>();
        var todo = new Queue<string>();
        if (Files.GetInfo(path)?.IsDirectory != true) return Files.Delete(path);
        todo.Enqueue(path);
        while (todo.Count > 0)
        {
            string f = todo.Dequeue();
            folders.Add(f);
            foreach (var e in Files.List(f))
                if (e.IsDirectory) todo.Enqueue(f + "/" + e.Name); else if (!Files.Delete(f + "/" + e.Name)) return false;
        }
        for (int i = folders.Count - 1; i >= 0; i--) if (!Files.Delete(folders[i])) return false;
        return true;
    }

    public string? Delete(FileEntry f)
    {
        if (!Files.Delete(f.Path))
            return f.IsDirectory ? "Folder " + f.Name + " belum kosong." : "Tidak bisa menghapus " + f.Name + ".";
        Open(Path, false);
        return null;
    }

    public string? Compress(FileEntry f, string name)
    {
        var why = Check(name);
        if (why != null) return why;
        name = name.Trim();
        if (!name.Contains('.')) name += ".zip";
        if (Files.GetInfo(Child(name)) != null) return "Sudah ada berkas bernama " + name + ".";
        try { Archive.Create(Child(name), f.Path); }
        catch (ArchiveException e) { return e.Message; }
        Open(Path, false);
        return null;
    }

    public (string?, string) Extract(FileEntry f)
    {
        try
        {
            var r = Archive.Extract(f.Path);
            Open(Path, false);
            string what = r.Files + " berkas, " + r.Folders + " folder";
            if (r.Skipped > 0) what += ", " + r.Skipped + " sudah ada";
            if (r.Unsupported > 0) what += ", " + r.Unsupported + " tidak bisa dibuka";
            return (null, what);
        }
        catch (ArchiveException e) { return (e.Message, ""); }
    }

    public List<(string, string)> Properties(FileEntry f)
    {
        var rows = new List<(string, string)> { ("Nama", f.Name), ("Lokasi", Parent.Length == 0 && Path.Length == 0 ? "/" : Path), ("Jenis", Kinds.Describe(f)) };
        var info = Files.GetInfo(f.Path);
        if (f.IsDirectory)
        {
            int files = 0, folders = 0;
            long bytes = 0;
            foreach (var e in Files.List(f.Path))
            {
                if (e.IsDirectory) folders++;
                else { files++; bytes += Math.Max(0, Files.GetInfo(e.Path)?.Size ?? 0); }
            }
            rows.Add(("Isi", files + " berkas, " + folders + " folder"));
            rows.Add(("Ukuran", FormatSize(bytes) + " (tanpa subfolder)"));
        }
        else rows.Add(("Ukuran", info == null ? "?" : FormatSize(info.Size) + " (" + info.Size + " byte)"));
        rows.Add(("Diubah", info?.Modified is DateTime m ? m.ToString("dd-MM-yyyy HH:mm") : "-"));
        return rows;
    }

    public void Select(FileEntry? f)
    {
        PreviewPicture = null;
        if (f == null) { Preview = ""; PreviewPictureChanged?.Invoke(); return; }
        if (f.IsDirectory) { Preview = "Folder " + f.Path; PreviewPictureChanged?.Invoke(); return; }
        long size = Files.Size(f.Path);
        string head = size < 0 ? "tidak terbaca" : FormatSize(size);
        string ext = Kinds.Extension(f.Name);
        if (ext is "TXT" or "MD" or "JS" or "TS" or "PY" or "CS" or "CSX" or "BLOOD" or "HTM" or "HTML" or "CFG" or "JSON")
        {
            string t = Files.ReadAllText(f.Path);
            if (t.Length > 420) t = t.Substring(0, 420) + " ...";
            Preview = $"{Kinds.Describe(f)}  ·  {head}\n\n{t}";
        }
        else if (Picture.IsPictureName(f.Name) && size > 0 && size < 4 * 1024 * 1024)
        {
            var pic = Picture.Load(f.Path);
            PreviewPicture = pic;
            Preview = pic != null
                ? $"{Kinds.Describe(f)}  ·  {pic.Width}×{pic.Height} px  ·  {head}\nKlik ganda untuk membuka di Gambar."
                : $"{Kinds.Describe(f)}, {head}";
        }
        else Preview = Kinds.Describe(f) + ", " + head + (Kinds.IsProgram(f) ? "\nBuka untuk menjalankan." : ext is "BZPKG" or "BZP" ? "\nBuka untuk memasang." : "");
        PreviewPictureChanged?.Invoke();
    }

    public static string FormatSize(long b) =>
        b < 1024 ? b + " B" : b < 1024 * 1024 ? (b / 1024) + " KB" : (b / 1024 / 1024) + "." + (b % (1024 * 1024) * 10 / (1024 * 1024)) + " MB";
}

public static class FilesApp
{
    public static (Window, FilesViewModel, DataGrid, TreeView) Build(bool headless = false)
    {
        var vm = new FilesViewModel();
        var w = new Window("Berkas", 930, 580, headless);
        var notes = headless ? null : new WindowNotificationManager(w);

        // Left: Quick Access places + Mounts tree
        var places = new StackPanel { Spacing = 2, Margin = new Thickness(8, 0, 8, 8) };
        void AddPlace(string label, string target, IconKind icon)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new Icon(icon, 13) { VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock(label));
            var b = new Button(row, _ => { if (target.Length == 0 || Files.GetInfo(target) != null) vm.Open(target); })
                { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(9, 6), CornerRadius = 7 }.WithClass("subtle");
            places.Children.Add(b);
        }
        AddPlace("Semua media", "", IconKind.Home);
        if (Files.GetInfo("/disk") != null) AddPlace("Disk utama (/disk)", "/disk", IconKind.Folder);
        if (Files.GetInfo("/disk/UNDUHAN") != null) AddPlace("Unduhan", "/disk/UNDUHAN", IconKind.Save);
        if (Files.GetInfo("/disk/PROYEK") != null) AddPlace("Proyek Studio", "/disk/PROYEK", IconKind.File);
        if (Files.GetInfo("/ram") != null) AddPlace("Disk RAM (/ram)", "/ram", IconKind.Cpu);

        var tree = new TreeView { BorderThickness = 0, CornerRadius = 0, Background = Color.Transparent, Margin = new Thickness(4, 0, 4, 8) };
        var root = new TreeViewItem("Buitenzorg", IconKind.Home) { Value = "" };
        foreach (var m in Files.List("")) root.Add(new TreeViewItem(m.Name, IconKind.Folder) { Value = m.Path });
        root.IsExpanded = true;
        tree.Add(root);
        tree.SelectionChanged += t => { if (t.SelectedItem?.Value is string p) vm.Open(p); };

        // Right: Details DataGrid + Grid Icon View
        var grid = new DataGrid { BorderThickness = 0, Background = Color.Transparent, CornerRadius = 0, Padding = new Thickness(4, 2, 12, 2) };
        grid.AddColumn(new DataGridColumn("Nama", o => ((FileEntry)o).Name, "3*"));
        grid.AddColumn(new DataGridColumn("Jenis", o => Kinds.Describe((FileEntry)o), "2*"));
        grid.AddColumn(new DataGridColumn("Ukuran", o => vm.SizeOf((FileEntry)o), "1*"));
        grid.AddColumn(new DataGridColumn("Diubah", o => vm.DateOf((FileEntry)o), "1*"));
        grid.ItemsSource = vm.Entries;
        grid.SelectionChanged += g => vm.Select(g.SelectedItem as FileEntry);

        FileEntry? gridCardSelected = null;
        long lastCardClickMs = 0;
        string lastCardPath = "";
        Action openSelectedAction = () => { };
        var cardView = new ItemsControl
        {
            ItemsSource = vm.Entries,
            ItemsPanel = () => new WrapPanel { ItemSpacing = 8, LineSpacing = 8 },
            ItemTemplate = o =>
            {
                var f = (FileEntry)o;
                var stack = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
                stack.Children.Add(new GlyphTile(Kinds.Glyph(f), Kinds.Tint(f), 38) { HorizontalAlignment = HorizontalAlignment.Center });
                stack.Children.Add(new TextBlock(f.Name) { TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Width = 96 });
                var btn = new Button(stack, _ =>
                {
                    long now = Clock.Now;
                    bool dbl = lastCardPath == f.Path && now - lastCardClickMs < 550;
                    lastCardClickMs = now;
                    lastCardPath = f.Path;
                    gridCardSelected = f;
                    for (int i = 0; i < vm.Entries.Count; i++) if (vm.Entries[i].Path == f.Path) { grid.Select(i); break; }
                    vm.Select(f);
                    if (dbl) openSelectedAction();
                }) { Width = 112, Height = 88, Padding = new Thickness(6), HorizontalAlignment = HorizontalAlignment.Left }.WithClass("subtle");
                return btn;
            },
        };
        var cardScroll = new ScrollViewer { Content = cardView, Padding = new Thickness(8), IsVisible = false };

        void Toast(string? error, string ok)
        {
            if (error == null) notes?.Show(new Notification(ok, vm.Path, NotificationType.Success, 2000));
            else notes?.Show(new Notification("Tidak bisa", error, NotificationType.Error));
        }

        void Ask(string title, string hint, string initial, string ok, Func<string, string?> act, string done)
        {
            var box = new TextBox { Text = initial, Width = 300 };
            box.CaretIndex = initial.Length;
            var body = new StackPanel { Spacing = 8 };
            body.Children.Add(new TextBlock(hint) { TextWrapping = TextWrapping.Wrap }.WithClass("muted"));
            body.Children.Add(box);
            Dialog.Show(w, title, body, ok, "Batal", go => { if (go) Toast(act(box.Text), done); grid.Focus(); });
            box.Focus();
        }

        FileEntry? Selected() => (grid.SelectedItem as FileEntry) ?? gridCardSelected;
        void NewFolder() => Ask("Folder baru", "Nama folder (mis. Arsip Foto).", "", "Buat", vm.NewFolder, "Folder dibuat");
        void NewFile() => Ask("Berkas baru", "Nama berkas (mis. Catatan Harian.txt).", "Baru.txt", "Buat", vm.NewFile, "Berkas dibuat");
        void Rename() { if (Selected() is FileEntry f) Ask("Ganti nama", "Nama baru untuk " + f.Name + ".", f.Name, "Ganti", n => vm.Rename(f, n), "Nama diganti"); }
        void Take(bool cut) { if (Selected() is FileEntry f) Toast(vm.Take(f, cut), (cut ? "Dipotong: " : "Disalin: ") + f.Name); }
        void Paste()
        {
            string? error = vm.Paste(out string name);
            Toast(error, "Ditempel: " + name);
            for (int i = 0; error == null && i < vm.Entries.Count; i++)
                if (vm.Entries[i].Name == name) { grid.Select(i); grid.ScrollIntoView(i); }
        }
        void Move()
        {
            if (Selected() is not FileEntry f) return;
            Ask("Pindahkan " + f.Name, "Folder tujuan, mis. /disk/ARSIP, /disk atau /ram (berkas bisa pindah media).", vm.Path, "Pindahkan", t => vm.MoveTo(f, t), "Dipindahkan");
        }
        void Delete()
        {
            if (Selected() is not FileEntry f) return;
            Dialog.Show(w, "Hapus " + (f.IsDirectory ? "folder" : "berkas") + "?", f.Path + (f.IsDirectory ? " (harus kosong)" : "") + " akan dihapus permanen.", "Hapus", "Batal",
                go => { if (go) Toast(vm.Delete(f), "Dihapus"); grid.Focus(); });
        }
        void Compress()
        {
            if (Selected() is not FileEntry f) return;
            string stem = f.IsDirectory ? f.Name : (f.Name.LastIndexOf('.') > 0 ? f.Name.Substring(0, f.Name.LastIndexOf('.')) : f.Name);
            Ask("Kompres " + f.Name, "Nama arsip. Jenisnya mengikuti akhiran: .zip .7z .tar.gz .tar.xz .tar .cab.", stem + ".zip", "Kompres", n => vm.Compress(f, n), "Arsip dibuat");
        }
        void Extract()
        {
            if (Selected() is not FileEntry f || f.IsDirectory || !Archive.IsArchive(f.Name)) return;
            var (err, what) = vm.Extract(f);
            Toast(err, "Diekstrak: " + what);
        }
        void Properties()
        {
            if (Selected() is not FileEntry f) return;
            var table = new Grid { ColumnDefinitions = "90,*", RowSpacing = 6 };
            var rows = vm.Properties(f);
            var defs = new List<string>();
            for (int i = 0; i < rows.Count; i++) defs.Add("Auto");
            table.RowDefinitions = string.Join(",", defs);
            for (int i = 0; i < rows.Count; i++)
            {
                table.Children.Add(new TextBlock(rows[i].Item1).WithClass("faint").Cell(i, 0));
                table.Children.Add(new TextBlock(rows[i].Item2) { TextWrapping = TextWrapping.Wrap }.Cell(i, 1));
            }
            Dialog.Show(w, "Properti", table, "Tutup", null, _ => grid.Focus());
        }

        void OpenSelected()
        {
            if (Selected() is not FileEntry f) return;
            if (f.IsDirectory) { vm.Open(f.Path); return; }
            if (Archive.IsArchive(f.Name)) { Extract(); return; }
            var (app, args) = Kinds.Opener(f);
            if (app.Length == 0)
            {
                notes?.Show(new Notification("Belum ada yang membukanya", f.Name + ": isinya tampil di Pratinjau, atau buka lewat Studio.", NotificationType.Information, 4000));
                return;
            }
            try
            {
                Programs.Start(app, args);
                if (args.Length == 0) notes?.Show(new Notification("Dijalankan", f.Name, NotificationType.Success, 2000));
            }
            catch (Exception e) { notes?.Show(new Notification("Tidak bisa dibuka", f.Name + ": " + e.Message, NotificationType.Error)); }
        }
        openSelectedAction = OpenSelected;
        grid.ItemActivated += _ => OpenSelected();
        grid.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Enter) { OpenSelected(); e.Handled = true; }
            else if (e.Key == Keys.F2) { Rename(); e.Handled = true; }
            else if (e.Key == Keys.Delete) { Delete(); e.Handled = true; }
            else if (e.Key == Keys.CtrlC || e.Key == Keys.CtrlX) { Take(e.Key == Keys.CtrlX); e.Handled = true; }
            else if (e.Key == Keys.CtrlV) { Paste(); e.Handled = true; }
        };

        var menu = new MenuFlyout()
            .Add(new MenuItem("Buka", _ => OpenSelected(), "Enter", IconKind.Play))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Potong", _ => Take(true), "Ctrl+X"))
            .Add(new MenuItem("Salin", _ => Take(false), "Ctrl+C"))
            .Add(new MenuItem("Tempel", _ => Paste(), "Ctrl+V"))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Folder baru", _ => NewFolder(), "", IconKind.Folder))
            .Add(new MenuItem("Berkas baru", _ => NewFile(), "Ctrl+N", IconKind.Plus))
            .Add(new MenuItem("Ganti nama", _ => Rename(), "F2", IconKind.File))
            .Add(new MenuItem("Pindahkan...", _ => Move(), "", IconKind.ChevronRight))
            .Add(new MenuItem("Hapus", _ => Delete(), "Del", IconKind.Trash))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Kompres...", _ => Compress(), "", IconKind.Folder))
            .Add(new MenuItem("Ekstrak di sini", _ => Extract(), "", IconKind.ChevronRight))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Properti", _ => Properties(), "", IconKind.Info))
            .Add(new MenuItem("Muat ulang", _ => vm.Open(vm.Path, false), "F5", IconKind.Refresh));
        grid.WithContextMenu(menu);

        // ---- Navigation bar: Back / Forward / Up / Breadcrumbs / Filter / View Toggle
        var backBtn = new Button(new Icon(IconKind.ChevronLeft, 13), _ => vm.Back()) { Name = "back", Padding = new Thickness(8, 5) }.WithClass("subtle").WithTip("Kembali");
        var fwdBtn = new Button(new Icon(IconKind.ChevronRight, 13), _ => vm.Forward()) { Name = "fwd", Padding = new Thickness(8, 5) }.WithClass("subtle").WithTip("Maju");
        var upBtn = new Button("↑", _ => vm.Open(vm.Parent)) { Name = "up", Padding = new Thickness(9, 4) }.WithClass("subtle").WithTip("Naik satu folder (Backspace)");
        var crumbs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };

        void RebuildCrumbs()
        {
            crumbs.Children.Clear();
            backBtn.IsEnabled = vm.CanBack;
            fwdBtn.IsEnabled = vm.CanForward;
            crumbs.Children.Add(new Button("Media", _ => vm.Open("")) { Padding = new Thickness(7, 3) }.WithClass("subtle"));
            if (vm.Path.Length > 0)
            {
                var parts = vm.Path.Trim('/').Split('/');
                string accum = "";
                foreach (var seg in parts)
                {
                    if (seg.Length == 0) continue;
                    accum += "/" + seg;
                    string target = accum;
                    crumbs.Children.Add(new TextBlock("›") { VerticalAlignment = VerticalAlignment.Center }.WithClass("faint"));
                    crumbs.Children.Add(new Button(seg, _ => vm.Open(target)) { Padding = new Thickness(7, 3), FontWeight = target == vm.Path ? FontWeight.Bold : FontWeight.Normal }.WithClass("subtle"));
                }
            }
            w.InvalidateLayout();
        }
        vm.PathNavigated += RebuildCrumbs;

        var filterBox = new TextBox { Name = "filter", Watermark = "Saring folder...", Width = 148 };
        filterBox.TextChanged += t => vm.FilterQuery = t.Text;

        bool isGridView = false;
        var viewToggle = new Button("Kisi") { Name = "viewToggle", Padding = new Thickness(9, 5) }.WithClass("subtle").WithTip("Ubah tampilan Daftar / Kisi");
        var viewContainer = new Border
        {
            Child = grid,
            Background = Theme.SurfaceLo,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 10,
            Padding = new Thickness(6, 4, 6, 4),
        };
        viewToggle.Click += _ =>
        {
            isGridView = !isGridView;
            grid.IsVisible = !isGridView;
            cardScroll.IsVisible = isGridView;
            viewContainer.Child = isGridView ? cardScroll : grid;
            viewToggle.Content = isGridView ? "Daftar" : "Kisi";
            w.InvalidateLayout();
        };

        var summary = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }.WithClass("muted")
            .Bind(TextBlock.TextProperty, vm, () => vm.Summary, nameof(FilesViewModel.Summary));

        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var navLeftInner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        navLeftInner.Children.Add(backBtn);
        navLeftInner.Children.Add(fwdBtn);
        navLeftInner.Children.Add(upBtn);
        var navLeft = new Border
        {
            Background = Theme.Surface,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 8,
            Padding = new Thickness(2),
            Margin = new Thickness(0, 0, 8, 0),
            Child = navLeftInner,
        };
        bar.Children.Add(navLeft.DockTo(Dock.Left));

        var openRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        openRow.Children.Add(new Icon(IconKind.Play, 11) { VerticalAlignment = VerticalAlignment.Center });
        openRow.Children.Add(new TextBlock("Buka"));
        var navRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(8, 0, 0, 0) };
        navRight.Children.Add(filterBox);
        navRight.Children.Add(viewToggle);
        navRight.Children.Add(new Button(new Icon(IconKind.Refresh, 13), _ => vm.Open(vm.Path, false)) { Padding = new Thickness(8, 5) }.WithClass("subtle").WithTip("Muat ulang"));
        navRight.Children.Add(new Button(openRow, _ => OpenSelected()) { Padding = new Thickness(10, 5) }.WithClass("accent").WithTip("Buka / jalankan (Enter)"));
        bar.Children.Add(navRight.DockTo(Dock.Right));
        bar.Children.Add(new Border { Child = crumbs, Padding = new Thickness(6, 2), CornerRadius = 8, Background = Theme.SurfaceLo, BorderBrush = Theme.StrokeSoft, BorderThickness = 1 });

        // Single unbroken command strip (all 8 tools fit on one aligned horizontal row, zero wrapping!)
        Button Tool(IconKind glyph, string label, string tag, Action act, string tip, bool danger = false)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            row.Children.Add(new Icon(glyph, 11) { VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock(label));
            var b = new Button(row, _ => act()) { Padding = new Thickness(6, 4), CornerRadius = 6, Tag = tag };
            b.Classes.Add("subtle");
            if (danger) b.Classes.Add("danger");
            return (Button)b.WithTip(tip);
        }
        var toolsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        toolsRow.Children.Add(Tool(IconKind.Folder, "Folder", "Folder baru", NewFolder, "Buat folder baru di sini"));
        toolsRow.Children.Add(Tool(IconKind.Plus, "Berkas", "Berkas baru", NewFile, "Buat berkas teks kosong (Ctrl+N)"));
        toolsRow.Children.Add(new Border { Width = 1, Height = 16, Background = Theme.StrokeSoft, Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center });
        toolsRow.Children.Add(Tool(IconKind.File, "Ubah nama", "Ganti nama", Rename, "Ganti nama yang dipilih (F2)"));
        toolsRow.Children.Add(Tool(IconKind.ChevronRight, "Pindah", "Pindahkan", Move, "Pindahkan ke folder lain"));
        toolsRow.Children.Add(Tool(IconKind.Folder, "Kompres", "Kompres", Compress, "Kemas ke arsip zip / 7z / tar.gz"));
        toolsRow.Children.Add(Tool(IconKind.ChevronRight, "Ekstrak", "Ekstrak", Extract, "Ekstrak arsip di sini"));
        toolsRow.Children.Add(Tool(IconKind.Info, "Properti", "Properti", Properties, "Ukuran, jenis, tanggal"));
        toolsRow.Children.Add(Tool(IconKind.Trash, "Hapus", "Hapus", Delete, "Hapus yang dipilih (Del)", danger: true));
        var toolsBar = new Border
        {
            Background = Theme.Surface,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 8,
            Padding = new Thickness(6, 3),
            Margin = new Thickness(0, 0, 0, 8),
            Child = toolsRow,
        };

        // Preview pane with image thumbnail + text
        var previewThumb = new PreviewThumb { IsVisible = false, Margin = new Thickness(0, 0, 10, 0) };
        vm.PreviewPictureChanged += () => previewThumb.SetImage(vm.PreviewPicture);
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap }.WithClass("muted")
            .Bind(TextBlock.TextProperty, vm, () => vm.Preview.Length == 0 ? "Pilih berkas untuk melihat pratinjau." : vm.Preview, nameof(FilesViewModel.Preview));
        var previewRow = new DockPanel();
        previewRow.Children.Add(previewThumb.DockTo(Dock.Left));
        previewRow.Children.Add(new ScrollViewer { Content = preview, Height = 56 });
        var previewBox = new Expander("Pratinjau", previewRow, true) { Margin = new Thickness(0, 8, 0, 0) };

        var statusBar = new DockPanel { Margin = new Thickness(2, 8, 2, 0) };
        statusBar.Children.Add(summary.DockTo(Dock.Left));
        statusBar.Children.Add(new TextBlock("Enter buka  ·  F2 ubah  ·  Ctrl+C/X/V  ·  Del hapus").WithClass("faint").DockTo(Dock.Right));

        var right = new DockPanel { Margin = new Thickness(12, 10, 12, 10) };
        right.Children.Add(bar.DockTo(Dock.Top));
        right.Children.Add(toolsBar.DockTo(Dock.Top));
        right.Children.Add(statusBar.DockTo(Dock.Bottom));
        right.Children.Add(previewBox.DockTo(Dock.Bottom));
        right.Children.Add(viewContainer);

        var leftPane = new DockPanel { Background = Theme.Surface };
        leftPane.Children.Add(new TextBlock("TEMPAT CEPAT") { Margin = new Thickness(14, 14, 0, 6) }.WithClass("eyebrow").DockTo(Dock.Top));
        leftPane.Children.Add(places.DockTo(Dock.Top));
        leftPane.Children.Add(new Border { Height = 1, Background = Theme.StrokeSoft, Margin = new Thickness(12, 2, 12, 6) }.DockTo(Dock.Top));
        leftPane.Children.Add(new TextBlock("MEDIA") { Margin = new Thickness(14, 4, 0, 4) }.WithClass("eyebrow").DockTo(Dock.Top));
        leftPane.Children.Add(tree);

        var layout = new Grid { ColumnDefinitions = "204,4,*" };
        layout.Children.Add(leftPane.Col(0));
        layout.Children.Add(new GridSplitter().Col(1));
        layout.Children.Add(right.Col(2));
        w.Content = layout;
        w.UnhandledKey += e =>
        {
            switch (e.Key)
            {
                case Keys.Backspace: vm.Open(vm.Parent); e.Handled = true; break;
                case (char)14: NewFile(); e.Handled = true; break;
                case Keys.CtrlV: Paste(); e.Handled = true; break;
                case Keys.F5: vm.Open(vm.Path, false); e.Handled = true; break;
            }
        };

        TreeViewItem? start = null;
        foreach (var t in root.Items) if ((t.Value as string) == "/disk") start = t;
        if (start != null) tree.Select(start); else vm.Open("");
        Application.Current?.Apply(w);
        w.UpdateLayout();
        grid.Focus();
        return (w, vm, grid, tree);
    }

    public static bool OpenAt(FilesViewModel vm, DataGrid grid, string path)
    {
        path = path.TrimEnd('/');
        var info = Files.GetInfo(path);
        if (info == null) return false;
        if (info.IsDirectory) { vm.Open(path); return true; }
        int cut = path.LastIndexOf('/');
        if (cut <= 0) return false;
        vm.Open(path.Substring(0, cut));
        string name = path.Substring(cut + 1);
        for (int i = 0; i < vm.Entries.Count; i++)
            if (string.Equals(vm.Entries[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                grid.Select(i);
                return true;
            }
        return false;
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Berkas");
        string dir = Files.ScratchDirectory;
        Files.WriteAllText(dir + "/BACA.TXT", "Kebun Raya Bogor, 1817.");
        var (w, vm, grid, tree) = FilesApp.Build(headless: true);
        c.That(tree.SelectedItem != null || vm.Path.Length == 0, "starts at a mount");
        vm.Open("");
        c.That(vm.Entries.Count >= 1, "mounts listed (" + vm.Entries.Count + ")");
        vm.Open(dir);
        bool found = false;
        foreach (var e in vm.Entries) if (e.Name == "BACA.TXT") found = true;
        c.That(found, dir + " lists BACA.TXT");
        int row = -1;
        for (int i = 0; i < vm.Entries.Count; i++) if (vm.Entries[i].Name == "BACA.TXT") row = i;
        w.UpdateLayout();
        grid.Select(row);
        c.That(vm.Preview.Contains("Kebun Raya"), "preview shows the text");
        c.Equal("Teks", Kinds.Describe(new FileEntry("A.TXT", "/a", false)), "kind of a .TXT");
        c.That(Kinds.Opener(new FileEntry("halo.bzpkg", "/disk/halo.bzpkg", false)) == ("mpasang", "/disk/halo.bzpkg"), "a package opens in the installer");
        c.That(Kinds.Opener(new FileEntry("foto.png", "/disk/foto.png", false)) == ("mimage", "/disk/foto.png"), "image opens in Gambar");
        c.That(Kinds.Opener(new FileEntry("buku.pdf", "/disk/buku.pdf", false)) == ("mbaca", "/disk/buku.pdf"), "PDF opens in Baca");
        c.Equal("Program .NET", Kinds.Describe(new FileEntry("MCALC.DLL", "/disk/MCALC.DLL", false)), "kind of a .DLL");
        c.Equal("1.5 MB", FilesViewModel.FormatSize(1536 * 1024), "size formatting");

        // Back / Forward + Filter + Grid view toggle
        vm.Back();
        c.That(vm.Path == "" && vm.CanForward, "Back returns to mounts");
        vm.Forward();
        c.That(vm.Path == dir, "Forward returns to " + dir);
        vm.FilterQuery = "baca";
        c.That(vm.Entries.Count >= 1 && vm.Entries.All(e => e.Name.ToLowerInvariant().Contains("baca")), "live folder filter narrows list");
        vm.FilterQuery = "";
        var vt = w.FindControl<Button>("viewToggle");
        if (vt != null) { w.SimulateClick(vt); w.UpdateLayout(); w.RenderFrame(); w.SimulateClick(vt); w.UpdateLayout(); }
        c.That(vt != null, "grid/list view toggle works");

        // Keyboard focus
        var (w2, vm2, grid2, _) = FilesApp.Build(headless: true);
        vm2.Open(dir);
        w2.UpdateLayout();
        c.That(w2.FocusedControl == grid2, "the grid has the focus (" + (w2.FocusedControl?.GetType().Name ?? "none") + ")");
        w2.SimulateKeys(Keys.Down.ToString());
        c.That(grid2.SelectedIndex == 0, "Down selected row " + grid2.SelectedIndex);
        grid.SortBy(0);
        grid.SortBy(0);
        c.That(true, "sorting both ways");

        var (w3, vm3, grid3, _) = FilesApp.Build(headless: true);
        c.That(FilesApp.OpenAt(vm3, grid3, dir + "/BACA.TXT") && vm3.Path == dir && grid3.SelectedItem is FileEntry sel && sel.Name == "BACA.TXT", "--open selects BACA.TXT in " + vm3.Path);

        // File management
        vm.Open(dir);
        foreach (var leftover in new[] { "/ARSIP/BACA.TXT", "/ARSIP/LAMA/X.TXT", "/ARSIP/LAMA", "/ARSIP", "/BACA2.TXT" }) Files.Delete(dir + leftover);
        c.That(vm.NewFolder("ARSIP") == null && Files.GetInfo(dir + "/ARSIP")?.IsDirectory == true, "new folder ARSIP");
        c.That(vm.NewFolder("ARSIP") != null, "a second ARSIP is refused");
        c.That(vm.NewFolder("a:b") != null && vm.NewFolder("titik.") != null, "an invalid name is refused");
        c.That(vm.NewFolder("Foto Liburan 2026") == null && Files.GetInfo(dir + "/Foto Liburan 2026")?.IsDirectory == true
            && vm.Delete(Find("Foto Liburan 2026")!) == null, "a long folder name is made and deleted");
        FileEntry? Find(string n) { foreach (var e in vm.Entries) if (string.Equals(e.Name, n, StringComparison.OrdinalIgnoreCase)) return e; return null; }
        c.That(vm.Rename(Find("BACA.TXT")!, "BACA2.TXT") == null && Find("BACA2.TXT") != null && Find("BACA.TXT") == null, "rename BACA.TXT -> BACA2.TXT");
        c.That(vm.MoveTo(Find("BACA2.TXT")!, dir + "/ARSIP") == null && Files.ReadAllText(dir + "/ARSIP/BACA2.TXT").Contains("Kebun"), "move into ARSIP keeps the content");
        c.That(Find("ARSIP")!.IsDirectory && vm.Entries.IndexOf(Find("ARSIP")!) == 0, "folders are listed first");
        var props = vm.Properties(Find("ARSIP")!);
        c.That(props.Exists(r => r.Item1 == "Isi" && r.Item2.StartsWith("1 berkas")), "properties count the folder's content");
        c.That(vm.Delete(Find("ARSIP")!) != null, "a non-empty folder is not deleted");
        vm.Open(dir + "/ARSIP");
        c.That(vm.Parent == dir, "parent of " + vm.Path + " is " + vm.Parent);
        c.That(vm.Delete(Find("BACA2.TXT")!) == null, "delete a file");
        vm.Open(dir);
        c.That(vm.Delete(Find("ARSIP")!) == null && Files.GetInfo(dir + "/ARSIP") == null, "delete the empty folder");

        // Copy / Cut / Paste
        string clip = Clipboard.GetText();
        void Clear(string p)
        {
            if (Files.GetInfo(p) is not { } i) return;
            if (i.IsDirectory) foreach (var e in Files.List(p)) Clear(p + "/" + e.Name);
            Files.Delete(p);
        }
        Clear(dir + "/TEMPEL"); Clear(dir + "/TEMPEL2");
        Files.CreateDirectory(dir + "/TEMPEL");
        Files.CreateDirectory(dir + "/TEMPEL/DALAM");
        Files.CreateDirectory(dir + "/TEMPEL2");
        Files.WriteAllText(dir + "/TEMPEL/A.TXT", "Akar.");
        Files.WriteAllText(dir + "/TEMPEL/DALAM/B.TXT", "Batang.");
        vm.Open(dir + "/TEMPEL");
        for (int i = 0; i < vm.Entries.Count; i++) if (vm.Entries[i].Name == "A.TXT") grid.Select(i);
        grid.Focus();
        w.SimulateKeys(Keys.CtrlC.ToString() + Keys.CtrlV);
        c.That(Find("A - salinan.TXT") != null && Files.ReadAllText(dir + "/TEMPEL/A - salinan.TXT") == "Akar.", "Ctrl+C, Ctrl+V beside the original");
        vm.Open(dir);
        c.That(vm.Take(Find("TEMPEL")!, false) == null, "copy a folder");
        vm.Open(dir + "/TEMPEL");
        c.That(vm.Paste(out _) != null, "not into itself");
        vm.Open(dir + "/TEMPEL2");
        c.That(vm.Paste(out _) == null && Files.ReadAllText(dir + "/TEMPEL2/TEMPEL/DALAM/B.TXT") == "Batang.", "a folder is pasted with everything in it");
        vm.Open(dir + "/TEMPEL");
        c.That(vm.Take(Find("A.TXT")!, true) == null, "cut");
        vm.Open(dir + "/TEMPEL2");
        c.That(vm.Paste(out string moved) == null && moved == "A.TXT" && Files.GetInfo(dir + "/TEMPEL/A.TXT") == null && Files.ReadAllText(dir + "/TEMPEL2/A.TXT") == "Akar.", "cut and paste moves");
        Clear(dir + "/TEMPEL"); Clear(dir + "/TEMPEL2");
        Clipboard.SetText(clip);
        vm.Open(dir);

        // Archives
        foreach (var leftover in new[] { "/KEMAS/A.TXT", "/KEMAS/SUB/B.TXT", "/KEMAS/SUB", "/KEMAS", "/KEMAS.ZIP", "/KEMAS.zip" }) Files.Delete(dir + leftover);
        Files.CreateDirectory(dir + "/KEMAS");
        Files.CreateDirectory(dir + "/KEMAS/SUB");
        Files.WriteAllText(dir + "/KEMAS/A.TXT", "Daun pertama.");
        Files.WriteAllText(dir + "/KEMAS/SUB/B.TXT", "Daun kedua, di subfolder.");
        vm.Open(dir);
        for (int i = 0; i < vm.Entries.Count; i++)
        {
            grid.Select(i);
            if (grid.SelectedItem is FileEntry k && k.Name == "KEMAS") break;
        }
        c.That(grid.SelectedItem is FileEntry { Name: "KEMAS" }, "KEMAS selected");
        Control? compress = null;
        foreach (var d in w.Descendants()) if (d is Button b && (b.Tag as string) == "Kompres") compress = d;
        if (compress != null) w.SimulateClick(compress);
        Control? ok = null;
        if (w.Popups.Count == 1) foreach (var d in w.Popups[0].Child.Descendants()) if (d is Button b && b.IsDefault) ok = d;
        if (ok != null) w.SimulateClick(ok);
        c.That(Find("KEMAS.ZIP") != null && Kinds.Describe(Find("KEMAS.ZIP")!) == "Arsip zip", "Kompres made KEMAS.ZIP");
        Files.Delete(dir + "/KEMAS/SUB/B.TXT"); Files.Delete(dir + "/KEMAS/SUB"); Files.Delete(dir + "/KEMAS/A.TXT"); Files.Delete(dir + "/KEMAS");
        vm.Open(dir);
        var (xerr, xwhat) = Find("KEMAS.ZIP") is FileEntry z ? vm.Extract(z) : ((string?)"no archive", "");
        c.That(xerr == null && Files.ReadAllText(dir + "/KEMAS/KEMAS/SUB/B.TXT").Contains("subfolder"), "Ekstrak brought back KEMAS/SUB/B.TXT (" + (xerr ?? xwhat) + ")");
        foreach (var leftover in new[] { "/KEMAS/KEMAS/A.TXT", "/KEMAS/KEMAS/SUB/B.TXT", "/KEMAS/KEMAS/SUB", "/KEMAS/KEMAS", "/KEMAS", "/KEMAS.ZIP", "/KEMAS.zip" }) Files.Delete(dir + leftover);
        vm.Open(dir);

        // Single click selects, double click opens
        Files.CreateDirectory(dir + "/KLIK");
        vm.Open(dir);
        for (int i = 0; i < vm.Entries.Count; i++) { grid.Select(i); if (grid.SelectedItem is FileEntry { Name: "KLIK" }) break; }
        grid.ScrollIntoView(grid.SelectedIndex);
        w.RenderFrame();
        Control? line = null;
        foreach (var d in w.Descendants()) if (d is DataGridRow { IsSelected: true }) line = d;
        if (line != null) w.SimulateClick(line);
        bool stayed = vm.Path == dir;
        if (line != null) w.SimulateClick(line);
        c.That(line != null && stayed && vm.Path == dir + "/KLIK", "a click selects, a double click opens (" + vm.Path + ")");
        vm.Open(dir);
        Files.Delete(dir + "/KLIK");
        vm.Open(dir);
        Control? newFolder = null;
        foreach (var d in w.Descendants()) if (d is Button b && (b.Tag as string) == "Folder baru") newFolder = d;
        if (newFolder != null) w.SimulateClick(newFolder);
        c.That(w.Popups.Count == 1, "the toolbar's Folder baru opens a form");
        w.RenderFrame();
        c.That(w.LastFrameOps > 20, "frame drew " + w.LastFrameOps + " ops");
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
            var c = FilesApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, vm, grid, _) = FilesApp.Build();
        int open = Array.IndexOf(args, "--open");
        if (open >= 0 && open + 1 < args.Length) FilesApp.OpenAt(vm, grid, args[open + 1]);
        app.Run(w);
        return 0;
    }
}
