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
ls /disk/H*.ELF /disk/*/[A-C]?.TXT                       # globs * ? [a-z]
cd /ram && for f in *.TXT; do wc -l "$f"; done | sort    # a block in a line
echo "$(ls /disk | wc -l) berkas, $(( 6 * 7 )) jawaban"  # $(cmd), $((math))
for f in $(ls /ram); do echo "- $f"; done                # $(...) splits into words
ls /disk | clip; paste                                   # the system clipboard
```

`$(command)` runs a command line and puts its output there; nesting works.
Unquoted, it and `$NAME` split into words, quoted they stay one string. What it
sets, and the folder it goes to, are its own; `X=$(command)` ends as the command
did. `` `command` `` is the same. `$((expr))` is integer
arithmetic with the operators of C (`+ - * / %`, `**`, `<< >> & | ^ ~`,
comparisons (1 or 0), `&& || !`, `a ? b : c`, `=`, `+=`, `++`), parentheses,
numbers (also `0x1F`) and variables (`$X` or just `X`; unset = 0); dividing by
zero fails the command. `((expr))` is a command that succeeds when the result is
not 0.

**Colours:** `echo -e '\e[32mhijau\e[0m biasa'` prints in green (single quotes
keep the backslashes; `-e` also knows `\n` and `\t`); what else the screen
understands is in [the terminal](terminal.md).

`sleep 5` waits (`0.5`, `2m`, `1h` work too); `sleep` alone puts the computer
to sleep. `Ctrl+C` ends a waiting command, and the script or loop it is in.

Quotes: `'...'` is literal, `"..."` expands `$NAME`, `${NAME}`, `$?`; `\`
escapes one character, and at the end of a line joins the next one to it.
`$$` is the shell's number, `$!` that of the last program in the background.
`NAME=value COMMAND` sets a variable for this command only. `~` is `$HOME`. `PATH` (default `/disk:/ram`), `PWD`, `HOME`, `USER` and
`SHELL` are built in; `env`/`set`/`export NAME=value`, `unset`.

**Coreutils:** `cat grep egrep fgrep sed head tail wc sort uniq cut tr tee cp mv
mkdir rmdir touch find xargs awk diff cmp stat du realpath mktemp nl tac rev base64
sha256sum less more printf date hexdump/xxd seq basename dirname true false env
set export unset history test [ clip paste`. **System:** `ps`, `top` (processes by CPU time, memory,
uptime), `free` (RAM, frames, kernel heap), `uptime`, `dmesg`, `df`, `lsusb`.
Everything else (`ls`, `rm`, `kill`, `run`, `bz`, `ipconfig`, `ping`,
`theme`, ...) is listed by `help`.

The options that scripts use most are there: `rm -rf`, `mkdir -p`, `cp -r`,
`ls -la`, `head -5`, `tail -n +3`, `find DIR -name '*.CS' -type f`,
`date +%F`, `sh -c '...'`, `command -v NAME`.

* **`grep`** searches for regular expressions, with `-E` in the extended
  notation and with `-F` for plain text: `grep -rn --include='*.CS' 'class [A-Z]' .`
  Also `-i -v -w -x -o -c -l -L -q -m N -A N -B N -C N`.
* **`sed`** knows `s/A/B/gip`, `y`, `d`, `p`, `q`, `n`, `=`, `a`, `i`, `c`,
  blocks, lines (`3`, `$`, `/A/`, `2,5`, `/A/,/B/`, `!`), `-n`, `-E` and `-i`.
  It has no hold space.
* **`awk`** has patterns, ranges, `BEGIN` and `END`, fields, arrays, `if`,
  `while`, `for`, `printf`, `print > FILE` and the usual functions (`split`,
  `sub`, `gsub`, `match`, `substr`, `sprintf`...), with `-F`, `-v` and `-f`:
  `awk -F, 'NR > 1 { s += $2 } END { print s }' STOK.CSV`. No functions of your
  own, `getline` or `system`.
* **`diff`** compares files, and folders with `-r`: `-u`, `-U N`, `-q`, `-i`,
  `-b`, `-w`, `-N`.
* **`2> FILE`** takes the errors: what a command of the shell says when it
  fails, what `echo ... >&2` prints, and what a .NET or a ported program writes
  to its error stream. The file is made in any case. Without it errors are shown
  and do not get into `$(...)`, a pipe or `> FILE`; `2>&1` sends them there.
  **`/dev/null`** takes any output.
* **Names from the disk**: it keeps short names in capitals (`A.TXT`) and does
  not mind how they are typed. So that scripts work as they are, `*.txt` gives
  `a.txt`, and `${F%.txt}` and `case $F in *.txt)` also fit A.TXT.
* **`/tmp`** is another name of `/ram`.
* `exec COMMAND` runs it and ends the script. `set -e` ends a script at the
  first command that fails (not one in a condition, before `&&` / `||`, or after
  `!`). `trap` and `umask` are accepted, but do nothing.
* `timeout 30 COMMAND` ends a program that takes longer (`$?` is 124);
  `time COMMAND` says how long it took; `nohup`, `eval` and `wait [PID]` are
  there too.
* `mv` replaces a file that has the new name already (`mv -n` does not).

**`curl`** is the real one (HTTP, HTTPS, WebSocket; `curl --help`), on images
that have Peramban: `curl -o /ram/A.HTM https://example.com/`.

**`open`** (also `xdg-open`, so that ported programs find it) shows something in
the app for it: a web address in Peramban, a folder in Files, a document or
picture by the end of its name, a program with its arguments. What it starts
goes on when the terminal closes. A program opened by its file starts in the
folder of that file: `open /disk/PROYEK/SITUS/bin/SITUS.dll`.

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
| `(cd X; A; B) &`, `A > FILE 2>&1 &` | shell commands in the background, too: a shell beside this one with its own folder and variables. A program's output goes into the file while it runs; `$!`, `wait` and `kill` know it |
| `jobs` | the tab's jobs, running or finished, with their exit codes |
| `fg [%N]` | wait for a running job again (the newest by default); it gets the keyboard back |
| `kill %N` | end job N; `kill PID…` ends programs by number, `pkill NAME` and `killall NAME` by name, `pgrep NAME` finds their numbers |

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
  `for ((i = 0; i < 3; i++)); do ...; done`, `while CMD; do ...; done`, `until`,
  `break [N]`, `continue [N]`, `exit [N]`, `shift [N]`, `set -- A B`, `#`
  comments; statements on one line are separated by `;`.
* Conditions are commands, `! CMD` turns one around; `test` / `[ ]` knows
  `-e -f -d -s PATH`, `-z -n STR`, `A = B`, `A != B`, `N -eq -ne -lt -le -gt -ge M`,
  `!`, `-a`, `-o`. `[[ ]]` also takes `&&`, `||`, `( )`, `<`, `>`, patterns
  (`[[ $X == *.md ]]`) and regular expressions (`[[ $X =~ ^[0-9]+$ ]]`), and
  needs no quotes around variables.
* A block may stand wherever a command does, with pipes and redirections of its
  own: `{ a; b; } > FILE`, `done < FILE`, `cmd | while read -r line; do ...; done`.
  `( cd x; cmd )` runs apart: its folder, variables and `exit` do not touch the
  rest. Variables that are set in a pipe stay (as in zsh).
* `read [-r] [-p TEXT] NAME...` reads a line of the input, or what is typed, and
  splits it at `$IFS`; it fails when there are no more. `<<< TEXT` gives a
  command one line as input.
* `${X:-text}` (also `:=`, `:+`, `:?`; without `:` only when unset), `${#X}`
  (length), `${X#pat}` `${X##pat}` `${X%pat}` `${X%%pat}` (cut from the front or
  the end), `${X/pat/new}` `${X//pat/new}`, `${X:2:3}`, `${X^^}` `${X,,}`.
* `{a,b}` and `{1..9}` make several words: `mkdir -p src/{ui,core}`.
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
  lists alternatives, `[a-z]` a set; what is quoted is literal, `$X` in a pattern is
  expanded; the first match runs, `*)` catches the rest.
* **Here-documents:** `cat <<EOF` feeds the following lines, up to a line
  `EOF`, to the command's input; `$X`, `$(cmd)` and `$((..))` are expanded
  unless the delimiter is quoted (`<<'EOF'`); `<<-EOF` strips leading tabs.
  In scripts and programs' command lines of several lines, not on a single typed
  line.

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
