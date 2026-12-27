// Buitenzorg.App -- the operating-system API for managed C# apps (RustCLR).
//
// A managed app is an ordinary `dotnet build` assembly that references this
// library; CLRHOST.ELF loads both from /disk and implements every
// [DllImport("buitenzorg")] below on top of the Buitenzorg syscalls. The host
// does the marshalling (a managed string becomes UTF-8 bytes, an int[] a
// pixel buffer), because a pointer in RustCLR is a reference into the managed
// heap, not an address the kernel could read.

using System.Runtime.InteropServices;

namespace Buitenzorg.App;

/// <summary>The host's native entry points (CLRHOST.ELF, "pinvoke:buitenzorg!...").</summary>
internal static class Native
{
    [DllImport("buitenzorg")] internal static extern int WinCreate(string title, int width, int height);
    [DllImport("buitenzorg")] internal static extern int WinDraw(int window, int op, int x, int y, int w, int h, int color, string text);
    [DllImport("buitenzorg")] internal static extern int WinBlit(int window, int x, int y, int w, int h, int[] pixels);
    [DllImport("buitenzorg")] internal static extern int WinBlitRgba(int window, int x, int y, int w, int h, int[] pixels, int stride);
    [DllImport("buitenzorg")] internal static extern int WinPresent(int window);
    [DllImport("buitenzorg")] internal static extern int KeyRead();
    [DllImport("buitenzorg")] internal static extern int ScreenWidth();
    [DllImport("buitenzorg")] internal static extern int ScreenHeight();
    [DllImport("buitenzorg")] internal static extern int IsInteractive();
    [DllImport("buitenzorg")] internal static extern long TtyOp(long operationAndTerminal, long a, long b);
    [DllImport("buitenzorg")] internal static extern long TtySend(long operationAndTerminal, string text);
    [DllImport("buitenzorg")] internal static extern string TtyText(long terminal, int which);
    [DllImport("buitenzorg")] internal static extern long TtyState(long terminal, int field);
    [DllImport("buitenzorg")] internal static extern int IdleInhibit(int on);
    [DllImport("buitenzorg")] internal static extern string ClipboardGet();
    [DllImport("buitenzorg")] internal static extern int ClipboardSet(string text);
    [DllImport("buitenzorg")] internal static extern long ClipboardSeq();
    [DllImport("buitenzorg")] internal static extern long Spawn(string path, string args);
    [DllImport("buitenzorg")] internal static extern long Wait(long pid);
    [DllImport("buitenzorg")] internal static extern string FsList(string path);
    [DllImport("buitenzorg")] internal static extern string FsReadText(string path);
    [DllImport("buitenzorg")] internal static extern long FsSize(string path);
    [DllImport("buitenzorg")] internal static extern int FsReadInto(string path, byte[] buffer);
    [DllImport("buitenzorg")] internal static extern int FsWriteText(string path, string text);
    [DllImport("buitenzorg")] internal static extern int FsWriteBytes(string path, byte[] data, int offset, int count);
    [DllImport("buitenzorg")] internal static extern int FsAppend(string path, byte[] data, int offset, int count);
    [DllImport("buitenzorg")] internal static extern int AudioRead(int op, byte[]? buffer);
    [DllImport("buitenzorg")] internal static extern int FsOp(int op, string path, string path2);
    [DllImport("buitenzorg")] internal static extern string FsStat(string path);
    [DllImport("buitenzorg")] internal static extern string ProcList();
    [DllImport("buitenzorg")] internal static extern int ProcKill(long pid);
    [DllImport("buitenzorg")] internal static extern long SysStat(int field);
    [DllImport("buitenzorg")] internal static extern string ShellRun(string line);
    [DllImport("buitenzorg")] internal static extern int Notify(string title, string body);
    [DllImport("buitenzorg", EntryPoint = "Notify")] internal static extern int NotifyFlags(string title, string body, int flags);
    [DllImport("buitenzorg")] internal static extern int ProfZone(string name, long ns);
    [DllImport("buitenzorg")] internal static extern long WinCtl(long opAndWindow, long arg);
}

/// <summary>
/// Desktop notifications: a toast in the top-right corner for a few seconds,
/// kept in the action center (the bell in the tray). The app name shown is the
/// program's. Off the device the notifications are kept in <see cref="Posted"/>.
/// </summary>
public static class Notifications
{
    static bool _offDevice;
    static int _simId;

    /// <summary>What was posted off the device (title, body), for tests.</summary>
    public static readonly List<string> Posted = new();

    /// <summary>Post a notification; returns its id (-1 when refused).</summary>
    public static int Show(string title, string body = "") => Show(title, body, false);

    /// <summary>Post a notification. While a full-screen program has the
    /// screen or "do not disturb" is on, a normal one waits in the action
    /// center and toasts afterwards; <paramref name="urgent"/> shows at once.</summary>
    public static int Show(string title, string body, bool urgent)
    {
        if (!_offDevice)
        {
            try { return Native.NotifyFlags(title, body, urgent ? 1 : 0); }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _offDevice = true; }
        }
        Posted.Add((urgent ? "! " : "") + title + " -- " + body);
        return ++_simId;
    }
}

