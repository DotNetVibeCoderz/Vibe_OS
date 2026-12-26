// Terminals: the system's own (docs/terminal.md). The screen, its history, the
// shell in it and the line being typed live in the kernel; an app only shows
// one and hands over keys and the pointer. Buitenzorg.UI has the control for
// it (TerminalView).
//
// Off the device a small stand-in answers, so that an app's tests run anywhere.

using System.Text;

namespace Buitenzorg.App;

/// <summary>What a terminal is doing.</summary>
[Flags]
public enum TerminalFlags
{
    None = 0,
    /// <summary>A command runs.</summary>
    Busy = 1,
    /// <summary>Text is selected.</summary>
    Selected = 2,
    /// <summary>A full-screen program has it.</summary>
    Alternate = 4,
    /// <summary>A program asked for the mouse.</summary>
    Mouse = 8,
    /// <summary>The shell in it ended (<c>exit</c>).</summary>
    Ended = 16,
    /// <summary>The bell rang since the last question.</summary>
    Bell = 32,
}

/// <summary>What a click asked the app for.</summary>
[Flags]
public enum TerminalAsk { None = 0, Copied = 1, Pasted = 2, OpenLink = 4 }

/// <summary>A terminal with a shell in it. Needs the permission <c>system</c>.</summary>
public sealed class Terminal : IDisposable
{
    const int OpClose = 17, OpResize = 18, OpKey = 19, OpPointer = 20, OpWheel = 21, OpPaste = 22, OpEdit = 25, OpRun = 26;
    readonly Stand? _sim;

    /// <summary>Its number, for drawing it.</summary>
    public int Id { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }

    Terminal(int id, int w, int h, Stand? sim) { Id = id; Width = w; Height = h; _sim = sim; }

