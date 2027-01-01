//! # bz-abi — Buitenzorg OS syscall ABI v1
//!
//! This crate is the **single source of truth** for the Rust ↔ C# boundary
//! (requirements.md §4). The C# mirror lives in
//! `runtime/Buitenzorg.Runtime/Sys/` and MUST stay byte-for-byte compatible:
//!
//! * every constant here ↔ `SyscallNumbers.cs`
//! * every `#[repr(C)]` struct here ↔ a `[StructLayout(LayoutKind.Sequential)]`
//!   struct with identical field order and sizes
//!
//! Rules (requirements.md §4):
//! 1. C ABI only (`extern "C"`).
//! 2. Only primitives, pointers and `#[repr(C)]` structs cross the boundary.
//! 3. Syscall numbers are stable once released — never renumber, only append.
//! 4. Large data travels via shared memory, not by-value marshalling.
#![no_std]
#![deny(missing_docs)]

/// ABI major version. Bumped only on a breaking change of this contract.
pub const ABI_VERSION: u64 = 1;

/// The longest path (UTF-8 bytes, without the NUL) a syscall takes. VFAT
/// names are up to 255 characters per component.
pub const PATH_MAX: usize = 1024;

/// Syscall numbers, stable v1 table. Append-only; never renumber.
pub mod sysno {
    /// Query the ABI version implemented by the kernel. Returns [`crate::ABI_VERSION`].
    pub const ABI_VERSION: u64 = 0;
    /// Write bytes to the kernel debug console (serial + screen).
    /// args: `a0 = ptr (u64)`, `a1 = len (u64)`. Returns bytes written.
    pub const DEBUG_WRITE: u64 = 1;
    /// Terminate the calling task. args: `a0 = exit code`.
    pub const EXIT: u64 = 2;
    /// Cooperatively yield the CPU to the scheduler.
    pub const YIELD: u64 = 3;
    /// Monotonic timer ticks since boot. Returns tick count.
    pub const TICKS: u64 = 4;
    /// Fill a [`crate::FramebufferInfo`] pointed to by `a0`. Returns 0 on success.
    pub const FB_INFO: u64 = 5;
    /// Create a window: `a0 = title ptr`, `a1 = title len`, `a2 = (w << 32) | h`.
    /// Returns the window id (0 on failure).
    pub const WIN_CREATE: u64 = 6;
    /// Execute a [`crate::DrawCmd`]: `a0 = window id`, `a1 = ptr to DrawCmd`.
    /// Returns 0 on success.
    pub const WIN_CMD: u64 = 7;
    /// Recompose the desktop so the window's canvas becomes visible.
    /// `a0 = window id`. Returns 0.
    pub const WIN_PRESENT: u64 = 8;
    /// Pop one keyboard character (Unicode scalar). Returns 0 when empty.
    pub const KEY_READ: u64 = 9;
    /// Fill an array of [`crate::ProcInfo`]: `a0 = buffer ptr`, `a1 = max count`.
    /// Returns the number of entries written.
    pub const PROC_LIST: u64 = 10;
    /// Terminate a task/process by id: `a0 = pid`. Returns 0 on success.
    pub const PROC_KILL: u64 = 11;
    /// Fill a [`crate::SysStat`] pointed to by `a0`. Returns 0 on success.
    pub const SYS_STAT: u64 = 12;
    /// Map anonymous user pages (v0.15 "Matang", managed-runtime PAL). Rounds
    /// `a0 = size` up to whole pages and maps them into the caller's address
    /// space with protection `a1` (see [`crate::mmap_prot`]). Returns the base
    /// virtual address, or a [`syserr`] value in the high range on failure.
    pub const MMAP: u64 = 13;
    /// Change protection on a mapped user range: `a0 = addr`, `a1 = size`,
    /// `a2 = prot` (see [`crate::mmap_prot`]). Returns 0 on success.
    pub const MPROTECT: u64 = 14;
    /// Unmap a user range: `a0 = addr`, `a1 = size`. Returns 0 on success.
    pub const MUNMAP: u64 = 15;
    /// Spawn a ring-3 thread in the current process (v0.15 "Matang" increment 2,
    /// managed-runtime PAL threading). `a0 = entry rip`, `a1 = arg (passed in
    /// rdi)`, `a2 = user stack top`. Returns a thread id (>= 1), or a [`syserr`]
    /// value on failure. Threads share the address space and are scheduled
    /// cooperatively (they yield via [`YIELD`]).
    pub const THREAD_CREATE: u64 = 16;
    /// Wait for a thread to finish: `a0 = thread id`. Returns 0 once it exited.
    pub const THREAD_JOIN: u64 = 17;
    /// Terminate the calling thread: `a0 = exit code`. Does not return.
    pub const THREAD_EXIT: u64 = 18;
    /// Futex wait (v0.15 "Matang" increment 3, thread sync PAL): if the u32 at
    /// `a0` still equals `a1`, block the calling thread until woken by
    /// [`FUTEX_WAKE`] on the same address. Returns 0.
    pub const FUTEX_WAIT: u64 = 19;
    /// Futex wake: make up to `a1` threads blocked on address `a0` runnable.
    /// Returns the number woken.
    pub const FUTEX_WAKE: u64 = 20;
    /// Return the calling thread's id (TLS/`pthread_self` foundation).
    pub const THREAD_SELF: u64 = 21;
    /// Monotonic high-resolution counter (CPU timestamp counter). Returns a
    /// non-decreasing cycle count (the PAL pairs it with a frequency).
    pub const CLOCK_MONO: u64 = 22;
    /// Fill an [`crate::AudioInfo`] pointed to by `a0` (v0.16 "Panen" audio
    /// subsystem). Returns 0 on success.
    pub const AUDIO_STAT: u64 = 23;
    /// Set the master output volume: `a0 = 0..=100` percent. Returns 0 on
    /// success. Also un-mutes when the volume is non-zero.
    pub const AUDIO_SET_VOLUME: u64 = 24;
    /// Play a generated sine tone on the speaker: `a0 = frequency (Hz)`,
    /// `a1 = duration (ms)`. Returns 0 on success. Non-blocking (DMA-backed).
    pub const AUDIO_TONE: u64 = 25;
    /// Play a buffer of 16-bit signed stereo PCM at 48 kHz: `a0 = samples ptr`
    /// (interleaved L/R `i16`), `a1 = length in bytes`. Copies into the kernel
    /// DMA buffer and starts playback. Returns 0 on success.
    pub const AUDIO_PLAY: u64 = 26;
    /// Fill an array of [`crate::PkgInfo`] from the package registry (v0.16
    /// "Panen" App Store): `a0 = buffer ptr`, `a1 = max count`. Returns the
    /// number of entries written.
    pub const PKG_LIST: u64 = 27;
    /// Install or remove a package by name: `a0 = name ptr`, `a1 = name len`,
    /// `a2 = action` (1 = install, 0 = remove). Returns 0 on success.
    pub const PKG_SET: u64 = 28;
    /// List a VFS directory (v0.16 "Panen" File Manager): `a0 = NUL-terminated
    /// path ptr` (an empty string lists the mounts), `a1 = buffer ptr` to an
    /// array of [`crate::FsEntry`], `a2 = max count`. Returns the number of
    /// entries written.
    pub const FS_LIST: u64 = 29;
    /// Read a file's bytes from the VFS (v0.16 "Panen" Image Viewer / file
    /// open): `a0 = NUL-terminated path ptr`, `a1 = out buffer ptr`,
    /// `a2 = max bytes`. Copies up to `a2` bytes of the file into the buffer
    /// and returns the number of bytes read (0 if the file is missing/empty).
    pub const FS_READ: u64 = 30;
    /// Whether the app is running in an interactive session (v0.16 "Panen"):
    /// returns 1 once the desktop/terminal is live (a shell-launched app can
    /// read the keyboard), 0 during the headless boot-demo runs. Interactive
    /// apps use it to decide whether to enter their live keyboard loop or exit
    /// immediately after their scripted demo. No arguments.
    pub const IS_INTERACTIVE: u64 = 31;
    /// Write a file's bytes to the VFS (pre-v1.0 `Buitenzorg.Bcl` `System.IO`):
    /// `a0 = NUL-terminated path ptr`, `a1 = source buffer ptr`,
    /// `a2 = byte count`. Creates or truncates the file. Returns the number of
    /// bytes written (0 if the mount is read-only or the write failed).
    pub const FS_WRITE: u64 = 32;
    /// Read the real-time clock (pre-v1.0 `System.Globalization` /
    /// `BzDateTime`): `a0 = out ptr` to a [`crate::RtcTime`]. Returns 0 on
    /// success. The value comes from the CMOS RTC, in local time as the
    /// firmware reports it.
    pub const CLOCK_RTC: u64 = 33;
    /// Create a network socket (pre-v1.0 `System.Net.Sockets`): `a0 = kind`
    /// (see [`sock_kind`]). Returns a socket handle (>= 1), or 0 on failure.
    pub const NET_SOCKET: u64 = 34;
    /// Bind a socket to a local port: `a0 = handle`, `a1 = port`. Returns 0 on
    /// success. Binding is required before [`NET_RECV`] delivers anything.
    pub const NET_BIND: u64 = 35;
    /// Send a datagram: `a0 = handle`, `a1 = buffer ptr` laid out as a
    /// [`crate::NetDatagram`] header immediately followed by the payload,
    /// `a2 = payload length`. Returns the number of payload bytes sent.
    pub const NET_SEND: u64 = 36;
    /// Receive a datagram: `a0 = handle`, `a1 = buffer ptr` (a
    /// [`crate::NetDatagram`] header followed by room for the payload),
    /// `a2 = maximum payload bytes`. Returns the payload length, or 0 when no
    /// datagram is queued (non-blocking).
    pub const NET_RECV: u64 = 37;
    /// Close a socket: `a0 = handle`. Returns 0 on success.
    pub const NET_CLOSE: u64 = 38;
    /// Interface information and counters: `a0 = out ptr` to a
    /// [`crate::NetInfo`]. Returns 0 on success.
    pub const NET_INFO: u64 = 39;
    /// Start a program as its own process: `a0 = path` (NUL-terminated; an
    /// app name like `"calc"` or a VFS path like `"/disk/X.ELF"`), `a1 =
    /// arguments` (NUL-terminated, may be empty; 0 = none). Returns the pid.
    pub const PROC_SPAWN: u64 = 40;
    /// Block until process `a0 = pid` exits. Returns its exit code, or
    /// `syserr::INVAL` if no such process ever ran (or it was forgotten).
    pub const PROC_WAIT: u64 = 41;
    /// Copy the calling process's argument string into `a0 = buffer` (at most
    /// `a1 = max` bytes, NUL-terminated if it fits). Returns its full length.
    /// With `a2 = 1` a program that was started with a list of words (from the
    /// shell) gets each word with a NUL behind it, so the last byte is a NUL;
    /// otherwise the string is the same. With `a2 = 2` it is the folder the
    /// program was started in (the shell's at that moment), an absolute path.
    pub const PROC_ARGS: u64 = 42;
    /// FUTEX_WAIT with a time limit (the managed runtime's `Monitor.Wait(ms)`,
    /// `Thread.Sleep`, timed condition variables): block while the 32-bit word
    /// at `a0` holds `a1`, for at most `a2` nanoseconds (0 = no limit).
    /// Returns 0 when woken or the word changed, 1 when the time ran out.
    pub const FUTEX_WAIT_TIMEOUT: u64 = 43;
    /// Monotonic nanoseconds since boot (CLOCK_MONO is raw counter ticks of
    /// an unspecified frequency). With `a0` = [`CLOCK_RATE`] the answer is the
    /// rate instead of the time, in ticks per second, of the counter a program
    /// can read by itself (`rdtsc`, `cntvct_el0`, `rdtime`): the time is always
    /// that counter * 10^9 / rate. 0: there is none to read.
    pub const CLOCK_NANOS: u64 = 44;
    /// `a0` of [`CLOCK_NANOS`]: the counter's rate, not the time.
    pub const CLOCK_RATE: u64 = 0x7A48;
    /// Next pointer event of a window the caller owns: `a0 = window id`.
    /// Returns 0 when none is queued, else a packed event (see
    /// [`crate::pointer_event`]). Events arrive while the pointer is over the
    /// window's client area, and a press is captured until its release.
    pub const WIN_EVENT: u64 = 45;
    /// Metrics of a text style (`a0` = 0 body, 1 strong, 2 heading):
    /// returns `(glyph width << 32) | line height`, in pixels (the font is
    /// monospaced).
    pub const TEXT_METRICS: u64 = 46;
    /// Board information and built-in sensors (Raspberry Pi 4): `a0` = a
    /// [`crate::hw_query`] code, `a1` = its argument (a clock or voltage id).
    /// Returns the value; `syserr::NOSYS` on a machine without board I/O,
    /// `syserr::INVAL` for an unknown query or when the firmware did not answer.
    pub const HW_BOARD: u64 = 47;
    /// GPIO: `a0` = a [`crate::hw_gpio`] operation, `a1` = pin, `a2` = value.
    /// Returns 0 (MODE / WRITE / PULL), the level (READ) or the mode (GET_MODE);
    /// `syserr::INVAL` for a pin applications may not use.
    pub const HW_GPIO: u64 = 48;
    /// I2C transfer: `a0` = ptr to a [`crate::HwTransfer`] (`bus`, `addr` =
    /// 7-bit address, `speed_hz` 0 = 100 kHz; write `tx`, then read `rx`).
    /// Returns a [`crate::hw_status`] code.
    pub const HW_I2C: u64 = 49;
    /// SPI full-duplex transfer: `a0` = ptr to a [`crate::HwTransfer`] (`bus`,
    /// `addr` = chip select, `speed_hz`, `mode` 0-3; `max(tx_len, rx_len)`
    /// bytes are clocked, zeros sent past `tx`). Returns a [`crate::hw_status`].
    pub const HW_SPI: u64 = 50;
    /// Serial port: `a0` = a [`crate::hw_uart`] operation, `a1` = ptr to a
    /// [`crate::HwTransfer`] (`bus` = port, `speed_hz` = baud for OPEN, `tx`
    /// for WRITE, `rx` for READ). Returns bytes written / read (READ does not
    /// block), 0 for OPEN / CLOSE.
    pub const HW_UART: u64 = 51;
    /// Built-in LEDs: `a0` = 0 activity (green) / 1 power (red), `a1` = 1 on,
    /// 0 off. Returns 0.
    pub const HW_LED: u64 = 52;
    /// Desktop settings: `a0` = a [`crate::setting_op`], `a1` = a
    /// [`crate::setting_key`] (for NAME / DESCRIPTION: `key | index << 16`),
    /// `a2` = the value (SET) or a 64-byte buffer (NAME / DESCRIPTION).
    /// Returns the value / count / text length, 0 after SET, `syserr::INVAL`.
    pub const SETTING: u64 = 53;
    /// File and folder operations: `a0` = a [`crate::fs_op`], `a1` = a path
    /// (NUL-terminated, absolute: `/disk/APPS/A.TXT`), `a2` = the second path
    /// (RENAME) or, for STAT, a pointer to 4 `u64`s: size, is-folder,
    /// FAT date << 16 | FAT time of the last change, 0. Returns 0 or
    /// `syserr::INVAL`.
    pub const FS_OP: u64 = 54;
    /// User accounts: `a0` = a [`crate::user_op`], `a1` = the request, a
    /// NUL-terminated string of fields separated by `\n` (at most 255 bytes),
    /// `a2` = the output buffer (LIST, 2048 bytes: one `name\tadmin\tavatar\n`
    /// line per account). Returns 0 (LIST: bytes written) or `syserr::INVAL`.
    pub const USER_OP: u64 = 55;
    /// 3D rendering (G3, `Buitenzorg.Graphics3D`): `a0` = a pointer to a
    /// [`crate::Gfx3dCmd`] whose `op` is a [`crate::gfx3d_op`]. Returns a new
    /// resource id (CREATE / MESH / TEXTURE), DRAW statistics
    /// (pixels << 32 | triangles), a pixel (READ_PIXEL), 0, or `syserr::INVAL`.
    pub const GFX3D: u64 = 56;
    /// Random bytes from the kernel's ChaCha20 DRBG (`rng.rs`): `a0` = the
    /// output buffer, `a1` = its length (at most 4096). Returns the length
    /// written or `syserr::INVAL`.
    pub const RANDOM: u64 = 57;
    /// Run one command line in the built-in shell (as typed at the Terminal,
    /// with the user's rights): `a0` = the NUL-terminated line (at most 4096
    /// bytes), `a1` = the output buffer, `a2` = its size. Returns the output
    /// bytes written (UTF-8 lines joined by '\n', cut to the buffer) in the low
    /// 32 bits, bit 32 set when the command failed; `syserr::INVAL` on a bad
    /// pointer. Used by Buitenzorg Studio's Run and terminal panels.
    pub const SHELL_RUN: u64 = 58;
    /// The next key press / release for the focused program (games): 0 =
    /// none, else `code | pressed << 16 | 1 << 17`, `code` = the PC set-1 make
    /// scancode (`| 0x100` for the 0xE0-prefixed keys: arrows 0x148/0x150/
    /// 0x14B/0x14D, ...). Reading events discards the program's pending
    /// characters (an app reads either characters or events).
    pub const KEY_EVENT: u64 = 59;
    /// Whether key `a0` (a [`KEY_EVENT`] code) is held down now: 1 / 0 (0 for
    /// a program that has not the focus).
    pub const KEY_STATE: u64 = 60;
    /// Sleep until CLOCK_NANOS reaches `a0` (absolute nanoseconds): blocks until
    /// shortly before, then yields until the deadline -- about 1 ms precision,
    /// for frame pacing. Returns 0 (at once when the deadline passed).
    pub const SLEEP_UNTIL: u64 = 61;
    /// Queue PCM for the caller's audio stream (the kernel mixer sums every
    /// program's stream): `a0` = samples, `a1` = their length in bytes (0 =
    /// only report), `a2` = format: sample rate | channels << 20 | bits << 24
    /// (0 = 48000 Hz, 2 channels, 16 bits; bits 8 = unsigned, 16 = signed
    /// little-endian). Returns the bytes taken (fewer than `a1` when the
    /// stream already holds about two seconds: write the rest later), or with
    /// `a1` = 0 the stream's queued milliseconds; `NOSYS` without a sound card.
    pub const AUDIO_WRITE: u64 = 62;
    /// A program's volume in the mixer: `a0` = pid (0 = the caller), `a1` =
    /// 0..=100 to set, `u64::MAX` to read. Returns the volume.
    pub const AUDIO_APP_VOLUME: u64 = 63;
    /// TCP for programs: `a0` = op ([`super::tcp_op`]) | handle << 8, `a1`/`a2`
    /// per op. CONNECT (a1 = IPv4 address big-endian, a2 = port) -> handle;
    /// SEND (a1 = data, a2 = length) -> bytes queued; RECV (a1 = buffer, a2 =
    /// capacity) -> bytes read (0 = nothing yet); STATE -> [`super::tcp_state`];
    /// CLOSE; LISTEN (a2 = port) -> listener handle; ACCEPT -> a connection's
    /// handle or 0. Handles belong to the calling process and close when it ends.
    pub const TCP_OP: u64 = 64;
    /// Resolve a host name: `a0` = NUL-terminated name. Returns the IPv4
    /// address big-endian in the low 32 bits (a.b.c.d = a << 24 | ...).
    pub const DNS_RESOLVE: u64 = 65;
    /// Keep the desktop awake (game mode / media playing): `a0` = 1 holds off
    /// the screensaver and idle sleep while the calling process runs, 0
    /// releases it. Released automatically when the process ends.
    pub const IDLE_INHIBIT: u64 = 66;
    /// The system clipboard (text, UTF-8): `a0` = op ([`clipboard_op`]).
    /// GET: `a1` = buffer, `a2` = capacity -> the clipboard's full length in
    /// bytes (copies at most `a2`). SET: `a1` = text, `a2` = length (at most
    /// 64 KiB) -> 0. SEQ: -> a counter that grows with every SET.
    pub const CLIPBOARD: u64 = 67;
    /// Append to a file: `a0` = NUL-terminated path, `a1` = data, `a2` =
    /// length (at most 1 MiB per call). The file is created when missing;
    /// existing data is not rewritten. Returns the bytes written (0 = failed).
    pub const FS_APPEND: u64 = 68;
    /// Record from the microphone: `a0` = op ([`audio_read_op`]). START ->
    /// 0 (`NOSYS` without a recording device, `INVAL` while another program
    /// records); READ: `a1` = buffer, `a2` = its length in bytes -> bytes of
    /// 48 kHz stereo 16-bit PCM copied; STOP -> 0; QUEUED -> milliseconds
    /// recorded and not read yet. Needs the `microphone` permission; LEVELS
    /// (how loud it is now) does not.
    pub const AUDIO_READ: u64 = 69;
    /// Read part of a file (large game / media data a program reads in pieces):
    /// `a0` = NUL-terminated path, `a1` = buffer, `a2` = `offset << 24 |
    /// length` (length < 16 MiB, at most 4 MiB is read per call). Returns the
    /// bytes read: fewer at the end of the file, 0 past it.
    pub const FS_READ_AT: u64 = 70;
    /// TrueType / OpenType fonts (see [`font_op`]): `a0` = operation | face
    /// id << 8 | pixel size << 24; `a1`, `a2` depend on the operation.
    pub const FONT_OP: u64 = 71;
    /// GPU compute (see [`compute_op`]): `a0` = operation | handle << 8;
    /// `a1`, `a2` depend on the operation.
    pub const COMPUTE_OP: u64 = 72;
    /// Post a notification (toast + action center): `a0` = NUL-terminated
    /// title, `a1` = NUL-terminated body (or 0), `a2` = [`notify_flags`]
    /// (0 = normal). Returns its id.
    pub const NOTIFY: u64 = 73;
    /// Window control (see [`win_ctl`]): `a0` = operation | window id << 8;
    /// `a1` depends on the operation.
    pub const WIN_CTL: u64 = 74;
    /// Register a user-mode handler for a hardware fault of the calling
    /// process (see [`fault_kind`]): `a0` = kind, `a1` = handler address (0 =
    /// none: the fault ends the program, as before). The kernel enters the
    /// handler as if the faulting instruction had called it (the return
    /// address is the faulting pc + 1), so a runtime can throw from there.
    pub const FAULT_HANDLER: u64 = 75;
    /// A runtime reports that this program dies of an error nobody handled
    /// (native C#: an uncaught exception): `a0` = NUL-terminated description
    /// (<= 255 bytes), `a1` = pc, `a2` = stack pointer of where it happened.
    /// The kernel writes a crash report, lets a debugger stop there, and ends
    /// the program with exit code 134. Returns only on a bad argument (INVAL).
    pub const CRASH_REPORT: u64 = 76;
    /// Resolve a host name to an IPv6 address (DNS AAAA; an IPv6 literal is
    /// taken as is): `a0` = NUL-terminated name, `a1` = 16-byte output buffer.
    /// Returns 0, or INVAL (bad pointer, no such name, no AAAA record).
    pub const DNS_RESOLVE6: u64 = 77;
    /// Record one timed run of a profiler zone of the calling program:
    /// `a0` = NUL-terminated zone name (<= 31 bytes), `a1` = its duration in
    /// nanoseconds. The kernel keeps calls / total / maximum per (program,
    /// zone); shell `prof zones [PID]` shows them. Returns 0.
    /// With `a2` != 0 it names code instead (a JIT's): the `a2` bytes from
    /// `a1` on are the function `a0` (<= 255 bytes), for `prof`, crash
    /// reports and `dbg`, until the program ends.
    pub const PROF_ZONE: u64 = 78;
    /// The device the program runs on (Sulur S4): `a0` = pointer to a
    /// [`DeviceInfo`] the kernel fills in -- class, shell layout, logical
    /// screen size, physical size, safe area, rotation, inputs, battery,
    /// brightness. `generation` changes whenever any of it does. Returns 0.
    pub const DEVICE_INFO: u64 = 79;
    /// The number of processors the kernel runs on (online CPUs). No
    /// arguments; returns the count (>= 1). What `Environment.ProcessorCount`
    /// and RustCLR's task pool read.
    pub const CPU_COUNT: u64 = 80;
    /// List a folder with whole (VFAT long) names: `a0` = NUL-terminated
    /// path (empty = the mounts), `a1` = buffer, `a2` = its size in bytes.
    /// The listing is packed records `u16 name length (LE) | u8 flags (bit 0
    /// = folder) | UTF-8 name`. Returns the size of the whole listing; the
    /// buffer is filled only when it is at least that big (call again with a
    /// bigger one). [`FS_LIST`] keeps its 23-byte names for old programs.
    pub const FS_LIST_LONG: u64 = 81;
    /// The secret vault (API keys of AI providers, ...): `a0` = op
    /// ([`secret_op`]) `| capacity << 8`, `a1` = NUL-terminated name, `a2` =
    /// the value (SET, NUL-terminated) or an output buffer of `capacity`
    /// bytes (GET / LIST / MASKED). GET -> the value's length (copied when it
    /// fits); SET / DELETE -> 0; LIST -> the length of the names, one per
    /// line; MASKED -> the value with all but its last 4 characters hidden.
    /// SET / DELETE need `system`, GET needs `ai.cloud` (packages only see
    /// names starting with `ai/`); refused = `DENIED`. Values are stored
    /// encrypted on `/disk` and never logged.
    pub const SECRET_OP: u64 = 82;
    /// The screen and the input queues for a remote-desktop server (VNC,
    /// RDP): `a0` = op ([`screen_op`]). CAPTURE copies the composed desktop
    /// (0x00RRGGBB, row-major, no pointer) into `a1` (room for `a2` pixels)
    /// and returns `width | height << 16 | frame << 32`; KEY / POINTER / TEXT
    /// feed the same queues as a local keyboard and mouse. `system` only.
    pub const SCREEN_OP: u64 = 83;
    /// Asynchronous I/O (io_uring-style): `a0` = op ([`aio_op`]) `| ring <<
    /// 8`. A program puts requests ([`crate::AioSqe`], each naming a system
    /// call and its arguments) into a ring in its own memory and reads the
    /// results ([`crate::AioCqe`]) from a second one. Permissions and pointer
    /// checks are those of the call made directly.
    pub const AIO_OP: u64 = 84;
    /// Write into a file that exists: `a0` = path, `a1` = data, `a2` =
    /// `offset << 24 | length` (at most 1 MiB). What is there is replaced, the
    /// file grows when the data goes past its end, and a gap before it reads
    /// as zeros. Returns the bytes written, 0 if the filesystem refused.
    pub const FS_WRITE_AT: u64 = 85;
    /// Terminals: `a0` = operation ([`crate::tty_op`]) | terminal << 8. A
    /// program asks about the one it was started in with terminal 0; the
    /// operations from [`crate::tty_op::OPEN`] on are for the app that shows a
    /// terminal and need `system`.
    pub const TTY_OP: u64 = 86;
    /// The calling thread's thread pointer: `a0` = its new value (0 or an
    /// address of the program). x86-64: the base of FS; ARM64: TPIDR_EL0,
    /// which a program may also write itself; RISC-V: nothing to do, `tp` is
    /// an ordinary register. Kept across task switches. Returns 0.
    pub const THREAD_TLS: u64 = 87;
    /// USB webcam capture (UVC): `a0` = op ([`crate::camera_op`]) `| index << 8`,
    /// `a1` = buffer pointer (or mode index for `START`), `a2` = buffer length.
    /// `START`, `READ`, and `STOP` require the `camera` permission.
    pub const CAMERA_OP: u64 = 88;
    /// Number of defined syscalls (exclusive upper bound of the v1 table).
    pub const COUNT: u64 = 89;
}