/// <summary>The display's refresh: wait for the next vertical blank to draw
/// one frame per refresh (no tearing, no wasted CPU).</summary>
public static class Display
{
    static bool _offDevice;
    static long _simCount;

    static long Ctl(long op, long arg)
    {
        if (!_offDevice)
        {
            try { return Native.WinCtl(op, arg); }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _offDevice = true; }
        }
        return -1;
    }

    /// <summary>Block until the next vblank; returns the vblank counter.</summary>
    public static long WaitVsync()
    {
        long r = Ctl(3, 0);
        if (_offDevice)
        {
            Thread.Sleep(16);
            return ++_simCount;
        }
        return r;
    }

    /// <summary>The refresh rate in Hz (60 when it cannot be read).</summary>
    public static double RefreshHz
    {
        get
        {
            long r = Ctl(4, 0);
            long mhz = r & 0xFFFFFFFF;
            return r < 0 || mhz == 0 ? 60.0 : mhz / 1000.0;
        }
    }

    internal static long Fullscreen(int window, bool on) => Ctl(0 | ((long)window << 8), on ? 1 : 0);
}

/// <summary>Colors as 0xRRGGBB.</summary>
public static class Colors
{
    public const int Black = 0x000000;
    public const int White = 0xFFFFFF;
    public const int Red = 0xE5484D;
    public const int Green = 0x46A758;
    public const int Blue = 0x3E63DD;
    public const int Yellow = 0xF5D90A;
    public const int Gray = 0x8B8D98;
    public const int Leaf = 0x7CC4A4;
    public const int Forest = 0x12301F;

    public static int Rgb(int r, int g, int b) => ((r & 0xFF) << 16) | ((g & 0xFF) << 8) | (b & 0xFF);
}

/// <summary>A window on the Buitenzorg desktop. Draw into it, then <see cref="Present"/>.</summary>
public sealed class Window
{
    // DrawCmd ops (bz-abi draw_op).
    const int FillRectOp = 0, TextOp = 1, ClearOp = 2, LineOp = 3, EllipseOp = 4, FillEllipseOp = 5, RectOp = 6;

    public int Id { get; }
    public int Width { get; }
    public int Height { get; }

    public Window(string title, int width, int height)
    {
        Id = Native.WinCreate(title, width, height);
        if (Id == 0)
            throw new InvalidOperationException("Buitenzorg: the window could not be created (no desktop?)");
        Width = width;
        Height = height;
    }

    void Draw(int op, int x, int y, int w, int h, int color, string text = "")
    {
        if (Native.WinDraw(Id, op, x, y, w, h, color, text) != 0)
            throw new InvalidOperationException("Buitenzorg: draw command refused");
    }

    public void Clear(int color) => Draw(ClearOp, 0, 0, 0, 0, color);
    public void FillRect(int x, int y, int w, int h, int color) => Draw(FillRectOp, x, y, w, h, color);
    public void DrawRect(int x, int y, int w, int h, int color) => Draw(RectOp, x, y, w, h, color);
    public void DrawLine(int x0, int y0, int x1, int y1, int color) => Draw(LineOp, x0, y0, x1 - x0, y1 - y0, color);
    public void DrawEllipse(int x, int y, int w, int h, int color) => Draw(EllipseOp, x, y, w, h, color);
    public void FillEllipse(int x, int y, int w, int h, int color) => Draw(FillEllipseOp, x, y, w, h, color);
    public void DrawText(int x, int y, string text, int color) => Draw(TextOp, x, y, 0, 0, color, text);

    /// <summary>Copy a w*h block of 0xAARRGGBB pixels into the window at (x, y).</summary>
    public void Blit(int x, int y, int w, int h, int[] pixels)
    {
        if (pixels.Length < w * h)
            throw new ArgumentException("pixel buffer smaller than w*h", nameof(pixels));
        if (Native.WinBlit(Id, x, y, w, h, pixels) != 0)
            throw new InvalidOperationException("Buitenzorg: blit refused");
    }

    /// <summary>Copy a System.Drawing <c>Bitmap</c> or a SkiaSharp <c>SKBitmap</c> /
    /// <c>SKImage</c> / <c>SKSurface</c> into the window at (x, y). On the device
    /// the pixels go straight from the image (no managed loop); off it they are
    /// read through the real library and simulated like any other blit.</summary>
    public void DrawImage(object image, int x, int y)
    {
        if (image == null) throw new ArgumentNullException(nameof(image));
        if (Pictures2D.TryPresent(image, Id, x, y)) return;
        if (Pictures2D.TryRaw(image, out int[] raw, out int w, out int h))
        {
            if (Native.WinBlitRgba(Id, x, y, w, h, raw, w) != 0)
                throw new InvalidOperationException("Buitenzorg: blit refused");
            return;
        }
        int[] rgb = Pictures2D.ToRgb(image, out w, out h);
        Blit(x, y, w, h, rgb);
    }

