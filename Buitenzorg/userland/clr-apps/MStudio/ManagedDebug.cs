// Live debugging of managed C# projects (a folder whose BUILD.TXT names
// `bz build`): F6 builds the project on the build server with
// `bz build DIR --debug=PORT` -- the device saves the DLL and its PDB and
// starts the app under RustCLR's debugger (`--clrdap=PORT`), which waits for
// a client -- and Studio connects to it as a DAP client (DapClient.cs).
//
// While the app runs: F5 continue, F10 step over, F11 step into, Shift+F11
// step out, the Pause button stops it wherever it is. A stop marks the line
// in the editor (when the source is in the project) and fills the Debug panel
// with the call stack and the frame's variables. Breakpoints are the editor's
// (F9 / gutter click), set for every .CS file of the project.

using System.Threading;
using Buitenzorg.App;
using Buitenzorg.Debugging;
using Buitenzorg.UI;

namespace MStudio;

public sealed partial class Studio
{
    public const int DebugPort = 4711;
    DapClient? _dap;
    DispatcherTimer? _dapTimer;
    string _dapDir = "";
    volatile string? _dapError;
    volatile DapClient? _dapPending;
    public bool LiveDebug => _dap != null;
    /// <summary>The last stop of the live session: (file, line), for tests.</summary>
    public (string File, int Line) LiveStop { get; private set; }
    public List<DapFrame> LiveFrames { get; private set; } = new();
    public List<(string Scope, DapVar Var)> LiveVars { get; private set; } = new();
    public bool LiveRunning { get; private set; }
    /// <summary>Breakpoints in files that are not open (sent with the editor's).</summary>
    public List<(string Path, int[] Lines)> ExtraBreakpoints { get; } = new();
    public string LiveEnd { get; private set; } = "";

    /// <summary>F6 on a managed C# project: build with --debug, then attach.</summary>
    public bool DebugManaged()
    {
        if (Current == null || BuildCommand(Current.Path)?.StartsWith("bz build") != true) return false;
        SaveAll();
        string dir = Current.Path.Substring(0, Current.Path.LastIndexOf('/'));
        string cmd = "bz build " + dir + " --debug=" + DebugPort;
        Log("$ " + cmd);
        var r = Shell.Run(cmd);
        foreach (var l in r.Lines) { Log(l); ParseProblem(Current.Path, l); }
        MarkProblems();
        if (!r.Output.Contains("berjalan (pid"))
        {
            _debugSummary.Text = "Build gagal atau build server belum diatur - lihat Keluaran";
            return true;
        }
        AttachManaged("127.0.0.1", DebugPort, dir);
        return true;
    }

    /// <summary>Connects to an app waiting under `--clrdap` (in the background:
    /// the app may still be loading) and sets the project's breakpoints.</summary>
    public void AttachManaged(string host, int port, string projectDir)
    {
        StopLive("");
        _dapDir = projectDir;
        _dapError = null;
        _dapPending = null;
        LiveEnd = "";
        _debugSummary.Text = "Menghubungkan debugger ke " + host + ":" + port + " ...";
        Bottom.SelectedIndex = 3;
        var t = new Thread(() =>
        {
            try
            {
                var d = DapClient.Connect(host, port, 60000);
                d.Initialize();
                d.Launch();
                _dapPending = d;
            }
            catch (Exception e) { _dapError = e.Message; }
        }) { IsBackground = true, Name = "studio-dap-connect" };
        t.Start();
        _dapTimer?.Stop();
        _dapTimer = new DispatcherTimer(200);
        _dapTimer.Tick += () => PollLive();
        _dapTimer.Start();
    }

    /// <summary>The breakpoints of every .CS file in the project (open documents
    /// carry the editor's, others none).</summary>
    void SendBreakpoints()
    {
        if (_dap == null) return;
        foreach (var d in Docs)
        {
            if (Syntax.LangOf(d.Path) != "cs") continue;
            if (_dapDir.Length > 0 && !d.Path.StartsWith(_dapDir + "/")) continue;
            var lines = d.Breakpoints.OrderBy(x => x).ToList();
            var ok = _dap.SetBreakpoints(d.Path, lines);
            int bad = ok.Count(v => !v);
            if (bad > 0) Log("debug: " + bad + " breakpoint di " + d.Name + " tidak di baris yang berisi kode");
        }
        foreach (var (path, lines) in ExtraBreakpoints)
        {
            var ok = _dap.SetBreakpoints(path, lines);
            LastVerified = ok;
        }
    }