/// Operations of [`sysno::TTY_OP`] (the low 8 bits of `a0`). All of them
/// answer `INVAL` when there is no such terminal.
///
/// Output is `DEBUG_WRITE`: text with the escape sequences xterm and Windows
/// Terminal know (docs/terminal.md).
pub mod tty_op {
    /// Columns | rows << 16. `INVAL`: the output goes nowhere a user sees.
    pub const SIZE: u64 = 0;
    /// Where the cursor is: column | row << 16, from 0.
    pub const CURSOR: u64 = 1;
    /// How keys arrive (`a1`): [`LINES`], [`KEYS`] or [`ALL_KEYS`]. Lines
    /// again when the program that chose ends.
    pub const MODE: u64 = 2;
    /// Read what was typed: `a1` = buffer, `a2` = its length | milliseconds
    /// to wait << 32 (0xFFFF_FFFF = as long as it takes). Returns the bytes
    /// (UTF-8; a line ends in `\n`), 0 when nothing came in time, or [`END`].
    pub const READ: u64 = 3;
    /// The program looks after Ctrl+C itself (`a1` = 1): it asks with
    /// [`SIGNAL`] instead of being ended.
    pub const CATCH: u64 = 4;
    /// Wait `a1` milliseconds (0xFFFF_FFFF = as long as it takes) for a
    /// signal: 0 none, 1 Ctrl+C, 2 Ctrl+Break, 3 the window closes, 4 the
    /// terminal has another size.
    pub const SIGNAL: u64 = 5;
    /// Where the program's streams go: 1 the input is a terminal, 2 the
    /// output is one, 4 another command reads the output.
    pub const STREAMS: u64 = 6;
    /// Print to the error stream: `a1` = text, `a2` = its length. `INVAL`: it
    /// goes where the output goes (print it there); only `2> FILE` parts them.
    pub const ERROR: u64 = 7;

