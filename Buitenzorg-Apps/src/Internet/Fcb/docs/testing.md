# Laporan Pengujian — Fcb v0.6.0 (`Buitenzorg OS`)

- **Tanggal**: 2027-01-02
- **Upstream**: `firecrawl/firecrawl-blood` v0.6.0 (`rev ef95ed56`, `AGPL-3.0`)
- **Binary ELF**: `FCB.ELF` (`21,967,128` bytes · `20.95 MiB`, statis, x86_64)
- **Package**: `packages/Internet/Fcb/fcb.bzpkg` (`22,163,811` bytes · `21.14 MiB`)
- **SHA-256**: `e4fae2d10f844f9572a3cebabf991acbeec20cf556e6c4ada7230630a293d40d`

## 1. Uji di PC
Tidak ada: programnya ELF statis untuk Buitenzorg OS, jadi uji mandirinya hanya berjalan di dalam OS (bagian 2). Uji upstream sendiri tidak ikut dijalankan.

## 2. Uji di Buitenzorg OS, QEMU x86_64 (`13/13 PASSED`)
```text
$ bz install fcb
terpasang: fcb v0.6.0 (dari repo)
$ run fcb --selftest
ok   heading and link
ok   list
ok   table
ok   button in a heading is left out
ok   file name of a page
ok   address in Unicode
ok   scope of a crawl
ok   metadata addresses stay out of reach
ok   arguments
ok   JSON
ok   file is written and read
ok   certificate authorities
ok   welcome in both languages
fcb: 13 of 13 checks passed
MILESTONE: FCB OK
```

Lima tangkapan layar dari OS yang berjalan, diperiksa satu per satu:
1. [`01-scrape-dark-id.png`](screenshot/01-scrape-dark-id.png): artikel Wikipedia menjadi Markdown (gelap, Indonesia)
2. [`02-crawl-dark-id.png`](screenshot/02-crawl-dark-id.png): situs latihan dirayapi ke satu folder (gelap, Indonesia)
3. [`03-welcome-dark-id.png`](screenshot/03-welcome-dark-id.png): sambutan dari Menu Mulai (gelap, Indonesia)
4. [`04-serve-dark-id.png`](screenshot/04-serve-dark-id.png): API Firecrawl v2 di port 3002 menjawab `curl` (gelap, Indonesia)
5. [`05-welcome-light-en.png`](screenshot/05-welcome-light-en.png): sambutan yang sama (terang, Inggris)

## 3. Dipakai di Buitenzorg OS
| Aksi | Hasil |
|---|---|
| `fcb scrape` satu halaman Wikipedia lewat HTTPS | Markdown tersimpan ke berkas, 3,9 detik |
| `fcb map https://quotes.toscrape.com --limit 15` | JSON daftar alamat |
| `fcb crawl https://quotes.toscrape.com --limit 12 --out ...` | 12 halaman dalam 2,61 detik, 0 galat, satu berkas per halaman |
| `fcb crawl ... --resume` di folder yang sudah selesai | "1 pages are there, and 0 more are known"; tidak mengambil ulang |
| `fcb serve --token uji` lalu `curl` | halaman dikembalikan dengan token; tanpa token dijawab 401 |
| `fcb mcp` (masukan JSON-RPC lewat pipe) | `initialize`, daftar alat, dan `firecrawl_scrape` menjawab |
| `ocb mcp add fcb -- fcb mcp` | Ocb memakai Fcb sebagai server MCP |

## 4. Belum diuji
- Layanan awan Firecrawl (`search`, `find-tools`, `data`): butuh akun, tidak dicoba.
- Prosesor lain: paketnya hanya berisi program x86_64.