    /// <summary>Opens one of this size in pixels; null when the system refuses.
    /// <paramref name="fontPx"/> 0 = the user's size.</summary>
    public static Terminal? Open(int width, int height, int fontPx = 0)
    {
        width = Math.Clamp(width, 40, 8192);
        height = Math.Clamp(height, 20, 8192);
        try
        {
            long id = Native.TtyOp(16, Size(width, height), fontPx);
            return id > 0 ? new Terminal((int)id, width, height, null) : null;
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { return new Terminal(0, width, height, new Stand()); }
    }

    static long Size(int w, int h) => (long)w | (long)h << 16;
    long Op(int op, long a = 0, long b = 0) => _sim != null || Id == 0 ? 0 : Native.TtyOp(op | (long)Id << 8, a, b);
    long State(int field) => Id == 0 ? 0 : Native.TtyState(Id, field);

    public void Resize(int width, int height)
    {
        width = Math.Clamp(width, 20, 8192);
        height = Math.Clamp(height, 10, 8192);
        if (width == Width && height == Height) return;
        Width = width;
        Height = height;
        Op(OpResize, Size(width, height));
    }

    /// <summary>A key as KeyEventArgs has it; <paramref name="modifiers"/>: 1 Shift, 2 Alt, 4 Ctrl.</summary>
    public void Key(char key, int modifiers)
    {
        if (_sim != null) _sim.Key(key); else Op(OpKey, key, modifiers);
    }

    /// <summary>The pointer at (x, y) in the terminal: <paramref name="kind"/> 0 down, 1 up, 2 moved;
    /// <paramref name="button"/> 0 left, 1 middle, 2 right.</summary>
    public TerminalAsk Pointer(int kind, int button, int x, int y, int modifiers) =>
        (TerminalAsk)Math.Max(0, Op(OpPointer, At(x, y) | (long)kind << 32 | (long)button << 40 | (long)modifiers << 48));

    public void Wheel(int notches, int x, int y, int modifiers) => Op(OpWheel, At(x, y) | (long)(ushort)(short)notches << 32 | (long)modifiers << 48);
    static long At(int x, int y) => (long)(ushort)(short)x | (long)(ushort)(short)y << 16;

    /// <summary>The clipboard, as if it was typed.</summary>
    public void Paste() { if (_sim != null) _sim.Type(Clipboard.GetText()); else Op(OpPaste); }
    public void Paste(string text) { if (_sim != null) _sim.Type(text); else if (text.Length > 0 && Id != 0) Native.TtySend(OpPaste | (long)Id << 8, text); }
    /// <summary>Runs a command line.</summary>
    public void Run(string line) { if (_sim != null) _sim.Type(line + "\n"); else if (line.Length > 0 && Id != 0) Native.TtySend(OpRun | (long)Id << 8, line); }

    /// <summary>The selection to the clipboard; false when nothing is selected.</summary>
    public bool Copy() => _sim != null ? _sim.Copy() : Op(OpEdit, 0) > 0;
    public void SelectAll() { if (_sim != null) _sim.All = true; else Op(OpEdit, 1); }
    public void SelectNothing() { if (_sim != null) _sim.All = false; else Op(OpEdit, 2); }
    /// <summary>Rows up (positive) or down in the history.</summary>
    public void Scroll(int rows) => Op(OpEdit, 3, rows);
    public void Clear() { if (_sim != null) _sim.Out.Clear(); else Op(OpEdit, 4); }
    /// <summary>It has the keyboard: the cursor blinks.</summary>
    public void Focus(bool on) => Op(OpEdit, 5, on ? 1 : 0);

    /// <summary>Changes when it must be drawn again.</summary>
    public long Generation => _sim != null ? _sim.Changes : State(0);
    public int Columns => _sim != null ? 80 : (int)State(2);
    public int Rows => _sim != null ? 25 : (int)State(3);
    public int CellHeight => _sim != null ? 18 : Math.Max(1, (int)State(7));
    public int FontPx => _sim != null ? 14 : (int)State(8);
    public TerminalFlags Flags => _sim != null ? _sim.Flags : Id == 0 ? TerminalFlags.Ended : (TerminalFlags)Math.Max(0, State(9));
    /// <summary>The exit status of the last command.</summary>
    public int LastStatus => _sim != null ? 0 : (int)State(10);

    string TextOf(int which) => Id == 0 ? "" : Native.TtyText(Id, which);
    /// <summary>The title a program set, else what runs, else the folder.</summary>
    public string Title => _sim != null ? "/disk" : TextOf(0);
    public string Selection => _sim != null ? _sim.All ? _sim.Out.ToString() : "" : TextOf(1);
    public string Folder => _sim != null ? "/disk" : TextOf(2);
    /// <summary>The history and the screen as text.</summary>
    public string Text => _sim != null ? _sim.Out.ToString() : TextOf(3);
    /// <summary>The link that was clicked with Ctrl.</summary>
    public string Link => _sim != null ? "" : TextOf(4);

    /// <summary>Ends what runs in it.</summary>
    public void Dispose()
    {
        if (Id != 0) Op(OpClose);
        Id = 0;
    }

    /// <summary>Off the device: a line, and `echo`.</summary>
    sealed class Stand
    {
        public readonly StringBuilder Out = new("$ ");
        readonly StringBuilder _line = new();
        public long Changes = 1;
        public bool All;
        public TerminalFlags Flags = TerminalFlags.None;

        public void Type(string text) { foreach (char c in text) Key(c); }
        public void Key(char c)
        {
            Changes++;
            if (c == '\b') { if (_line.Length > 0) { _line.Length--; Out.Length--; } return; }
            if (c == '\n')
            {
                string line = _line.ToString().Trim();
                _line.Clear();
                Out.Append('\n');
                if (line == "exit") Flags |= TerminalFlags.Ended;
                else if (line.StartsWith("echo ", StringComparison.Ordinal)) Out.Append(line, 5, line.Length - 5).Append('\n');
                else if (line.Length > 0) Out.Append("(di Buitenzorg: ").Append(line).Append(")\n");
                Out.Append("$ ");
            }
            else if (c >= ' ' && c < '\uF700') { _line.Append(c); Out.Append(c); }
        }
        public bool Copy() => All && Clipboard.SetText(Out.ToString());
    }
}

/// <summary>A colour scheme of the terminal.</summary>
public sealed record TerminalScheme(string Name, int Text, int Background, int Cursor, int Selection, int[] Colors);

/// <summary>How every terminal looks (shell <c>terminal</c>, <c>/disk/TERMINAL.CFG</c>).</summary>
public sealed class TerminalStyle
{
    /// <summary>"otomatis" = follows the desktop's theme.</summary>
    public string Scheme = "otomatis";
    public int FontPx = 14, LineHeight = 100, Padding = 8, Opacity = 100;
    /// <summary>batang, blok or garis.</summary>
    public string Cursor = "batang";
    public bool Blink = true, Bright;
    public List<TerminalScheme> Schemes = new();