    /// Open a terminal with a shell in it: `a1` = width | height << 16 in
    /// pixels, `a2` = font size in pixels (0 = the user's). Returns its number.
    pub const OPEN: u64 = 16;
    /// Close it: what runs in it is asked to end, then ended.
    pub const CLOSE: u64 = 17;
    /// Another size: `a1`, `a2` as for [`OPEN`]; the text is laid out again.
    pub const RESIZE: u64 = 18;
    /// A key: `a1` = character (U+F700.. as KEY_READ has them), `a2` =
    /// 1 Shift | 2 Alt | 4 Ctrl.
    pub const KEY: u64 = 19;
    /// The pointer: `a1` = x | y << 16 (signed, in the terminal) | kind << 32
    /// (0 down, 1 up, 2 moved) | button << 40 (0 left, 1 middle, 2 right) |
    /// modifiers << 48. Returns [`asked`] bits.
    pub const POINTER: u64 = 20;
    /// The wheel: `a1` = x | y << 16 | notches << 32 (signed 16 bits, away
    /// from the user = up) | modifiers << 48.
    pub const WHEEL: u64 = 21;
    /// Paste: `a1` = text, `a2` = its length; 0, 0 = the clipboard.
    pub const PASTE: u64 = 22;
    /// `a1` = a [`crate::TtyState`] to fill.
    pub const STATE: u64 = 23;
    /// `a1` = buffer, `a2` = its length | which << 32 ([`text`]). Returns the
    /// whole length; the buffer is filled when it fits.
    pub const TEXT: u64 = 24;
    /// `a1` = one of [`edit`], `a2` = its number.
    pub const EDIT: u64 = 25;
    /// Run a command line (`a1`, `a2` = text, length) as if it was typed.
    pub const RUN: u64 = 26;
    /// Run a command without a screen, in a shell of its own (its folder,
    /// variables and `$?` are nobody else's): `a1` = the command, or a whole
    /// script (behind it, each after a NUL, its `$1`, `$2` ...), `a2` = the
    /// length, up to 1 MiB. Returns a number for
    /// [`OUTPUT`], [`INPUT`], [`STATE`] ([`flags::ENDED`], `status`) and
    /// [`CLOSE`], which also ends what still runs. Its programs see a pipe,
    /// not a terminal. At most 64 at a time; they end with their owner.
    pub const COMMAND: u64 = 27;
    /// What a [`COMMAND`] printed: `a1`, `a2` as for [`READ`]. 0 = nothing came
    /// in time, [`END`] = it has ended and there is nothing left.
    pub const OUTPUT: u64 = 28;
    /// For whatever a [`COMMAND`] runs to read: `a1`, `a2` = bytes, length;
    /// 0, 0 = that was all. Returns how many were taken (0: later again).
    pub const INPUT: u64 = 29;

    /// Modes of [`MODE`].
    pub const LINES: u64 = 0;
    /// Each key as it comes, not shown; Ctrl+C still interrupts.
    pub const KEYS: u64 = 1;
    /// Ctrl+C is a key too.
    pub const ALL_KEYS: u64 = 2;

    /// [`READ`]: there is nothing more to read, ever.
    pub const END: u64 = u64::MAX - 16;

    /// Texts of [`TEXT`].
    pub mod text {
        /// The title a program set, else what runs, else the folder.
        pub const TITLE: u64 = 0;
        /// The selected text.
        pub const SELECTION: u64 = 1;
        /// The folder its shell is in.
        pub const FOLDER: u64 = 2;
        /// The history and the screen.
        pub const ALL: u64 = 3;
        /// The link that was opened ([`super::asked::OPEN`]).
        pub const LINK: u64 = 4;
    }

    /// Edits of [`EDIT`].
    pub mod edit {
        /// The selection to the clipboard; returns its length in bytes.
        pub const COPY: u64 = 0;
        /// Select everything.
        pub const SELECT_ALL: u64 = 1;
        /// Drop the selection.
        pub const SELECT_NOTHING: u64 = 2;
        /// Scroll by `a2` rows (signed, up = positive).
        pub const SCROLL: u64 = 3;
        /// An empty screen without a history.
        pub const CLEAR: u64 = 4;
        /// `a2` = 1: this terminal has the keyboard.
        pub const FOCUS: u64 = 5;
    }

    /// What a click asked of the app that shows the terminal.
    pub mod asked {
        /// Text went to the clipboard.
        pub const COPIED: u64 = 1;
        /// The clipboard was pasted.
        pub const PASTED: u64 = 2;
        /// A link was clicked with Ctrl: open it ([`super::text::LINK`]).
        pub const OPEN: u64 = 4;
    }

    /// [`crate::TtyState::flags`].
    pub mod flags {
        /// A command runs.
        pub const BUSY: u32 = 1;
        /// Text is selected.
        pub const SELECTED: u32 = 2;
        /// A full-screen program has the terminal.
        pub const ALTERNATE: u32 = 4;
        /// A program asked for the mouse.
        pub const MOUSE: u32 = 8;
        /// The shell in it has ended (`exit`).
        pub const ENDED: u32 = 16;
        /// The bell rang since the last question.
        pub const BELL: u32 = 32;
    }
}

/// Operations of [`sysno::WIN_CTL`] (the low 8 bits of `a0`).
pub mod win_ctl {
    /// Exclusive full screen on (`a1` = 1) or off (0): the window's client
    /// area becomes the whole screen, without frame or taskbar, and the
    /// compositor shows only it. Returns the client size `w | h << 16`.
    pub const FULLSCREEN: u64 = 0;
    /// Map a shared-memory surface for the window: two buffers of client
    /// width x height 32-bit pixels, back to back, in the caller's address
    /// space. The compositor reads the shown buffer directly (no BLIT copy).
    /// Returns its user address (`w | h << 16` comes from [`SURFACE_SIZE`]).
    pub const SURFACE: u64 = 1;
    /// Show surface buffer `a1` (0 or 1) from now on. Returns 0.
    pub const SURFACE_PRESENT: u64 = 2;
    /// Block until the next vertical blank. Returns the vblank counter.
    pub const VSYNC_WAIT: u64 = 3;
    /// Refresh rate in millihertz | vblank counter << 32 (`a1` ignored).
    pub const VSYNC_INFO: u64 = 4;
    /// The surface's (= client area's) size `w | h << 16`.
    pub const SURFACE_SIZE: u64 = 5;
    /// The program redraws at any client size (`a1` = 1) or not (0): when
    /// the window is maximized or restored its pixels are resized and a
    /// [`crate::pointer_event::RESIZE`] event carries the new client size.
    /// Without it a window keeps the size it was created with. Returns the
    /// client size `w | h << 16`.
    pub const RESIZABLE: u64 = 6;
    /// Relative pointer mode on (`a1` = 1) or off (0): while the window is the
    /// focused one the cursor is hidden and held at its client centre, and
    /// motion arrives as [`crate::pointer_event::RELATIVE`] events (x, y =
    /// the movement); buttons still come as DOWN / UP. Needs a relative
    /// pointing device (PS/2, USB or virtio mouse; a tablet moves nothing).
    /// Returns 0.
    pub const POINTER_LOCK: u64 = 7;
    /// Close requests on (`a1` = 1) or off (0): the close button no longer
    /// destroys the window but queues [`crate::pointer_event::CLOSE`], and a
    /// shutdown / restart waits (a few seconds) for the program to save and
    /// exit. Returns 0.
    pub const CLOSE_EVENTS: u64 = 8;
    /// Touch events on (`a1` = 1) or off (0): contacts on a touch screen
    /// arrive as [`crate::pointer_event::TOUCH_DOWN`] / `TOUCH_MOVE` /
    /// `TOUCH_UP` / `TOUCH_CANCEL`, and recognised gestures as
    /// [`crate::pointer_event::GESTURE`]. The first contact still arrives as
    /// DOWN / MOVE / UP too (with [`crate::pointer_event::FROM_TOUCH`] in the
    /// buttons), so a program that ignores touch keeps working. Returns 0.
    pub const TOUCH: u64 = 9;
    /// The window wants text typed (`a1` = a [`crate::text_input`] mode,
    /// 0 = no longer): while it has the focus the on-screen keyboard shows
    /// (on devices whose policy wants one), with the layout of the mode.
    /// What it types arrives through KEY_READ like a hardware keyboard.
    /// Returns 1 when the keyboard is showing now, else 0.
    pub const TEXT_INPUT: u64 = 10;
    /// Events for the right and the middle button on (`a1` = 1) or off (0):
    /// [`crate::pointer_event::BUTTON_DOWN`] / `BUTTON_UP`. Without it a
    /// right click on the window does nothing. Returns 0.
    pub const BUTTONS: u64 = 11;
    /// More events: `a1` = bits of [`crate::win_events`], the others are
    /// off. Returns 0.
    pub const EVENTS: u64 = 12;
    /// The pointer's shape over the window's client area (`a1` = a
    /// [`crate::cursor`]) until it is set again. Returns 0.
    pub const CURSOR: u64 = 13;
    /// Another title for the window (`a1` = NUL-terminated UTF-8, at most
    /// 255 bytes): the document or page it shows. Returns 0.
    pub const TITLE: u64 = 14;
    /// How long ago, in nanoseconds, the event last taken with
    /// [`crate::sysno::WIN_EVENT`] came. Two presses make a double click by
    /// when they happened: a program that draws for a while between them
    /// reads the second one late.
    pub const EVENT_AGE: u64 = 15;
}

/// Shapes of the pointer ([`win_ctl::CURSOR`]).
pub mod cursor {
    /// The usual one.
    pub const ARROW: u64 = 0;
    /// Over a link or something that is pressed like one.
    pub const HAND: u64 = 1;
    /// Over text that can be selected or edited.
    pub const TEXT: u64 = 2;
    /// Moves an edge left and right (a column's border, a splitter).
    pub const SIZE_WE: u64 = 3;
    /// Moves an edge up and down.
    pub const SIZE_NS: u64 = 4;
    /// The top left or bottom right corner.
    pub const SIZE_NWSE: u64 = 5;
    /// The top right or bottom left corner.
    pub const SIZE_NESW: u64 = 6;
    /// Something can be moved in all directions.
    pub const MOVE: u64 = 7;
    /// The program is busy.
    pub const WAIT: u64 = 8;
    /// Picks a point or draws.
    pub const CROSS: u64 = 9;
    /// Cannot be dropped or pressed here.
    pub const NO: u64 = 10;
    /// No pointer at all (a film in full screen).
    pub const NONE: u64 = 11;
    /// Number of shapes.
    pub const COUNT: u64 = 12;
}

/// Events a window asks for with [`win_ctl::EVENTS`].
pub mod win_events {
    /// Two fingers on a touch pad, in pixels ([`crate::pointer_event::SCROLL`]).
    pub const SCROLL: u64 = 1;
    /// The keyboard comes and goes ([`crate::pointer_event::ACTIVE`]).
    pub const FOCUS: u64 = 2;
}

/// Modes of [`win_ctl::TEXT_INPUT`]: which on-screen keyboard layout.
pub mod text_input {
    /// No text input (hide the keyboard for this window).
    pub const NONE: u64 = 0;
    /// Letters, with the symbol layers.
    pub const TEXT: u64 = 1;
    /// The number pad.
    pub const NUMBER: u64 = 2;
    /// Letters with an `@` key.
    pub const EMAIL: u64 = 3;
    /// Letters; the keyboard shows no preview of the typed key.
    pub const PASSWORD: u64 = 4;
    /// Letters with a `/` key.
    pub const URL: u64 = 5;
}

/// Kinds of [`sysno::FAULT_HANDLER`].
pub mod fault_kind {
    /// A load or store at an address below 64 KiB (a null reference).
    pub const NULL_REFERENCE: u64 = 0;
    /// Integer division by zero (x86 #DE).
    pub const DIVIDE: u64 = 1;
    /// Number of kinds.
    pub const COUNT: u64 = 2;
}

/// Operations of [`sysno::COMPUTE_OP`] (the low 8 bits of `a0`). Buffers
/// belong to the calling process and are freed when it exits.
pub mod compute_op {
    /// The backend new buffers use -> kind ([`super::compute_kind`]) | row
    /// alignment << 16 | column alignment << 32; `a1` = buffer (or 0), `a2` =
    /// its length: receives the backend name, NUL-terminated.
    pub const INFO: u64 = 0;
    /// Allocate `a1` bytes -> handle.
    pub const ALLOC: u64 = 1;
    /// Copy into buffer `handle`: `a1` = source, `a2` = offset << 32 | length.
    pub const WRITE: u64 = 2;
    /// Copy out of buffer `handle`: `a1` = destination, `a2` = offset << 32 | length.
    pub const READ: u64 = 3;
    /// Free buffer `handle`.
    pub const FREE: u64 = 4;
    /// `y[r] = sum_c W[r][c] x[c]` (f32, W row-major): `a0` = op | W << 8,
    /// `a1` = x | y << 32, `a2` = rows | cols << 32 (multiples of the INFO
    /// alignments) -> GPU microseconds.
    pub const GEMV: u64 = 5;
}

/// Backend kinds reported by [`compute_op::INFO`].
pub mod compute_kind {
    /// The kernel's CPU reference: correct but slower than computing in the
    /// program itself -- use it only to test the path.
    pub const REFERENCE: u64 = 0;
    /// Broadcom V3D (Raspberry Pi 4) QPUs.
    pub const V3D: u64 = 1;
    /// virtio-gpu 3D (virgl) compute shaders.
    pub const VIRGL: u64 = 2;
    /// Intel Gen9 execution units.
    pub const INTEL: u64 = 3;
}

/// Operations of [`sysno::FONT_OP`] (the low 8 bits of `a0`). A face id is
/// 1.. for a registered face, or one of the `font_id` aliases.
pub mod font_op {
    /// Number of face slots (ids 1..=n; removed faces answer `INVAL` to INFO).
    pub const COUNT: u64 = 0;
    /// Describe face `id`: `a1` = buffer, `a2` = its length (>= 128) ->
    /// bytes written: `family TAB Regular|Bold TAB mono 0/1 TAB file`.
    pub const INFO: u64 = 1;
    /// Find a face: `a1` = NUL-terminated family, `a2` = 1 for bold -> id
    /// (the other weight when that one is missing) or `INVAL`.
    pub const FIND: u64 = 2;
    /// Metrics of `id` at `px` -> ascent | descent << 16 | line height << 32 (pixels).
    pub const METRICS: u64 = 3;
    /// Width of UTF-8 text (`a1` = pointer, `a2` = length) in `id` at `px`, kerned.
    pub const MEASURE: u64 = 4;
    /// Install a font: `a1` = NUL-terminated request `SOURCE` LF `FILE.TTF` LF `SHA256`
    /// (a downloaded file, its 8.3 name in /disk/FONTS, the expected SHA-256 in
    /// hex or empty) -> faces registered. The source is deleted. Needs `system`.
    pub const INSTALL: u64 = 5;
    /// Remove `/disk/FONTS/<a1>` (NUL-terminated 8.3 name) -> faces removed. Needs `system`.
    pub const REMOVE: u64 = 6;
    /// A number that changes whenever text looks different (fonts added or
    /// removed, another UI / monospace font): drop cached measurements.
    pub const GENERATION: u64 = 7;
    /// Rasterize one line of UTF-8 text: `a1` = NUL-terminated text (<= 1024
    /// bytes), `a2` = an 8-bit coverage buffer whose first 8 bytes hold its
    /// width and height (two little-endian u32); the `width * height` bytes
    /// after them receive the text's coverage (0..=255), the baseline at the
    /// face's ascent. Returns the text's width in pixels.
    pub const RENDER: u64 = 8;
}

