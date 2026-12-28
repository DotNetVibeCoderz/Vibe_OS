namespace Buitenzorg.Runtime.Sys;

/// <summary>
/// Buitenzorg OS syscall ABI v1 — mirror of the Rust crate <c>kernel/abi</c>
/// (<c>bz-abi</c>). The Rust side is the source of truth; keep both in sync.
/// Numbers are stable once released: append-only, never renumber.
/// </summary>
public static class SyscallNumbers
{
    /// <summary>Query the ABI version implemented by the kernel.</summary>
    public const ulong AbiVersion = 0;

    /// <summary>Write bytes to the kernel debug console. a0 = ptr, a1 = len.</summary>
    public const ulong DebugWrite = 1;

    /// <summary>Terminate the calling task. a0 = exit code.</summary>
    public const ulong Exit = 2;

    /// <summary>Cooperatively yield the CPU.</summary>
    public const ulong Yield = 3;

    /// <summary>Monotonic timer ticks since boot.</summary>
    public const ulong Ticks = 4;

    /// <summary>Fill a <see cref="FramebufferInfo"/> pointed to by a0.</summary>
    public const ulong FbInfo = 5;

    /// <summary>Create a window: a0=title ptr, a1=title len, a2=(w&lt;&lt;32)|h. Returns id.</summary>
    public const ulong WinCreate = 6;

    /// <summary>Execute a <see cref="DrawCmd"/>: a0=window id, a1=ptr to DrawCmd.</summary>
    public const ulong WinCmd = 7;

    /// <summary>Recompose the desktop so the window's canvas becomes visible. a0=id.</summary>
    public const ulong WinPresent = 8;

    /// <summary>Pop one keyboard character (Unicode scalar); 0 when empty.</summary>
    public const ulong KeyRead = 9;

    /// <summary>Fill an array of <see cref="ProcInfo"/>: a0=buffer, a1=max count. Returns count.</summary>
    public const ulong ProcList = 10;

    /// <summary>Terminate a task/process by id: a0=pid. Returns 0 on success.</summary>
    public const ulong ProcKill = 11;

    /// <summary>Fill a <see cref="SysStat"/> pointed to by a0.</summary>
    public const ulong SysStatCall = 12;

    /// <summary>Map anonymous user pages (v0.15 "Matang" PAL): a0=size, a1=prot. Returns base VA.</summary>
    public const ulong Mmap = 13;

    /// <summary>Change protection: a0=addr, a1=size, a2=prot. Returns 0.</summary>
    public const ulong Mprotect = 14;

    /// <summary>Unmap a user range: a0=addr, a1=size. Returns 0.</summary>
    public const ulong Munmap = 15;

    /// <summary>Spawn a ring-3 thread: a0=entry rip, a1=arg, a2=stack top. Returns thread id.</summary>
    public const ulong ThreadCreate = 16;

    /// <summary>Wait for a thread to finish: a0=thread id. Returns 0.</summary>
    public const ulong ThreadJoin = 17;

    /// <summary>Terminate the calling thread: a0=exit code. Does not return.</summary>
    public const ulong ThreadExit = 18;

    /// <summary>Futex wait: if *a0 == a1, block until woken. Returns 0.</summary>
    public const ulong FutexWait = 19;

    /// <summary>Futex wake: wake up to a1 threads blocked on a0. Returns count woken.</summary>
    public const ulong FutexWake = 20;

    /// <summary>Return the calling thread's id (pthread_self foundation).</summary>
    public const ulong ThreadSelf = 21;

    /// <summary>Monotonic high-resolution counter (CPU timestamp counter).</summary>
    public const ulong ClockMono = 22;

    /// <summary>Fill an <see cref="AudioInfo"/> at a0. Returns 0 on success.</summary>
    public const ulong AudioStat = 23;

    /// <summary>Set the master output volume: a0 = 0..=100 percent. Returns 0.</summary>
    public const ulong AudioSetVolume = 24;

    /// <summary>Play a generated sine tone: a0 = frequency Hz, a1 = duration ms.</summary>
    public const ulong AudioTone = 25;

    /// <summary>Play 16-bit stereo PCM: a0 = samples ptr, a1 = length bytes.</summary>
    public const ulong AudioPlay = 26;

    /// <summary>Fill an array of <see cref="PkgInfo"/>: a0 = buffer, a1 = max. Returns count.</summary>
    public const ulong PkgList = 27;

    /// <summary>Install/remove a package: a0 = name ptr, a1 = len, a2 = action (1=install).</summary>
    public const ulong PkgSet = 28;

