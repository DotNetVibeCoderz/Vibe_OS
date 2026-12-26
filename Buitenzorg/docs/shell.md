# The shell and shell scripts

The desktop **Terminal** runs Buitenzorg's built-in shell (`bzsh`). It reads
like a small POSIX shell: pipes, redirection, variables, scripts and aliases,
over the OS's own commands plus a set of coreutils.

## Editing a command line

| Key | Does |
|---|---|
| ← / → | move the caret |
| Home / End, Ctrl+A / Ctrl+E | start / end of the line |
| Delete, Backspace | delete at / before the caret |
| Ctrl+U / Ctrl+K / Ctrl+W | delete to the start / to the end / the word before |
| ↑ / ↓ | command history (kept in `/disk/HISTORY.TXT`, 200 lines) |
| Tab | complete a command or a file name |
| Ctrl+L / Ctrl+C | clear the screen / drop the line |
| Ctrl+V, Shift+Insert, right click | paste the system clipboard; a line break in it runs the line |
| PageUp / PageDown, mouse wheel | scroll back |

## Command lines

```sh
ls /disk | grep -i elf | sort -r | head -n 3     # pipes
echo halo > /ram/A.TXT; cat < /ram/A.TXT >> /ram/B.TXT   # redirection
mkdir /ram/X && cp /ram/A.TXT /ram/X || echo gagal       # ; && ||
X=kebun; echo "nama: $X, status $?"                      # variables, $?
ls /disk/H*.ELF                                          # globs * ?
echo "$(ls /disk | wc -l) berkas, $(( 6 * 7 )) jawaban"  # $(cmd), $((math))
for f in $(ls /ram); do echo "- $f"; done                # $(...) splits into words
ls /disk | clip; paste                                   # the system clipboard
```

`$(command)` runs a command line and puts its output there (unquoted it splits
into words, quoted it stays one string; nesting works). `$((expr))` is integer
arithmetic: `+ - * / %`, comparisons `< <= > >= == !=` (1 or 0), `&& || !`,
parentheses, numbers and variables (`$X` or just `X`; unset = 0); dividing by
zero fails the command.

**Colours:** `echo -e '\e[32mhijau\e[0m biasa'` prints in green (single quotes
keep the backslashes; `-e` also knows `\n` and `\t`); what else the screen
understands is in [the terminal](terminal.md).

`sleep 5` waits (`0.5`, `2m`, `1h` work too); `sleep` alone puts the computer
to sleep. `Ctrl+C` ends a waiting command, and the script or loop it is in.

