# Panduan Pengguna / User Guide — Ocb

## Bahasa Indonesia

### Memulai
1. Buka **Ocb** dari Menu Mulai, atau `cd` ke folder proyek lalu ketik `ocb`.
2. Ketik `/connect`, pilih penyedia model, dan tempel kunci API-nya. Kunci disimpan tanpa enkripsi di `/disk/.local/share/ocb/auth.json`.
3. `/models` memilih model. Tulis permintaan Anda, lalu `Enter`.

### Tombol dan perintah
| Tombol / perintah | Fungsi |
|---|---|
| `Enter` | kirim |
| `Tab` | ganti agen: Build atau Plan (Plan tidak mengubah berkas) |
| `Esc` dua kali | hentikan pekerjaan yang sedang berjalan |
| `Ctrl+P` | daftar semua perintah |
| `@` | lampirkan berkas |
| `/new`, `/sessions` | sesi baru, daftar sesi |
| `/themes` | ganti tema |
| `Ctrl+C` | kosongkan ketikan, lalu keluar |

`ocb run --auto "..."` bekerja sekali tanpa layar. `ocb --help` menampilkan semua perintah.

### Agar Ocb bertanya dulu
Isi `/disk/.config/opencode/opencode.json`:
```json
{
  "permissions": [
    { "action": "shell", "resource": "*", "effect": "ask" },
    { "action": "edit", "resource": "*", "effect": "ask" }
  ]
}
```
Aturan ini membantu Anda melihat yang terjadi; ia bukan dinding pengaman.

### Batasan di Buitenzorg OS
- Perintah berjalan di shell Buitenzorg, bukan `bash`: `if`, `for`, fungsi, pipa, dan coreutils ada, tetapi tidak semua ciri `bash`.
- `/undo` dan tampilan perubahan memakai Git, yang belum ada di Buitenzorg OS. Pencarian teks memakai cara cadangan karena `rg` tidak ada.
- Plugin JavaScript memerlukan Node.js, yang tidak ada di Buitenzorg OS.

## English

### Getting started
Open **Ocb** from the Start menu, or `cd` into a project and type `ocb`. `/connect` adds a provider and its API key, `/models` chooses a model. Then write what you want and press `Enter`.

### Keys
`Tab` switches between Build and Plan, `Esc` twice stops the work, `Ctrl+P` lists every command, `@` attaches a file, `Ctrl+C` clears the line and then quits.

### Have it ask first
Out of the box Ocb runs commands and changes files without asking, as OpenCode does. The `opencode.json` above makes it ask.

### Limits on Buitenzorg OS
- Commands run in Buitenzorg's shell, not in `bash`.
- `/undo` and the view of changes need Git, which Buitenzorg OS does not have yet.
- JavaScript plugins need Node.js, which is not there.
