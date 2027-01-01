# Panduan Pengguna / User Guide — Fcb

## Bahasa Indonesia

### Memulai
Buka **Fcb** dari Menu Mulai. Konsol terbuka dengan contoh perintah; ketik perintah berikutnya di jendela yang sama. Dari terminal mana pun: `fcb help` menampilkan semua perintah dan opsi (dalam bahasa Inggris).

### Perintah
| Perintah | Hasil |
|---|---|
| `fcb scrape URL --markdown` | Markdown satu halaman |
| `fcb scrape URL --format markdown,links` | JSON berisi Markdown dan tautan |
| `fcb scrape URL --include-tags article --exclude-tags nav` | hanya bagian yang dipilih |
| `fcb scrape URL --markdown > /disk/HALAMAN.MD` | simpan ke berkas |
| `fcb map URL --search kata --limit 50` | alamat situs yang memuat kata itu |
| `fcb crawl URL --limit 100 --out /disk/HASIL` | satu berkas per halaman |
| `fcb crawl URL --limit 100 --out /disk/HASIL --resume` | lanjutkan yang terhenti |
| `fcb serve` | API di `http://127.0.0.1:3002` |
| `fcb serve --host 0.0.0.0 --token RAHASIA` | API untuk komputer lain di jaringan |
| `fcb mcp` | server MCP di stdin/stdout |

`Ctrl+C` menghentikan perintah yang sedang berjalan.

### Untuk agen AI
Di `/disk/.config/opencode/opencode.json`, [Ocb](../../../Developer/Ocb) dapat memakai Fcb sebagai server MCP:
```json
{ "mcp": { "servers": { "fcb": { "type": "local", "command": ["fcb", "mcp"] } } } }
```

### Batasan
- JavaScript di halaman tidak dijalankan: situs yang isinya baru dibuat oleh skrip bisa tampak kosong.
- Situs yang hanya mendukung TLS 1.2 perlu `--tls12`. TLS-nya bawaan Blood dan belum diaudit; pakailah untuk halaman umum.
- `fcb login` membuka peramban, dan `fcb init` mencari alat AI yang tidak ada di Buitenzorg OS.
- Hasil PDF pindaian (tanpa teks) hanya lewat layanan awan.

## English

### Getting started
Open **Fcb** from the Start menu. The Terminal opens with examples; type the next command in the same window. `fcb help` lists every command and option.

### Commands
The table above holds the commands. `Ctrl+C` stops the one that runs. Output can go to a file (`> /disk/PAGE.MD`) or through a pipe.

### What leaves this computer
Pages are fetched from their sites directly. Web search, data providers, and pages that cannot be fetched from here use Firecrawl's cloud service. Private addresses are never sent. `export FIRECRAWL_CLOUD=off` turns all of it off.

### Limits
- Scripts on a page do not run, so a site that builds its text with JavaScript can come out empty.
- Sites with only TLS 1.2 need `--tls12`. The TLS code is Blood's own and unaudited; use it for public pages.
- Scanned PDFs without text are read by the cloud service only.
