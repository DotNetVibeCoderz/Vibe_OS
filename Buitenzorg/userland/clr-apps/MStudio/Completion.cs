// Code completion for Buitenzorg Studio ("IntelliSense"): what may come at
// the caret, and the signature of the call the caret is in.
//
// It reads the document itself -- no compiler: Roslyn takes minutes on the
// device, so this runs on every keystroke instead. Suggestions come from
//   * the API each language really has here (Api below: the UI-script calls
//     of scriptui.rs, the interpreter's built-ins, the C# types apps use most),
//   * the document's own declarations (functions, classes, variables,
//     parameters; for C# also each variable's type, so `xs.` lists List
//     members when `var xs = new List<int>()`),
//   * the language's keywords,
//   * every other word in the document (lowest rank),
// ranked by how they match what was typed: prefix (same case first), then the
// initials of a camelCase / snake_case name ("wl" -> WriteLine), then a
// substring.

namespace MStudio;

public enum ItemKind { Function, Method, Variable, Type, Property, Keyword, Word }

public sealed class CompletionItem
{
    public string Label = "";
    public ItemKind Kind;
    /// <summary>"(a, b)" for something callable, else empty.</summary>
    public string Params = "";
    /// <summary>A short line shown for the selected item.</summary>
    public string Detail = "";
    /// <summary>What a call / property gives ("string", "List<T>", ...; "" = unknown).</summary>
    public string Returns = "";
    /// <summary>Further signatures of the same name (overloads), after this one.</summary>
    public List<CompletionItem> Overloads = new List<CompletionItem>();
    internal int Score;
    internal int Rank; // by where it came from: document 0, API 1, keyword 2, word 3

    public bool Callable => Params.Length > 0;
    public string Signature => Label + Params;
    /// <summary>What accepting it inserts: a callable without parameters
    /// gets its "()", one with parameters an open "(".</summary>
    public string InsertText => !Callable ? Label : Params == "()" && Overloads.TrueForAll(o => o.Params == "()") ? Label + "()" : Label + "(";
}

public sealed class CompletionResult
{
    /// <summary>Column where the replaced word starts (the caret is the end).</summary>
    public int Start;
    public string Prefix = "";
    /// <summary>After a '.': what it was applied to ("Console", "xs").</summary>
    public string Receiver = "";
    public List<CompletionItem> Items = new List<CompletionItem>();
}

public sealed class SignatureHelp
{
    public string Name = "";
    public string[] Parameters = new string[0];
    public int Active;
    public string Detail = "";
    /// <summary>Every overload's parameter list; `Index` is the one shown.</summary>
    public List<string[]> Overloads = new List<string[]>();
    public List<string> Details = new List<string>();
    public int Index;
    public int Count => Overloads.Count;
}

public static class Completion
{
    public const int MaxItems = 60;

    static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    // ---- context --------------------------------------------------------------