    /// <summary>What is set now, and every scheme there is.</summary>
    public static TerminalStyle Load()
    {
        var s = new TerminalStyle();
        foreach (var line in (Shell.IsAvailable ? Shell.Run("terminal --raw").Output : Sample).Split('\n'))
        {
            if (line.StartsWith("@skema\t", StringComparison.Ordinal))
            {
                var p = line.TrimEnd().Split('\t');
                if (p.Length < 7) continue;
                var colors = p[6].Split(' ');
                var all = new int[16];
                for (int i = 0; i < 16 && i < colors.Length; i++) all[i] = Rgb(colors[i]);
                s.Schemes.Add(new TerminalScheme(p[1], Rgb(p[2]), Rgb(p[3]), Rgb(p[4]), Rgb(p[5]), all));
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq < 0) continue;
            string v = line.Substring(eq + 1).Trim();
            int.TryParse(v, out int n);
            switch (line.Substring(0, eq))
            {
                case "tema": s.Scheme = v; break;
                case "huruf": s.FontPx = n; break;
                case "baris": s.LineHeight = n; break;
                case "jarak": s.Padding = n; break;
                case "pekat": s.Opacity = n; break;
                case "kursor": s.Cursor = v; break;
                case "kedip": s.Blink = v == "ya"; break;
                case "terang": s.Bright = v == "ya"; break;
            }
        }
        return s;
    }

    /// <summary>Changes one thing for every terminal: <c>Set("huruf", "16")</c>, <c>Set("tema", "Dracula")</c>,
    /// <c>Set("warna latar", "#101820")</c>. Returns why not, or null.</summary>
    public static string? Set(string what, string value)
    {
        if (!Shell.IsAvailable) { Last = what + " " + value; return null; }
        string said = Shell.Run("terminal " + what + " " + value).Output.Trim();
        return said.StartsWith("terminal: ", StringComparison.Ordinal) ? said.Substring(10) : null;
    }

    /// <summary>Off the device: what was set last.</summary>
    public static string Last { get; private set; } = "";

    static int Rgb(string s) => int.TryParse(s.AsSpan().TrimStart('#'), System.Globalization.NumberStyles.HexNumber, null, out int v) ? v : 0;

    const string Sample = "tema=otomatis\nhuruf=14\nbaris=100\njarak=8\npekat=100\nkursor=batang\nkedip=ya\nterang=tidak\n"
        + "@skema\tKebun\t#D8E2DA\t#0E1512\t#8FE0C0\t#2E5A48\t#1A211D #E5735F #8BC97A #E9C46A #6FA8DC #C792EA #6CC4C4 #D8E2DA #7A847E #FF8A75 #A9E59A #FFDB7F #8FC2F2 #DDB2F7 #8FE0E0 #FFFFFF\n"
        + "@skema\tCampbell\t#CCCCCC\t#0C0C0C\t#FFFFFF\t#264F78\t#0C0C0C #C50F1F #13A10E #C19C00 #0037DA #881798 #3A96DD #CCCCCC #767676 #E74856 #16C60C #F9F1A5 #3B78FF #B4009E #61D6D6 #F2F2F2\n";
}
