// What each language of Buitenzorg Studio really offers, for completion:
// the UI-script calls (scriptui.rs, docs/script-ui.md), the interpreter
// built-ins (script.rs / csx.rs), and the C# types apps use most (.NET BCL,
// Buitenzorg.App, Buitenzorg.UI). A C# script (.csx) gets only what csx.rs
// implements. An entry is "Name(params)|description" for something callable,
// "Name|description" otherwise; ".ctor(params)" is a type's constructor.

namespace MStudio;

public static class Api
{
    // ---- scripts: JavaScript / TypeScript / Python ------------------------------------------

    static readonly string[] ScriptUi =
    {
        "window(title, w, h)|buka jendela (area isi w x h)",
        "width()|lebar jendela", "height()|tinggi jendela",
        "clear(color)|isi seluruh jendela",
        "rect(x, y, w, h, color, radius)|persegi terisi (sudut bulat dengan radius)",
        "frame(x, y, w, h, color, radius)|garis tepi 1 piksel",
        "gradient(x, y, w, h, top, bottom)|gradasi vertikal",
        "line(x1, y1, x2, y2, color)|garis",
        "circle(cx, cy, r, color)|lingkaran terisi", "ring(cx, cy, r, color)|garis lingkaran",
        "text(x, y, s, color, style)|teks; style 0 normal, 1 tebal, 2 judul",
        "textwidth(s, style)|lebar teks", "lineheight(style)|tinggi baris",
        "font(family, bold)|id fon TrueType (0 = tidak terpasang)",
        "textfont(x, y, s, color, id, size)|teks dengan fon itu", "measure(s, id, size)|lebar teks dengan fon itu",
        "button(x, y, w, h, label)|tombol; true saat diklik",
        "input(x, y, w, id, placeholder)|kolom teks; mengembalikan isinya",
        "setinput(id, text)|isi kolom teks", "focus(id)|beri papan ketik ke kolom (\"\" = tidak ada)",
        "present()|tampilkan bingkai, tunggu bingkai berikut, baca input",
        "running()|syarat loop utama", "quit()|keluar dari loop",
        "mousex()|posisi penunjuk x", "mousey()|posisi penunjuk y", "mousedown()|tombol kiri ditekan",
        "clicked()|ada klik di bingkai ini", "clickx()|x klik", "clicky()|y klik",
        "key()|kode tombol berikut (0 = tidak ada)", "keydown(name)|tombol sedang ditekan: \"left\", \"space\", ...",
        "ticks()|milidetik sejak mulai", "wait(ms)|tidur",
        "random(n)|0 .. n-1", "rgb(r, g, b)|warna dari komponen",
        "sound(hz, ms)|bunyi nada", "beep(hz, ms)|bunyi nada",
        "hit(x1, y1, w1, h1, x2, y2, w2, h2)|dua persegi bertumpuk",
        "near(x1, y1, x2, y2, d)|jarak dua titik <= d",
        "sprite(x, y, rows, scale, color)|gambar piksel dari baris teks",
        "notify(title, body)|notifikasi desktop", "vsync()|tunggu vblank layar", "fullscreen(on)|layar penuh",
        "arg(i)|argumen program ke-i", "argcount()|jumlah argumen",
        "aiload(path)|muat model bahasa (GGUF)", "aigenerate(prompt, tokens)|teks dari model",
        "aistart(prompt)|mulai menghasilkan token", "ainext()|token berikut (\"\" = selesai)",
        "aiinfo()|nama model", "aibackend()|CPU atau GPU", "aispeed()|token per detik",
    };

    static readonly string[] ScriptBuiltins =
    {
        "print(value)|satu baris di log sistem",
        "str(value)|teks dari nilai", "len(s)|panjang teks", "abs(n)|nilai mutlak",
        "chr(code)|karakter dari kode", "ord(c)|kode karakter",
        "substr(s, start, length)|potongan teks", "indexOf(s, part)|posisi (-1 = tidak ada)",
        "trim(s)|tanpa spasi di tepi", "upper(s)|huruf besar", "lower(s)|huruf kecil",
        "min(a, b)|yang terkecil", "max(a, b)|yang terbesar",
        "int(value)|bilangan bulat", "parseInt(s)|bilangan bulat dari teks", "Number(s)|bilangan dari teks",
    };