    /// <summary>Suggestions at (line, col) (0-based). Empty Items = nothing
    /// to offer. With `explicitly` false (typing) nothing is offered inside a
    /// string or comment, or before anything was typed outside a member access.</summary>
    public static CompletionResult At(string lang, IReadOnlyList<string> lines, int line, int col, bool explicitly)
    {
        var r = new CompletionResult();
        string text = lines[line];
        col = Math.Min(col, text.Length);
        int start = col;
        while (start > 0 && IsWordChar(text[start - 1])) start--;
        r.Start = start;
        r.Prefix = text.Substring(start, col - start);
        if (r.Prefix.Length > 0 && char.IsDigit(r.Prefix[0])) return r; // a number
        if (!explicitly && InStringOrComment(lang, lines, line, start)) return r;
        bool member = start > 0 && text[start - 1] == '.';
        string receiverType = "";
        if (member)
        {
            r.Receiver = ReceiverBefore(text, start - 1);
            if (lang == "cs" || lang == "csx")
            {
                string expr = ExpressionBefore(text, start - 1);
                if (expr.Length > 0 && expr != r.Receiver) receiverType = ExprType(lang, Symbols.Of(lang, lines), expr, line, 0) ?? "";
                if (r.Receiver.Length == 0) r.Receiver = expr;
            }
            if (r.Receiver.Length == 0) return r;
        }
        else if (!explicitly && r.Prefix.Length == 0) return r;

        var seen = new HashSet<string>();
        var all = new List<CompletionItem>();
        var byLabel = new Dictionary<string, CompletionItem>();
        void Add(CompletionItem it)
        {
            if (it.Label.Length == 0) return;
            if (!seen.Add(it.Label))
            {
                // a second signature of the same name = an overload of the first
                if (it.Callable && byLabel.TryGetValue(it.Label, out var first) && first.Callable && first.Params != it.Params) first.Overloads.Add(it);
                return;
            }
            byLabel[it.Label] = it;
            all.Add(it);
        }
        if (member)
        {
            var doc = Symbols.Of(lang, lines);
            string type = receiverType.Length > 0 ? receiverType : doc.TypeOf(r.Receiver, line) ?? r.Receiver;
            string key = TypeKey(type);
            foreach (var it in doc.MembersOf(key)) { it.Rank = 0; it.Returns = Subst(it.Returns, type); Add(it); }
            foreach (var it in Api.Members(lang, key)) { it.Rank = 1; it.Returns = Subst(it.Returns, type); Add(it); }
        }
        else
        {
            var doc = Symbols.Of(lang, lines);
            foreach (var it in doc.Visible(line)) { it.Rank = 0; Add(it); }
            foreach (var it in Api.Globals(lang)) { it.Rank = 1; Add(it); }
            foreach (var k in Api.Keywords(lang)) Add(new CompletionItem { Label = k, Kind = ItemKind.Keyword, Rank = 2, Detail = "kata kunci" });
            foreach (var w in doc.Words)
                if (!(w.Line == line && w.Col == start)) Add(new CompletionItem { Label = w.Text, Kind = ItemKind.Word, Rank = 3, Detail = "kata di dokumen" });
        }
        foreach (var it in all)
        {
            if (it.Overloads.Count > 0) it.Detail += "  (+" + it.Overloads.Count + " overload)";
            it.Score = Match(it.Label, r.Prefix);
            if (it.Score >= 0 && !(it.Label == r.Prefix && it.Kind == ItemKind.Word)) r.Items.Add(it);
        }
        r.Items.Sort((a, b) =>
            a.Score != b.Score ? a.Score.CompareTo(b.Score)
            : a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank)
            : string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase));
        if (r.Items.Count > MaxItems) r.Items.RemoveRange(MaxItems, r.Items.Count - MaxItems);
        return r;
    }

    /// <summary>0 = prefix with the same case, 1 = prefix ignoring case,
    /// 2 = the typed letters are the name's word initials, 3 = substring,
    /// -1 = no match. An empty prefix matches everything (0).</summary>
    public static int Match(string label, string prefix)
    {
        if (prefix.Length == 0) return 0;
        if (label.StartsWith(prefix, StringComparison.Ordinal)) return 0;
        if (label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return 1;
        if (Initials(label, prefix)) return 2;
        if (prefix.Length >= 2 && label.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) > 0) return 3;
        return -1;
    }

    // "wl" matches WriteLine, "gtl" matches get_text_len: each typed letter is
    // the next word start (an upper-case letter, a letter after '_', or the first)
    static bool Initials(string label, string prefix)
    {
        if (prefix.Length < 2) return false;
        int p = 0;
        for (int i = 0; i < label.Length && p < prefix.Length; i++)
        {
            char c = label[i];
            bool wordStart = i == 0 || char.IsUpper(c) && !char.IsUpper(label[i - 1]) || label[i - 1] == '_' && c != '_';
            if (wordStart && char.ToLowerInvariant(c) == char.ToLowerInvariant(prefix[p])) p++;
        }
        return p == prefix.Length;
    }

    /// <summary>The identifier chain that ends just before `dot`
    /// ("Console", "this.items" -> "items", "Files" ...); empty for a call or index result.</summary>
    static string ReceiverBefore(string text, int dot)
    {
        int e = dot;
        int s = e;
        while (s > 0 && IsWordChar(text[s - 1])) s--;
        if (s == e) return "";
        // a generic type name `List<int>.` is not handled; `x?.` is
        return text.Substring(s, e - s);
    }

    internal static bool InStringOrComment(string lang, IReadOnlyList<string> lines, int line, int col)
    {
        bool inBlock = Syntax.StateBefore(lines, line, lang);
        string text = lines[line];
        foreach (var s in Syntax.Line(text, lang, ref inBlock))
            if (col > s.Start && col <= s.Start + s.Length && (s.Kind == Tk.Str || s.Kind == Tk.Comment))
                return !(s.Kind == Tk.Str && col == s.Start + s.Length && s.Length > 1 && text[s.Start + s.Length - 1] == text[s.Start]);
        return false;
    }

    // ---- signature help ----------------------------------------------------------

    /// <summary>The call the caret is inside on its line, with the argument it is at; null = none.</summary>
    public static SignatureHelp? Signature(string lang, IReadOnlyList<string> lines, int line, int col)
    {
        string text = lines[line];
        col = Math.Min(col, text.Length);
        int depth = 0, commas = 0;
        char quote = '\0';
        // walk back to the unmatched '(' (strings skipped roughly: counted from the start)
        var inStr = new bool[col + 1];
        for (int i = 0; i < col; i++)
        {
            char c = text[i];
            if (quote != '\0') { inStr[i] = true; if (c == '\\') { i++; if (i < col) inStr[i] = true; } else if (c == quote) quote = '\0'; }
            else if (c == '"' || c == '\'' || c == '`') { quote = c; inStr[i] = true; }
        }
        if (quote != '\0' && lang != "py" && lang != "sh") { /* inside an unterminated string: still a call */ }
        for (int i = col - 1; i >= 0; i--)
        {
            if (inStr[i]) continue;
            char c = text[i];
            if (c == ')' || c == ']' || c == '}') depth++;
            else if (c == '(' || c == '[' || c == '{')
            {
                if (depth > 0) { depth--; continue; }
                if (c != '(') return null;
                int e = i;
                while (e > 0 && text[e - 1] == ' ') e--;
                int s = e;
                while (s > 0 && IsWordChar(text[s - 1])) s--;
                if (s == e) return null;
                string name = text.Substring(s, e - s);
                string receiver = "";
                if (s > 0 && text[s - 1] == '.')
                {
                    receiver = ReceiverBefore(text, s - 1);
                    if (lang == "cs" || lang == "csx")
                    {
                        string expr = ExpressionBefore(text, s - 1);
                        if (expr.Length > 0 && expr != receiver) receiver = "\u0002" + expr;
                        else if (receiver.Length == 0) receiver = expr;
                    }
                }
                var all = FindAll(lang, lines, line, name, receiver);
                all.RemoveAll(it => !it.Callable);
                if (all.Count == 0) return null;
                var help = new SignatureHelp { Name = all[0].Label };
                foreach (var it in all)
                {
                    string inner = it.Params.Substring(1, it.Params.Length - 2);
                    help.Overloads.Add(inner.Length == 0 ? new string[0] : SplitParams(inner));
                    help.Details.Add(it.Detail);
                }
                // the first overload that takes as many arguments as typed so far
                int pick = -1;
                for (int k = 0; k < help.Overloads.Count; k++)
                    if (help.Overloads[k].Length > commas || help.Overloads[k].Length > 0 && help.Overloads[k][help.Overloads[k].Length - 1].StartsWith("params ")) { pick = k; break; }
                help.Index = pick < 0 ? help.Overloads.Count - 1 : pick;
                Choose(help, help.Index, commas);
                return help;
            }
            else if (c == ',' && depth == 0) commas++;
        }
        return null;
    }

    static string[] SplitParams(string inner)
    {
        var list = new List<string>();
        int depth = 0, start = 0;
        for (int i = 0; i < inner.Length; i++)
        {
            char c = inner[i];
            if (c == '<' || c == '[' || c == '(') depth++;
            else if (c == '>' || c == ']' || c == ')') depth--;
            else if (c == ',' && depth == 0) { list.Add(inner.Substring(start, i - start).Trim()); start = i + 1; }
        }
        list.Add(inner.Substring(start).Trim());
        return list.ToArray();
    }

    /// <summary>Shows overload `index` of `help` with the argument the caret is at.</summary>
    public static void Choose(SignatureHelp help, int index, int arg)
    {
        if (help.Overloads.Count == 0) return;
        index = ((index % help.Count) + help.Count) % help.Count;
        help.Index = index;
        help.Parameters = help.Overloads[index];
        help.Detail = help.Details[index];
        help.Active = Math.Min(arg, Math.Max(0, help.Parameters.Length - 1));
    }

    /// <summary>Every signature named `name` at the caret: the document's
    /// first, then the API's (overloads in the order they are listed).
    /// `receiver` is a variable or type name, or U+0002 + an expression.</summary>
    static List<CompletionItem> FindAll(string lang, IReadOnlyList<string> lines, int line, string name, string receiver)
    {
        var doc = Symbols.Of(lang, lines);
        var found = new List<CompletionItem>();
        if (receiver.Length > 0)
        {
            string type = receiver[0] == '\u0002' ? ExprType(lang, doc, receiver.Substring(1), line, 0) ?? "" : doc.TypeOf(receiver, line) ?? receiver;
            string key = TypeKey(type);
            foreach (var it in doc.MembersOf(key)) if (it.Label == name) found.Add(it);
            foreach (var it in Api.Members(lang, key)) if (it.Label == name) found.Add(it);
            return found;
        }
        foreach (var it in doc.Visible(line)) if (it.Label == name && it.Callable) found.Add(it);
        if (found.Count > 0) return found;
        foreach (var it in Api.Globals(lang)) if (it.Label == name) found.Add(it);
        if (found.Count > 0) return found;
        if (lang == "cs" || lang == "csx")
        {
            foreach (var it in doc.MembersOf(name)) if (it.Label == name && it.Callable) found.Add(it); // the document's constructors
            foreach (var it in Api.Members(lang, name))
                if (it.Label == ".ctor") found.Add(new CompletionItem { Label = name, Kind = ItemKind.Type, Params = it.Params, Detail = name + it.Params + "  -- " + it.Detail });
        }
        return found;
    }

    // ---- expression types (C#) ---------------------------------------------------------------

    /// <summary>The lookup key of a type: "List<int>" -> "List", "int[]" -> "Array".</summary>
    public static string TypeKey(string t)
    {
        t = t.Trim().TrimEnd('?');
        if (t.EndsWith("]")) return "Array";
        int lt = t.IndexOf('<');
        if (lt > 0) t = t.Substring(0, lt);
        int dot = t.LastIndexOf('.');
        if (dot >= 0) t = t.Substring(dot + 1);
        return t switch { "String" => "string", "Int32" => "int", "Double" => "double", "Char" => "char", _ => t };
    }

    /// <summary>The generic arguments of a type ("Dictionary<string, int>" -> [string, int]; "int[]" -> [int]).</summary>
    public static List<string> TypeArgs(string t)
    {
        var args = new List<string>();
        t = t.Trim().TrimEnd('?');
        if (t.EndsWith("[]")) { args.Add(t.Substring(0, t.Length - 2)); return args; }
        int lt = t.IndexOf('<');
        if (lt < 0 || !t.EndsWith(">")) return args;
        string inner = t.Substring(lt + 1, t.Length - lt - 2);
        int depth = 0, start = 0;
        for (int i = 0; i < inner.Length; i++)
        {
            if (inner[i] == '<') depth++;
            else if (inner[i] == '>') depth--;
            else if (inner[i] == ',' && depth == 0) { args.Add(inner.Substring(start, i - start).Trim()); start = i + 1; }
        }
        args.Add(inner.Substring(start).Trim());
        return args;
    }

    /// <summary>A member's declared type with the receiver's generic
    /// arguments put in: T (first), K / V (a dictionary's key / value).</summary>
    public static string Subst(string declared, string receiver)
    {
        if (declared.Length == 0) return declared;
        var args = TypeArgs(receiver);
        if (args.Count == 0) return declared;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < declared.Length;)
        {
            if (IsWordChar(declared[i]))
            {
                int s = i;
                while (i < declared.Length && IsWordChar(declared[i])) i++;
                string word = declared.Substring(s, i - s);
                sb.Append(word == "T" || word == "K" ? args[0] : word == "V" ? args[args.Count > 1 ? 1 : 0] : word);
            }
            else sb.Append(declared[i++]);
        }
        return sb.ToString();
    }

    /// <summary>The whole expression that ends just before `dot`: a chain of
    /// names, calls `f(..)`, indexes `[..]`, string / char literals and
    /// `new T(..)` ("s.Trim()", "\"x\"", "new List<int>()", "xs[0].Name").</summary>
    public static string ExpressionBefore(string text, int dot)
    {
        int i = dot;
        while (i > 0)
        {
            char c = text[i - 1];
            if (c == ')' || c == ']')
            {
                char open = c == ')' ? '(' : '[';
                int depth = 0, j = i - 1;
                for (; j >= 0; j--)
                {
                    if (text[j] == c) depth++;
                    else if (text[j] == open) { depth--; if (depth == 0) break; }
                }
                if (j < 0) return "";
                i = j;
                continue; // the name of the call / indexed thing comes next
            }
            if (c == '"' || c == '\'')
            {
                int j = i - 2;
                while (j >= 0 && !(text[j] == c && (j == 0 || text[j - 1] != '\\'))) j--;
                if (j < 0) return "";
                i = j;
                if (i > 0 && (text[i - 1] == '$' || text[i - 1] == '@')) i--;
                break;
            }
            if (IsWordChar(c) || c == '>')
            {
                int j = i;
                if (c == '>')
                {
                    // generic arguments of `new List<int>(`
                    int depth = 0;
                    for (j = i - 1; j >= 0; j--)
                    {
                        if (text[j] == '>') depth++;
                        else if (text[j] == '<') { depth--; if (depth == 0) break; }
                    }
                    if (j < 0) return "";
                }
                while (j > 0 && IsWordChar(text[j - 1])) j--;
                if (j == i) break;
                i = j;
                if (i >= 4 && text.Substring(i - 4, 4) == "new ") { i -= 4; break; }
                if (i > 0 && text[i - 1] == '.') { i--; if (i > 0 && text[i - 1] == '?') i--; continue; }
                break;
            }
            break;
        }
        return text.Substring(i, dot - i).Trim();
    }

    /// <summary>The type of a C# expression (see `ExpressionBefore`), or null.</summary>
    public static string? ExprType(string lang, Symbols doc, string expr, int line, int depth)
    {
        if (depth > 4 || expr.Length == 0) return null;
        int i = 0;
        string? type;
        string Word()
        {
            int s = i;
            while (i < expr.Length && IsWordChar(expr[i])) i++;
            return expr.Substring(s, i - s);
        }
        // skips a balanced group starting at expr[i]; returns how many arguments it held
        int Group()
        {
            int d = 0, args = 0;
            bool any = false;
            char q = '\0';
            for (; i < expr.Length; i++)
            {
                char ch = expr[i];
                if (q != '\0') { if (ch == '\\') i++; else if (ch == q) q = '\0'; continue; }
                if (ch == '"' || ch == '\'') { q = ch; any = true; continue; }
                if (ch == '(' || ch == '[' || ch == '<') { d++; if (d == 1) continue; }
                else if (ch == ')' || ch == ']' || ch == '>') { d--; if (d == 0) { i++; return any ? args + 1 : 0; } }
                else if (ch == ',' && d == 1) args++;
                if (ch != ' ') any = true;
            }
            return any ? args + 1 : 0;
        }
        char h = expr[0];
        if (h == '"' || h == '$' || h == '@')
        {
            type = "string";
            int j = expr.IndexOf('"') + 1;
            while (j < expr.Length && !(expr[j] == '"' && expr[j - 1] != '\\')) j++;
            i = j + 1;
        }
        else if (h == '\'')
        {
            type = "char";
            int j = 1;
            while (j < expr.Length && !(expr[j] == '\'' && expr[j - 1] != '\\')) j++;
            i = j + 1;
        }
        else if (char.IsDigit(h))
        {
            int s = i;
            while (i < expr.Length && (char.IsLetterOrDigit(expr[i]) || expr[i] == '.' && i + 1 < expr.Length && char.IsDigit(expr[i + 1]))) i++;
            string num = expr.Substring(s, i - s);
            type = num.Contains('.') || num.EndsWith("d") ? "double" : num.EndsWith("L") ? "long" : "int";
        }
        else if (expr.StartsWith("new "))
        {
            i = 4;
            int s = i;
            Word();
            if (i < expr.Length && expr[i] == '<') Group();
            string name = expr.Substring(s, i - s);
            if (i < expr.Length && expr[i] == '[') { Group(); type = name + "[]"; }
            else { if (i < expr.Length && expr[i] == '(') Group(); type = name; }
        }
        else if (IsWordChar(h))
        {
            string name = Word();
            if (i < expr.Length && expr[i] == '(') type = ReturnOf(lang, doc, null, name, Group(), line);
            else
            {
                type = doc.TypeOf(name, line, depth);
                if (type == null && (Api.IsKnownType(lang, name) || doc.IsType(name))) type = name; // static access: Type.Member
            }
        }
        else return null;
        // the chain
        while (type != null && i < expr.Length)
        {
            char c = expr[i];
            if (c == '?' || c == '!' || c == ' ') { i++; continue; }
            if (c == '.')
            {
                i++;
                string name = Word();
                if (name.Length == 0) return null;
                int argc = -1;
                if (i < expr.Length && expr[i] == '(') argc = Group();
                type = ReturnOf(lang, doc, type, name, argc, line);
                continue;
            }
            if (c == '[')
            {
                Group();
                string key = TypeKey(type);
                var args = TypeArgs(type);
                type = key == "string" ? "char"
                    : (key == "Array" || key == "List") && args.Count > 0 ? args[0]
                    : key == "Dictionary" && args.Count > 1 ? args[1] : null;
                continue;
            }
            return null;
        }
        return type;
    }

    /// <summary>What member `name` of `type` (null = a function of the
    /// document) gives; among overloads, the one taking `argc` arguments
    /// (-1 = a property, no call).</summary>
    static string? ReturnOf(string lang, Symbols doc, string? type, string name, int argc, int line)
    {
        var cands = new List<CompletionItem>();
        if (type == null)
        {
            foreach (var it in doc.Visible(line)) if (it.Label == name && it.Callable) cands.Add(it);
        }
        else
        {
            string key = TypeKey(type);
            foreach (var it in doc.MembersOf(key)) if (it.Label == name) cands.Add(it);
            foreach (var it in Api.Members(lang, key)) if (it.Label == name) cands.Add(it);
        }
        if (cands.Count == 0) return null;
        var best = cands[0];
        foreach (var it in cands)
        {
            int n = !it.Callable ? -1 : it.Params == "()" ? 0 : SplitParams(it.Params.Substring(1, it.Params.Length - 2)).Length;
            if (n == argc) { best = it; break; }
        }
        if (best.Returns.Length == 0 || best.Returns == "void") return null;
        return type == null ? best.Returns : Subst(best.Returns, type);
    }
}

