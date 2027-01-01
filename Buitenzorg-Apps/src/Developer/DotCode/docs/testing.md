# Laporan Pengujian — DotCode v0.9.1 (`Buitenzorg OS`)

- **Tanggal**: 2027-01-02
- **Upstream**: `DotNetVibeCoderz/Vibe_Dev` DotCode v0.9.1 (`rev 44e8fadf`, `MIT`)
- **Program**: .NET, sama di x86_64, aarch64, dan riscv64
- **Package**: `packages/Developer/DotCode/dotcode.bzpkg` (`3,002,555` bytes · `2.86 MiB`)
- **SHA-256**: `3b01f6b07aa3e91cbbdceead4911653bfe59d5d41a2834dff56eacee35f6af31`

## 1. Uji di PC (`13/13 PASSED`)
Program yang sama dijalankan dengan .NET 10 di Windows: `--selftest` 13 dari 13, `MILESTONE: DOTCODE OK`.

## 2. Uji di Buitenzorg OS, QEMU x86_64 (`13/13 PASSED`)
```text
$ bz install dotcode
terpasang: dotcode v0.9.1 (dari repo)
$ run dotcode --selftest
ok   a shell is found
ok   a file is written
ok   a file is edited
ok   a command runs and its exit code comes back
ok   a command changes the folder
ok   text is searched
ok   files are found
ok   a file is read
ok   the answer
ok   the session is kept
ok   without a yes nothing is deleted
ok   rules for commands
ok   two languages
dotcode: 13 of 13 checks passed
MILESTONE: DOTCODE OK
```

Lima tangkapan layar dari OS yang berjalan, diperiksa satu per satu:
1. [`01-home-dark-id.png`](screenshot/01-home-dark-id.png): layar awal (gelap, Indonesia)
2. [`02-permission-dark-id.png`](screenshot/02-permission-dark-id.png): meminta izin sebelum mengubah berkas (gelap, Indonesia)
3. [`03-diff-dark-id.png`](screenshot/03-diff-dark-id.png): perubahan ditampilkan baris demi baris (gelap, Indonesia)
4. [`04-home-light-en.png`](screenshot/04-home-light-en.png): layar awal (terang, Inggris)
5. [`05-permission-light-en.png`](screenshot/05-permission-light-en.png): permintaan izin (terang, Inggris)

## 3. Dipakai di Buitenzorg OS
| Aksi | Hasil |
|---|---|
| Percakapan dengan model lewat HTTPS (DeepSeek) | jawaban mengalir, alat dipanggil, sesi tersimpan |
| Permintaan izin | perintah dan perubahan berkas menunggu jawaban, lalu dijalankan setelah disetujui; penolakan dicek oleh uji mandiri |
| Membuat program konsol dengan uji (SUHU) | ditulis, dibangun dengan `csc`, 7 dari 7 ujinya lulus |
| Membuat KEBUN (TUI), TABUNG (Buitenzorg.UI), JAM (System.Drawing) | dibangun dan dijalankan ([gambar](made)) |
| Membuat situs Blazor (RESEP) | berjalan di perangkat, dipakai di Peramban: cari, favorit, takaran porsi, tema ([gambar](made/04-resep-blazor.png)) |

## 4. Belum diuji
- Penyedia model lain selain DeepSeek: pengaturannya sama dengan upstream, tetapi tidak dicoba di sini.
- Perangkat ARM64 dan RISC-V sungguhan; uji di atas memakai QEMU x86_64.
