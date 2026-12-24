using System.Collections;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MCsc;

/// <summary>Property functions: `$(Name.Substring(1))`, `$([System.IO.Path]::Combine(a, b))`,
/// `$([MSBuild]::Add(1, 2))`. The members MSBuild allows and projects use are
/// written out: there is no reflection over the framework here.</summary>
public sealed class Functions
{
    readonly Evaluation _e;
    public Functions(Evaluation e) => _e = e;

    static readonly CultureInfo Same = CultureInfo.InvariantCulture;

    /// <summary>What is between `$(` and `)`, worked out and escaped again.</summary>
    public string Evaluate(string body)
    {
        int at = 0;
        object value;
        bool raw = false;
        if (body[0] == '[')
        {
            int e = body.IndexOf(']');
            if (e < 0 || string.CompareOrdinal(body, e + 1, "::", 0, 2) != 0) throw new FormatException("[Tipe]::Anggota diharapkan");
            string type = body.Substring(1, e - 1).Trim();
            at = e + 3;
            string member = Name(body, ref at);
            var args = Args(body, ref at, out bool call);
            raw = type.Equals("MSBuild", StringComparison.OrdinalIgnoreCase) && member.ToLowerInvariant() is "escape" or "unescape";
            value = Static(type, member, args, call);
        }
        else
        {
            string name = Name(body, ref at);
            if (name.Length == 0) throw new FormatException("tidak dimengerti");
            value = Escaping.Undo(_e.Lookup(name));
        }
        while (at < body.Length)
        {
            if (char.IsWhiteSpace(body[at])) { at++; continue; }
            if (body[at] == '.')
            {
                at++;
                string member = Name(body, ref at);
                var args = Args(body, ref at, out bool call);
                value = Member(value, member, args, call);
                raw = false;
            }
            else if (body[at] == '[')
            {
                int e = body.IndexOf(']', at);
                if (e < 0) throw new FormatException("] tidak ada");
                int n = Int(Argument(body.Substring(at + 1, e - at - 1)));
                value = value is string s ? s[n].ToString() : ((IList)value)[n];
                at = e + 1;
            }
            else throw new FormatException("tidak dimengerti mulai \"" + body.Substring(at) + "\"");
        }
        // a list goes in as a list, a text as one text
        if (value is not string && value is IEnumerable all) return string.Join(";", all.Cast<object>().Select(o => Escaping.Do(ToText(o))));
        return raw ? ToText(value) : Escaping.Do(ToText(value));
    }

    static string Name(string s, ref int at)
    {
        while (at < s.Length && char.IsWhiteSpace(s[at])) at++;
        int from = at;
        while (at < s.Length && (char.IsLetterOrDigit(s[at]) || s[at] is '_' or '-')) at++;
        return s.Substring(from, at - from);
    }

    List<object> Args(string s, ref int at, out bool call)
    {
        call = false;
        while (at < s.Length && char.IsWhiteSpace(s[at])) at++;
        var list = new List<object>();
        if (at >= s.Length || s[at] != '(') return list;
        call = true;
        int from = at + 1, depth = 0;
        char quote = '\0';
        for (; at < s.Length; at++)
        {
            char c = s[at];
            if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
            if (c is '\'' or '"' or '`') quote = c;
            else if (c == '(') depth++;
            else if (c == ')' && --depth == 0) break;
        }
        foreach (var a in Arguments(s.Substring(from, Math.Max(0, at - from)))) list.Add(Argument(a));
        at++;
        return list;
    }

    object Argument(string a) => Bare(a) is string s ? Escaping.Undo(_e.ExpandProperties(s)) : null;

    /// <summary>An argument without its quotes; null for `null`.</summary>
    public static string Bare(string a)
    {
        a = a.Trim();
        if (a.Length >= 2 && a[0] is '\'' or '"' or '`' && a[^1] == a[0]) return a.Substring(1, a.Length - 2);
        return a == "null" ? null : a;
    }