    /// <summary>List a VFS directory: a0 = NUL-terminated path, a1 = FsEntry[] ptr, a2 = max. Returns count.</summary>
    public const ulong FsList = 29;

    /// <summary>Read a file's bytes: a0 = NUL-terminated path, a1 = out buffer, a2 = max bytes. Returns bytes read.</summary>
    public const ulong FsRead = 30;

    /// <summary>Returns 1 in an interactive session (desktop up), 0 during headless boot-demo runs. No arguments.</summary>
    public const ulong IsInteractive = 31;

    /// <summary>Write a file's bytes: a0 = NUL-terminated path, a1 = source buffer, a2 = byte count. Returns bytes written.</summary>
    public const ulong FsWrite = 32;

    /// <summary>Read the CMOS real-time clock: a0 = out ptr to an <see cref="RtcTime"/>. Returns 0 on success.</summary>
    public const ulong ClockRtc = 33;

    /// <summary>Create a socket: a0 = kind (see <see cref="SockKind"/>). Returns a handle (>= 1), or 0 on failure.</summary>
    public const ulong NetSocket = 34;

    /// <summary>Bind a socket to a local port: a0 = handle, a1 = port. Returns 0 on success.</summary>
    public const ulong NetBind = 35;

    /// <summary>Send a datagram: a0 = handle, a1 = <see cref="NetDatagram"/> header + payload, a2 = payload length.</summary>
    public const ulong NetSend = 36;

    /// <summary>Receive a datagram (non-blocking): a0 = handle, a1 = header + room for payload, a2 = max bytes.</summary>
    public const ulong NetRecv = 37;

    /// <summary>Close a socket: a0 = handle. Returns 0 on success.</summary>
    public const ulong NetClose = 38;

    /// <summary>Interface info and counters: a0 = out ptr to a <see cref="NetInfo"/>. Returns 0 on success.</summary>
    public const ulong NetInfo = 39;

    /// <summary>Start a program as its own process: a0 = path (NUL-terminated app name or VFS path), a1 = arguments (NUL-terminated, 0 = none). Returns the pid.</summary>
    public const ulong ProcSpawn = 40;

    /// <summary>Block until process a0 = pid exits. Returns its exit code (INVAL if unknown).</summary>
    public const ulong ProcWait = 41;

    /// <summary>Copy the caller's argument string into a0 = buffer (max a1 bytes). Returns its full length.</summary>
    public const ulong ProcArgs = 42;

    /// <summary>FUTEX_WAIT with a time limit: block while the u32 at a0 holds a1, at most a2 nanoseconds (0 = no limit). Returns 0 when woken / changed, 1 on timeout.</summary>
    public const ulong FutexWaitTimeout = 43;

    /// <summary>Monotonic nanoseconds since boot. No arguments.</summary>
    public const ulong ClockNanos = 44;

    /// <summary>Next pointer event of a window the caller owns (a0 = window id); 0 = none, else packed: x bits 0-15, y 16-31, buttons 32-39, kind 56-63 (1 move, 2 down, 3 up, 4 leave).</summary>
    public const ulong WinEvent = 45;

    /// <summary>Metrics of a text style (a0 = 0 body, 1 strong, 2 heading): (glyph width &lt;&lt; 32) | line height.</summary>
    public const ulong TextMetrics = 46;

    /// <summary>Board info + built-in sensors (Raspberry Pi 4): a0 = <see cref="HwQuery"/> code, a1 = argument. NOSYS without board I/O.</summary>
    public const ulong HwBoard = 47;

    /// <summary>GPIO: a0 = <see cref="HwGpio"/> operation, a1 = pin, a2 = value.</summary>
    public const ulong HwGpio = 48;

    /// <summary>I2C transfer: a0 = ptr to a <see cref="HwTransfer"/>. Returns a <see cref="HwStatus"/> code.</summary>
    public const ulong HwI2c = 49;

    /// <summary>SPI full-duplex transfer: a0 = ptr to a <see cref="HwTransfer"/>. Returns a <see cref="HwStatus"/> code.</summary>
    public const ulong HwSpi = 50;

    /// <summary>Serial port: a0 = <see cref="HwUart"/> operation, a1 = ptr to a <see cref="HwTransfer"/>. Returns bytes written / read.</summary>
    public const ulong HwUart = 51;

    /// <summary>Built-in LEDs: a0 = 0 activity / 1 power, a1 = 1 on / 0 off.</summary>
    public const ulong HwLed = 52;

    /// <summary>Desktop settings: a0 = <see cref="SettingOp"/>, a1 = <see cref="SettingKey"/> (| index &lt;&lt; 16 for names), a2 = value or 64-byte buffer.</summary>
    public const ulong Setting = 53;