// ---- the document's own declarations ---------------------------------------------------

public sealed class Symbols
{
    public readonly struct WordAt
    {
        public readonly string Text; public readonly int Line, Col;
        public WordAt(string t, int l, int c) { Text = t; Line = l; Col = c; }
    }

    sealed class Decl
    {
        public string Name = "", Type = "", Params = "", Owner = "";
        /// <summary>`var x = EXPR` (type from the expression when asked); U+0003 + EXPR = `foreach (var x in EXPR)`.</summary>
        public string Init = "";
        public ItemKind Kind;
        public int Line, EndLine = int.MaxValue; // visible from Line (a local) to EndLine
    }

    readonly List<Decl> _decls = new List<Decl>();
    public readonly List<WordAt> Words = new List<WordAt>();

    // one cache: the last document scanned (the editor asks several times per key)
    static string _lastKey = "";
    static Symbols? _last;

    public static Symbols Of(string lang, IReadOnlyList<string> lines)
    {
        var sb = new System.Text.StringBuilder(lang);
        foreach (var l in lines) sb.Append('\n').Append(l);
        string key = sb.ToString();
        if (_last != null && key == _lastKey) return _last;
        var s = new Symbols { _lang = lang };
        s.Scan(lang, lines);
        _lastKey = key;
        _last = s;
        return s;
    }