    public static List<string> Arguments(string s)
    {
        var list = new List<string>();
        int from = 0, depth = 0;
        char quote = '\0';
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
            if (c is '\'' or '"' or '`') quote = c;
            else if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ',' && depth == 0) { list.Add(s.Substring(from, i - from)); from = i + 1; }
        }
        if (from > 0 || s.Trim().Length > 0) list.Add(s.Substring(from));
        return list;
    }

    // ---- values ------------------------------------------------------------------------

    public static string ToText(object o) => o switch
    {
        null => "",
        string s => s,
        bool b => b ? "True" : "False",
        IFormattable f => f.ToString(null, Same),
        _ => o.ToString(),
    };

    static string Str(object o) => ToText(o);
    static int Int(object o) => o is int i ? i : (int)Num(o);
    static double Num(object o) => o switch
    {
        double d => d,
        int i => i,
        long l => l,
        _ => Str(o) is var s && s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToInt64(s.Substring(2), 16) : double.Parse(s, NumberStyles.Float, Same),
    };
    static bool Bool(object o) => o is bool b ? b : Evaluation.IsTrue(Str(o));

    /// <summary>MSBuild's arithmetic: whole numbers when both are.</summary>
    static object Math2(object a, object b, Func<long, long, long> whole, Func<double, double, double> real)
    {
        bool Whole(object o, out long n) { n = 0; if (o is int i) { n = i; return true; } if (o is long l) { n = l; return true; } string s = Str(o); return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? long.TryParse(s.AsSpan(2), NumberStyles.HexNumber, Same, out n) : long.TryParse(s, NumberStyles.AllowLeadingSign, Same, out n); }
        if (Whole(a, out long x) && Whole(b, out long y)) return whole(x, y);
        return real(Num(a), Num(b));
    }

    static StringComparison Comparison(object o) => Str(o) is var s && s.Contains("IgnoreCase", StringComparison.OrdinalIgnoreCase) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    static bool IsComparison(object o) => Str(o) is var s && (s.Contains("Ordinal", StringComparison.OrdinalIgnoreCase) || s.Contains("Culture", StringComparison.OrdinalIgnoreCase));

    static Exception No(string type, string name, int args) => new FormatException(type + "." + name + (args > 0 ? "(" + args + " argumen)" : "") + " tidak dikenal csc");

    /// <summary>A member of a value.</summary>
    public static object Member(object value, string name, List<object> a, bool call)
    {
        int n = a.Count;
        string low = name.ToLowerInvariant();
        if (low == "tostring" && n == 0) return ToText(value);
        if (low == "gettype") return value?.GetType().FullName;
        if (low == "equals" && n == 1 && value is not string) return ToText(value) == Str(a[0]);
        switch (value)
        {
            case string s: return OfString(s, name, low, a, n);
            case DateTime d: return OfDate(d, name, low, a, n);
            case DateTimeOffset d: return low switch { "datetime" => d.DateTime, "utcdatetime" => d.UtcDateTime, "tounixtimeseconds" => d.ToUnixTimeSeconds(), "tounixtimemilliseconds" => d.ToUnixTimeMilliseconds(), "tostring" => d.ToString(Str(a[0]), Same), _ => OfDate(d.DateTime, name, low, a, n) };
            case TimeSpan t: return low switch { "days" => t.Days, "hours" => t.Hours, "minutes" => t.Minutes, "seconds" => t.Seconds, "milliseconds" => t.Milliseconds, "ticks" => t.Ticks, "totaldays" => t.TotalDays, "totalhours" => t.TotalHours, "totalminutes" => t.TotalMinutes, "totalseconds" => t.TotalSeconds, "totalmilliseconds" => t.TotalMilliseconds, "tostring" => t.ToString(Str(a[0]), Same), _ => throw No("TimeSpan", name, n) };
            case Version v: return low switch { "major" => v.Major, "minor" => v.Minor, "build" => v.Build, "revision" => v.Revision, "tostring" => v.ToString(Int(a[0])), "compareto" => v.CompareTo(new Version(Str(a[0]))), _ => throw No("Version", name, n) };
            case Match m: return low switch { "success" => m.Success, "value" => m.Value, "index" => m.Index, "length" => m.Length, "groups" => m.Groups.Cast<Group>().ToList(), "result" => m.Result(Str(a[0])), "nextmatch" => m.NextMatch(), _ => throw No("Match", name, n) };
            case Group g: return low switch { "success" => g.Success, "value" => g.Value, "index" => g.Index, "length" => g.Length, _ => throw No("Group", name, n) };
            case Guid g: return low == "tostring" ? g.ToString(Str(a[0])) : throw No("Guid", name, n);
            case DirectoryInfo d: return low switch { "fullname" => d.FullName, "name" => d.Name, "exists" => d.Exists, "parent" => d.Parent, _ => throw No("DirectoryInfo", name, n) };
            case IList l:
                switch (low)
                {
                    case "length": case "count": return l.Count;
                    case "getvalue": case "get": case "item": return l[Int(a[0])];
                    case "contains": return l.Cast<object>().Any(o => Str(o) == Str(a[0]));
                }
                throw No("Array", name, n);
            case IFormattable f when low == "tostring": return f.ToString(Str(a[0]), Same);
            case IFormattable when low == "compareto": return Num(value).CompareTo(Num(a[0]));
        }
        throw No(value?.GetType().Name ?? "null", name, n);
    }

    static object OfString(string s, string name, string low, List<object> a, int n)
    {
        string A(int i) => Str(a[i]);
        char[] Chars(int from = 0) => string.Concat(a.Skip(from).Select(Str)).ToCharArray();
        switch (low)
        {
            case "length": return s.Length;
            case "chars": case "get_chars": return s[Int(a[0])].ToString();
            case "replace": return n > 2 ? s.Replace(A(0), A(1), Comparison(a[2])) : A(0).Length == 0 ? s : s.Replace(A(0), A(1));
            case "contains": return n > 1 ? s.Contains(A(0), Comparison(a[1])) : s.Contains(A(0));
            case "startswith": return s.StartsWith(A(0), n > 1 ? Comparison(a[1]) : StringComparison.Ordinal);
            case "endswith": return s.EndsWith(A(0), n > 1 ? Comparison(a[1]) : StringComparison.Ordinal);
            case "equals": return s.Equals(A(0), n > 1 ? Comparison(a[1]) : StringComparison.Ordinal);
            case "compareto": return string.CompareOrdinal(s, A(0));
            case "substring": return n > 1 ? s.Substring(Int(a[0]), Int(a[1])) : s.Substring(Int(a[0]));
            case "tolower": case "tolowerinvariant": return s.ToLowerInvariant();
            case "toupper": case "toupperinvariant": return s.ToUpperInvariant();
            case "trim": return n == 0 ? s.Trim() : s.Trim(Chars());
            case "trimstart": return n == 0 ? s.TrimStart() : s.TrimStart(Chars());
            case "trimend": return n == 0 ? s.TrimEnd() : s.TrimEnd(Chars());
            case "indexof": return n > 1 && IsComparison(a[1]) ? s.IndexOf(A(0), Comparison(a[1])) : s.IndexOf(A(0), n > 1 ? Int(a[1]) : 0, StringComparison.Ordinal);
            case "lastindexof": return n > 1 && !IsComparison(a[1]) ? s.LastIndexOf(A(0), Int(a[1]), StringComparison.Ordinal) : s.LastIndexOf(A(0), n > 1 ? Comparison(a[1]) : StringComparison.Ordinal);
            case "indexofany": return s.IndexOfAny(Chars());
            case "insert": return s.Insert(Int(a[0]), A(1));
            case "remove": return n > 1 ? s.Remove(Int(a[0]), Int(a[1])) : s.Remove(Int(a[0]));
            case "padleft": return n > 1 ? s.PadLeft(Int(a[0]), A(1)[0]) : s.PadLeft(Int(a[0]));
            case "padright": return n > 1 ? s.PadRight(Int(a[0]), A(1)[0]) : s.PadRight(Int(a[0]));
            case "split":
            {
                if (n == 0) return s.Split();
                bool lean = a.Any(o => Str(o).Contains("RemoveEmptyEntries", StringComparison.OrdinalIgnoreCase));
                return s.Split(string.Concat(a.Select(Str).Where(o => o.Length == 1)).ToCharArray() is { Length: > 0 } by ? by : A(0).ToCharArray(), lean ? StringSplitOptions.RemoveEmptyEntries : StringSplitOptions.None);
            }
            case "tochararray": return s.ToCharArray().Select(c => c.ToString()).ToArray();
            case "normalize": return s.Normalize();
            case "tostring": return s;
            case "gethashcode": return s.GetHashCode();
        }
        throw No("String", name, n);
    }

    static object OfDate(DateTime d, string name, string low, List<object> a, int n) => low switch
    {
        "tostring" => d.ToString(Str(a[0]), Same),
        "year" => d.Year, "month" => d.Month, "day" => d.Day, "hour" => d.Hour, "minute" => d.Minute, "second" => d.Second, "millisecond" => d.Millisecond,
        "dayofyear" => d.DayOfYear, "dayofweek" => d.DayOfWeek.ToString(), "ticks" => d.Ticks, "date" => d.Date, "timeofday" => d.TimeOfDay,
        "adddays" => d.AddDays(Num(a[0])), "addhours" => d.AddHours(Num(a[0])), "addminutes" => d.AddMinutes(Num(a[0])), "addseconds" => d.AddSeconds(Num(a[0])), "addmonths" => d.AddMonths(Int(a[0])), "addyears" => d.AddYears(Int(a[0])),
        "touniversaltime" => d.ToUniversalTime(), "tolocaltime" => d.ToLocalTime(), "tofiletimeutc" => d.ToFileTimeUtc(), "tofiletime" => d.ToFileTime(),
        "subtract" => a[0] is DateTime o ? d - o : d - DateTime.Parse(Str(a[0]), Same),
        "toshortdatestring" => d.ToString("d", Same), "tolongdatestring" => d.ToString("D", Same), "toshorttimestring" => d.ToString("t", Same), "tolongtimestring" => d.ToString("T", Same),
        _ => throw No("DateTime", name, n),
    };

    // ---- [Type]::Member -----------------------------------------------------------------------

    object Static(string type, string name, List<object> a, bool call)
    {
        int n = a.Count;
        string low = name.ToLowerInvariant();
        string A(int i) => i < n ? Str(a[i]) : throw new FormatException(type + "::" + name + ": argumen kurang");
        string At(int i) => Evaluation.Resolve(A(i), _e.Folder);
        string kind = type.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ? type.Substring(7).ToLowerInvariant() : type.ToLowerInvariant();
        switch (kind)
        {
            case "msbuild": return OfMSBuild(name, low, a, n);

            case "io.path":
                switch (low)
                {
                    case "combine": case "join": return Slashed(n == 0 ? "" : low == "combine" ? Path.Combine(a.Select(Str).ToArray()) : Path.Join(a.Select(Str).ToArray()));
                    case "getfilename": return Path.GetFileName(Unix(A(0)));
                    case "getfilenamewithoutextension": return Path.GetFileNameWithoutExtension(Unix(A(0)));
                    case "getextension": return Path.GetExtension(A(0));
                    case "hasextension": return Path.HasExtension(A(0));
                    case "getdirectoryname": return Slashed(Path.GetDirectoryName(Unix(A(0))));
                    case "getfullpath": return n > 1 ? Evaluation.Resolve(A(0), At(1)) : At(0);
                    case "getpathroot": return Slashed(Path.GetPathRoot(A(0)));
                    case "getrelativepath": return Slashed(Path.GetRelativePath(At(0), At(1)));
                    case "ispathrooted": return Path.IsPathRooted(A(0));
                    case "ispathfullyqualified": return Path.IsPathFullyQualified(A(0));
                    case "changeextension": return Path.ChangeExtension(A(0), Str(a[1]));
                    case "gettemppath": return Slashed(Path.GetTempPath());
                    case "gettempfilename": return Slashed(Path.GetTempFileName());
                    case "getrandomfilename": return Path.GetRandomFileName();
                    case "directoryseparatorchar": case "altdirectoryseparatorchar": return "/";
                    case "pathseparator": return Path.PathSeparator.ToString();
                }
                break;

            case "io.file":
                switch (low)
                {
                    case "exists": return File.Exists(At(0));
                    case "readalltext": return File.ReadAllText(At(0));
                    case "readalllines": return File.ReadAllLines(At(0));
                    case "getlastwritetime": return File.GetLastWriteTime(At(0));
                    case "getlastwritetimeutc": return File.GetLastWriteTimeUtc(At(0));
                    case "getcreationtime": return File.GetCreationTime(At(0));
                    case "getattributes": return File.GetAttributes(At(0)).ToString();
                }
                break;

            case "io.directory":
                switch (low)
                {
                    case "exists": return Directory.Exists(At(0));
                    case "getcurrentdirectory": return _e.Folder;
                    case "getparent": return Slashed(Evaluation.Parent(At(0)));
                    case "getlastwritetime": return Directory.GetLastWriteTime(At(0));
                    case "getdirectoryroot": return Slashed(Path.GetPathRoot(At(0)));
                    case "getfiles": case "enumeratefiles": case "getdirectories": case "enumeratedirectories":
                    {
                        bool deep = n > 2 && A(2).Contains("AllDirectories", StringComparison.OrdinalIgnoreCase), files = low.EndsWith("files", StringComparison.Ordinal);
                        var found = new List<string>();
                        void Look(string d)
                        {
                            foreach (var f in files ? Directory.GetFiles(d) : Directory.GetDirectories(d)) if (n < 2 || Evaluation.Matches(Path.GetFileName(f), A(1))) found.Add(Slashed(f));
                            if (deep) foreach (var s in Directory.GetDirectories(d)) Look(s);
                        }
                        Look(At(0));
                        return found;
                    }
                }
                break;

            case "environment":
                switch (low)
                {
                    case "getenvironmentvariable": return Environment.GetEnvironmentVariable(A(0));
                    case "expandenvironmentvariables": return Environment.ExpandEnvironmentVariables(A(0));
                    case "getfolderpath": return Slashed(Enum.TryParse<Environment.SpecialFolder>(A(0).Substring(A(0).LastIndexOf('.') + 1), true, out var folder) ? Environment.GetFolderPath(folder) : "");
                    case "machinename": return Environment.MachineName;
                    case "username": return Environment.UserName;
                    case "newline": return Environment.NewLine;
                    case "currentdirectory": return _e.Folder;
                    case "processorcount": return Environment.ProcessorCount;
                    case "tickcount": return Environment.TickCount;
                    case "is64bitoperatingsystem": case "is64bitprocess": return true;
                    case "osversion": return Environment.OSVersion.ToString();
                    case "version": return Environment.Version;
                    case "commandline": return "csc";
                    case "stacktrace": case "userdomainname": return "";
                    case "systemdirectory": return "/";
                }
                break;

            case "string":
                switch (low)
                {
                    case "isnullorempty": return string.IsNullOrEmpty(A(0));
                    case "isnullorwhitespace": return string.IsNullOrWhiteSpace(A(0));
                    case "concat": return string.Concat(a.Select(Str));
                    case "copy": case "new": return n == 0 ? "" : n == 2 && A(0).Length == 1 ? new string(A(0)[0], Int(a[1])) : A(0);
                    case "join": return string.Join(A(0), a.Skip(1).Select(Str));
                    case "format": return string.Format(Same, A(0), a.Skip(1).ToArray());
                    case "equals": return string.Equals(A(0), A(1), n > 2 ? Comparison(a[2]) : StringComparison.Ordinal);
                    case "compare": return n > 2 && (Bool(a[2]) || Comparison(a[2]) == StringComparison.OrdinalIgnoreCase) ? string.Compare(A(0), A(1), StringComparison.OrdinalIgnoreCase) : string.CompareOrdinal(A(0), A(1));
                    case "empty": return "";
                }
                break;

            case "char":
                return low switch
                {
                    "isdigit" => char.IsDigit(A(0)[0]), "isletter" => char.IsLetter(A(0)[0]), "isletterordigit" => char.IsLetterOrDigit(A(0)[0]), "isupper" => char.IsUpper(A(0)[0]), "islower" => char.IsLower(A(0)[0]),
                    "iswhitespace" => char.IsWhiteSpace(A(0)[0]), "toupper" or "toupperinvariant" => char.ToUpperInvariant(A(0)[0]).ToString(), "tolower" or "tolowerinvariant" => char.ToLowerInvariant(A(0)[0]).ToString(),
                    "convertfromutf32" => char.ConvertFromUtf32(Int(a[0])), _ => throw No(type, name, n),
                };

            case "math":
                switch (low)
                {
                    case "max": return Math2(a[0], a[1], Math.Max, Math.Max);
                    case "min": return Math2(a[0], a[1], Math.Min, Math.Min);
                    case "abs": return Math.Abs(Num(a[0]));
                    case "floor": return Math.Floor(Num(a[0]));
                    case "ceiling": return Math.Ceiling(Num(a[0]));
                    case "truncate": return Math.Truncate(Num(a[0]));
                    case "round": return n > 1 ? Math.Round(Num(a[0]), Int(a[1])) : Math.Round(Num(a[0]));
                    case "pow": return Math.Pow(Num(a[0]), Num(a[1]));
                    case "sqrt": return Math.Sqrt(Num(a[0]));
                    case "log": return n > 1 ? Math.Log(Num(a[0]), Num(a[1])) : Math.Log(Num(a[0]));
                    case "log10": return Math.Log10(Num(a[0]));
                    case "sign": return Math.Sign(Num(a[0]));
                    case "pi": return Math.PI;
                    case "e": return Math.E;
                }
                break;

            case "int16": case "int32": case "int64": case "uint32": case "uint64": case "byte": case "sbyte": case "uint16":
                switch (low)
                {
                    case "parse": return n > 1 && A(1).Contains("Hex", StringComparison.OrdinalIgnoreCase) ? long.Parse(A(0), NumberStyles.HexNumber, Same) : long.Parse(A(0), Same);
                    case "maxvalue": return kind switch { "int16" => short.MaxValue, "int32" => int.MaxValue, "int64" => long.MaxValue, "uint32" => (long)uint.MaxValue, "byte" => 255, "sbyte" => 127, "uint16" => 65535, _ => ulong.MaxValue.ToString() };
                    case "minvalue": return kind switch { "int16" => short.MinValue, "int32" => int.MinValue, "int64" => long.MinValue, "sbyte" => -128, _ => 0 };
                    case "tostring": return a[0] is string ? A(0) : ((IFormattable)a[0]).ToString(A(1), Same);
                }
                break;
            case "double": case "single": case "decimal": if (low == "parse") return double.Parse(A(0), Same); break;
            case "boolean": if (low == "parse") return bool.Parse(A(0)); break;

            case "convert":
                switch (low)
                {
                    case "tostring": return n > 1 && int.TryParse(A(1), out int radix) ? Convert.ToString((long)Num(a[0]), radix) : A(0);
                    case "toint32": case "toint64": case "toint16": case "tobyte": case "touint32": return n > 1 ? Convert.ToInt64(A(0), Int(a[1])) : (long)Math.Round(Num(a[0]));
                    case "todouble": case "todecimal": case "tosingle": return Num(a[0]);
                    case "toboolean": return Bool(a[0]);
                    case "todatetime": return DateTime.Parse(A(0), Same);
                    case "tochar": return A(0);
                }
                break;

            case "datetime": case "datetimeoffset":
                switch (low)
                {
                    case "now": return DateTime.Now;
                    case "utcnow": return DateTime.UtcNow;
                    case "today": return DateTime.Today;
                    case "parse": return DateTime.Parse(A(0), Same);
                    case "parseexact": return DateTime.ParseExact(A(0), A(1), Same);
                    case "daysinmonth": return DateTime.DaysInMonth(Int(a[0]), Int(a[1]));
                    case "isleapyear": return DateTime.IsLeapYear(Int(a[0]));
                    case "fromfiletimeutc": return DateTime.FromFileTimeUtc((long)Num(a[0]));
                    case "new": return n >= 6 ? new DateTime(Int(a[0]), Int(a[1]), Int(a[2]), Int(a[3]), Int(a[4]), Int(a[5])) : n == 1 ? new DateTime((long)Num(a[0])) : new DateTime(Int(a[0]), Int(a[1]), Int(a[2]));
                }
                break;
            case "timespan":
                return low switch { "parse" => TimeSpan.Parse(A(0), Same), "fromdays" => TimeSpan.FromDays(Num(a[0])), "fromhours" => TimeSpan.FromHours(Num(a[0])), "fromminutes" => TimeSpan.FromMinutes(Num(a[0])), "fromseconds" => TimeSpan.FromSeconds(Num(a[0])), "fromticks" => TimeSpan.FromTicks((long)Num(a[0])), _ => throw No(type, name, n) };
            case "guid":
                return low switch { "newguid" => Guid.NewGuid(), "parse" or "new" => Guid.Parse(A(0)), "empty" => Guid.Empty, _ => throw No(type, name, n) };
            case "version":
                return low switch { "parse" or "new" => Version.Parse(A(0)), _ => throw No(type, name, n) };

            case "text.regularexpressions.regex":
            {
                RegexOptions Options(int i)
                {
                    var o = RegexOptions.None;
                    if (i < n) foreach (var p in A(i).Split(',', '|')) if (Enum.TryParse<RegexOptions>(p.Trim().Substring(p.Trim().LastIndexOf('.') + 1), true, out var one)) o |= one;
                    return o;
                }
                switch (low)
                {
                    case "ismatch": return Regex.IsMatch(A(0), A(1), Options(2));
                    case "match": return Regex.Match(A(0), A(1), Options(2));
                    case "matches": return Regex.Matches(A(0), A(1), Options(2)).Cast<Match>().ToList();
                    case "replace": return Regex.Replace(A(0), A(1), A(2), Options(3));
                    case "split": return Regex.Split(A(0), A(1), Options(2));
                    case "escape": return Regex.Escape(A(0));
                    case "unescape": return Regex.Unescape(A(0));
                }
                break;
            }

            case "operatingsystem":
                return low switch
                {
                    "iswindows" => IsOS("Windows"), "islinux" => IsOS("Linux"), "ismacos" => IsOS("OSX"),
                    "isandroid" or "isios" or "isfreebsd" or "isbrowser" or "iswasi" or "istvos" or "iswatchos" or "ismaccatalyst" => false, _ => throw No(type, name, n),
                };
            case "runtime.interopservices.runtimeinformation":
                return low switch
                {
                    "isosplatform" => IsOS(A(0)), "osarchitecture" or "processarchitecture" => RuntimeInformation.ProcessArchitecture.ToString(), "osdescription" => RuntimeInformation.OSDescription,
                    "frameworkdescription" => RuntimeInformation.FrameworkDescription, "runtimeidentifier" => _e["NETCoreSdkRuntimeIdentifier"], _ => throw No(type, name, n),
                };
            case "runtime.interopservices.osplatform": return low == "create" ? A(0) : name;
            case "stringcomparison": case "stringsplitoptions": case "globalization.cultureinfo": case "text.regularexpressions.regexoptions": case "io.searchoption": case "globalization.numberstyles": return name;
            case "bitconverter": if (low == "islittleendian") return true; break;
            case "uri":
                return low switch { "escapedatastring" => Uri.EscapeDataString(A(0)), "unescapedatastring" => Uri.UnescapeDataString(A(0)), _ => throw No(type, name, n) };
        }
        throw No("[" + type + "]", name, n);
    }

    static bool IsOS(string name) => name.ToLowerInvariant() switch { "windows" => Path.DirectorySeparatorChar == '\\', "linux" => Path.DirectorySeparatorChar == '/', _ => false };
    static string Slashed(string p) => p?.Replace('\\', '/');
    static string Unix(string p) => p.Replace('\\', '/');

    object OfMSBuild(string name, string low, List<object> a, int n)
    {
        string A(int i) => i < n ? Str(a[i]) : throw new FormatException("[MSBuild]::" + name + ": argumen kurang");
        long L(int i) => (long)Num(a[i]);
        switch (low)
        {
            case "add": return Math2(a[0], a[1], (x, y) => x + y, (x, y) => x + y);
            case "subtract": return Math2(a[0], a[1], (x, y) => x - y, (x, y) => x - y);
            case "multiply": return Math2(a[0], a[1], (x, y) => x * y, (x, y) => x * y);
            case "divide": return Math2(a[0], a[1], (x, y) => x / y, (x, y) => x / y);
            case "modulo": return Math2(a[0], a[1], (x, y) => x % y, (x, y) => x % y);
            case "bitwiseor": return L(0) | L(1);
            case "bitwiseand": return L(0) & L(1);
            case "bitwisexor": return L(0) ^ L(1);
            case "bitwisenot": return ~L(0);
            case "leftshift": return L(0) << (int)L(1);
            case "rightshift": return L(0) >> (int)L(1);
            case "escape": return Escaping.Do(A(0));
            case "unescape": return Escaping.Undo(A(0));
            case "valueordefault": return A(0).Length > 0 ? A(0) : A(1);
            case "ensuretrailingslash": return A(0).Length == 0 || A(0).EndsWith('/') || A(0).EndsWith('\\') ? A(0) : A(0) + "/";
            case "normalizepath": return Evaluation.Resolve(string.Join("/", a.Select(Str)), _e.Folder);
            case "normalizedirectory": return Evaluation.Resolve(string.Join("/", a.Select(Str)), _e.Folder).TrimEnd('/') + "/";
            case "makerelative":
            {
                string from = Evaluation.Resolve(A(0), _e.Folder), to = Evaluation.Resolve(A(1), _e.Folder);
                string r = Slashed(Path.GetRelativePath(from, to));
                return A(1).EndsWith('/') || A(1).EndsWith('\\') ? r.TrimEnd('/') + "/" : r;
            }
            case "getdirectorynameoffileabove": return Evaluation.Above(A(1), Evaluation.Resolve(A(0), _e.Folder)) is string f ? Evaluation.Parent(f) : "";
            case "getpathoffileabove": return Evaluation.Above(A(0), Evaluation.Resolve(n > 1 ? A(1) : _e["MSBuildThisFileDirectory"], _e.Folder)) ?? "";
            case "isosplatform": return IsOS(A(0));
            case "isosunixlike": return !IsOS("Windows");
            case "isosplatformornewer": case "isrunningfromvisualstudio": case "dostaskhostexist": case "doestaskhostexist": return false;
            case "versionequals": return Versions(A(0), A(1)) == 0;
            case "versionnotequals": return Versions(A(0), A(1)) != 0;
            case "versiongreaterthan": return Versions(A(0), A(1)) > 0;
            case "versiongreaterthanorequals": return Versions(A(0), A(1)) >= 0;
            case "versionlessthan": return Versions(A(0), A(1)) < 0;
            case "versionlessthanorequals": return Versions(A(0), A(1)) <= 0;
            case "arefeaturesenabled": return true;
            case "checkfeatureavailability": return "Available";
            case "gettargetframeworkidentifier":
                return Moniker.Short(A(0)) is var m && m.StartsWith("netstandard", StringComparison.Ordinal) ? ".NETStandard" : m.StartsWith("netcoreapp", StringComparison.Ordinal) || m.IndexOf('.') > 0 ? ".NETCoreApp" : m.StartsWith("net", StringComparison.Ordinal) ? ".NETFramework" : "Unsupported";
            case "gettargetframeworkversion":
            {
                string v = Moniker.Short(A(0)).Split('-')[0].TrimStart("abcdefghijklmnopqrstuvwxyz".ToCharArray());
                return v.IndexOf('.') < 0 && v.Length > 1 ? string.Join(".", v.ToCharArray()) : v;
            }
            case "gettargetplatformidentifier": return A(0).IndexOf('-') is > 0 and var d ? A(0).Substring(d + 1).TrimEnd("0123456789.".ToCharArray()) : "";
            case "gettargetplatformversion": return A(0).IndexOf('-') is > 0 and var e ? A(0).Substring(e + 1).TrimStart("abcdefghijklmnopqrstuvwxyz".ToCharArray()) is { Length: > 0 } pv ? pv : "0.0" : "0.0";
            case "istargetframeworkcompatible": return Compatible(Moniker.Short(A(0)), Moniker.Short(A(1)));
            case "intersecttargetframeworks": return string.Join(";", A(0).Split(';').Intersect(A(1).Split(';'), StringComparer.OrdinalIgnoreCase));
            case "stablestringhash":
            {
                // the default one: FNV-1a over the UTF-16 bytes, 32 bits
                uint h = 2166136261;
                foreach (char c in A(0)) { h = (h ^ (byte)c) * 16777619; h = (h ^ (byte)(c >> 8)) * 16777619; }
                return (int)h;
            }
            case "converttobase64": return Convert.ToBase64String(Encoding.UTF8.GetBytes(A(0)));
            case "convertfrombase64": return Encoding.UTF8.GetString(Convert.FromBase64String(A(0)));
            case "substringbyasciichars": { string s = A(0); int from = (int)L(1); return from >= s.Length ? "" : s.Substring(from, Math.Min((int)L(2), s.Length - from)); }
            case "getregistryvalue": case "getregistryvaluefromview": return "";
            case "gettoolsdirectory32": case "gettoolsdirectory64": case "getmsbuildsdkspath": case "getmsbuildextensionspath": case "getcurrenttoolsdirectory": return _e["MSBuildToolsPath"];
            case "getprogramfiles32": case "getvsinstallroot": return "";
            case "registerbuildcheck": return true;
        }
        throw No("[MSBuild]", name, n);
    }

    static int Versions(string a, string b)
    {
        var x = Parts(a);
        var y = Parts(b);
        for (int i = 0; i < 4; i++) if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1;
        return 0;
    }

    static int[] Parts(string v)
    {
        var p = v.Trim().TrimStart('v', 'V').Split('-', '+')[0].Split('.');
        var n = new int[4];
        for (int i = 0; i < p.Length && i < 4; i++) if (!int.TryParse(p[i], out n[i])) throw new FormatException("versi \"" + v + "\" tidak sah");
        return n;
    }

    /// <summary>Whether a <paramref name="target"/> program can use a library
    /// made for <paramref name="library"/>.</summary>
    static bool Compatible(string target, string library)
    {
        if (target == library) return true;
        int plain = target.IndexOf('-');
        string bare = plain > 0 ? target.Substring(0, plain) : target;
        if (library.IndexOf('-') > 0 && (plain < 0 || !target.Substring(plain).StartsWith(library.Substring(library.IndexOf('-')), StringComparison.Ordinal))) return false;
        library = library.Split('-')[0];
        double V(string m, int from) => double.TryParse(m.AsSpan(from), NumberStyles.Float, Same, out double v) ? v : 0;
        bool Core(string m) => m.StartsWith("netcoreapp", StringComparison.Ordinal) || (m.StartsWith("net", StringComparison.Ordinal) && !m.StartsWith("netstandard", StringComparison.Ordinal) && m.IndexOf('.') > 0);
        double Level(string m) => m.StartsWith("netcoreapp", StringComparison.Ordinal) ? V(m, 10) : V(m, 3);
        if (Core(bare)) return library.StartsWith("netstandard", StringComparison.Ordinal) ? V(library, 11) <= 2.1 : Core(library) && Level(library) <= Level(bare);
        if (bare.StartsWith("netstandard", StringComparison.Ordinal)) return library.StartsWith("netstandard", StringComparison.Ordinal) && V(library, 11) <= V(bare, 11);
        if (library.StartsWith("netstandard", StringComparison.Ordinal)) return V(library, 11) <= 2.0;
        return library.StartsWith("net", StringComparison.Ordinal) && string.CompareOrdinal(library, bare) <= 0;
    }
}
