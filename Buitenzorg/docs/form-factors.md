# Apps on every form factor

Buitenzorg runs on desktops, tablets, phones, TVs, watches and HMI/kiosk
panels. The kernel decides what the device is (`device.rs`: the screen's
size and shape, the inputs it has seen, `/disk/SHELLRULES.CFG`, or an
override) and picks a shell for it (`shellpack.rs`). This guide is about the
app side: how an app says which devices it is made for, and how it adapts.

## 1. Say what the app is for: `formFactors=` and `input=`

In `app.manifest`:

```json
"formFactors": ["phone", "tablet"],
"input": ["touch"]
```

| key           | values                                                    | empty = |
|---------------|-----------------------------------------------------------|---------|
| `formFactors` | `desktop` `tablet` `phone` `tv` `watch` `hmi`             | every device |
| `input`       | `keyboard` `pointer` `touch` `remote` `gamepad` `pen`     | any input |

`bz manifest validate` checks the names, `bz pack` writes them into the
package manifest (`formFactors=phone,tablet`, `input=touch`). In a hand-made
package the kernel also takes `handheld` (= phone + tablet), `all`, `mouse`
(= pointer) and `dpad` (= remote); an unknown name refuses the package.

On the device:

* The **App Store** (`PKG_LIST`) and `bz list` leave out a package that does
  not fit: its form factors do not include this device's class, or none of
  its inputs is present. An installed package is always listed.
* An input counts as present when the device has used it, or when the class
  implies it before first use: a phone, tablet, watch or HMI panel has touch,
  a TV a remote and a gamepad, a desktop a keyboard and a pointer.
* `bz info FILE.BZP` shows both lists and says when the package does not fit.

The built-in registry follows the same rules: by default everything but a
watch; Jam, Musik and Radio also on a watch; Paint asks for a pointer, touch
or pen.

## 2. Know the device: `DeviceInfo`

`Buitenzorg.App.DeviceInfo.Current` (syscall `DEVICE_INFO` 79):

* `Class` (`Desktop`, `Tablet`, `Phone`, `Tv`, `Watch`, `Hmi`), `IsPhone`,
  `IsTv`, `IsWatch`, `IsHandheld`, `IsKiosk`
* `Width`, `Height`, `Rotation`, `IsPortrait`, `IsRound`, `Dpi`
* `SafeRect`: the part of the screen that is surely visible (status/nav
  bars, TV overscan, the corners of a round watch face)
* `Inputs` (bits `InputKeyboard`... `InputPen`), `Battery`, `IsCharging`,
  `Brightness`

Off the device the values are a desktop's; `DeviceInfo.Simulate(DeviceInfo.Tv,
1920, 1080)` (and `ResetSimulation()`) lets a self-test pretend otherwise.
`Settings.LargeTouchTargets` is the user's "large touch targets" choice.

## 3. Adapt the layout: size classes

Buitenzorg.UI sorts a window by width:

| class | width | typical |
|---|---|---|
| `Window.Compact` | < 600 px | phone held upright |
| `Window.Medium` | < 1000 px | phone sideways, small tablet |
| `Window.Expanded` | >= 1000 px | tablet, desktop, TV |

```csharp
w.Adaptive(sc => { compact = sc == Window.Compact; Arrange(); });
```

`Adaptive` runs at once and again whenever a resize (rotation, maximize, split
screen) changes the class. The built-in apps show the patterns:

* **Pengaturan**: list/detail -- on Compact the page list fills the window,
  a page opens over it with a back button.
* **Catatan**: the note list becomes an overlay pane that closes once a note
  is picked (`SplitViewDisplayMode.Overlay`).
* **Musik**: the song list takes the extra height of a tall window.
* **Peramban**: a compact toolbar (back, forward, address).
* **Kalkulator**: square keys on a tall screen; on a TV or watch the keys
  are focusable.

## 4. TV: focus instead of a pointer

A TV has a remote: make the controls `Focusable` and Buitenzorg.UI's **XY
focus** moves between them with the arrows (`Window.XYFocus`, on by default;
it runs after `UnhandledKey`, so an app that uses arrows itself keeps them).
OK = Enter, Back = Esc. `Control.BringIntoView()` scrolls the focused control
into a `ScrollViewer`. Keep the content inside `DeviceInfo.SafeRect` (overscan,
setting `OVERSCAN`) and use large type: the screen is three metres away. The
TV shell has an on-screen keyboard driven by the d-pad.

## 5. Watch: small and round

320x320 or 454x454, often round (`IsRound`; `SafeRect` = the inner square).
One task per screen, touch targets >= 64 px, a few words. The Bezel shell's
crown/wheel scrolls; a swipe from the left edge goes back.

A watch built on a microcontroller (no MMU, a few MB of RAM) cannot run
Buitenzorg. It runs the **Mikro** profile instead: `userland/mikro` is a
Cortex-M firmware that runs a plain .NET assembly with RustCLR and no OS.
`userland/mikro/app` is the sample watch app. Build it with
`scripts/build-mikro.sh` (or `.ps1`), then run it:

```
qemu-system-arm -M mps2-an386 -nographic -semihosting -kernel userland/mikro/target/thumbv7em-none-eabihf/release/bzmikro
```

Such an app uses only the .NET BCL. `Console` goes to the UART and
`Environment.TickCount64` is the SysTick clock. The Buitenzorg libraries
(`BZAPP.DLL`, `BZUI.DLL`) need the full OS. Mikro has only been tested on
the QEMU board so far, not on real hardware.

## 6. Kiosk / HMI

The Kios shell runs one program and restarts it if it ends (`shell kiosk APP
PIN`, Ctrl+Alt+Backspace + PIN to leave). In `/disk/SHELL.CFG`:

* `kiosk.allow=mfiles,peramban` -- **assigned access**: while the Kios is locked
  only its program and these may start (PROC_SPAWN, the shell, deep links);
  anything else is refused and logged.
* `kiosk.watchdog=20` -- the **watchdog**: a program whose window leaves its
  input unread this many seconds (it reads WIN_EVENT, then stops) is ended
  and started again; 0 = off.

**Headless** (`bz.headless=1`, or no display at all): no compositor; the Kios
program and the services keep running and a line shell answers on the serial
console (`bz> `).

Design for strangers: big buttons (88 px; the "large touch targets" setting
makes every Buitenzorg.UI button, combo box and list row at least 48 px), no
text entry where a choice will do, and go back to the start screen after a
minute without a touch. The Pi's official 7" display touch screen (FT5406,
read through the firmware) feeds the same touch layer -- untested on a board
so far.

## 7. Templates

```
bz new phone-csharp NAME    # adaptive list: entry at the bottom on a phone, side panel when wide
bz new tv-csharp NAME       # card grid moved over with the remote
bz new watch-csharp NAME    # stopwatch inside a round face
bz new kiosk-csharp NAME    # big buttons, back to start when idle
```

Each one has a `--selftest` that runs on the PC (`dotnet bin/.../X.dll
--selftest`) by simulating its device.

## 8. Trying it

Boot a profile in QEMU (ARM64 `kernel8.img` on `virt`):

```
qemu-system-aarch64 -M virt -cpu cortex-a72 -m 1G -kernel dist/kernel8.img \
  -append "bz.profile=phone bz.screen=720x1280" -device ramfb ...
```

`bz.profile=tv bz.screen=1920x1080`, `bz.profile=watch bz.screen=454x454
bz.round=1` (QEMU's ramfb wants rows of whole 16 bytes, so the width is
rounded down to a multiple of 4: 452), `bz.profile=hmi bz.headless=1`. On a running system: `device`, `shell set NAME`, `shell why`.