    /// <summary>Files and folders: a0 = <see cref="FsOp"/>, a1 = path, a2 = second path (rename) or a pointer to 4 ulongs (stat: size, is-folder, FAT date &lt;&lt; 16 | time, 0).</summary>
    public const ulong FsOp = 54;

    /// <summary>User accounts: a0 = <see cref="UserOp"/>, a1 = NUL-terminated request of '\n'-separated fields, a2 = output buffer (list).</summary>
    public const ulong UserOp = 55;

    /// <summary>3D rendering (G3): a0 = pointer to a <see cref="Gfx3dCmd"/> whose Op is a <see cref="Gfx3dOp"/>.</summary>
    public const ulong Gfx3d = 56;

    /// <summary>Random bytes from the kernel's ChaCha20 DRBG: a0 = output buffer, a1 = length (at most 4096). Returns the length written.</summary>
    public const ulong Random = 57;

    /// <summary>Run a shell command line: a0 = NUL-terminated line (at most 4096 bytes), a1 = output buffer, a2 = its size. Returns bytes written (low 32 bits) | failed &lt;&lt; 32.</summary>
    public const ulong ShellRun = 58;

    /// <summary>Next key press/release for the focused program: 0 = none, else code | pressed &lt;&lt; 16 | 1 &lt;&lt; 17 (code = set-1 make scancode, | 0x100 for E0 keys).</summary>
    public const ulong KeyEvent = 59;

    /// <summary>Whether key a0 (a KeyEvent code) is held down: 1 / 0.</summary>
    public const ulong KeyState = 60;

    /// <summary>Sleep until CLOCK_NANOS reaches a0 (absolute ns), ~1 ms precision.</summary>
    public const ulong SleepUntil = 61;

    /// <summary>Queue PCM for the caller's mixer stream: a0 = samples, a1 = bytes (0 = report queued ms), a2 = rate | channels &lt;&lt; 20 | bits &lt;&lt; 24 (0 = 48 kHz stereo 16-bit). Returns bytes taken.</summary>
    public const ulong AudioWrite = 62;

    /// <summary>A program's mixer volume: a0 = pid (0 = self), a1 = 0..100 or ulong.MaxValue to read.</summary>
    public const ulong AudioAppVolume = 63;

    /// <summary>TCP for programs: a0 = op (<see cref="TcpOp"/>) | handle &lt;&lt; 8; a1/a2 per op.</summary>
    public const ulong TcpOp = 64;

    /// <summary>Resolve a host name: a0 = NUL-terminated name. Returns the IPv4 address big-endian in the low 32 bits.</summary>
    public const ulong DnsResolve = 65;

    /// <summary>Game mode: a0 = 1 holds off the screensaver while this process runs, 0 releases it.</summary>
    public const ulong IdleInhibit = 66;

    /// <summary>The system clipboard (UTF-8 text): a0 = op (<see cref="ClipboardOp"/>); GET a1 = buffer, a2 = capacity -> full length; SET a1 = text, a2 = length -> 0; SEQ -> change counter.</summary>
    public const ulong Clipboard = 67;

    /// <summary>Append to a file (created when missing): a0 = NUL-terminated path, a1 = data, a2 = length (at most 1 MiB). Returns the bytes written, 0 = failed.</summary>
    public const ulong FsAppend = 68;

    /// <summary>Record from the microphone: a0 = op (<see cref="AudioReadOp"/>); READ a1 = buffer, a2 = length -> bytes of 48 kHz stereo s16. Needs the microphone permission.</summary>
    public const ulong AudioRead = 69;

    /// <summary>Read part of a file: a0 = NUL-terminated path, a1 = buffer, a2 = offset &lt;&lt; 24 | length (length &lt; 16 MiB, at most 4 MiB per call). Returns the bytes read (0 past the end).</summary>
    public const ulong FsReadAt = 70;
    /// <summary>TrueType / OpenType fonts: a0 = operation | face id &lt;&lt; 8 | pixel size &lt;&lt; 24.</summary>
    public const ulong FontOp = 71;
    /// <summary>GPU compute: a0 = operation (<see cref="ComputeOp"/>) | handle &lt;&lt; 8.</summary>
    public const ulong ComputeOp = 72;
    /// <summary>Post a notification: a0 = NUL-terminated title, a1 = NUL-terminated body (or 0), a2 = <see cref="NotifyFlags"/>. Returns its id.</summary>
    public const ulong Notify = 73;
    /// <summary>Window control: a0 = operation (<see cref="WinCtl"/>) | window id &lt;&lt; 8.</summary>
    public const ulong WinCtl = 74;
    /// <summary>User-mode handler for a hardware fault: a0 = kind (<see cref="FaultKind"/>), a1 = handler address (0 = none).</summary>
    public const ulong FaultHandler = 75;

