// Source-level debugging of managed C# projects from MagicAppGen.
//
// Two targets, one protocol (DAP, client = the shared DapClient.cs):
//  * local  -- `rustnet debug X.dll --dap` (RustCLR on this PC, the same
//              interpreter the device runs), spoken over its stdin/stdout;
//  * device -- the app deployed and started with `--clrdap=PORT` (clrhost
//              serves the adapter over TCP; QEMU needs hostfwd for the port).
// Breakpoints are by file name + line (rustclr-dap matches the file name).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MagicAppGen.Models;
using Buitenzorg.Debugging;

namespace MagicAppGen.Services;

public sealed class ManagedDebugger : IDisposable
{
    readonly Action<string> _log;
    Process? _proc;
    DapClient? _dap;
    public bool Active => _dap != null && !_dap.Closed;
    public bool Running { get; private set; }
    public List<DapFrame> Frames { get; private set; } = new();
    public List<(string Scope, DapVar Var)> Vars { get; private set; } = new();
    public (string File, int Line) Stop { get; private set; } = ("", 0);
    public string StopReason { get; private set; } = "";
    public string Ended { get; private set; } = "";
    /// <summary>Program output (DAP output events), in order.</summary>
    public List<string> Output { get; } = new();

    public event Action? Stopped;
    public event Action? Terminated;

    public ManagedDebugger(Action<string> log) { _log = log; }

