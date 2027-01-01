# Managed Apps and Buitenzorg.UI

Buitenzorg runs C# two ways (see [CLAUDE.md](../CLAUDE.md)): **native** (bflat /
NativeAOT, no garbage collector) and **managed** (RustCLR, a .NET runtime
with a JIT compiler, a garbage collector and a BCL). This page covers the managed side's UI
toolkit, **Buitenzorg.UI**, and the **Managed Apps** folder built with it.

![The Managed Apps folder](img/managed-apps-folder.png)

## Opening the apps

- **Desktop:** double-click **Managed Apps** (top-left icon). A folder window
  opens with one tile per app. Click a tile, or move with Tab and press Enter.
  The search box filters the tiles.
- **Shell:** `run managed`, or start an app directly by its launch name:

| Launch name | App | What it shows off |
|---|---|---|
| `mcalc` | Kalkulator | Standard, Scientific (trig/ln/log/powers/factorial/DEG-RAD), and Programmer (`HEX`/`DEC`/`OCT`/`BIN` + bitwise) modes, Memory (`MC`/`MR`/`M+`/`M-`/`MS`), calculation history |
| `m2048` | 2048 | A custom-drawn control, swipe + arrow input, pop animation, a modal dialog |
| `mnotes` | Catatan | macOS Notes-style 2-pane UI, instant search, live Markdown Split & Preview modes, formatting toolbar, collapsible Find & Replace (`Ctrl+F`/`Ctrl+H`), Undo/Redo, autosave |
| `mstudio` | Studio | The IDE ([studio.md](studio.md)): a custom `CodeEditor` control, `TabControl` panels, a `Dialog` with a `ComboBox` of templates, `Shell.Run` |
| `mfiles` | Berkas | Explorer-style Quick Access & Media tree, Back/Forward/Up navigation, clickable breadcrumbs, live folder search, Details & Grid views, image thumbnail preview, archive compress/extract |
| `mgpu` | Lab GPU | `Buitenzorg.GPU` sample: one command buffer per frame with a render pass (lit, textured cube + copies, wireframe ring) and a compute pass (matrix x vector, drawn as bars); names the backends |
| `mtasks` | Pemantau | Tabs Proses / Kinerja / Detail / Layanan: processes with memory + threads (`ps --raw`), history graphs, services that can be switched on/off (`layanan --raw`, incl. VNC/RDP), end-task dialog |
| `mxox` | XOX | `RadioButton` groups, a toggle, an alpha-beta opponent |
| `mclock` | Jam | Observatory double-bezel Analog + Digital (12/24h), **Jam Dunia** (12 world cities with live dials), split-lap Stopwatch, preset Timer, and Calendar |
| `mimage` | Gambar | Folder browser, **16-effect native SIMD Filter Studio** (Grayscale, Sepia, Vintage, Blur, Sharpen, Oil Paint, Sketch, Comic, Emboss, Halftone, Posterize, Pixelate, Vignette, Duotone, Invert), color sliders, PNG/JPG/BMP export & Bulk Convert |
| `mmusik` | Musik | Winamp-inspired deck with **4 live PCM visualizers** (Spectrum, Oscilloscope, Radial, VU Stereo), 5-band Equalizer with 6 presets, Shuffle/Repeat, queue management, and Mood Playlists |
| `mvideo` | Video | VLC-inspired media player with collapsible Playlist drawer, ±5s seek, frame-step, speed (`0.5x`–`2.0x`), aspect ratio toggle, SRT subtitles, OSD overlay, and Fullscreen |
| `mbaca` | Baca | Native **PDF 1.x (incl. FlateDecode)**, EPUB, CBZ, Markdown & TXT reader with 3 paper themes (`Kertas`/`Terang`/`Malam`), Paginated & Continuous scroll modes, font scaling, and in-book search |
| `mnes` | NES | Native 6502/PPU/APU emulator with **8 original built-in homebrew arcade cartridges**, CRT scanlines toggle, pause/mute/reset, and USB gamepad support |
| `mgallery` | Galeri Kontrol | Every control of Buitenzorg.UI, plus the light/dark theme switch |