    static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    static readonly HashSet<string> NotTypes = new HashSet<string>
    {
        "return", "new", "else", "case", "goto", "throw", "await", "yield", "using", "namespace", "in", "is", "as",
        "out", "ref", "params", "this", "base", "typeof", "sizeof", "default", "if", "while", "for", "foreach", "switch",
        "catch", "lock", "do", "try", "finally", "operator", "delegate", "event", "get", "set", "init", "add", "remove",
        "public", "private", "protected", "internal", "static", "readonly", "const", "override", "virtual", "abstract",
        "sealed", "async", "unsafe", "extern", "partial", "new", "volatile", "fixed", "class", "struct", "interface",
        "enum", "record", "not", "and", "or", "with", "when", "select", "from", "where", "let",
    };
    static readonly HashSet<string> Modifiers = new HashSet<string>
    {
        "public", "private", "protected", "internal", "static", "readonly", "const", "override", "virtual", "abstract",
        "sealed", "async", "unsafe", "extern", "partial", "new", "volatile",
    };

    void Scan(string lang, IReadOnlyList<string> lines)
    {
        bool inBlock = false;
        // C#: which class a line belongs to (brace depth when the class opened)
        var owners = new List<(string Name, int Depth)>();
        int depth = 0;
        // functions: their parameters are visible until the body's closing brace
        var openFns = new List<(Decl Fn, int Depth)>();
        for (int li = 0; li < lines.Count; li++)
        {
            string text = lines[li];
            var code = new System.Text.StringBuilder();
            // the line without strings and comments (kept as spaces: columns stay)
            int pos = 0;
            foreach (var sp in Syntax.Line(text, lang, ref inBlock))
            {
                while (pos < sp.Start) { code.Append(' '); pos++; }
                bool blank = sp.Kind == Tk.Str || sp.Kind == Tk.Comment;
                for (int i = 0; i < sp.Length; i++) code.Append(blank ? ' ' : text[sp.Start + i]);
                pos = sp.Start + sp.Length;
            }
            while (pos < text.Length) { code.Append(' '); pos++; }
            string c = code.ToString();
            // words
            for (int i = 0; i < c.Length;)
            {
                if (IsWordChar(c[i]) && (i == 0 || !IsWordChar(c[i - 1])))
                {
                    int s = i;
                    while (i < c.Length && IsWordChar(c[i])) i++;
                    string w = c.Substring(s, i - s);
                    // every occurrence: the one being typed is told apart by its position
                    if (w.Length >= 3 && !char.IsDigit(w[0])) Words.Add(new WordAt(w, li, s));
                }
                else i++;
            }
            switch (lang)
            {
                case "js": case "ts": ScanJs(c, text, li); break;
                case "py": ScanPy(c, text, li); break;
                case "sh": ScanSh(c, li); break;
                case "cs": case "csx": ScanCs(c, text, li, owners.Count > 0 ? owners[owners.Count - 1].Name : ""); break;
            }
            // braces: class ownership and the end of function bodies
            foreach (char ch in c)
            {
                if (ch == '{')
                {
                    depth++;
                    if (_pendingClass != null) { owners.Add((_pendingClass, depth)); _pendingClass = null; }
                    if (_pendingFn != null) { openFns.Add((_pendingFn, depth)); _pendingFn = null; }
                }
                else if (ch == '}')
                {
                    if (owners.Count > 0 && owners[owners.Count - 1].Depth == depth) owners.RemoveAt(owners.Count - 1);
                    for (int k = openFns.Count - 1; k >= 0; k--)
                        if (openFns[k].Depth == depth)
                        {
                            foreach (var d in _decls) if (d.Owner == "\u0001" + openFns[k].Fn.Name + openFns[k].Fn.Line) d.EndLine = li;
                            openFns.RemoveAt(k);
                        }
                    depth--;
                }
            }
            if (lang == "py") EndPyScopes(lines, li);
        }
        // words that duplicate a declaration add nothing
        var names = new HashSet<string>();
        foreach (var d in _decls) names.Add(d.Name);
        Words.RemoveAll(w => names.Contains(w.Text));
    }

