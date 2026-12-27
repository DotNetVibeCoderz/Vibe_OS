using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GrafikaMath.Core;

public enum GraphPreset { Trig, Poly, Damped, Exp }

public abstract class ExprNode
{
    public abstract double Eval(double x);
}

sealed class NumNode : ExprNode
{
    readonly double _v;
    public NumNode(double v) => _v = v;
    public override double Eval(double x) => _v;
}

sealed class VarNode : ExprNode
{
    public override double Eval(double x) => x;
}

sealed class UnaryNode : ExprNode
{
    readonly char _op;
    readonly ExprNode _a;
    public UnaryNode(char op, ExprNode a) { _op = op; _a = a; }
    public override double Eval(double x) => _op == '-' ? -_a.Eval(x) : _a.Eval(x);
}

sealed class BinaryNode : ExprNode
{
    readonly char _op;
    readonly ExprNode _l, _r;
    public BinaryNode(char op, ExprNode l, ExprNode r) { _op = op; _l = l; _r = r; }
    public override double Eval(double x)
    {
        double a = _l.Eval(x), b = _r.Eval(x);
        return _op switch
        {
            '+' => a + b,
            '-' => a - b,
            '*' => a * b,
            '/' => Math.Abs(b) < 1e-12 ? double.NaN : a / b,
            '^' => Math.Pow(a, b),
            _ => double.NaN
        };
    }
}

sealed class FuncNode : ExprNode
{
    readonly string _name;
    readonly ExprNode _arg;
    public FuncNode(string name, ExprNode arg) { _name = name; _arg = arg; }
    public override double Eval(double x)
    {
        double v = _arg.Eval(x);
        if (double.IsNaN(v) || double.IsInfinity(v)) return double.NaN;
        return _name switch
        {
            "sin"   => Math.Sin(v),
            "cos"   => Math.Cos(v),
            "tan"   => Math.Abs(Math.Cos(v)) < 1e-7 ? double.NaN : Math.Tan(v),
            "asin"  => Math.Asin(v),
            "acos"  => Math.Acos(v),
            "atan"  => Math.Atan(v),
            "sinh"  => Math.Sinh(v),
            "cosh"  => Math.Cosh(v),
            "tanh"  => Math.Tanh(v),
            "sqrt"  => v < 0 ? double.NaN : Math.Sqrt(v),
            "abs"   => Math.Abs(v),
            "ln"    => v <= 0 ? double.NaN : Math.Log(v),
            "log"   => v <= 0 ? double.NaN : Math.Log10(v),
            "exp"   => Math.Exp(v),
            "floor" => Math.Floor(v),
            "ceil"  => Math.Ceiling(v),
            "sign"  => Math.Sign(v),
            _ => double.NaN
        };
    }
}

/// <summary>
/// Pure-managed recursive-descent parser for mathematical expressions f(x).
/// Supports +, -, *, /, ^ (right-assoc), implicit multiplication (2x, 3sin(x), (x+1)(x-1)),
/// constants (pi, e), variable x, and standard elementary functions.
/// </summary>
public sealed class MathParser
{
    readonly string _s;
    int _pos;

    MathParser(string s) => _s = s ?? "";

