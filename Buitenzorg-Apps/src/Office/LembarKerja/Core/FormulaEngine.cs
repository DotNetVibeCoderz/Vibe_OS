using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LembarKerja.Core;

public enum CellValueKind { Empty, Number, Text, Bool, Error }

public readonly struct CellValue
{
    public readonly CellValueKind Kind;
    public readonly double Number;
    public readonly string Text;
    public readonly bool Bool;

    public CellValue(CellValueKind kind, double num = 0, string text = "", bool b = false)
    {
        Kind = kind; Number = num; Text = text ?? ""; Bool = b;
    }

    public static readonly CellValue EmptyVal = new(CellValueKind.Empty);
    public static CellValue Num(double d) => double.IsNaN(d) || double.IsInfinity(d) ? Err("#NUM!") : new(CellValueKind.Number, num: d);
    public static CellValue Str(string s) => new(CellValueKind.Text, text: s ?? "");
    public static CellValue Boolean(bool b) => new(CellValueKind.Bool, num: b ? 1 : 0, b: b);
    public static CellValue Err(string code) => new(CellValueKind.Error, text: code);

    public bool IsError => Kind == CellValueKind.Error;
    public bool IsNumber => Kind == CellValueKind.Number;

    public bool TryAsNumber(out double val)
    {
        if (Kind == CellValueKind.Number) { val = Number; return true; }
        if (Kind == CellValueKind.Bool) { val = Bool ? 1 : 0; return true; }
        if (Kind == CellValueKind.Empty) { val = 0; return true; }
        if (Kind == CellValueKind.Text && double.TryParse(Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out val)) return true;
        val = 0;
        return false;
    }

    public string AsString() => Kind switch
    {
        CellValueKind.Empty => "",
        CellValueKind.Number => Number.ToString("G12", CultureInfo.InvariantCulture),
        CellValueKind.Bool => Bool ? "TRUE" : "FALSE",
        CellValueKind.Error => Text,
        _ => Text,
    };

    public bool AsBool() => Kind switch
    {
        CellValueKind.Bool => Bool,
        CellValueKind.Number => Math.Abs(Number) > 1e-12,
        CellValueKind.Text => !string.IsNullOrEmpty(Text) && !string.Equals(Text, "FALSE", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };
}

/// <summary>
/// Recursive-descent Excel-compatible formula evaluator with cell/range references,
/// 28+ built-in functions, and circular reference protection.
/// </summary>
public sealed class FormulaEngine
{
    readonly Sheet _sheet;
    readonly HashSet<(int R, int C)> _visiting = new();

    public FormulaEngine(Sheet sheet) { _sheet = sheet; }

    public void RecalculateAll()
    {
        _visiting.Clear();
        // Reset cached evaluated values
        foreach (var kv in _sheet.Cells)
            kv.Value.Evaluated = false;

        foreach (var kv in _sheet.Cells)
            EvaluateCell(kv.Key.R, kv.Key.C);
    }

    public CellValue EvaluateCell(int row, int col)
    {
        if (!_sheet.Cells.TryGetValue((row, col), out var cell))
            return CellValue.EmptyVal;
        if (cell.Evaluated) return cell.Value;

        string raw = cell.Raw?.Trim() ?? "";
        if (raw.Length == 0)
        {
            cell.Value = CellValue.EmptyVal;
            cell.Evaluated = true;
            return cell.Value;
        }

        if (!raw.StartsWith('='))
        {
            // Literal number (also handle trailing % like "15%")
            if (raw.EndsWith('%') && double.TryParse(raw.Substring(0, raw.Length - 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double pct))
            {
                cell.Value = CellValue.Num(pct / 100.0);
                if (cell.Format == NumberFormat.General) cell.Format = NumberFormat.Percent;
            }
            else if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
                cell.Value = CellValue.Num(num);
            else if (string.Equals(raw, "TRUE", StringComparison.OrdinalIgnoreCase))
                cell.Value = CellValue.Boolean(true);
            else if (string.Equals(raw, "FALSE", StringComparison.OrdinalIgnoreCase))
                cell.Value = CellValue.Boolean(false);
            else
                cell.Value = CellValue.Str(cell.Raw);
            cell.Evaluated = true;
            return cell.Value;
        }

        if (!_visiting.Add((row, col)))
            return CellValue.Err("#CIRC!");

        try
        {
            var p = new Parser(raw.Substring(1), this);
            var v = p.ParseExpression();
            if (!p.AtEnd && !v.IsError) v = CellValue.Err("#SYNTAX!");
            cell.Value = v;
            cell.Evaluated = true;
            return v;
        }
        catch
        {
            cell.Value = CellValue.Err("#ERR!");
            cell.Evaluated = true;
            return cell.Value;
        }
        finally
        {
            _visiting.Remove((row, col));
        }
    }

    public static bool TryParseCellRef(string s, out int row, out int col)
    {
        row = -1; col = -1;
        if (string.IsNullOrEmpty(s)) return false;
        int i = 0;
        if (i < s.Length && s[i] == '$') i++;
        int cStart = i;
        while (i < s.Length && char.IsLetter(s[i])) i++;
        int cEnd = i;
        if (cEnd == cStart) return false;
        if (i < s.Length && s[i] == '$') i++;
        int rStart = i;
        while (i < s.Length && char.IsDigit(s[i])) i++;
        if (i != s.Length || i == rStart) return false;

        int cVal = 0;
        for (int k = cStart; k < cEnd; k++)
            cVal = cVal * 26 + (char.ToUpperInvariant(s[k]) - 'A' + 1);
        if (!int.TryParse(s.Substring(rStart), out int rVal) || rVal < 1) return false;
        row = rVal - 1;
        col = cVal - 1;
        return row >= 0 && row < Sheet.MaxRows && col >= 0 && col < Sheet.MaxCols;
    }

    public static string ColName(int col)
    {
        var sb = new StringBuilder();
        int n = col + 1;
        while (n > 0)
        {
            int rem = (n - 1) % 26;
            sb.Insert(0, (char)('A' + rem));
            n = (n - 1) / 26;
        }
        return sb.ToString();
    }

    public static string CellAddress(int row, int col) => ColName(col) + (row + 1);

    sealed class Arg
    {
        public bool IsRange;
        public int R1, C1, R2, C2;
        public CellValue Scalar;
    }

    sealed class Parser
    {
        readonly string _src;
        readonly FormulaEngine _eng;
        int _pos;

        public Parser(string src, FormulaEngine eng) { _src = src; _eng = eng; }
        public bool AtEnd { get { SkipWs(); return _pos >= _src.Length; } }

        void SkipWs() { while (_pos < _src.Length && char.IsWhiteSpace(_src[_pos])) _pos++; }
        char Peek() { SkipWs(); return _pos < _src.Length ? _src[_pos] : '\0'; }
        bool Match(string lit)
        {
            SkipWs();
            if (_pos + lit.Length <= _src.Length && string.Compare(_src, _pos, lit, 0, lit.Length, StringComparison.Ordinal) == 0)
            {
                _pos += lit.Length;
                return true;
            }
            return false;
        }

        public CellValue ParseExpression() => ParseComparison();

        CellValue ParseComparison()
        {
            var left = ParseConcat();
            if (left.IsError) return left;
            while (true)
            {
                string op = null;
                if (Match("<=")) op = "<=";
                else if (Match(">=")) op = ">=";
                else if (Match("<>") || Match("!=")) op = "<>";
                else if (Match("=")) op = "=";
                else if (Match("<")) op = "<";
                else if (Match(">")) op = ">";
                if (op == null) break;

                var right = ParseConcat();
                if (right.IsError) return right;
                int cmp = CompareVals(left, right);
                left = CellValue.Boolean(op switch
                {
                    "=" => cmp == 0,
                    "<>" => cmp != 0,
                    "<" => cmp < 0,
                    "<=" => cmp <= 0,
                    ">" => cmp > 0,
                    ">=" => cmp >= 0,
                    _ => false,
                });
            }
            return left;
        }

        static int CompareVals(CellValue a, CellValue b)
        {
            if (a.IsNumber && b.IsNumber) return a.Number.CompareTo(b.Number);
            if (a.Kind == CellValueKind.Number && b.Kind == CellValueKind.Empty) return a.Number.CompareTo(0.0);
            if (a.Kind == CellValueKind.Empty && b.Kind == CellValueKind.Number) return 0.0.CompareTo(b.Number);
            return string.Compare(a.AsString(), b.AsString(), StringComparison.OrdinalIgnoreCase);
        }

        CellValue ParseConcat()
        {
            var left = ParseAddSub();
            if (left.IsError) return left;
            while (Match("&"))
            {
                var right = ParseAddSub();
                if (right.IsError) return right;
                left = CellValue.Str(left.AsString() + right.AsString());
            }
            return left;
        }

        CellValue ParseAddSub()
        {
            var left = ParseMulDiv();
            if (left.IsError) return left;
            while (true)
            {
                bool add = Match("+");
                bool sub = !add && Match("-");
                if (!add && !sub) break;
                var right = ParseMulDiv();
                if (right.IsError) return right;
                if (!left.TryAsNumber(out double a) || !right.TryAsNumber(out double b))
                    return CellValue.Err("#VALUE!");
                left = CellValue.Num(add ? a + b : a - b);
            }
            return left;
        }

        CellValue ParseMulDiv()
        {
            var left = ParsePower();
            if (left.IsError) return left;
            while (true)
            {
                bool mul = Match("*");
                bool div = !mul && Match("/");
                if (!mul && !div) break;
                var right = ParsePower();
                if (right.IsError) return right;
                if (!left.TryAsNumber(out double a) || !right.TryAsNumber(out double b))
                    return CellValue.Err("#VALUE!");
                if (div)
                {
                    if (Math.Abs(b) < 1e-15) return CellValue.Err("#DIV/0!");
                    left = CellValue.Num(a / b);
                }
                else left = CellValue.Num(a * b);
            }
            return left;
        }

        CellValue ParsePower()
        {
            var left = ParseUnary();
            if (left.IsError) return left;
            if (Match("^"))
            {
                var right = ParsePower();
                if (right.IsError) return right;
                if (!left.TryAsNumber(out double a) || !right.TryAsNumber(out double b))
                    return CellValue.Err("#VALUE!");
                return CellValue.Num(Math.Pow(a, b));
            }
            return left;
        }

        CellValue ParseUnary()
        {
            if (Match("+")) return ParseUnary();
            if (Match("-"))
            {
                var v = ParseUnary();
                if (v.IsError) return v;
                return v.TryAsNumber(out double n) ? CellValue.Num(-n) : CellValue.Err("#VALUE!");
            }
            return ParsePrimary();
        }

        CellValue ParsePrimary()
        {
            SkipWs();
            if (_pos >= _src.Length) return CellValue.Err("#SYNTAX!");
            char ch = _src[_pos];

            if (ch == '(')
            {
                _pos++;
                var inner = ParseExpression();
                if (!Match(")")) return CellValue.Err("#SYNTAX!");
                return inner;
            }

            if (ch == '"')
            {
                _pos++;
                var sb = new StringBuilder();
                while (_pos < _src.Length)
                {
                    if (_src[_pos] == '"')
                    {
                        if (_pos + 1 < _src.Length && _src[_pos + 1] == '"') { sb.Append('"'); _pos += 2; }
                        else { _pos++; break; }
                    }
                    else sb.Append(_src[_pos++]);
                }
                return CellValue.Str(sb.ToString());
            }

            if (char.IsDigit(ch) || ch == '.')
            {
                int start = _pos;
                while (_pos < _src.Length && (char.IsDigit(_src[_pos]) || _src[_pos] == '.')) _pos++;
                if (_pos < _src.Length && (_src[_pos] == 'e' || _src[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-')) _pos++;
                    while (_pos < _src.Length && char.IsDigit(_src[_pos])) _pos++;
                }
                string tok = _src.Substring(start, _pos - start);
                if (!double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
                    return CellValue.Err("#VALUE!");
                if (Match("%")) num /= 100.0;
                return CellValue.Num(num);
            }

            if (char.IsLetter(ch) || ch == '$' || ch == '_')
            {
                int start = _pos;
                while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '$' || _src[_pos] == '_' || _src[_pos] == '.'))
                    _pos++;
                string ident = _src.Substring(start, _pos - start);

                if (Peek() == '(')
                {
                    _pos++; // '('
                    var args = new List<Arg>();
                    if (Peek() != ')')
                    {
                        while (true)
                        {
                            args.Add(ParseArg());
                            if (!Match(",") && !Match(";")) break;
                        }
                    }
                    if (!Match(")")) return CellValue.Err("#SYNTAX!");
                    return EvalFunction(ident.ToUpperInvariant(), args);
                }

                if (string.Equals(ident, "TRUE", StringComparison.OrdinalIgnoreCase)) return CellValue.Boolean(true);
                if (string.Equals(ident, "FALSE", StringComparison.OrdinalIgnoreCase)) return CellValue.Boolean(false);
                if (TryParseCellRef(ident, out int r, out int c)) return _eng.EvaluateCell(r, c);
                return CellValue.Err("#NAME!");
            }

            return CellValue.Err("#SYNTAX!");
        }

        Arg ParseArg()
        {
            SkipWs();
            int saved = _pos;
            // Detect range reference like A1:B10
            if (_pos < _src.Length && (char.IsLetter(_src[_pos]) || _src[_pos] == '$'))
            {
                int s1 = _pos;
                while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '$')) _pos++;
                string first = _src.Substring(s1, _pos - s1);
                if (Match(":"))
                {
                    int s2 = _pos;
                    while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '$')) _pos++;
                    string second = _src.Substring(s2, _pos - s2);
                    char next = Peek();
                    if ((next == ',' || next == ';' || next == ')') &&
                        TryParseCellRef(first, out int r1, out int c1) &&
                        TryParseCellRef(second, out int r2, out int c2))
                    {
                        return new Arg
                        {
                            IsRange = true,
                            R1 = Math.Min(r1, r2), C1 = Math.Min(c1, c2),
                            R2 = Math.Max(r1, r2), C2 = Math.Max(c1, c2),
                        };
                    }
                }
            }
            _pos = saved;
            return new Arg { IsRange = false, Scalar = ParseExpression() };
        }

        IEnumerable<CellValue> Expand(List<Arg> args)
        {
            foreach (var a in args)
            {
                if (!a.IsRange) yield return a.Scalar;
                else
                {
                    for (int r = a.R1; r <= a.R2; r++)
                        for (int c = a.C1; c <= a.C2; c++)
                            yield return _eng.EvaluateCell(r, c);
                }
            }
        }

        List<double> CollectNumbers(List<Arg> args, out CellValue err)
        {
            var nums = new List<double>();
            err = CellValue.EmptyVal;
            foreach (var v in Expand(args))
            {
                if (v.IsError) { err = v; return nums; }
                if (v.Kind == CellValueKind.Number) nums.Add(v.Number);
                else if (v.Kind == CellValueKind.Bool) nums.Add(v.Bool ? 1 : 0);
            }
            return nums;
        }

        CellValue ScalarAt(List<Arg> args, int idx)
        {
            if (idx >= args.Count) return CellValue.EmptyVal;
            var a = args[idx];
            return a.IsRange ? _eng.EvaluateCell(a.R1, a.C1) : a.Scalar;
        }

        CellValue EvalFunction(string fn, List<Arg> args)
        {
            switch (fn)
            {
                case "SUM":
                {
                    var nums = CollectNumbers(args, out var err);
                    if (err.IsError) return err;
                    double s = 0; foreach (var n in nums) s += n;
                    return CellValue.Num(s);
                }
                case "AVERAGE":
                case "AVG":
                {
                    var nums = CollectNumbers(args, out var err);
                    if (err.IsError) return err;
                    if (nums.Count == 0) return CellValue.Err("#DIV/0!");
                    double s = 0; foreach (var n in nums) s += n;
                    return CellValue.Num(s / nums.Count);
                }
                case "MIN":
                {
                    var nums = CollectNumbers(args, out var err);
                    if (err.IsError) return err;
                    if (nums.Count == 0) return CellValue.Num(0);
                    double m = nums[0]; for (int i = 1; i < nums.Count; i++) if (nums[i] < m) m = nums[i];
                    return CellValue.Num(m);
                }
                case "MAX":
                {
                    var nums = CollectNumbers(args, out var err);
                    if (err.IsError) return err;
                    if (nums.Count == 0) return CellValue.Num(0);
                    double m = nums[0]; for (int i = 1; i < nums.Count; i++) if (nums[i] > m) m = nums[i];
                    return CellValue.Num(m);
                }
                case "MEDIAN":
                {
                    var nums = CollectNumbers(args, out var err);
                    if (err.IsError) return err;
                    if (nums.Count == 0) return CellValue.Num(0);
                    nums.Sort();
                    int mid = nums.Count / 2;
                    return CellValue.Num(nums.Count % 2 == 1 ? nums[mid] : (nums[mid - 1] + nums[mid]) / 2.0);
                }
                case "PRODUCT":
                {
                    var nums = CollectNumbers(args, out var err);
                    if (err.IsError) return err;
                    if (nums.Count == 0) return CellValue.Num(0);
                    double p = 1; foreach (var n in nums) p *= n;
                    return CellValue.Num(p);
                }
                case "COUNT":
                {
                    int k = 0;
                    foreach (var v in Expand(args)) if (v.Kind == CellValueKind.Number) k++;
                    return CellValue.Num(k);
                }
                case "COUNTA":
                {
                    int k = 0;
                    foreach (var v in Expand(args)) if (v.Kind != CellValueKind.Empty) k++;
                    return CellValue.Num(k);
                }
                case "IF":
                {
                    if (args.Count < 2) return CellValue.Err("#VALUE!");
                    var cond = ScalarAt(args, 0);
                    if (cond.IsError) return cond;
                    return cond.AsBool() ? ScalarAt(args, 1) : (args.Count >= 3 ? ScalarAt(args, 2) : CellValue.Boolean(false));
                }
                case "AND":
                {
                    foreach (var v in Expand(args)) { if (v.IsError) return v; if (!v.AsBool()) return CellValue.Boolean(false); }
                    return CellValue.Boolean(true);
                }
                case "OR":
                {
                    foreach (var v in Expand(args)) { if (v.IsError) return v; if (v.AsBool()) return CellValue.Boolean(true); }
                    return CellValue.Boolean(false);
                }
                case "NOT":
                {
                    var v = ScalarAt(args, 0);
                    return v.IsError ? v : CellValue.Boolean(!v.AsBool());
                }
                case "ABS":
                {
                    var v = ScalarAt(args, 0);
                    return v.IsError ? v : (v.TryAsNumber(out double n) ? CellValue.Num(Math.Abs(n)) : CellValue.Err("#VALUE!"));
                }
                case "SQRT":
                {
                    var v = ScalarAt(args, 0);
                    if (v.IsError) return v;
                    if (!v.TryAsNumber(out double n)) return CellValue.Err("#VALUE!");
                    return n < 0 ? CellValue.Err("#NUM!") : CellValue.Num(Math.Sqrt(n));
                }
                case "POW":
                case "POWER":
                {
                    var a = ScalarAt(args, 0); var b = ScalarAt(args, 1);
                    if (a.IsError) return a; if (b.IsError) return b;
                    return a.TryAsNumber(out double x) && b.TryAsNumber(out double y) ? CellValue.Num(Math.Pow(x, y)) : CellValue.Err("#VALUE!");
                }
                case "ROUND":
                {
                    var a = ScalarAt(args, 0); var b = args.Count > 1 ? ScalarAt(args, 1) : CellValue.Num(0);
                    if (a.IsError) return a; if (b.IsError) return b;
                    if (!a.TryAsNumber(out double x) || !b.TryAsNumber(out double d)) return CellValue.Err("#VALUE!");
                    return CellValue.Num(Math.Round(x, Math.Clamp((int)d, 0, 10), MidpointRounding.AwayFromZero));
                }
                case "FLOOR":
                case "INT":
                {
                    var a = ScalarAt(args, 0);
                    return a.IsError ? a : (a.TryAsNumber(out double x) ? CellValue.Num(Math.Floor(x)) : CellValue.Err("#VALUE!"));
                }
                case "CEIL":
                case "CEILING":
                {
                    var a = ScalarAt(args, 0);
                    return a.IsError ? a : (a.TryAsNumber(out double x) ? CellValue.Num(Math.Ceiling(x)) : CellValue.Err("#VALUE!"));
                }
                case "MOD":
                {
                    var a = ScalarAt(args, 0); var b = ScalarAt(args, 1);
                    if (a.IsError) return a; if (b.IsError) return b;
                    if (!a.TryAsNumber(out double x) || !b.TryAsNumber(out double y)) return CellValue.Err("#VALUE!");
                    return Math.Abs(y) < 1e-15 ? CellValue.Err("#DIV/0!") : CellValue.Num(x % y);
                }
                case "PI": return CellValue.Num(Math.PI);
                case "LEN": return CellValue.Num(ScalarAt(args, 0).AsString().Length);
                case "UPPER": return CellValue.Str(ScalarAt(args, 0).AsString().ToUpperInvariant());
                case "LOWER": return CellValue.Str(ScalarAt(args, 0).AsString().ToLowerInvariant());
                case "TRIM": return CellValue.Str(ScalarAt(args, 0).AsString().Trim());
                case "CONCAT":
                {
                    var sb = new StringBuilder();
                    foreach (var v in Expand(args)) { if (v.IsError) return v; sb.Append(v.AsString()); }
                    return CellValue.Str(sb.ToString());
                }
                case "LEFT":
                {
                    string s = ScalarAt(args, 0).AsString();
                    int n = args.Count > 1 && ScalarAt(args, 1).TryAsNumber(out double dn) ? Math.Max(0, (int)dn) : 1;
                    return CellValue.Str(n >= s.Length ? s : s.Substring(0, n));
                }
                case "RIGHT":
                {
                    string s = ScalarAt(args, 0).AsString();
                    int n = args.Count > 1 && ScalarAt(args, 1).TryAsNumber(out double dn) ? Math.Max(0, (int)dn) : 1;
                    return CellValue.Str(n >= s.Length ? s : s.Substring(s.Length - n));
                }
                case "VLOOKUP":
                {
                    if (args.Count < 3 || !args[1].IsRange) return CellValue.Err("#VALUE!");
                    var key = ScalarAt(args, 0);
                    if (key.IsError) return key;
                    var tbl = args[1];
                    if (!ScalarAt(args, 2).TryAsNumber(out double colIdxD)) return CellValue.Err("#VALUE!");
                    int colIdx = (int)colIdxD;
                    int targetCol = tbl.C1 + colIdx - 1;
                    if (colIdx < 1 || targetCol > tbl.C2) return CellValue.Err("#REF!");
                    for (int r = tbl.R1; r <= tbl.R2; r++)
                    {
                        var probe = _eng.EvaluateCell(r, tbl.C1);
                        if (CompareVals(probe, key) == 0)
                            return _eng.EvaluateCell(r, targetCol);
                    }
                    return CellValue.Err("#N/A");
                }
                default:
                    return CellValue.Err("#NAME!");
            }
        }
    }
}
