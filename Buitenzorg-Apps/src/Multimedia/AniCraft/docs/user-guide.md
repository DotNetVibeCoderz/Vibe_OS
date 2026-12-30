# Panduan Pengguna / User Guide — AniCraft

## Bahasa Indonesia

### Memulai
Buka **AniCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run anicraft
run anicraft --open /disk/DOCS/ANIMASI.ANICRAFT
```
Aplikasi membuka adegan layang-layang. Klik **Putar** atau tekan `Spasi`. Atas: panggung. Bawah: linimasa; setiap baris adalah satu layer, titik adalah kunci, dan ungu adalah gerak di antara dua kunci.

### Animasi pertama
1. **Berkas → Kosong**, lalu pilih **Oval** dan seret di panggung.
2. Pilih gambarnya, lalu **Layer → Jadi simbol**.
3. Klik frame 24 di linimasa, lalu **Animasi → Kunci**.
4. Geser gambarnya ke tempat lain.
5. Klik frame 1, lalu **Animasi → Klasik**, dan pilih laju di panel **Gerak**.
6. Tekan `Spasi`.

### Linimasa
- Klik atau seret untuk memindahkan kepala putar.
- Seret sebuah kunci untuk mengubah waktunya.
- Titik di depan nama layer menyembunyikan layer, gembok menguncinya.

### Panggung
- Klik gambar untuk memilih, seret untuk memindahkan, `Shift`+klik untuk memilih lebih dari satu.
- Seret sudut untuk skala dan titik bulat di atas untuk memutar.
- Seret area kosong untuk menggeser pandangan, roda mouse untuk zoom.
- Teks yang terpilih bisa langsung diketik ulang.

### Gerak antar-kunci
**Klasik** menggerakkan simbol. **Bentuk** mengubah gambar mentah menjadi gambar lain. **Gerak** mencatat setiap perubahan posisi sebagai kunci sendiri.

### Suara
Buka berkas WAV, OGG, atau MP3 lewat **Berkas → Buka**. Suaranya masuk ke layer baru mulai dari kepala putar.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Buka berkas; contoh dan templat; `.anicraft`; tujuh ekspor |
| Beranda | Putar, sembilan alat, salin/tempel/gandakan/hapus, Undo/Redo |
| Animasi | Kunci, kunci kosong, tambah/kurangi frame, gerak antar-kunci, bayangan, ulang |
| Layer | Layer baru, urutan, masker, susunan, simbol, kamera, pustaka |
| Tampilan | Zoom, enam bagian panel, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `Spasi` | Putar / berhenti |
| `←` `→` `Home` `End` | Pindah frame; menggeser objek terpilih |
| `K` / `W` | Kunci / gerak klasik |
| `V R O S N P B E T` | Alat |
| `I` | Bayangan frame |
| `D` / `X` | Gandakan / hapus |
| `+` / `-` / `F` | Zoom / pas layar |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- GIF dan WebP dari Ribbon diekspor pada 40% ukuran panggung, lembar sprite pada 20%.
- Saat mengekspor, aplikasi tidak merespons sampai selesai.
- Impor dan ekspor video belum didukung.
- Lottie yang dibuka lagi menahan bentuk di dalam grup pada frame pertamanya; simpan `.anicraft` untuk menyunting lagi.

## English

### Getting started
Open **AniCraft** from the Start Menu, or run `run anicraft` in the console; `--open <file>` opens a file.
The app opens a scene with a kite. Click **Play** or press `Space`. Top: the stage. Bottom: the timeline; each row is a layer, a dot is a keyframe, and purple is the movement between two keyframes.

### A first animation
1. **File → Empty**, then pick **Oval** and drag on the stage.
2. Select the artwork, then **Layer → To symbol**.
3. Click frame 24 on the timeline, then **Animate → Keyframe**.
4. Drag the artwork to another place.
5. Click frame 1, then **Animate → Classic**, and pick an easing in the **Motion** panel.
6. Press `Space`.

### Timeline
- Click or drag to move the playhead.
- Drag a keyframe to change its time.
- The dot before a layer's name hides the layer, the padlock locks it.

### Stage
- Click artwork to select it, drag to move it, `Shift`+click to select more.
- Drag a corner to scale and the round dot above to rotate.
- Drag empty space to move the view, use the mouse wheel to zoom.
- Selected text can be typed over.

### Tweens
**Classic** moves symbols. **Shape** turns one raw drawing into another. **Motion** records each change of position as its own key.

### Sound
Open a WAV, OGG or MP3 file with **File → Open**. The sound goes onto a new layer from the playhead on.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Open a file; examples and templates; `.anicraft`; seven exports |
| Home | Play, nine tools, copy/paste/duplicate/delete, Undo/Redo |
| Animate | Keyframe, blank key, add/remove frames, tweens, onion skin, loop |
| Layer | New layer, order, mask, arrange, symbols, camera, library |
| View | Zoom, six panel sections, screen size |

### Keys
| Key | Function |
|---|---|
| `Spasi` | Play / stop |
| `←` `→` `Home` `End` | Change frame; nudge the selection |
| `K` / `W` | Keyframe / classic tween |
| `V R O S N P B E T` | Tools |
| `I` | Onion skin |
| `D` / `X` | Duplicate / delete |
| `+` / `-` / `F` | Zoom / fit |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Close |

Use lower-case letters for the letter keys.

### Limits
- GIF and WebP from the Ribbon are exported at 40% of the stage size, sprite sheets at 20%.
- The app does not respond while it exports.
- Video import and export are not supported yet.
- A Lottie file that is opened again holds shapes inside groups at their first frame; keep the `.anicraft` file for editing.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas>` | Buka berkas / open a file |
| `--export <berkas.gif\|.json\|.html\|.svg\|.png\|.anicraft>` | Ekspor lalu keluar / export and exit |
| `--start <kite\|demo\|arm\|empty\|storyboard\|character-turnaround\|lip-sync>` | Contoh / example |
| `--frame <1..n>`, `--play 1` | Frame, langsung putar / frame, start playing |
| `--section <object\|motion\|layers\|style\|stage\|library>` | Bagian panel / panel section |
| `--tool`, `--layer`, `--pick 1`, `--onion 1` | Alat, layer, pilih isinya, bayangan / tool, layer, select its artwork, onion skin |
| `--ribbon-tab <0..4>`, `--drawer` | Tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 18 uji otomatis / 18 automatic checks |