    /// <summary>The program dies of an unhandled error (description, pc, sp): crash report, debugger stop, exit 134.</summary>
    public const ulong CrashReport = 76;

    /// <summary>Host name -> IPv6 address (DNS AAAA): a0 = NUL-terminated name, a1 = 16-byte buffer; 0 or INVAL.</summary>
    public const ulong DnsResolve6 = 77;

    /// <summary>One timed run of a profiler zone: a0 = NUL-terminated zone name (&lt;= 31 bytes), a1 = duration in nanoseconds. Returns 0.</summary>
    public const ulong ProfZone = 78;

    /// <summary>The device the program runs on: a0 = pointer to a <see cref="DeviceInfo"/> the kernel fills in. Returns 0.</summary>
    public const ulong DeviceInfo = 79;

    /// <summary>The number of online processors; no arguments, returns the count (&gt;= 1).</summary>
    public const ulong CpuCount = 80;

    /// <summary>List a folder with whole (VFAT long) names: a0 = UTF-8 path, a1 = buffer, a2 = its size. Records are
    /// u16 length (LE) | u8 flags (1 = folder) | UTF-8 name; returns the size of the whole listing, written only when it fits.</summary>
    public const ulong FsListLong = 81;

    /// <summary>The secret vault: a0 = op (<see cref="SecretOp"/>) | capacity &lt;&lt; 8, a1 = NUL-terminated name,
    /// a2 = the value (SET) or an output buffer (GET / LIST / MASKED). SET / DELETE need <c>system</c>, GET needs
    /// <c>ai.cloud</c>; refused = DENIED.</summary>
    public const ulong SecretOp = 82;

    /// <summary>The screen and input queues for a remote-desktop server: a0 = op (<see cref="ScreenOp"/>). <c>system</c> only.</summary>
    public const ulong ScreenOp = 83;

    /// <summary>Asynchronous I/O (io_uring-style): a0 = op (<see cref="AioOp"/>) | ring &lt;&lt; 8. Requests
    /// (<see cref="AioSqe"/>) each name a system call; results are <see cref="AioCqe"/>.</summary>
    public const ulong AioOp = 84;

    /// <summary>The longest path in bytes (UTF-8, without the NUL) a syscall takes (mirrors <c>bz_abi::PATH_MAX</c>).</summary>
    public const int PathMax = 1024;

    /// <summary>Write into a file that exists: a0 = path, a1 = data, a2 = offset &lt;&lt; 24 | length (at most 1 MiB); the file grows when needed.</summary>
    public const ulong FsWriteAt = 85;
    /// <summary>Terminals: a0 = operation (<see cref="TtyOp"/>) | terminal &lt;&lt; 8 (0 = the program's own).</summary>
    public const ulong TtyOp = 86;

    /// <summary>The calling thread's thread pointer (thread-local storage): a0 = its new value.</summary>
    public const ulong ThreadTls = 87;

    /// <summary>USB webcam capture (UVC): a0 = op (<see cref="CameraOp"/>) | index &lt;&lt; 8.</summary>
    public const ulong CameraOp = 88;

    /// <summary>Exclusive upper bound of the v1 table.</summary>
    public const ulong Count = 89;
}

/// <summary>Operations of <see cref="SyscallNumbers.CameraOp"/> (mirrors <c>bz_abi::camera_op</c>).</summary>
public static class CameraOp
{
    public const ulong Info = 0;
    public const ulong Start = 1;
    public const ulong Stop = 2;
    public const ulong Read = 3;
    public const ulong Name = 4;
    public const uint FmtRgb32 = 1;
    public const uint FmtJpeg = 2;
}

/// <summary>Operations of <see cref="SyscallNumbers.ScreenOp"/> (mirrors <c>bz_abi::screen_op</c>).</summary>
public static class ScreenOp
{
    public const ulong Info = 0;
    public const ulong Capture = 1;
    public const ulong Key = 2;
    public const ulong Pointer = 3;
    public const ulong Text = 4;
    public const ulong Viewers = 5;
}

/// <summary>Operations of <see cref="SyscallNumbers.SecretOp"/> (mirrors <c>bz_abi::secret_op</c>).</summary>
public static class SecretOp
{
    public const ulong Get = 0;
    public const ulong Set = 1;
    public const ulong Delete = 2;
    public const ulong List = 3;
    public const ulong Masked = 4;
    public const int MaxName = 64;
    public const int MaxValue = 4096;
}

