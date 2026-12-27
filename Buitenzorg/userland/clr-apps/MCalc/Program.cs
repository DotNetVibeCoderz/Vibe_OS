// Kalkulator -- production calculator with Standard, Scientific, and Programmer
// modes, memory registers (MC/MR/M+/M-/MS), parentheses & full operator
// precedence, live HEX/DEC/OCT/BIN readouts, history tape, and responsive
// desktop/phone/TV layout. Buitenzorg.UI.

using System.Globalization;
using Buitenzorg.UI;

namespace MCalc;

public enum CalcMode { Standard, Scientific, Programmer }
public enum NumBase { Dec = 10, Hex = 16, Oct = 8, Bin = 2 }

public sealed class HistoryEntry
{
    public string Expression { get; }
    public string Result { get; }
    public HistoryEntry(string e, string r) { Expression = e; Result = r; }
    public override string ToString() => Expression + " = " + Result;
}

/// <summary>Calculator view model: Standard, Scientific (trig, log, powers,
/// factorials, parentheses, DEG/RAD), Programmer (HEX/DEC/OCT/BIN + bitwise),
/// and memory registers.</summary>
public sealed class CalcViewModel : ObservableObject
{
    string _display = "0";
    string _expression = "";
    string _memoryBadge = "";
    string _baseReadout = "HEX 0  ·  DEC 0  ·  OCT 0  ·  BIN 0";
    CalcMode _mode = CalcMode.Standard;
    NumBase _progBase = NumBase.Dec;
    bool _radians;
    bool _second;
    double _memory;
    bool _hasMemory;
    readonly List<string> _tokens = new();
    bool _fresh = true;
    bool _justEvaluated;

    public ObservableCollection<HistoryEntry> History { get; } = new();

    public string Display { get => _display; private set { if (SetProperty(ref _display, value)) UpdateBaseReadout(); } }
    public string Expression { get => _expression; private set => SetProperty(ref _expression, value); }
    public string MemoryBadge { get => _memoryBadge; private set => SetProperty(ref _memoryBadge, value); }
    public string BaseReadout { get => _baseReadout; private set => SetProperty(ref _baseReadout, value); }
    public CalcMode Mode
    {
        get => _mode;
        set
        {
            if (SetProperty(ref _mode, value))
            {
                if (value == CalcMode.Programmer)
                {
                    long v = CurrentInt;
                    _progBase = NumBase.Dec;
                    Display = FormatInt(v, _progBase);
                    _tokens.Clear();
                    Expression = "";
                    _fresh = true;
                }
                else
                {
                    _progBase = NumBase.Dec;
                    UpdateBaseReadout();
                }
            }
        }
    }
    public NumBase ProgBase
    {
        get => _progBase;
        set
        {
            if (_mode != CalcMode.Programmer || _progBase == value) return;
            long v = CurrentInt;
            _progBase = value;
            Display = FormatInt(v, _progBase);
            _fresh = true;
            OnPropertyChanged(nameof(ProgBase));
        }
    }
    public bool Radians { get => _radians; set => SetProperty(ref _radians, value); }
    public bool Second { get => _second; set => SetProperty(ref _second, value); }
    public bool HasMemory => _hasMemory;
    public double MemoryValue => _memory;

    public static string Format(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "Tidak terdefinisi";
        if (Math.Abs(v) >= 1e12 || (v != 0 && Math.Abs(v) < 1e-9)) return v.ToString("E4", CultureInfo.InvariantCulture);
        double r = Math.Round(v, 9);
        if (r == Math.Floor(r) && Math.Abs(r) < 1e15) return ((long)r).ToString(CultureInfo.InvariantCulture);
        string s = r.ToString("F9", CultureInfo.InvariantCulture).TrimEnd('0');
        return s.EndsWith(".") ? s.Substring(0, s.Length - 1) : s;
    }

    public static string FormatInt(long v, NumBase b) => b switch
    {
        NumBase.Hex => Convert.ToString(v, 16).ToUpperInvariant(),
        NumBase.Oct => Convert.ToString(v, 8),
        NumBase.Bin => Convert.ToString(v, 2),
        _ => v.ToString(CultureInfo.InvariantCulture),
    };

