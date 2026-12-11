# Shells and shell packages (Sulur S3)

Buitenzorg draws its user interface as one of a few **shells**. The window
engine (windows, notifications, the on-screen keyboard) is shared; a shell
decides the chrome around it and how windows are placed.

| Shell | Layout | Made for | What it looks like |
| --- | --- | --- | --- |
| `kebun` | desktop | desktop, TV | taskbar, Start menu, desktop icons, free windows |
| `kebun-tablet` | tablet | tablet (landscape) | tall taskbar, full-screen launcher, maximized windows |
| `kebun-saku` | saku | phone, tablet, watch | status bar, home with favourites + dock, app drawer, three navigation buttons (back / home / recent apps), notification shade |
| `taman` | taman | phone, tablet | status bar, paged icon grid, a glass dock, a home indicator, the app switcher |
| `kios` | kios | HMI panels | one program full screen and restarted if it ends; no shell; a PIN opens the service menu |

The phone shells follow familiar *interaction patterns* (a navigation bar, a
home indicator, an app drawer); they use Buitenzorg's own drawing, colors and
icons.

## How the shell is chosen

In this order (`shell why` shows the decision):

1. **Recovery key** `Ctrl+Alt+Backspace`: Kebun for this session. A locked
   Kios with a PIN asks for the PIN first.
2. **Boot override** `bz.shell=NAME` (bootargs, or QEMU
   `-fw_cfg name=opt/buitenzorg/shell,string=NAME`). Wins until the next start.
3. A **locked Kios** stays until `shell unlock PIN`.
4. **Manual**: the shell chosen in Pengaturan > Perangkat, with
   `shell set NAME`, or with SETTING `SHELL_PACK`.
5. **Automatic** (the default): the best shell for the device profile
   (`device why`). A pack scores +100 when it `suits` the class, -60 when an
   input it `needs` is missing, +/-10 for the preferred orientation, plus its
   `weight`; `min_width` / `max_width` / `round` are hard limits. A per-class
   choice (`shell set NAME --class phone`) wins while it still fits.

A change at run time (a keyboard plugged into a tablet, the first touch, a
rotation) counts only after the new choice held for 2 s. What happens then is
the `switch=` key (`shell switch ask|always|never`):

- `ask` (the default): when the device class or orientation changed (a
  rotation, a dock, a profile change), a dialog offers the shell -- **Ya** (switch),
  **Selalu** (switch, and from now on without asking), **Tidak pernah** (never
  offer again) or **Nanti** (not now; not asked again until the device changes
  once more). Enter = Ya, Esc = Nanti; a gamepad's A / B the same.
  An input seen for the first time without such a change (a phone's first
  touch) just completes the facts: that switches without asking.
- `always`: switch at once and post a notification.
- `never`: keep the current shell.

The new shell fades in from dark over ~0.4 s (off with `anim off`).
Everything is kept in `/disk/SHELL.CFG`.

## Commands

```
shell                       why this shell (also: shell why / status)
shell list                  every shell, * = active
shell auto                  automatic mode
shell switch ask|always|never   after a device change: offer / switch / keep
shell set NAME              manual mode with NAME
shell set NAME --class C    in automatic mode, use NAME on class C
shell preview NAME          what NAME would score here
shell reload                re-read /disk/SHELLS
shell kiosk APP [PIN]       Kios running APP, locked with PIN (4-12 digits)
shell unlock PIN            leave a locked Kios (Kebun until restart)
shell rules [reload]        the device-profile rules (same as `device rules`)
```

Apps use SETTING keys `18 SHELL_MODE` (0 automatic, 1 manual) and
`19 SHELL_PACK` (index; NAME = package name, DESCRIPTION = title); managed:
`Settings.ShellMode`, `Settings.ShellPack`.

## Shell packages (`.SHL`)

A package is a text file in `/disk/SHELLS/` (8.3 name, `.SHL`). `base=`
picks the built-in it starts from (default `kebun-saku`); every other key
overrides it. Unknown keys and bad values are reported in the log and
ignored; a file without `name=` or with an unknown `base=` is refused.

| Key | Value |
| --- | --- |
| `name` | letters, digits, `-`; at most 24 (required, unique) |
| `title` | shown in Pengaturan and `shell list` |
| `base` | `kebun`, `kebun-tablet`, `kebun-saku`, `taman`, `kios` |
| `layout` | `desktop`, `tablet`, `saku`, `taman`, `kios` |
| `suits` | device classes: `desktop,tablet,phone,tv,watch,hmi` |
| `needs` | `touch`, `pointer`, `keyboard`, `dpad`, `none` |
| `prefers` | `any`, `landscape`, `portrait` |
| `min_width`, `max_width` | pixels (0 = no limit) |
| `round` | `any`, `yes` (round screens only), `no` |
| `weight` | added to the score (0-1000) |
| `columns` | launcher columns, 2-8 |
| `dock` | `yes` / `no` |
| `nav` | `buttons` or `gestures` |
| `accent` | `#RRGGBB` |
| `locked` | `yes` = behaves as a Kios |

The image ships one sample, `/disk/SHELLS/SAKUGEST.SHL` (Kebun Saku with
gesture navigation; `assets/shells/sakugest.shl`). Its weight is below the
built-in's, so automatic mode keeps `kebun-saku`; pick it by hand.

## Tests

The self-test boot prints `SHELL PACKAGES OK` (parsing, refusals, a package
on /disk added / changed / removed), `SHELL SELECT OK` (eight fake devices,
manual / per-class / boot / Kios / recovery precedence, PIN hashing, the
settle delay) and `SHELL LAYOUTS OK` (each shell drives the live window
manager: fitting, home, drawer, shade, recent apps, edge swipes, the PIN
dialog, and the desktop geometry restored afterwards).

## Screenshots

Kebun Saku: `docs/img/shell-saku-home.png`, `shell-saku-drawer.png`,
`shell-saku-shade.png`; Taman: `docs/img/shell-taman-home.png`,
`shell-taman-switcher.png` (QEMU virt, 720x1280, `bz.profile=phone bz.shell=...`).
The offer after a device change: `docs/img/formfactors/shell-offer.png`
(a 1280x720 desktop after `device set tablet`).