    /// <summary>Recompose the desktop so what was drawn becomes visible.</summary>
    public void Present() => Native.WinPresent(Id);

    /// <summary>Exclusive full screen on / off (games, video): the window's
    /// client area becomes the whole screen and the desktop shell is hidden.
    /// Returns the client size as (width, height); (0, 0) when refused.</summary>
    public (int Width, int Height) SetFullscreen(bool on)
    {
        long r = Display.Fullscreen(Id, on);
        if (r < 0 || r > 0xFFFFFFFFL) return (0, 0);
        return ((int)(r & 0xFFFF), (int)((r >> 16) & 0xFFFF));
    }
}

/// <summary>The keyboard (keys reach the app whose window has the focus).</summary>
public static class Keyboard
{
    public const char Escape = (char)27;

    /// <summary>One key, or '\0' when none is waiting.</summary>
    public static char Read() => (char)Native.KeyRead();
}

/// <summary>The display.</summary>
public static class Screen
{
    public static int Width => Native.ScreenWidth();
    public static int Height => Native.ScreenHeight();
}

/// <summary>The session the app runs in.</summary>
public static class Session
{
    /// <summary>
    /// True once the desktop is live (an app started from the shell or the
    /// Start menu); false while the boot self-tests run, when an app should
    /// draw, report and exit rather than wait for a keyboard.
    /// </summary>
    public static bool IsInteractive => Native.IsInteractive() != 0;

    /// <summary>Game mode: true keeps the desktop awake (no screensaver) while
    /// this program runs -- for games and media; false releases it. The kernel
    /// releases it by itself when the program ends. Ignored off the device.</summary>
    public static void KeepAwake(bool on)
    {
        try { Native.IdleInhibit(on ? 1 : 0); }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { }
    }
}

/// <summary>
/// The system clipboard (text), shared with every program and the Terminal
/// (Ctrl+V pastes there; `clip` / `paste` in the shell). Off the device a
/// private in-memory clipboard stands in.
/// </summary>
public static class Clipboard
{
    static string _sim = "";
    static long _simSeq;
    static bool _offDevice;

    /// <summary>The clipboard's text ("" when empty).</summary>
    public static string GetText()
    {
        if (!_offDevice)
        {
            try { return Native.ClipboardGet() ?? ""; }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _offDevice = true; }
        }
        return _sim;
    }

    /// <summary>Replace the clipboard (at most 64 KiB of UTF-8; false when refused).</summary>
    public static bool SetText(string text)
    {
        text ??= "";
        if (!_offDevice)
        {
            try { return Native.ClipboardSet(text) == 0; }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _offDevice = true; }
        }
        if (System.Text.Encoding.UTF8.GetByteCount(text) > 64 * 1024) return false;
        _sim = text;
        _simSeq++;
        return true;
    }

    /// <summary>Grows with every change (watch it to notice copies made elsewhere).</summary>
    public static long Sequence
    {
        get
        {
            if (!_offDevice)
            {
                try { return Native.ClipboardSeq(); }
                catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _offDevice = true; }
            }
            return _simSeq;
        }
    }

    public static bool ContainsText => GetText().Length > 0;
}

/// <summary>Other programs.</summary>
public static class Programs
{
    /// <summary>Start a program (an app name, or a /disk path to an ELF or a .DLL); its pid.</summary>
    public static long Start(string path, string args = "")
    {
        long pid = Native.Spawn(path, args);
        if (pid <= 0)
            throw new InvalidOperationException("Buitenzorg: could not start " + path);
        return pid;
    }

    /// <summary>Wait for a program to exit; its exit code.</summary>
    public static long WaitForExit(long pid) => Native.Wait(pid);

    /// <summary>An argument as <see cref="Start"/> wants it: quoted when it holds spaces.</summary>
    public static string Quote(string argument) => argument.Contains(' ') ? "\"" + argument + "\"" : argument;

    /// <summary>What a program prints, line by line as it comes, until it ends; its
    /// exit code. Blocks: call it next to the window. (<paramref name="log"/>
    /// answers `logs PID --since N`; tests give their own.)</summary>
    public static long Follow(long pid, Action<string> line, Func<string, ShellResult>? log = null)
    {
        log ??= Shell.Run;
        long next = 0;
        while (true)
        {
            var lines = log("logs " + pid + " --since " + next).Lines;
            if (lines.Length > 0 && lines[0].StartsWith("@next "))
            {
                var w = lines[0].Split(' '); // @next N running | @next N exit 0xCODE
                long.TryParse(w[1], out next);
                int n = lines.Length;
                while (n > 1 && lines[n - 1].Length == 0) n--;
                for (int i = 1; i < n; i++) line(lines[i]);
                if (w.Length > 3 && w[2] == "exit") return Convert.ToInt64(w[3].Substring(2), 16);
            }
            // a program that printed nothing has no log
            else if (!Processes.List().Exists(p => p.Pid == pid)) return 0;
            System.Threading.Thread.Sleep(200);
        }
    }