    static readonly string[] PyOnly = { "range(start, stop, step)|deret bilangan untuk for" };
    static readonly string[] JsConsole = { "log(value)|satu baris di log sistem" };

    // ---- C# -------------------------------------------------------------------------------

    static readonly Dictionary<string, string[]> Cs = new Dictionary<string, string[]>
    {
        ["Console"] = new[]
        {
            "WriteLine(value)|tulis satu baris", "Write(value)|tulis tanpa baris baru", "ReadLine()|baca satu baris",
        },
        ["Math"] = new[]
        {
            "Abs(x)|nilai mutlak", "Max(a, b)|yang terbesar", "Min(a, b)|yang terkecil", "Pow(x, y)|x pangkat y",
            "Sqrt(x)|akar kuadrat", "Round(x)|pembulatan (ke genap)", "Floor(x)|bulat ke bawah", "Ceiling(x)|bulat ke atas",
            "Truncate(x)|buang pecahan", "Sign(x)|-1, 0 atau 1", "Clamp(value, min, max)|batasi ke rentang",
            "Sin(a)|sinus (radian)", "Cos(a)|kosinus", "Tan(a)|tangen", "Atan(x)|arctangen", "Atan2(y, x)|sudut titik",
            "Exp(x)|e pangkat x", "Log(x)|logaritma natural", "Log10(x)|logaritma basis 10",
            "PI|3.14159...", "E|2.71828...",
        },
        ["Convert"] = new[]
        {
            "ToInt32(value)|ke int", "ToInt64(value)|ke long", "ToDouble(value)|ke double", "ToString(value)|ke teks",
            "ToBoolean(value)|ke bool", "ToChar(value)|ke char", "ToBase64String(bytes)|byte ke Base64",
            "FromBase64String(s)|Base64 ke byte",
        },
        ["Environment"] = new[]
        {
            "NewLine|akhir baris", "TickCount|milidetik sejak mulai", "TickCount64|milidetik sejak mulai (long)",
            "ProcessorCount|jumlah CPU", "GetCommandLineArgs()|argumen program", "Exit(code)|akhiri program",
        },
        ["string"] = new[]
        {
            "Length|jumlah karakter", "Substring(start, length)|potongan", "IndexOf(value)|posisi pertama (-1 = tidak ada)",
            "LastIndexOf(value)|posisi terakhir", "Contains(value)|memuat teks itu", "StartsWith(value)|diawali", "EndsWith(value)|diakhiri",
            "Replace(oldValue, newValue)|ganti semua", "Split(separator)|pecah jadi array", "Trim()|tanpa spasi di tepi",
            "TrimStart()|tanpa spasi di awal", "TrimEnd()|tanpa spasi di akhir", "ToUpper()|huruf besar", "ToLower()|huruf kecil",
            "ToUpperInvariant()|huruf besar", "ToLowerInvariant()|huruf kecil", "PadLeft(totalWidth)|rata kanan", "PadRight(totalWidth)|rata kiri",
            "Insert(index, value)|sisipkan", "Remove(start, count)|hapus potongan", "ToCharArray()|ke char[]",
            "Equals(value)|sama", "CompareTo(value)|urutan", "ToString()|teks",
            "Join(separator, values)|gabung dengan pemisah (statis)", "IsNullOrEmpty(value)|null atau kosong (statis)",
            "IsNullOrWhiteSpace(value)|null atau spasi saja (statis)", "Format(format, args)|isi {0} {1} ... (statis)",
            "Concat(a, b)|gabung (statis)", "Empty|teks kosong (statis)",
        },
        ["List"] = new[]
        {
            ".ctor()|daftar kosong", "Count|jumlah elemen", "Add(item)|tambah di akhir", "AddRange(items)|tambah banyak",
            "Insert(index, item)|sisipkan", "Remove(item)|hapus yang pertama", "RemoveAt(index)|hapus di posisi",
            "Clear()|kosongkan", "Contains(item)|memuat", "IndexOf(item)|posisi", "Sort()|urutkan", "Reverse()|balik urutan",
            "ToArray()|ke array", "Find(match)|yang pertama cocok", "FindAll(match)|semua yang cocok", "Exists(match)|ada yang cocok",
            "ForEach(action)|jalankan untuk tiap elemen", "RemoveAll(match)|hapus yang cocok",
            "Where(predicate)|LINQ: saring", "Select(selector)|LINQ: petakan", "OrderBy(key)|LINQ: urutkan", "First()|LINQ: yang pertama",
            "FirstOrDefault()|LINQ: yang pertama atau default", "Any()|LINQ: ada isinya", "Sum()|LINQ: jumlah", "Max()|LINQ: terbesar",
            "Min()|LINQ: terkecil", "Average()|LINQ: rata-rata", "ToList()|LINQ: ke List",
        },
        ["Dictionary"] = new[]
        {
            ".ctor()|kamus kosong", "Count|jumlah pasangan", "Add(key, value)|tambah", "ContainsKey(key)|ada kunci itu",
            "ContainsValue(value)|ada nilai itu", "Remove(key)|hapus", "TryGetValue(key, out value)|ambil bila ada",
            "GetValueOrDefault(key)|nilai atau default", "Clear()|kosongkan", "Keys|semua kunci", "Values|semua nilai",
        },
        ["StringBuilder"] = new[]
        {
            ".ctor()|teks yang bisa ditambah", "Append(value)|tambah", "AppendLine(value)|tambah satu baris", "Insert(index, value)|sisipkan",
            "Remove(start, length)|hapus", "Replace(oldValue, newValue)|ganti", "Clear()|kosongkan", "Length|panjang", "ToString()|hasil teks",
        },
        ["Array"] = new[]
        {
            "Length|jumlah elemen", "Sort(array)|urutkan (statis)", "Reverse(array)|balik (statis)", "IndexOf(array, value)|posisi (statis)",
            "Resize(ref array, size)|ubah ukuran (statis)", "Fill(array, value)|isi semua (statis)", "Clone()|salinan",
            "Sum()|LINQ: jumlah", "Max()|LINQ: terbesar", "Min()|LINQ: terkecil", "ToList()|LINQ: ke List", "Contains(value)|LINQ: memuat",
        },
        ["Random"] = new[]
        {
            ".ctor(seed)|pembangkit acak", "Next(max)|0 .. max-1", "Next(min, max)|min .. max-1", "NextDouble()|0.0 .. 1.0",
            "Shared|pembangkit bersama (statis)",
        },
        ["DateTime"] = new[]
        {
            "Now|waktu lokal sekarang (statis)", "UtcNow|waktu UTC (statis)", "Today|tanggal hari ini (statis)",
            "Year|tahun", "Month|bulan", "Day|tanggal", "Hour|jam", "Minute|menit", "Second|detik", "DayOfWeek|hari",
            "AddDays(days)|tambah hari", "AddHours(hours)|tambah jam", "AddMinutes(minutes)|tambah menit", "ToString(format)|teks: \"HH:mm\"",
        },
        ["File"] = new[]
        {
            "ReadAllText(path)|baca seluruh teks", "WriteAllText(path, contents)|tulis teks", "AppendAllText(path, contents)|tambah teks",
            "ReadAllBytes(path)|baca byte", "WriteAllBytes(path, bytes)|tulis byte", "ReadAllLines(path)|baris-baris",
            "Exists(path)|berkas ada", "Delete(path)|hapus", "Copy(source, dest)|salin", "Move(source, dest)|pindah",
        },
        ["Directory"] = new[]
        {
            "GetFiles(path)|berkas di folder", "GetDirectories(path)|subfolder", "CreateDirectory(path)|buat folder",
            "Exists(path)|folder ada", "Delete(path)|hapus folder",
        },
        ["Path"] = new[]
        {
            "Combine(a, b)|gabung jalur", "GetFileName(path)|nama berkas", "GetFileNameWithoutExtension(path)|nama tanpa ekstensi",
            "GetExtension(path)|ekstensi", "GetDirectoryName(path)|folder", "GetTempPath()|folder sementara",
        },
        ["Thread"] = new[]
        {
            ".ctor(start)|utas baru", "Start()|mulai", "Join()|tunggu selesai", "Sleep(ms)|tidur (statis)", "IsBackground|utas latar",
        },
        ["Task"] = new[]
        {
            "Run(action)|jalankan di thread pool (statis)", "Delay(ms)|tunggu tanpa memblok (statis)", "WhenAll(tasks)|tunggu semua (statis)",
            "Wait()|tunggu selesai", "Result|hasilnya",
        },
        // Buitenzorg.App
        ["Files"] = new[]
        {
            "List(path)|isi folder", "ReadAllText(path)|baca teks", "WriteAllText(path, text)|tulis teks", "ReadAllBytes(path)|baca byte",
            "WriteAllBytes(path, data)|tulis byte", "AppendAllBytes(path, data)|tambah byte", "CreateDirectory(path)|buat folder",
            "Delete(path)|hapus", "Move(from, to)|pindah / ganti nama", "GetInfo(path)|ukuran, jenis, waktu", "Size(path)|ukuran",
            "IsValidName(name)|nama berkas sah",
        },
        ["Shell"] = new[] { "Run(line)|jalankan perintah shell; Output + Failed" },
        ["Notifications"] = new[] { "Show(title, body)|notifikasi desktop" },
        ["Clipboard"] = new[] { "GetText()|isi papan klip", "SetText(text)|isi papan klip", "ContainsText|ada teks" },
        ["Programs"] = new[] { "Start(path, args)|jalankan program; pid", "WaitForExit(pid)|tunggu; kode keluar" },
        ["Processes"] = new[] { "List()|proses yang berjalan", "Kill(pid)|hentikan" },
        ["Session"] = new[] { "IsInteractive|desktop sudah aktif", "KeepAwake(on)|tahan layar tetap menyala" },
        ["Screen"] = new[] { "Width|lebar layar", "Height|tinggi layar" },
        ["Keyboard"] = new[] { "Read()|tombol berikut" },
        ["Display"] = new[] { "WaitVsync()|tunggu vblank", "RefreshHz|laju layar" },
        // Buitenzorg.UI
        ["Window"] = new[]
        {
            ".ctor(title, width, height)|jendela", "Content|isi jendela", "Title|judul", "Close()|tutup",
            "Resize(width, height)|ubah ukuran", "SetFullscreen(on)|layar penuh",
        },
        ["Application"] = new[] { ".ctor()|aplikasi", "Run(window)|jalankan sampai jendela ditutup", "Current|aplikasi ini (statis)" },
        ["Button"] = new[] { ".ctor(content, click)|tombol", "Content|isi", "Click|peristiwa klik", "IsEnabled|aktif" },
        ["TextBlock"] = new[] { ".ctor(text)|teks", "Text|isi teks", "FontSize|ukuran", "Foreground|warna" },
        ["TextBox"] = new[] { ".ctor()|kolom teks", "Text|isi", "Watermark|petunjuk", "AcceptsReturn|banyak baris", "TextChanged|peristiwa ubah" },
        ["StackPanel"] = new[] { ".ctor()|tumpukan", "Children|anak-anak", "Orientation|arah", "Spacing|jarak" },
        ["Grid"] = new[] { ".ctor()|kisi", "Children|anak-anak", "RowDefinitions|baris", "ColumnDefinitions|kolom" },
        ["DispatcherTimer"] = new[] { ".ctor(intervalMs)|pewaktu di utas UI", "Tick|peristiwa", "Start()|mulai", "Stop()|berhenti" },
    };