Quotes: `'...'` is literal, `"..."` expands `$NAME`, `${NAME}`, `$?`; `\`
escapes one character. `PATH` (default `/disk:/ram`), `PWD`, `HOME`, `USER` and
`SHELL` are built in; `env`/`set`/`export NAME=value`, `unset`.

**Coreutils:** `cat grep head tail wc sort uniq tee cp mv mkdir rmdir touch
find hexdump/xxd seq basename dirname true false env set export unset history
test [ clip paste`. **System:** `ps`, `top` (processes by CPU time, memory,
uptime), `free` (RAM, frames, kernel heap), `uptime`, `dmesg`, `df`, `lsusb`.
Everything else (`ls`, `rm`, `kill`, `run`, `bz`, `ipconfig`, `ping`,
`theme`, ...) is listed by `help`.

**Clipboard:** one text shared by the Terminal and every app (Ctrl+C / X / V
in text boxes and in Studio). `clip TEXT` or `... | clip` copies, `paste`
prints it, Ctrl+V pastes it on the command line.

## Tabs and jobs

**Tabs.** One Terminal window holds up to 8 sessions. Each has its own
history of output, input line, working directory and variables; the command
history is shared.

| Key / command | |
|---|---|
| Ctrl+T, `+`, `tab new` | a new tab |
| Ctrl+Tab / Ctrl+Shift+Tab, a click, `tab N` | next / previous tab, tab N |
| Ctrl+D on an empty line, `exit`, the ×, `tab close` | close the tab, and the program in front of it |
| `tab` | list the tabs |

**Jobs.** A program started from a tab (`run hello`, or just `hello`) is a
*job* of that tab, and what it prints appears in the tab.

| | |
|---|---|
| `run X` | foreground: the prompt waits until X ends; **Ctrl+C** ends it, **Ctrl+Z** lets it go on in the background |
| `run X &` | background: the prompt comes back at once (`[1] 1004`); the tab says `[1]  Selesai (kode 0)` when it ends |
| `jobs` | the tab's jobs, running or finished, with their exit codes |
| `fg [%N]` | wait for a running job again (the newest by default); it gets the keyboard back |
| `kill %N` | end job N |

A program in front reads what is typed (`Console.ReadLine`, `scanf`,
`bz.readLine`) and takes a file or another command's output: `sort < A.TXT`,
`ls | program`. A program that opens a window goes to the background by itself.
The self-test boot drives all of it with keystrokes
(`MILESTONE: TERMINAL TABS OK`).

**Konsol** (`run mkonsol`, Start > Utilitas) shows the same kind of terminals in
an app, with a panel for colours and letters. How a terminal looks, its keys and
what programs can do in it: [the terminal](terminal.md).

## Aliases and `which`

```sh
alias lsd='ls /disk'      # define
lsd | grep -c ELF         # the first word of each pipeline stage is replaced
alias                     # list;  unalias lsd  /  unalias -a
which lsd cat ls hello    # alias, built-in, script, package or program
```

## Scripts

A script is a text file ending in `.sh` (any case; a long name works too,
`backup-harian.sh`). Run
it with `sh FILE [args]`, `source FILE` / `. FILE`, or just by name: a path
(`/disk/BUILD.SH`, `./BUILD.SH`) or `build` when `BUILD.SH` is in a `$PATH`
folder.

```sh
# /disk/SALAM.SH -- greet every argument
if [ $# -eq 0 ]; then
    echo "pakai: salam NAMA..."
    exit 1
fi
for nama in $@; do
    echo "Halo, $nama!"
done
touch /ram/BUSY
while test -f /ram/BUSY; do
    echo "bekerja..."
    rm /ram/BUSY
done
```

* `$0`..`$9`, `$#`, `$@` (one word per argument, also inside `"$@"`).
* `if CMD; then ...; elif CMD; then ...; else ...; fi`,
  `for X in WORDS; do ...; done` (no `in`: the arguments),
  `while CMD; do ...; done`, `exit [N]`, `#` comments; statements on one line
  are separated by `;`.
* Conditions are commands; `test` / `[ ]` knows `-e -f -d PATH`, `-z -n STR`,
  `A = B`, `A != B`, `N -eq -ne -lt -le -gt -ge M`, `!`, `-a`, `-o`.
* **Functions:** `name() { ...; }` or `function name { ...; }`, on one
  line or several; called like a command with their own `$1`..`$9`, `$#`,
  `$@`; `return [N]` leaves one; recursion works (8 levels: functions and
  scripts share the nesting limit). `functions` lists them; `type NAME` tells
  a function from a command. Define your own in `/disk/PROFILE.SH`.

```sh
fakt() {
    if [ $1 -le 1 ]; then echo 1; return 0; fi
    echo $(( $1 * $(fakt $(( $1 - 1 ))) ))
}
fakt 5          # 120
```

* **`local NAME[=value]`** inside a function (or a script) gives the
  variable back its earlier value -- or removes it -- when the function
  returns.
* **`case WORD in pattern) ...;; esac`**: patterns use `*` and `?`, `a|b`
  lists alternatives, a quoted pattern is literal, `$X` in a pattern is
  expanded; the first match runs, `*)` catches the rest.
* **Here-documents:** `cat <<EOF` feeds the following lines, up to a line
  `EOF`, to the command's input; `$X`, `$(cmd)` and `$((..))` are expanded
  unless the delimiter is quoted (`<<'EOF'`); `<<-EOF` strips leading tabs.
  In scripts (several lines), not on a single typed line.

```sh
case $1 in
  start|mulai) echo memulai ;;
  *.TXT)       cat $1 ;;
  *)           echo "tidak dikenal: $1" ;;
esac

salam() {
    local NAMA=$1
    cat <<EOF
Halo $NAMA, sekarang $(date)
EOF
}
```

**Limits:** scripts run on the desktop's kernel task, so one run executes at
most 20,000 statements and a `while` loop at most 5,000 rounds; a runaway
script stops with a message instead of freezing the desktop. Scripts may call
scripts 8 levels deep.

## Archives

`arsip buat X.ZIP folder`, `arsip buka X.7Z`, `arsip daftar`, `arsip uji`,
and the familiar `zip`, `unzip`, `tar -czf/-xf/-tf`, `gzip`, `gunzip`, `xz`,
`7z a/x/l/t` and `unrar` work on zip, 7z, tar, tar.gz, tar.xz, gz, xz and
cab (tar.bz2, bz2 and RAR open only). They set `$?` like other commands.
See [archives.md](archives.md).

## Services, interfaces, remote desktop, startup apps

| Command | What it does |
|---|---|
| `layanan`, `layanan on\|off NAME` | list the services, or switch `ssh`, `vnc`, `rdp`, `deploy`, `firewall` |
| `antarmuka`, `antarmuka on\|off NAME` | list the I/O interfaces, or switch `jaringan`, `wifi`, `speaker`, `mikrofon`, `usb-disk`, `serial` |
| `vnc password "..."`, `vnc on\|off`, `rdp on\|off`, `remote` | remote desktop |
| `startup`, `startup add\|remove APP` | the apps that start after you reach the desktop |

All of these are remembered for the next boot. Pengaturan > Layanan has the
same switches. See [remote-desktop.md](remote-desktop.md).

## The startup profile

`/disk/PROFILE.SH` runs every time the Terminal starts — the place for your
aliases and variables:

```sh
alias ll='ls /disk'
alias h='history'
EDITOR=editor
```

Implementation: `kernel/bzkernel/src/shell.rs` (parsing, pipelines),
`bzsh.rs` (aliases, scripts, `which`), `coreutils.rs`, `terminal.rs` (line
editing, history, completion).

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
