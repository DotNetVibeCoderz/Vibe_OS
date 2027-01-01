# DotCode for Buitenzorg OS (`v0.9.1`)

**Agen koding untuk Konsol, dengan model pilihan Anda, dalam bahasa Indonesia atau Inggris.**
Port dari **[DotCode](https://github.com/DotNetVibeCoderz/Vibe_Dev/tree/main/DotCode)** (`v0.9.1`, `MIT`) buatan Gravicode Studios, dipimpin Kang Fadhil.

![DotCode](docs/screenshot/01-home-dark-id.png)

## Fitur Utama
- **Membaca, mengubah, dan mencari berkas**, serta menjalankan perintah shell Buitenzorg.
- **Bertanya dulu** sebelum mengubah berkas atau menjalankan perintah yang berisiko; ada mode rencana yang tidak mengubah apa pun.
- **Membuat program di perangkat ini juga**: DotCode tahu cara memakai `csc`, jadi ia bisa menulis dan membangun program konsol, desktop (Buitenzorg.UI, System.Drawing, SkiaSharp, Avalonia), dan situs Blazor tanpa PC lain.
- **Penyedia model bebas**: Anthropic, OpenAI, Azure, Gemini, DeepSeek, Ollama, dan server yang kompatibel dengan OpenAI.
- **Sesi tersimpan**, subagen, skill, hook, perintah buatan sendiri, dan server MCP.
- **Tanpa layar**: `dotcode -p "..."` untuk sekali tanya atau untuk skrip.
- **Bahasa dan tema**: antarmuka mengikuti bahasa desktop; tema terang, gelap, dan lainnya lewat `/theme`.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install dotcode
cd /disk/PROYEK
dotcode
dotcode -p "jelaskan isi folder ini"
dotcode --selftest
```
Isi kunci API sekali di `/disk/.dotcode/settings.json`; contohnya ada di [panduan](docs/user-guide.md#memulai).

> Isi berkas yang dibaca DotCode dikirim ke penyedia model yang Anda pilih. Periksa perintah sebelum menyetujuinya.

**Butuh Buitenzorg OS versi 2027-01-02 atau lebih baru**; layanan OS yang dipakai aplikasi ini baru ada sejak versi itu.

Panduan: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Dibuat dengan DotCode di Buitenzorg OS
Semuanya ditulis, dikompilasi dengan `csc`, dan dijalankan di dalam Buitenzorg OS, tanpa PC lain.

| Aplikasi | Jenis | Gambar |
|---|---|---|
| **KEBUN**: catatan tanaman dan jadwal siram | Konsol dengan TUI | [lihat](docs/made/01-kebun-tui.png) |
| **TABUNG**: catatan tabungan dengan grafik | Desktop, Buitenzorg.UI | [lihat](docs/made/02-tabung-buitenzorg-ui.png) |
| **JAM**: jam analog dengan palet warna | Desktop, System.Drawing | [lihat](docs/made/03-jam-system-drawing.png) |
| **RESEP**: buku resep dengan pencarian, favorit, dan takaran porsi | Web, Blazor | [daftar](docs/made/04-resep-blazor.png) · [rincian](docs/made/05-resep-blazor-rinci.png) · [gelap](docs/made/06-resep-blazor-gelap.png) |

![RESEP, situs Blazor buatan DotCode](docs/made/04-resep-blazor.png)

Dua jenis lainnya, SkiaSharp dan Avalonia, dibuat dengan [Ocb](../Ocb#dibuat-dengan-ocb-di-buitenzorg-os).

## Build dari Kode Sumber
```sh
python src/Common/dotnet-port/build.py src/Developer/DotCode
```
Cara kerjanya: [src/Common/dotnet-port](../../Common/dotnet-port).

## Lisensi & Atribusi
- `MIT`, hak cipta Gravicode Studios. DotCode adalah proyek mandiri yang terinspirasi oleh perilaku Claude Code yang terdokumentasi; ia tidak berafiliasi dengan Anthropic.
- Lisensi upstream dan paket NuGet yang ikut ada di `LICENSE.TXT` di dalam paket.
