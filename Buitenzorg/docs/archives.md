# Archives and compression

Buitenzorg creates and opens archives itself: from the Terminal, from the
File Manager (Berkas), from C# and from UI scripts in JavaScript,
TypeScript, Python and C# script. All of them run the same code, the
archive module in `CLRHOST.ELF` (`userland/clrhost/src/archive/`), written
in Rust on `alloc` + `miniz_oxide`, with no external tools.

| Format | Create | Open | Notes |
|---|---|---|---|
| `.zip` | yes (deflate, store) | yes: store, deflate, bzip2, LZMA; zip64; UTF-8 and CP437 names | encrypted members are listed, not opened |
| `.7z` | yes (one solid LZMA folder) | yes: LZMA, LZMA2, deflate, bzip2, copy, BCJ x86, coder chains, encoded headers, empty files and folders | PPMd, BCJ2 and AES are listed, not opened |
| `.tar` | yes (ustar; PAX for long names) | yes: ustar, GNU long names, PAX | |
| `.tar.gz` / `.tgz` | yes | yes (multi-member gzip) | |
| `.tar.xz` / `.txz` | yes (LZMA2, CRC64) | yes (LZMA2, BCJ x86, CRC32/CRC64, several streams) | |
| `.tar.bz2` / `.tbz` | no | yes | bzip2 is decode-only |
| `.gz` `.xz` | yes (one file) | yes | |
| `.bz2` | no | yes | |
| `.cab` | yes (MSZIP) | yes: store, MSZIP, LZX (window 15-21) | Quantum is listed, not opened |
| `.rar` | **no** | RAR 4 and RAR 5: list everything, open members **stored without compression** | RAR's compression is proprietary (its licence forbids writing compatible compressors, so we do not reimplement it) |

Every checksum the format has (CRC32, CRC64, block CRCs) is verified when
reading. Member names are cleaned before writing (no `..`, no absolute
paths), so an archive cannot write outside the destination folder.

## Terminal

```
arsip buat  ARSIP BERKAS|FOLDER... [-1..-9] [-t FORMAT]   create (format from the name)
arsip buka  ARSIP [FOLDER] [--timpa]                       extract
arsip daftar ARSIP                                         list
arsip uji   ARSIP                                          decode everything, write nothing
```

`archive` is an alias of `arsip`; `create/extract/list/test` and
`c/x/l/t` work as well. Familiar names are mapped onto it:

```
zip FOTO.ZIP Liburan            unzip FOTO.ZIP [-d DIR] [-o] [-l] [-t]
tar -czf KODE.TGZ src           tar -xf KODE.TGZ [-C DIR]      tar -tf KODE.TGZ
gzip CATATAN.TXT                gunzip CATATAN.TXT.gz          xz / unxz / bunzip2
7z a ARSIP.7Z folder [-mx9]     7z x ARSIP.7Z [-oDIR] [-y]     7z l / 7z t
unrar x X.RAR [DIR]             unrar l X.RAR
```

- Without a destination, `arsip buka X.ZIP` extracts into the folder `X`
  next to the archive; `.gz` / `.xz` / `.bz2` put the file next to it.
- Existing files are **kept** unless `--timpa` (or `-o` / `-y`) is given;
  the summary says how many were skipped. `tar -x` and `gunzip` overwrite,
  as on Linux.
- `gzip` keeps the original (as `gzip -k`), and `gunzip` keeps the `.gz`.
- Paths are relative to the shell's folder (`cd`), quotes keep spaces, and
  globs work (`zip semua.zip *.TXT`).
- The exit status works with `&&`, `||`, `$?` and scripts: 0 = done,
  1 = error, 3 = some members could not be opened.

The shell starts `CLRHOST.ELF --archive ...` and waits for it, so a large
archive blocks the Terminal tab until it finishes.

## File Manager

Select a file or folder and press **Kompres**: the name decides the format
(`.zip .7z .tar.gz .tar.xz .tar .cab`). Select an archive and press
**Ekstrak**, or open it (Enter / double-click): it is extracted next to
itself. Both are also in the right-click menu.

## C#

`Buitenzorg.IO.Compression` in `BZAPP.DLL`:

```csharp
using Buitenzorg.IO.Compression;

Archive.Create("/disk/CADANGAN.ZIP", "/disk/Proyek", "/disk/NOTE.TXT");
Archive.Create("/disk/KODE.TAR.XZ", new[] { "/disk/src" }, level: 9);
ArchiveResult r = Archive.Extract("/disk/CADANGAN.ZIP", "/ram/X", overwrite: true);
foreach (ArchiveEntry e in Archive.List("/disk/DATA.7Z", out ArchiveFormat f))
    Console.WriteLine($"{e.Name} {e.Size} {e.Method} {(e.CanExtract ? "" : e.Note)}");
Archive.Test("/disk/DATA.7Z");                 // throws ArchiveException when damaged

byte[] gz = Compressor.GZip(data);             // also Compressor.Xz
byte[] back = Compressor.Decompress(gz);       // gzip, xz or bzip2
```

Errors are `ArchiveException` with a message in Indonesian.
`Archive.IsNative` is true on Buitenzorg. Off the device
(`dotnet X.dll --selftest`), zip, tar, tar.gz and gz work through .NET on
the simulated file system; the other formats throw.

The natives behind it (`ArcCreate`, `ArcExtract`, `ArcList`, `ArcTest`,
`ArcPack`, `ArcUnpack`, `ArcTake`, `ArcError`) are in
`userland/clrhost/src/archapi.rs`.

## JavaScript, TypeScript, Python, C# script

UI scripts (`run FILE`) have:

| Function | Result |
|---|---|
| `arccreate(archive, source, ... [, level])` | 1 / 0 |
| `arcextract(archive [, dest [, overwrite]])` | files written, or -1 |
| `arclist(archive)` | lines of `name<TAB>size` (folders end in `/`) |
| `arctest(archive)` | 1 / 0 |
| `arcerror()` | why the last call failed |

```js
if (!arccreate("/ram/HASIL.ZIP", "/disk/Proyek")) print(arcerror());
print(arcextract("/ram/HASIL.ZIP", "/ram/BUKA") + " berkas");
```

In C# script the same functions are `Archive.Create`, `Archive.Extract`,
`Archive.List`, `Archive.Test` and `Archive.Error`. The console
interpreter (`script js FILE`, inside the kernel) has no archive functions;
shell scripts (`.SH`) call the commands above.

## Tests

- `arsip selftest` (part of the self-test boot) prints
  `MILESTONE: ARCHIVE OK`. It covers:
  - every writable format, round-tripped in memory;
  - six reference archives made by 7-Zip, bsdtar, makecab, Python and a
    RAR 5 writer (`userland/clrhost/testdata/archive`, regenerated by
    `scripts/make-archive-fixtures.py`), with their CRCs checked;
  - create, extract and the keep-existing rule on real files.
- `MILESTONE: ARCHIVE SHELL OK` runs `zip`, `unzip -o -d` and
  `arsip daftar` on files with spaces in their names, joined by `&&`.
- The File Manager's self-test clicks Kompres and extracts the result.
- On the development PC, the module was checked against 7-Zip, bsdtar,
  Python `zipfile`, `tarfile`, `gzip` and `lzma`, and Windows `expand.exe`,
  in both directions. That included 150 members of archives made by those
  tools and 464 files from real Windows cabinets (LZX, up to 131 MB).