/// Flags for [`sysno::NOTIFY`] (`a2`).
pub mod notify_flags {
    /// Shown even while the screen belongs to a full-screen program or
    /// "do not disturb" is on (normal notifications wait until it ends).
    pub const URGENT: u64 = 1;
}

/// Face-id aliases for [`font_op`] and [`draw_op::DRAW_TEXT_FONT`].
pub mod font_id {
    /// The UI font in the toolkit's body / strong / heading weight.
    pub const UI: u64 = 0xFFF0;
    /// The UI font, bold.
    pub const UI_BOLD: u64 = 0xFFF1;
    /// The UI font for headings (bold).
    pub const UI_HEADING: u64 = 0xFFF2;
    /// The monospace font.
    pub const MONO: u64 = 0xFFFE;
}

/// Operations of [`sysno::AIO_OP`] and the flags of a request.
pub mod aio_op {
    /// `a1` = 64-byte aligned memory for the ring: a [`crate::AioRing`], then
    /// `a2` requests ([`crate::AioSqe`]), then twice as many results
    /// ([`crate::AioCqe`]). `a2` = a power of two, 2..=[`MAX_ENTRIES`].
    /// Returns the ring's id (a program may have 8). The memory must stay
    /// mapped until CLOSE.
    pub const SETUP: u64 = 0;
    /// Start the queued requests and wait until `a1` results can be read, no
    /// request is left, or `a2` nanoseconds have passed (0 = no limit).
    /// Returns how many results can be read. `a1` = 0 only starts them.
    pub const ENTER: u64 = 1;
    /// Wait for the running requests, drop the queued ones and forget the
    /// ring.
    pub const CLOSE: u64 = 2;
    /// Most requests of a ring.
    pub const MAX_ENTRIES: u64 = 1024;
    /// Request flag: start only after all requests before this one have
    /// finished, and let those after it wait for it. File requests run in
    /// order without it.
    pub const DRAIN: u32 = 1;
}

/// Operations of [`sysno::AUDIO_READ`].
pub mod audio_read_op {
    /// Start recording (the caller becomes the owner of the microphone).
    pub const START: u64 = 0;
    /// Copy recorded PCM into `a1` (length `a2`).
    pub const READ: u64 = 1;
    /// Stop recording and let go of the microphone.
    pub const STOP: u64 = 2;
    /// Milliseconds recorded and not read yet.
    pub const QUEUED: u64 = 3;
    /// How loud it is now, for a level meter: four bytes 0-255, from the
    /// lowest: output left, output right, input left, input right. The output
    /// is the mix of all programs before the master volume, and any program
    /// may ask for it, without the `microphone` permission and also without a
    /// recording device. The input is what the caller has recorded, 0 unless
    /// it holds the microphone.
    pub const LEVELS: u64 = 4;
}

/// Operations of [`sysno::CAMERA_OP`] (low 8 bits of `a0`; camera index in bits 8..16).
pub mod camera_op {
    /// Query camera status: returns `count (bits 0..8) | active (bit 8) | format (bits 9..12: 1=RGB32, 2=JPEG) | width (bits 16..32) | height (bits 32..48) | seq_low16 (bits 48..64)`.
    pub const INFO: u64 = 0;
    /// Start streaming from camera `index` (mode in `a1`, `0xFFFF` = automatic). Caller becomes owner.
    pub const START: u64 = 1;
    /// Stop streaming and release camera ownership (turns off hardware LED).
    pub const STOP: u64 = 2;
    /// Read latest frame into `a1` (`a2` bytes max): 16-byte header (`"BZCM"`, format u32, width u16, height u16, seq u32) followed by RGB32 or JPEG payload. Returns bytes written (0 if no frame yet).
    pub const READ: u64 = 3;
    /// Copy UTF-8 metadata line (`name\tvid:pid\tformat_summary`) for camera `index` into `a1` (`a2` bytes max). Returns bytes written.
    pub const NAME: u64 = 4;
    /// Frame pixel format: packed 32-bit `0x00RRGGBB` rows (4 bytes/pixel).
    pub const FMT_RGB32: u32 = 1;
    /// Frame pixel format: standard JPEG (with Huffman tables intact).
    pub const FMT_JPEG: u32 = 2;
}

/// Operations of [`sysno::CLIPBOARD`].
pub mod clipboard_op {
    /// Copy the clipboard into a buffer; returns its full length.
    pub const GET: u64 = 0;
    /// Replace the clipboard with the caller's text.
    pub const SET: u64 = 1;
    /// The change counter (grows with every SET).
    pub const SEQ: u64 = 2;
    /// Largest text SET takes, in bytes.
    pub const MAX_BYTES: u64 = 64 * 1024;
}

/// Operations of the [`sysno::GFX3D`] syscall ([`Gfx3dCmd::op`]). Every
/// resource belongs to the process that made it and is freed when it exits.
pub mod gfx3d_op {
    /// A render context (color + depth buffer): `a` = width, `b` = height
    /// (1..=1024 each). Returns its id.
    pub const CREATE: u32 = 0;
    /// Free the context, mesh or texture `target`.
    pub const FREE: u32 = 1;
    /// Clear context `target`: `a` = 0xRRGGBB color, `b` = [`super::gfx3d_clear`] bits.
    pub const CLEAR: u32 = 2;
    /// A mesh (vertex + index buffer): `a` = vertex count, `ptr` = that many
    /// [`super::Vertex3D`], `b` = index count (a multiple of 3, triangles),
    /// `ptr2` = that many `u32` indices. Returns its id.
    pub const MESH: u32 = 3;
    /// A texture: `a` = width, `b` = height (1..=1024), `ptr` = w*h 0xAARRGGBB
    /// pixels, top row first. Returns its id.
    pub const TEXTURE: u32 = 4;
    /// Lighting, fog and eye position of context `target`: `ptr` = `f32`s laid
    /// out as in [`super::gfx3d_light`], `len` = their size in bytes.
    pub const LIGHTS: u32 = 5;
    /// Draw mesh `a` into context `target` with texture `b` (0 = none),
    /// `c` = [`super::gfx3d_flags`], `d` = material color 0xAARRGGBB (alpha =
    /// opacity with BLEND), `ptr` = 32 `f32`s: the model matrix then the
    /// view-projection matrix, each row-major (translation in elements 3, 7,
    /// 11), applied to column vectors; clip space is OpenGL's (z in -w..w,
    /// counter-clockwise front faces). Returns pixels << 32 | triangles drawn.
    pub const DRAW: u32 = 6;
    /// Copy context `target`'s color buffer into window `a` at client
    /// position (`b`, `c`) (as `i32`); WIN_PRESENT then shows it.
    pub const PRESENT: u32 = 7;
    /// The 0x00RRGGBB pixel at (`a`, `b`) of context `target`.
    pub const READ_PIXEL: u32 = 8;
    /// Copy context `target`'s color buffer (w*h `u32`, top row first) to
    /// `ptr` (`len` bytes, at least w*h*4).
    pub const READ: u32 = 9;
    /// Which backend context `target` draws with: 0 the software
    /// rasterizer, 1 the host GPU through virtio-gpu 3D (virgl).
    pub const INFO: u32 = 10;
    /// Clear context `target` with a procedural atmospheric sky dome:
    /// `b` = [`super::gfx3d_clear`] bits, `ptr` = 24 `f32`s (zenith rgb,
    /// horizon rgb, ground rgb, sun dir xyz, sun rgb, sun size, cam right xyz,
    /// cam up xyz, cam fwd xyz, tanHalfFov, aspect, flags).
    pub const CLEAR_SKY: u32 = 11;
    /// Set a world-space user clip plane on context `target`: `a` = 1 enable /
    /// 0 disable, `ptr` = 4 `f32`s `[nx, ny, nz, d]` keeping `dot(n, p) + d >= 0`.
    pub const CLIP_PLANE: u32 = 12;
    /// Directional shadow map control on context `target`:
    /// `a` = 0 disable, 1 begin shadow pass (`b` = map size 64..512, `c` = PCF
    /// radius 0..2, `d` = depth bias in 1e-4 units, `ptr` = 16 `f32`s light VP),
    /// 2 end shadow pass (keeps map bound for `RECEIVE_SHADOW` draws).
    pub const SHADOW_SETUP: u32 = 13;
    /// Copy context `target`'s color buffer into a texture resource: `a` =
    /// existing texture id to overwrite (0 = allocate new), `b` = horizontal
    /// ripple amplitude in 1/1000 of width (0 = flat), `c` = phase in 1/1000 rad.
    /// Returns the texture id.
    pub const COPY_TO_TEX: u32 = 14;
    /// Run native post-processing on context `target` (SSAO, Bloom, Tone
    /// Mapping, Exposure, Vignette, Saturation/Contrast, Chromatic Aberration,
    /// FXAA): `ptr` = 16 `f32`s parameter block.
    pub const POST_PROCESS: u32 = 15;
    /// Draw `len2` instances of mesh `a` with texture `b`, flags `c`, color `d`:
    /// `ptr` = 16 `f32`s view-projection matrix, `ptr2` = `len2` blocks of 16
    /// `f32` model matrices (optionally followed by per-instance tint when
    /// `len == 1`). Returns total pixels << 32 | triangles drawn.
    pub const DRAW_INSTANCED: u32 = 16;
}

/// [`gfx3d_op::CLEAR`] bits.
pub mod gfx3d_clear {
    /// Fill the color buffer.
    pub const COLOR: u32 = 1;
    /// Reset the depth buffer to the far plane.
    pub const DEPTH: u32 = 2;
}

/// [`gfx3d_op::DRAW`] flags.
pub mod gfx3d_flags {
    /// Shading model (mask): color as given, no lights (three.js Basic).
    pub const UNLIT: u32 = 0;
    /// Diffuse per-vertex lighting (Lambert, Gouraud-interpolated).
    pub const LAMBERT: u32 = 1;
    /// Diffuse + Blinn-Phong specular per vertex.
    pub const PHONG: u32 = 2;
    /// Metallic-roughness PBR (Cook-Torrance/Schlick + sky/ground IBL).
    /// Uses `SHININESS_SHIFT` as roughness (0..255) and `SPECULAR_SHIFT` as metallic (0..255).
    pub const PBR: u32 = 3;
    /// Mask of the shading model.
    pub const SHADING_MASK: u32 = 3;
    /// Draw back faces too (no culling).
    pub const DOUBLE_SIDED: u32 = 4;
    /// Draw the triangle edges only.
    pub const WIREFRAME: u32 = 8;
    /// Ignore the depth buffer.
    pub const NO_DEPTH_TEST: u32 = 16;
    /// Do not update the depth buffer.
    pub const NO_DEPTH_WRITE: u32 = 32;
    /// Blend over the color buffer with the material alpha.
    pub const BLEND: u32 = 64;
    /// Additive blending (`dst + src * alpha`, clamped) for glows, sparks and fire.
    pub const ADDITIVE: u32 = 128;
    /// Bits 8-15: specular exponent (PHONG; 0 = 32), roughness (PBR), or band count (TOON).
    pub const SHININESS_SHIFT: u32 = 8;
    /// Bits 16-23: specular strength 0-255 (PHONG; 0 = 128) or metallic 0-255 (PBR).
    pub const SPECULAR_SHIFT: u32 = 16;
    /// Quantized cel-shaded lighting (ThreeNet ShadingModel.Toon).
    pub const TOON: u32 = 1 << 24;
    /// Perspective-correct 2x2 bilinear texture sampling.
    pub const FILTER_LINEAR: u32 = 1 << 25;
    /// Invert front-face winding to clockwise (for mirrored planar reflections).
    pub const FRONT_CW: u32 = 1 << 26;
    /// Sample the context's shadow map (PCF soft shadows) when active.
    pub const RECEIVE_SHADOW: u32 = 1 << 27;
    /// Apply a small polygon depth bias toward the camera (for decals).
    pub const DEPTH_BIAS: u32 = 1 << 28;
}

/// Layout of the [`gfx3d_op::LIGHTS`] block (indices of `f32`s).
pub mod gfx3d_light {
    /// Ambient light r, g, b (0..1 = none..full).
    pub const AMBIENT: usize = 0;
    /// Eye (camera) position x, y, z, for specular highlights.
    pub const EYE: usize = 3;
    /// Fog color r, g, b (0..1).
    pub const FOG_COLOR: usize = 6;
    /// Distance where fog starts.
    pub const FOG_START: usize = 9;
    /// Distance where fog is complete (fog is off when not beyond FOG_START).
    pub const FOG_END: usize = 10;
    /// Number of lights that follow (at most [`MAX_LIGHTS`]).
    pub const COUNT: usize = 11;
    /// First light; each takes [`STRIDE`] floats: kind (`0` directional,
    /// `1` point, `2` spot followed by a `4` spot-cone continuation slot,
    /// `3` hemisphere sky/ground), x, y, z (directional: light travel dir;
    /// point/spot: position; hemisphere: sky r,g,b), r, g, b (color * intensity;
    /// hemisphere: ground r,g,b), range (point/spot fade distance; hemisphere: intensity).
    pub const LIGHTS: usize = 12;
    /// Floats per light.
    pub const STRIDE: usize = 8;
    /// Light slots a context can hold (supports up to 16 slots including spot continuations).
    pub const MAX_LIGHTS: usize = 16;
}

