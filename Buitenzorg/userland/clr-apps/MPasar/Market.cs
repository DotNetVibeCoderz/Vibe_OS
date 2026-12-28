// What the store sells and what it can do with it. The kernel does the work
// (`bz market --raw`, `bz update`, `bz install`, `bz apply`, `bz remove`:
// kernel/bzkernel/src/repo.rs); this turns its lines into items. Off the
// device a small made-up market answers, so `dotnet MPasar.dll --selftest`
// and a look at the pages work on a PC.

using Buitenzorg.App;

namespace MPasar;

public enum ItemState { Available, Installed, HasUpdate, InUse, Downloading }

public sealed class Item
{
    public string Name = "", Title = "", Version = "", Kind = "app", Category = "", Author = "", License = "", Description = "";
    public string InstalledVersion = "", IconFile = "";
    public long Size;
    public ItemState State;
    /// <summary>Percent of a model that is on its way.</summary>
    public int Percent;
    public string[] Permissions = [], Depends = [];
    /// <summary>repo, bawaan (came with the image) or berkas (installed from a file).</summary>
    public string Origin = "repo";

    public bool Have => State is ItemState.Installed or ItemState.HasUpdate or ItemState.InUse;
    public bool IsLook => Kind is "theme" or "wallpaper";
    public bool IsGame => Kind == "app" && Category == "GAME";

    public string KindName => Kind switch { "theme" => "Tema", "wallpaper" => "Wallpaper", "model" => "Model AI", _ => IsGame ? "Permainan" : "Aplikasi" };

    /// <summary>One line of `bz market --raw`, or null when it is not an item.</summary>
    public static Item? Parse(string line)
    {
        var f = line.Split('\t');
        if (f.Length < 16 || f[0] != "@m") return null;
        string V(int i) => f[i] == "-" ? "" : f[i];
        string[] List(int i) => V(i).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        long.TryParse(f[6], out long size);
        var item = new Item
        {
            Name = f[1], Title = V(2).Length > 0 ? V(2) : f[1], Version = f[3], Kind = f[4], Category = V(5), Size = size, Author = V(7), IconFile = V(8),
            Permissions = List(9), InstalledVersion = V(11), Depends = List(12), Origin = f[13], License = V(14), Description = V(15),
        };
        string s = f[10];
        item.State = s switch { "ya" => ItemState.Installed, "baru" => ItemState.HasUpdate, "aktif" => ItemState.InUse, _ => ItemState.Available };
        if (s.StartsWith("unduh:")) { item.State = ItemState.Downloading; int.TryParse(s.Substring(6), out item.Percent); }
        return item;
    }
}

/// <summary>What an action did: the kernel's words when it did not work.</summary>
public readonly record struct Outcome(bool Ok, string Message);

/// <summary>One configured repository source.</summary>
public readonly record struct RepoInfo(string Address, string Key);

public static class Market
{
    /// <summary>The project's own repository (`bz repo resmi`).</summary>
    public const string Official = "resmi";

    const string OffMarker = "/disk/REPOOFF.FLG";

    /// <summary>The primary repository's address, "" when none is set.</summary>
    public static string Address { get; private set; } = "";
    /// <summary>The key that signs the primary index, "" when it is not signed.</summary>
    public static string Key { get; private set; } = "";
    /// <summary>All configured repositories (multi-repo).</summary>
    public static List<RepoInfo> Repos { get; private set; } = new();

    /// <summary>True when the user explicitly disconnected the repository (disables first-run auto-connect).</summary>
    public static bool ManuallyDisconnected => Shell.IsAvailable && Files.GetInfo(OffMarker) != null;

    public static List<Item> Load()
    {
        var lines = Shell.IsAvailable ? Shell.Run("bz market --raw").Lines : Sample();
        var items = new List<Item>();
        var repos = new List<RepoInfo>();
        Address = "";
        Key = "";
        foreach (var line in lines)
        {
            if (line.StartsWith("@repo\t"))
            {
                var f = line.Split('\t');
                Address = f[1] == "-" ? "" : f[1];
                Key = f.Length > 2 && f[2] != "-" ? f[2] : "";
            }
            else if (line.StartsWith("@repos\t"))
            {
                var f = line.Split('\t');
                string u = f.Length > 1 && f[1] != "-" ? f[1] : "";
                string k = f.Length > 2 && f[2] != "-" ? f[2] : "";
                if (u.Length > 0) repos.Add(new RepoInfo(u, k));
            }
            else if (Item.Parse(line) is { } item) items.Add(item);
        }
        if (repos.Count == 0 && Address.Length > 0) repos.Add(new RepoInfo(Address, Key));
        Repos = repos;
        // the newest of each name: an index may keep older versions
        var best = new Dictionary<string, Item>();
        foreach (var i in items)
            if (!best.TryGetValue(i.Name, out var b) || Newer(i.Version, b.Version)) best[i.Name] = i;
        return items.Where(i => best[i.Name] == i).ToList();
    }

