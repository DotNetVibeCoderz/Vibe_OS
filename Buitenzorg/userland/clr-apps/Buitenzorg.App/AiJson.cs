// A small JSON reader/writer for the cloud AI clients (Buitenzorg.AI).
// Values: Dictionary<string, object?> (objects), List<object?> (arrays),
// string, double, bool, null. The reader walks a char[] -- on RustCLR a
// string is UTF-8, so indexing it is O(position) and a 2 MB response (a
// base64 picture) would take minutes; a char array is O(1).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Buitenzorg.AI;

public static class Json
{
    public static object? Parse(string text)
    {
        var c = text.ToCharArray();
        int p = 0;
        var v = Value(c, ref p);
        Ws(c, ref p);
        if (p != c.Length) throw new FormatException("JSON: unexpected text at " + p);
        return v;
    }

    static void Ws(char[] c, ref int p)
    {
        while (p < c.Length && (c[p] == ' ' || c[p] == '\t' || c[p] == '\n' || c[p] == '\r')) p++;
    }

    static object? Value(char[] c, ref int p)
    {
        Ws(c, ref p);
        if (p >= c.Length) throw new FormatException("JSON: unexpected end");
        char ch = c[p];
        if (ch == '{')
        {
            p++;
            var o = new Dictionary<string, object?>();
            Ws(c, ref p);
            if (p < c.Length && c[p] == '}') { p++; return o; }
            while (true)
            {
                Ws(c, ref p);
                string k = Str(c, ref p);
                Ws(c, ref p);
                if (p >= c.Length || c[p] != ':') throw new FormatException("JSON: ':' expected at " + p);
                p++;
                o[k] = Value(c, ref p);
                Ws(c, ref p);
                if (p < c.Length && c[p] == ',') { p++; continue; }
                if (p < c.Length && c[p] == '}') { p++; return o; }
                throw new FormatException("JSON: ',' or '}' expected at " + p);
            }
        }
        if (ch == '[')
        {
            p++;
            var a = new List<object?>();
            Ws(c, ref p);
            if (p < c.Length && c[p] == ']') { p++; return a; }
            while (true)
            {
                a.Add(Value(c, ref p));
                Ws(c, ref p);
                if (p < c.Length && c[p] == ',') { p++; continue; }
                if (p < c.Length && c[p] == ']') { p++; return a; }
                throw new FormatException("JSON: ',' or ']' expected at " + p);
            }
        }
        if (ch == '"') return Str(c, ref p);
        if (Word(c, ref p, "true")) return true;
        if (Word(c, ref p, "false")) return false;
        if (Word(c, ref p, "null")) return null;
        int s = p;
        while (p < c.Length && (char.IsDigit(c[p]) || c[p] == '-' || c[p] == '+' || c[p] == '.' || c[p] == 'e' || c[p] == 'E')) p++;
        if (p == s) throw new FormatException("JSON: unexpected '" + ch + "' at " + p);
        return double.Parse(new string(c, s, p - s), CultureInfo.InvariantCulture);
    }

    static bool Word(char[] c, ref int p, string w)
    {
        if (p + w.Length > c.Length) return false;
        for (int i = 0; i < w.Length; i++) if (c[p + i] != w[i]) return false;
        p += w.Length;
        return true;
    }

    static string Str(char[] c, ref int p)
    {
        if (p >= c.Length || c[p] != '"') throw new FormatException("JSON: string expected at " + p);
        p++;
        // the common case: no escapes -- one copy
        int s = p;
        while (p < c.Length && c[p] != '"' && c[p] != '\\') p++;
        if (p < c.Length && c[p] == '"') { p++; return new string(c, s, p - 1 - s); }
        var sb = new StringBuilder();
        sb.Append(c, s, p - s);
        while (p < c.Length)
        {
            char ch = c[p++];
            if (ch == '"') return sb.ToString();
            if (ch != '\\') { sb.Append(ch); continue; }
            if (p >= c.Length) break;
            char e = c[p++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'u':
                    if (p + 4 > c.Length) throw new FormatException("JSON: bad \\u escape");
                    sb.Append((char)int.Parse(new string(c, p, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    p += 4;
                    break;
                default: sb.Append(e); break;
            }
        }
        throw new FormatException("JSON: unterminated string");
    }

    /// <summary>A JSON text for a value built from dictionaries, lists, strings, numbers, bools and null.</summary>
    public static string Write(object? v)
    {
        var sb = new StringBuilder();
        Write(sb, v);
        return sb.ToString();
    }

    static void Write(StringBuilder sb, object? v)
    {
        switch (v)
        {
            case null: sb.Append("null"); break;
            case string s: Quote(sb, s); break;
            case bool b: sb.Append(b ? "true" : "false"); break;
            case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
            case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
            case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
            case Dictionary<string, object?> o:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in o)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Quote(sb, kv.Key);
                        sb.Append(':');
                        Write(sb, kv.Value);
                    }
                    sb.Append('}');
                    break;
                }
            case List<object?> a:
                {
                    sb.Append('[');
                    for (int i = 0; i < a.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Write(sb, a[i]);
                    }
                    sb.Append(']');
                    break;
                }
            default: Quote(sb, v.ToString() ?? ""); break;
        }
    }

    static void Quote(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (char ch in s)
        {
            switch (ch)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (ch < ' ') sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(ch);
                    break;
            }
        }
        sb.Append('"');
    }

    // ---- reading helpers ----

    public static object? At(object? v, params object[] path)
    {
        foreach (var k in path)
        {
            if (k is string s && v is Dictionary<string, object?> o) v = o.TryGetValue(s, out var x) ? x : null;
            else if (k is int i && v is List<object?> a) v = i >= 0 && i < a.Count ? a[i] : null;
            else return null;
        }
        return v;
    }

    public static string? Str(object? v, params object[] path) => At(v, path) as string;

    public static double Num(object? v, double fallback, params object[] path) => At(v, path) is double d ? d : fallback;

    public static Dictionary<string, object?> Obj(params object?[] kv)
    {
        var o = new Dictionary<string, object?>();
        for (int i = 0; i + 1 < kv.Length; i += 2) o[(string)kv[i]!] = kv[i + 1];
        return o;
    }

    public static List<object?> Arr(params object?[] items) => new List<object?>(items);
}
