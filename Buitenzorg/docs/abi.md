# Syscall ABI v1 — the Rust ↔ C# Contract

Source of truth: [`kernel/abi/src/lib.rs`](../kernel/abi/src/lib.rs) (`bz-abi`).
C# mirror: [`runtime/Buitenzorg.Runtime/Sys/`](../runtime/Buitenzorg.Runtime/Sys/).
Both are held in lockstep by identical contract tests (`cargo test -p bz-abi` ↔
`AbiContractTests.cs`).

**English** · [Bahasa Indonesia](abi.id.md) · ← [Documentation index](README.md)

## Rules (requirements.md §4)

1. **C ABI only** — `extern "C"` + P/Invoke (`[LibraryImport("bzsys")]`).
2. **Minimal marshalling** — only primitives, pointers, and `#[repr(C)]` /
   `[StructLayout(LayoutKind.Sequential)]` structs.
3. **Stable numbers** — append-only; never renumbered after release.
4. **Zero-copy** — large data (framebuffers, files, tensors) travels via shared memory.
5. **GC-aware pinning** — managed objects are `fixed`/pinned while Rust holds a pointer.

## The v1 syscall table

| # | Name | a0 | a1 | Result |
|---|---|---|---|---|
| 0 | `ABI_VERSION` | — | — | ABI version (currently `1`) |
| 1 | `DEBUG_WRITE` | ptr (u64) | len (u64) | bytes written |
| 2 | `EXIT` | exit code | — | does not return |
| 3 | `YIELD` | — | — | 0 |
| 4 | `TICKS` | — | — | timer ticks since boot (PIT ~18.2 Hz) |
| 5 | `FB_INFO` | ptr → `FramebufferInfo` | — | 0 = success |
| 6 | `WIN_CREATE` | title ptr | title len | window id (a2 = (w≪32)\|h) |
| 7 | `WIN_CMD` | window id | ptr → `DrawCmd` | 0 = success |
| 8 | `WIN_PRESENT` | window id | — | 0 (recompose the desktop) |
| 9 | `KEY_READ` | — | — | 1 char (0 if empty) |
| 10 | `PROC_LIST` | buffer ptr (ProcInfo[]) | max count | entries written |
| 11 | `PROC_KILL` | pid | — | 0 = success |
| 12 | `SYS_STAT` | ptr → `SysStat` | — | 0 = success |
| 13 | `MMAP` | size (u64) | prot (u64) | base VA (syserr in the high range on failure) |
| 14 | `MPROTECT` | addr (u64) | size (u64) | 0 = success (a2 = prot) |
| 15 | `MUNMAP` | addr (u64) | size (u64) | 0 = success |
| 16 | `THREAD_CREATE` | entry rip (u64) | arg (u64) | thread id (a2 = user stack top); syserr on failure |
| 17 | `THREAD_JOIN` | thread id (u64) | — | 0 once the thread finishes |
| 18 | `THREAD_EXIT` | exit code (u64) | — | does not return |
| 19 | `FUTEX_WAIT` | addr (u64) | expected (u64) | 0 (blocks while *addr==expected until woken) |
| 20 | `FUTEX_WAKE` | addr (u64) | count (u64) | threads woken |
| 21 | `THREAD_SELF` | — | — | the calling thread's id |
| 22 | `CLOCK_MONO` | — | — | monotonic counter (TSC cycles) |
| 23 | `AUDIO_STAT` | ptr → `AudioInfo` | — | 0 = success |
| 24 | `AUDIO_SET_VOLUME` | volume 0..=100 (u64) | — | 0 = success (non-zero un-mutes) |
| 25 | `AUDIO_TONE` | frequency Hz (u64) | duration ms (u64) | 0 = success (DMA, non-blocking) |
| 26 | `AUDIO_PLAY` | ptr to i16 stereo PCM | length in bytes (u64) | 0 = success |
| 27 | `PKG_LIST` | ptr `PkgInfo[]` | max count (u64) | entries written |
| 28 | `PKG_SET` | name ptr | name len (u64) | 0 = success (a2 = 1 install / 0 remove) |
| 29 | `FS_LIST` | path ptr (NUL-term) | ptr `FsEntry[]` | entries written (a2 = max, at most 4096 -- 128 before 2026-11-21; empty path = list mounts) |
| 30 | `FS_READ` | path ptr (NUL-term) | out buffer ptr | bytes read (a2 = max bytes; 0 = none) |
| 31 | `IS_INTERACTIVE` | — | — | 1 in an interactive session (desktop up), 0 during headless boot demos |
| 32 | `FS_WRITE` | path ptr (NUL-term) | source buffer ptr | bytes written (a2 = byte count; 0 = failed/read-only) |
| 33 | `CLOCK_RTC` | ptr `RtcTime` | — | 0 = success (year/month/day/hour/minute/second from the CMOS RTC) |
| 34 | `NET_SOCKET` | kind (0 = UDP) | — | socket handle (≥ 1), 0 = failure |
| 35 | `NET_BIND` | handle | port | 0 = success |
| 36 | `NET_SEND` | handle | ptr `NetDatagram` + payload | payload bytes sent (a2 = payload length) |
| 37 | `NET_RECV` | handle | ptr `NetDatagram` + room for payload | payload length; 0 = none (non-blocking, a2 = max) |
| 38 | `NET_CLOSE` | handle | — | 0 = success |
| 39 | `NET_INFO` | ptr `NetInfo` | — | 0 = success (address + state + counters) |
| 40 | `PROC_SPAWN` | ptr path (NUL-terminated app name or VFS path) | ptr args (NUL-terminated, 0 = none) | pid of the new process |
| 41 | `PROC_WAIT` | pid | — | exit code (blocks until exit); `INVAL` if unknown |
| 42 | `PROC_ARGS` | ptr buffer | max bytes | full length of the caller's argument string (a2 = 1: the words the shell split it into, each with a NUL behind it, when it was the shell that started it; a2 = 2: the folder it was started in) |
| 43 | `FUTEX_WAIT_TIMEOUT` | ptr u32 word | expected value | 0 woken / word changed, 1 timed out (a2 = timeout in ns, 0 = none) |
| 44 | `CLOCK_NANOS` | — | — | monotonic nanoseconds since boot. With `a0` = 0x7A48 (`CLOCK_RATE`): the ticks per second of the counter a program can read by itself (`rdtsc`, `cntvct_el0`, `rdtime`); the time is always that counter × 10⁹ / rate |
| 45 | `WIN_EVENT` | window id | — | next pointer event, 0 = none (packed: x bits 0-15, y 16-31, buttons 32-39, wheel notches 40-55 (signed, kind 5 only), kind 56-63: 1 move, 2 down, 3 up, 4 leave, 5 wheel -- positive = scroll up, 6 resize -- x/y = new client width/height, only for a window that set `WIN_CTL RESIZABLE`, 7 relative -- x/y = signed motion, only for a window in `WIN_CTL POINTER_LOCK` mode, 8 close -- the close button was clicked or the system is shutting down, only for a window that set `WIN_CTL CLOSE_EVENTS`: save, then destroy the window or exit; 9-12 TOUCH_DOWN / TOUCH_MOVE / TOUCH_UP / TOUCH_CANCEL -- one finger, bits 32-39 = contact id (0-9), 40-47 = contacts down after the event, x/y in client coordinates, 13 GESTURE -- bits 32-35 = kind, 36-37 = phase, 40-55 = signed parameter (see `bz_abi::gesture` below); kinds 9-13 only for a window that set `WIN_CTL TOUCH`; 14 BUTTON_DOWN / 15 BUTTON_UP -- the right (bits 32-39 = 2) or the middle (4) button, only for a window that set `WIN_CTL BUTTONS`; its MOVE events also carry these bits while a button is held. Bit 39 (`FROM_TOUCH`) on a move/down/up = the pointer is the first finger of a touch) 16 scroll by pixels (bits 32-43 across, 44-55 down, signed), 17 the keyboard came (x = 1) or went (x = 0). Shift / Alt / Ctrl (1 / 2 / 4) are in bits 40-42 of kinds 1-3, 14 and 15, and in bits 32-34 of the wheel. |
| 46 | `TEXT_METRICS` | style (0 body, 1 strong, 2 heading) | — | `(glyph width << 32) \| line height` |
| 47 | `HW_BOARD` | `hw_query` code | argument (clock / voltage id) | the value; `NOSYS` without board I/O (Raspberry Pi 4 only) |
| 48 | `HW_GPIO` | `hw_gpio` operation | pin | 0, the level (READ) or the mode (GET_MODE); a2 = value |
| 49 | `HW_I2C` | ptr `HwTransfer` | — | `hw_status` (0 ok, 1 no acknowledge, 2 clock stretch, 3 timeout) |
| 50 | `HW_SPI` | ptr `HwTransfer` | — | `hw_status` |
| 51 | `HW_UART` | `hw_uart` operation (0 open, 1 write, 2 read, 3 close) | ptr `HwTransfer` | bytes written / read (read does not block), 0 for open / close |
| 52 | `HW_LED` | 0 activity (green) / 1 power (red) | 1 on / 0 off | 0 |
| 53 | `SETTING` | `setting_op` (0 get, 1 set, 2 count, 3 name, 4 description) | `setting_key` (\| index << 16 for name / description) | value / count / text length; 0 after set (a2 = value or 64-byte buffer) |
| 54 | `FS_OP` | `fs_op` (0 mkdir, 1 remove, 2 rename/move, 3 stat, 4 truncate) | path (NUL-terminated, absolute, folders allowed) | 0 or `INVAL`; a2 = second path (rename) or, for stat, a pointer to 4 u64: size, is-folder, FAT date << 16 \| time, 0; for truncate, the new size (a file that gets longer is filled with zeros) |
| 55 | `USER_OP` | `user_op` (0 list, 1 verify, 2 add, 3 remove, 4 passwd, 5 reset, 6 avatar) | request: NUL-terminated `\n`-separated fields (see `user_op`) | 0 or `INVAL`; list writes `name\tadmin\tavatar\n` lines into a2 (2048 bytes) and returns their length. Changing accounts needs an administrator's password (own password: the current one); passwords are PBKDF2-HMAC-SHA256 with salt in `/disk/USERS.CFG` |
| 56 | `GFX3D` | pointer to a `Gfx3dCmd` | — | new resource id (CREATE / MESH / TEXTURE), `pixels << 32 \| triangles` (DRAW), a pixel (READ_PIXEL), 0, or `INVAL`. The 3D API (G3): see **3D (GFX3D)** below |
| 57 | `RANDOM` | output buffer | length (1..=4096) | length written, or `INVAL`. Bytes from the kernel's ChaCha20 DRBG (`rng.rs`, seeded from RDRAND when present, cycle jitter, clocks and a seed file); used by `BzGuid.NewGuid` |
| 58 | `SHELL_RUN` | NUL-terminated command line (≤ 4096 bytes) | output buffer (a2 = its size) | output bytes written (lines joined by `\n`, cut to the buffer) \| failed << 32, or `INVAL`. Runs the line in the built-in shell with the user's rights, exactly as typed at the Terminal (pipes, scripts, `script js FILE`, ...); used by Buitenzorg Studio |
| 59 | `KEY_EVENT` | — | — | 0 = no event, else `code \| pressed << 16 \| 1 << 17` for the focused program. `code` = PC scancode set 1 (make code), `\| 0x100` for 0xE0-prefixed keys (arrows: up 0x148, down 0x150, left 0x14B, right 0x14D). Reading events discards the program's pending characters. For games (`Buitenzorg.Game`) |
| 60 | `KEY_STATE` | key code (as `KEY_EVENT`) | — | 1 while the key is held down, else 0 (always 0 for a program without the focus) |
| 61 | `SLEEP_UNTIL` | absolute deadline (CLOCK_NANOS ns) | — | 0. Blocks until shortly before the deadline, then yields until it: about 1 ms precision (frame pacing) |
| 62 | `AUDIO_WRITE` | samples | length in bytes (0 = report) | bytes taken (fewer when the stream holds ~2 s: write the rest later), or the queued milliseconds when a1 = 0; `NOSYS` without a streaming sound card. `a2` = format: rate \| channels << 20 \| bits << 24 (0 = 48000 Hz stereo 16-bit; 8 = unsigned, 16 = signed LE). The kernel mixer converts and sums every program's stream |
| 63 | `AUDIO_APP_VOLUME` | pid (0 = self) | 0..=100, or `u64::MAX` to read | the program's mixer volume |
| 64 | `TCP_OP` | op \| handle << 8 (`tcp_op`: CONNECT 0, SEND 1, RECV 2, STATE 3, CLOSE 4, LISTEN 5, ACCEPT 6, CONNECT6 7, PEER 8, WAIT 9) | CONNECT: IPv4 big-endian, CONNECT6: pointer to a 16-byte IPv6 address, LISTEN: 0 = from anywhere, 1 or 2 = from this machine only (127.0.0.1, ::1; a program may have both on a port); PEER: 18 bytes to write (IPv6 address, IPv4 as `::ffff:a.b.c.d`, and the port, big-endian); WAIT: the number seen last, a2 = nanoseconds at most: returns a number that grows with everything that happens on a socket, once it is another one; SEND/RECV: data ptr; a2: port / length / capacity | handle, bytes, or `tcp_state` (CONNECTING 0, OPEN 1, PEER_CLOSED 2, CLOSED 3); handles are the process's own |
| 65 | `DNS_RESOLVE` | NUL-terminated host name | - | IPv4 address big-endian in the low 32 bits (DNS over UDP 53, cached) |
| 66 | `IDLE_INHIBIT` | 1 = hold off the screensaver / idle sleep, 0 = release | - | 0; released when the process ends (game mode, media playback) |
| 67 | `CLIPBOARD` | op (`clipboard_op`: 0 GET, 1 SET, 2 SEQ) | GET: buffer, capacity / SET: text, length (<= 64 KiB) | GET: the clipboard's full length (copies at most the capacity); SET: 0; SEQ: a counter that grows with every SET. Shared with the Terminal (Ctrl+V, `clip`, `paste`) |
| 69 | `AUDIO_READ` | op (`audio_read_op`: 0 START, 1 READ, 2 STOP, 3 QUEUED, 4 LEVELS) | READ: buffer | READ: bytes of 48 kHz stereo 16-bit PCM copied (a2 = buffer length); START: 0, `NOSYS` without a recording device, `INVAL` while another program records; QUEUED: ms recorded and not read; LEVELS: four bytes 0-255, from the lowest output left / right (all programs, before the master volume) and input left / right (only for the program that records, else 0). Needs the `microphone` permission, except LEVELS; one program records at a time, released when it ends |
| 70 | `FS_READ_AT` | NUL-terminated path | buffer | bytes read from byte `a2 >> 24`, at most `a2 & 0xFFFFFF` (capped at 4 MiB per call); fewer at the end of the file, 0 past it, `INVAL` for a bad buffer. Reads a large file in pieces (the C runtime loads game data with it) |
| 71 | `FONT_OP` | operation \| face id << 8 \| pixel size << 24 | per operation | TrueType / OpenType fonts (`bz_abi::font_op`): COUNT, INFO (`family TAB Regular\|Bold TAB mono TAB file`), FIND (family, bold) -> id, METRICS -> ascent \| descent << 16 \| line << 32, MEASURE (text) -> width, INSTALL (`SOURCE
FILE
SHA256`, needs `system`), REMOVE (8.3 name, needs `system`), GENERATION (changes when text looks different), RENDER (8; a1 = NUL-terminated text <= 1024 bytes, a2 = 8-bit coverage buffer starting with its width and height as two little-endian u32, the pixels after them; baseline at the face's ascent -> text width) -- how a program that draws its own pixels (native `Buitenzorg.Drawing`) gets TrueType text. Face ids 1..; aliases 0xFFF0 UI, 0xFFF1 UI bold, 0xFFF2 UI heading (their pixel size follows the UI scale, as in draw ops 11 / 12), 0xFFFE monospace. Draw op 14 `DRAW_TEXT_FONT` draws in a face (`_pad` = id \| px << 16, `w` > 0 clips, `h` > 0 = monospace cell width); setting keys 10 `UI_FONT` / 11 `MONO_FONT` choose the desktop's fonts |
| 72 | `COMPUTE_OP` | operation \| handle << 8 | per operation | GPU compute (`bz_abi::compute_op`): INFO (a1/a2 = name buffer) -> kind \| row alignment << 16 \| column alignment << 32 (`compute_kind`: 0 kernel CPU reference, 1 V3D, 2 virgl, 3 Intel); ALLOC (a1 = bytes) -> handle; WRITE / READ (a1 = user buffer, a2 = offset << 32 \| length) -> bytes; FREE; GEMV (a0 = op \| W << 8, a1 = x \| y << 32, a2 = rows \| cols << 32, multiples of the alignments; f32, W row-major) -> GPU microseconds. Buffers belong to the process and are freed when it exits. BKL-free. |
| 68 | `FS_APPEND` | NUL-terminated path | data | bytes written (0 = failed). a2 = length, at most 1 MiB per call; the file is created when missing, existing data stays where it is (the last cluster's tail is filled, new clusters linked). For downloads and logs that grow |
| 73 | `NOTIFY` | NUL-terminated title | NUL-terminated body (or 0) | notification id; `a2` = flags (`bz_abi::notify_flags`, 1 = URGENT). A toast on the desktop and an entry in the action center (click the bell in the tray); `notify` in the shell does the same. While a full-screen program has the screen or "do not disturb" is on, a normal notification goes to the action center only and its toast waits until that ends; an URGENT one shows at once |
| 74 | `WIN_CTL` | operation \| window id << 8 (`bz_abi::win_ctl`) | per operation | FULLSCREEN (a1 = 1/0: client area = the whole screen, no frame/taskbar; returns `w \| h << 16`; refused for a window with a surface), SURFACE (two client-sized 32-bit buffers mapped into the caller, read by the compositor in place -- zero copy; returns their address, pinned: MUNMAP refuses them), SURFACE_PRESENT (a1 = buffer 0/1 to show), VSYNC_WAIT (block until the next vertical blank -> vblank counter), VSYNC_INFO (refresh mHz \| counter << 32), SURFACE_SIZE (`w \| h << 16`), RESIZABLE (6; a1 = 1/0: maximize / restore resize the window's pixels and queue a RESIZE event; returns `w \| h << 16`), POINTER_LOCK (7; a1 = 1/0: while the window has the focus the cursor is hidden and held at its client centre, motion arrives as RELATIVE events; needs a relative mouse, a tablet moves nothing), CLOSE_EVENTS (8; a1 = 1/0: the close button queues a CLOSE pointer event instead of destroying the window, and shutdown / restart wait up to a few seconds for the program to save and exit), TOUCH (9; a1 = 1/0: touches whose first finger lands in the window's client area arrive as TOUCH_* events per contact plus GESTURE events, before the emulated pointer events of the first finger; a touch the shell takes (an edge swipe) ends with TOUCH_CANCEL), TEXT_INPUT (10; a1 = `bz_abi::text_input` mode: 0 none, 1 text, 2 number, 3 e-mail, 4 password, 5 URL -- the focused control takes typed text; when the device wants an on-screen keyboard (SETTING `OSK`) it shows in that layout while the window is on top and types ordinary keys, and a window it would cover is lifted above it; returns 1 if the keyboard is showing), BUTTONS (11; a1 = 1/0: the right and the middle mouse button arrive as BUTTON_DOWN / BUTTON_UP events). The vblank source is the display's when it has one (Intel pipe frame counter, untested on hardware), else a 60 Hz timer EVENTS (12; a1 = bits of `win_events`: 1 two fingers on a touch pad arrive in pixels, 2 tell when the keyboard comes and goes). CURSOR 13 (a1 = `bz_abi::cursor`: ARROW 0, HAND 1, TEXT 2, SIZE_WE 3, SIZE_NS 4, SIZE_NWSE 5, SIZE_NESW 6, MOVE 7, WAIT 8, CROSS 9, NO 10, NONE 11): the pointer's shape over the client area. TITLE 14 (a1 = NUL-terminated UTF-8, at most 255 bytes): another title for the window, the document or page it shows; `INVAL` for a widget. EVENT_AGE 15: how long ago (nanoseconds) the event last taken with WIN_EVENT came -- count double clicks by this, not by when a busy program got round to reading them. |
| 75 | `FAULT_HANDLER` | `fault_kind` (0 null reference, 1 divide) | handler address (0 = none) | 0. The kernel enters the handler as if the faulting instruction had called it (return address = faulting pc + 1), so a runtime can throw an exception: native C# turns null dereferences and integer division by zero into `NullReferenceException` / `DivideByZeroException`. A null fault is an access below 64 KiB |
| 76 | `CRASH_REPORT` | description (NUL-terminated, <= 255 bytes) | pc, stack pointer of the error | does not return: a crash report is written (`crash.rs`), a debugger stops there, the program ends with exit code 134. `INVAL` for a bad pointer. Native C# calls it for an exception nobody caught |
| 77 | `DNS_RESOLVE6` | NUL-terminated host name | 16-byte output buffer | 0: the IPv6 address (DNS AAAA over UDP 53, cached; an IPv6 literal is taken as is). `INVAL` for a bad pointer, an unknown name or a name without an AAAA record. Needs the `network` permission |
| 78 | `PROF_ZONE` | NUL-terminated zone name (<= 31 bytes) | duration in nanoseconds | 0. One timed run of a profiler zone of the calling program; the kernel keeps calls / total / maximum per (program, zone), shown by shell `prof zones [PID]` and dropped when the program exits. Managed `Buitenzorg.Diagnostics.Profiler.Zone(name)`, native `BzProfile`. With `a2` != 0 the call names code the program made while running (a JIT's): `a0` = name (<= 255 bytes), `a1` = start, `a2` = length in bytes; `prof`, crash reports and `dbg` show it until the program ends |
| 79 | `DEVICE_INFO` | pointer to a `DeviceInfo` (80 bytes) | -- | 0. Fills in the device the program runs on: `generation` (u64, changes when anything else does), then u32 `class` (desktop / tablet / phone / tv / watch / hmi), `layout` (`shell_layout`: 0 desktop, 1 tablet, 2 Kebun Saku, 3 Taman, 4 Kios, 5 Ubin, 6 Saku PDA, 7 Kotak Masuk, 8 Kartu Layanan, 9 Layar Lebar, 10 Bezel), `width`, `height` (logical screen after rotation), `width_mm`, `height_mm` (0 = unknown), `safe_top/right/bottom/left` (insets of the safe area: notch, round face, TV overscan), `rotation` (degrees), `inputs` (keyboard 1, pointer 2, touch 4, remote 8, gamepad 16, pen 32), `flags` (`device_flags`: round 1, battery 2, charging 4, simulated battery 8, portrait 16, hand-held 32, screen off 64, large targets 128), i32 `battery` (percent, -1 none), `brightness` (percent), `dpi`, `diag_tenths`, one reserved u32. Managed `Buitenzorg.Devices.DeviceInfo.Current` |
| 80 | `CPU_COUNT` | -- | -- | the number of online processors (>= 1; ACPI MADT / Device Tree CPUs that started). BKL-free. What clrhost's `parallelism` hook reports, so `Environment.ProcessorCount` and the task pool's initial size follow the machine (2 before this syscall existed) |
| 81 | `FS_LIST_LONG` | path ptr (UTF-8, NUL-term; empty = the mounts) | buffer ptr | the size of the whole listing in bytes (a2 = buffer size); the buffer is filled only when it fits. Records: `u16 length (LE) \| u8 flags (1 = folder) \| UTF-8 name` -- VFAT long names, which `FS_LIST`'s 23-byte `FsEntry` cuts. Every path argument is UTF-8 of at most `PATH_MAX` = 1024 bytes (255 bytes, read as Latin-1, before 2026-12-15) |
| 82 | `SECRET_OP` | op ([`secret_op`]: GET 0, SET 1, DELETE 2, LIST 3, MASKED 4) \| capacity << 8 | name ptr (NUL-term, <= 64 bytes) | GET/LIST/MASKED: length (buffer in a2, filled when it fits); SET/DELETE: 0 (a2 = value, NUL-term, <= 4096 bytes). The secret vault (`vault.rs`): values encrypted on `/disk`, never logged. SET/DELETE need `system`, GET needs `ai.cloud` and a package only reaches names starting with `ai/`; refused = `DENIED` |
| 83 | `SCREEN_OP` | op ([`screen_op`]: INFO 0, CAPTURE 1, KEY 2, POINTER 3, TEXT 4, VIEWERS 5) | CAPTURE: `u32` buffer; KEY: set-1 code (`\| 0x100` after E0); POINTER: `x \| y << 16`; TEXT: Unicode scalar; VIEWERS: count | CAPTURE: buffer length in pixels; KEY: 1 pressed / 0 released; POINTER: buttons (bit 0 left, 1 right, 2 middle) `\|` wheel notches (i8) << 8 | INFO/CAPTURE: `width \| height << 16 \| frame << 32` (the composed desktop, 0x00RRGGBB, no pointer); others 0. For remote-desktop servers (VNC, RDP): input goes into the same queues as a local keyboard and mouse. `system` only |
| 84 | `AIO_OP` | op ([`aio_op`]: SETUP 0, ENTER 1, CLOSE 2) \| ring << 8 | SETUP: ring memory (64-byte aligned); ENTER: results to wait for | SETUP (a2 = requests, a power of two 2..=1024): the ring's id; ENTER (a2 = nanoseconds at most, 0 = no limit): results that can be read; CLOSE: 0. Asynchronous I/O (io_uring-style): `AioRing` (64 bytes), then the `AioSqe`s (64 bytes, each a system call with its arguments), then twice as many `AioCqe`s (16 bytes). See [async-io.md](async-io.md) |
| 85 | `FS_WRITE_AT` | path (NUL-terminated) of a file that exists | data | bytes written (a2 = `offset << 24 \| length`, at most 1 MiB a call), 0 when the filesystem refused. Replaces what is there, grows the file when the data goes past its end; a gap before `offset` reads as zeros. FAT (`/disk`, `/ram`) changes only the clusters concerned; on the other writable filesystems the file is written again. The permission rules are those of `FS_WRITE` |
| 86 | `TTY_OP` | operation ([`tty_op`]) \| terminal << 8 (0 = the program's own) | per operation | the terminal a program runs in: its size, the cursor, single keys, Ctrl+C, whether its streams are redirected; for apps that show one: open, resize, keys, pointer, paste, state. See [Terminals](#terminals-tty_op-86). `INVAL` = no terminal |
| 87 | `THREAD_TLS` | thread pointer (0 or an address of the program) | -- | 0. The calling thread's thread-local storage: the base of FS on x86-64, `TPIDR_EL0` on ARM64 (which a program may also write itself), nothing to do on RISC-V (`tp` is an ordinary register). It follows the thread across task switches. |

Errors are returned in the high `u64` range: `NOSYS = u64::MAX`,
`INVAL = u64::MAX - 1`, `DENIED = u64::MAX - 2` (the calling program lacks a
permission the call needs -- a package's program, see
[packages.md](packages.md#permissions)).

## 🔒 Pointer security model (v1.0 hardening)

**Every pointer from ring 3 is untrusted.** Before this hardening, syscalls
copied through raw pointers as-is, so an unprivileged app could:

- `DEBUG_WRITE(kernel_addr, len)` → the kernel prints its own memory to serial
  (an **information leak**);
- `SYS_STAT` / `PROC_LIST` / `PKG_LIST` / `FS_READ` / `NET_RECV` with
  `out_ptr = kernel_addr` → the kernel **writes results into kernel memory**
  (an **arbitrary kernel write = full privilege escalation**);
- an unmapped pointer → the kernel **page-faults inside the syscall** and dies.

Now `memory::validate_user_range(ptr, len, need_write)` requires:

1. the range does not wrap and lies entirely **below `USER_ADDR_MAX` = 0x20_0000_0000** (128 GiB)
   (every kernel mapping — the heap at `0x4444_4444_0000`, the physical-memory
   window, the kernel image — is above it);
2. **every page** in the range is present and `USER_ACCESSIBLE`;
3. for output buffers, the pages are also **writable** (`user_write`).

`validate_user_cstr` does the same for NUL-terminated paths (re-checking at each
page boundary). Validation applies only on the **ring-3** path
(`dispatch_from_user`, called from the SYSCALL entry); kernel-internal callers of
`dispatch` legitimately pass their own addresses and stay trusted.

Verified headlessly by `syscall::security_self_test()` — 14 hostile probes
(kernel addresses, unmapped pages, overflowing ranges, wrapping lengths, null)
must all be refused with `INVAL` → `MILESTONE: SECURITY OK`.

## 🧊 ABI v1 freeze (v1.0)

The v1 table is **frozen**: syscall numbers are append-only and struct layouts
may never change. The guard is mechanical — `abi_v1_is_frozen` (Rust) +
`AbiV1IsFrozen` (C#) pin `ABI_VERSION`, `COUNT`, the **size and alignment of
every struct**, and the error codes. Adding a syscall = append a constant, bump
`COUNT`, extend both tests. Changing an existing syscall/struct = a **new ABI
major version**, not an edit.

## Syscall groups

**BCL completion (pre-v1.0):** `FS_WRITE` completes `System.IO` (file write —
needs a writable mount, e.g. the FAT12 RAM disk `/ram`); `CLOCK_RTC` gives
`System.Globalization` / `BzDateTime` a real wall clock (`rtc.rs`, CMOS,
BCD/binary + 12/24 h, re-read until two samples agree so it can't tear); `NET_*`
gives `System.Net.Sockets` a **real UDP** socket over the loopback stack
(`net.rs`: Ethernet/ARP/IPv4/ICMP + UDP with a pseudo-header checksum). Shim
wrappers: `bz_fs_write`, `bz_clock_rtc`, `bz_net_socket`/`bind`/`send`/`recv`/`close`/`info`.

> **Honest limits:** only **UDP** exists. `sock_kind::STREAM` (TCP) is rejected
> with `INVAL`, so `System.Net.Http` (`BzHttp`) is only a message layer (build a
> request / parse a response), not a client — it becomes one the moment TCP
> lands. The device is also still **loopback** (no NIC driver yet, e1000 to
> follow), so datagrams reach this machine only.

**Package manager (v0.16 App Store):** `PKG_LIST` returns the registry catalog
(`pkg.rs`) + install state; `PKG_SET` installs/removes a package by name (gating
`run`). Shim: `bz_pkg_list` / `bz_pkg_set`.

**File I/O (v0.16):** `FS_LIST` browses a VFS directory; `FS_READ` reads a file's
bytes into a client buffer (e.g. the Image Viewer loads `PHOTO.BMP`, the editor
opens a file). Shim: `bz_fs_list` / `bz_fs_read`.

**Audio (v0.16):** the AC'97 driver (`audio.rs`) — PCI enumeration (class
0x04/0x01), codec cold-reset, the mixer (master + PCM-out volume), and 16-bit
stereo 48 kHz PCM playback over bus-master DMA (a buffer-descriptor list).
`AUDIO_TONE` generates a sine in the kernel; `AUDIO_PLAY` copies client PCM into
the DMA buffer. Shim: `bz_audio_stat`/`set_volume`/`tone`/`play`; the
`Buitenzorg.Audio` library (`Mixer`/`Tone`) sits on top.

**Sync/TLS/clock (v0.15 increment 3):** `FUTEX_WAIT`/`FUTEX_WAKE` add a scheduler
**Blocked** state (a thread truly blocks rather than busy-yielding) — the
foundation for mutexes/condvars. The shim builds `bz_mutex_lock`/`unlock` on top.
`THREAD_SELF` is the `pthread_self`/TLS foundation. `CLOCK_MONO` is the TSC (the
PAL pairs it with a frequency for `Stopwatch`/`GetTimestamp`).

**Threading (v0.15 increment 2, cooperative):** `THREAD_CREATE` runs `entry(arg)`
in ring 3 on stack `a2`, sharing the address space; threads are scheduled
cooperatively (they yield via `YIELD`). Each thread has its own SYSCALL kernel
stack (separate from the TSS interrupt stack). Shim:
`bz_thread_create`/`join`/`exit`/`bz_yield`.

**SMP:** processes *and* the threads of one process run in parallel on all
CPUs. Memory shared between threads must be accessed with the shim's atomics
(`bz_atomic_add`, `bz_atomic_add32`, `bz_atomic_cas32`) or under the futex
mutex (`bz_mutex_lock` / `BzMutex`); the runtime heap (`new`, arrays) is
thread-safe. `TICKS` and
`CLOCK_MONO` are answered without taking any kernel lock. Every other syscall
runs on the CPU that issued it: memory (`MMAP`/`MPROTECT`/`MUNMAP`), scheduler
(`YIELD`, `THREAD_SELF`, `FUTEX_*`), console (`DEBUG_WRITE`), window system
(`WIN_*`, `FB_INFO`, `KEY_READ`), files (`FS_*`), process registry and control
(`PROC_LIST`, `PROC_ARGS`, `PROC_SPAWN`, `PROC_WAIT`, `SYS_STAT`), clock
(`CLOCK_RTC`), network (`NET_*`), packages (`PKG_*`) and audio (`AUDIO_*`)
syscalls take only their own subsystem's lock and run in parallel across CPUs;
`EXIT`, `THREAD_EXIT`, `PROC_KILL`, `THREAD_CREATE` and `THREAD_JOIN` run under
the kernel's Big Kernel Lock.

> **Register note (important):** a syscall clobbers `rcx` + `r11` (the `syscall`
> instruction) **and** `r8`/`r9`/`r10` plus other caller-saved registers (kernel
> entry marshalling + the C dispatcher). A user-side inline-asm syscall must
> declare `r8`/`r9`/`r10` (and the argument registers) clobbered, or a value
> kept there can be corrupted across the call.

**Memory PAL (v0.15).** `prot` (`mmap_prot` flags, OR them): `NONE=0`, `READ=1`,
`WRITE=2`, `EXEC=4`. `MMAP` maps `ceil(size/4096)` anonymous pages in the user
mmap arena (0x2000_0000..0x6000_0000), reset per process. This is the memory
foundation the .NET runtime/GC uses for the managed heap. `MUNMAP` gives the
addresses back too: a later `MMAP` of the same size or less may return them, so
a program may map and unmap for as long as it runs. `MUNMAP`
refuses a range outside the arena; `MPROTECT` commits fresh pages only where
the program reserved them, and elsewhere only changes pages that are mapped.

**Reserve/commit (increment 5):** `MMAP` with `prot=NONE` only **reserves**
address space (no frames) — the pattern the .NET GC uses to pre-book a large
heap. `MPROTECT` with access (READ/WRITE) **commits on demand**: an unmapped page
gets a fresh zeroed frame; an already-mapped page is only re-flagged. So a 256
MiB reservation does not consume physical RAM until it is actually touched.

**On touch (`LAZY=8`, 2026-12-25):** with an access flag, `MMAP` and `MPROTECT`
answer at once and a page gets its frame (zeroed, 64 KiB at a time) when the
program first touches it, or when it is part of a buffer handed to a syscall.
Used for heaps and stacks: a 16 MiB stack costs what the program really uses.
The call still fails when the machine has fewer free frames than the range has
pages; a program that touches a page when none is left is ended. With `EXEC`, and
in a container with a memory limit, the flag is ignored: pages are committed at
once. A kernel older than the flag ignores it too.

## Shared structs

`FramebufferInfo` — `#[repr(C)]`, 7 × u64 = **56 bytes**:
`address, size, width, height, stride, bytes_per_pixel, pixel_format`.
Pixel format: `0 = RGB`, `1 = BGR`, `2 = GRAY`, `255 = UNKNOWN`.

`DrawCmd` (v0.8) — `#[repr(C)]`, **48 bytes**:
`op:u64, x,y,w,h:i32, color:u32, _pad:u32, text_ptr:u64, text_len:u64`.
Op: `0 = fill_rect`, `1 = draw_text`, `2 = clear`, `3 = line`, `4 = ellipse`,
`5 = fill_ellipse`, `6 = rect` (v0.9), `7 = blit` (v0.16), and the toolkit ops:
`8 = fill_round_rect` (radius in `_pad`), `9 = round_rect` (radius in `_pad`),
`10 = gradient_v` (`color` top, `_pad` bottom), `11 = fill_round_gradient_v`
(`color` top, `_pad` bottom, radius in `text_len`, `text_ptr` = 0),
`12 = draw_text_styled` (`_pad`: 0 body, 1 strong, 2 heading),
`13 = blend_round_rect` (`_pad` = alpha << 16 | radius). Color is `0x00RRGGBB`.
`WIN_CREATE`'s `a2` (dims) takes the flag `win_flags::CLIENT_SIZE` (bit 63): the
width and height are then the client area, and the window grows by its title
bar and borders.
**`blit`**: `text_ptr` is the client's ARGB pixel buffer (`w`×`h` `u32`,
`text_len` bytes), copied to the window canvas at (x,y). This backs the
client-side `Buitenzorg.Drawing` software renderer (the WPF/Avalonia compositor
model).

`ProcInfo` (v0.9) — `#[repr(C)]`, **64 bytes**:
`pid:u64, state:u64, cpu_ticks:u64, kind:u64, name:[u8;32]`.
State: `0=runnable, 1=running, 2=finished`. Kind: `0=kernel task, 1=user app`.

`SysStat` (v0.9) — `#[repr(C)]`, **48 bytes**:
`uptime_ticks, tick_hz, heap_used, heap_total, task_count, mem_total_mib` (all u64).

`AudioInfo` (v0.16) — `#[repr(C)]`, **48 bytes**:
`present, sample_rate, channels, bits, volume, muted` (all u64). `present`/`muted`
= 0/1; `volume` = 0..=100.

`PkgInfo` (v0.16) — `#[repr(C)]`, **48 bytes**:
`name:[u8;24], category:[u8;16], installed:u64`. Name/category are null-padded ASCII.

`FsEntry` (v0.16) — `#[repr(C)]`, **32 bytes**:
`name:[u8;24], is_dir:u64`. Name is null-padded ASCII; `is_dir=1` for a mount/directory.

`RtcTime` (pre-v1.0) — `#[repr(C)]`, **48 bytes**: `year, month, day, hour, minute, second` (all u64).

`NetDatagram` (pre-v1.0) — `#[repr(C)]`, **16 bytes**: `addr:[u8;4], port:u32, length:u64`; the payload follows immediately.

`NetInfo` (pre-v1.0) — `#[repr(C)]`, **48 bytes**: `addr:[u8;8], up, tx_datagrams, rx_datagrams, icmp_replies, arp_replies`.

`HwTransfer` (v1.x, board I/O) — `#[repr(C)]`, **48 bytes**: `bus:u32, addr:u32,
speed_hz:u32, mode:u32, tx_ptr:u64, tx_len:u64, rx_ptr:u64, rx_len:u64`. `bus` =
I2C/SPI bus or serial port; `addr` = I2C 7-bit address or SPI chip select;
`speed_hz` 0 = the bus default (I2C 100 kHz, SPI 1 MHz) or the baud rate for
UART OPEN; `mode` = SPI mode 0-3. I2C writes `tx` then reads `rx`; SPI clocks
`max(tx_len, rx_len)` bytes full-duplex.

**Settings keys** (`SETTING`): `0 THEME` (index into the theme list), `1 WALLPAPER`
(index of an official wallpaper), `2 SCREENSAVER` (index; the last choice is
"off"), `3 SCREENSAVER_DELAY` (idle seconds, 5-3600), `4 ANIMATIONS` (0/1),
`5 LARGE_CURSOR` (0/1), `6 TIMEZONE` (index; NAME = "WIB", DESCRIPTION =
places + UTC offset), `7 LANGUAGE` (0 Bahasa Indonesia, 1 English; NAME =
language name, DESCRIPTION = code), `8 CLOCK_24H` (0/1), `9 CLOCK` (local
date-time as seconds since 1970-01-01 local midnight; GET reads, SET sets the
clock, 2000-2099). A SET recomposes the desktop at once. Region values persist
in `/disk/REGION.CFG`; the RTC is read as UTC on every architecture. `10 UI_FONT` / `11 MONO_FONT` (index; 0 = the bitmap font), `12 RESOLUTION` (index; NAME = "1280x720"; takes effect at the next start, on QEMU / Bochs / VirtualBox std VGA only), `13 UI_SCALE` (index: 100 / 110 / 125 % text), `14 ICON_PACK` (index: 0 = the built-in icons, then `/disk/ICONS/*.BIN`), `15 DEVICE_PROFILE` (index: 0 = automatic from the device's facts, then desktop / tablet / phone / tv / watch / hmi; a `bz.profile=` boot override wins until the next start; kept in `/disk/DEVICE.CFG`), `16 ORIENTATION` (0 automatic, 1 landscape, 2 portrait), `17 OSK` (on-screen keyboard: 0 automatic -- on a tablet / phone / TV / watch / HMI profile or once a touch screen was seen --, 1 always, 2 never). `18 SHELL_MODE` (0 automatic: the best shell package for the device profile, 1 manual; `/disk/SHELL.CFG`; a `bz.shell=` boot override wins until the next start), `19 SHELL_PACK` (index: built-ins kebun / kebun-tablet / kebun-saku / taman / kios, then `/disk/SHELLS/*.SHL`; NAME = package name, DESCRIPTION = title; SET switches to manual and is refused while a Kios is locked). `20 DEVICE_CLASS` (read only; index: desktop / tablet / phone / tv / watch / hmi -- the class in force after `DEVICE_PROFILE`, a `bz.profile=` boot override or the automatic rules; NAME = the class; SET is refused). `21 BRIGHTNESS` (percent, 5..=100: the panel's backlight where the kernel drives one -- Intel PCH PWM, the Pi's official display --, else the compositor dims the picture), `22 SCREEN_TIMEOUT` (seconds without input before a hand-held turns its screen off and idles, 0 = never; IDLE_INHIBIT holds it on), `23 OVERSCAN` (TV: percent of each side kept clear, 0..=10, part of the safe area), `24 WATCH_FACE` (index of the Bezel shell's watch faces; NAME = the face), `25 TOUCH_MODE` (0 normal, 1 large touch targets: gloves, industrial panels), `26 OSK_HAND` (one-handed on-screen keyboard on screens under 960 px wide: 0 off, 1 against the left edge, 2 the right; the strip beside it moves it to the other side or back to full width), `27 AUDIO_OUTPUT` (where sound goes; index: 0 automatic, then what the machine has -- speaker, headphone, line out, sound card, USB audio on a PC; 3.5 mm jack, HDMI, sound card, USB audio on a board; a chosen device that is unplugged stays in the list and gets the sound back when it returns; DESCRIPTION = its state), `28 AUDIO_INPUT` (index: 0 automatic, then built-in microphone, microphone jack, line in). The desktop keeps theme, wallpaper, screensaver, animations, cursor, text scale, icon pack, resolution, the hand-held settings, the on-screen keyboard's policy and hand and the sound devices in `/disk/DESKTOP.CFG` and restores them at start-up.

**Board I/O codes.** `hw_query`: `0 BOARD` (1 = Raspberry Pi 4), `1 TEMPERATURE`
(m°C), `2 TEMPERATURE_MAX` (m°C), `3 CLOCK` (Hz; a1 = firmware clock id: 3 ARM,
4 core), `4 VOLTAGE` (µV; a1 = 1 core, 2-4 SDRAM), `5 THROTTLED` (bit 0
under-voltage, 1 frequency capped, 2 throttled, 3 soft temperature limit; +16 =
"has occurred"), `6 REVISION`, `7 SERIAL`, `8 MEMORY` (bytes), `9 GPIO_COUNT`.
`hw_gpio`: `0 MODE` (0 input, 1 output, 2+n ALTn), `1 WRITE`, `2 READ`, `3 PULL`
(0 none, 1 up, 2 down), `4 GET_MODE`. Applications may use the header pins
GPIO 0-27 except 14/15 (the serial console) and GPIO 42 (the activity LED); others
are refused with `INVAL`. Serial ports 2-5 are the Pi 4's extra PL011 UARTs (TX/RX
on GPIO 0/1, 4/5, 8/9, 12/13).

**3D (GFX3D, G3).** One syscall, `a0` = a `Gfx3dCmd` — `#[repr(C)]`, **56
bytes**: `op:u32, target:u32, a:u32, b:u32, c:u32, d:u32, ptr:u64, len:u64,
ptr2:u64, len2:u64`. `gfx3d_op`:

| op | name | parameters | result |
|---|---|---|---|
| 0 | `CREATE` | `a` width, `b` height (1..=1024) | context id (color + 24-bit depth buffer) |
| 1 | `FREE` | `target` = context, mesh or texture | 0 |
| 2 | `CLEAR` | `target`, `a` = 0xRRGGBB, `b` = `gfx3d_clear` (1 color, 2 depth) | 0 |
| 3 | `MESH` | `a` vertex count, `ptr` = `Vertex3D[a]`, `b` index count (multiple of 3), `ptr2` = `u32[b]` | mesh id |
| 4 | `TEXTURE` | `a` width, `b` height (1..=1024), `ptr` = 0xAARRGGBB `u32[a*b]`, top row first | texture id |
| 5 | `LIGHTS` | `target`, `ptr` = `f32` block (`gfx3d_light`), `len` bytes | 0 |
| 6 | `DRAW` | `target`, `a` mesh, `b` texture (0 none), `c` = `gfx3d_flags`, `d` = material 0xAARRGGBB, `ptr` = 32 `f32`: model then view-projection, row-major, column vectors | `pixels << 32 \| triangles` |
| 7 | `PRESENT` | `target`, `a` window, `b`/`c` = client x/y (`i32`) | 0 (WIN_PRESENT then shows it) |
| 8 | `READ_PIXEL` | `target`, `a` x, `b` y | 0x00RRGGBB |
| 9 | `READ` | `target`, `ptr` = `u32[w*h]` out, `len` bytes | 0 |
| 10 | `INFO` | `target` | backend: 0 software rasterizer, 1 host GPU (virgl) |

`Vertex3D` — `#[repr(C)]`, **40 bytes**, 4-byte aligned (an array element):
`x, y, z, nx, ny, nz, u, v: f32, color: u32` (0xAARRGGBB, multiplied with the
material color), `_reserved: u32`. Texture coordinates repeat outside 0..1; `v = 0` is
the top row. Clip space is OpenGL's (z in -w..w); counter-clockwise triangles
face the viewer and back faces are culled unless `DOUBLE_SIDED`.

`gfx3d_flags`: shading `0 UNLIT`, `1 LAMBERT`, `2 PHONG` (mask 3; per-vertex
lighting, Gouraud), `4 DOUBLE_SIDED`, `8 WIREFRAME`, `16 NO_DEPTH_TEST`,
`32 NO_DEPTH_WRITE`, `64 BLEND` (material alpha), bits 8-15 specular exponent
(0 = 32), bits 16-23 specular strength (0 = 128).

`gfx3d_light` block (`f32` indices): `0..3` ambient rgb (0..1), `3..6` eye
position, `6..9` fog color, `9` fog start, `10` fog end (off unless end > start;
distances from the eye), `11` light count (<= 8), then from `12` one block of 8
per light: kind (0 directional, 1 point), x, y, z (directional: the direction
the light travels; point: its position), r, g, b (color x intensity), range
(point: fade-out distance, 0 = never).

A context draws with the kernel's software rasterizer or, when the virtio GPU
offers 3D (QEMU `virtio-gpu-gl`), on the host GPU through virgl -- same results;
`INFO` tells which. Guide: [graphics-3d.md](graphics-3d.md).

Every resource belongs to the calling process and is freed when it exits; all of
them together are capped at 8 MiB (`gfx3d::BUDGET`). The kernel converts the
`f32`s to 16.16 fixed point without floating point (the kernels are soft-float)
and rasterizes in integers.

## Implementation status

- **Kernel** (`bzkernel/src/syscall.rs`): a complete dispatcher for the v1 table,
  reached from ring 3 via the SYSCALL/SYSRET entry (`usermode.rs`) and, for boot
  self-tests, directly from kernel context. Ring-3 pointer arguments are
  validated (see the security model above).
- **C#** (`BzSys`): a uniform facade — `NativeSyscalls` (P/Invoke `bzsys`, used
  when running on Buitenzorg) or `HostSyscalls` (a host simulation for dev/test).

## Adding a new syscall

1. Add a constant to `bz-abi` (`sysno`) **at the end of the table**, bump `COUNT`.
2. Mirror it in `SyscallNumbers.cs`.
3. Implement it in `bzkernel/src/syscall.rs` + (if needed) `HostSyscalls`.
4. Update the contract test **on both sides**, the freeze test, and the table
   above.

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*

## Touch gestures (`bz_abi::gesture`, Sulur S1)

The window manager recognises gestures from the touch contacts and sends them
to a `WIN_CTL TOUCH` window as GESTURE pointer events (kind 13). Integer only:
the kernels are soft-float.

| Kind | Name | Phases | Parameter |
|------|------|--------|-----------|
| 1 | TAP | END | -- (one finger, down < 400 ms, moved < 12 px) |
| 2 | DOUBLE_TAP | END | -- (a second tap within 350 ms and 30 px) |
| 3 | LONG_PRESS | END | milliseconds held (600 ms, finger still) |
| 4 | SWIPE | END | direction \| speed << 4 (speed in 100 px/s); one finger, <= 600 ms, >= 48 px |
| 5 | PINCH | BEGIN / UPDATE / END | scale in per mille of the starting spread (two fingers) |
| 6 | ROTATE | BEGIN / UPDATE / END | degrees since the start, clockwise positive |
| 7 | PAN | BEGIN / UPDATE / END | -- (two fingers; x/y = their centre) |
| 8 | EDGE_SWIPE | END | direction -- taken by the shell (bottom edge up = Start menu, top edge down = action center); the window under the finger gets TOUCH_CANCEL instead |

Directions: 0 right, 1 left, 2 down, 3 up. Phases: 0 BEGIN, 1 UPDATE, 2 END.
UPDATE events of one kind are coalesced in the window's queue (the latest value wins), as are TOUCH_MOVE events of one contact.

## Terminals (`TTY_OP`, 86)

A terminal lives in the kernel (`tty.rs`): the screen, its history, the shell in
it and the line being typed. The desktop's Terminal, Konsol and other apps only
show it. `a0` = operation | terminal << 8.

**For a program that was started in a terminal** (terminal 0 = its own; `INVAL` when it
has none):

| Op | Name | Arguments | Returns |
|---|---|---|---|
| 0 | `SIZE` | -- | columns \| rows << 16 |
| 1 | `CURSOR` | -- | column \| row << 16, from 0 |
| 2 | `MODE` | 0 whole lines, 1 single keys, 2 single keys and Ctrl+C too | 0; lines again when the program ends |
| 3 | `READ` | buffer, length \| milliseconds << 32 (0xFFFFFFFF = as long as it takes) | bytes (UTF-8), 0 = nothing in time, `u64::MAX - 16` = the end |
| 4 | `CATCH` | 1 = the program looks after Ctrl+C itself | 0 |
| 5 | `SIGNAL` | milliseconds to wait | 0 none, 1 Ctrl+C, 2 Ctrl+Break, 3 the window closes, 4 another size |
| 6 | `STREAMS` | -- | bits: 1 the input is a terminal, 2 the output is one, 4 another command reads the output |
| 7 | `ERROR` | bytes, length | 0: written to the file of `2> FILE`; `INVAL` = the program was started without one, print errors with `DEBUG_WRITE` |

Output is `DEBUG_WRITE`, with the escape sequences described in [terminal.md](terminal.md).

**For an app that shows a terminal** (permission `system`): `OPEN` 16 (width \| height << 16 in
pixels, font size), `CLOSE` 17, `RESIZE` 18, `KEY` 19 (character, 1 Shift \| 2 Alt \| 4 Ctrl),
`POINTER` 20, `WHEEL` 21, `PASTE` 22, `STATE` 23 (fills `TtyState`, 56 bytes), `TEXT` 24 (title,
selection, folder, everything, link), `EDIT` 25 (copy, select all, select nothing, scroll, clear, focus),
`RUN` 26 (a command line). `WIN_CMD` draw op 15 `DRAW_TERMINAL` draws it: `x`, `y`, `_pad` = its number.

**For an app that runs a command without a screen** (permission `system`): `COMMAND` 27 (a command
line or a whole script, its length; behind it, each after a NUL, `$1`, `$2` ...) runs it in a shell
of its own, with its own folder, variables and `$?`, and returns a number. `OUTPUT` 28 (as `READ`)
takes what it prints, while it runs; `INPUT` 29 (bytes, length; 0, 0 = that was all) returns how many
bytes were taken. After `OUTPUT` said "the end", `STATE` has the exit status. `CLOSE` ends what still
runs and frees it. At most 64 at a time; they end with the app.
