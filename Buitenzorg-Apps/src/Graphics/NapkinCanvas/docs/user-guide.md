# Panduan Pengguna / User Guide — Napkin Canvas

## Bahasa Indonesia

### Memulai
1. Buka **Napkin Canvas** dari Menu Mulai.
2. **Open the example deck** membuka contoh. **New board…** membuat folder baru, **Open folder…** membuka folder yang berisi berkas `.html`.
3. Ubah berkasnya dengan editor atau agen apa pun. Kartunya digambar ulang begitu berkas disimpan.

Satu berkas adalah satu kartu, 1920×1080 kecuali berkasnya menyebut ukuran lain: `<meta name="canvas-viewport" content="1080x1350">`. Gaya, huruf, dan gambar ditautkan dengan jalur relatif. JavaScript tidak dijalankan dan tidak ada yang dimuat dari internet.

### Bergerak di papan
| Masukan | Fungsi |
|---|---|
| `Spasi` + seret, atau seret dengan tombol tengah | geser papan |
| `Ctrl` + roda | zum di penunjuk |
| `Shift+1` / `Shift+2` / `Shift+0` | tampilkan semua / pilihan / 100% |
| `Ctrl+T` / `Ctrl+W` / `Ctrl+Tab` | buka papan / tutup tab / tab berikutnya |

### Alat
`V` pilih · `H` tangan · `A` area · `N` catatan · `M` spidol · `T` teks · `I` ide · `C` panah antarkartu · `P` pena · `S` bentuk · `E` penghapus · `Delete` hapus pilihan · `Ctrl+Z` urungkan · `Ctrl+E` ekspor PDF · `Ctrl+Shift+L` gelap atau terang.

Klik dua kali kartu untuk mengubah isinya: klik sebuah elemen, lalu ganti teks atau gayanya. `Esc` kembali ke papan.

### Bekerja dengan agen
Papan yang terbuka dapat dipakai agen lewat MCP dengan perintah `napkin mcp`. Untuk Ocb:
```sh
ocb mcp add napkin -- napkin mcp
```
Server papan hanya mendengarkan di komputer ini (`127.0.0.1:4318`).

### Batasan di Buitenzorg OS
- Prosesor yang menggambar, bukan kartu grafis. Papan yang besar bergerak lebih lambat daripada di macOS.
- Papan klip sistem berisi teks. Gambar dan kartu dapat disalin antarpapan di dalam Napkin Canvas, tidak ke aplikasi lain.
- HEIC dan AVIF tidak dapat ditampilkan.
- Pembaruan lewat App Store atau `bz update napkin`, bukan `napkin update`.

## English

### Getting started
1. Open **Napkin Canvas** from the Start menu.
2. **Open the example deck** opens an example. **New board…** makes a folder, **Open folder…** opens one that holds `.html` files.
3. Change the files with any editor or agent. A card is drawn again as soon as its file is saved.

One file is one card, 1920×1080 unless the file names another size: `<meta name="canvas-viewport" content="1080x1350">`. Link styles, fonts and pictures by relative paths. No JavaScript runs and nothing is loaded from the web.

### Moving around
| Input | What it does |
|---|---|
| `Space` and drag, or drag with the middle button | move the board |
| `Ctrl` and the wheel | zoom at the pointer |
| `Shift+1` / `Shift+2` / `Shift+0` | show everything / the selection / 100% |
| `Ctrl+T` / `Ctrl+W` / `Ctrl+Tab` | open a board / close the tab / next tab |

### Tools
`V` select · `H` hand · `A` area · `N` note · `M` marker · `T` text · `I` idea · `C` arrow between cards · `P` pen · `S` shape · `E` eraser · `Delete` delete the selection · `Ctrl+Z` undo · `Ctrl+E` export a PDF · `Ctrl+Shift+L` dark or light.

Double-click a card to change what is in it: click an element, then change its text or style. `Esc` leads back to the board.

### Working with an agent
Agents use the open board over MCP, with the command `napkin mcp`. For Ocb: `ocb mcp add napkin -- napkin mcp`. The board's server listens on this computer only (`127.0.0.1:4318`).

### Limits on Buitenzorg OS
- The processor draws, not the graphics card. A large board moves more slowly than on macOS.
- The system's clipboard holds text. Pictures and cards can be copied between boards inside Napkin Canvas, not to other apps.
- HEIC and AVIF pictures are not shown.
- Updates come from the App Store or `bz update napkin`, not from `napkin update`.
