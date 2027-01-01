# Laporan Pengujian — Napkin Canvas v0.6.1 (`Buitenzorg OS`)

- **Tanggal**: 2027-01-02
- **Upstream**: `rassul-red/napkin-canvas` v0.6.1 (`rev d76f30e3`, `MIT`)
- **Binary ELF**: `NAPKIN.ELF` (`38,014,680` bytes · `36.25 MiB`, statis, x86_64)
- **Package**: `packages/Graphics/NapkinCanvas/napkin.bzpkg` (`38,205,269` bytes · `36.44 MiB`)
- **SHA-256**: `d754f70be23ff1e373801a8b0864f550a0fa2937d430a967633f9ca5280e26d1`

## 1. Uji di PC
Tidak ada: programnya ELF statis untuk Buitenzorg OS, jadi uji mandirinya hanya berjalan di dalam OS (bagian 2). Uji upstream sendiri tidak ikut dijalankan.

## 2. Uji di Buitenzorg OS, QEMU x86_64 (`7/7 PASSED`)
```text
$ bz install napkin
terpasang: napkin v0.6.1 (dari repo)
$ run napkin --selftest
ok   a page is written
ok   a page is drawn
ok   the picture is a PNG
ok   the fonts of the system are used
ok   a page becomes a PDF
ok   elements can be asked for
ok   a missing file is told
napkin: 7 of 7 checks passed
MILESTONE: NAPKIN OK
```

Lima tangkapan layar dari OS yang berjalan, diperiksa satu per satu:
1. [`01-board-dark.png`](screenshot/01-board-dark.png): papan dengan beberapa desain (gelap)
2. [`02-edit-dark.png`](screenshot/02-edit-dark.png): satu kartu terbuka untuk diubah: ukuran, jarak, huruf, dan teks (gelap)
3. [`03-board-light.png`](screenshot/03-board-light.png): papan yang sama (terang)
4. [`04-pdf-light.png`](screenshot/04-pdf-light.png): hasil ekspor PDF (terang)
5. [`05-agents-dark.png`](screenshot/05-agents-dark.png): agen koding di papan yang sama (gelap)

## 3. Dipakai di Buitenzorg OS
| Aksi | Hasil |
|---|---|
| Klik dua kali kartu | kartu membesar dan terbuka untuk diubah; klik sebuah elemen menampilkan ukuran, jarak, dan hurufnya |
| Catatan, lalu Ctrl+Z | catatan kembali hilang |
| Tombol salin, lalu tempel di catatan dan di Terminal | isi yang sama di keduanya |
| Open folder... | dialog folder Buitenzorg OS terbuka (Indonesia) |
| Ekspor PNG dan PDF | berkas terbuka di Buitenzorg OS, teks PDF terbaca |
| `napkin mcp` dari Ocb | kartu ditambah dan diberi nama oleh agen, papan menunjukkannya langsung |

## 4. Belum diuji
- Prosesor lain: paketnya hanya berisi program x86_64.