    /// <summary>The pid in the shell's "app 'x' berjalan (pid N)", 0 = another line.</summary>
    public static long PidIn(string line)
    {
        int p = line.IndexOf("(pid ");
        return p >= 0 && line.EndsWith(")") && long.TryParse(line.Substring(p + 5, line.Length - p - 6), out long pid) ? pid : 0;
    }
}

/// <summary>The result of <see cref="Shell.Run"/>.</summary>
public sealed class ShellResult
{
    public bool Ok { get; }
    public string Output { get; }
    public ShellResult(bool ok, string output) { Ok = ok; Output = output; }
    /// <summary>The output split into lines (none for empty output).</summary>
    public string[] Lines => Output.Length == 0 ? new string[0] : Output.Split('\n');
}

/// <summary>The built-in shell (what the Terminal runs): pipes, redirection,
/// scripts, `script js|ts|py FILE`, coreutils, `bz ...` -- with the user's rights.</summary>
public static class Shell
{
    static bool? _onDevice;

    /// <summary>Run one command line; its output and whether it succeeded.
    /// Off the device a small simulation answers (echo, true/false; anything
    /// else reports that it would run on Buitenzorg).</summary>
    public static ShellResult Run(string line)
    {
        if (_onDevice != false)
        {
            try
            {
                string r = Native.ShellRun(line);
                _onDevice = true;
                bool ok = r.Length == 0 || r[0] == '0';
                int nl = r.IndexOf('\n');
                return new ShellResult(ok, nl < 0 ? "" : r.Substring(nl + 1));
            }
            catch (DllNotFoundException) { _onDevice = false; }
            catch (EntryPointNotFoundException) { _onDevice = false; }
        }
        return Simulate(line);
    }

    /// <summary>Run a command line; a program it starts (`csc`, `bz pack`, `run X`)
    /// is followed to its end, its lines given as they come. True = all went
    /// well. Blocks: call it next to the window.</summary>
    public static bool RunToEnd(string line, Action<string> say)
    {
        var r = Run(line);
        bool ok = r.Ok;
        foreach (var l in r.Lines)
        {
            long pid = Programs.PidIn(l);
            if (pid == 0) say(l);
            else if (Programs.Follow(pid, say) != 0) ok = false;
        }
        return ok;
    }

    /// <summary>True on Buitenzorg, where commands really run (a package needs the
    /// permission <c>system</c> for them; asking this needs none).</summary>
    public static bool IsAvailable
    {
        get
        {
            if (_onDevice == null)
            {
                try { Native.IsInteractive(); _onDevice = true; }
                catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { _onDevice = false; }
            }
            return _onDevice == true;
        }
    }

    static ShellResult Simulate(string line)
    {
        string t = line.Trim();
        if (t == "true") return new ShellResult(true, "");
        if (t == "false") return new ShellResult(false, "");
        if (t.StartsWith("echo ")) return new ShellResult(true, t.Substring(5));
        return new ShellResult(true, "(simulasi) " + t);
    }
}

/// <summary>Size, kind and last change of a file or folder (<see cref="Files.GetInfo"/>).</summary>
public sealed class FileInfoData
{
    public string Path { get; }
    public string Name { get; }
    public long Size { get; }
    public bool IsDirectory { get; }
    /// <summary>Last change (local time, 2-second steps); null when unknown.</summary>
    public DateTime? Modified { get; }
    public FileInfoData(string path, long size, bool dir, DateTime? modified)
    {
        Path = path;
        Name = path.TrimEnd('/').Substring(path.TrimEnd('/').LastIndexOf('/') + 1);
        Size = size;
        IsDirectory = dir;
        Modified = modified;
    }
}

/// <summary>An entry of a directory listing.</summary>
public sealed class FileEntry
{
    public string Name { get; }
    public string Path { get; }
    public bool IsDirectory { get; }
    public FileEntry(string name, string path, bool isDirectory) { Name = name; Path = path; IsDirectory = isDirectory; }
    public override string ToString() => Name;
}

/// <summary>The virtual file system: /disk (FAT, persistent), /ram, ... with folders
/// (VFAT long names per component: /disk/Proyek Saya/catatan harian.txt; case is ignored).
/// Off the device (tests on a development machine) it falls back to an in-memory /ram.</summary>
public static class Files
{
    static Dictionary<string, string>? _sim;
    static readonly HashSet<string> _simDirs = new HashSet<string>();
    static readonly Dictionary<string, DateTime> _simTimes = new Dictionary<string, DateTime>();
    /// <summary>Simulated files holding bytes (one char per byte) rather than text.</summary>
    static readonly HashSet<string> _simBinary = new HashSet<string>();
    /// <summary>The most one FS_WRITE / FS_APPEND call takes.</summary>
    const int WriteChunk = 1 << 20;

    static string Latin1(byte[] b, int offset, int count)
    {
        var c = new char[count];
        for (int i = 0; i < count; i++) c[i] = (char)b[offset + i];
        return new string(c);
    }