/// Layout of the [`gfx3d_op::POST_PROCESS`] parameter block (16 `f32`s).
pub mod gfx3d_post {
    /// Bitmask: 1=SSAO, 2=Bloom, 4=ToneMap, 8=Vignette, 16=FXAA, 32=ChromaticAberration, 64=ColorGrade.
    pub const FLAGS: usize = 0;
    /// Exposure multiplier applied before tone mapping (default 1.0).
    pub const EXPOSURE: usize = 1;
    /// Tone mapping curve: 0=None, 1=Reinhard, 2=ACES, 3=Filmic.
    pub const TONE_MAP: usize = 2;
    /// Luminance threshold (0..1) above which pixels contribute to bloom.
    pub const BLOOM_THRESHOLD: usize = 3;
    /// Bloom glow intensity multiplier (0..2).
    pub const BLOOM_INTENSITY: usize = 4;
    /// SSAO sample radius in pixels (2..10).
    pub const SSAO_RADIUS: usize = 5;
    /// SSAO darkening strength (0..2).
    pub const SSAO_INTENSITY: usize = 6;
    /// Radial corner vignette darkening (0..1).
    pub const VIGNETTE: usize = 7;
    /// Vignette falloff softness (0..1).
    pub const VIGNETTE_SOFTNESS: usize = 8;
    /// Colour saturation multiplier (0 = greyscale, 1 = normal, >1 = vivid).
    pub const SATURATION: usize = 9;
    /// Colour contrast multiplier (1 = normal).
    pub const CONTRAST: usize = 10;
    /// Chromatic aberration edge fringe strength (0..1).
    pub const CHROMATIC: usize = 11;
    /// Total `f32` count of the post-process parameter block.
    pub const LEN: usize = 16;

    /// Enable screen-space ambient occlusion (depth creases).
    pub const FL_SSAO: u32 = 1;
    /// Enable bright-pass soft bloom glow.
    pub const FL_BLOOM: u32 = 2;
    /// Enable exposure and tone mapping.
    pub const FL_TONE_MAP: u32 = 4;
    /// Enable radial corner vignette.
    pub const FL_VIGNETTE: u32 = 8;
    /// Enable luminance-guided FXAA edge smoothing.
    pub const FL_FXAA: u32 = 16;
    /// Enable radial R/B chromatic aberration.
    pub const FL_CHROMATIC: u32 = 32;
    /// Enable saturation and contrast grading.
    pub const FL_COLOR_GRADE: u32 = 64;
}

/// Operations of the [`sysno::USER_OP`] syscall (request fields in order).
pub mod user_op {
    /// All accounts into the buffer at `a2`.
    pub const LIST: u64 = 0;
    /// name, password -> 0 if they match.
    pub const VERIFY: u64 = 1;
    /// admin, admin password, name, password, "1" for an administrator.
    pub const ADD: u64 = 2;
    /// admin, admin password, name (the last administrator stays).
    pub const REMOVE: u64 = 3;
    /// name, current password, new password.
    pub const PASSWD: u64 = 4;
    /// admin, admin password, name, new password.
    pub const RESET: u64 = 5;
    /// who, their password, name, picture path (own account, or an admin).
    pub const AVATAR: u64 = 6;
}

/// Operations of the [`sysno::FS_OP`] syscall.
pub mod fs_op {
    /// Create a folder (its parent must exist).
    pub const MKDIR: u64 = 0;
    /// Delete a file or an empty folder.
    pub const REMOVE: u64 = 1;
    /// Rename and / or move `a1` to `a2` (another mount: files are copied).
    pub const RENAME: u64 = 2;
    /// Size, kind and date of `a1` into the 4 `u64`s at `a2`.
    pub const STAT: u64 = 3;
    /// Cut the file `a1` to `a2` bytes, or fill it up to that with zeros.
    pub const TRUNCATE: u64 = 4;
}

/// Operations of the [`sysno::SCREEN_OP`] syscall.
pub mod screen_op {
    /// `width | height << 16 | frame << 32` without copying.
    pub const INFO: u64 = 0;
    /// Copy the desktop: `a1` = `u32` buffer, `a2` = its length in pixels.
    pub const CAPTURE: u64 = 1;
    /// A key: `a1` = set-1 make code (`| 0x100` after E0), `a2` = 1 pressed / 0 released.
    pub const KEY: u64 = 2;
    /// The pointer: `a1` = `x | y << 16`, `a2` = buttons (bit 0 left, 1 right,
    /// 2 middle) `| wheel notches (i8) << 8`.
    pub const POINTER: u64 = 3;
    /// One typed character (`a1` = Unicode scalar).
    pub const TEXT: u64 = 4;
    /// The number of connected remote viewers (`a1`), shown in the tray.
    pub const VIEWERS: u64 = 5;
}

/// Operations of the [`sysno::SECRET_OP`] syscall.
pub mod secret_op {
    /// Copy a secret's value out.
    pub const GET: u64 = 0;
    /// Store a value (`system` only).
    pub const SET: u64 = 1;
    /// Remove a secret (`system` only).
    pub const DELETE: u64 = 2;
    /// The names of the secrets, one per line.
    pub const LIST: u64 = 3;
    /// The value with all but its last 4 characters replaced by `*`.
    pub const MASKED: u64 = 4;
    /// Longest name, in bytes.
    pub const MAX_NAME: usize = 64;
    /// Longest value, in bytes.
    pub const MAX_VALUE: usize = 4096;
}

/// Operations of the [`sysno::SETTING`] syscall.
pub mod setting_op {
    /// Current value (an index, seconds, or 0/1).
    pub const GET: u64 = 0;
    /// Change it (`a2` = the new value).
    pub const SET: u64 = 1;
    /// Number of choices of a list setting.
    pub const COUNT: u64 = 2;
    /// Name of choice `index` into a 64-byte buffer; returns its length.
    pub const NAME: u64 = 3;
    /// One-line description of choice `index` (wallpapers); returns its length.
    pub const DESCRIPTION: u64 = 4;
}

/// Keys of the [`sysno::SETTING`] syscall.
pub mod setting_key {
    /// Desktop theme (an index into the theme list).
    pub const THEME: u64 = 0;
    /// Official wallpaper (an index).
    pub const WALLPAPER: u64 = 1;
    /// Screensaver (an index; the last choice is "off").
    pub const SCREENSAVER: u64 = 2;
    /// Idle seconds before the screensaver starts (5-3600).
    pub const SCREENSAVER_DELAY: u64 = 3;
    /// Window animations on (1) / off (0).
    pub const ANIMATIONS: u64 = 4;
    /// Large mouse cursor (1) / normal (0).
    pub const LARGE_CURSOR: u64 = 5;
    /// Time zone (an index; NAME = "WIB", DESCRIPTION = places + UTC offset).
    pub const TIMEZONE: u64 = 6;
    /// Interface language (an index: 0 Bahasa Indonesia, 1 English).
    pub const LANGUAGE: u64 = 7;
    /// 24-hour clock (1) / 12-hour (0).
    pub const CLOCK_24H: u64 = 8;
    /// Local date and time as seconds since 1970-01-01 *local* midnight
    /// (GET reads it, SET sets the clock).
    pub const CLOCK: u64 = 9;
    /// Font of the desktop's text (an index: 0 = the bitmap font, then the
    /// installed families; NAME = the family).
    pub const UI_FONT: u64 = 10;
    /// Font of the terminal and text windows (0 = bitmap, then the installed
    /// monospace families).
    pub const MONO_FONT: u64 = 11;
    /// Screen resolution (an index; NAME = "1280x720"). Takes effect at the
    /// next start (QEMU / Bochs / VirtualBox std VGA; elsewhere the firmware's
    /// mode stays).
    pub const RESOLUTION: u64 = 12;
    /// Text size of the desktop and apps (an index: 100 %, 110 %, 125 %).
    pub const UI_SCALE: u64 = 13;
    /// Icon pack (an index: 0 = the built-in icons, then /disk/ICONS/*.BIN).
    pub const ICON_PACK: u64 = 14;
    /// Device profile (an index: 0 = automatic from the device's facts, then
    /// desktop, tablet, phone, tv, watch, hmi). A `bz.profile=` boot override
    /// still wins until the next start. Kept in `/disk/DEVICE.CFG`.
    pub const DEVICE_PROFILE: u64 = 15;
    /// Screen orientation preference (0 = automatic, 1 = landscape, 2 = portrait).
    pub const ORIENTATION: u64 = 16;
    /// On-screen keyboard (0 = automatic: on devices that are not a desktop
    /// or have a touch screen, 1 = always, 2 = never).
    pub const OSK: u64 = 17;
    /// Shell selection (0 = automatic: the best shell package for the device
    /// profile, 1 = manual: the one chosen with SHELL_PACK). Kept in
    /// `/disk/SHELL.CFG`; a `bz.shell=` boot override wins until the next start.
    pub const SHELL_MODE: u64 = 18;
    /// The active shell package (an index: the built-ins kebun, kebun-tablet,
    /// kebun-saku, taman, kios, then `/disk/SHELLS/*.SHL`; NAME = its name,
    /// DESCRIPTION = its title). SET also switches SHELL_MODE to manual.
    pub const SHELL_PACK: u64 = 19;
    /// The device class in force, read only (an index: desktop, tablet, phone,
    /// tv, watch, hmi -- NAME = the class): what DEVICE_PROFILE, a boot
    /// override or the automatic rules decided. SET is refused.
    pub const DEVICE_CLASS: u64 = 20;
    /// Screen brightness, percent (5..=100): the panel's backlight where the
    /// kernel drives one, else the compositor dims the picture.
    pub const BRIGHTNESS: u64 = 21;
    /// Seconds without input before a hand-held turns its screen off
    /// (0 = never). Wake locks (IDLE_INHIBIT) keep it on.
    pub const SCREEN_TIMEOUT: u64 = 22;
    /// TV overscan, percent of each screen side kept clear (0..=10).
    pub const OVERSCAN: u64 = 23;
    /// Watch face of the Bezel shell (an index; NAME = its name).
    pub const WATCH_FACE: u64 = 24;
    /// Touch targets (0 = normal, 1 = large: gloves, industrial panels).
    pub const TOUCH_MODE: u64 = 25;
    /// One-handed on-screen keyboard: 0 off, 1 against the left edge, 2 the
    /// right (screens under 960 px wide).
    pub const OSK_HAND: u64 = 26;
    /// Where sound goes (an index: 0 = automatic, then what this machine has:
    /// speaker, headphone, line out, sound card, USB audio, HDMI, jack). The
    /// list changes when a device is plugged in.
    pub const AUDIO_OUTPUT: u64 = 27;
    /// Where recordings come from (an index: 0 = automatic, then the built-in
    /// microphone, the microphone jack, the line in).
    pub const AUDIO_INPUT: u64 = 28;
}

/// Shell layouts (`DeviceInfo::layout`): what the window manager draws.
pub mod shell_layout {
    /// Kebun: desktop, taskbar, Start menu.
    pub const DESKTOP: u32 = 0;
    /// Kebun tablet mode.
    pub const TABLET: u32 = 1;
    /// Kebun Saku: status bar, home with a dock, drawer, navigation bar.
    pub const SAKU: u32 = 2;
    /// Taman: paged icon grid, glass dock, home indicator.
    pub const TAMAN: u32 = 3;
    /// Kios: one program full screen.
    pub const KIOSK: u32 = 4;
    /// Ubin: live tiles, an A-Z list.
    pub const UBIN: u32 = 5;
    /// Saku (PDA): Start menu, Today screen, soft keys.
    pub const PDA: u32 = 6;
    /// Kotak Masuk: one hub for every message, keyboard shortcuts.
    pub const HUB: u32 = 7;
    /// Kartu Layanan: service cards on the home screen.
    pub const CARDS: u32 = 8;
    /// Layar Lebar: rows of cards for a TV, driven by a remote.
    pub const TV: u32 = 9;
    /// Bezel: a watch face, a ring of apps, crown / bezel turns.
    pub const WATCH: u32 = 10;
}

/// Bits of `DeviceInfo::flags`.
pub mod device_flags {
    /// The screen is round (a watch face).
    pub const ROUND: u32 = 1;
    /// A battery reports its charge (`DeviceInfo::battery`).
    pub const BATTERY: u32 = 2;
    /// Charging (or on mains power).
    pub const CHARGING: u32 = 4;
    /// The battery is a simulation (an emulator setting), not a measurement.
    pub const BATTERY_SIMULATED: u32 = 8;
    /// The logical screen is taller than wide.
    pub const PORTRAIT: u32 = 16;
    /// A phone or tablet (held in the hand).
    pub const HANDHELD: u32 = 32;
    /// The screen is off (the device idles).
    pub const SCREEN_OFF: u32 = 64;
    /// Large touch targets are asked for (SETTING TOUCH_MODE).
    pub const LARGE_TARGETS: u32 = 128;
}

/// Queries of the [`sysno::HW_BOARD`] syscall.
pub mod hw_query {
    /// Which board: 1 = Raspberry Pi 4 (BCM2711).
    pub const BOARD: u64 = 0;
    /// SoC temperature, milli-degrees Celsius.
    pub const TEMPERATURE: u64 = 1;
    /// Temperature at which the firmware throttles, milli-degrees Celsius.
    pub const TEMPERATURE_MAX: u64 = 2;
    /// Measured clock rate in Hz; `a1` = firmware clock id (3 ARM, 4 core, ...).
    pub const CLOCK: u64 = 3;
    /// Voltage in microvolts; `a1` = 1 core, 2 SDRAM controller, 3 SDRAM PHY, 4 SDRAM I/O.
    pub const VOLTAGE: u64 = 4;
    /// Firmware throttle flags: bit 0 under-voltage now, 1 ARM frequency
    /// capped now, 2 throttled now, 3 soft temperature limit now; bits 16-19
    /// the same "has occurred since boot".
    pub const THROTTLED: u64 = 5;
    /// Board revision code.
    pub const REVISION: u64 = 6;
    /// Board serial number.
    pub const SERIAL: u64 = 7;
    /// Memory the firmware gave the ARM cores, bytes.
    pub const MEMORY: u64 = 8;
    /// Number of GPIO pins of the SoC.
    pub const GPIO_COUNT: u64 = 9;
}

/// Operations of the [`sysno::HW_GPIO`] syscall.
pub mod hw_gpio {
    /// Set a pin's function: value 0 input, 1 output, 2 + n alternate function n (0-5).
    pub const MODE: u64 = 0;
    /// Drive an output pin: value 0 low, 1 high.
    pub const WRITE: u64 = 1;
    /// Read a pin's level (0 / 1).
    pub const READ: u64 = 2;
    /// Pull resistor: value 0 none, 1 up, 2 down.
    pub const PULL: u64 = 3;
    /// A pin's current function, encoded as for MODE.
    pub const GET_MODE: u64 = 4;
}

/// Operations of the [`sysno::HW_UART`] syscall.
pub mod hw_uart {
    /// Configure the port's pins and baud rate (`speed_hz`).
    pub const OPEN: u64 = 0;
    /// Send `tx`; returns the bytes written.
    pub const WRITE: u64 = 1;
    /// Take up to `rx_len` received bytes without blocking; returns how many.
    pub const READ: u64 = 2;
    /// Stop using the port.
    pub const CLOSE: u64 = 3;
}

/// Results of [`sysno::HW_I2C`] / [`sysno::HW_SPI`] (small values, never
/// confused with the `syserr` range).
pub mod hw_status {
    /// The transfer completed.
    pub const OK: u64 = 0;
    /// No device acknowledged the address (I2C).
    pub const NACK: u64 = 1;
    /// The device held the clock too long (I2C).
    pub const CLOCK_STRETCH: u64 = 2;
    /// The transfer did not finish in time.
    pub const TIMEOUT: u64 = 3;
}