    /// <summary>rustnet: $RUSTNET, then next to the repository
    /// (../Vibe_Runtime/RustNetRuntime/target/{release,debug}), then PATH.</summary>
    public static string? FindRustnet(string? buitenzorgRoot)
    {
        var env = Environment.GetEnvironmentVariable("RUSTNET");
        if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
        string exe = OperatingSystem.IsWindows() ? "rustnet.exe" : "rustnet";
        if (!string.IsNullOrEmpty(buitenzorgRoot))
        {
            var parent = Directory.GetParent(Path.GetFullPath(buitenzorgRoot))?.Parent?.FullName;
            foreach (var p in new[] { parent, Directory.GetParent(Path.GetFullPath(buitenzorgRoot))?.FullName })
            {
                if (p == null) continue;
                foreach (var cfg in new[] { "release", "debug" })
                {
                    var c = Path.Combine(p, "Vibe_Runtime", "RustNetRuntime", "target", cfg, exe);
                    if (File.Exists(c)) return c;
                }
            }
        }
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            try { var c = Path.Combine(dir.Trim(), exe); if (File.Exists(c)) return c; } catch { }
        }
        return null;
    }

    /// <summary>Starts the assembly under `rustnet debug --dap` and sets the breakpoints
    /// (file -> lines); the program runs until the first stop.</summary>
    public void StartLocal(string rustnet, string dll, IEnumerable<(string File, int[] Lines)> breakpoints, string args = "")
    {
        var psi = new ProcessStartInfo(rustnet)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(dll))!,
        };
        psi.ArgumentList.Add("debug");
        psi.ArgumentList.Add(dll);
        psi.ArgumentList.Add("--dap");
        if (args.Length > 0)
        {
            psi.ArgumentList.Add("--");
            foreach (var a in args.Split(' ', StringSplitOptions.RemoveEmptyEntries)) psi.ArgumentList.Add(a);
        }
        _proc = Process.Start(psi) ?? throw new InvalidOperationException("rustnet did not start");
        _proc.ErrorDataReceived += (_, e) => { if (e.Data != null) _log("[rustnet] " + e.Data); };
        _proc.BeginErrorReadLine();
        _log($"[debug] rustnet debug {Path.GetFileName(dll)} --dap");
        Begin(DapClient.Over(_proc.StandardOutput.BaseStream, _proc.StandardInput.BaseStream), breakpoints);
    }

    /// <summary>Attaches to an app on the device started with `--clrdap=PORT`.</summary>
    public void Attach(string host, int port, IEnumerable<(string File, int[] Lines)> breakpoints, int timeoutMs = 60000)
    {
        _log($"[debug] menghubungkan ke {host}:{port}");
        Begin(DapClient.Connect(host, port, timeoutMs), breakpoints);
    }

    void Begin(DapClient d, IEnumerable<(string File, int[] Lines)> breakpoints)
    {
        _dap = d;
        Ended = "";
        d.Initialize();
        d.Launch();
        foreach (var (file, lines) in breakpoints)
        {
            var ok = d.SetBreakpoints(file, lines);
            for (int i = 0; i < ok.Length; i++)
                _log(ok[i] ? $"[debug] breakpoint {Path.GetFileName(file)}:{lines[i]}" : $"[debug] breakpoint {Path.GetFileName(file)}:{lines[i]} tidak di baris kode");
        }
        d.ConfigurationDone();
        Running = true;
    }

    public bool[] SetBreakpoints(string file, IList<int> lines) => _dap?.SetBreakpoints(file, lines) ?? new bool[lines.Count];

    /// <summary>Handles waiting events; true when something changed. Call from a UI timer.</summary>
    public bool Poll(int waitMs = 0)
    {
        if (_dap == null) return false;
        bool changed = false;
        Dictionary<string, object>? e;
        while ((e = _dap.NextEvent(waitMs)) != null)
        {
            waitMs = 0;
            changed = true;
            switch (e.S("event"))
            {
                case "output":
                    foreach (var l in (e.O("body").S("output") ?? "").Replace("\r", "").TrimEnd('\n').Split('\n')) { Output.Add(l); _log("  " + l); }
                    break;
                case "stopped":
                    Running = false;
                    StopReason = e.O("body").S("reason") ?? "";
                    Frames = _dap.StackTrace();
                    var top = Frames.FirstOrDefault();
                    Vars = top != null ? _dap.Variables(top.Id) : new();
                    Stop = top != null ? (top.Source, top.Line) : ("", 0);
                    _log($"[debug] berhenti ({StopReason}) di {Stop.File}:{Stop.Line}" + (_dap.StoppedThread > 1 ? $" (thread {_dap.StoppedThread})" : ""));
                    Stopped?.Invoke();
                    break;
                case "continued":
                    Running = true;
                    break;
                case "exited":
                    Ended = "Program selesai (kode " + e.O("body").I("exitCode") + ")";
                    break;
                case "terminated":
                    if (Ended.Length == 0) Ended = "Program berakhir";
                    End();
                    return true;
            }
        }
        if (_dap != null && _dap.Closed) { if (Ended.Length == 0) Ended = "Sambungan debugger terputus"; End(); return true; }
        return changed;
    }

    /// <summary>Polls until the program stops or ends (tests, headless use).</summary>
    public bool WaitStop(int timeoutMs)
    {
        long end = Environment.TickCount64 + timeoutMs;
        while (Active && Running && Environment.TickCount64 < end) Poll(100);
        return Active && !Running;
    }

    public bool WaitEnd(int timeoutMs)
    {
        long end = Environment.TickCount64 + timeoutMs;
        while (Active && Environment.TickCount64 < end) Poll(100);
        return !Active;
    }

    /// <summary>The thread of the last stop (1 = the program's first).</summary>
    public int Thread => _dap?.StoppedThread ?? 1;

    /// <summary>A watch / the debug console: a name, <c>a.b</c>, <c>a[i]</c> in a frame
    /// of the stopped thread (no code runs).</summary>
    public string Evaluate(string expression, int frame = 0) => _dap != null && !Running ? _dap.Evaluate(expression, frame) : "galat: program sedang berjalan";

    public void Continue() { if (_dap != null && !Running) { Running = true; _dap.Continue(); } }
    public void Next() { if (_dap != null && !Running) { Running = true; _dap.Next(); } }
    public void StepIn() { if (_dap != null && !Running) { Running = true; _dap.StepIn(); } }
    public void StepOut() { if (_dap != null && !Running) { Running = true; _dap.StepOut(); } }
    public void Pause() { if (_dap != null && Running) _dap.Pause(); }

    void End()
    {
        Running = false;
        var d = _dap;
        _dap = null;
        try { d?.Dispose(); } catch { }
        _log("[debug] " + Ended);
        Terminated?.Invoke();
    }

    public void Dispose()
    {
        try { if (_dap != null && !_dap.Closed) _dap.Disconnect(); } catch { }
        _dap = null;
        try { if (_proc != null && !_proc.HasExited && !_proc.WaitForExit(2000)) _proc.Kill(true); } catch { }
        _proc = null;
    }
}