/// <summary>Flags of <see cref="SyscallNumbers.Notify"/> (mirrors <c>bz_abi::notify_flags</c>).</summary>
public static class NotifyFlags
{
    /// <summary>Shown even during a full-screen program or "do not disturb".</summary>
    public const ulong Urgent = 1;
}

/// <summary>Operations of <see cref="SyscallNumbers.FontOp"/> (mirrors <c>bz_abi::font_op</c>).</summary>
public static class FontOp
{
    public const ulong Count = 0;
    public const ulong Info = 1;
    public const ulong Find = 2;
    public const ulong Metrics = 3;
    public const ulong Measure = 4;
    public const ulong Install = 5;
    public const ulong Remove = 6;
    public const ulong Generation = 7;
    /// <summary>Rasterize a line of text into an 8-bit coverage buffer (width, height in its first 8 bytes).</summary>
    public const ulong Render = 8;
}

/// <summary>Operations of <see cref="SyscallNumbers.WinCtl"/> (mirrors <c>bz_abi::win_ctl</c>).</summary>
public static class WinCtl
{
    public const ulong Fullscreen = 0;
    public const ulong Surface = 1;
    public const ulong SurfacePresent = 2;
    public const ulong VsyncWait = 3;
    public const ulong VsyncInfo = 4;
    public const ulong SurfaceSize = 5;
    public const ulong Resizable = 6;
    public const ulong PointerLock = 7;
    public const ulong CloseEvents = 8;
    /// <summary>Touch contacts as TOUCH_* events and recognised gestures as GESTURE.</summary>
    public const ulong Touch = 9;
    public const ulong TextInput = 10;
    /// <summary>The right and the middle button as ButtonDown / ButtonUp events.</summary>
    public const ulong Buttons = 11;
    /// <summary>More events: bits <see cref="WinEvents"/>.</summary>
    public const ulong Events = 12;
    /// <summary>The pointer's shape over the client area (<see cref="CursorShape"/>).</summary>
    public const ulong Cursor = 13;
    /// <summary>Another title (NUL-terminated UTF-8, at most 255 bytes).</summary>
    public const ulong Title = 14;
}

/// <summary>Shapes of the pointer (mirrors <c>bz_abi::cursor</c>).</summary>
public static class CursorShape
{
    public const ulong Arrow = 0;
    public const ulong Hand = 1;
    public const ulong Text = 2;
    public const ulong SizeWe = 3;
    public const ulong SizeNs = 4;
    public const ulong SizeNwse = 5;
    public const ulong SizeNesw = 6;
    public const ulong Move = 7;
    public const ulong Wait = 8;
    public const ulong Cross = 9;
    public const ulong No = 10;
    public const ulong None = 11;
    public const ulong Count = 12;
}

/// <summary>Events asked for with <see cref="WinCtl.Events"/> (mirrors <c>bz_abi::win_events</c>).</summary>
public static class WinEvents
{
    public const ulong Scroll = 1;
    public const ulong Focus = 2;
}

/// <summary>Kinds of packed pointer events from <c>WIN_EVENT</c> (mirrors <c>bz_abi::pointer_event</c>).</summary>
public static class PointerEvent
{
    public const ulong Move = 1;
    public const ulong Down = 2;
    public const ulong Up = 3;
    public const ulong Leave = 4;
    public const ulong Wheel = 5;
    public const ulong Resize = 6;
    public const ulong Relative = 7;
    public const ulong Close = 8;
    public const ulong TouchDown = 9;
    public const ulong TouchMove = 10;
    public const ulong TouchUp = 11;
    public const ulong TouchCancel = 12;
    public const ulong Gesture = 13;
    /// <summary>The right or the middle button went down (bits 32-39 say which).</summary>
    public const ulong ButtonDown = 14;
    public const ulong ButtonUp = 15;
    /// <summary>Two fingers on a touch pad: bits 32-43 / 44-55 = signed pixels.</summary>
    public const ulong Scroll = 16;
    /// <summary>The window got (x = 1) or lost the keyboard.</summary>
    public const ulong Active = 17;
    /// <summary>Where the held keys are: 1 Shift, 2 Alt, 4 Ctrl.</summary>
    public const int Modifiers = 40;
    public const int WheelModifiers = 32;
    public const ulong ButtonRight = 2;
    public const ulong ButtonMiddle = 4;
    /// <summary>Buttons bit of DOWN/MOVE/UP: the first contact of a touch screen.</summary>
    public const ulong FromTouch = 0x80;
}

