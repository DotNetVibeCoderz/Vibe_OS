# Arsip dan kompresi

Buitenzorg membuat dan membuka arsip sendiri, dari Terminal, Berkas (File
Manager), C#, dan skrip UI JavaScript, TypeScript, Python, serta C# script.
Semuanya memakai kode yang sama: modul arsip di `CLRHOST.ELF`
(`userland/clrhost/src/archive/`). Modul ini ditulis dalam Rust di atas
`alloc` + `miniz_oxide` dan tidak memakai alat luar.

| Format | Buat | Buka | Catatan |
|---|---|---|---|
| `.zip` | ya (deflate, store) | ya: store, deflate, bzip2, LZMA; zip64; nama UTF-8 dan CP437 | anggota terenkripsi didaftar, tidak dibuka |
| `.7z` | ya (satu folder LZMA solid) | ya: LZMA, LZMA2, deflate, bzip2, copy, BCJ x86, rantai coder, header terenkode | PPMd, BCJ2, AES didaftar, tidak dibuka |
| `.tar` | ya (ustar; PAX untuk nama panjang) | ya: ustar, nama panjang GNU, PAX | |
| `.tar.gz` / `.tgz` | ya | ya | |
| `.tar.xz` / `.txz` | ya | ya (LZMA2, BCJ x86, CRC32/CRC64) | |
| `.tar.bz2` / `.tbz` | tidak | ya | bzip2 hanya bisa dibuka |
| `.gz` `.xz` | ya (satu berkas) | ya | |
| `.bz2` | tidak | ya | |
| `.cab` | ya (MSZIP) | ya: store, MSZIP, LZX | Quantum didaftar, tidak dibuka |
| `.rar` | **tidak** | RAR 4 dan 5: semua anggota didaftar, yang **disimpan tanpa kompresi** bisa dibuka | kompresi RAR berpemilik (lisensinya melarang membuat kompresor yang kompatibel) |

Semua checksum (CRC32, CRC64, CRC blok) diperiksa saat membaca. Nama
anggota dibersihkan dulu (tanpa `..` atau path absolut), jadi arsip tidak
bisa menulis di luar folder tujuan.

## Terminal

```
arsip buat  ARSIP BERKAS|FOLDER... [-1..-9] [-t JENIS]   buat (jenis dari namanya)
arsip buka  ARSIP [FOLDER] [--timpa]                      buka
arsip daftar ARSIP                                        lihat isi
arsip uji   ARSIP                                         periksa tanpa menulis
```

Nama yang sudah dikenal juga bisa dipakai: `zip`, `unzip [-d DIR] [-o] [-l]`,
`tar -czf/-xf/-tf [-C DIR]`, `gzip`/`gunzip`, `xz`/`unxz`, `bunzip2`,
`7z a/x/l/t [-oDIR] [-y]`, `unrar x/l`.

- Tanpa tujuan, isi arsip dibuka ke folder bernama sama di sebelah arsip.
  Untuk `.gz`/`.xz`/`.bz2`, berkasnya ditaruh di sebelah arsip.
- Berkas yang sudah ada **dibiarkan**, kecuali dengan `--timpa` (atau
  `-o`/`-y`).
- `gzip` tidak menghapus berkas aslinya, dan `gunzip` tidak menghapus `.gz`-nya.
- Path mengikuti folder shell (`cd`). Tanda kutip menjaga spasi, dan glob
  bisa dipakai.
- Status keluar bisa dipakai dengan `&&`, `||`, `$?`: 0 berhasil, 1 galat,
  3 ada anggota yang tidak bisa dibuka.

## Berkas (File Manager)

Pilih berkas atau folder, lalu tekan **Kompres**. Jenis arsip mengikuti
akhiran namanya. Untuk membuka arsip, pilih arsipnya lalu tekan
**Ekstrak**, atau buka dengan Enter. Kedua perintah juga ada di menu klik
kanan.

## C#

```csharp
using Buitenzorg.IO.Compression;

Archive.Create("/disk/CADANGAN.ZIP", "/disk/Proyek");
var r = Archive.Extract("/disk/CADANGAN.ZIP", "/ram/X", overwrite: true);
foreach (var e in Archive.List("/disk/DATA.7Z")) Console.WriteLine(e.Name);
Archive.Test("/disk/DATA.7Z");
byte[] gz = Compressor.GZip(data);   byte[] asli = Compressor.Decompress(gz);
```

Galat dilempar sebagai `ArchiveException`. Di luar perangkat, misalnya
saat menjalankan `dotnet X.dll --selftest`, hanya zip, tar, tar.gz, dan gz
yang tersedia lewat .NET.

## Skrip

Skrip UI punya fungsi `arccreate`, `arcextract`, `arclist`, `arctest`, dan
`arcerror`. Di C# script namanya `Archive.Create/Extract/List/Test/Error`.
Detailnya ada di [archives.md](archives.md).

## Uji

Boot self-test mencetak `MILESTONE: ARCHIVE OK`. Uji ini mencakup round
trip semua format, enam arsip rujukan buatan 7-Zip, bsdtar, makecab,
Python, dan RAR 5, serta pengujian pada berkas sungguhan. Selain itu boot
mencetak `MILESTONE: ARCHIVE SHELL OK` untuk `zip`, `unzip`, dan
`arsip daftar`.