    string? _pendingClass;
    Decl? _pendingFn;

    void AddParams(Decl fn, string paramList, bool typed)
    {
        foreach (var p0 in paramList.Split(','))
        {
            string p = p0.Trim();
            int eq = p.IndexOf('=');
            if (eq >= 0) p = p.Substring(0, eq).Trim();
            if (p.Length == 0) continue;
            string type = "", name = p;
            if (typed)
            {
                // C# "List<int> xs" / "ref int x"; TS "x: number"
                int sp = p.LastIndexOf(' ');
                if (sp > 0) { type = p.Substring(0, sp).Trim(); name = p.Substring(sp + 1); }
            }
            int colon = name.IndexOf(':');
            if (colon >= 0) { type = name.Substring(colon + 1).Trim(); name = name.Substring(0, colon).Trim(); }
            name = name.TrimStart('*', '&', '.').Trim();
            if (name.Length == 0 || !IsWordChar(name[0])) continue;
            foreach (var m in Modifiers) if (type.StartsWith(m + " ")) type = type.Substring(m.Length + 1);
            if (type.StartsWith("ref ") || type.StartsWith("out ") || type.StartsWith("in ")) type = type.Substring(type.IndexOf(' ') + 1);
            _decls.Add(new Decl { Name = name, Type = FullType(type), Kind = ItemKind.Variable, Line = fn.Line, Owner = "\u0001" + fn.Name + fn.Line });
        }
    }

