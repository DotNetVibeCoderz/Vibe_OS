// The Debug tab: source-level debugging of managed C# projects.
// F9 toggles a breakpoint on the caret's line (shown as a red band), F6
// builds and runs the project under `rustnet debug --dap` on this PC,
// Ctrl+F6 deploys it and starts it on the device with `--clrdap=4711`
// (QEMU: hostfwd=tcp::4711-:4711) and attaches. While stopped: F5 continue,
// F10 step over, F11 step into, Shift+F11 step out; the current line is a
// yellow band, the Debug tab shows the call stack and the frame's variables.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;
using MagicAppGen.Models;
using MagicAppGen.Services;

namespace MagicAppGen.Views;

public partial class MainWindow
{
    public const int DeviceDebugPort = 4711;
    readonly Dictionary<string, SortedSet<int>> _breakpoints = new(StringComparer.OrdinalIgnoreCase);
    ManagedDebugger? _dbg;
    DispatcherTimer? _dbgTimer;
    LineMarks? _marks;
    int _execLine;
    string? _execFile;

    bool DebugStopped => _dbg != null && _dbg.Active && !_dbg.Running;

    /// <summary>Draws breakpoint lines (red) and the stopped line (yellow) behind the text.</summary>
    sealed class LineMarks : IBackgroundRenderer
    {
        readonly MainWindow _w;
        static readonly IBrush Bp = new SolidColorBrush(Color.Parse("#40E5735F"));
        static readonly IBrush BpEdge = new SolidColorBrush(Color.Parse("#E5735F"));
        static readonly IBrush Exec = new SolidColorBrush(Color.Parse("#50F2B544"));
        public LineMarks(MainWindow w) { _w = w; }
        public KnownLayer Layer => KnownLayer.Background;

        public void Draw(TextView view, DrawingContext dc)
        {
            if (_w._currentFile == null || !view.VisualLinesValid) return;
            _w._breakpoints.TryGetValue(_w._currentFile, out var bps);
            bool exec = _w._execFile != null && string.Equals(Path.GetFileName(_w._execFile), Path.GetFileName(_w._currentFile), StringComparison.OrdinalIgnoreCase);
            foreach (var vl in view.VisualLines)
            {
                int line = vl.FirstDocumentLine.LineNumber;
                double y = vl.VisualTop - view.ScrollOffset.Y;
                var r = new Avalonia.Rect(0, y, view.Bounds.Width, vl.Height);
                if (bps != null && bps.Contains(line))
                {
                    dc.FillRectangle(Bp, r);
                    dc.FillRectangle(BpEdge, new Avalonia.Rect(0, y, 3, vl.Height));
                }
                if (exec && line == _w._execLine) dc.FillRectangle(Exec, r);
            }
        }
    }