| | |
|---|---|
| ![Kalkulator](img/managed-calc.png) | ![2048](img/managed-2048.png) |
| ![Catatan](img/managed-notes.png) | ![Berkas](img/managed-files.png) |
| ![Pemantau](img/managed-tasks.png) | ![XOX](img/managed-xox.png) |
| ![Jam](img/managed-clock.png) | ![Galeri Kontrol](img/managed-gallery.png) |

The assemblies live on `/disk` as 8.3 names (`MCALC.DLL`, ..., `BZUI.DLL`).
`CLRHOST.ELF` loads an app and, first, the assemblies it references
(`Buitenzorg.UI` -> `BZUI.DLL`, which references `Buitenzorg.App` -> `BZAPP.DLL`).

## Buitenzorg.UI in one page

The toolkit (`userland/clr-apps/Buitenzorg.UI`) follows Avalonia's design so
that Avalonia code reads naturally, but builds the tree in C# (there is no XAML
loader):

```csharp
using Buitenzorg.UI;

var app = new Application();                       // theme + styles + event loop
var w = new Window("Halo", 360, 240);              // client size; the WM adds the title bar
var vm = new CounterViewModel();                   // an ObservableObject

var label = new TextBlock().WithClass("h1")
    .Bind(TextBlock.TextProperty, vm, () => vm.Count.ToString(), nameof(vm.Count));
var button = new Button("Tambah", _ => vm.Count++).WithClass("accent");

w.Content = new StackPanel { Margin = new Thickness(16), Spacing = 12, Children = { label, button } };
app.Run(w);
```

| Area | What there is |
|---|---|
| Property system | `StyledProperty<T>` with local / animated / style layers and defaults; inherited properties (`Foreground`, `FontSize`, `FontWeight`); `PropertyChanged` |
| Layout | Measure/Arrange with Margin, Padding, alignment, Width/Height/Min/Max; cached and invalidated upward like Avalonia |
| Panels | `StackPanel`, `Grid` (`"Auto,*,2*,120"`, spans, spacing), `DockPanel`, `WrapPanel`, `UniformGrid`, `Canvas`, `Border`, `ScrollViewer`, `SplitView`, `GridSplitter` |
| Controls | `TextBlock`, `Label`, `Button`, `RepeatButton`, `ToggleButton`, `HyperlinkButton`, `DropDownButton`, `SplitButton`, `CheckBox`, `RadioButton`, `ToggleSwitch`, `Slider`, `ProgressBar` (incl. indeterminate), `TextBox` (multi-line, watermark, password), `NumericUpDown`, `AutoCompleteBox`, `ComboBox`, `ListBox`, `ItemsControl`, `TabControl`, `TreeView`, `DataGrid`, `Expander`, `Calendar`, `CalendarDatePicker`, `Separator`, `Image`, `Icon` (vector glyphs) |
| Overlays | `Popup` (light dismiss), `Flyout`, `MenuFlyout`, `Menu` + `MenuItem` (submenus, gestures), context menus (`ContextFlyout`: right click, press-and-hold, menu key), `ToolTip`, `WindowNotificationManager` toasts, modal `Dialog` |
| Styling | `Style("Button.accent:pointerover")` selectors with types, classes, pseudo-classes (`:pointerover`, `:pressed`, `:focus`, `:focus-visible`, `:disabled`, `:checked`, `:selected`, `:expanded`, `:open`) and descendants; `Transition`s for colors and numbers |
| Data | `ObservableObject` (`SetProperty`), `ObservableCollection<T>`, `ICommand` / `RelayCommand`, one-way / two-way / by-name bindings |
| Input | Pointer events per window (move, press with capture, release, leave), keyboard focus, Tab navigation, default/cancel buttons, navigation keys |
| Theme | "Kebun": dark (forest floor) and light (morning glasshouse) variants, switchable live with `Application.SetTheme` |

The look: deep greens, a leaf accent (`#7CC4A4`), and an amber focus ring --
light through the canopy marking where the keyboard is.

### How it draws