    static bool Sim(Exception e)
    {
        if (e is OutOfMemoryException) return false;
        _sim ??= new Dictionary<string, string>();
        return true;
    }

    /// <summary>The mounts ("") or the files of a mount ("/disk").</summary>
    public static List<FileEntry> List(string path)
    {
        string text;
        if (_sim != null) text = SimList(path);
        else
        {
            try { text = Native.FsList(path); }
            catch (Exception e) when (Sim(e)) { text = SimList(path); }
        }
        var result = new List<FileEntry>();
        foreach (var line in text.Split('\n'))
        {
            if (line.Length == 0) continue;
            bool dir = line.EndsWith("/");
            string name = dir ? line.Substring(0, line.Length - 1) : line;
            string full = path.Length == 0 ? "/" + name : path.TrimEnd('/') + "/" + name;
            result.Add(new FileEntry(name, full, dir || path.Length == 0));
        }
        return result;
    }

    static string SimList(string path)
    {
        if (path.Length == 0) return "ram/\n";
        string prefix = path.TrimEnd('/') + "/";
        var seen = new List<string>();
        var sb = new System.Text.StringBuilder();
        void Add(string line) { if (!seen.Contains(line)) { seen.Add(line); sb.Append(line).Append('\n'); } }
        foreach (var d in _simDirs)
            if (d.StartsWith(prefix) && d.IndexOf('/', prefix.Length) < 0) Add(d.Substring(prefix.Length) + "/");
        foreach (var k in _sim!.Keys)
            if (k.StartsWith(prefix) && k.IndexOf('/', prefix.Length) < 0) Add(k.Substring(prefix.Length));
        return sb.ToString();
    }

    static bool SimExists(string p) => _sim!.ContainsKey(p) || _simDirs.Contains(p) || p == "/ram";
    static string ParentOf(string p) { int i = p.TrimEnd('/').LastIndexOf('/'); return i <= 0 ? "/" : p.Substring(0, i); }

    /// <summary>Create a folder (its parent must exist); false if refused (exists, bad 8.3 name, read-only).</summary>
    public static bool CreateDirectory(string path)
    {
        path = path.TrimEnd('/');
        if (_sim != null)
        {
            if (SimExists(path) || !SimExists(ParentOf(path))) return false;
            _simDirs.Add(path);
            _simTimes[path] = DateTime.Now;
            return true;
        }
        try { return Native.FsOp(0, path, "") == 0; }
        catch (Exception e) when (Sim(e)) { return CreateDirectory(path); }
    }

    /// <summary>Delete a file or an empty folder.</summary>
    public static bool Delete(string path)
    {
        path = path.TrimEnd('/');
        if (_sim != null)
        {
            if (_sim.Remove(path)) return true;
            if (!_simDirs.Contains(path)) return false;
            foreach (var k in _sim.Keys) if (k.StartsWith(path + "/")) return false;
            foreach (var d in _simDirs) if (d.StartsWith(path + "/")) return false;
            return _simDirs.Remove(path);
        }
        try { return Native.FsOp(1, path, "") == 0; }
        catch (Exception e) when (Sim(e)) { return Delete(path); }
    }

    /// <summary>Rename and / or move a file or folder (to another drive: files only, copied).
    /// The target must not exist.</summary>
    public static bool Move(string from, string to)
    {
        from = from.TrimEnd('/'); to = to.TrimEnd('/');
        if (_sim != null)
        {
            if (!SimExists(from) || SimExists(to) || !SimExists(ParentOf(to)) || to.StartsWith(from + "/")) return false;
            if (_sim.TryGetValue(from, out var text)) { _sim.Remove(from); _sim[to] = text; return true; }
            var moves = new List<string>();
            foreach (var d in _simDirs) if (d == from || d.StartsWith(from + "/")) moves.Add(d);
            foreach (var d in moves) { _simDirs.Remove(d); _simDirs.Add(to + d.Substring(from.Length)); }
            var files = new List<string>(_sim.Keys);
            foreach (var k in files) if (k.StartsWith(from + "/")) { var t = _sim[k]; _sim.Remove(k); _sim[to + k.Substring(from.Length)] = t; }
            return true;
        }
        try { return Native.FsOp(2, from, to) == 0; }
        catch (Exception e) when (Sim(e)) { return Move(from, to); }
    }

    /// <summary>Size, kind and last change; null if it does not exist.</summary>
    /// <summary>Copies a file, or a folder with everything in it. What is there already
    /// is not overwritten: false, and nothing changes. A copy that fails half way is
    /// taken back.</summary>
    public static bool Copy(string from, string to)
    {
        var what = GetInfo(from);
        if (what == null || GetInfo(to) != null) return false;
        if (!what.IsDirectory) return CopyFile(from, to);
        if ((to.TrimEnd('/') + "/").StartsWith(from.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase)) return false;
        var made = new List<string>();
        var todo = new Queue<(string From, string To)>();
        todo.Enqueue((from.TrimEnd('/'), to.TrimEnd('/')));
        bool ok = true;
        while (ok && todo.Count > 0)
        {
            var (f, t) = todo.Dequeue();
            if (!(ok = CreateDirectory(t))) break;
            made.Add(t);
            foreach (var e in List(f))
            {
                if (e.IsDirectory) { todo.Enqueue((f + "/" + e.Name, t + "/" + e.Name)); continue; }
                if (!(ok = CopyFile(f + "/" + e.Name, t + "/" + e.Name))) break;
                made.Add(t + "/" + e.Name);
            }
        }
        for (int i = made.Count - 1; !ok && i >= 0; i--) Delete(made[i]);
        return ok;
    }

