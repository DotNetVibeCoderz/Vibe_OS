# Packages (`.bzpkg`)

An app can be shipped as one package file instead of being baked into the disk
image. `bz pack` on your PC makes it; `bz install` on the device installs it.

## Make a package (host)

```text
myapp/
  app.manifest          id, name, type, version (the SDK manifest)
  package/              everything to ship (long names work: /disk is FAT with VFAT names)
    MYAPP.ELF           a native C# app (bflat), or MYAPP.DLL (managed), or MYAPP.SH
    MYAPP.BMP           assets
    MYAPP/Data/Level 1.map  sub-folders work too (up to 4 levels, 255 bytes in all)
```

Files in sub-folders of `package/` go to the same folders under `/disk`
(created on install); the entry may sit in one (`--entry MYAPP/MYAPP.SH`).
Removing or upgrading a package also removes the folders it left empty.

```powershell
dotnet run --project sdk/bz -- pack myapp -o MYAPP.BZP     # [--entry FILE] [--name NAME]
dotnet run --project sdk/bz -- inspect MYAPP.BZP           # list + verify every SHA-256
```

The package name is the last part of the manifest `id` (`local.my-app` ->
`my-app`; a-z 0-9 -, up to 23 characters). The **entry** — what starts when the
package name is typed — is `--entry`, else the first `.ELF`, `.DLL` or `.SH`.

## Install, run, remove (device)