The toolkit never touches pixels in C#. Every primitive is one kernel draw op on
the window's canvas -- the interpreter is far too slow to fill pixels. The
window system gained six ops for this (ABI `draw_op` 8-13): filled and outlined
rounded rectangles, vertical gradients (plain and rounded), styled text (body,
bold, 24 px heading) and translucent rounded rectangles (shadows, overlays).
`WIN_CREATE` takes a `CLIENT_SIZE` flag so a window is sized by its content
area, `WIN_EVENT` (45) delivers pointer events to the window's owner, and
`TEXT_METRICS` (46) reports the font metrics layout needs. See
[abi.md](abi.md).

### Events

Every control has these; the `On...` method of the same name is what a control of
your own overrides. An event goes from the control under the pointer up to its
window until somebody sets `e.Handled`. The `Mouse...` and `Tapped` events come
also when a control has handled the `Pointer...` event before them.

| Event | When |
|---|---|
| `MouseDown`, `MouseUp` | any button; `e.Button` is `Left`, `Middle` or `Right`, `e.ClickCount` 1, 2, 3 ... |
| `MouseMove` | the pointer moves over it (or it was pressed there and is still held) |
| `MouseClick`, `MouseDoubleClick` | pressed and released on it, with any button |
| `PointerPressed`, `PointerReleased`, `PointerMoved`, `PointerEntered`, `PointerExited` | the same for the left button and the finger, with Avalonia's names |
| `Click` (buttons) | clicked, tapped, or `Enter` / `Space` |
| `Tapped`, `DoubleTapped`, `RightTapped` | a click or a finger; a long press is a `RightTapped` |
| `Hold` | a finger or the button rests on it for 0.6 s |
| `MouseWheel` | `e.WheelDelta` notches, > 0 = away from you |
| `ScrollGesture` | two fingers on a precision touch pad: `e.DeltaX`, `e.DeltaY` in pixels. Whoever does not handle it gets wheel notches instead |
| `ZoomRequested` | a pinch on the touch pad or the screen, or `Ctrl` + wheel: `e.Factor` (1.1 = 10 % larger), `e.X`, `e.Y` |
| `KeyDown` | `e.Key`, `e.Modifiers` |
| `SizeChanged` | its size changed; for the window also `Window.Resized` |
| `GotFocus`, `LostFocus` | keyboard focus; for the window `Activated`, `Deactivated` |
| `CloseRequested` (window) | the × was clicked: save, or refuse |

`e.Modifiers` says whether `Shift`, `Alt` or `Ctrl` was held. `ScrollViewer`
follows two fingers pixel by pixel; pictures (Gambar), pages (Peramban) and the
terminal zoom with a pinch. **Buitenzorg.UI Gallery** has a page that shows every
event as it happens.

`TextBox` knows `Ctrl+Z` / `Ctrl+Y`, `Ctrl+X` / `C` / `V` / `A` and the older
`Shift+Delete`, `Ctrl+Insert`, `Shift+Insert`, a double click for the word, a
triple click for the line, and a menu on the right button.

### The shape of the pointer

`Cursor` says what the pointer looks like over a control and everything in it that has no shape of
its own: `new Border { Cursor = PointerCursor.Hand }`. The shapes: `Arrow`, `Hand`, `Text`, `Wait`,
`Cross`, `Move`, `No`, `SizeWE`, `SizeNS`, `SizeNWSE`, `SizeNESW`, `None`. Text boxes, links
and splitters have theirs already. The gallery's page *Penunjuk* shows all of them; a program without
Buitenzorg.UI uses `WIN_CTL CURSOR` ([abi.md](abi.md)).

### Long lists, templates by type, the right button

- **A double click** on a row raises `DataGrid.ItemActivated`; one click only selects.
- **Long lists.** `ItemsControl`, `ListBox` and `DataGrid` with 64 items or more make controls only for
  the rows on screen, and drop them when they scroll away. 100,000 rows cost about 20 controls. Rows may
  differ in height. `ScrollIntoView(index)` goes to a row, and PageUp / PageDown / Home / End work. Set
  `IsVirtualizing = false` for a list whose containers must all exist. An `ItemsPanel` of your own turns
  it off too, unless it makes a `VirtualizingStackPanel`.
- **Templates by type.** `list.DataTemplates.Add<Plant>(p => new PlantCard(p))` draws every `Plant`
  below that control; `Application.Current.DataTemplates` is for the whole program. The first match wins,
  from the control outwards, so a derived type goes before its base. `ItemTemplate` / `ContentTemplate`
  win over all of them. The XAML form is in [xaml.md](xaml.md).