    static readonly string[] CsTypeNames =
    {
        "Console", "Math", "Convert", "Environment", "String", "List", "Dictionary", "HashSet", "StringBuilder", "Array", "Random",
        "DateTime", "TimeSpan", "File", "Directory", "Path", "Thread", "Task", "Exception", "Action", "Func",
        "Files", "Shell", "Notifications", "Clipboard", "Programs", "Processes", "Session", "Screen", "Keyboard", "Display",
        "Window", "Application", "Button", "TextBlock", "TextBox", "StackPanel", "Grid", "DispatcherTimer",
    };

    // what csx.rs implements (anything else is refused there)
    static readonly HashSet<string> CsxMembers = new HashSet<string>
    {
        "Console.WriteLine", "Console.Write", "Console.ReadLine",
        "Math.Abs", "Math.Atan", "Math.Ceiling", "Math.Clamp", "Math.Cos", "Math.E", "Math.Exp", "Math.Floor", "Math.Log", "Math.Max",
        "Math.Min", "Math.PI", "Math.Pow", "Math.Round", "Math.Sign", "Math.Sin", "Math.Sqrt", "Math.Tan", "Math.Truncate",
        "Convert.ToInt32", "Convert.ToInt64", "Convert.ToDouble", "Convert.ToString", "Convert.ToBoolean", "Convert.ToChar",
        "Environment.NewLine", "Environment.TickCount",
        "string.Join", "string.IsNullOrEmpty", "string.Empty", "string.Length", "string.Substring", "string.IndexOf", "string.LastIndexOf",
        "string.Contains", "string.StartsWith", "string.EndsWith", "string.Replace", "string.Split", "string.Trim", "string.TrimStart",
        "string.TrimEnd", "string.ToUpper", "string.ToLower", "string.ToUpperInvariant", "string.ToLowerInvariant", "string.PadLeft",
        "string.PadRight", "string.Insert", "string.Remove", "string.ToCharArray", "string.Equals", "string.CompareTo", "string.ToString",
        "List..ctor", "List.Count", "List.Add", "List.AddRange", "List.Insert", "List.Remove", "List.RemoveAt", "List.Clear", "List.Contains",
        "List.IndexOf", "List.Sort", "List.Reverse", "List.ToArray", "List.Sum", "List.Max", "List.Min", "List.Average", "List.ToList",
        "Dictionary..ctor", "Dictionary.Count", "Dictionary.Add", "Dictionary.ContainsKey", "Dictionary.ContainsValue", "Dictionary.Remove",
        "Dictionary.GetValueOrDefault", "Dictionary.Clear", "Dictionary.Keys", "Dictionary.Values",
        "StringBuilder..ctor", "StringBuilder.Append", "StringBuilder.AppendLine", "StringBuilder.Insert", "StringBuilder.Remove",
        "StringBuilder.Replace", "StringBuilder.Clear", "StringBuilder.Length", "StringBuilder.ToString",
        "Array.Length", "Array.Sum", "Array.Max", "Array.Min", "Array.ToList", "Array.Contains",
        "Random..ctor", "Random.Next", "Random.NextDouble",
    };
    static readonly string[] CsxTypeNames = { "Console", "Math", "Convert", "Environment", "List", "Dictionary", "StringBuilder", "Random", "Ui" };