    static string BaseType(string t)
    {
        t = t.Trim().TrimEnd('?');
        int lt = t.IndexOf('<');
        if (lt > 0) t = t.Substring(0, lt);
        if (t.EndsWith("[]")) return "Array";
        int dot = t.LastIndexOf('.');
        if (dot >= 0) t = t.Substring(dot + 1);
        return t;
    }

    /// <summary>A declared type kept with its generic arguments / array
    /// rank ("List<int>", "string[]"), without `?` and namespace qualifiers.</summary>
    static string FullType(string t)
    {
        t = t.Trim().TrimEnd('?');
        int lt = t.IndexOf('<');
        string head = lt > 0 ? t.Substring(0, lt) : t, tail = lt > 0 ? t.Substring(lt) : "";
        if (lt < 0 && head.EndsWith("[]")) { tail = head.Substring(head.IndexOf('[')); head = head.Substring(0, head.IndexOf('[')); }
        int dot = head.LastIndexOf('.');
        if (dot >= 0) head = head.Substring(dot + 1);
        return head + tail;
    }

    static string ParamText(string c, int open, out int close)
    {
        close = -1;
        int depth = 0;
        for (int i = open; i < c.Length; i++)
        {
            if (c[i] == '(') depth++;
            else if (c[i] == ')') { depth--; if (depth == 0) { close = i; return c.Substring(open + 1, i - open - 1); } }
        }
        return c.Substring(open + 1);
    }

    static string Norm(string ps)
    {
        var parts = new List<string>();
        foreach (var p in ps.Split(',')) { string t = p.Trim(); if (t.Length > 0) parts.Add(t); }
        return "(" + string.Join(", ", parts) + ")";
    }

    static int Skip(string c, int i) { while (i < c.Length && c[i] == ' ') i++; return i; }

    static string WordFrom(string c, int i)
    {
        int s = i;
        while (i < c.Length && IsWordChar(c[i])) i++;
        return c.Substring(s, i - s);
    }

    /// <summary>The kind of literal that starts at `col` of the original line: "string", "number" or "".</summary>
    static string LiteralAt(string text, int col)
    {
        col = Skip(text, col);
        if (col >= text.Length) return "";
        char ch = text[col];
        if (ch == '"' || ch == '\'' || ch == '`' || (ch == '$' || ch == '@') && col + 1 < text.Length && text[col + 1] == '"') return "string";
        if (char.IsDigit(ch)) return "number";
        return "";
    }

    void ScanJs(string c, string text, int li)
    {
        string t = c.TrimStart();
        int ind = c.Length - t.Length;
        foreach (var kw in new[] { "function ", "async function " })
            if (t.StartsWith(kw) || t.StartsWith("export " + kw))
            {
                int at = c.IndexOf("function ", ind) + 9;
                at = Skip(c, at);
                string name = WordFrom(c, at);
                int open = c.IndexOf('(', at);
                if (name.Length == 0 || open < 0) return;
                string ps = ParamText(c, open, out _);
                var fn = new Decl { Name = name, Kind = ItemKind.Function, Params = Norm(ps), Line = 0 };
                _decls.Add(fn);
                var scope = new Decl { Name = name, Line = li };
                AddParams(scope, ps, false);
                _pendingFn = scope;
                return;
            }
        if (t.StartsWith("class ") || t.StartsWith("interface ") || t.StartsWith("type ") || t.StartsWith("enum "))
        {
            string name = WordFrom(t, t.IndexOf(' ') + 1);
            if (name.Length > 0) _decls.Add(new Decl { Name = name, Kind = ItemKind.Type, Line = 0 });
            return;
        }
        // let / const / var, also inside a for (...)
        foreach (var kw in new[] { "let ", "const ", "var " })
            for (int at = c.IndexOf(kw); at >= 0; at = c.IndexOf(kw, at + 1))
            {
                if (at > 0 && IsWordChar(c[at - 1])) continue;
                int s = Skip(c, at + kw.Length);
                string name = WordFrom(c, s);
                if (name.Length == 0) continue;
                string type = "";
                int after = Skip(c, s + name.Length);
                if (after < c.Length && c[after] == ':') type = BaseType(WordFrom(c, Skip(c, after + 1)));
                else if (after < c.Length && c[after] == '=') type = LiteralAt(text, after + 1);
                _decls.Add(new Decl { Name = name, Type = type, Kind = ItemKind.Variable, Line = li });
            }
    }

    // Python: def / class / assignments / for targets; a def's parameters
    // live until the next line indented no deeper than the def
    readonly List<(Decl Scope, int Indent)> _pyFns = new List<(Decl, int)>();