/// <summary>`--dap-selftest`: scaffold the managed console template, build it,
/// debug it under rustnet -- a breakpoint stop with a stack and variables, a
/// step, then run to the end.</summary>
public static class ManagedDebugSelfTest
{
    public static async Task<int> RunAsync(string? rustnetOverride)
    {
        int fails = 0, n = 0;
        void Check(bool ok, string what) { n++; if (!ok) fails++; Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what); }
        var root = Models.Settings.FindRepoRoot();
        var rustnet = rustnetOverride ?? ManagedDebugger.FindRustnet(root);
        if (rustnet == null) { Console.WriteLine("dap selftest: rustnet not found (set RUSTNET)"); return 2; }
        var dir = Path.Combine(Path.GetTempPath(), "magicappgen-dap-" + Environment.ProcessId);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var t = ProjectTemplates.Find("managed-console")!;
        var main = ProjectTemplates.Scaffold(t, dir, "Uji Debug", root);
        var builder = new ProjectBuilder(new Models.Settings { BuitenzorgRoot = root ?? "" }, s => { });
        var proj = AppProject.Open(dir)!;
        var built = await builder.BuildAsync(proj);
        Check(built.Ok, "managed-console template builds (" + built.Message + ")");
        if (!built.Ok) return 1;
        var csproj = Directory.GetFiles(dir, "*.csproj")[0];
        var dll = Directory.GetFiles(Path.Combine(dir, "bin", "Release"), Path.GetFileNameWithoutExtension(csproj) + ".dll", SearchOption.AllDirectories)[0];
        // a breakpoint on the first line of Main's body with a statement
        var lines = File.ReadAllLines(main);
        int mainLine = Array.FindIndex(lines, l => l.Contains("static int Main("));
        int bp = 0;
        for (int i = mainLine + 1; i < lines.Length && bp == 0; i++)
        {
            var s = lines[i].Trim();
            if (s.Length > 0 && s != "{" && !s.StartsWith("//") && s.EndsWith(";")) bp = i + 1;
        }
        Check(bp > 0, "a statement line in Main: Program.cs:" + bp);
        using var dbg = new ManagedDebugger(s => { if (Environment.GetEnvironmentVariable("DAP_TRACE") != null) Console.Error.WriteLine(s); });
        dbg.StartLocal(rustnet, dll, new[] { (Path.GetFileName(main), new[] { bp }) });
        Check(dbg.WaitStop(60000), "stopped (" + dbg.StopReason + ")");
        Check(dbg.Stop.File.Equals("Program.cs", StringComparison.OrdinalIgnoreCase) && dbg.Stop.Line == bp, "at Program.cs:" + bp + " (got " + dbg.Stop.File + ":" + dbg.Stop.Line + ")");
        Check(dbg.Frames.Count >= 1 && dbg.Frames[0].Name.Contains("Main"), "stack top is Main (" + string.Join(" <- ", dbg.Frames.Select(f => f.Name)) + ")");
        Check(dbg.Vars.Any(v => v.Var.Name == "args"), "variables: " + string.Join(", ", dbg.Vars.Select(v => v.Var.Name + "=" + v.Var.Value).Take(4)));
        string length = dbg.Evaluate("args.Length");
        Check(length == "0", "evaluate args.Length = " + length);
        dbg.Next();
        Check(dbg.WaitStop(30000) && dbg.Stop.Line > bp, "step over moved to line " + dbg.Stop.Line);
        dbg.SetBreakpoints(Path.GetFileName(main), new int[0]);
        dbg.Continue();
        Check(dbg.WaitEnd(60000), "ran to the end: " + dbg.Ended);
        Check(dbg.Output.Count > 0, "program output came through (" + dbg.Output.Count + " lines)");
        try { Directory.Delete(dir, true); } catch { }
        Console.WriteLine($"dap selftest: {n} checks, {fails} failed");
        return fails == 0 ? 0 : 1;
    }
}

/// <summary>`--dap-attach HOST PORT File.cs:LINE`: attach to an app the device
/// started with `--clrdap=PORT`, stop at the breakpoint, print the stack and
/// variables, step once, then let it run (it keeps running if it is interactive).</summary>
public static class ManagedDebugAttach
{
    public static int Run(string host, int port, string where)
    {
        int colon = where.LastIndexOf(':');
        string file = where.Substring(0, colon);
        int line = int.Parse(where.Substring(colon + 1));
        using var dbg = new ManagedDebugger(s => Console.WriteLine(s));
        dbg.Attach(host, port, new[] { (file, new[] { line }) }, 60000);
        if (!dbg.WaitStop(180000)) { Console.WriteLine("dap attach: no stop (" + dbg.Ended + ")"); return 1; }
        foreach (var f in dbg.Frames) Console.WriteLine("  frame " + f);
        foreach (var (sc, v) in dbg.Vars) Console.WriteLine("  " + sc + ": " + v);
        dbg.Next();
        bool stepped = dbg.WaitStop(60000);
        Console.WriteLine(stepped ? $"dap attach: stepped to {dbg.Stop.File}:{dbg.Stop.Line}" : "dap attach: the step did not stop");
        dbg.SetBreakpoints(file, new int[0]);
        dbg.Continue();
        Console.WriteLine($"dap attach: stopped at {file}:{line} and continued");
        return stepped ? 0 : 1;
    }
}