    // ---- lookup -----------------------------------------------------------------------------

    static CompletionItem Parse(string entry, ItemKind callable, ItemKind plain)
    {
        int bar = entry.IndexOf('|');
        string head = bar < 0 ? entry : entry.Substring(0, bar);
        string detail = bar < 0 ? "" : entry.Substring(bar + 1);
        int open = head.IndexOf('(');
        var it = new CompletionItem { Detail = detail };
        if (open < 0) { it.Label = head; it.Kind = plain; }
        else { it.Label = head.Substring(0, open); it.Params = head.Substring(open); it.Kind = callable; }
        if (it.Callable) it.Detail = it.Label + it.Params + "  -- " + detail;
        return it;
    }

    /// <summary>Global names of a language: functions and types.</summary>
    public static IEnumerable<CompletionItem> Globals(string lang)
    {
        switch (lang)
        {
            case "js": case "ts": case "py":
                foreach (var e in ScriptBuiltins) yield return Parse(e, ItemKind.Function, ItemKind.Variable);
                foreach (var e in ScriptUi) yield return Parse(e, ItemKind.Function, ItemKind.Variable);
                if (lang == "py") foreach (var e in PyOnly) yield return Parse(e, ItemKind.Function, ItemKind.Variable);
                else yield return new CompletionItem { Label = "console", Kind = ItemKind.Type, Detail = "console.log(value)" };
                break;
            case "cs":
                foreach (var t in CsTypeNames) yield return TypeItem(t);
                break;
            case "csx":
                foreach (var t in CsxTypeNames) yield return TypeItem(t);
                break;
            case "sh":
                foreach (var c in ShellCommands) yield return new CompletionItem { Label = c, Kind = ItemKind.Function, Detail = "perintah shell" };
                break;
        }
    }