/// Socket kinds for the [`sysno::NET_SOCKET`] syscall.
///
/// Operations of [`sysno::TCP_OP`] (low 8 bits of `a0`).
pub mod tcp_op {
    /// Open a connection: a1 = IPv4 address big-endian, a2 = port.
    pub const CONNECT: u64 = 0;
    /// Queue data: a1 = bytes, a2 = length.
    pub const SEND: u64 = 1;
    /// Read what arrived: a1 = buffer, a2 = capacity.
    pub const RECV: u64 = 2;
    /// The connection state ([`super::tcp_state`]).
    pub const STATE: u64 = 3;
    /// Close the handle (a connection or a listener).
    pub const CLOSE: u64 = 4;
    /// Accept connections on port a2. a1 = 0: from anywhere; 1 or 2: from this
    /// machine only, what a server bound to 127.0.0.1 or to ::1 expects. A
    /// program may have both on one port (`localhost`): connections of either
    /// family then come to the listener it opened first.
    pub const LISTEN: u64 = 5;
    /// The next connection a listener took, or 0.
    pub const ACCEPT: u64 = 6;
    /// Open a connection over IPv6: a1 = pointer to the 16-byte address,
    /// a2 = port. Listeners take connections of both families.
    pub const CONNECT6: u64 = 7;
    /// Who is at the other end: writes 18 bytes to a1, an IPv6 address
    /// (IPv4 as ::ffff:a.b.c.d) and the port, big-endian. Returns 0.
    pub const PEER: u64 = 8;
    /// Wait for the network: returns a number that grows whenever something
    /// happens on a socket (data, room to send, a connection, its end), as soon
    /// as it is not a1 any more, after a2 nanoseconds at the latest. Ask for it
    /// (a1 = 0), look at your sockets, then wait with what you got. a1 =
    /// `u64::MAX` counts as such an event and wakes the other waiters.
    pub const WAIT: u64 = 9;
}

/// What [`tcp_op::STATE`] returns.
pub mod tcp_state {
    /// The handshake is still running.
    pub const CONNECTING: u64 = 0;
    /// Data flows both ways.
    pub const OPEN: u64 = 1;
    /// The peer closed its side and everything it sent has been read.
    pub const PEER_CLOSED: u64 = 2;
    /// Closed, refused or timed out.
    pub const CLOSED: u64 = 3;
}

/// The NET_SOCKET kinds. Only `DGRAM` (UDP); TCP has its own syscall,
/// [`sysno::TCP_OP`].
pub mod sock_kind {
    /// Connectionless datagrams (UDP).
    pub const DGRAM: u64 = 0;
    /// Reserved for TCP; not implemented yet.
    pub const STREAM: u64 = 1;
}

/// Protection flags for the [`sysno::MMAP`] / [`sysno::MPROTECT`] syscalls
/// (v0.15 "Matang"). Combine with bitwise OR; `NONE` reserves address space
/// without committing frames.
pub mod mmap_prot {
    /// No access (reserve only).
    pub const NONE: u64 = 0;
    /// Readable.
    pub const READ: u64 = 1;
    /// Writable.
    pub const WRITE: u64 = 2;
    /// Executable.
    pub const EXEC: u64 = 4;
    /// With an access flag: a page gets its frame when it is first touched, by
    /// the program or by a syscall it is handed to. A kernel that does not know
    /// the flag commits every page at once.
    pub const LAZY: u64 = 8;
}

/// Error values returned in the high range of a syscall result.
pub mod syserr {
    /// Unknown syscall number.
    pub const NOSYS: u64 = u64::MAX;
    /// An argument was invalid (bad pointer, bad length, ...).
    pub const INVAL: u64 = u64::MAX - 1;
    /// The calling program lacks the permission this call needs (a package's
    /// program: `permissions=` in its manifest, `bz perm` on the device).
    pub const DENIED: u64 = u64::MAX - 2;
}

/// Description of the boot framebuffer, shared zero-copy with user-space.
///
/// C# mirror: `Buitenzorg.Runtime.Sys.FramebufferInfo` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct FramebufferInfo {
    /// Physical address of the framebuffer start.
    pub address: u64,
    /// Total size of the framebuffer memory in bytes.
    pub size: u64,
    /// Visible width in pixels.
    pub width: u64,
    /// Visible height in pixels.
    pub height: u64,
    /// Bytes per row (may exceed `width * bytes_per_pixel` due to padding).
    pub stride: u64,
    /// Bytes per pixel.
    pub bytes_per_pixel: u64,
    /// Pixel format, one of the [`pixel_format`] constants.
    pub pixel_format: u64,
}

/// Drawing operation for the WIN_CMD syscall (v0.8 "Kembang" UI ABI).
///
/// C# mirror: `Buitenzorg.Runtime.Sys.DrawCmd` (Sequential, Pack = 8).
/// `op`: 0 = fill_rect (x,y,w,h,color), 1 = draw_text (x,y,color,text),
/// 2 = clear (color).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct DrawCmd {
    /// One of the [`draw_op`] constants.
    pub op: u64,
    /// X coordinate in window-client pixels.
    pub x: i32,
    /// Y coordinate in window-client pixels.
    pub y: i32,
    /// Width in pixels (fill_rect).
    pub w: i32,
    /// Height in pixels (fill_rect).
    pub h: i32,
    /// Color as 0x00RRGGBB.
    pub color: u32,
    /// Second parameter of draw ops 8-13 (radius / second color / text
    /// style, see [`draw_op`]); 0 for the others. Keeps 8-byte alignment.
    pub _pad: u32,
    /// UTF-8 text pointer (draw_text), else 0.
    pub text_ptr: u64,
    /// UTF-8 text length in bytes (draw_text), else 0.
    pub text_len: u64,
}

/// What a terminal is doing ([`tty_op::STATE`]).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct TtyState {
    /// Changes when it must be drawn again.
    pub generation: u64,
    /// The program in the foreground, 0 = none.
    pub pid: u64,
    /// Columns of the screen.
    pub cols: u32,
    /// Rows of the screen.
    pub rows: u32,
    /// Rows above the screen.
    pub history: u32,
    /// Rows the view is scrolled up.
    pub back: u32,
    /// Pixels a column is wide.
    pub cell_w: u32,
    /// Pixels a row is high.
    pub cell_h: u32,
    /// Font size in pixels.
    pub px: u32,
    /// [`tty_op::flags`].
    pub flags: u32,
    /// Exit status of the last command.
    pub status: u32,
    /// Zero.
    pub _pad: u32,
}

/// Flags in the `a2` (dims) argument of [`sysno::WIN_CREATE`].
pub mod win_flags {
    /// The requested width/height are the *client* area (the window grows by
    /// its title bar and borders); without it they are the outer size.
    pub const CLIENT_SIZE: u64 = 1 << 63;
}

/// Packed pointer events returned by [`sysno::WIN_EVENT`]:
/// bits 0-15 x, 16-31 y (client coordinates, signed 16-bit), 32-39 buttons
/// (bit 0 = left), 40-55 wheel notches (signed 16-bit, [`WHEEL`] only),
/// 56-63 kind.
pub mod pointer_event {
    /// The pointer moved over the client area.
    pub const MOVE: u64 = 1;
    /// A button went down over the client area (the window captures).
    pub const DOWN: u64 = 2;
    /// The captured button went up (anywhere).
    pub const UP: u64 = 3;
    /// The pointer left the client area.
    pub const LEAVE: u64 = 4;
    /// The wheel turned over the client area: bits 40-55 = notches,
    /// positive = away from the user (scroll up).
    pub const WHEEL: u64 = 5;
    /// The client area of a resizable window (`win_ctl::RESIZABLE`) changed
    /// size: x = new width, y = new height. Its pixels are cleared: redraw.
    pub const RESIZE: u64 = 6;
    /// Pointer movement of a window in relative mode (`win_ctl::POINTER_LOCK`):
    /// x / y = the motion since the last event (signed 16-bit), buttons as usual.
    pub const RELATIVE: u64 = 7;
    /// The user asked to close the window (its close button, or the system
    /// is shutting down / restarting) and the window opted in with
    /// [`win_ctl::CLOSE_EVENTS`]: save what needs saving, then destroy the
    /// window or exit. A program that does not answer within a few seconds of
    /// a shutdown is ended anyway.
    pub const CLOSE: u64 = 8;
    /// A finger touched the client area (window in [`crate::win_ctl::TOUCH`]
    /// mode): x, y = where; bits 32-39 = the contact id (0-9, stable until
    /// its TOUCH_UP); bits 40-47 = contacts now down.
    pub const TOUCH_DOWN: u64 = 9;
    /// A contact moved (consecutive moves of one contact are coalesced).
    pub const TOUCH_MOVE: u64 = 10;
    /// A contact was lifted.
    pub const TOUCH_UP: u64 = 11;
    /// Every contact of the window was taken away (the shell claimed the
    /// touch, e.g. an edge swipe): forget them all. x = y = 0.
    pub const TOUCH_CANCEL: u64 = 12;
    /// A recognised gesture: bits 32-35 = [`crate::gesture`] kind, bits 36-37
    /// = phase (0 begin, 1 update, 2 end; taps / swipes are a single end),
    /// bits 40-55 = signed parameter (see each kind), x, y = its centre.
    pub const GESTURE: u64 = 13;
    /// Another button than the left one went down over the client area
    /// (window with [`crate::win_ctl::BUTTONS`]): bits 32-39 = which one
    /// ([`BUTTON_RIGHT`] or [`BUTTON_MIDDLE`]). The window gets that button's
    /// BUTTON_UP wherever it is released.
    pub const BUTTON_DOWN: u64 = 14;
    /// That button went up (anywhere).
    pub const BUTTON_UP: u64 = 15;
    /// Buttons of BUTTON_DOWN / BUTTON_UP; also bits of the buttons byte of a
    /// MOVE while they are held (windows with `win_ctl::BUTTONS` only).
    pub const BUTTON_RIGHT: u64 = 2;
    /// The wheel's button.
    pub const BUTTON_MIDDLE: u64 = 4;
    /// Two fingers moved on a touch pad (window with
    /// [`crate::win_ctl::EVENTS`] bit [`crate::win_events::SCROLL`]; others get
    /// WHEEL notches): bits 32-43 = pixels across, bits 44-55 = pixels down,
    /// both signed; positive = the content moves right / down (scroll up).
    pub const SCROLL: u64 = 16;
    /// The window got the keyboard (x = 1) or lost it (x = 0) (window with
    /// [`crate::win_events::FOCUS`]).
    pub const ACTIVE: u64 = 17;
    /// Keys held during a MOVE / DOWN / UP / BUTTON_* (`<< MODIFIERS`) and a
    /// WHEEL (`<< WHEEL_MODIFIERS`): 1 Shift, 2 Alt, 4 Ctrl.
    pub const MODIFIERS: u64 = 40;
    /// Where a WHEEL has them (its notches are in bits 40-55).
    pub const WHEEL_MODIFIERS: u64 = 32;
    /// Bit in the buttons byte of DOWN / MOVE / UP: the event comes from the
    /// first contact of a touch screen, not a mouse.
    pub const FROM_TOUCH: u64 = 0x80;
}

/// Kinds of [`pointer_event::GESTURE`] (bits 32-35) and their parameter.
pub mod gesture {
    /// One short touch without movement. Parameter 0.
    pub const TAP: u64 = 1;
    /// Two taps close together in time and place. Parameter 0.
    pub const DOUBLE_TAP: u64 = 2;
    /// A touch held still for ~600 ms. Parameter = milliseconds held.
    pub const LONG_PRESS: u64 = 3;
    /// A quick one-finger stroke: parameter = [`direction`] | speed in
    /// px per 10 ms << 4.
    pub const SWIPE: u64 = 4;
    /// Two fingers moving apart / together: parameter = distance relative
    /// to the start in per mille (1000 = unchanged, 2000 = twice as far).
    pub const PINCH: u64 = 5;
    /// Two fingers turning: parameter = degrees since the start
    /// (positive = clockwise on screen).
    pub const ROTATE: u64 = 6;
    /// Two fingers moving together: parameter 0, x / y = the centre.
    pub const PAN: u64 = 7;
    /// A stroke that started at a screen edge: parameter = [`direction`]
    /// of the edge it came from. Normally claimed by the shell.
    pub const EDGE_SWIPE: u64 = 8;
    /// Directions for [`SWIPE`] and [`EDGE_SWIPE`].
    pub mod direction {
        /// Towards the right (from the left edge).
        pub const RIGHT: u64 = 0;
        /// Towards the left (from the right edge).
        pub const LEFT: u64 = 1;
        /// Downwards (from the top edge).
        pub const DOWN: u64 = 2;
        /// Upwards (from the bottom edge).
        pub const UP: u64 = 3;
    }
    /// Gesture phases (bits 36-37): the gesture started.
    pub const BEGIN: u64 = 0;
    /// The gesture goes on.
    pub const UPDATE: u64 = 1;
    /// The gesture ended (or happened at once).
    pub const END: u64 = 2;
}

/// Operations for [`DrawCmd::op`].
pub mod draw_op {
    /// Fill rectangle x,y,w,h with `color`.
    pub const FILL_RECT: u64 = 0;
    /// Draw UTF-8 text at x,y with `color`.
    pub const DRAW_TEXT: u64 = 1;
    /// Clear the whole client area with `color`.
    pub const CLEAR: u64 = 2;
    /// Draw a line from (x,y) to (x+w, y+h) with `color`.
    pub const LINE: u64 = 3;
    /// Draw an ellipse outline in the box x,y,w,h with `color`.
    pub const ELLIPSE: u64 = 4;
    /// Fill an ellipse in the box x,y,w,h with `color`.
    pub const FILL_ELLIPSE: u64 = 5;
    /// Outline rectangle x,y,w,h with `color` (1px).
    pub const RECT: u64 = 6;
    /// Blit a client ARGB pixel buffer (`text_ptr`, `w`×`h` `u32` pixels,
    /// `text_len` bytes) into the window canvas at (x,y). Enables full
    /// client-side software rendering (v0.16 "Panen" `Buitenzorg.Drawing`).
    pub const BLIT: u64 = 7;