    public static bool Newer(string a, string b)
    {
        var x = a.Split('.', '-');
        var y = b.Split('.', '-');
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int.TryParse(i < x.Length ? x[i] : "0", out int p);
            int.TryParse(i < y.Length ? y[i] : "0", out int q);
            if (p != q) return p > q;
        }
        return false;
    }

    static Outcome Do(string command, Func<string, bool> worked)
    {
        if (!Shell.IsAvailable) return Pretend(command);
        string text = Shell.Run(command).Output.Trim();
        return new Outcome(worked(text), Plain(text));
    }

    /// <summary>The answer without the command's name in front of it.</summary>
    static string Plain(string text)
    {
        string last = text.Split('\n')[^1].Trim();
        foreach (var p in new[] { "bz update: ", "bz install: ", "bz market: ", "bz upgrade: ", "bz: ", "repo: " })
            if (last.StartsWith(p)) return last.Substring(p.Length);
        return last;
    }

    static bool BadAddress(string address) =>
        address.Contains(' ') || address.Contains('"') || address.Contains('\'') || address.Contains(';') || address.Contains('|');

    /// <summary>Use this repository and read its index. An address is http(s)://...; or <see cref="Official"/>.</summary>
    public static Outcome Connect(string address)
    {
        if (BadAddress(address)) return new Outcome(false, "alamat tidak boleh berisi spasi atau tanda kutip");
        if (Shell.IsAvailable) Files.Delete(OffMarker);
        var set = Do("bz repo " + address, t => t.Contains("bz update"));
        return set.Ok ? Update() : set;
    }

    /// <summary>Add another repository alongside existing ones and refresh the merged catalog.</summary>
    public static Outcome AddRepo(string address)
    {
        if (BadAddress(address)) return new Outcome(false, "alamat tidak boleh berisi spasi atau tanda kutip");
        if (Shell.IsAvailable) Files.Delete(OffMarker);
        var add = Do("bz repo add " + address, t => t.Contains("ditambahkan") || t.Contains("sudah terdaftar"));
        return add.Ok ? Update() : add;
    }

    /// <summary>Remove one repository by URL.</summary>
    public static Outcome RemoveRepo(string address)
    {
        if (BadAddress(address)) return new Outcome(false, "alamat tidak sah");
        var rem = Do("bz repo remove " + address, t => t.Contains("dihapus"));
        if (!rem.Ok) return rem;
        return Repos.Count > 1 ? Update() : rem;
    }

    public static Outcome Disconnect()
    {
        if (Shell.IsAvailable) Files.WriteAllText(OffMarker, "off\n");
        return Do("bz repo off", _ => true);
    }

    /// <summary>Read the index again, and the icons that are new.</summary>
    public static Outcome Update()
    {
        var r = Do("bz update", t => t.Contains(" paket di "));
        if (r.Ok) FetchIcons();
        return r;
    }

    /// <summary>Download the icons that are not here yet (the list may have been read from the Terminal). True when some came.</summary>
    public static bool FetchIcons() => Do("bz market icons", t => t.Contains(" ikon diunduh") && !t.Contains(" 0 ikon")).Ok;

    public static Outcome Install(Item i) => Do("bz install " + i.Name, t => t.Contains("terpasang: " + i.Name) || t.Contains("diperbarui: " + i.Name) || t.Contains("mengunduh: ") || t.Contains("sudah terpasang"));
    public static Outcome UpgradeAll() => Do("bz upgrade", t => !t.Contains("gagal"));
    public static Outcome Apply(Item i) => Do("bz apply " + i.Name, t => !t.Contains("bukan paket") && !t.Contains("tidak"));
    public static Outcome Open(Item i) => Do("run " + i.Name, t => !t.Contains("tidak"));

    public static Outcome Remove(Item i, bool data)
    {
        if (i.Kind == "model") return Do("bz model remove " + i.Name, t => t.Contains("dihapus"));
        return Do("bz remove " + i.Name + " --data " + (data ? "hapus" : "simpan"), t => t.StartsWith("dihapus"));
    }

    // ---- off the device ----------------------------------------------------

    static List<Item>? _pretend;
    static readonly List<RepoInfo> _pretendRepos = new();
    static bool _connected => _pretendRepos.Count > 0;

    static string[] Sample()
    {
        _pretend ??= Made();
        var lines = new List<string>
        {
            "@repo\t" + (_connected ? _pretendRepos[0].Address + "\t" + (_pretendRepos[0].Key.Length > 0 ? _pretendRepos[0].Key : "-") : "-\t-")
        };
        foreach (var r in _pretendRepos)
            lines.Add("@repos\t" + r.Address + "\t" + (r.Key.Length > 0 ? r.Key : "-"));
        foreach (var i in _pretend)
        {
            if (i.Origin == "repo" && !_connected && !i.Have) continue;
            string state = i.State switch { ItemState.Installed => "ya", ItemState.HasUpdate => "baru", ItemState.InUse => "aktif", ItemState.Downloading => "unduh:" + i.Percent, _ => "-" };
            string D(string s) => s.Length == 0 ? "-" : s;
            lines.Add(string.Join('\t', "@m", i.Name, i.Title, i.Version, i.Kind, D(i.Category), i.Size, D(i.Author), D(i.IconFile), D(string.Join(',', i.Permissions)), state,
                D(i.InstalledVersion), D(string.Join(',', i.Depends)), i.Origin, D(i.License), D(i.Description)));
        }
        return lines.ToArray();
    }

    static List<Item> Made() =>
    [
        new() { Name = "gamelan", Title = "Gamelan Saku", Version = "1.2", Category = "MULTIMEDIA", Author = "Sanggar Bogor", License = "MIT", Size = 1_340_000, Permissions = ["audio", "filesystem.write"], Depends = ["nada"], Description = "Saron, bonang, dan gong yang bisa dimainkan dengan sentuhan, papan ketik, atau berkas MIDI." },
        new() { Name = "congklak", Title = "Congklak", Version = "2.0", Category = "GAME", Author = "Ani", License = "MIT", Size = 412_000, Permissions = ["audio"], InstalledVersion = "1.4", State = ItemState.HasUpdate, Description = "Permainan biji dan lubang, melawan teman atau komputer." },
        new() { Name = "tema-senja", Title = "Senja di Puncak", Version = "1.0", Kind = "theme", Category = "TEMA", Author = "Budi", License = "CC0", Size = 2_100, Description = "Jingga hangat di atas biru malam." },
        new() { Name = "wall-teh", Title = "Kebun Teh Pagi", Version = "1.0", Kind = "wallpaper", Category = "WALLPAPER", Author = "Budi", License = "CC0", Size = 6_220_000, Description = "Kabut tipis di antara baris teh." },
        new() { Name = "cerita-15m", Title = "Cerita 15M", Version = "1.0", Kind = "model", Category = "MODEL AI", Author = "Karpathy", License = "MIT", Size = 19_000_000, Description = "Model kecil yang menulis cerita anak berbahasa Inggris." },
        new() { Name = "mular", Title = "Ular", Version = "1.0.0", Category = "GAME", Author = "Buitenzorg OS", Size = 40_960, Origin = "bawaan", InstalledVersion = "1.0.0", State = ItemState.Installed, Description = "Ular klasik di kebun." },
        new() { Name = "mxox", Title = "Tic-tac-toe", Version = "1.0.0", Category = "GAME", Author = "Buitenzorg OS", Size = 30_720, Origin = "bawaan", Description = "Silang dan bulat." },
    ];

    static Outcome Pretend(string command)
    {
        _pretend ??= Made();
        var w = command.Split(' ');
        var i = _pretend.Find(x => x.Name == w[^1]) ?? _pretend.Find(x => w.Length > 2 && x.Name == w[2]);
        switch (w.Length > 1 ? w[1] : "")
        {
            case "repo":
                if (w.Length >= 3 && w[2] == "off") { _pretendRepos.Clear(); return new Outcome(true, "dilepas"); }
                if (w.Length >= 4 && w[2] == "add")
                {
                    string u = w[3] == Official ? "https://contoh.id/pasar" : w[3];
                    if (!_pretendRepos.Any(r => r.Address == u)) _pretendRepos.Add(new RepoInfo(u, w[3] == Official ? new string('a', 64) : ""));
                    return new Outcome(true, u + " ditambahkan");
                }
                if (w.Length >= 4 && w[2] == "remove")
                {
                    _pretendRepos.RemoveAll(r => r.Address == w[3]);
                    return new Outcome(true, "dihapus");
                }
                if (w.Length >= 3)
                {
                    _pretendRepos.Clear();
                    string u = w[2] == Official ? "https://contoh.id/pasar" : w[2];
                    _pretendRepos.Add(new RepoInfo(u, w[2] == Official ? new string('a', 64) : ""));
                }
                return new Outcome(true, "'bz update' untuk membaca daftar");
            case "update": return new Outcome(_connected, _connected ? "5 paket di " + _pretendRepos.Count + " gudang" : "belum ada repo");
            case "install" when i != null:
                i.State = ItemState.Installed; i.InstalledVersion = i.Version;
                return new Outcome(true, "terpasang: " + i.Name);
            case "upgrade":
                foreach (var x in _pretend) if (x.State == ItemState.HasUpdate) { x.State = ItemState.Installed; x.InstalledVersion = x.Version; }
                return new Outcome(true, "diperbarui");
            case "apply" when i != null:
                foreach (var x in _pretend) if (x.Kind == i.Kind && x.State == ItemState.InUse) x.State = ItemState.Installed;
                i.State = ItemState.InUse;
                return new Outcome(true, "dipakai");
            case "remove" when i != null: i.State = ItemState.Available; i.InstalledVersion = ""; return new Outcome(true, "dihapus: " + i.Name);
        }
        return new Outcome(true, "");
    }
}
