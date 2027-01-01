# Panduan Pengguna / User Guide — DotCode

## Bahasa Indonesia

### Memulai
1. Tulis penyedia model dan kuncinya di `/disk/.dotcode/settings.json`, misalnya dengan Buitenzorg Studio:
   ```json
   {
     "model": "deepseek:deepseek-flash",
     "providers": {
       "deepseek": { "type": "deepseek", "apiKey": "KUNCI-ANDA" }
     }
   }
   ```
   Penyedia lain: `anthropic`, `openai`, `azure`, `gemini`, `ollama`, dan `openai-compatible` dengan `baseUrl`. Kunci tersimpan tanpa enkripsi di berkas itu.
2. Buka **DotCode** dari Menu Mulai, atau `cd` ke folder proyek lalu ketik `dotcode`.
3. Tulis permintaan Anda, lalu `Enter`.

### Tombol dan perintah
| Tombol / perintah | Fungsi |
|---|---|
| `Enter` | kirim |
| `Shift+Tab` | ganti mode izin: biasa, langsung terima perubahan berkas, rencana |
| `Esc` | hentikan pekerjaan yang sedang berjalan |
| `/` | daftar semua perintah |
| `@` | sebut berkas |
| `!` | jalankan perintah shell sendiri |
| `/model`, `/theme`, `/config` | ganti model, tema, setelan |
| `/clear`, `/resume` | sesi baru, lanjutkan sesi lama |
| `/exit` | keluar |

`dotcode -p "..."` bekerja sekali tanpa layar dan menolak yang tidak diizinkan; `dotcode --help` menampilkan pilihannya.

### Membuat program dengan DotCode
DotCode bisa menulis, membangun, dan memperbaiki program C# di perangkat ini. Contoh permintaan:

- "Buat program konsol dengan menu TUI untuk mencatat pengeluaran."
- "Buat aplikasi desktop Buitenzorg.UI untuk menghitung diskon."
- "Buat situs Blazor untuk daftar tugas di port 8080, lalu buka di Peramban."

Pembangunan pertama sebuah situs mengunduh ASP.NET Core dan memakan beberapa menit. Perangkat perlu memori minimal 2 GB.

### Batasan di Buitenzorg OS
- Perintah berjalan di shell Buitenzorg, bukan `bash`; Git, Node.js, dan Python belum ada.
- Alat `Browser` dan `Computer`, daemon penjadwal, serta ekstensi VS Code tidak tersedia.
- Pembaruan lewat Pasar: `bz update dotcode`, bukan `dotcode update`.

## English

### Getting started
Put a provider and its key into `/disk/.dotcode/settings.json` (see the example above), open **DotCode** from the Start menu or type `dotcode` in a project's folder, write what you want and press `Enter`. Keys are stored in that file without encryption.

### Keys
`Shift+Tab` changes the permission mode (ask, accept edits, plan), `Esc` stops the work, `/` lists every command, `@` names a file, `!` runs a command of your own, `/model`, `/theme` and `/config` change the settings. `dotcode -p "..."` answers once without a screen.

### Writing programs with DotCode
DotCode writes, builds and repairs C# programs on this device: console programs with a text interface, windows (Buitenzorg.UI, System.Drawing, SkiaSharp, Avalonia) and Blazor sites. The first build of a site downloads ASP.NET Core and takes several minutes; the device needs 2 GB of memory.

### Limits on Buitenzorg OS
- Commands run in Buitenzorg's shell, not in `bash`; there is no Git, Node.js or Python yet.
- The `Browser` and `Computer` tools, the scheduler daemon and the VS Code extension are not available.
- Updates come from the App Store: `bz update dotcode`.