    static CompletionItem TypeItem(string t) => new CompletionItem
    {
        Label = t,
        Kind = ItemKind.Type,
        Detail = t == "Ui" ? "Ui.Window, Ui.Rect, Ui.Button ... (C# script UI)" : "tipe",
    };

    /// <summary>Members of a type (or of a static class) in a language.</summary>
    public static IEnumerable<CompletionItem> Members(string lang, string type)
    {
        if (lang == "js" || lang == "ts")
        {
            if (type == "console") foreach (var e in JsConsole) yield return Parse(e, ItemKind.Method, ItemKind.Property);
            yield break;
        }
        if (lang != "cs" && lang != "csx") yield break;
        string key = type == "String" ? "string" : type;
        if (lang == "csx" && key == "Ui")
        {
            // Ui.Window(...) = window(...) of the UI scripts, Pascal-cased
            foreach (var e in ScriptUi)
            {
                var it = Parse(e, ItemKind.Method, ItemKind.Property);
                it.Label = Pascal(it.Label);
                if (it.Callable) it.Detail = "Ui." + it.Label + it.Params + "  -- " + e.Substring(e.IndexOf('|') + 1);
                yield return it;
            }
            yield break;
        }
        if (!Cs.TryGetValue(key, out var list)) yield break;
        foreach (var e in list)
        {
            var it = Parse(e, ItemKind.Method, ItemKind.Property);
            if (lang == "csx" && !CsxMembers.Contains(key + "." + it.Label)) continue;
            yield return it;
        }
    }