    static bool CopyFile(string from, string to)
    {
        long size = Size(from);
        if (size <= 4 << 20)
        {
            var all = ReadAllBytes(from);
            return all != null && WriteAllBytes(to, all);
        }
        try
        {
            // a piece at a time: a film does not fit into memory
            using var source = System.IO.File.OpenRead(from);
            var piece = new byte[1 << 20];
            bool first = true;
            for (int n; (n = source.Read(piece, 0, piece.Length)) > 0; first = false)
            {
                bool wrote = first ? WriteAllBytes(to, n == piece.Length ? piece : piece[..n]) : AppendAllBytes(to, piece, 0, n);
                if (!wrote) { Delete(to); return false; }
            }
            return Size(to) == size;
        }
        catch (Exception) { Delete(to); return false; }
    }

    public static FileInfoData? GetInfo(string path)
    {
        path = path.TrimEnd('/');
        if (_sim != null)
        {
            DateTime? t = _simTimes.TryGetValue(path, out var w) ? w : null;
            if (_sim.TryGetValue(path, out var text)) return new FileInfoData(path, System.Text.Encoding.UTF8.GetByteCount(text), false, t);
            if (_simDirs.Contains(path) || path == "/ram") return new FileInfoData(path, 0, true, t);
            return null;
        }
        string s;
        try { s = Native.FsStat(path); }
        catch (Exception e) when (Sim(e)) { return GetInfo(path); }
        var f = s.Split(',');
        if (f.Length < 4) return null;
        int date = int.Parse(f[2]), time = int.Parse(f[3]);
        DateTime? when = null;
        if (date != 0)
        {
            int y = 1980 + (date >> 9), mo = (date >> 5) & 15, d = date & 31;
            int h = time >> 11, mi = (time >> 5) & 63, sec = (time & 31) * 2;
            if (mo >= 1 && mo <= 12 && d >= 1 && d <= 31 && h < 24 && mi < 60 && sec < 60) when = new DateTime(y, mo, d, h, mi, sec);
        }
        return new FileInfoData(path, long.Parse(f[0]), f[1] != "0", when);
    }

    /// <summary>True for a name the FAT volumes accept: a VFAT long name of up to 255 characters
    /// ("Catatan Harian.txt", "FOTO") without control characters or <c>" * / : &lt; &gt; ? \ |</c>,
    /// not ending in a dot or a space.</summary>
    public static bool IsValidName(string name)
    {
        if (name.Length == 0 || name.Length > 255 || name == "." || name == "..") return false;
        if (name.EndsWith(".") || name.EndsWith(" ")) return false;
        foreach (char c in name)
            if (c < ' ' || c == '"' || c == '*' || c == '/' || c == ':' || c == '<' || c == '>' || c == '?' || c == '\\' || c == '|') return false;
        return true;
    }

    /// <summary>A writable place for scratch files: /ram when it is mounted (PC), else /disk.</summary>
    public static string ScratchDirectory
    {
        get
        {
            foreach (var m in List("")) if (m.Name == "ram") return "/ram";
            return "/disk";
        }
    }

    public static string ReadAllText(string path)
    {
        if (_sim != null) return _sim.TryGetValue(path, out var t) ? t : "";
        try { return Native.FsReadText(path); }
        catch (Exception e) when (Sim(e)) { return ReadAllText(path); }
    }

    /// <summary>The size in bytes, -1 when it cannot be read.</summary>
    /// <summary>A file's bytes (null if it cannot be read; up to 16 MiB).</summary>
    public static byte[]? ReadAllBytes(string path)
    {
        if (_sim != null)
        {
            if (!_sim.TryGetValue(path, out var t)) return null;
            if (!_simBinary.Contains(path)) return System.Text.Encoding.UTF8.GetBytes(t);
            var b = new byte[t.Length];
            for (int i = 0; i < b.Length; i++) b[i] = (byte)t[i];
            return b;
        }
        long size = Size(path);
        if (size <= 0) return null;
        var buf = new byte[size];
        try
        {
            int n = Native.FsReadInto(path, buf);
            if (n < 0) return null;
            if (n < buf.Length) Array.Resize(ref buf, n);
            return buf;
        }
        catch (Exception e) when (Sim(e)) { return ReadAllBytes(path); }
    }

    public static long Size(string path)
    {
        if (_sim != null) return _sim.TryGetValue(path, out var t) ? t.Length : -1;
        try { return Native.FsSize(path); }
        catch (Exception e) when (Sim(e)) { return Size(path); }
    }