    void ScanPy(string c, string text, int li)
    {
        string t = c.TrimStart();
        int ind = c.Length - t.Length;
        if (t.StartsWith("def "))
        {
            string name = WordFrom(t, 4);
            int open = c.IndexOf('(');
            if (name.Length == 0 || open < 0) return;
            string ps = ParamText(c, open, out _);
            var list = new List<string>();
            foreach (var p in ps.Split(',')) { string q = p.Trim(); if (q.Length > 0 && q != "self") list.Add(q); }
            _decls.Add(new Decl { Name = name, Kind = ind > 0 ? ItemKind.Method : ItemKind.Function, Params = "(" + string.Join(", ", list) + ")", Line = 0 });
            var scope = new Decl { Name = name, Line = li };
            AddParams(scope, ps, false);
            _pyFns.Add((scope, ind));
            return;
        }
        if (t.StartsWith("class "))
        {
            string name = WordFrom(t, 6);
            if (name.Length > 0) _decls.Add(new Decl { Name = name, Kind = ItemKind.Type, Line = 0 });
            return;
        }
        if (t.StartsWith("for "))
        {
            int s = Skip(t, 4);
            string name = WordFrom(t, s);
            if (name.Length > 0) _decls.Add(new Decl { Name = name, Kind = ItemKind.Variable, Line = li });
            return;
        }
        // NAME = ..., NAME: type = ...
        string w = WordFrom(t, 0);
        if (w.Length > 0)
        {
            int after = Skip(t, w.Length);
            if (after < t.Length && (t[after] == '=' && (after + 1 >= t.Length || t[after + 1] != '=') || t[after] == ':' && ind == 0 && t.Contains("=")))
            {
                string type = t[after] == '=' ? LiteralAt(text, ind + after + 1) : "";
                if (type == "string") type = "str";
                else if (type == "number") type = "int";
                _decls.Add(new Decl { Name = w, Type = type, Kind = ItemKind.Variable, Line = li });
            }
        }
    }

    void EndPyScopes(IReadOnlyList<string> lines, int li)
    {
        if (li + 1 >= lines.Count || _pyFns.Count == 0) return;
        string next = lines[li + 1];
        if (next.Trim().Length == 0) return;
        int ind = next.Length - next.TrimStart().Length;
        for (int k = _pyFns.Count - 1; k >= 0; k--)
            if (ind <= _pyFns[k].Indent && _pyFns[k].Scope.Line < li + 1)
            {
                string owner = "\u0001" + _pyFns[k].Scope.Name + _pyFns[k].Scope.Line;
                foreach (var d in _decls) if (d.Owner == owner) d.EndLine = li;
                _pyFns.RemoveAt(k);
            }
    }

    void ScanSh(string c, int li)
    {
        string t = c.Trim();
        int paren = t.IndexOf("()");
        if (paren > 0 && WordFrom(t, 0).Length == paren) { _decls.Add(new Decl { Name = t.Substring(0, paren), Kind = ItemKind.Function, Params = "", Line = 0 }); return; }
        if (t.StartsWith("function ")) { string n = WordFrom(t, 9); if (n.Length > 0) _decls.Add(new Decl { Name = n, Kind = ItemKind.Function, Line = 0 }); return; }
        string w = WordFrom(t, t.StartsWith("local ") ? 6 : t.StartsWith("export ") ? 7 : 0);
        int at = t.IndexOf(w + "=");
        if (w.Length > 0 && at >= 0 && at <= 7) _decls.Add(new Decl { Name = w, Kind = ItemKind.Variable, Line = li });
        if (t.StartsWith("for ")) { string n = WordFrom(t, 4); if (n.Length > 0) _decls.Add(new Decl { Name = n, Kind = ItemKind.Variable, Line = li }); }
    }