    // csx lower-cases `Ui.X` to the script call; these read better with word capitals
    static string Pascal(string name)
    {
        foreach (var (low, nice) in new[]
        {
            ("textwidth", "TextWidth"), ("lineheight", "LineHeight"), ("textfont", "TextFont"), ("setinput", "SetInput"),
            ("mousex", "MouseX"), ("mousey", "MouseY"), ("mousedown", "MouseDown"), ("clickx", "ClickX"), ("clicky", "ClickY"),
            ("keydown", "KeyDown"), ("argcount", "ArgCount"), ("aiload", "AiLoad"), ("aigenerate", "AiGenerate"), ("aistart", "AiStart"),
            ("ainext", "AiNext"), ("aiinfo", "AiInfo"), ("aibackend", "AiBackend"), ("aispeed", "AiSpeed"),
        })
            if (name == low) return nice;
        return char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    public static readonly string[] ShellCommands =
    {
        "ls", "cd", "pwd", "cat", "echo", "grep", "head", "tail", "wc", "sort", "uniq", "tee", "cp", "mv", "rm", "mkdir", "rmdir",
        "touch", "find", "hexdump", "seq", "basename", "dirname", "test", "true", "false", "env", "export", "unset", "alias",
        "which", "type", "source", "sh", "run", "ps", "kill", "jobs", "fg", "script", "csx", "csc", "bz", "notify", "clip", "paste",
        "ping", "ipconfig", "nslookup", "mount", "boot", "tile", "theme", "bg", "settings", "date", "ver", "about", "clear",
    };

    /// <summary>Keywords of a language.</summary>
    public static IEnumerable<string> Keywords(string lang) => Syntax.Keywords(lang);
}