    /// Fill a rounded rectangle x,y,w,h with `color`; radius = `_pad`.
    pub const FILL_ROUND_RECT: u64 = 8;
    /// Outline a rounded rectangle (1 px) with `color`; radius = `_pad`.
    pub const ROUND_RECT: u64 = 9;
    /// Fill x,y,w,h with a vertical gradient from `color` (top) to `_pad`.
    pub const GRADIENT_V: u64 = 10;
    /// A rounded rectangle filled with a vertical gradient: `color` top,
    /// `_pad` bottom, radius = `text_len` (`text_ptr` must be 0).
    pub const FILL_ROUND_GRADIENT_V: u64 = 11;
    /// Draw UTF-8 text in a style: `_pad` = 0 body, 1 strong (bold), 2
    /// heading (bold, 24 px).
    pub const DRAW_TEXT_STYLED: u64 = 12;
    /// Blend a translucent rounded rectangle: `color`, `_pad` bits 0-15 =
    /// radius, bits 16-23 = alpha (0-255) -- shadows, overlays, focus rings.
    pub const BLEND_ROUND_RECT: u64 = 13;
    /// Draw UTF-8 text in a font: `_pad` = face id (bits 0-15, or a
    /// [`font_id`] alias) | pixel size << 16 (bits 16-23). `y` is the top of
    /// the line (baseline at y + ascent); `w` > 0 clips the text at x + w;
    /// `h` > 0 puts every character in a cell `h` px wide (a monospace grid).
    pub const DRAW_TEXT_FONT: u64 = 14;
    /// Draw a terminal ([`crate::tty_op`]) of the caller's at (x, y): `_pad`
    /// = its number. It is as big as it was opened or resized.
    pub const DRAW_TERMINAL: u64 = 15;
}

/// The head of an asynchronous I/O ring ([`sysno::AIO_OP`]), in the program's
/// memory. All indices run freely (mod 2^32); a slot is `index & (size - 1)`.
/// The program writes `sq_tail` (after filling the requests) and `cq_head`
/// (after reading the results), the kernel the other two.
#[repr(C)]
#[derive(Debug, Clone, Copy, Default)]
pub struct AioRing {
    /// Requests the kernel has taken.
    pub sq_head: u32,
    /// Requests the program has queued.
    pub sq_tail: u32,
    /// Results the program has read.
    pub cq_head: u32,
    /// Results the kernel has written (a futex word: it wakes waiters).
    pub cq_tail: u32,
    /// Requests the ring holds (the results are twice as many).
    pub entries: u32,
    /// Zero.
    pub reserved: [u32; 11],
}

/// One request: the system call `op` ([`sysno`]) with its arguments. Allowed
/// are 0 (nothing), the `FS_*` calls, `SLEEP_UNTIL`, `PROC_WAIT`, `TCP_OP`,
/// `DNS_RESOLVE*` and `COMPUTE_OP`; others give `INVAL`. Memory the arguments
/// point to must stay untouched until the result is there.
#[repr(C)]
#[derive(Debug, Clone, Copy, Default)]
pub struct AioSqe {
    /// Number of the system call.
    pub op: u32,
    /// [`aio_op::DRAIN`].
    pub flags: u32,
    /// Handed back with the result.
    pub user_data: u64,
    /// First argument.
    pub a0: u64,
    /// Second argument.
    pub a1: u64,
    /// Third argument.
    pub a2: u64,
    /// Zero.
    pub reserved: [u64; 3],
}

/// One result: what the system call returned.
#[repr(C)]
#[derive(Debug, Clone, Copy, Default)]
pub struct AioCqe {
    /// The request's `user_data`.
    pub user_data: u64,
    /// The call's return value.
    pub result: u64,
}

/// Process/task descriptor for the PROC_LIST syscall (v0.9 "Serbuk").
///
/// C# mirror: `Buitenzorg.Runtime.Sys.ProcInfo` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy)]
pub struct ProcInfo {
    /// Task/process id.
    pub pid: u64,
    /// State: one of [`proc_state`].
    pub state: u64,
    /// Accumulated CPU time in timer ticks.
    pub cpu_ticks: u64,
    /// Kind: 0 = kernel task, 1 = user app.
    pub kind: u64,
    /// Null-padded ASCII name.
    pub name: [u8; 32],
}

/// States for [`ProcInfo::state`].
pub mod proc_state {
    /// Ready to run.
    pub const RUNNABLE: u64 = 0;
    /// Currently running.
    pub const RUNNING: u64 = 1;
    /// Finished / exited.
    pub const FINISHED: u64 = 2;
}

/// System resource statistics for the SYS_STAT syscall (v0.9 "Serbuk").
///
/// C# mirror: `Buitenzorg.Runtime.Sys.SysStat` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct SysStat {
    /// Uptime in timer ticks.
    pub uptime_ticks: u64,
    /// Timer frequency (Hz), for converting ticks to seconds.
    pub tick_hz: u64,
    /// Kernel heap bytes in use.
    pub heap_used: u64,
    /// Kernel heap bytes total.
    pub heap_total: u64,
    /// Number of tasks/processes.
    pub task_count: u64,
    /// Total usable physical memory (MiB).
    pub mem_total_mib: u64,
}

/// Audio device status for the AUDIO_STAT syscall (v0.16 "Panen").
///
/// C# mirror: `Buitenzorg.Runtime.Sys.AudioInfo` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct AudioInfo {
    /// 1 if a sound card was detected and initialized, else 0.
    pub present: u64,
    /// Output sample rate in Hz (48000 for AC'97 without VRA).
    pub sample_rate: u64,
    /// Number of output channels (2 = stereo).
    pub channels: u64,
    /// Bits per sample (16).
    pub bits: u64,
    /// Current master volume, 0..=100 percent.
    pub volume: u64,
    /// 1 if output is muted, else 0.
    pub muted: u64,
}

/// A package registry entry for the PKG_LIST syscall (v0.16 "Panen" App Store).
///
/// C# mirror: `Buitenzorg.Runtime.Sys.PkgInfo` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct PkgInfo {
    /// Null-padded ASCII package name.
    pub name: [u8; 24],
    /// Null-padded ASCII category label.
    pub category: [u8; 16],
    /// 1 if the package is currently installed, else 0.
    pub installed: u64,
}

/// A directory entry for the FS_LIST syscall (v0.16 "Panen" File Manager).
///
/// C# mirror: `Buitenzorg.Runtime.Sys.FsEntry` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct FsEntry {
    /// Null-padded ASCII name.
    pub name: [u8; 24],
    /// 1 if this entry is a directory/mount, else 0 (a file).
    pub is_dir: u64,
}

/// Wall-clock time from the CMOS RTC, for the CLOCK_RTC syscall (pre-v1.0
/// `Buitenzorg.Bcl` `System.Globalization`).
///
/// C# mirror: `Buitenzorg.Runtime.Sys.RtcTime` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct RtcTime {
    /// Full year (e.g. 2026).
    pub year: u64,
    /// Month, 1..=12.
    pub month: u64,
    /// Day of month, 1..=31.
    pub day: u64,
    /// Hour, 0..=23.
    pub hour: u64,
    /// Minute, 0..=59.
    pub minute: u64,
    /// Second, 0..=59.
    pub second: u64,
}

/// Datagram header for the NET_SEND / NET_RECV syscalls (pre-v1.0
/// `System.Net.Sockets`). The payload follows immediately after this header in
/// the same buffer.
///
/// C# mirror: `Buitenzorg.Runtime.Sys.NetDatagram` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct NetDatagram {
    /// Peer IPv4 address, one octet per byte in network order (a.b.c.d).
    pub addr: [u8; 4],
    /// Peer port (host order).
    pub port: u32,
    /// Payload length in bytes.
    pub length: u64,
}

/// One bus transfer for [`sysno::HW_I2C`], [`sysno::HW_SPI`] and
/// [`sysno::HW_UART`]: which bus/device, and a write and a read buffer.
///
/// C# mirror: `Buitenzorg.Runtime.Sys.HwTransfer` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct HwTransfer {
    /// I2C / SPI bus number, or serial port number.
    pub bus: u32,
    /// I2C 7-bit address, or SPI chip select.
    pub addr: u32,
    /// Bus clock in Hz (0 = the bus default), or the baud rate for UART OPEN.
    pub speed_hz: u32,
    /// SPI mode 0-3 (CPOL << 1 | CPHA); unused otherwise.
    pub mode: u32,
    /// Bytes to write (user pointer).
    pub tx_ptr: u64,
    /// Number of bytes at `tx_ptr`.
    pub tx_len: u64,
    /// Buffer for the bytes read (user pointer).
    pub rx_ptr: u64,
    /// Size of the buffer at `rx_ptr`.
    pub rx_len: u64,
}

/// What [`sysno::DEVICE_INFO`] reports (80 bytes).
///
/// C# mirror: `Buitenzorg.Runtime.Sys.DeviceInfo` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct DeviceInfo {
    /// Changes whenever anything below changes.
    pub generation: u64,
    /// Device class index: desktop, tablet, phone, tv, watch, hmi.
    pub class: u32,
    /// A [`shell_layout`] value.
    pub layout: u32,
    /// Logical screen width in pixels (after rotation).
    pub width: u32,
    /// Logical screen height in pixels.
    pub height: u32,
    /// Physical width in millimetres (0 = unknown).
    pub width_mm: u32,
    /// Physical height in millimetres (0 = unknown).
    pub height_mm: u32,
    /// Safe area: inset from the top in pixels (notch, round face, TV overscan).
    pub safe_top: u32,
    /// Safe area: inset from the right.
    pub safe_right: u32,
    /// Safe area: inset from the bottom.
    pub safe_bottom: u32,
    /// Safe area: inset from the left.
    pub safe_left: u32,
    /// Clockwise rotation from the panel, degrees (0, 90, 180, 270).
    pub rotation: u32,
    /// Inputs seen: keyboard 1, pointer 2, touch 4, remote 8, gamepad 16, pen 32.
    pub inputs: u32,
    /// [`device_flags`] bits.
    pub flags: u32,
    /// Battery charge in percent, -1 = no battery.
    pub battery: i32,
    /// Screen brightness in percent.
    pub brightness: u32,
    /// Pixels per inch (0 = unknown).
    pub dpi: u32,
    /// Screen diagonal in tenths of an inch (measured or guessed).
    pub diag_tenths: u32,
    /// Zero.
    pub _reserved: u32,
}

/// One [`sysno::GFX3D`] request.
///
/// C# mirror: `Buitenzorg.Runtime.Sys.Gfx3dCmd` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct Gfx3dCmd {
    /// A [`gfx3d_op`].
    pub op: u32,
    /// The context / resource the operation acts on.
    pub target: u32,
    /// First operation parameter (see [`gfx3d_op`]).
    pub a: u32,
    /// Second operation parameter.
    pub b: u32,
    /// Third operation parameter.
    pub c: u32,
    /// Fourth operation parameter.
    pub d: u32,
    /// First data block (user pointer).
    pub ptr: u64,
    /// Size of the first data block in bytes.
    pub len: u64,
    /// Second data block (user pointer).
    pub ptr2: u64,
    /// Size of the second data block in bytes.
    pub len2: u64,
}

/// One vertex of a [`gfx3d_op::MESH`] (an array element, 40 bytes).
///
/// C# mirror: `Buitenzorg.Runtime.Sys.Vertex3D` (Sequential).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Default)]
pub struct Vertex3D {
    /// Position x.
    pub x: f32,
    /// Position y.
    pub y: f32,
    /// Position z.
    pub z: f32,
    /// Normal x (the normal need not be unit length).
    pub nx: f32,
    /// Normal y.
    pub ny: f32,
    /// Normal z.
    pub nz: f32,
    /// Texture coordinate u (0..1 across the texture; repeats outside).
    pub u: f32,
    /// Texture coordinate v (0 = top row).
    pub v: f32,
    /// Vertex color 0xAARRGGBB, multiplied with the material color.
    pub color: u32,
    /// Zero.
    pub _reserved: u32,
}

/// Interface information and counters for the NET_INFO syscall.
///
/// C# mirror: `Buitenzorg.Runtime.Sys.NetInfo` (Sequential, Pack = 8).
#[repr(C)]
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct NetInfo {
    /// Local IPv4 address, one octet per byte (a.b.c.d), then 4 zero bytes.
    pub addr: [u8; 8],
    /// 1 if the stack is up, else 0.
    pub up: u64,
    /// Datagrams sent.
    pub tx_datagrams: u64,
    /// Datagrams received and delivered to a socket.
    pub rx_datagrams: u64,
    /// ICMP echo replies observed.
    pub icmp_replies: u64,
    /// ARP replies sent.
    pub arp_replies: u64,
}

/// Pixel format constants for [`FramebufferInfo::pixel_format`].
pub mod pixel_format {
    /// Red-green-blue, one byte each, red first.
    pub const RGB: u64 = 0;
    /// Blue-green-red, one byte each, blue first.
    pub const BGR: u64 = 1;
    /// Single-byte grayscale.
    pub const GRAY: u64 = 2;
    /// Unknown/other layout; consult stride and bpp only.
    pub const UNKNOWN: u64 = 255;
}

#[cfg(test)]
mod tests {
    use super::*;