    /// <summary>What the adapter said about the last ExtraBreakpoints entry.</summary>
    public bool[] LastVerified { get; private set; } = new bool[0];

    /// <summary>Breakpoints for a file not open in an editor (tests, other files).</summary>
    public bool[] SetLiveBreakpoints(string path, IList<int> lines) => _dap?.SetBreakpoints(path, lines) ?? new bool[lines.Count];

    /// <summary>Drives the session: connection, events, stops. True when it ended.</summary>
    public bool PollLive()
    {
        if (_dapPending != null && _dap == null)
        {
            _dap = _dapPending;
            _dapPending = null;
            SendBreakpoints();
            _dap.ConfigurationDone();
            LiveRunning = true;
            _debugSummary.Text = "Program berjalan di bawah debugger - F6 jeda, F9 breakpoint";
            Log("debug: terhubung, program berjalan");
        }
        if (_dapError != null)
        {
            Log("debug: " + _dapError);
            _debugSummary.Text = "Debugger tidak tersambung: " + _dapError;
            _dapError = null;
            _dapTimer?.Stop();
            return true;
        }
        if (_dap == null) return false;
        Dictionary<string, object>? e;
        while ((e = _dap.NextEvent()) != null)
        {
            switch (e.S("event"))
            {
                case "output":
                    string text = e.O("body").S("output") ?? "";
                    foreach (var l in text.TrimEnd('\n').Split('\n')) Log("  " + l);
                    break;
                case "stopped":
                    LiveRunning = false;
                    ShowLiveStop(e.O("body").S("reason") ?? "");
                    break;
                case "continued":
                    LiveRunning = true;
                    break;
                case "terminated":
                case "exited":
                    int code = e.O("body").I("exitCode");
                    StopLive(e.S("event") == "exited" ? "Program selesai (kode " + code + ")" : "Program berakhir");
                    return true;
            }
        }
        if (_dap != null && _dap.Closed) { StopLive("Sambungan debugger terputus"); return true; }
        return false;
    }

    void ShowLiveStop(string reason)
    {
        if (_dap == null) return;
        LiveFrames = _dap.StackTrace();
        var top = LiveFrames.FirstOrDefault();
        LiveVars = top != null ? _dap.Variables(top.Id) : new List<(string, DapVar)>();
        var t = new List<string> { "Tumpukan panggilan:" };
        foreach (var f in LiveFrames) t.Add("  " + f);
        string scope = "";
        foreach (var (sc, v) in LiveVars)
        {
            if (sc != scope) { t.Add(sc + ":"); scope = sc; }
            t.Add("  " + v);
        }
        _debugView.Text = string.Join("\n", t);
        if (top == null) return;
        LiveStop = (top.Source, top.Line);
        string why = reason == "breakpoint" ? "breakpoint" : reason == "pause" ? "dijeda" : reason == "step" ? "langkah" : reason;
        string thread = _dap.StoppedThread > 1 ? " (thread " + _dap.StoppedThread + ")" : "";
        _debugSummary.Text = "Berhenti (" + why + ") di " + top.Source + " baris " + top.Line + thread + "  -  F5 lanjut, F10 langkah, F11 masuk, Shift+F11 keluar";
        // the source, if it is one of the project's files
        string candidate = _dapDir + "/" + top.Source.ToUpperInvariant();
        if (_dapDir.Length > 0 && Files.GetInfo(candidate) != null)
        {
            if (Current == null || !Current.Path.Equals(candidate, StringComparison.OrdinalIgnoreCase)) OpenFile(candidate);
            Editor.ExecLine = top.Line;
            Editor.GoToLine(top.Line);
        }
        Bottom.SelectedIndex = 3;
        UpdateStatus();
    }

    /// <summary>A watch while stopped: a name, <c>a.b</c>, <c>a[i]</c> (no code runs).</summary>
    public string EvaluateLive(string expression, int frame = 0) =>
        _dap != null && !LiveRunning ? _dap.Evaluate(expression, frame) : "galat: program sedang berjalan";

    public void ContinueLive() { if (_dap != null && !LiveRunning) { Editor.ExecLine = 0; LiveRunning = true; _dap.Continue(); } }
    public void StepLive() { if (_dap != null && !LiveRunning) { LiveRunning = true; _dap.Next(); } }
    public void StepInLive() { if (_dap != null && !LiveRunning) { LiveRunning = true; _dap.StepIn(); } }
    public void StepOutLive() { if (_dap != null && !LiveRunning) { LiveRunning = true; _dap.StepOut(); } }
    public void PauseLive() { if (_dap != null && LiveRunning) _dap.Pause(); }