    void EnsureMarks()
    {
        if (_marks != null) return;
        _marks = new LineMarks(this);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_marks);
    }

    void RedrawMarks() { EnsureMarks(); Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background); }

    void OnToggleBreakpoint(object? sender, RoutedEventArgs e)
    {
        if (_currentFile == null) return;
        int line = Editor.TextArea.Caret.Line;
        if (!_breakpoints.TryGetValue(_currentFile, out var set)) _breakpoints[_currentFile] = set = new SortedSet<int>();
        if (!set.Remove(line)) set.Add(line);
        RedrawMarks();
        if (_dbg != null && _dbg.Active && !_dbg.Running)
        {
            var ok = _dbg.SetBreakpoints(Path.GetFileName(_currentFile), set.ToList());
            if (ok.Any(v => !v)) Status("Ada breakpoint di baris tanpa kode — tidak dipasang.", Tone.Busy);
        }
        Status(set.Contains(line) ? $"Breakpoint di baris {line}" : $"Breakpoint baris {line} dilepas");
    }

    IEnumerable<(string File, int[] Lines)> BreakpointList() =>
        _breakpoints.Where(kv => kv.Value.Count > 0 && (_project == null || kv.Key.StartsWith(_project.Dir, StringComparison.OrdinalIgnoreCase)))
                    .Select(kv => (Path.GetFileName(kv.Key), kv.Value.ToArray()));

    async void OnDebugLocal(object? sender, RoutedEventArgs e)
    {
        if (DebugStopped) return;
        if (!RequireProject()) return;
        if (_project!.Kind != AppKind.Managed) { Status("Debugger sumber untuk proyek C# managed (.csproj).", Tone.Busy); return; }
        var rustnet = ManagedDebugger.FindRustnet(_settings.BuitenzorgRoot);
        if (rustnet == null)
        {
            ShowError("rustnet tidak ditemukan. Bangun Vibe_Runtime (cargo build --release -p rustnet-cli) di sebelah repositori Buitenzorg, atau atur variabel RUSTNET.");
            return;
        }
        var r = await BuildStep();
        if (r is null) return;
        var csproj = Directory.GetFiles(_project.Dir, "*.csproj").FirstOrDefault();
        var asm = csproj == null ? _project.Name83 : (System.Xml.Linq.XDocument.Load(csproj).Descendants().FirstOrDefault(x => x.Name.LocalName == "AssemblyName")?.Value?.Trim() ?? Path.GetFileNameWithoutExtension(csproj));
        var dll = Directory.GetFiles(Path.Combine(_project.Dir, "bin", "Release"), asm + ".dll", SearchOption.AllDirectories).FirstOrDefault();
        if (dll == null) { ShowError("Keluaran build tidak ditemukan di bin/Release."); return; }
        // read on the UI thread: the session starts on a worker
        var bps = BreakpointList().ToList();
        var args = ArgsBox.Text ?? "";
        StartDebug(d => d.StartLocal(rustnet, dll, bps, args), "PC (rustnet)");
    }

    async void OnDebugDevice(object? sender, RoutedEventArgs e)
    {
        if (DebugStopped) return;
        if (!RequireProject()) return;
        if (_project!.Kind != AppKind.Managed) { Status("Debugger sumber untuk proyek C# managed (.csproj).", Tone.Busy); return; }
        var args = ((ArgsBox.Text ?? "") + " --clrdap=" + DeviceDebugPort).Trim();
        try
        {
            var r = await BuildStep();
            if (r is null) return;
            await DeployStep(r);
            var cmd = _project.RunCommand(args);
            Log("[debug] " + cmd);
            _pid = await Deployer().RunAsync(cmd);
            StopButton.IsEnabled = _pid != 0;
        }
        catch (BzdpTimeoutException ex) { DeviceUnreachable(ex.Message); return; }
        catch (Exception ex) { ShowError(ex.Message); return; }
        var host = _settings.Device.Host;
        var bps = BreakpointList().ToList();
        StartDebug(d => d.Attach(host, DeviceDebugPort, bps), $"perangkat {host}:{DeviceDebugPort}");
    }

    void StartDebug(Action<ManagedDebugger> start, string where)
    {
        EnsureMarks();
        _dbg?.Dispose();
        var d = new ManagedDebugger(Log);
        _dbg = d;
        BottomTabs.SelectedItem = DebugTab;
        DbgStatus.Text = "Menghubungkan debugger (" + where + ")…";
        DebugBox.Text = "";
        Task.Run(() =>
        {
            try { start(d); Dispatcher.UIThread.Post(() => { DbgStatus.Text = "Berjalan di " + where; UpdateDebugButtons(); }); }
            catch (Exception ex) { Dispatcher.UIThread.Post(() => { DbgStatus.Text = "Gagal tersambung: " + ex.Message; Log("[debug] " + ex.Message); d.Dispose(); if (_dbg == d) _dbg = null; UpdateDebugButtons(); }); }
        });
        _dbgTimer?.Stop();
        _dbgTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _dbgTimer.Tick += (_, _) => PollDebug();
        _dbgTimer.Start();
        UpdateDebugButtons();
    }

    void PollDebug()
    {
        var d = _dbg;
        if (d == null) { _dbgTimer?.Stop(); return; }
        if (!d.Active) return; // still connecting
        bool wasRunning = d.Running;
        if (!d.Poll()) return;
        if (!d.Active)
        {
            _dbgTimer?.Stop();
            DbgStatus.Text = d.Ended;
            Status(d.Ended, Tone.Ok);
            _execLine = 0; _execFile = null;
            RedrawMarks();
            _dbg = null;
            d.Dispose();
            UpdateDebugButtons();
            return;
        }
        if (!d.Running && (wasRunning || d.Frames.Count > 0)) ShowStop(d);
        UpdateDebugButtons();
    }

    void ShowStop(ManagedDebugger d)
    {
        var lines = new List<string> { "Tumpukan panggilan:" };
        foreach (var f in d.Frames) lines.Add("  " + f);
        string scope = "";
        foreach (var (sc, v) in d.Vars)
        {
            if (sc != scope) { lines.Add(sc + ":"); scope = sc; }
            lines.Add("  " + v);
        }
        DebugBox.Text = string.Join("\n", lines);
        string why = d.StopReason switch { "breakpoint" => "breakpoint", "pause" => "dijeda", "step" => "langkah", var x => x };
        DbgStatus.Text = $"Berhenti ({why}) di {d.Stop.File}:{d.Stop.Line}" + (d.Thread > 1 ? $" -- thread {d.Thread}" : "");
        Status(DbgStatus.Text, Tone.Busy);
        BottomTabs.SelectedItem = DebugTab;
        // open the stopped file when it is one of the project's
        if (_project != null && d.Stop.File.Length > 0)
        {
            var path = Directory.EnumerateFiles(_project.Dir, d.Stop.File, SearchOption.AllDirectories)
                .FirstOrDefault(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
            if (path != null)
            {
                _execFile = path;
                _execLine = d.Stop.Line;
                var go = () =>
                {
                    if (d.Stop.Line >= 1 && d.Stop.Line <= Editor.Document.LineCount)
                    {
                        Editor.CaretOffset = Editor.Document.GetLineByNumber(d.Stop.Line).Offset;
                        Editor.ScrollToLine(d.Stop.Line);
                    }
                    RedrawMarks();
                };
                if (!string.Equals(path, _currentFile, StringComparison.OrdinalIgnoreCase)) _ = OpenAndGo(path, go); else go();
            }
        }
    }

    async Task OpenAndGo(string path, Action then)
    {
        await OpenFile(path);
        then();
    }

    void UpdateDebugButtons()
    {
        bool active = _dbg != null;
        bool stopped = DebugStopped;
        DbgContinue.IsEnabled = DbgNext.IsEnabled = DbgIn.IsEnabled = DbgOut.IsEnabled = stopped;
        DbgPause.IsEnabled = active && _dbg!.Active && _dbg.Running;
        DbgStop.IsEnabled = active;
    }

    void Resume(Action<ManagedDebugger> act)
    {
        if (!DebugStopped) return;
        _execLine = 0;
        RedrawMarks();
        act(_dbg!);
        DbgStatus.Text = "Berjalan…";
        UpdateDebugButtons();
    }

    void OnDbgContinue(object? sender, RoutedEventArgs e) => Resume(d => d.Continue());
    void OnDbgNext(object? sender, RoutedEventArgs e) => Resume(d => d.Next());
    void OnDbgStepIn(object? sender, RoutedEventArgs e) => Resume(d => d.StepIn());
    void OnDbgStepOut(object? sender, RoutedEventArgs e) => Resume(d => d.StepOut());
    void OnDbgPause(object? sender, RoutedEventArgs e) { _dbg?.Pause(); }

    void OnDbgStop(object? sender, RoutedEventArgs e)
    {
        _dbgTimer?.Stop();
        _dbg?.Dispose();
        _dbg = null;
        _execLine = 0; _execFile = null;
        RedrawMarks();
        DbgStatus.Text = "Debug dihentikan";
        UpdateDebugButtons();
    }

    /// <summary>The `--screenshot --scene debug` stage, and an end-to-end check of
    /// this panel: build the project, debug it under rustnet with `--selftest`,
    /// a breakpoint on the line containing <paramref name="needle"/>; returns
    /// once it stopped there (false on a timeout).</summary>
    internal string DebugReport => DbgStatus.Text + "\n" + LogBox.Text;

    internal async Task<bool> StageDebugForScreenshot(string projectDir, string needle)
    {
        await OpenProject(projectDir);
        var main = _project!.MainFile ?? Directory.GetFiles(projectDir, "Program.cs")[0];
        await OpenFile(main);
        int line = Editor.Text.Split('\n').ToList().FindIndex(l => l.Contains(needle)) + 1;
        Editor.CaretOffset = Editor.Document.GetLineByNumber(line).Offset;
        OnToggleBreakpoint(this, new RoutedEventArgs());
        ArgsBox.Text = "--selftest";
        OnDebugLocal(this, new RoutedEventArgs());
        long end = Environment.TickCount64 + 180_000;
        while (Environment.TickCount64 < end)
        {
            await Task.Delay(100);
            if (DebugStopped && _execLine == line) return true;
        }
        return false;
    }
}