    /// <summary>Create or replace a file; false when the mount refused it.</summary>
    public static bool WriteAllText(string path, string text)
    {
        if (_sim != null) { if (_simDirs.Contains(path)) return false; _sim[path] = text; _simBinary.Remove(path); _simTimes[path] = DateTime.Now; return true; }
        try { return Native.FsWriteText(path, text) == System.Text.Encoding.UTF8.GetByteCount(text) || text.Length == 0; }
        catch (Exception e) when (Sim(e)) { return WriteAllText(path, text); }
    }

    /// <summary>Create or replace a file with bytes (any size: past 1 MiB the rest is appended).</summary>
    public static bool WriteAllBytes(string path, byte[] data)
    {
        if (_sim != null) { if (_simDirs.Contains(path)) return false; _sim[path] = Latin1(data, 0, data.Length); _simBinary.Add(path); _simTimes[path] = DateTime.Now; return true; }
        try
        {
            int first = Math.Min(data.Length, WriteChunk);
            if (Native.FsWriteBytes(path, data, 0, first) != first && first > 0) return false;
            return first == data.Length || AppendAllBytes(path, data, first, data.Length - first);
        }
        catch (Exception e) when (Sim(e)) { return WriteAllBytes(path, data); }
    }

    /// <summary>Add bytes to the end of a file, creating it when missing (FS_APPEND:
    /// what is already on disk is not rewritten, so a growing download or log
    /// costs only the new bytes).</summary>
    public static bool AppendAllBytes(string path, byte[] data, int offset, int count)
    {
        if (offset < 0 || count < 0 || offset + count > data.Length) return false;
        if (_sim != null)
        {
            if (_simDirs.Contains(path)) return false;
            string old = "";
            if (_sim.TryGetValue(path, out var t))
            {
                if (_simBinary.Contains(path)) old = t;
                else { var tb = System.Text.Encoding.UTF8.GetBytes(t); old = Latin1(tb, 0, tb.Length); }
            }
            _sim[path] = old + Latin1(data, offset, count);
            _simBinary.Add(path);
            _simTimes[path] = DateTime.Now;
            return true;
        }
        try
        {
            for (int done = 0; done < count;)
            {
                int n = Math.Min(WriteChunk, count - done);
                if (Native.FsAppend(path, data, offset + done, n) != n) return false;
                done += n;
            }
            return true;
        }
        catch (Exception e) when (Sim(e)) { return AppendAllBytes(path, data, offset, count); }
    }

    public static bool AppendAllBytes(string path, byte[] data) => AppendAllBytes(path, data, 0, data.Length);
}

/// <summary>A process or kernel task (PROC_LIST).</summary>
public sealed class ProcessInfo
{
    public long Pid { get; }
    public string Name { get; }
    /// <summary>0 runnable, 1 running, 2 finished.</summary>
    public int State { get; }
    public long CpuTicks { get; }
    public bool IsApp { get; }

    /// <summary>Threads of a program (1 for a kernel task); memory in KiB
    /// (image + stack + committed heap; 0 for kernel tasks); started at, in ms
    /// since the kernel started (0 = unknown). Filled by <see cref="Processes.ListDetailed"/>.</summary>
    public int Threads { get; init; } = 1;
    public long MemoryKiB { get; init; }
    public long StartedMs { get; init; }

    public ProcessInfo(long pid, string name, int state, long cpu, bool app) { Pid = pid; Name = name; State = state; CpuTicks = cpu; IsApp = app; }

    public string StateText => State == 1 ? "berjalan" : State == 0 ? "siap" : "selesai";
}

public static class Processes
{
    /// <summary>Off the device: a fixed sample, so apps can be tested on a development machine.</summary>
    const string Sample = "0,1,812,0,boot\n1,0,40,0,dahan\n7,1,95,1,clrhost\n9,0,12,1,files\n";

    public static List<ProcessInfo> List()
    {
        var l = new List<ProcessInfo>();
        string text;
        try { text = Native.ProcList(); } catch (Exception e) when (e is not OutOfMemoryException) { text = Sample; }
        foreach (var line in text.Split('\n'))
        {
            var f = line.Split(',');
            if (f.Length < 5) continue;
            l.Add(new ProcessInfo(long.Parse(f[0]), f[4], int.Parse(f[1]), long.Parse(f[2]), f[3] == "1"));
        }
        return l;
    }

    /// <summary>Off the device: what <c>ps --raw</c> would answer.</summary>
    const string DetailSample = "@proc\t0\t0\t1\t812\t1\t0\t0\tboot\n@proc\t1\t0\t0\t40\t1\t0\t0\tdahan\n"
        + "@proc\t7\t1\t1\t95\t3\t24576\t5200\tclrhost\n@proc\t9\t1\t0\t12\t1\t1540\t9100\tfiles\n";