/// <summary>Gesture kinds and phases of <see cref="PointerEvent.Gesture"/> (mirrors <c>bz_abi::gesture</c>).</summary>
public static class GestureKind
{
    public const ulong Tap = 1;
    public const ulong DoubleTap = 2;
    public const ulong LongPress = 3;
    public const ulong Swipe = 4;
    public const ulong Pinch = 5;
    public const ulong Rotate = 6;
    public const ulong Pan = 7;
    public const ulong EdgeSwipe = 8;
    public const ulong DirRight = 0;
    public const ulong DirLeft = 1;
    public const ulong DirDown = 2;
    public const ulong DirUp = 3;
    public const ulong Begin = 0;
    public const ulong Update = 1;
    public const ulong End = 2;
}

/// <summary>Kinds of <see cref="SyscallNumbers.FaultHandler"/> (mirrors <c>bz_abi::fault_kind</c>).</summary>
public static class FaultKind
{
    public const ulong NullReference = 0;
    public const ulong Divide = 1;
    public const ulong Count = 2;
}

/// <summary>Operations of <see cref="SyscallNumbers.ComputeOp"/> (mirrors <c>bz_abi::compute_op</c>).</summary>
public static class ComputeOp
{
    public const ulong Info = 0;
    public const ulong Alloc = 1;
    public const ulong Write = 2;
    public const ulong Read = 3;
    public const ulong Free = 4;
    public const ulong Gemv = 5;
}

/// <summary>Backend kinds of <see cref="ComputeOp.Info"/> (mirrors <c>bz_abi::compute_kind</c>).</summary>
public static class ComputeKind
{
    public const ulong Reference = 0;
    public const ulong V3d = 1;
    public const ulong Virgl = 2;
    public const ulong Intel = 3;
}

/// <summary>Operations of <see cref="SyscallNumbers.Clipboard"/> (mirrors <c>bz_abi::clipboard_op</c>).</summary>
public static class ClipboardOp
{
    public const ulong Get = 0;
    public const ulong Set = 1;
    public const ulong Seq = 2;
    /// <summary>Largest text SET takes, in bytes.</summary>
    public const ulong MaxBytes = 64 * 1024;
}

/// <summary>Operations of <see cref="SyscallNumbers.Gfx3d"/> (bz-abi <c>gfx3d_op</c>).</summary>
public static class Gfx3dOp
{
    public const uint Create = 0;
    public const uint Free = 1;
    public const uint Clear = 2;
    public const uint Mesh = 3;
    public const uint Texture = 4;
    public const uint Lights = 5;
    public const uint Draw = 6;
    public const uint Present = 7;
    public const uint ReadPixel = 8;
    public const uint Read = 9;
    public const uint Info = 10;
}

/// <summary>Draw flags of <see cref="Gfx3dOp.Draw"/> (bz-abi <c>gfx3d_flags</c>).</summary>
public static class Gfx3dFlags
{
    public const uint Unlit = 0;
    public const uint Lambert = 1;
    public const uint Phong = 2;
    public const uint ShadingMask = 3;
    public const uint DoubleSided = 4;
    public const uint Wireframe = 8;
    public const uint NoDepthTest = 16;
    public const uint NoDepthWrite = 32;
    public const uint Blend = 64;
    public const int ShininessShift = 8;
    public const int SpecularShift = 16;
}

/// <summary>Layout (float indices) of the <see cref="Gfx3dOp.Lights"/> block (bz-abi <c>gfx3d_light</c>).</summary>
public static class Gfx3dLight
{
    public const int Ambient = 0;
    public const int Eye = 3;
    public const int FogColor = 6;
    public const int FogStart = 9;
    public const int FogEnd = 10;
    public const int Count = 11;
    public const int Lights = 12;
    public const int Stride = 8;
    public const int MaxLights = 8;
}

/// <summary>Operations of <see cref="SyscallNumbers.UserOp"/>.</summary>
public static class UserOp
{
    public const ulong List = 0;
    public const ulong Verify = 1;
    public const ulong Add = 2;
    public const ulong Remove = 3;
    public const ulong Passwd = 4;
    public const ulong Reset = 5;
    public const ulong Avatar = 6;
}

/// <summary>Operations of <see cref="SyscallNumbers.FsOp"/>.</summary>
public static class FsOp
{
    public const ulong Mkdir = 0;
    public const ulong Remove = 1;
    public const ulong Rename = 2;
    public const ulong Stat = 3;
    /// <summary>Cut the file a1 to a2 bytes, or fill it up to that with zeros.</summary>
    public const ulong Truncate = 4;
}

/// <summary>Operations of <see cref="SyscallNumbers.Setting"/>.</summary>
public static class SettingOp
{
    public const ulong Get = 0;
    public const ulong Set = 1;
    public const ulong Count = 2;
    public const ulong Name = 3;
    public const ulong Description = 4;
}