- **The right button.** Set `ContextFlyout` (or call `WithContextMenu`) and the menu opens on a right
  click, a long press or the menu key, at the pointer. In a list the clicked row is selected first. For
  something else, handle `ContextRequested`, or `OtherButtonPressed` / `OtherButtonReleased`, whose
  `Button` says right or middle. A program that opens its window itself asks for these events with
  `WIN_CTL BUTTONS` ([abi.md](abi.md)). An Avalonia program gets them as Avalonia's own.

### Testing an app

Each app has a `--selftest` that builds its real UI headlessly and drives it
through the window's own input routing (`SimulateClick`, `SimulateKeys`,
`SimulatePointer`), then checks the view model and the rendered frame. The same
self-tests run three ways:

- on a development machine under .NET: `dotnet MCalc.dll --selftest` (CI runs
  `dotnet Managed.dll --selftest all`);
- under RustCLR on the host: `rustnet run MCalc.dll -- --selftest`;
- on Buitenzorg itself: at boot, `managed --selftest` draws a real window with
  the new draw ops and runs the apps that reach the device (files, processes,
  notes) -> `MILESTONE: MANAGED UI OK` and `MILESTONE: MANAGED APPS OK`;
  `run managed --selftest all` runs every app.

Off the device, `Buitenzorg.App` falls back to an in-memory `/ram` and sample
process data, so the same code runs on a laptop.

## Building on a PC from the device (`bz build-server`)

C# is not compiled inside the OS -- but you do not have to leave it to build.
A PC runs the build server; the device sends a project folder's `.CS` files
and gets the assembly back:

```powershell
# on the PC, from the Buitenzorg repository (it finds userland/clr-apps/dist)
bz build-server --port 8090
```

```text
# on the device (QEMU user networking: the PC is 10.0.2.2)
bz buildsrv http://10.0.2.2:8090
bz build /disk/PROYEK/HALO --run     # -> /disk/PROYEK/HALO/HALO.DLL, started
```

The server writes the files with a csproj (net10.0, references to
`Buitenzorg.App`, `Buitenzorg.UI`, `Buitenzorg.Three`), runs `dotnet build`,
and answers with the `.dll` -- or with the compiler errors, one per line:
`error: PROGRAM.CS baris 2: CS1003: Syntax error, ',' expected`. In
**Studio**, F5 on the *Aplikasi Managed* template (its BUILD.TXT names
`bz build`) does exactly this, and the errors land in the Problems panel with
their line numbers. The assembly is named after the folder (8 characters), so
the project folder's name is the app's name.

Limits: plain HTTP (no authentication: run it on a network you trust, or with
`--local` behind QEMU); every `.CS` file of the folder, no subfolders and no
NuGet packages; one build at a time; the first build on a PC is slow (restore).
Tests: `bz build-server --selftest` (CI) and `bz build-server --check` (smoke
`[bzlink]`: a project built on the PC runs on the device, a broken one comes
back with its line).

## Where the time goes (`--clrprof`)

Any managed program can run under RustCLR's sampling profiler: add
`--clrprof` (or `--clrprof=N` for the top N rows) anywhere in its arguments.

```
run mmusik --selftest --clrprof=12
```

On exit it prints `[clrprof]` lines to the log (serial, `dmesg clrprof`):
self time by method, inclusive time, and the types that allocated most.
Time spent inside a native call (a decoder, a draw op, a syscall) is charged
to that native, e.g. `Buitenzorg.Media.Compressed::AudioDecodeInfo`, so you
can tell interpreter time from host time. Only the main thread is sampled.

Two things it found (x86 under QEMU TCG):

- **Musik and Video** spend most of their self-test in the host's decoders
  (whole-file Ogg / Opus / MIDI / MP3 decoding when a file is opened), not in
  C#.
- **Scrolling** re-arranged a list's whole content on every frame of a flick.
  `ScrollViewer` now moves its content when only the offset changed
  (`Control.Translate`), which made the toolkit's window test 3.5x faster.
  If your control keeps absolute coordinates outside `Bounds`, recompute them
  in `Render`, not in `ArrangeOverride`.

