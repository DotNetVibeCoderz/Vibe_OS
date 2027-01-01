# Ocb for Buitenzorg OS (`v0.1.0`)

**Agen koding untuk Konsol, dengan model pilihan Anda.**
Port dari **[DanielOu1208/ocb](https://github.com/DanielOu1208/ocb)** (`v0.1.0`, `MIT`), yaitu aplikasi terminal OpenCode yang ditulis ulang sebagai satu program kecil dalam bahasa Blood. Ocb tidak berafiliasi dengan OpenCode.

![Ocb](docs/screenshot/01-home-dark.png)

## Fitur Utama
- **Membaca, mengubah, dan mencari berkas**, serta menjalankan perintah shell Buitenzorg.
- **Sesi bertab** yang tersimpan; mode Build dan Plan; subagen; `@` untuk berkas dan `/` untuk perintah.
- **Penyedia model bebas**: Anthropic, OpenAI, Google, OpenRouter, DeepSeek, Z.AI, dan banyak lagi dengan kunci API, atau server model lokal.
- **Server MCP**, skill, agen, dan perintah buatan sendiri, dari `opencode.json` yang sama dengan OpenCode.
- **Tanpa layar**: `ocb run "..."` untuk sekali tanya atau untuk skrip.
- **34 tema**; bawaannya `blood`.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install ocb
cd /disk/PROYEK
ocb
ocb run "jelaskan isi folder ini"
ocb --selftest
```
Ketik `/connect` untuk memilih penyedia dan memasukkan kunci API. Antarmuka Ocb berbahasa Inggris seperti aslinya; model menjawab dalam bahasa yang Anda pakai.

> **Hati-hati.** Seperti OpenCode, Ocb menjalankan perintah dan mengubah berkas tanpa bertanya dulu, dan isi berkas yang dibacanya dikirim ke penyedia model. Cara membuatnya bertanya ada di [panduan](docs/user-guide.md#agar-ocb-bertanya-dulu).

**Butuh Buitenzorg OS versi 2027-01-02 atau lebih baru**; layanan OS yang dipakai aplikasi ini baru ada sejak versi itu.

Panduan: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Dibuat dengan Ocb di Buitenzorg OS
Keduanya ditulis, dikompilasi dengan `csc`, dan dijalankan di dalam Buitenzorg OS, tanpa PC lain.

| Aplikasi | Jenis | Gambar |
|---|---|---|
| **CUACA**: prakiraan cuaca dengan grafik suhu dan hujan (data contoh) | Desktop, SkiaSharp | [jendela](docs/made/01-cuaca-skiasharp.png) · [layar penuh](docs/made/02-cuaca-layar-penuh.png) |
| **PAPAN**: papan tugas kanban yang tersimpan sendiri | Desktop, Avalonia | [gelap](docs/made/03-papan-avalonia-gelap.png) · [terang](docs/made/04-papan-avalonia-terang.png) |

![CUACA, aplikasi SkiaSharp buatan Ocb](docs/made/01-cuaca-skiasharp.png)

Contoh TUI, Buitenzorg.UI, System.Drawing, dan Blazor dibuat dengan [DotCode](../DotCode#dibuat-dengan-dotcode-di-buitenzorg-os).

## Build dari Kode Sumber
```sh
python src/Common/blood-port/build.py src/Developer/Ocb
python src/Common/blood-port/pack.py src/Developer/Ocb
```
Cara kerjanya: [src/Common/blood-port](../../Common/blood-port).

## Lisensi & Atribusi
- `MIT`. Perintah untuk model, tema, dan banyak perilakunya berasal dari [OpenCode](https://github.com/anomalyco/opencode) (`MIT`).
- Lisensi upstream, pemberitahuan pihak ketiga, dan lisensi Blood ada di paket: `/disk/APPS/OCB/LICENSE.TXT`.