/// <summary>Keys of <see cref="SyscallNumbers.Setting"/>.</summary>
/// <summary>Modes of <see cref="WinCtl.TextInput"/> (on-screen keyboard layouts).</summary>
public static class TextInputMode
{
    public const ulong None = 0;
    public const ulong Text = 1;
    public const ulong Number = 2;
    public const ulong Email = 3;
    public const ulong Password = 4;
    public const ulong Url = 5;
}

public static class SettingKey
{
    public const ulong Theme = 0;
    public const ulong Wallpaper = 1;
    public const ulong Screensaver = 2;
    public const ulong ScreensaverDelay = 3;
    public const ulong Animations = 4;
    public const ulong LargeCursor = 5;
    public const ulong Osk = 17;
    public const ulong ShellMode = 18;
    public const ulong ShellPack = 19;
    /// <summary>The device class in force (read only): desktop, tablet, phone, tv, watch, hmi.</summary>
    public const ulong DeviceClass = 20;
    /// <summary>Screen brightness, percent (5..100).</summary>
    public const ulong Brightness = 21;
    /// <summary>Seconds without input before a hand-held turns its screen off (0 = never).</summary>
    public const ulong ScreenTimeout = 22;
    /// <summary>TV overscan, percent of each side (0..10).</summary>
    public const ulong Overscan = 23;
    /// <summary>Watch face of the Bezel shell (an index; NAME = its name).</summary>
    public const ulong WatchFace = 24;
    /// <summary>Touch targets: 0 normal, 1 large (gloves, industrial panels).</summary>
    public const ulong TouchMode = 25;
    /// <summary>One-handed on-screen keyboard: 0 off, 1 left, 2 right (screens under 960 px wide).</summary>
    public const ulong OskHand = 26;
    /// <summary>Where sound goes (an index: 0 automatic, then what this machine has: speaker, headphone, line out, sound card, USB audio, HDMI, jack).</summary>
    public const ulong AudioOutput = 27;
    /// <summary>Where recordings come from (an index: 0 automatic, then the built-in microphone, the microphone jack, the line in).</summary>
    public const ulong AudioInput = 28;
}

/// <summary>Shell layouts reported in <see cref="DeviceInfo.Layout"/> (mirrors <c>bz_abi::shell_layout</c>).</summary>
public static class ShellLayout
{
    public const uint Desktop = 0;
    public const uint Tablet = 1;
    public const uint Saku = 2;
    public const uint Taman = 3;
    public const uint Kiosk = 4;
    public const uint Ubin = 5;
    public const uint Pda = 6;
    public const uint Hub = 7;
    public const uint Cards = 8;
    public const uint Tv = 9;
    public const uint Watch = 10;
}

/// <summary>Bits of <see cref="DeviceInfo.Flags"/> (mirrors <c>bz_abi::device_flags</c>).</summary>
public static class DeviceFlags
{
    public const uint Round = 1;
    public const uint Battery = 2;
    public const uint Charging = 4;
    public const uint BatterySimulated = 8;
    public const uint Portrait = 16;
    public const uint Handheld = 32;
    public const uint ScreenOff = 64;
    public const uint LargeTargets = 128;
}

/// <summary>Queries of <see cref="SyscallNumbers.HwBoard"/>.</summary>
public static class HwQuery
{
    public const ulong Board = 0;
    public const ulong Temperature = 1;
    public const ulong TemperatureMax = 2;
    public const ulong Clock = 3;
    public const ulong Voltage = 4;
    public const ulong Throttled = 5;
    public const ulong Revision = 6;
    public const ulong Serial = 7;
    public const ulong Memory = 8;
    public const ulong GpioCount = 9;
}

/// <summary>Operations of <see cref="SyscallNumbers.HwGpio"/>.</summary>
public static class HwGpio
{
    public const ulong Mode = 0;
    public const ulong Write = 1;
    public const ulong Read = 2;
    public const ulong Pull = 3;
    public const ulong GetMode = 4;
}

/// <summary>Operations of <see cref="SyscallNumbers.HwUart"/>.</summary>
public static class HwUart
{
    public const ulong Open = 0;
    public const ulong Write = 1;
    public const ulong Read = 2;
    public const ulong Close = 3;
}

/// <summary>Results of <see cref="SyscallNumbers.HwI2c"/> / <see cref="SyscallNumbers.HwSpi"/>.</summary>
public static class HwStatus
{
    public const ulong Ok = 0;
    public const ulong Nack = 1;
    public const ulong ClockStretch = 2;
    public const ulong Timeout = 3;
}