    /// <summary>The processes with threads, memory and start time (<c>ps --raw</c>
    /// through the shell); falls back to <see cref="List"/> on an older system.</summary>
    public static List<ProcessInfo> ListDetailed()
    {
        string text = Shell.IsAvailable ? Shell.Run("ps --raw").Output : DetailSample;
        var l = new List<ProcessInfo>();
        foreach (var line in text.Split('\n'))
        {
            var f = line.Split('\t');
            if (f.Length < 9 || f[0] != "@proc") continue;
            l.Add(new ProcessInfo(long.Parse(f[1]), f[8], int.Parse(f[3]), long.Parse(f[4]), f[2] == "1")
            {
                Threads = int.Parse(f[5]),
                MemoryKiB = long.Parse(f[6]),
                StartedMs = long.Parse(f[7]),
            });
        }
        return l.Count > 0 ? l : List();
    }

    public static bool Kill(long pid)
    {
        try { return Native.ProcKill(pid) == 0; } catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }
}

/// <summary>One system service (<c>layanan --raw</c>).</summary>
public sealed class ServiceInfo
{
    public string Name { get; }
    /// <summary>on, off, done or waiting.</summary>
    public string State { get; }
    /// <summary>service (service manager), network (switchable) or task (kernel task).</summary>
    public string Kind { get; }
    public string Detail { get; }
    public ServiceInfo(string name, string state, string kind, string detail) { Name = name; State = state; Kind = kind; Detail = detail; }

    public string StateText => State switch { "on" => "berjalan", "off" => "mati", "done" => "selesai", _ => "menunggu" };
    public string KindText => Kind switch { "service" => "layanan", "network" => "jaringan/sistem", _ => "tugas kernel" };
    /// <summary>A service that can be switched on and off (with its own shell command).</summary>
    public bool CanSwitch => Name == "ssh" || Name == "deploy" || Name == "firewall" || Name == "vnc" || Name == "rdp";
}

/// <summary>The system's services: what the service manager started, the
/// network services and the kernel's background tasks.</summary>
public static class Services
{
    const string Sample = "@svc\tnet\ton\tservice\tlayanan sistem\n@svc\tlog\tdone\tservice\tbutuh net\n"
        + "@svc\tssh\toff\tnetwork\tserver SSH port 22; 0 sesi, 0 login\n@svc\tdeploy\toff\tnetwork\tbz-link (UDP/TCP 7070); 0 permintaan\n"
        + "@svc\tfirewall\ton\tnetwork\taturan /disk/FIREWALL.CFG\n@svc\tnetwork\ton\tnetwork\talamat 10.0.2.15\n"
        + "@svc\tvnc\toff\tnetwork\tremote desktop VNC port 5900; 0 penonton\n@svc\trdp\toff\tnetwork\tremote desktop RDP port 3389 (TLS)\n"
        + "@svc\taudio\toff\tnetwork\tmixer + keluaran suara\n@svc\tcompose-band\twaiting\ttask\ttugas kernel 4, 9 tick CPU\n";

    public static List<ServiceInfo> List()
    {
        string text = Shell.IsAvailable ? Shell.Run("layanan --raw").Output : Sample;
        var l = new List<ServiceInfo>();
        foreach (var line in text.Split('\n'))
        {
            var f = line.Split('\t');
            if (f.Length < 5 || f[0] != "@svc") continue;
            l.Add(new ServiceInfo(f[1], f[2], f[3], f[4]));
        }
        return l;
    }

    /// <summary>The services that can be switched on and off (here, in
    /// Pengaturan > Layanan and with `layanan on|off NAME`).</summary>
    public static readonly string[] Switchable = { "ssh", "vnc", "rdp", "deploy", "firewall" };

    /// <summary>Switch a network service (ssh, vnc, rdp, deploy, firewall) on or off; the shell's answer.</summary>
    public static ShellResult Switch(string name, bool on)
    {
        if (Array.IndexOf(Switchable, name) < 0)
            return new ShellResult(false, name + " tidak bisa dinyalakan/dimatikan dari sini");
        if (name == "vnc" || name == "rdp") return RemoteDesktop.Switch(name, on);
        return Shell.Run(name + (on ? " on" : " off"));
    }
}

/// <summary>Live system figures (SYS_STAT).</summary>
public static class SystemInfo
{
    static long Stat(int field)
    {
        try { return Native.SysStat(field); }
        catch (Exception e) when (e is not OutOfMemoryException) { return field switch { 0 => 1820, 1 => 18, 2 => 9 << 20, 3 => 32 << 20, 4 => 12, _ => 512 }; }
    }

    public static long UptimeSeconds { get { long hz = Stat(1); return hz > 0 ? Stat(0) / hz : 0; } }
    /// <summary>Uptime in timer ticks, and ticks per second (process CPU times are in the same ticks).</summary>
    public static long UptimeTicks => Stat(0);
    public static long TickRate => Stat(1);
    public static long KernelHeapUsed => Stat(2);
    public static long KernelHeapTotal => Stat(3);
    public static long TaskCount => Stat(4);
    public static long MemoryMiB => Stat(5);
}