    double Current => _mode == CalcMode.Programmer ? CurrentInt
        : (double.TryParse(_display, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0);

    public long CurrentInt
    {
        get
        {
            try
            {
                if (_display == "Tidak terdefinisi") return 0;
                if (_mode == CalcMode.Programmer) return Convert.ToInt64(_display.Replace(" ", ""), (int)_progBase);
                return double.TryParse(_display, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? (long)Math.Truncate(d) : 0;
            }
            catch { return 0; }
        }
    }

    void UpdateBaseReadout()
    {
        long v = CurrentInt;
        string bin = Convert.ToString(v & 0xFFFFFFFFL, 2);
        if (bin.Length > 20) bin = ".." + bin.Substring(bin.Length - 18);
        BaseReadout = $"HEX {Convert.ToString(v, 16).ToUpperInvariant()}  ·  DEC {v}  ·  OCT {Convert.ToString(v, 8)}  ·  BIN {bin}";
    }

    static bool IsOp(string t) => t is "+" or "-" or "*" or "/" or "^" or "mod" or "&" or "|" or "xor" or "<<" or ">>";

    static string Sym(string op) => op switch
    {
        "*" => "×",
        "/" => "÷",
        "^" => "^",
        "mod" => "mod",
        "&" => "AND",
        "|" => "OR",
        "xor" => "XOR",
        "<<" => "<<",
        ">>" => ">>",
        _ => op,
    };

    public void Digit(char d)
    {
        char u = char.ToUpperInvariant(d);
        if (_mode == CalcMode.Programmer)
        {
            int val = u >= '0' && u <= '9' ? u - '0' : (u >= 'A' && u <= 'F' ? 10 + (u - 'A') : 99);
            if (val >= (int)_progBase) return;
        }
        else if (u < '0' || u > '9') return;

        if (_justEvaluated) Clear();
        if (_fresh || _display == "0" || _display == "Tidak terdefinisi") { Display = u.ToString(); _fresh = false; }
        else if (_display.Length < (_progBase == NumBase.Bin ? 32 : 16)) Display = _display + u;
    }

    public void Dot()
    {
        if (_mode == CalcMode.Programmer) return;
        if (_justEvaluated) Clear();
        if (_fresh) { Display = "0."; _fresh = false; return; }
        if (!_display.Contains('.')) Display = _display + ".";
    }

    public void Backspace()
    {
        if (_fresh || _justEvaluated) return;
        Display = _display.Length > 1 ? _display.Substring(0, _display.Length - 1) : "0";
        if (_display == "" || _display == "-") Display = "0";
    }

    public void Negate()
    {
        if (_mode == CalcMode.Programmer) { Display = FormatInt(-CurrentInt, _progBase); return; }
        if (_display == "0" || _display == "Tidak terdefinisi") return;
        Display = _display.StartsWith("-") ? _display.Substring(1) : "-" + _display;
    }

    public void Percent()
    {
        if (_mode == CalcMode.Programmer) return;
        Display = Format(Current / 100.0);
    }

    public void Constant(string name)
    {
        if (_justEvaluated) Clear();
        Display = Format(name == "pi" ? Math.PI : Math.E);
        _fresh = false;
    }

    public void OpenParen()
    {
        if (_justEvaluated) Clear();
        if (!_fresh && (_tokens.Count == 0 || !IsOp(_tokens[_tokens.Count - 1])))
        {
            _tokens.Add(_display);
            _tokens.Add("*");
        }
        _tokens.Add("(");
        _fresh = true;
        Expression = DescribeTokens(_tokens);
    }

    public void CloseParen()
    {
        int open = 0;
        foreach (var t in _tokens) { if (t == "(") open++; else if (t == ")") open--; }
        if (open <= 0) return;
        if (!_fresh || (_tokens.Count > 0 && _tokens[_tokens.Count - 1] == "(")) _tokens.Add(_display);
        _tokens.Add(")");
        _fresh = true;
        Expression = DescribeTokens(_tokens);
    }

    public void Operator(char op) => BinaryOp(op.ToString());

    public void BinaryOp(string op)
    {
        if (_justEvaluated) { _justEvaluated = false; _tokens.Clear(); }
        if (_fresh && _tokens.Count > 0 && IsOp(_tokens[_tokens.Count - 1]))
            _tokens[_tokens.Count - 1] = op;
        else
        {
            if (_tokens.Count == 0 || _tokens[_tokens.Count - 1] != ")") _tokens.Add(_mode == CalcMode.Programmer ? CurrentInt.ToString(CultureInfo.InvariantCulture) : _display);
            _tokens.Add(op);
        }
        _fresh = true;
        Expression = DescribeTokens(_tokens);
    }

    public void Unary(string fn)
    {
        if (_display == "Tidak terdefinisi") return;
        if (_mode == CalcMode.Programmer)
        {
            if (fn == "not") { Display = FormatInt(~CurrentInt, _progBase); _fresh = true; }
            return;
        }
        double x = Current;
        double rad = _radians ? x : x * Math.PI / 180.0;
        double r = fn switch
        {
            "sin" => Math.Sin(rad),
            "cos" => Math.Cos(rad),
            "tan" => Math.Abs(Math.Cos(rad)) < 1e-15 ? double.NaN : Math.Tan(rad),
            "asin" => _radians ? Math.Asin(x) : Math.Asin(x) * 180.0 / Math.PI,
            "acos" => _radians ? Math.Acos(x) : Math.Acos(x) * 180.0 / Math.PI,
            "atan" => _radians ? Math.Atan(x) : Math.Atan(x) * 180.0 / Math.PI,
            "ln" => x > 0 ? Math.Log(x) : double.NaN,
            "log" => x > 0 ? Math.Log10(x) : double.NaN,
            "sqrt" => x >= 0 ? Math.Sqrt(x) : double.NaN,
            "sq" => x * x,
            "inv" => x != 0 ? 1.0 / x : double.NaN,
            "abs" => Math.Abs(x),
            "exp" => Math.Exp(x),
            "tenx" => Math.Pow(10, x),
            "fact" => Factorial(x),
            _ => x,
        };
        string expr = $"{fn}({Format(x)})";
        string text = Format(r);
        Expression = expr + " =";
        Display = text;
        if (_tokens.Count == 0) History.Insert(0, new HistoryEntry(expr, text));
        _fresh = true;
        _justEvaluated = _tokens.Count == 0;
    }

    static double Factorial(double x)
    {
        if (x < 0 || x > 170 || Math.Abs(x - Math.Round(x)) > 1e-9) return double.NaN;
        double acc = 1;
        int n = (int)Math.Round(x);
        for (int i = 2; i <= n; i++) acc *= i;
        return acc;
    }

    public void Memory(string op)
    {
        switch (op)
        {
            case "MC": _memory = 0; _hasMemory = false; break;
            case "MR": if (_hasMemory) { Display = _mode == CalcMode.Programmer ? FormatInt((long)_memory, _progBase) : Format(_memory); _fresh = false; _justEvaluated = false; } break;
            case "MS": _memory = Current; _hasMemory = true; _fresh = true; break;
            case "M+": _memory += Current; _hasMemory = true; _fresh = true; break;
            case "M-": _memory -= Current; _hasMemory = true; _fresh = true; break;
        }
        MemoryBadge = _hasMemory ? "M = " + Format(_memory) : "";
        OnPropertyChanged(nameof(HasMemory));
    }

    static string DescribeTokens(List<string> toks)
    {
        var parts = new List<string>();
        foreach (var t in toks)
            parts.Add(IsOp(t) ? Sym(t) : t);
        return string.Join(" ", parts);
    }

    static int Prec(string op) => op switch
    {
        "|" => 1,
        "xor" => 2,
        "&" => 3,
        "<<" or ">>" => 4,
        "+" or "-" => 5,
        "*" or "/" or "mod" => 6,
        "^" => 7,
        _ => 0,
    };

    static double Apply(string op, double a, double b) => op switch
    {
        "+" => a + b,
        "-" => a - b,
        "*" => a * b,
        "/" => b == 0 ? double.NaN : a / b,
        "mod" => b == 0 ? double.NaN : a % b,
        "^" => Math.Pow(a, b),
        "&" => (long)a & (long)b,
        "|" => (long)a | (long)b,
        "xor" => (long)a ^ (long)b,
        "<<" => (long)a << Math.Clamp((int)b, 0, 62),
        ">>" => (long)a >> Math.Clamp((int)b, 0, 62),
        _ => b,
    };

    public void Evaluate()
    {
        if (_tokens.Count == 0) return;
        var toks = new List<string>(_tokens);
        if (!_fresh || IsOp(toks[toks.Count - 1]) || toks[toks.Count - 1] == "(")
            toks.Add(_mode == CalcMode.Programmer ? CurrentInt.ToString(CultureInfo.InvariantCulture) : _display);
        int open = 0;
        foreach (var t in toks) { if (t == "(") open++; else if (t == ")") open--; }
        while (open-- > 0) toks.Add(")");

        string expr = DescribeTokens(toks);
        double result = EvalRpn(toks);
        string text = _mode == CalcMode.Programmer
            ? (double.IsNaN(result) || double.IsInfinity(result) ? "Tidak terdefinisi" : FormatInt((long)Math.Truncate(result), _progBase))
            : Format(result);
        Expression = expr + " =";
        Display = text;
        History.Insert(0, new HistoryEntry(expr, text));
        _tokens.Clear();
        _fresh = true;
        _justEvaluated = true;
    }

    static double EvalRpn(List<string> toks)
    {
        var output = new List<string>();
        var ops = new Stack<string>();
        foreach (var t in toks)
        {
            if (t == "(") ops.Push(t);
            else if (t == ")")
            {
                while (ops.Count > 0 && ops.Peek() != "(") output.Add(ops.Pop());
                if (ops.Count > 0 && ops.Peek() == "(") ops.Pop();
            }
            else if (IsOp(t))
            {
                bool rightAssoc = t == "^";
                while (ops.Count > 0 && IsOp(ops.Peek()) && (rightAssoc ? Prec(ops.Peek()) > Prec(t) : Prec(ops.Peek()) >= Prec(t)))
                    output.Add(ops.Pop());
                ops.Push(t);
            }
            else output.Add(t);
        }
        while (ops.Count > 0) { var o = ops.Pop(); if (o != "(") output.Add(o); }

        var vals = new Stack<double>();
        foreach (var t in output)
        {
            if (IsOp(t))
            {
                if (vals.Count < 2) return double.NaN;
                double b = vals.Pop(), a = vals.Pop();
                vals.Push(Apply(t, a, b));
            }
            else
            {
                if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return double.NaN;
                vals.Push(d);
            }
        }
        return vals.Count > 0 ? vals.Pop() : double.NaN;
    }

    public void Clear()
    {
        _tokens.Clear();
        Display = "0";
        Expression = "";
        _fresh = true;
        _justEvaluated = false;
    }

    public void ClearEntry()
    {
        Display = "0";
        _fresh = true;
    }

    public void ClearHistory() => History.Clear();

    public void Recall(HistoryEntry e)
    {
        Clear();
        Display = e.Result;
        _fresh = false;
    }

    public bool Key(char k)
    {
        if (k >= '0' && k <= '9') Digit(k);
        else if (_mode == CalcMode.Programmer && ((k >= 'a' && k <= 'f') || (k >= 'A' && k <= 'F'))) Digit(k);
        else if (k == '.' || k == ',') Dot();
        else if (k == '+' || k == '-' || k == '*' || k == '/' || k == '^') BinaryOp(k.ToString());
        else if (k == 'x' || k == 'X') BinaryOp("*");
        else if (k == '(') OpenParen();
        else if (k == ')') CloseParen();
        else if (k == '=' || k == Keys.Enter) Evaluate();
        else if (k == Keys.Backspace) Backspace();
        else if (k == Keys.Escape || k == 'c' || k == 'C' || k == Keys.Delete) Clear();
        else if (k == '%') Percent();
        else return false;
        return true;
    }
}

public static class CalcApp
{
    public static (Window, CalcViewModel) Build(bool headless = false)
    {
        var vm = new CalcViewModel();
        var app = Application.Current;
        if (app != null && !HasStyle(app, "Button.op"))
        {
            app.Styles.Add(new Style("Button.op") { { Control.ForegroundProperty, Theme.Accent }, { Control.FontWeightProperty, FontWeight.Bold } });
            app.Styles.Add(new Style("Button.fn") { { Control.ForegroundProperty, Theme.TextMuted } });
            app.Styles.Add(new Style("Button.sci") { { Control.ForegroundProperty, Theme.Info }, { Control.PaddingProperty, new Thickness(6, 5) } });
        }
        var w = new Window("Kalkulator", 400, 560, headless);

        // History flyout with clear button
        var history = new ListBox { ItemsSource = vm.History, MaxHeight = 260, Width = 280 };
        history.ItemTemplate = o =>
        {
            var e = (HistoryEntry)o;
            var s = new StackPanel { Spacing = 2 };
            s.Children.Add(new TextBlock(e.Expression + " =").WithClass("muted"));
            s.Children.Add(new TextBlock(e.Result) { FontWeight = FontWeight.Bold });
            return s;
        };
        var historyButton = new DropDownButton(new Icon(IconKind.Clock, 14)).WithTip("Riwayat perhitungan");
        var empty = new TextBlock("Belum ada perhitungan.") { Margin = new Thickness(4) }.WithClass("muted");
        var clearHist = new Button("Hapus riwayat", _ => { vm.ClearHistory(); empty.IsVisible = true; history.IsVisible = false; }) { Padding = new Thickness(8, 4) }.WithClass("subtle");
        var histHdr = new DockPanel();
        histHdr.Children.Add(clearHist.DockTo(Dock.Right));
        histHdr.Children.Add(new TextBlock("Riwayat") { VerticalAlignment = VerticalAlignment.Center }.WithClass("strong"));
        var historyPanel = new StackPanel { Spacing = 6 };
        historyPanel.Children.Add(histHdr);
        historyPanel.Children.Add(empty);
        historyPanel.Children.Add(history);
        var flyout = new Flyout(historyPanel);
        historyButton.Flyout = flyout;
        flyout.Opened += () => { empty.IsVisible = vm.History.Count == 0; history.IsVisible = vm.History.Count > 0; clearHist.IsVisible = vm.History.Count > 0; };
        history.ItemActivated += l => { if (l.SelectedItem is HistoryEntry h) { vm.Recall(h); flyout.Hide(); } };
        history.SelectionChanged += l => { if (l.SelectedItem is HistoryEntry h) vm.Recall(h); };

        // Mode switcher pills
        var modeBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 0, 0, 8) };
        var bStd = new Button("Standar") { Padding = new Thickness(10, 5), Tag = "mode:std" };
        var bSci = new Button("Ilmiah") { Padding = new Thickness(10, 5), Tag = "mode:sci" };
        var bPrg = new Button("Programmer") { Padding = new Thickness(10, 5), Tag = "mode:prg" };
        modeBar.Children.Add(bStd);
        modeBar.Children.Add(bSci);
        modeBar.Children.Add(bPrg);

        // Specimen Display (Double-Bezel style)
        var memBadge = new TextBlock { FontWeight = FontWeight.Bold }.WithClass("sun")
            .Bind(TextBlock.TextProperty, vm, () => vm.MemoryBadge, nameof(vm.MemoryBadge));
        var expr = new TextBlock { TextAlignment = TextAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis }.WithClass("muted")
            .Bind(TextBlock.TextProperty, vm, () => vm.Expression, nameof(vm.Expression));
        var topDisplay = new DockPanel { MinHeight = 18 };
        topDisplay.Children.Add(memBadge.DockTo(Dock.Left));
        topDisplay.Children.Add(expr);

        var value = new TextBlock { TextAlignment = TextAlignment.Right, FontSize = 24, TextTrimming = TextTrimming.CharacterEllipsis }
            .Bind(TextBlock.TextProperty, vm, () => vm.Display, nameof(vm.Display));
        var baseLine = new TextBlock { TextAlignment = TextAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis, IsVisible = false }.WithClass("faint")
            .Bind(TextBlock.TextProperty, vm, () => vm.BaseReadout, nameof(vm.BaseReadout));
        var displayStack = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Bottom };
        displayStack.Children.Add(topDisplay);
        displayStack.Children.Add(value);
        displayStack.Children.Add(baseLine);
        var display = new Border { Child = displayStack, Padding = new Thickness(14, 10), Margin = new Thickness(0, 0, 0, 8), BorderBrush = Theme.StrokeSoft, BorderThickness = 1 }.WithClass("inset");