Copy the file to `/disk` under an 8.3 name (`MYAPP.BZP`), e.g. with the deploy
service (`deploy on` + Magic App Generator's device panel), then:

```sh
bz info /disk/MYAPP.BZP       # manifest + files, every hash checked
bz install /disk/MYAPP.BZP    # files go to /disk, the install is recorded
my-app arg1 arg2              # or: run my-app
bz list                       # built-in registry + "installed from .bzpkg files"
bz install /disk/MYAPP.BZP    # a newer version: an upgrade (old files removed)
bz remove my-app              # deletes its files (its data stays)
bz remove my-app --data hapus # ... and its /disk/APPDATA folder
bz apps                       # what is installed: size, data, flags
```

Every image carries a sample, `/disk/HALOPKT.BZP` (`sdk/samples/halo-paket`).

### Removing apps

**Pengaturan > Aplikasi** lists the installed apps (name, category, version,
size, the data they keep in `/disk/APPDATA`, permissions). **Hapus** asks
first and offers to delete the app's data too; `bz remove` does the same
from the Terminal. The rules, enforced by the kernel (`pkg::uninstall`):

* **System apps** (Pengaturan, Berkas, Konsol, Task Manager, Studio, the
  App Store, ... -- `pkg::SYSTEM` and the SISTEM category) cannot be removed.
* A **preloaded** app is only marked removed: it leaves the Start menu, the
  mobile launchers and the search, and the App Store installs it again.
  A package installed from a file loses its files.
* The app's **running programs** are stopped first.
* Its data folder (`/disk/APPDATA/<name>`, and the old 8-letter one) is
  **kept unless asked** (`--data hapus` / the dialog's check box).

Apps read the list through `Buitenzorg.App.Packages` (`List`, `Install`,
`Remove(name, deleteData)`; `bz apps --raw` underneath, tab-separated).

**Safety rules:** the archive's own SHA-256 and every file's SHA-256 are
checked before anything is written; a name is any FAT long name without
`,` (a path: at most 4 of them, no `..`, 255 UTF-8 bytes); names are compared
without regard to case, as FAT does; an 8.3-shaped name is stored upper case,
a long name keeps its case; a file another package
owns, a system file (`USERS.CFG`, `PKGS.CFG`, `CLRHOST.ELF`, ...) or a file
already on `/disk` that is not from this package is refused; a package cannot
take the name of a built-in registry app.

Installed packages, and registry apps installed with `bz install NAME`, are
kept in `/disk/PKGS.CFG` and restored at boot. Packages from files show up in
the App Store list (`PKG_LIST`) too.

## Permissions

A package says what its programs need in `app.manifest`:

```json
"permissions": ["network", "audio"]
```

| id | allows |
|---|---|
| `network` | sockets, TCP, DNS (`Buitenzorg.Net`, UDP) |
| `audio` | playing sound, setting the volume |
| `devices` | GPIO, I2C, SPI, UART and LEDs (Raspberry Pi) |
| `system` | running shell commands (`Shell.Run`), changing settings, accounts, packages, stopping other programs |
| `filesystem.write` | writing anywhere (but see the sandbox below); without it a program writes only in `/ram` and in its own folder `/disk/APPDATA/<package name>` (and the older 8-letter `/disk/APPDATA/<NAME8>`) |
| `filesystem.read` | reading the user's files: other folders, other disks (`/usb0`, ...) |
| `gallery` | reading pictures, music and video (`.JPG`, `.PNG`, `.MP3`, `.FLA`, `.OGG`, `.MP4`, `.WEB`, ...) anywhere |
| `ai.llm`, `ai.vision`, `ai.genai` | reading model files (`.GGU`, `.GGUF`) |
| `microphone` | recording (`AUDIO_READ`) |
| `camera` | recorded and shown; nothing to guard yet |

`bz install` grants what the manifest asks for and says so
(`izin: network, audio`). Change it later on the device:

```sh
bz perm                     # every package and its permissions
bz perm mygame -network     # take one away
bz perm mygame +devices     # grant one
```

The broker works at the syscall boundary: a program of the package (and
anything it starts -- a child never gets more than its parent) that calls
something it was not granted gets the error `DENIED`, and the first refusal
is logged with the command that grants it
(`[perm] paket 'mygame' (pid 12) ditolak: butuh izin network -- izinkan: bz perm mygame +network`).
The system's own programs are not restricted. Drawing, input and clocks are
open to every program. A package's `.SH` entry runs in the shell with your
rights, like a command you type. Changes apply to programs started
afterwards.

### The file sandbox

Every package's programs live in a file sandbox (2026-12-20):

- **always readable**: `/ram`, the package's own data folder, the package's
  own files, and the runtime every program needs (`.DLL`, `.PDB`, `.ELF`,
  `.TTF`, `.OTF`, the folders `FONTS`, `ROSLYN`, `DOTNET`, `AVALONIA`, `ICONS`,
  `THEMES`, `SHELLS`); listing `/disk` (names only) and the mounts;
- **with a permission**: pictures / music / video (`gallery`), model files
  (`ai.*`), everything else the user keeps (`filesystem.read`);
- **never, whatever was granted**: another package's data folder, the
  system's secrets (`USERS.CFG`, `SSHHOST.KEY`, `WIFI.CFG`, `TRUST.CFG`,
  `RANDOM.SEE`, `DEPLOY.CFG`, `SHELL.CFG`, `SSHD.CFG`, histories and logs,
  `JOURNAL.SYS`, `CRASH/`), and writing runtime files -- a package with
  `filesystem.write` still cannot replace a system DLL.

Paths are normalised before the rules (`..`, `.`, `//`, trailing dots and
spaces), and a FAT short-name alias (`~1`) inside `/disk/APPDATA` is refused,
so a package cannot walk around them. A refused read is `DENIED` and logged
like any other refusal. Checked at every self-test boot from ring 3:
`CLRHOST.ELF --sandboxtest` runs under a package grant and 14 real file
operations must get the policy's answer -> `MILESTONE: APP SANDBOX OK`.

## A remote repository (`bz update`, `bz upgrade`)

Packages can come from a repository: a folder of `.bzpkg` files plus an
`INDEX.TXT`, served over HTTP -- by `bz` on a PC:

```powershell
bz pack myapp --depends mylib -o repo\MYAPP.BZP   # --depends: packages it needs
bz pack mylib -o repo\MYLIB.BZP
bz repo serve repo --port 8080                    # writes repo\INDEX.TXT, then serves
```

On the device:

```text
bz repo http://192.168.1.20:8080    # the PC (QEMU user networking: http://10.0.2.2:8080)
bz update                           # download the index: "2 paket ...", what can be upgraded
bz search                           # built-in, installed and repository packages
bz install myapp                    # "dependensi: mylib", then both are installed
bz upgrade                          # every installed package the index has newer
bz repo off                         # forget the repository
```

`INDEX.TXT` is `BZREPO 1`, then one line per package:
`name TAB version TAB file TAB sha256 TAB depends (a,b or -) TAB title`
(`bz repo index DIR` rewrites it). The device checks every download against
the index's SHA-256 *and* the archive's own hashes before installing it.
Dependencies are installed first, depth first; a cycle is an error.
Versions compare part by part, numerically where both parts are numbers
(`1.10` is newer than `1.9`).

**Publishing** (PC): `bz publish MYAPP.BZP --repo repo` copies it into the
repository folder as `myapp-1.2.bzpkg` and rewrites the index (a running
`bz repo serve repo` serves it at once). The same name + version again is
refused (`--force` replaces it); older versions stay next to it, and the
index offers the newest.

**Rollback** (device): every install keeps its archive in
`/disk/PKGHIST/<NAME>.BZP` and the one before as `.OLD`. `bz rollback myapp`
installs the previous version again; a second rollback goes forward again.
`bz remove` deletes the history too.

A repository's address is `http://` + an IPv4 address, or `https://` + a name.

Limits: one repository at a time; rollback keeps one version back; `bz remove`
does not remove dependencies. Tests: `MILESTONE: REPO OK`
(versions, index, dependency order, cycle, signed index) at every self-test boot;
`bz repo --selftest` (CI) and `bz repo --check` (smoke `[bzlink]`: update,
install with a dependency, upgrade 1.0 -> 1.1, a tampered package refused).

## Pasar: the store, and what a repository can offer

**Pasar** (`mpasar`, Start > Utilitas) shows what the repository has and what is
installed: apps, games, themes, wallpapers and language models, with their icons,
size, author, licence and permissions in plain words. It installs, updates,
removes (it asks, and offers to delete the data), and puts a theme or a wallpaper
to use. `mpasar NAME` opens an item. It works through these commands, which the
Terminal has too:

```text
bz repo resmi               # the project's own repository, on GitHub, with its key
bz update                   # the index and the icons
bz market [app|theme|wallpaper|model]
bz install kertas-sawah
bz apply kertas-sawah       # use an installed theme or wallpaper
bz install stories42m-q8    # a model: downloads in the background, then `ask` can use it
```

| kind | the package holds | `type` in app.manifest |
|---|---|---|
| app, game | a program | `desktop`, `game`, `console`, ... |
| theme | `package/THEMES/X.THM` ([themes](../assets/themes/README.md)) | `theme` |
| wallpaper | `package/WALLS/X.BMP`, 24-bit | `wallpaper` |
| model | nothing: an entry that points to a GGUF file | (`bz publish --model`) |

`category`, `author`, `license` and `description` of the manifest are shown in the
store; `icon.png` beside the manifest (square, 128 px is enough) is its picture.

**Offering something** needs a key (`bz keygen`) and a repository:

```powershell
bz pack mytheme --sign -o MYTHEME.BZP
bz publish MYTHEME.BZP --repo repo              # into a folder of your own
bz publish MYTHEME.BZP --to http://192.168.1.20:8080   # to somebody's repository
bz publish --model https://.../model.gguf --name tiny-id --title "..." --license MIT --repo repo
bz repo serve repo --sign --open                # yours: takes packages from anyone who signs them
bz repo serve repo --sign --accept KEYS.TXT     # ... or only from the keys listed (HEX NAME)
```

A name belongs to the key that published it first (`OWNERS.TXT` of the
repository), so nobody else can put out a "new version" of your package.

**The index is signed.** `--sign` writes `INDEX.SIG` next to `INDEX.TXT`. A device
remembers the key of the first signed index it gets from a repository -- or the
one given with `bz repo URL KEY`; `bz repo resmi` has it built in -- and from then
on refuses an index that is unsigned or signed by another key. The index holds the
SHA-256 of every package, icon and model, so this covers all of them, over plain
HTTP too.

The project's own repository is the folder `marketplace/` of the source tree.
`scripts/build-marketplace.sh` builds and signs it; a pull request with a folder in
`marketplace/src` is how to propose something for it.

A line of `INDEX.TXT` goes on after the title, for the store (older devices ignore
it): `kind TAB category TAB size TAB author TAB icon TAB permissions TAB license TAB
description`; the icon is `ICONS/X.PNG:sha256`, and `-` stands for "not given".

Limits: no ratings, reviews or payments; a wallpaper is an uncompressed BMP; a
model has to be a llama-style GGUF (F32, F16, Q8_0 or Q4_0).

## Signed packages

```
bz keygen                                   # once, on the PC: ~/.bz/signing.key + the public key
bz pack sdk/samples/halo-paket --sign       # the archive + an Ed25519 signature
bz inspect halo-paket.bzpkg                 # "signed by <key>: signature valid"
```

On the device:

```
bz trust add 8ba331ac...94ae budi           # trust a public key under a name
bz trust                                    # the trusted keys and the policy
bz trust require on                         # refuse unsigned / untrusted packages
bz install /disk/HALO.BZP                   # "ditandatangani 'budi' (terpercaya)"
```

A signature covers every byte of the archive, so a changed file, manifest or
signature is refused -- always, whatever the policy. Without `require on`,
unsigned packages and packages signed by an unknown key still install (`bz
install` says which it is); with it, only keys in `/disk/TRUST.CFG` are
accepted, also for `bz install NAME` from a repository and `bz rollback`.
`bz info FILE` shows the signer. Keep `signing.key` private
(`BZ_SIGNING_KEY` points `bz` at another file).

## Format, version 1

```text
"BZPK"  u16 version (1)  u16 file count  u32 manifest length
manifest: UTF-8 key=value lines (name, version, title, kind, category,
          author, license, description, permissions, formFactors, input,
          depends, entry)
per file: u8 name length, UTF-8 name or DIR/.../NAME path (<= 4 parts; 8.3 only before 2026-12-16), u32 size, 32-byte SHA-256, data
trailer:  32-byte SHA-256 of all bytes before it
```

Implementation: `kernel/bzkernel/src/bzpkg.rs` (device), `sdk/bz/Program.cs`
(`Pack`, `Inspect`).

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
