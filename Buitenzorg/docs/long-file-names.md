# Long file names (VFAT)

*Indonesian: [long-file-names.id.md](long-file-names.id.md)*

Since 2026-12-15 every FAT volume Buitenzorg mounts (`/disk`, `/ram`, USB
sticks, the Pi's SD card) takes **long file names**: up to 255 characters per
name, with spaces, several dots, mixed case and any Unicode letter. Folders
nest as deep as a path allows (1024 bytes).

```sh
mkdir "/disk/Proyek Saya"
echo halo > "/disk/Proyek Saya/Catatan Harian Pertama.txt"
ls "/disk/Proyek Saya"
cat "/disk/proyek saya/catatan harian pertama.TXT"   # case does not matter
```

![Long names in the Terminal, on a disk Windows-style tools wrote to](img/long-names-terminal.png)

## How it is stored

The format is the one Windows, Linux, macOS and cameras use (VFAT), so a USB
stick or an SD card moves between Buitenzorg and other systems with its names
intact.

- **Long-name slots.** A name that does not fit 8.3 gets a
  run of long-name slots in front of its ordinary entry: 13 UTF-16 characters
  per slot, each carrying a checksum of the short name.
- **Short name.** The entry itself gets a generated short name, the way
  Windows makes them: `Catatan Harian Pertama.txt` becomes `CATATA~1.TXT`, and
  the next one `CATATA~2.TXT`. Old 8.3-only programs can still open the file
  by that name.
- **8.3 names stay as before.** A name that fits 8.3 (`batang.txt`,
  `BATANG.TXT`) is one short entry, listed in upper case. That holds even when
  another tool marked it lower case, with the NT bits or with a long name that
  only differs in case; the boot images' own files carry such long names. This
  is Linux's `shortname=win95` behaviour, and it keeps every program that
  filters listings by `.ELF`, `.TTF` or `.BMP` working.
- **Matching ignores case.** Names are compared with Unicode lower-casing, and
  a path may use either the long or the short name.
- **Not allowed in a name:** control characters, `" * / : < > ? \ |`, and a
  dot or a space at the end. The same rules as Windows.

Creating, renaming, moving and deleting stay one journaled transaction
(`JOURNAL.SYS`), long-name slots included. A rename that only changes case
(`MiXeD CaSe.TxT` to `mixed case.txt`) is written anew.

## For programs

| Path | What changed |
|---|---|
| Every path syscall | Paths are **UTF-8**, at most `PATH_MAX` = 1024 bytes. Before, the limit was 255 bytes, read as Latin-1. |
| **`FS_LIST_LONG` (81)** | Lists a folder with whole names (see [abi.md](abi.md)). `FS_LIST` keeps its 23-byte names for old programs. |
| Managed apps (RustCLR) | `System.IO.Directory/File` and `Buitenzorg.App.Files` see the long names. clrhost asks `FS_LIST_LONG` and falls back to `FS_LIST` on an older kernel. `Files.IsValidName` follows the rules above. |
| Shell | Quoted words keep their spaces in every command, the old one-line commands (`ls`, `cat`, `rm`, ...) included. |
| Files app, Studio | New files and folders take long names. |

Since 2026-12-16 the last 8.3 rules are gone too:

- **Package archives** (`.bzpkg`) hold long names.
- **`$PATH` scripts** may have long names (`backup-harian.sh`, found as
  `backup-harian`).
- **A package's data folder** is `/disk/APPDATA/<package name>`. The old
  8-letter folder stays writable, so data saved there before is still the
  package's own.
- **clrhost** loads a referenced assembly from `<dir>/<Assembly.Name>.dll`
  first, then `ASMMAP.TXT`'s mapping, then the 8.3 names the images were
  built with.

## Tests

- **`MILESTONE: LONG NAMES OK`** runs on every kernel's self-test boot (x86 on
  `/ram`, ARM64 and RISC-V on `/disk`). It covers:
  - names with spaces, dots, mixed case, Latin-1 and Arabic;
  - an 8.3 name in lower case, stored and listed as `README.TXT`;
  - a 255-character name; a 256-character one and invalid names are refused;
  - `~1`/`~2` short names, and look-up in another case or by the short name;
  - overwrite, a case-only rename, a move, renaming a folder, and a deep path;
  - deleting everything, then reusing the freed slots.
- **Interoperability** was checked against the independent `fatfs` crate,
  both ways. A file `fatfs` wrote under a long name in a long-named folder is
  listed and read by the kernel. A folder and file the kernel wrote are read
  back by `fatfs` with their long names and `CATATA~1.TXT`.

*Buitenzorg OS is made by Gravicode Studios, led by Kang Fadhil.*