        // Memory bar
        var memRow = new Grid { ColumnDefinitions = "*,*,*,*,*", ColumnSpacing = 6, Margin = new Thickness(0, 0, 0, 8) };
        string[] memKeys = { "MC", "MR", "M+", "M-", "MS" };
        for (int i = 0; i < memKeys.Length; i++)
        {
            string mk = memKeys[i];
            var mb = new Button(mk, _ => vm.Memory(mk)) { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 4), Tag = mk }.WithClass("subtle");
            memRow.Children.Add(mb.Col(i));
        }

        // Scientific extension panel
        var sciGrid = new Grid { ColumnDefinitions = "*,*,*,*,*", RowDefinitions = "Auto,Auto,Auto", ColumnSpacing = 6, RowSpacing = 6, Margin = new Thickness(0, 0, 0, 8), IsVisible = false };
        var degBtn = new Button("DEG") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "deg" }.WithClass("sci");
        var secBtn = new Button("2nd") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "2nd" }.WithClass("sci");
        var sinBtn = new Button("sin") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "sin" }.WithClass("sci");
        var cosBtn = new Button("cos") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "cos" }.WithClass("sci");
        var tanBtn = new Button("tan") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "tan" }.WithClass("sci");
        degBtn.Click += _ => { vm.Radians = !vm.Radians; degBtn.Content = vm.Radians ? "RAD" : "DEG"; };
        secBtn.Click += _ =>
        {
            vm.Second = !vm.Second;
            sinBtn.Content = vm.Second ? "asin" : "sin";
            cosBtn.Content = vm.Second ? "acos" : "cos";
            tanBtn.Content = vm.Second ? "atan" : "tan";
            if (vm.Second) secBtn.Classes.Add("accent"); else secBtn.Classes.Remove("accent");
        };
        sinBtn.Click += _ => vm.Unary(vm.Second ? "asin" : "sin");
        cosBtn.Click += _ => vm.Unary(vm.Second ? "acos" : "cos");
        tanBtn.Click += _ => vm.Unary(vm.Second ? "atan" : "tan");
        sciGrid.Children.Add(degBtn.Cell(0, 0));
        sciGrid.Children.Add(secBtn.Cell(0, 1));
        sciGrid.Children.Add(sinBtn.Cell(0, 2));
        sciGrid.Children.Add(cosBtn.Cell(0, 3));
        sciGrid.Children.Add(tanBtn.Cell(0, 4));

        (string label, Action act)[] sciRow1 =
        {
            ("(", () => vm.OpenParen()), (")", () => vm.CloseParen()),
            ("ln", () => vm.Unary("ln")), ("log", () => vm.Unary("log")), ("xʸ", () => vm.BinaryOp("^")),
        };
        (string label, Action act)[] sciRow2 =
        {
            ("√", () => vm.Unary("sqrt")), ("x²", () => vm.Unary("sq")),
            ("1/x", () => vm.Unary("inv")), ("n!", () => vm.Unary("fact")), ("π", () => vm.Constant("pi")),
        };
        for (int i = 0; i < 5; i++)
        {
            var r1 = sciRow1[i];
            sciGrid.Children.Add(new Button(r1.label, _ => r1.act()) { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = r1.label }.WithClass("sci").Cell(1, i));
            var r2 = sciRow2[i];
            sciGrid.Children.Add(new Button(r2.label, _ => r2.act()) { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = r2.label }.WithClass("sci").Cell(2, i));
        }

        // Programmer extension panel
        var progPanel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 8), IsVisible = false };
        var baseRow = new Grid { ColumnDefinitions = "*,*,*,*", ColumnSpacing = 6 };
        var bHex = new Button("HEX") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "base:hex" };
        var bDec = new Button("DEC") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "base:dec" };
        var bOct = new Button("OCT") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "base:oct" };
        var bBin = new Button("BIN") { HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "base:bin" };
        void SyncBaseButtons()
        {
            void Mark(Button b, bool on) { if (on) { if (!b.Classes.Contains("accent")) b.Classes.Add("accent"); } else b.Classes.Remove("accent"); }
            Mark(bHex, vm.ProgBase == NumBase.Hex); Mark(bDec, vm.ProgBase == NumBase.Dec);
            Mark(bOct, vm.ProgBase == NumBase.Oct); Mark(bBin, vm.ProgBase == NumBase.Bin);
        }
        bHex.Click += _ => { vm.ProgBase = NumBase.Hex; SyncBaseButtons(); };
        bDec.Click += _ => { vm.ProgBase = NumBase.Dec; SyncBaseButtons(); };
        bOct.Click += _ => { vm.ProgBase = NumBase.Oct; SyncBaseButtons(); };
        bBin.Click += _ => { vm.ProgBase = NumBase.Bin; SyncBaseButtons(); };
        baseRow.Children.Add(bHex.Col(0)); baseRow.Children.Add(bDec.Col(1)); baseRow.Children.Add(bOct.Col(2)); baseRow.Children.Add(bBin.Col(3));

        var hexRow = new Grid { ColumnDefinitions = "*,*,*,*,*,*", ColumnSpacing = 6 };
        for (int i = 0; i < 6; i++)
        {
            char ch = (char)('A' + i);
            hexRow.Children.Add(new Button(ch.ToString(), _ => vm.Digit(ch)) { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 5), Tag = ch.ToString() }.WithClass("sci").Col(i));
        }
        var bitRow = new Grid { ColumnDefinitions = "*,*,*,*,*,*", ColumnSpacing = 6 };
        (string lbl, Action act)[] bits =
        {
            ("AND", () => vm.BinaryOp("&")), ("OR", () => vm.BinaryOp("|")),
            ("XOR", () => vm.BinaryOp("xor")), ("NOT", () => vm.Unary("not")),
            ("<<", () => vm.BinaryOp("<<")), (">>", () => vm.BinaryOp(">>")),
        };
        for (int i = 0; i < bits.Length; i++)
        {
            var bt = bits[i];
            bitRow.Children.Add(new Button(bt.lbl, _ => bt.act()) { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 5), Tag = bt.lbl }.WithClass("sci").Col(i));
        }
        progPanel.Children.Add(baseRow);
        progPanel.Children.Add(hexRow);
        progPanel.Children.Add(bitRow);

        // Main 4x5 keypad (preserved exact tags & layout for desktop/phone/TV)
        var keys = new Grid { ColumnDefinitions = "*,*,*,*", RowDefinitions = "*,*,*,*,*", ColumnSpacing = 8, RowSpacing = 8 };
        string[] layout = { "C", "±", "%", "÷", "7", "8", "9", "×", "4", "5", "6", "-", "1", "2", "3", "+", "0", ".", "<", "=" };
        var dev = Buitenzorg.App.DeviceInfo.Current;
        bool remote = dev.IsTv || dev.IsWatch;
        for (int i = 0; i < layout.Length; i++)
        {
            string k = layout[i];
            object face = k == "<" ? new Icon(IconKind.ChevronLeft, 14) : (object)k;
            var b = new Button(face) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Focusable = remote, Tag = k };
            if (k == "=") b.Classes.Add("sun");
            else if (k == "÷" || k == "×" || k == "-" || k == "+") b.Classes.Add("op");
            else if (k == "C") b.Classes.Add("danger");
            else if (k == "±" || k == "%" || k == "<") b.Classes.Add("fn");
            if (k == "<") ToolTip.SetTip(b, "Hapus satu angka");
            b.Click += x => Press(vm, (string)x.Tag!);
            keys.Children.Add(b.Cell(i / 4, i % 4));
        }

        void SetMode(CalcMode m)
        {
            vm.Mode = m;
            void Mark(Button b, bool on) { if (on) { if (!b.Classes.Contains("accent")) b.Classes.Add("accent"); b.Classes.Remove("subtle"); } else { b.Classes.Remove("accent"); if (!b.Classes.Contains("subtle")) b.Classes.Add("subtle"); } }
            Mark(bStd, m == CalcMode.Standard);
            Mark(bSci, m == CalcMode.Scientific);
            Mark(bPrg, m == CalcMode.Programmer);
            sciGrid.IsVisible = m == CalcMode.Scientific;
            progPanel.IsVisible = m == CalcMode.Programmer;
            baseLine.IsVisible = m == CalcMode.Programmer;
            SyncBaseButtons();
            w.InvalidateLayout();
        }
        bStd.Click += _ => SetMode(CalcMode.Standard);
        bSci.Click += _ => SetMode(CalcMode.Scientific);
        bPrg.Click += _ => SetMode(CalcMode.Programmer);

        var topArea = new StackPanel { Spacing = 0 };
        topArea.Children.Add(modeBar);
        topArea.Children.Add(display);
        topArea.Children.Add(memRow);
        topArea.Children.Add(sciGrid);
        topArea.Children.Add(progPanel);

        var root = new DockPanel { Margin = new Thickness(14) };
        root.Children.Add(Kit.Header("Alat", "Kalkulator", IconKind.Grid, 0xE9B44C, historyButton).DockTo(Dock.Top));
        root.Children.Add(new CalcBody(topArea, display, keys));
        w.Content = root;
        w.UnhandledKey += e => { if (vm.Key(e.Key)) e.Handled = true; };

        SetMode(CalcMode.Standard);
        app?.Apply(w);
        return (w, vm);
    }

    static bool HasStyle(Application a, string sel)
    {
        foreach (var s in a.Styles) if (s.Text == sel) return true;
        return false;
    }

    static void Press(CalcViewModel vm, string k)
    {
        switch (k)
        {
            case "C": vm.Clear(); break;
            case "±": vm.Negate(); break;
            case "%": vm.Percent(); break;
            case "÷": vm.Operator('/'); break;
            case "×": vm.Operator('*'); break;
            case "-": vm.Operator('-'); break;
            case "+": vm.Operator('+'); break;
            case ".": vm.Dot(); break;
            case "<": vm.Backspace(); break;
            case "=": vm.Evaluate(); break;
            default: vm.Digit(k[0]); break;
        }
    }

    static Button Key(Window w, string k)
    {
        foreach (var d in w.Descendants()) if (d is Button b && (b.Tag as string) == k) return b;
        throw new InvalidOperationException("no key " + k);
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Kalkulator");
        var (w, vm) = Build(headless: true);
        w.UpdateLayout();
        foreach (var k in new[] { "1", "2", "+", "3", "=" }) w.SimulateClick(Key(w, k));
        c.Equal("15", vm.Display, "12 + 3 by clicks");
        var value = (TextBlock)FindDisplay(w);
        c.Equal("15", value.Text, "display bound to the view model");
        w.SimulateKeys("7*6\n");
        c.Equal("42", vm.Display, "7*6 by keyboard");
        w.SimulateKeys("2+3*4=");
        c.Equal("14", vm.Display, "precedence 2+3*4");
        w.SimulateKeys("1/0\n");
        c.Equal("Tidak terdefinisi", vm.Display, "divide by zero");
        w.SimulateKeys("9.5-0.25=");
        c.Equal("9.25", vm.Display, "decimals");
        c.That(vm.History.Count == 5, "history has 5 entries");

        // Scientific mode: parentheses, power, trig, sqrt, factorial, memory
        w.SimulateClick(Key(w, "mode:sci"));
        w.UpdateLayout();
        w.SimulateKeys("(2+3)*4=");
        c.Equal("20", vm.Display, "scientific parentheses (2+3)*4");
        w.SimulateKeys("2^10=");
        c.Equal("1024", vm.Display, "scientific power 2^10");
        w.SimulateKeys("90");
        vm.Unary("sin");
        c.Equal("1", vm.Display, "sin(90 deg) = 1");
        w.SimulateKeys("5");
        vm.Unary("fact");
        c.Equal("120", vm.Display, "5! = 120");
        vm.Memory("MS");
        w.SimulateKeys("80");
        vm.Memory("M+");
        vm.Clear();
        vm.Memory("MR");
        c.Equal("200", vm.Display, "memory MS + M+ + MR = 200");
        vm.Memory("MC");
        c.That(!vm.HasMemory, "memory MC clears");

        // Programmer mode: HEX/BIN + bitwise
        w.SimulateClick(Key(w, "mode:prg"));
        w.UpdateLayout();
        w.SimulateKeys("255");
        vm.ProgBase = NumBase.Hex;
        c.Equal("FF", vm.Display, "programmer 255 -> HEX FF");
        vm.BinaryOp("&");
        w.SimulateKeys("0F=");
        c.Equal("F", vm.Display, "programmer 0xFF AND 0x0F = F");
        w.SimulateClick(Key(w, "mode:std"));
        w.UpdateLayout();

        w.RenderFrame();
        c.That(w.LastFrameOps > 40, "frame drew " + w.LastFrameOps + " ops");
        var eq = Key(w, "=");
        int w0 = eq.Bounds.Width, h0 = eq.Bounds.Height;
        w.Resize(800, 560);
        w.UpdateLayout();
        int w1 = eq.Bounds.Width, h1 = eq.Bounds.Height;
        w.Resize(400, 560);
        w.UpdateLayout();
        c.That(w1 > w0 * 1.5 && eq.Bounds.Width == w0 && eq.Bounds.Height == h0,
            "keys follow the window size (" + w0 + "x" + h0 + " -> " + w1 + "x" + h1 + " -> " + eq.Bounds.Width + "x" + eq.Bounds.Height + ")");
        w.Resize(720, 1240);
        w.UpdateLayout();
        Control disp = eq;
        foreach (var d in w.Descendants()) if (d is CalcBody cb) disp = cb.Display;
        int kw = eq.Bounds.Width, kh = eq.Bounds.Height;
        c.That(kh <= kw + 2 && disp.Bounds.Height > 120 && eq.Bounds.Bottom > 1100,
            "upright: keys " + kw + "x" + kh + " at the bottom, display " + disp.Bounds.Height + " px tall");
        w.Resize(400, 560);
        w.UpdateLayout();
        Buitenzorg.App.DeviceInfo.Simulate(Buitenzorg.App.DeviceInfo.Tv, 1920, 1080);
        try
        {
            var (tw, tvm) = Build(headless: true);
            tw.Resize(900, 700);
            tw.UpdateLayout();
            var five = Key(tw, "5");
            five.Focus();
            tw.SimulateKeys(Keys.Right.ToString());
            bool right = tw.FocusedControl == Key(tw, "6");
            tw.SimulateKeys(Keys.Down.ToString());
            bool down = tw.FocusedControl == Key(tw, "3");
            tw.SimulateKeys(Keys.Enter.ToString() + Keys.Up.ToString() + Keys.Up.ToString() + Keys.Left.ToString() + Keys.Enter);
            c.That(right && down && tvm.Display == "38", "TV: arrows move the focus over the keys, OK presses (" + tvm.Display + ")");
        }
        finally { Buitenzorg.App.DeviceInfo.ResetSimulation(); }
        return c;
    }

    static Control FindDisplay(Window w)
    {
        foreach (var d in w.Descendants()) if (d is TextBlock t && t.FontSize == 24 && t.TextAlignment == TextAlignment.Right) return t;
        throw new InvalidOperationException("no display");
    }
}

