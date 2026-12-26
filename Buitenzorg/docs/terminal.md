# The terminal

*[Bahasa Indonesia](terminal.id.md)*

Buitenzorg has one terminal engine in the kernel. The desktop's **Terminal**
window, the **Konsol** app and any app with a `TerminalView` in it show
terminals of that engine, so a program behaves the same in all of them.

It understands what xterm and Windows Terminal understand: 24-bit colours,
bold / italic / underlined / curly / struck text, two-cell characters and colour
emoji, box and block drawing without gaps, links, the alternate screen, scroll
regions, mouse reports, bracketed paste, synchronized output and Sixel pictures.
[Spectre.Console](https://spectreconsole.net), PrettyConsole and RazorConsole
run on it unchanged.

![Tables of Spectre.Console in the Terminal](img/terminal-spectre.png)

## Using it

| | |
|---|---|
| New tab | `Ctrl+T`, `Ctrl+Shift+T`, the `+` |
| Next / previous tab | `Ctrl+Tab` / `Ctrl+Shift+Tab` |
| Close a tab | `Ctrl+Shift+W`, the ×, `exit`, `Ctrl+D` on an empty line |
| Select | drag; double click = word, triple click = line; `Shift`+click extends |
| Copy | `Ctrl+C` (with a selection), `Ctrl+Shift+C`, `Ctrl+Insert`, right click on a selection |
| Paste | `Ctrl+V`, `Shift+Insert`, right click without a selection |
| Look back | mouse wheel, two fingers, `PageUp` / `PageDown`, `Ctrl+Home` / `Ctrl+End` |
| Letter size | `Ctrl` `+` / `-` / `0`, `Ctrl`+wheel, a pinch |
| Open a link | `Ctrl`+click |
| End a program | `Ctrl+C`; three times quickly ends one that ignores it |
| Put it in the background | `Ctrl+Z`; `jobs`, `fg`, `kill %1`; `program &` starts it there |

A window that changes its size lays the text out again, the history included:
long lines are broken anew, nothing is cut off. Programs are told
(`Console.WindowWidth`, `ioctl(TIOCGWINSZ)`).

## How it looks

`terminal` explains itself; the half-moon button beside the tabs steps through
the schemes; Konsol has a panel with everything (`Ctrl+,`).

```
terminal tema                     the colour schemes
terminal tema Dracula             use one ('otomatis' follows the desktop's theme)
terminal warna latar #0B1020      change one colour: the result is a scheme of your own, "Racikan"
terminal huruf 16                 size of the letters
terminal baris 115                line height in percent
terminal jarak 12                 padding
terminal kursor blok              batang, blok, garis; kedip or diam
terminal transparan 15            0 to 70 percent see-through
terminal impor /disk/X.JSON       a scheme of Windows Terminal, or its whole settings file
terminal awal                     as it came
```

![Konsol and its panel of colour schemes](img/terminal-konsol.png)

Built in: Kebun, Kebun Siang, Senja, Teratai, Fosfor (ours) and Campbell,
One Half Dark / Light, Solarized Dark / Light, Tango Dark / Light, Vintage,
Dracula, Gruvbox, Nord. The values of the latter come from their projects, under
the MIT licence unless noted: Microsoft's Windows Terminal (Campbell, Vintage, and its
versions of the next three), Son A. Pham (One Half), Ethan Schoonover
(Solarized), the Tango Desktop Project (public domain), Zeno Rocha and the
Dracula Theme contributors, Pavel Pertsev (Gruvbox), Sven Greb / Arctic Ice
Studio (Nord).

Settings are in `/disk/TERMINAL.CFG`, your schemes in `/disk/THEMES/*.SKM`:

```
name=Laut Malam
background=#0B1020
foreground=#D7E0F0
cursor=#7FD1FF
selection=#24406B
black=#10182C
red=#F2777A
...
bright white=#FFFFFF
```

The emoji are Twemoji (`/disk/FONTS/EMOJI.TTF`, CC BY 4.0).

## Programs

**C# (RustCLR).** `System.Console` works as on Linux: colours, cursor,
`ReadKey`, `ReadLine`, `CancelKeyPress`, `KeyAvailable`, redirection. Examples in
Pasar, with their sources in `marketplace/src/`: **Etalase Spectre**, **Etalase
Pretty**, **Etalase Razor**. On the device, `csc` builds a project with these
packages, too (`docs/csharp-compiler.md`). `bz new terminal-csharp my-app` makes a
project with Spectre.Console that runs on the PC and on the device.

**C.** `stdin` is the terminal: `fgets`, `scanf`, `getchar`; `termios.h`
(`tcgetattr` / `tcsetattr`, `cfmakeraw`) for single keys; `isatty`;
`ioctl(1, TIOCGWINSZ, &ws)` for the size.

**Zig.** `bz.readLine(&buf)`, `bz.terminalSize()`.

**Any language.** Syscall 86, `TTY_OP` ([docs/abi.md](abi.md)).

**Pipes and files.** `sort < names.txt`, `program | grep x > out.txt`,
`X=$(program)`: such a program sees no terminal, and one that asks
(`Console.IsOutputRedirected`, `isatty`) leaves the colours out.

A console program started from the Start menu opens in Konsol. A package says so
with `"type": "console"` in its `app.manifest`.

## A terminal in an app

```csharp
using Buitenzorg.App;
using Buitenzorg.UI;

var terminal = Terminal.Open(640, 400)!;       // needs the permission "system"
var view = new TerminalView { Terminal = terminal };
window.Content = view;                         // size, keys, mouse, touch: done
terminal.Run("ls /disk");
```

`Terminal` also has `Text`, `Selection`, `Folder`, `Title`, `Flags`,
`LastStatus`, `Copy()`, `Paste()`; `TerminalStyle` reads and changes how
terminals look. Dispose of a terminal to end what runs in it.

## Limits

- SSH sessions have no terminal of this kind yet: over SSH a line at a
  time, without full-screen programs.
- Programs built with bflat (native C#) print to it but cannot read from it.
- Letters that combine into others (Arabic, Indic scripts, ligatures) are drawn
  one by one; right-to-left text is not reordered.