    public static bool TryParse(string text, out ExprNode root, out string error)
    {
        root = null;
        error = "";
        if (string.IsNullOrWhiteSpace(text)) { error = "Empty expression"; return false; }
        try
        {
            var p = new MathParser(text.Trim());
            var node = p.ParseAddSub();
            p.SkipWs();
            if (p._pos < p._s.Length) { error = $"Unexpected '{p._s[p._pos]}'"; return false; }
            root = node;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static double EvalSafe(ExprNode node, double x)
    {
        if (node == null) return double.NaN;
        double v = node.Eval(x);
        return (double.IsNaN(v) || double.IsInfinity(v)) ? double.NaN : v;
    }

    void SkipWs() { while (_pos < _s.Length && char.IsWhiteSpace(_s[_pos])) _pos++; }
    char Peek() { SkipWs(); return _pos < _s.Length ? _s[_pos] : '\0'; }

    ExprNode ParseAddSub()
    {
        var left = ParseMulDiv();
        while (true)
        {
            char c = Peek();
            if (c == '+' || c == '-')
            {
                _pos++;
                left = new BinaryNode(c, left, ParseMulDiv());
            }
            else break;
        }
        return left;
    }

    bool StartsImplicitFactor()
    {
        char c = Peek();
        return c == '(' || char.IsLetter(c);
    }

    ExprNode ParseMulDiv()
    {
        var left = ParseUnary();
        while (true)
        {
            char c = Peek();
            if (c == '*' || c == '/')
            {
                _pos++;
                left = new BinaryNode(c, left, ParseUnary());
            }
            else if (StartsImplicitFactor())
            {
                left = new BinaryNode('*', left, ParseUnary());
            }
            else break;
        }
        return left;
    }

    ExprNode ParseUnary()
    {
        char c = Peek();
        if (c == '+' || c == '-')
        {
            _pos++;
            return new UnaryNode(c, ParseUnary());
        }
        return ParsePower();
    }

    ExprNode ParsePower()
    {
        var left = ParsePrimary();
        if (Peek() == '^')
        {
            _pos++;
            return new BinaryNode('^', left, ParseUnary());
        }
        return left;
    }

    ExprNode ParsePrimary()
    {
        SkipWs();
        if (_pos >= _s.Length) throw new FormatException("Unexpected end of expression");

        char c = _s[_pos];
        if (c == '(')
        {
            _pos++;
            var inner = ParseAddSub();
            if (Peek() != ')') throw new FormatException("Missing ')'");
            _pos++;
            return inner;
        }

        if (char.IsDigit(c) || c == '.')
        {
            int start = _pos;
            while (_pos < _s.Length && (char.IsDigit(_s[_pos]) || _s[_pos] == '.')) _pos++;
            string tok = _s.Substring(start, _pos - start);
            if (!double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                throw new FormatException($"Bad number '{tok}'");
            return new NumNode(val);
        }

        if (char.IsLetter(c))
        {
            int start = _pos;
            while (_pos < _s.Length && char.IsLetter(_s[_pos])) _pos++;
            string id = _s.Substring(start, _pos - start).ToLowerInvariant();
            if (id == "x") return new VarNode();
            if (id == "pi") return new NumNode(Math.PI);
            if (id == "e") return new NumNode(Math.E);

            if (Peek() == '(')
            {
                _pos++;
                var arg = ParseAddSub();
                if (Peek() != ')') throw new FormatException($"Missing ')' after {id}");
                _pos++;
                return new FuncNode(id, arg);
            }
            throw new FormatException($"Unknown identifier '{id}'");
        }

        throw new FormatException($"Unexpected char '{c}'");
    }
}

public static class CalculusEngine
{
    public static double Derivative(ExprNode f, double x)
    {
        if (f == null) return double.NaN;
        const double h = 1e-5;
        double y1 = MathParser.EvalSafe(f, x - h);
        double y2 = MathParser.EvalSafe(f, x + h);
        if (double.IsNaN(y1) || double.IsNaN(y2)) return double.NaN;
        return (y2 - y1) / (2.0 * h);
    }

    public static double IntegralSimpson(ExprNode f, double a, double b, int n = 200)
    {
        if (f == null) return double.NaN;
        if (n % 2 != 0) n++;
        double h = (b - a) / n;
        double fa = MathParser.EvalSafe(f, a);
        double fb = MathParser.EvalSafe(f, b);
        if (double.IsNaN(fa) || double.IsNaN(fb)) return double.NaN;
        double sum = fa + fb;
        for (int i = 1; i < n; i++)
        {
            double y = MathParser.EvalSafe(f, a + i * h);
            if (double.IsNaN(y)) return double.NaN;
            sum += (i % 2 == 0 ? 2.0 : 4.0) * y;
        }
        return sum * h / 3.0;
    }

    public static List<double> FindRoots(ExprNode f, double xMin, double xMax, int samples = 360)
    {
        var roots = new List<double>();
        if (f == null || xMax <= xMin) return roots;
        double dx = (xMax - xMin) / samples;
        double px = xMin, py = MathParser.EvalSafe(f, px);
        for (int i = 1; i <= samples; i++)
        {
            double cx = xMin + i * dx;
            double cy = MathParser.EvalSafe(f, cx);
            if (!double.IsNaN(py) && !double.IsNaN(cy))
            {
                if (Math.Abs(cy) < 1e-6)
                {
                    AddUniqueRoot(roots, cx);
                }
                else if ((py < 0 && cy > 0) || (py > 0 && cy < 0))
                {
                    double lo = px, hi = cx, ylo = py;
                    for (int k = 0; k < 28; k++)
                    {
                        double mid = 0.5 * (lo + hi);
                        double ym = MathParser.EvalSafe(f, mid);
                        if (double.IsNaN(ym)) break;
                        if ((ylo < 0 && ym > 0) || (ylo > 0 && ym < 0)) hi = mid;
                        else { lo = mid; ylo = ym; }
                    }
                    double r = 0.5 * (lo + hi);
                    double yr = MathParser.EvalSafe(f, r);
                    if (!double.IsNaN(yr) && Math.Abs(yr) < 0.05) AddUniqueRoot(roots, r);
                }
            }
            px = cx; py = cy;
            if (roots.Count >= 6) break;
        }
        return roots;
    }

    static void AddUniqueRoot(List<double> list, double r)
    {
        if (Math.Abs(r) < 1e-4) r = 0.0;
        foreach (double existing in list)
            if (Math.Abs(existing - r) < 0.08) return;
        list.Add(r);
    }

    public static (bool Ok, double MinX, double MinY, double MaxX, double MaxY) FindExtrema(ExprNode f, double xMin, double xMax, int samples = 240)
    {
        if (f == null) return (false, 0, 0, 0, 0);
        double dx = (xMax - xMin) / samples;
        bool any = false;
        double minX = 0, minY = double.PositiveInfinity, maxX = 0, maxY = double.NegativeInfinity;
        for (int i = 0; i <= samples; i++)
        {
            double x = xMin + i * dx;
            double y = MathParser.EvalSafe(f, x);
            if (double.IsNaN(y) || Math.Abs(y) > 1e5) continue;
            any = true;
            if (y < minY) { minY = y; minX = x; }
            if (y > maxY) { maxY = y; maxX = x; }
        }
        return (any, minX, minY, maxX, maxY);
    }
}

public sealed class FuncSlot
{
    public string Name;
    public string Expression;
    public bool Visible = true;
    public uint ColorRgb;
    public ExprNode Node;
    public string Error = "";

    public FuncSlot(string name, string expr, uint colorRgb)
    {
        Name = name;
        ColorRgb = colorRgb;
        SetExpression(expr);
    }

    public bool SetExpression(string expr)
    {
        Expression = (expr ?? "").Trim();
        if (string.IsNullOrEmpty(Expression)) { Node = null; Error = ""; return true; }
        if (MathParser.TryParse(Expression, out var node, out string err))
        {
            Node = node;
            Error = "";
            return true;
        }
        Node = null;
        Error = err;
        return false;
    }
}

public sealed class GraphState
{
    public readonly FuncSlot[] Slots;
    public int ActiveSlot = 0;
    public GraphPreset Preset = GraphPreset.Trig;
    public double XMin = -6.5, XMax = 6.5, YMin = -4.0, YMax = 4.0;
    public double ProbeX = 1.0;
    public double IntA = 0.0, IntB = 3.14159265;
    public bool ShowIntegral = true;
    public bool ShowTangent = true;
    public int Revision = 1;

    public GraphState()
    {
        Slots = new[]
        {
            new FuncSlot("f1", "sin(x) * 2.2",      0x10B981),
            new FuncSlot("f2", "cos(2*x) * 1.4",    0x38BDF8),
            new FuncSlot("f3", "0.16*x^2 - 1.6",    0xF59E0B),
        };
    }

    public void LoadPreset(GraphPreset preset)
    {
        Preset = preset;
        switch (preset)
        {
            case GraphPreset.Trig:
                Slots[0].SetExpression("sin(x) * 2.2"); Slots[0].Visible = true;
                Slots[1].SetExpression("cos(2*x) * 1.4"); Slots[1].Visible = true;
                Slots[2].SetExpression("0.16*x^2 - 1.6"); Slots[2].Visible = true;
                XMin = -6.5; XMax = 6.5; YMin = -4.0; YMax = 4.0;
                ProbeX = 1.0; IntA = 0.0; IntB = 3.14159265;
                break;
            case GraphPreset.Poly:
                Slots[0].SetExpression("0.25*x^3 - 1.5*x"); Slots[0].Visible = true;
                Slots[1].SetExpression("0.75*x^2 - 1.5");   Slots[1].Visible = true;
                Slots[2].SetExpression("-0.4*x + 0.8");     Slots[2].Visible = true;
                XMin = -5.0; XMax = 5.0; YMin = -4.5; YMax = 4.5;
                ProbeX = 1.2; IntA = -2.0; IntB = 2.0;
                break;
            case GraphPreset.Damped:
                Slots[0].SetExpression("3*exp(-0.24*abs(x))*cos(2.4*x)"); Slots[0].Visible = true;
                Slots[1].SetExpression("3*exp(-0.24*abs(x))");            Slots[1].Visible = true;
                Slots[2].SetExpression("-3*exp(-0.24*abs(x))");           Slots[2].Visible = true;
                XMin = -6.5; XMax = 6.5; YMin = -3.8; YMax = 3.8;
                ProbeX = 0.8; IntA = 0.0; IntB = 3.5;
                break;
            case GraphPreset.Exp:
                Slots[0].SetExpression("0.5*exp(0.45*x)");           Slots[0].Visible = true;
                Slots[1].SetExpression("ln(abs(x) + 0.5) * 1.8");    Slots[1].Visible = true;
                Slots[2].SetExpression("0.45*x + 0.5");              Slots[2].Visible = true;
                XMin = -5.0; XMax = 5.5; YMin = -2.5; YMax = 5.5;
                ProbeX = 1.5; IntA = 0.0; IntB = 3.0;
                break;
        }
        Revision++;
    }

    public void Zoom(double factor)
    {
        double cx = 0.5 * (XMin + XMax), cy = 0.5 * (YMin + YMax);
        double hx = Math.Clamp(0.5 * (XMax - XMin) * factor, 1.0, 40.0);
        double hy = Math.Clamp(0.5 * (YMax - YMin) * factor, 1.0, 30.0);
        XMin = cx - hx; XMax = cx + hx; YMin = cy - hy; YMax = cy + hy;
        ProbeX = Math.Clamp(ProbeX, XMin + 0.2, XMax - 0.2);
        Revision++;
    }

    public void ResetView() => LoadPreset(Preset);

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "GrafikaMath");
    }

    public string SaveGrf(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "GRAFIKA.GRF");
        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine("GRAFIKAMATH_V1");
        sb.AppendLine(string.Format(inv, "VIEW|{0:F4}|{1:F4}|{2:F4}|{3:F4}|{4:F4}|{5:F4}|{6:F4}",
            XMin, XMax, YMin, YMax, ProbeX, IntA, IntB));
        for (int i = 0; i < Slots.Length; i++)
            sb.AppendLine($"FUNC|{i}|{(Slots[i].Visible ? 1 : 0)}|{Slots[i].Expression}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static GraphState LoadGrf(string path)
    {
        var st = new GraphState();
        if (!File.Exists(path)) return st;
        var inv = CultureInfo.InvariantCulture;
        foreach (string line in File.ReadAllLines(path))
        {
            var parts = line.Split('|');
            if (parts[0] == "VIEW" && parts.Length >= 8)
            {
                double.TryParse(parts[1], NumberStyles.Float, inv, out st.XMin);
                double.TryParse(parts[2], NumberStyles.Float, inv, out st.XMax);
                double.TryParse(parts[3], NumberStyles.Float, inv, out st.YMin);
                double.TryParse(parts[4], NumberStyles.Float, inv, out st.YMax);
                double.TryParse(parts[5], NumberStyles.Float, inv, out st.ProbeX);
                double.TryParse(parts[6], NumberStyles.Float, inv, out st.IntA);
                double.TryParse(parts[7], NumberStyles.Float, inv, out st.IntB);
            }
            else if (parts[0] == "FUNC" && parts.Length >= 4 && int.TryParse(parts[1], out int idx) && idx >= 0 && idx < st.Slots.Length)
            {
                st.Slots[idx].Visible = parts[2] == "1";
                st.Slots[idx].SetExpression(parts[3]);
            }
        }
        st.Revision++;
        return st;
    }

    public string ExportCsv(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "TABEL_FUNGSI.CSV");
        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine("x,f1(x),f1'(x),f2(x),f3(x)");
        int steps = 20;
        for (int i = 0; i <= steps; i++)
        {
            double x = XMin + (XMax - XMin) * i / steps;
            double y1 = MathParser.EvalSafe(Slots[0].Node, x);
            double d1 = CalculusEngine.Derivative(Slots[0].Node, x);
            double y2 = MathParser.EvalSafe(Slots[1].Node, x);
            double y3 = MathParser.EvalSafe(Slots[2].Node, x);
            sb.AppendLine(string.Format(inv, "{0:F3},{1},{2},{3},{4}",
                x, FmtNum(y1), FmtNum(d1), FmtNum(y2), FmtNum(y3)));
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static string FmtNum(double v) =>
        (double.IsNaN(v) || double.IsInfinity(v)) ? "--" : v.ToString("0.000", CultureInfo.InvariantCulture);

    public static string FmtShort(double v) =>
        (double.IsNaN(v) || double.IsInfinity(v)) ? "--" : v.ToString("0.00", CultureInfo.InvariantCulture);
}