public sealed class CalcBody : Panel
{
    const int Rows = 5, Cols = 4, Gap = 8;
    readonly Control _top, _display, _keys;
    public Control Display => _display;

    public CalcBody(Control top, Control display, Control keys)
    {
        _top = top;
        _display = display;
        _keys = keys;
        Children.Add(top);
        Children.Add(keys);
    }

    int KeysHeight(int w, int h, int topMin)
    {
        int cell = (w - (Cols - 1) * Gap) / Cols;
        int square = Rows * cell + (Rows - 1) * Gap;
        return Math.Max(140, Math.Min(square, h - topMin));
    }

    protected override Size MeasureOverride(Size a)
    {
        _top.Measure(a);
        int th = _top.DesiredSize.Height;
        int kh = KeysHeight(a.Width, a.Height, th);
        _keys.Measure(new Size(a.Width, kh));
        return new Size(Math.Max(_top.DesiredSize.Width, _keys.DesiredSize.Width), th + _keys.DesiredSize.Height);
    }

    protected override void ArrangeOverride(Rect b)
    {
        int kh = KeysHeight(b.Width, b.Height, _top.DesiredSize.Height);
        int topH = Math.Max(0, b.Height - kh);
        _top.Arrange(new Rect(b.X, b.Y, b.Width, topH));
        // On tall screens let the display box absorb spare vertical space
        if (topH > _top.DesiredSize.Height + 20)
            _display.Arrange(new Rect(_display.Bounds.X, _display.Bounds.Y, _display.Bounds.Width, _display.Bounds.Height + (topH - _top.DesiredSize.Height)));
        _keys.Arrange(new Rect(b.X, b.Bottom - kh, b.Width, kh));
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = CalcApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, _) = CalcApp.Build();
        app.Run(w);
        return 0;
    }
}