## How much of .NET is there

Apps are ordinary .NET 10 assemblies, so the question is which part of the base
library RustCLR has. Written for it: `System`, collections, LINQ (lazy, as on .NET),
`dynamic`, expression trees, tasks and threads, reflection and
`System.Reflection.Emit`, regular expressions, files, sockets, cryptography,
compression, `BigInteger`, generic math, System.Drawing and SkiaSharp. .NET's own
code, run as it is: `System.Xml` (documents, XPath, schemas, XSLT, LINQ to XML,
`XmlSerializer`), `System.Data` (`DataSet`, `DataTable`), `System.Text.Json`, PLINQ,
Dataflow and Pipelines. That second part is `/disk/DOTNET/LIBRARY.PAK` (2.8 MB,
MIT); a program that uses none of it never reads the file. `System.Net.Http`
(`HttpClient`, HTTPS and HTTP/2) and ASP.NET Core run too.

A console app starts in the folder it was typed in, so relative paths count from
there.

### Other programs

`System.Diagnostics.Process` runs commands of the shell and programs (permission
`system`): `/bin/sh -c`, `/bin/bash SCRIPT`, a command such as `sort`, an app, or
an ELF file. Arguments, folder, input, output, `ExitCode`, `WaitForExitAsync`,
`Exited` and `Kill` work as on .NET. Three things differ:

- a program has one stream for all it prints, so its errors arrive in
  `StandardOutput`. `StandardError` has them when it is the only one redirected;
- the keyboard stays with your app: a program whose input is not redirected
  finds no input;
- variables reach the shell, but not the programs it starts.

With `UseShellExecute = true` a web address, a folder or a document opens in the
app for it, as `open` does ([shell](shell.md)).

### Databases

Database clients are NuGet packages, and they run unmodified:

| Database | Package | Checked |
|---|---|---|
| **SQLite** | Microsoft.Data.Sqlite, EF Core | on the device, all three architectures |
| **PostgreSQL** | Npgsql | against a server, on a PC and on the device (x86-64, with and without TLS) |
| **MySQL, MariaDB** | MySqlConnector | against a server, on a PC |
| **LiteDB** | LiteDB | on the device (x86-64) |

SQL Server's client (Microsoft.Data.SqlClient) is untested. Two programs that
write the same SQLite file at the same moment are not protected from each other:
there are no file locks between processes.

### NuGet packages with native libraries

A package that brings a library for Linux (`runtimes/linux-musl-x64/native/*.so`,
or `linux-x64` when there is no musl build) works: Buitenzorg loads the library
into the program and gives it the C library functions it asks for. Checked on the
device: SQLite (`e_sqlite3`), LibGit2Sharp, libsodium.

What is refused, with the reason in the message:

- C++ libraries that need `libstdc++.so.6`;
- libraries that read their thread variables straight off the thread register
  (`-ftls-model=initial-exec`).

Native code has no network, pipes or child processes: such calls fail with an
error code. Managed code has the network (`System.Net`).

AES-GCM of libsodium needs a CPU with AES-NI and AVX. On ARM64 it is always off,
because the package's own ARM64 build leaves it out; .NET's `AesGcm` works.

Not there: Windows itself (WPF, Windows Forms, the registry, WMI, COM), and code
that relies on how CoreCLR is built inside. A missing member throws `MissingMethodException` with its name. Details:
[limitations.md](https://github.com/DotNetVibeCoderz/Vibe_Runtime/blob/main/RustNetRuntime/docs/limitations.md)
of the runtime.

## Limits (honest)

- **Speed.** Methods are compiled when they have run a while; until then they are
  interpreted. How that compares: [language-benchmark.md](language-benchmark.md). Under QEMU's software emulation a click takes a noticeable fraction
  of a second; on KVM, WHPX or real hardware it is much faster. The toolkit caches
  layout and styles and draws with kernel ops for this reason.
- **Memory.** A program may use all the memory the machine has; its heap gets a frame
  when it is first touched. A large one needs a lot: the libraries of an ASP.NET Core
  site take some 200 MB once they are loaded, and every busy thread keeps its own
  compiled code.
- Long lists have controls only for the rows on screen. A `TreeView` does not: every node is a control
  the program made.