    void ScanCs(string c, string text, int li, string owner)
    {
        // tokens of the line: identifiers (with generic arguments and [] kept on the type) and punctuation
        var toks = new List<string>();
        var cols = new List<int>();
        for (int i = 0; i < c.Length;)
        {
            char ch = c[i];
            if (ch == ' ' || ch == '\t') { i++; continue; }
            int s = i;
            if (IsWordChar(ch))
            {
                while (i < c.Length && (IsWordChar(c[i]) || c[i] == '.')) i++;
                // generic arguments / array / nullable on a type name
                if (i < c.Length && c[i] == '<')
                {
                    int depth = 0, j = i;
                    for (; j < c.Length; j++)
                    {
                        if (c[j] == '<') depth++;
                        else if (c[j] == '>') { depth--; if (depth == 0) { j++; break; } }
                        else if (!(IsWordChar(c[j]) || c[j] == ',' || c[j] == ' ' || c[j] == '.' || c[j] == '[' || c[j] == ']' || c[j] == '?')) { j = -1; break; }
                    }
                    if (j > 0 && depth == 0) i = j;
                }
                while (i + 1 < c.Length && c[i] == '[' && c[i + 1] == ']') i += 2;
                if (i < c.Length && c[i] == '?' && (i + 1 >= c.Length || c[i + 1] == ' ')) i++;
            }
            else i++;
            toks.Add(c.Substring(s, i - s));
            cols.Add(s);
        }
        if (toks.Count == 0) return;
        int k = 0;
        while (k < toks.Count && Modifiers.Contains(toks[k])) k++;
        if (k >= toks.Count) return;
        // class / struct / interface / enum / record NAME
        if (toks[k] == "class" || toks[k] == "struct" || toks[k] == "interface" || toks[k] == "enum" || toks[k] == "record")
        {
            if (k + 1 < toks.Count && IsWordChar(toks[k + 1][0]))
            {
                string name = BaseType(toks[k + 1]);
                _decls.Add(new Decl { Name = name, Kind = ItemKind.Type, Line = 0 });
                _pendingClass = name;
            }
            return;
        }
        // foreach (TYPE NAME in EXPR)
        if (toks[k] == "foreach" && k + 4 < toks.Count && toks[k + 1] == "(" && toks[k + 4] == "in")
        {
            string type = toks[k + 2] == "var" ? "" : FullType(toks[k + 2]);
            string init = "";
            if (type.Length == 0 && k + 5 < toks.Count)
            {
                // foreach (var x in EXPR): the element type of EXPR, worked out when asked
                int from = cols[k + 5], close = c.LastIndexOf(')');
                if (close > from) init = "\u0003" + text.Substring(from, close - from).Trim();
            }
            _decls.Add(new Decl { Name = toks[k + 3], Type = type, Init = init, Kind = ItemKind.Variable, Line = li });
            return;
        }
        // for (TYPE NAME = ...
        if (toks[k] == "for" && k + 3 < toks.Count && toks[k + 1] == "(")
        {
            k += 2;
        }
        // TYPE NAME ( ... ) -> method; TYPE NAME = | ; | { | => -> variable / field / property
        if (k + 2 < toks.Count && IsWordChar(toks[k][0]) && IsWordChar(toks[k + 1][0]) && !NotTypes.Contains(toks[k]) && !NotTypes.Contains(toks[k + 1]))
        {
            string type = toks[k], name = toks[k + 1], next = toks[k + 2];
            if (name.Contains(".")) return;
            if (next == "(")
            {
                string ps = ParamText(c, cols[k + 2], out _);
                var fn = new Decl { Name = name, Type = FullType(type), Kind = owner.Length > 0 ? ItemKind.Method : ItemKind.Function, Params = Norm(ps), Line = 0, Owner = owner };
                _decls.Add(fn);
                var scope = new Decl { Name = name, Line = li };
                AddParams(scope, ps, true);
                _pendingFn = scope;
                return;
            }
            if (next == "=" || next == ";" || next == "{" || next == "=>" || next == ",")
            {
                string t = FullType(type), init = "";
                if (type == "var" && next == "=")
                {
                    // var x = new T(...) / "text" / 12 / any other expression (typed when asked)
                    string lit = LiteralAt(text, cols[k + 2] + 1);
                    t = lit == "string" ? "string" : lit == "number" ? "int"
                        : k + 4 < toks.Count && toks[k + 3] == "new" && toks.Count > k + 5 && toks[k + 5] != "[" ? FullType(toks[k + 4]) : "";
                    if (t.Length == 0)
                    {
                        int from = cols[k + 2] + 1, semi = text.IndexOf(';', from);
                        init = (semi > from ? text.Substring(from, semi - from) : text.Substring(from)).Trim();
                    }
                }
                bool field = owner.Length > 0 && next != "=>" && next != "{" && IsMemberLevel(c);
                var kind = next == "{" || next == "=>" ? ItemKind.Property : ItemKind.Variable;
                _decls.Add(new Decl { Name = name, Type = t, Init = init, Kind = kind, Line = field || kind == ItemKind.Property ? 0 : li, Owner = field || kind == ItemKind.Property ? owner : "" });
            }
        }
    }

    static bool IsMemberLevel(string c) => c.Length - c.TrimStart().Length <= 8;

    /// <summary>Declarations visible at `line`: functions, types, globals, and
    /// locals declared before it whose scope has not ended.</summary>
    public IEnumerable<CompletionItem> Visible(int line)
    {
        foreach (var d in _decls)
        {
            if (d.Line > line || line > d.EndLine) continue;
            yield return Item(d);
        }
    }

    CompletionItem Item(Decl d) => new CompletionItem
    {
        Label = d.Name,
        Kind = d.Kind,
        Params = d.Params,
        Returns = d.Kind == ItemKind.Type ? "" : d.Type,
        Detail = (d.Kind == ItemKind.Type ? "tipe" : d.Kind == ItemKind.Function || d.Kind == ItemKind.Method ? (d.Type.Length > 0 ? d.Type + " " : "") + d.Name + d.Params : d.Type.Length > 0 ? d.Type + " " + d.Name : d.Name)
            + (d.Owner.Length > 0 && !d.Owner.StartsWith("\u0001") ? "  (" + d.Owner + ")" : "") + "  -- di dokumen ini",
    };

    string _lang = "cs";

    /// <summary>The type of a variable (the nearest declaration at or before
    /// `line`), with generic arguments ("List<int>"); a `var` takes its
    /// initializer's type, a `foreach (var x in xs)` the element type of xs. Null = unknown.</summary>
    public string? TypeOf(string name, int line, int depth = 0)
    {
        Decl? best = null;
        foreach (var d in _decls)
            if (d.Name == name && (d.Type.Length > 0 || d.Init.Length > 0) && d.Kind != ItemKind.Function && d.Kind != ItemKind.Method && d.Kind != ItemKind.Type
                && d.Line <= line && line <= d.EndLine && (best == null || d.Line >= best.Line)) best = d;
        if (best == null) return null;
        if (best.Type.Length > 0) return best.Type;
        if (depth > 4) return null;
        if (best.Init[0] == '\u0003')
        {
            string? coll = Completion.ExprType(_lang, this, best.Init.Substring(1), best.Line, depth + 1);
            if (coll == null) return null;
            string key = Completion.TypeKey(coll);
            var args = Completion.TypeArgs(coll);
            return key == "string" ? "char" : key == "Dictionary" && args.Count == 2 ? "KeyValuePair<" + args[0] + ", " + args[1] + ">" : args.Count > 0 ? args[0] : null;
        }
        return Completion.ExprType(_lang, this, best.Init, best.Line, depth + 1);
    }

    /// <summary>Whether the document declares a type (class / struct / ...) named `name`.</summary>
    public bool IsType(string name)
    {
        foreach (var d in _decls) if (d.Kind == ItemKind.Type && d.Name == name) return true;
        return false;
    }

    /// <summary>Members the document declares in class `type`.</summary>
    public IEnumerable<CompletionItem> MembersOf(string type)
    {
        foreach (var d in _decls)
            if (d.Owner == type && d.Name != type) yield return Item(d);
    }
}