    public void StopLive(string why)
    {
        _dapTimer?.Stop();
        var d = _dap;
        _dap = null;
        if (d != null)
        {
            try { if (!d.Closed) d.Disconnect(); } catch { }
            Log("debug: " + (why.Length > 0 ? why : "dihentikan"));
        }
        LiveRunning = false;
        LiveEnd = why;
        Editor.ExecLine = 0;
        if (why.Length > 0) _debugSummary.Text = why;
    }

    /// <summary>The Debug panel's buttons for a live session.</summary>
    Control LiveBar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(4, 2) };
        bar.Children.Add(new Button(new TextBlock("Lanjut (F5)"), _ => ContinueLive()).WithClass("subtle"));
        bar.Children.Add(new Button(new TextBlock("Jeda"), _ => PauseLive()).WithClass("subtle"));
        bar.Children.Add(new Button(new TextBlock("Langkah (F10)"), _ => StepLive()).WithClass("subtle"));
        bar.Children.Add(new Button(new TextBlock("Masuk (F11)"), _ => StepInLive()).WithClass("subtle"));
        bar.Children.Add(new Button(new TextBlock("Keluar"), _ => StepOutLive()).WithClass("subtle"));
        bar.Children.Add(new Button(new TextBlock("Hentikan"), _ => StopLive("Dihentikan")).WithClass("subtle"));
        return bar;
    }

    /// <summary>The managed-debugger self-test (on the device): HelloClr ships
    /// with its PDB on /disk; start it under --clrdap, stop at a line, read
    /// the stack and the arguments, run it to the end.</summary>
    public static void SelfTestManagedDebug(Studio st, Checks c)
    {
        const int port = 4799;
        // HelloClr's Program.Check: `checks++;` is line 44
        st.ExtraBreakpoints.Clear();
        st.ExtraBreakpoints.Add(("Program.cs", new[] { 44 }));
        // started, not waited for: it waits for us
        long pid = Programs.Start("helloclr", "--clrdap=" + port);
        c.That(pid > 0, "managed debugger: helloclr started (pid " + pid + ")");
        st.AttachManaged("127.0.0.1", port, "");
        long end = Environment.TickCount64 + 90000;
        while (!st.LiveDebug && st.LiveEnd.Length == 0 && Environment.TickCount64 < end)
        {
            st.PollLive();
            Thread.Sleep(100);
        }
        c.That(st.LiveDebug, "managed debugger: attached to helloclr --clrdap=" + port);
        if (!st.LiveDebug) return;
        c.That(st.LastVerified.Length == 1 && st.LastVerified[0], "managed debugger: breakpoint at Program.cs:44 verified");
        while (st.LiveRunning && st.LiveDebug && Environment.TickCount64 < end) { st.PollLive(); Thread.Sleep(100); }
        c.That(st.LiveStop.File == "Program.cs" && st.LiveStop.Line == 44, "managed debugger: stopped at " + st.LiveStop.File + ":" + st.LiveStop.Line);
        c.That(st.LiveFrames.Count >= 2 && st.LiveFrames[0].Name.Contains("Check"), "managed debugger: stack " + string.Join(" <- ", st.LiveFrames.Select(f => f.Name + ":" + f.Line).Take(2)));
        c.That(st.LiveVars.Any(v => v.Var.Name == "what") && st.LiveVars.Any(v => v.Var.Name == "ok"), "managed debugger: arguments " + string.Join(", ", st.LiveVars.Select(v => v.Var.Name + "=" + v.Var.Value)));
        // evaluate reads the heap: a string argument's text and length
        string what = st.EvaluateLive("what");
        string length = st.EvaluateLive("what.Length");
        c.That(what.StartsWith("\"") && int.TryParse(length, out int n) && n == what.Length - 2, "managed debugger: evaluate what = " + what + ", what.Length = " + length);
        st.SetLiveBreakpoints("Program.cs", new int[0]);
        st.ExtraBreakpoints.Clear();
        st.ContinueLive();
        while (st.LiveDebug && Environment.TickCount64 < end) { st.PollLive(); Thread.Sleep(100); }
        c.That(st.LiveEnd.Contains("selesai") || st.LiveEnd.Contains("berakhir"), "managed debugger: the program ran to its end (" + st.LiveEnd + ")");
    }
}
