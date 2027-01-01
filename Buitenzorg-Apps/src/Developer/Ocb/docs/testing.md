# Laporan Pengujian — Ocb v0.1.0 (`Buitenzorg OS`)

- **Tanggal**: 2027-01-02
- **Upstream**: `DanielOu1208/ocb` v0.1.0 (`rev e74da805`, `MIT`)
- **Binary ELF**: `OCB.ELF` (`25,068,776` bytes · `23.91 MiB`, statis, x86_64)
- **Package**: `packages/Developer/Ocb/ocb.bzpkg` (`25,291,559` bytes · `24.12 MiB`)
- **SHA-256**: `2e62172ae227bcba7ff9eae733f7d5e16261858a8d169ab0c78249910d73e316`

## 1. Uji di PC
Tidak ada: programnya ELF statis untuk Buitenzorg OS, jadi uji mandirinya hanya berjalan di dalam OS (bagian 2). Uji upstream sendiri tidak ikut dijalankan.

## 2. Uji di Buitenzorg OS, QEMU x86_64 (`15/15 PASSED`)
```text
$ bz install ocb
terpasang: ocb v0.1.0 (dari repo)
$ run ocb --selftest
ok   edit a file's text
ok   an edit that does not fit says why
ok   a patch changes a line
ok   a setting is added to opencode.json
ok   a web page becomes Markdown
ok   tools for a model
ok   a command runs
ok   a pipe runs
ok   grep and sed
ok   a file is written and read
ok   a command sees the file
ok   the folder is gone again
ok   arguments
ok   help
ok   the version
ocb: 15 of 15 checks passed
MILESTONE: OCB OK
```

Lima tangkapan layar dari OS yang berjalan, diperiksa satu per satu:
1. [`01-home-dark.png`](screenshot/01-home-dark.png): layar awal
2. [`02-agent-dark.png`](screenshot/02-agent-dark.png): agen bekerja di sebuah proyek
3. [`03-report-dark-id.png`](screenshot/03-report-dark-id.png): laporan agen dalam bahasa Indonesia
4. [`04-napkin-dark-id.png`](screenshot/04-napkin-dark-id.png): agen menambah kartu di papan Napkin Canvas lewat MCP
5. [`05-agent-light-en.png`](screenshot/05-agent-light-en.png): agen bekerja, tema terang, Inggris

## 3. Dipakai di Buitenzorg OS
| Aksi | Hasil |
|---|---|
| Percakapan dengan model lewat HTTPS (DeepSeek) | jawaban mengalir, alat dipanggil, sesi tersimpan |
| Membuat program desktop SkiaSharp (CUACA) | ditulis, dibangun dengan `csc`, dijalankan ([gambar](made/01-cuaca-skiasharp.png)) |
| Membuat program desktop Avalonia (PAPAN) | ditulis, dibangun, dijalankan; terang dan gelap ([gambar](made/03-papan-avalonia-gelap.png)) |
| Menambah satuan Rankine ke proyek yang sudah ada | kode dan uji ditambah, 11 uji proyek lulus |
| `ocb mcp add napkin -- napkin mcp` | tersambung; kartu baru muncul di papan yang sedang terbuka dalam 11,5 detik |
| `ocb run` tanpa layar | tugas selesai dan hasilnya tercetak |

## 4. Belum diuji
- Penyedia model lain selain DeepSeek: pengaturannya sama dengan upstream, tetapi tidak dicoba di sini.
- Prosesor lain: paketnya hanya berisi program x86_64.
