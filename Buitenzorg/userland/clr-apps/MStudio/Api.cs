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

    // "Name(params): Type|text": Type is what the call (or property) gives, so
    // completion can follow a chain (`s.Trim().` -> string members); T / K / V
    // stand for the receiver's generic arguments (List<T>, Dictionary<K, V>,
    // T[]). A name listed twice is an overload.
    static readonly Dictionary<string, string[]> Cs = new Dictionary<string, string[]>
    {
        ["Console"] = new[]
        {
            "WriteLine(): void|baris kosong", "WriteLine(value): void|tulis satu baris", "WriteLine(format, arg0): void|isi {0} lalu tulis",
            "WriteLine(format, arg0, arg1): void|isi {0} {1} lalu tulis",
            "Write(value): void|tulis tanpa baris baru", "Write(format, arg0): void|isi {0}, tanpa baris baru",
            "ReadLine(): string|baca satu baris", "ReadKey(): ConsoleKeyInfo|tunggu satu tombol",
        },
        ["Math"] = new[]
        {
            "Abs(x): double|nilai mutlak", "Max(a, b): double|yang terbesar", "Min(a, b): double|yang terkecil", "Pow(x, y): double|x pangkat y",
            "Sqrt(x): double|akar kuadrat", "Round(x): double|pembulatan (ke genap)", "Round(x, digits): double|pembulatan ke n desimal",
            "Round(x, mode): double|pembulatan dengan MidpointRounding",
            "Floor(x): double|bulat ke bawah", "Ceiling(x): double|bulat ke atas",
            "Truncate(x): double|buang pecahan", "Sign(x): int|-1, 0 atau 1", "Clamp(value, min, max): double|batasi ke rentang",
            "Sin(a): double|sinus (radian)", "Cos(a): double|kosinus", "Tan(a): double|tangen", "Atan(x): double|arctangen", "Atan2(y, x): double|sudut titik",
            "Exp(x): double|e pangkat x", "Log(x): double|logaritma natural", "Log(x, base): double|logaritma basis apa saja", "Log10(x): double|logaritma basis 10",
            "PI: double|3.14159...", "E: double|2.71828...",
        },
        ["Convert"] = new[]
        {
            "ToInt32(value): int|ke int", "ToInt32(value, fromBase): int|teks berbasis 2/8/10/16 ke int", "ToInt64(value): long|ke long",
            "ToDouble(value): double|ke double", "ToString(value): string|ke teks", "ToString(value, toBase): string|ke teks berbasis 2/8/10/16",
            "ToBoolean(value): bool|ke bool", "ToChar(value): char|ke char", "ToBase64String(bytes): string|byte ke Base64",
            "FromBase64String(s): byte[]|Base64 ke byte",
        },
        ["Environment"] = new[]
        {
            "NewLine: string|akhir baris", "TickCount: int|milidetik sejak mulai", "TickCount64: long|milidetik sejak mulai (long)",
            "ProcessorCount: int|jumlah CPU", "GetCommandLineArgs(): string[]|argumen program", "Exit(code): void|akhiri program",
        },
        ["string"] = new[]
        {
            "Length: int|jumlah karakter", "Substring(start): string|potongan sampai akhir", "Substring(start, length): string|potongan",
            "IndexOf(value): int|posisi pertama (-1 = tidak ada)", "IndexOf(value, startIndex): int|posisi pertama mulai dari startIndex",
            "LastIndexOf(value): int|posisi terakhir", "Contains(value): bool|memuat teks itu", "StartsWith(value): bool|diawali", "EndsWith(value): bool|diakhiri",
            "Replace(oldValue, newValue): string|ganti semua", "Split(separator): string[]|pecah jadi array",
            "Split(separator, options): string[]|pecah, mis. StringSplitOptions.RemoveEmptyEntries",
            "Trim(): string|tanpa spasi di tepi", "Trim(chars): string|tanpa karakter itu di tepi",
            "TrimStart(): string|tanpa spasi di awal", "TrimEnd(): string|tanpa spasi di akhir", "ToUpper(): string|huruf besar", "ToLower(): string|huruf kecil",
            "ToUpperInvariant(): string|huruf besar", "ToLowerInvariant(): string|huruf kecil",
            "PadLeft(totalWidth): string|rata kanan", "PadLeft(totalWidth, paddingChar): string|rata kanan dengan karakter itu",
            "PadRight(totalWidth): string|rata kiri", "PadRight(totalWidth, paddingChar): string|rata kiri dengan karakter itu",
            "Insert(index, value): string|sisipkan", "Remove(start): string|hapus sampai akhir", "Remove(start, count): string|hapus potongan",
            "ToCharArray(): char[]|ke char[]", "Equals(value): bool|sama", "CompareTo(value): int|urutan", "ToString(): string|teks",
            "Join(separator, values): string|gabung dengan pemisah (statis)", "IsNullOrEmpty(value): bool|null atau kosong (statis)",
            "IsNullOrWhiteSpace(value): bool|null atau spasi saja (statis)", "Format(format, arg0): string|isi {0} (statis)",
            "Format(format, arg0, arg1): string|isi {0} {1} (statis)", "Concat(a, b): string|gabung (statis)", "Empty: string|teks kosong (statis)",
        },
        ["List"] = new[]
        {
            ".ctor()|daftar kosong", ".ctor(capacity)|daftar kosong dengan kapasitas awal", ".ctor(collection)|salinan isi koleksi",
            "Count: int|jumlah elemen", "Add(item): void|tambah di akhir", "AddRange(items): void|tambah banyak",
            "Insert(index, item): void|sisipkan", "Remove(item): bool|hapus yang pertama", "RemoveAt(index): void|hapus di posisi",
            "Clear(): void|kosongkan", "Contains(item): bool|memuat", "IndexOf(item): int|posisi", "Sort(): void|urutkan",
            "Sort(comparison): void|urutkan dengan pembanding (a, b) => ...", "Reverse(): void|balik urutan",
            "ToArray(): T[]|ke array", "Find(match): T|yang pertama cocok", "FindAll(match): List<T>|semua yang cocok", "Exists(match): bool|ada yang cocok",
            "ForEach(action): void|jalankan untuk tiap elemen", "RemoveAll(match): int|hapus yang cocok",
            "Where(predicate): IEnumerable<T>|LINQ: saring", "Select(selector): IEnumerable<T>|LINQ: petakan", "OrderBy(key): IEnumerable<T>|LINQ: urutkan",
            "First(): T|LINQ: yang pertama", "First(predicate): T|LINQ: yang pertama cocok",
            "FirstOrDefault(): T|LINQ: yang pertama atau default", "Last(): T|LINQ: yang terakhir", "Any(): bool|LINQ: ada isinya",
            "Any(predicate): bool|LINQ: ada yang cocok", "Sum(): T|LINQ: jumlah", "Max(): T|LINQ: terbesar",
            "Min(): T|LINQ: terkecil", "Average(): double|LINQ: rata-rata", "ToList(): List<T>|LINQ: ke List",
        },
        ["IEnumerable"] = new[]
        {
            "Where(predicate): IEnumerable<T>|LINQ: saring", "Select(selector): IEnumerable<T>|LINQ: petakan", "OrderBy(key): IEnumerable<T>|LINQ: urutkan",
            "OrderByDescending(key): IEnumerable<T>|LINQ: urutkan menurun", "First(): T|LINQ: yang pertama", "FirstOrDefault(): T|LINQ: yang pertama atau default",
            "Last(): T|LINQ: yang terakhir", "Count(): int|LINQ: jumlah elemen", "Any(): bool|LINQ: ada isinya", "Sum(): T|LINQ: jumlah",
            "Max(): T|LINQ: terbesar", "Min(): T|LINQ: terkecil", "Distinct(): IEnumerable<T>|LINQ: tanpa duplikat", "Take(count): IEnumerable<T>|LINQ: n pertama",
            "Skip(count): IEnumerable<T>|LINQ: lewati n", "ToList(): List<T>|LINQ: ke List", "ToArray(): T[]|LINQ: ke array",
        },
        ["Array"] = new[]
        {
            "Length: int|jumlah elemen", "Contains(item): bool|LINQ: memuat", "Sum(): T|LINQ: jumlah", "Max(): T|LINQ: terbesar",
            "Min(): T|LINQ: terkecil", "First(): T|LINQ: yang pertama", "ToList(): List<T>|LINQ: ke List",
            "Where(predicate): IEnumerable<T>|LINQ: saring", "Select(selector): IEnumerable<T>|LINQ: petakan",
        },
        ["Dictionary"] = new[]
        {
            ".ctor()|kamus kosong", "Count: int|jumlah pasangan", "Add(key, value): void|tambah", "ContainsKey(key): bool|ada kunci itu",
            "ContainsValue(value): bool|ada nilai itu", "Remove(key): bool|hapus", "TryGetValue(key, out value): bool|ambil bila ada",
            "GetValueOrDefault(key): V|nilai atau default", "GetValueOrDefault(key, defaultValue): V|nilai atau defaultValue",
            "Clear(): void|kosongkan", "Keys: IEnumerable<K>|semua kunci", "Values: IEnumerable<V>|semua nilai",
        },
        ["HashSet"] = new[]
        {
            ".ctor()|himpunan kosong", "Count: int|jumlah elemen", "Add(item): bool|tambah (false bila sudah ada)", "Remove(item): bool|hapus",
            "Contains(item): bool|memuat", "Clear(): void|kosongkan", "UnionWith(other): void|gabung", "IntersectWith(other): void|irisan",
        },
        ["StringBuilder"] = new[]
        {
            ".ctor()|penyusun teks kosong", ".ctor(value)|mulai dengan teks itu",
            "Append(value): StringBuilder|tambah di akhir", "AppendLine(): StringBuilder|tambah akhir baris", "AppendLine(value): StringBuilder|tambah satu baris",
            "Insert(index, value): StringBuilder|sisipkan", "Remove(start, length): StringBuilder|hapus potongan",
            "Replace(oldValue, newValue): StringBuilder|ganti semua", "Clear(): StringBuilder|kosongkan", "Length: int|jumlah karakter",
            "ToString(): string|teks hasilnya",
        },
        ["Random"] = new[]
        {
            ".ctor()|pembangkit acak", ".ctor(seed)|pembangkit acak dengan benih tetap", "Next(): int|bilangan acak >= 0",
            "Next(maxValue): int|0 .. maxValue-1", "Next(minValue, maxValue): int|minValue .. maxValue-1", "NextDouble(): double|0.0 .. 1.0",
        },
        ["DateTime"] = new[]
        {
            "Now: DateTime|waktu lokal sekarang (statis)", "Today: DateTime|tanggal hari ini (statis)", "UtcNow: DateTime|waktu UTC (statis)",
            "Year: int|tahun", "Month: int|bulan", "Day: int|tanggal", "Hour: int|jam", "Minute: int|menit", "Second: int|detik",
            "DayOfWeek: DayOfWeek|hari", "AddDays(value): DateTime|tambah hari", "AddHours(value): DateTime|tambah jam",
            "AddMinutes(value): DateTime|tambah menit", "ToString(): string|teks", "ToString(format): string|teks berformat, mis. \"HH:mm\"",
        },
        ["TimeSpan"] = new[]
        {
            "TotalSeconds: double|lamanya dalam detik", "TotalMilliseconds: double|lamanya dalam milidetik", "Days: int|hari",
            "Hours: int|jam", "Minutes: int|menit", "Seconds: int|detik", "FromSeconds(value): TimeSpan|dari detik (statis)",
            "FromMilliseconds(value): TimeSpan|dari milidetik (statis)",
        },
        ["File"] = new[]
        {
            "ReadAllText(path): string|isi berkas sebagai teks", "ReadAllLines(path): string[]|baris-baris berkas", "ReadAllBytes(path): byte[]|isi berkas",
            "WriteAllText(path, contents): void|tulis teks", "WriteAllLines(path, contents): void|tulis baris-baris", "WriteAllBytes(path, bytes): void|tulis byte",
            "AppendAllText(path, contents): void|tambah teks di akhir", "Exists(path): bool|berkas ada", "Delete(path): void|hapus berkas",
            "Copy(source, dest): void|salin", "Move(source, dest): void|pindah",
        },
        ["Path"] = new[]
        {
            "Combine(a, b): string|gabung jalur", "GetFileName(path): string|nama berkas", "GetFileNameWithoutExtension(path): string|nama tanpa ekstensi",
            "GetExtension(path): string|ekstensi", "GetDirectoryName(path): string|folder", "ChangeExtension(path, ext): string|ganti ekstensi",
        },
        ["char"] = new[]
        {
            "IsDigit(c): bool|angka (statis)", "IsLetter(c): bool|huruf (statis)", "IsLetterOrDigit(c): bool|huruf atau angka (statis)",
            "IsWhiteSpace(c): bool|spasi (statis)", "IsUpper(c): bool|huruf besar (statis)", "ToUpper(c): char|ke huruf besar (statis)",
            "ToLower(c): char|ke huruf kecil (statis)", "ToString(): string|teks",
        },
        ["int"] = new[] { "Parse(s): int|teks ke int (statis)", "TryParse(s, out result): bool|teks ke int bila bisa (statis)", "MaxValue: int|2147483647", "MinValue: int|-2147483648", "ToString(): string|teks", "ToString(format): string|teks berformat, mis. \"D3\"", "CompareTo(value): int|urutan" },
        ["double"] = new[] { "Parse(s): double|teks ke double (statis)", "TryParse(s, out result): bool|teks ke double bila bisa (statis)", "ToString(): string|teks", "ToString(format): string|teks berformat, mis. \"0.00\"", "IsNaN(d): bool|bukan angka (statis)" },
        ["StackPanel"] = new[] { ".ctor()|tumpukan", "Children: Controls|anak-anak", "Orientation: Orientation|arah", "Spacing: int|jarak" },
        ["Grid"] = new[] { ".ctor()|kisi", "Children: Controls|anak-anak", "RowDefinitions: string|baris", "ColumnDefinitions: string|kolom" },
        ["DispatcherTimer"] = new[] { ".ctor(intervalMs)|pewaktu di utas UI", "Tick|peristiwa", "Start(): void|mulai", "Stop(): void|berhenti" },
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
        // "Name(params): Type" / "Name: Type": what it gives
        string returns = "";
        int close = head.LastIndexOf(')');
        int colon = head.IndexOf(": ", close < 0 ? 0 : close, StringComparison.Ordinal);
        if (colon > 0) { returns = head.Substring(colon + 2).Trim(); head = head.Substring(0, colon); }
        int open = head.IndexOf('(');
        var it = new CompletionItem { Detail = detail, Returns = returns };
        if (open < 0) { it.Label = head; it.Kind = plain; }
        else { it.Label = head.Substring(0, open); it.Params = head.Substring(open); it.Kind = callable; }
        string ret = returns.Length > 0 && returns != "void" ? ": " + returns : "";
        if (it.Callable) it.Detail = it.Label + it.Params + ret + "  -- " + detail;
        else if (ret.Length > 0) it.Detail = it.Label + ret + "  -- " + detail;
        return it;
    }

    /// <summary>Whether `name` is a type the C# API table knows (for `Type.` static access).</summary>
    public static bool IsKnownType(string lang, string name)
    {
        string key = name == "String" ? "string" : name;
        if (lang == "csx") return Array.IndexOf(CsxTypeNames, name) >= 0 || key == "string";
        return Cs.ContainsKey(key) || Array.IndexOf(CsTypeNames, name) >= 0;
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
        string key = type == "String" ? "string" : type == "Char" ? "char" : type == "Int32" ? "int" : type == "Double" ? "double" : type;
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
