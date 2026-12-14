# Avalonia on Buitenzorg OS

Buitenzorg runs **real Avalonia 11 applications**: the NuGet packages
(`Avalonia`, `Avalonia.Headless`, `Avalonia.Skia`, `Avalonia.Themes.Fluent`,
version 11.3.2), unmodified, on RustCLR. The Fluent theme, layout, styling,
text (shaped by HarfBuzzSharp) and rendering (Avalonia.Skia) all run as they
do on Windows or Linux; only the platform underneath is Buitenzorg's.

![An Avalonia 11 app on RustCLR](img/avalonia-demo.png)

![The same app live on the Buitenzorg desktop (QEMU x86)](img/avalonia-desktop.png)

## How it fits together

| Piece | On a PC (.NET) | On Buitenzorg (RustCLR) |
| --- | --- | --- |
| Avalonia.Base / Controls / Themes.Fluent / Headless / Skia | the NuGet assemblies | the same assemblies, in `/disk/AVALONIA` |
| SkiaSharp | libSkiaSharp | RustBCL.Skia (tiny-skia, Skia's raster pipeline in Rust) |
| HarfBuzzSharp | libHarfBuzzSharp | RustBCL's HarfBuzzSharp (cmap, advances, `kern` pairs) |
| Platform | Avalonia.Headless | Avalonia.Headless + **Buitenzorg.Avalonia** |

`Buitenzorg.Avalonia` (`/disk/BZAVALON.DLL`) is the platform glue. It
renders an Avalonia window into a headless framebuffer and shows each new
frame in a Buitenzorg window, and it pumps that window's events back:
pointer move / down / up, the wheel, keys (Enter, Tab, Backspace, Esc,
arrows, Home/End, PageUp/PageDown, F1-F12, Ctrl+letter), typed text, resize
and close. A frame is presented only when Avalonia drew a new one, so an idle
window does not keep recomposing the desktop.

FAT on `/disk` has 8.3 names and every Avalonia assembly starts with the
same eight letters, so the assemblies are stored under fixed names
(`AVBASE.DLL`, `AVCONTRL.DLL`, `AVFLUENT.DLL`, ...) and `/disk/ASMMAP.TXT`
maps assembly names to files; clrhost reads it when it loads references.
Avalonia's MIT licence is in `/disk/AVALONIA/LICENSE.TXT`.

## Writing an app

Code-only UI (no `.axaml` files) with a `ProjectReference` to
`userland/clr-apps/Buitenzorg.Avalonia`, which brings the packages:

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Buitenzorg.Avalonia;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        AppBuilder.Configure<App>().UseBuitenzorg().SetupWithoutStarting();
        return BuitenzorgHost.Run(new MainWindow());   // until the window closes
    }
}
```

`BuitenzorgHost.Run` opens a Buitenzorg window the size of the Avalonia
window (`Width`/`Height`) and loops until it is closed. On the self-test boot
(a non-interactive session) it renders one frame and returns.

**Testing.** `BuitenzorgHost.Attach(window)` gives a host without an OS
window whose input methods drive the real controls: `Click(control)`,
`Click(x, y)`, `PointerDown/Move/Up`, `Wheel`, `Key(char)`, `Type(string)`,
`Resize`, `Render()`, `PixelAt(x, y)`. The same self-test runs on .NET
(`dotnet App.dll --selftest`), under `rustnet run App.dll -- --selftest` on
the PC, and on the device.

**Templates.** Buitenzorg Studio: *C# -> Avalonia: daftar belanja*
(`cs-avalonia`, built by the build server, which adds the Avalonia packages
when a source mentions Avalonia). MagicAppGen: `managed-avalonia`
(`MagicAppGen --scaffold managed-avalonia DIR Name`).

**Sample.** `run mavalon` (Managed Apps -> *Avalonia*): a to-do list, a
counter, a check box, a slider driving a progress bar, a ComboBox (its
drop-down is a popup) and a tooltip, with an 18-check self-test
(`MILESTONE: AVALONIA OK`); `--snap FILE --popup` saves a frame with the
drop-down open.

![The drop-down of an Avalonia ComboBox on the device (QEMU x86)](img/avalonia-popup.png)

## What it took in the runtime

Running Avalonia unmodified found a set of RustCLR bugs that any large .NET
library would hit; each was fixed in RustCLR (Vibe_Runtime) with a
Conformance check (`AvaloniaChecks.cs`):

- overloads in the assembly being loaded were matched with type parameters as
  wildcards (`NotifyAdd(T, int)` bound to `NotifyAdd(IList, int)`);
- an override of `M(T)` beside `M(Box<T>)` took the wrong vtable slot;
- one generic interface implemented twice in a hierarchy, explicitly
  (`IValidator<ILogical>` / `IValidator<Visual>`), dispatched to the wrong one;
- a class implementing `IObserver<T>` and `IObserver<BindingValue<T>>` with
  two `OnNext` overloads now dispatches by the argument;
- casts to a generic interface a base class implements, and interface lists
  of constructions made before their definition was complete;
- a generic struct field of a class (`ArrayBuilder<T>`) was zeroed as the
  open definition; `default` of a struct holding a struct left the inner one
  null; struct-typed statics nothing assigned read as null;
- `throw;` after a `lock` inside a `catch` lost the exception;
- raw memory: `Unsafe.Read/WriteUnaligned`, `stobj`/`ldobj`/`initobj`/
  `ldfld`/`ldflda` and struct methods through pointers (`stackalloc Vector[4]`),
  `IntPtr` comparisons, `Marshal.Copy` / `Read*` / `Write*`;
- BCL gaps: `IConvertible`, thread data slots, `FileStream` / `File.Create`,
  `ArraySegment<T>`, `DictionaryEntry`, span `Trim`, `OfType<int>` and others.

## Limits (honest)

- Popups (ComboBox drop-downs, menus, flyouts, tooltips) are drawn in the
  window's **overlay layer**, so they cannot extend past the window's edge.
  `UseBuitenzorg()` sets `Popup.ShouldUseOverlayLayer` for every popup with
  an application style; a popup that sets the property itself keeps its
  own value, and a separate popup window is not shown.
- One top-level window per `BuitenzorgHost`; no IME, clipboard,
  drag-and-drop or file dialogs.
- It is interpreted and memory-hungry: the sample's self-test takes ~90 s
  under QEMU's TCG emulation and peaks at ~500 MB of managed heap, so give the
  device 1 GB of RAM. Keep views modest.
- A focused TextBox blinks its caret, which presents a frame twice a second.
- HarfBuzzSharp shapes simple scripts (Latin, Greek, Cyrillic, ...): no GSUB/
  GPOS (Arabic joining, Indic reordering, mark positioning).