/// <summary>Socket kinds for <see cref="SyscallNumbers.NetSocket"/>. Only UDP is implemented;
/// <see cref="Stream"/> is reserved for the TCP work that System.Net.Http needs.</summary>
/// <summary>Operations of <see cref="SyscallNumbers.TcpOp"/>.</summary>
public static class TcpOp
{
    public const ulong Connect = 0, Send = 1, Recv = 2, State = 3, Close = 4, Listen = 5, Accept = 6, Connect6 = 7;
}

/// <summary>What <see cref="TcpOp.State"/> returns.</summary>
public static class TcpState
{
    public const ulong Connecting = 0, Open = 1, PeerClosed = 2, Closed = 3;
}

public static class SockKind
{
    /// <summary>Connectionless datagrams (UDP).</summary>
    public const ulong Dgram = 0;

    /// <summary>Reserved for TCP; not implemented yet.</summary>
    public const ulong Stream = 1;
}

/// <summary>Protection flags for <see cref="SyscallNumbers.Mmap"/> / <see cref="SyscallNumbers.Mprotect"/>.</summary>
public static class MmapProt
{
    /// <summary>No access (reserve only).</summary>
    public const ulong None = 0;
    /// <summary>Readable.</summary>
    public const ulong Read = 1;
    /// <summary>Writable.</summary>
    public const ulong Write = 2;
    /// <summary>Executable.</summary>
    public const ulong Exec = 4;

    /// <summary>With an access flag: a page gets its frame when it is first touched.</summary>
    public const ulong Lazy = 8;
}

/// <summary>Operations of <see cref="SyscallNumbers.TtyOp"/> (mirrors <c>bz_abi::tty_op</c>, which describes them).</summary>
public static class TtyOp
{
    public const ulong Size = 0;
    public const ulong Cursor = 1;
    public const ulong Mode = 2;
    public const ulong Read = 3;
    public const ulong Catch = 4;
    public const ulong Signal = 5;
    public const ulong Streams = 6;
    public const ulong Open = 16;
    public const ulong Close = 17;
    public const ulong Resize = 18;
    public const ulong Key = 19;
    public const ulong Pointer = 20;
    public const ulong Wheel = 21;
    public const ulong Paste = 22;
    public const ulong State = 23;
    public const ulong Text = 24;
    public const ulong Edit = 25;
    public const ulong Run = 26;
    /// <summary>Modes: whole lines, each key, each key with Ctrl+C among them.</summary>
    public const ulong Lines = 0, Keys = 1, AllKeys = 2;
    /// <summary>Read: there is nothing more, ever.</summary>
    public const ulong End = ulong.MaxValue - 16;
}

/// <summary>Operations of <see cref="SyscallNumbers.AioOp"/> and the flag of a request (mirrors <c>bz_abi::aio_op</c>).</summary>
public static class AioOp
{
    /// <summary>a1 = 64-byte aligned memory (<see cref="AioRing"/>, a2 requests, 2 x a2 results), a2 = a power of two. Returns the ring's id.</summary>
    public const ulong Setup = 0;
    /// <summary>Start the queued requests, wait for a1 results, at most a2 ns (0 = no limit). Returns how many can be read.</summary>
    public const ulong Enter = 1;
    /// <summary>Wait for the running requests, drop the queued ones, forget the ring.</summary>
    public const ulong Close = 2;
    public const ulong MaxEntries = 1024;
    /// <summary>Request flag: start after all requests before it, and let those after it wait.</summary>
    public const uint Drain = 1;
}

/// <summary>Operations of <see cref="SyscallNumbers.AudioRead"/>.</summary>
public static class AudioReadOp
{
    public const ulong Start = 0;
    public const ulong Read = 1;
    public const ulong Stop = 2;
    public const ulong Queued = 3;
    /// <summary>How loud it is now: four bytes 0-255, from the lowest output left, output right, input left, input right (the input only for the program that records). Needs no permission.</summary>
    public const ulong Levels = 4;
}

/// <summary>Error results returned in the high range of a syscall result.</summary>
public static class SyscallErrors
{
    /// <summary>Unknown syscall number.</summary>
    public const ulong NoSys = ulong.MaxValue;

    /// <summary>An argument was invalid.</summary>
    public const ulong Invalid = ulong.MaxValue - 1;

    /// <summary>The calling program lacks the permission this call needs (its package's manifest, `bz perm`).</summary>
    public const ulong Denied = ulong.MaxValue - 2;
}

/// <summary>The ABI major version this library implements.</summary>
public static class Abi
{
    public const ulong Version = 1;
}