    /// The v1 table is frozen: these numbers must never change.
    #[test]
    fn syscall_numbers_are_stable() {
        assert_eq!(sysno::ABI_VERSION, 0);
        assert_eq!(sysno::DEBUG_WRITE, 1);
        assert_eq!(sysno::EXIT, 2);
        assert_eq!(sysno::YIELD, 3);
        assert_eq!(sysno::TICKS, 4);
        assert_eq!(sysno::FB_INFO, 5);
        assert_eq!(sysno::WIN_CREATE, 6);
        assert_eq!(sysno::WIN_CMD, 7);
        assert_eq!(sysno::WIN_PRESENT, 8);
        assert_eq!(sysno::KEY_READ, 9);
        assert_eq!(sysno::PROC_LIST, 10);
        assert_eq!(sysno::PROC_KILL, 11);
        assert_eq!(sysno::SYS_STAT, 12);
        assert_eq!(sysno::MMAP, 13);
        assert_eq!(sysno::MPROTECT, 14);
        assert_eq!(sysno::MUNMAP, 15);
        assert_eq!(sysno::THREAD_CREATE, 16);
        assert_eq!(sysno::THREAD_JOIN, 17);
        assert_eq!(sysno::THREAD_EXIT, 18);
        assert_eq!(sysno::FUTEX_WAIT, 19);
        assert_eq!(sysno::FUTEX_WAKE, 20);
        assert_eq!(sysno::THREAD_SELF, 21);
        assert_eq!(sysno::CLOCK_MONO, 22);
        assert_eq!(sysno::AUDIO_STAT, 23);
        assert_eq!(sysno::AUDIO_SET_VOLUME, 24);
        assert_eq!(sysno::AUDIO_TONE, 25);
        assert_eq!(sysno::AUDIO_PLAY, 26);
        assert_eq!(sysno::PKG_LIST, 27);
        assert_eq!(sysno::PKG_SET, 28);
        assert_eq!(sysno::FS_LIST, 29);
        assert_eq!(sysno::FS_READ, 30);
        assert_eq!(sysno::IS_INTERACTIVE, 31);
        assert_eq!(sysno::FS_WRITE, 32);
        assert_eq!(sysno::CLOCK_RTC, 33);
        assert_eq!(sysno::NET_SOCKET, 34);
        assert_eq!(sysno::NET_BIND, 35);
        assert_eq!(sysno::NET_SEND, 36);
        assert_eq!(sysno::NET_RECV, 37);
        assert_eq!(sysno::NET_CLOSE, 38);
        assert_eq!(sysno::NET_INFO, 39);
        assert_eq!(sysno::PROC_SPAWN, 40);
        assert_eq!(sysno::PROC_WAIT, 41);
        assert_eq!(sysno::PROC_ARGS, 42);
        assert_eq!(sysno::FUTEX_WAIT_TIMEOUT, 43);
        assert_eq!(sysno::CLOCK_NANOS, 44);
        assert_eq!(sysno::WIN_EVENT, 45);
        assert_eq!(sysno::TEXT_METRICS, 46);
        assert_eq!(sysno::HW_BOARD, 47);
        assert_eq!(sysno::HW_GPIO, 48);
        assert_eq!(sysno::HW_I2C, 49);
        assert_eq!(sysno::HW_SPI, 50);
        assert_eq!(sysno::HW_UART, 51);
        assert_eq!(sysno::HW_LED, 52);
        assert_eq!(sysno::SETTING, 53);
        assert_eq!(sysno::FS_OP, 54);
        assert_eq!(fs_op::STAT, 3);
        assert_eq!(sysno::USER_OP, 55);
        assert_eq!(user_op::AVATAR, 6);
        assert_eq!(sysno::GFX3D, 56);
        assert_eq!(gfx3d_op::READ, 9);
        assert_eq!(gfx3d_op::INFO, 10);
        assert_eq!(gfx3d_light::LIGHTS, 12);
        assert_eq!(sysno::RANDOM, 57);
        assert_eq!(sysno::SHELL_RUN, 58);
        assert_eq!(sysno::KEY_EVENT, 59);
        assert_eq!(sysno::KEY_STATE, 60);
        assert_eq!(sysno::SLEEP_UNTIL, 61);
        assert_eq!(sysno::AUDIO_WRITE, 62);
        assert_eq!(sysno::AUDIO_APP_VOLUME, 63);
        assert_eq!(sysno::TCP_OP, 64);
        assert_eq!(sysno::DNS_RESOLVE, 65);
        assert_eq!(sysno::IDLE_INHIBIT, 66);
        assert_eq!(sysno::CLIPBOARD, 67);
        assert_eq!(sysno::FS_APPEND, 68);
        assert_eq!(sysno::AUDIO_READ, 69);
        assert_eq!(sysno::FS_READ_AT, 70);
        assert_eq!(sysno::FONT_OP, 71);
        assert_eq!(sysno::COMPUTE_OP, 72);
        assert_eq!(sysno::NOTIFY, 73);
        assert_eq!(sysno::WIN_CTL, 74);
        assert_eq!(sysno::FAULT_HANDLER, 75);
        assert_eq!(sysno::CRASH_REPORT, 76);
        assert_eq!(sysno::DNS_RESOLVE6, 77);
        assert_eq!(win_ctl::SURFACE_SIZE, 5);
        assert_eq!(win_ctl::RESIZABLE, 6);
        assert_eq!(pointer_event::RESIZE, 6);
        assert_eq!(win_ctl::POINTER_LOCK, 7);
        assert_eq!(pointer_event::RELATIVE, 7);
        assert_eq!(fault_kind::DIVIDE, 1);
        assert_eq!(compute_op::GEMV, 5);
        assert_eq!(compute_kind::INTEL, 3);
        assert_eq!(audio_read_op::QUEUED, 3);
        assert_eq!(audio_read_op::LEVELS, 4);
        assert_eq!(sysno::AIO_OP, 84);
        assert_eq!(aio_op::CLOSE, 2);
        assert_eq!(aio_op::DRAIN, 1);
        assert_eq!(core::mem::size_of::<AioRing>(), 64);
        assert_eq!(core::mem::size_of::<AioSqe>(), 64);
        assert_eq!(core::mem::size_of::<AioCqe>(), 16);
        assert_eq!(sysno::PROF_ZONE, 78);
        assert_eq!(font_op::RENDER, 8);
        assert_eq!(notify_flags::URGENT, 1);
        assert_eq!(win_ctl::CLOSE_EVENTS, 8);
        assert_eq!(pointer_event::CLOSE, 8);
        assert_eq!(win_ctl::TOUCH, 9);
        assert_eq!(pointer_event::TOUCH_DOWN, 9);
        assert_eq!(pointer_event::TOUCH_CANCEL, 12);
        assert_eq!(pointer_event::GESTURE, 13);
        assert_eq!(pointer_event::FROM_TOUCH, 0x80);
        assert_eq!(win_ctl::TEXT_INPUT, 10);
        assert_eq!(win_ctl::BUTTONS, 11);
        assert_eq!(pointer_event::BUTTON_DOWN, 14);
        assert_eq!(pointer_event::BUTTON_UP, 15);
        assert_eq!(pointer_event::BUTTON_RIGHT, 2);
        assert_eq!(pointer_event::BUTTON_MIDDLE, 4);
        assert_eq!(text_input::NUMBER, 2);
        assert_eq!(text_input::URL, 5);
        assert_eq!(setting_key::OSK, 17);
        assert_eq!(setting_key::SHELL_MODE, 18);
        assert_eq!(setting_key::SHELL_PACK, 19);
        assert_eq!(setting_key::DEVICE_CLASS, 20);
        assert_eq!(sysno::DEVICE_INFO, 79);
        assert_eq!(setting_key::BRIGHTNESS, 21);
        assert_eq!(setting_key::TOUCH_MODE, 25);
        assert_eq!(setting_key::OSK_HAND, 26);
        assert_eq!(setting_key::AUDIO_OUTPUT, 27);
        assert_eq!(setting_key::AUDIO_INPUT, 28);
        assert_eq!(shell_layout::WATCH, 10);
        assert_eq!(device_flags::LARGE_TARGETS, 128);
        assert_eq!(gesture::TAP, 1);
        assert_eq!(gesture::EDGE_SWIPE, 8);
        assert_eq!(gesture::direction::UP, 3);
        assert_eq!(sysno::CPU_COUNT, 80);
        assert_eq!(sysno::FS_LIST_LONG, 81);
        assert_eq!(PATH_MAX, 1024);
        assert_eq!(sysno::SECRET_OP, 82);
        assert_eq!(secret_op::MASKED, 4);
        assert_eq!(secret_op::MAX_VALUE, 4096);
        assert_eq!(sysno::SCREEN_OP, 83);
        assert_eq!(screen_op::VIEWERS, 5);
        assert_eq!(sysno::AIO_OP, 84);
        assert_eq!(sysno::FS_WRITE_AT, 85);
        assert_eq!(fs_op::TRUNCATE, 4);
        assert_eq!(sysno::TTY_OP, 86);
        assert_eq!(sysno::THREAD_TLS, 87);
        assert_eq!(win_ctl::CURSOR, 13);
        assert_eq!(win_ctl::TITLE, 14);
        assert_eq!(win_ctl::EVENT_AGE, 15);
        assert_eq!(cursor::COUNT, 12);
        assert_eq!(cursor::SIZE_NESW, 6);
        assert_eq!(tty_op::STREAMS, 6);
        assert_eq!(tty_op::OPEN, 16);
        assert_eq!(tty_op::RUN, 26);
        assert_eq!(tty_op::text::LINK, 4);
        assert_eq!(tty_op::edit::FOCUS, 5);
        assert_eq!(tty_op::flags::BELL, 32);
        assert_eq!(draw_op::DRAW_TERMINAL, 15);
        assert_eq!(core::mem::size_of::<TtyState>(), 56);
        assert_eq!(sysno::CAMERA_OP, 88);
        assert_eq!(camera_op::NAME, 4);
        assert_eq!(sysno::COUNT, 89);
        assert_eq!(clipboard_op::SEQ, 2);
        assert_eq!(clipboard_op::MAX_BYTES, 65536);
        assert_eq!(tcp_op::ACCEPT, 6);
        assert_eq!(tcp_op::CONNECT6, 7);
        assert_eq!(tcp_op::PEER, 8);
        assert_eq!(tcp_state::CLOSED, 3);
    }

    /// **ABI freeze gate (v1.0).** The v1 table is frozen: numbers are
    /// append-only and existing struct layouts may never change. This test is
    /// the mechanical guard — it pins the total count and the byte size of
    /// every struct that crosses the boundary, so *any* renumbering, reordering
    /// or field-width change fails here (and in `AbiContractTests.cs`) before
    /// it can reach a released image.
    ///
    /// Adding a syscall means: append the constant, bump `COUNT`, extend this
    /// test *and* the C# mirror's. Changing an existing one means a new ABI
    /// major version, not an edit.
    #[test]
    fn abi_v1_is_frozen() {
        assert_eq!(ABI_VERSION, 1, "ABI major version changed - that is a breaking change");
        assert_eq!(sysno::COUNT, 89, "syscall count changed: append only, and update both mirrors");
        assert_eq!(core::mem::size_of::<DeviceInfo>(), 80);
        assert_eq!(core::mem::align_of::<DeviceInfo>(), 8);

        // Sizes are what the C# mirrors and the raw syscall decoders hard-code.
        assert_eq!(core::mem::size_of::<FramebufferInfo>(), 56);
        assert_eq!(core::mem::size_of::<DrawCmd>(), 48);
        assert_eq!(core::mem::size_of::<ProcInfo>(), 64);
        assert_eq!(core::mem::size_of::<SysStat>(), 48);
        assert_eq!(core::mem::size_of::<AudioInfo>(), 48);
        assert_eq!(core::mem::size_of::<PkgInfo>(), 48);
        assert_eq!(core::mem::size_of::<FsEntry>(), 32);
        assert_eq!(core::mem::size_of::<RtcTime>(), 48);
        assert_eq!(core::mem::size_of::<NetDatagram>(), 16);
        assert_eq!(core::mem::size_of::<NetInfo>(), 48);
        assert_eq!(core::mem::size_of::<HwTransfer>(), 48);
        assert_eq!(core::mem::size_of::<Gfx3dCmd>(), 56);
        assert_eq!(core::mem::size_of::<Vertex3D>(), 40);
        assert_eq!(core::mem::align_of::<Gfx3dCmd>(), 8);
        // Vertex3D is an array element of f32s / u32s: 4-byte aligned.
        assert_eq!(core::mem::align_of::<Vertex3D>(), 4);

        // Every struct crossing the boundary must be 8-byte aligned so the C#
        // `Pack = 8` mirrors line up field for field.
        assert_eq!(core::mem::align_of::<FramebufferInfo>(), 8);
        assert_eq!(core::mem::align_of::<DrawCmd>(), 8);
        assert_eq!(core::mem::align_of::<ProcInfo>(), 8);
        assert_eq!(core::mem::align_of::<SysStat>(), 8);
        assert_eq!(core::mem::align_of::<AudioInfo>(), 8);
        assert_eq!(core::mem::align_of::<PkgInfo>(), 8);
        assert_eq!(core::mem::align_of::<FsEntry>(), 8);
        assert_eq!(core::mem::align_of::<RtcTime>(), 8);
        assert_eq!(core::mem::align_of::<NetDatagram>(), 8);
        assert_eq!(core::mem::align_of::<NetInfo>(), 8);
        assert_eq!(core::mem::align_of::<HwTransfer>(), 8);
        assert_eq!(core::mem::offset_of!(HwTransfer, tx_ptr), 16);
        assert_eq!(core::mem::offset_of!(HwTransfer, rx_ptr), 32);

        // Board I/O codes are part of the contract too.
        assert_eq!(hw_query::GPIO_COUNT, 9);
        assert_eq!(hw_gpio::GET_MODE, 4);
        assert_eq!(hw_uart::CLOSE, 3);
        assert_eq!(hw_status::TIMEOUT, 3);
        assert_eq!(setting_op::DESCRIPTION, 4);
        assert_eq!(setting_key::LARGE_CURSOR, 5);
        assert_eq!(setting_key::TIMEZONE, 6);
        assert_eq!(setting_key::LANGUAGE, 7);
        assert_eq!(setting_key::CLOCK_24H, 8);
        assert_eq!(setting_key::CLOCK, 9);

        // Error codes are part of the contract too.
        assert_eq!(syserr::NOSYS, u64::MAX);
        assert_eq!(syserr::INVAL, u64::MAX - 1);
        assert_eq!(syserr::DENIED, u64::MAX - 2);
    }

    /// Layouts of the pre-v1.0 BCL structs must match the C# mirrors.
    #[test]
    fn bcl_struct_layouts() {
        assert_eq!(core::mem::size_of::<RtcTime>(), 48);
        assert_eq!(core::mem::align_of::<RtcTime>(), 8);
        assert_eq!(core::mem::size_of::<NetDatagram>(), 16);
        assert_eq!(core::mem::align_of::<NetDatagram>(), 8);
        assert_eq!(core::mem::size_of::<NetInfo>(), 48);
        assert_eq!(core::mem::align_of::<NetInfo>(), 8);
        // Field offsets the syscall layer and the C# side both hard-code.
        assert_eq!(core::mem::offset_of!(NetDatagram, addr), 0);
        assert_eq!(core::mem::offset_of!(NetDatagram, port), 4);
        assert_eq!(core::mem::offset_of!(NetDatagram, length), 8);
        assert_eq!(core::mem::offset_of!(NetInfo, up), 8);
    }

    /// Layout must match the C# `DrawCmd` mirror (op + 4×i32 + 2×u32 + 2×u64).
    #[test]
    fn draw_cmd_layout() {
        assert_eq!(core::mem::size_of::<DrawCmd>(), 48);
        assert_eq!(core::mem::align_of::<DrawCmd>(), 8);
    }

    /// Layouts must match the C# mirrors.
    #[test]
    fn proc_and_stat_layout() {
        assert_eq!(core::mem::size_of::<ProcInfo>(), 64); // 4×u64 + 32
        assert_eq!(core::mem::size_of::<SysStat>(), 48); // 6×u64
        assert_eq!(core::mem::align_of::<ProcInfo>(), 8);
        assert_eq!(core::mem::size_of::<AudioInfo>(), 48); // 6×u64
        assert_eq!(core::mem::align_of::<AudioInfo>(), 8);
        assert_eq!(core::mem::size_of::<PkgInfo>(), 48); // 24 + 16 + u64
        assert_eq!(core::mem::align_of::<PkgInfo>(), 8);
        assert_eq!(core::mem::size_of::<FsEntry>(), 32); // 24 + u64
        assert_eq!(core::mem::align_of::<FsEntry>(), 8);
    }

    /// Layout must match the C# `FramebufferInfo` mirror (7 × u64).
    #[test]
    fn framebuffer_info_layout() {
        assert_eq!(core::mem::size_of::<FramebufferInfo>(), 56);
        assert_eq!(core::mem::align_of::<FramebufferInfo>(), 8);
    }
}
