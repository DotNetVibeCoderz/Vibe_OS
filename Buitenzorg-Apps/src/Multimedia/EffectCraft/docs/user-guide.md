# Panduan Pengguna / User Guide — EffectCraft

## Bahasa Indonesia

### Memulai
Buka **EffectCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run effectcraft
run effectcraft --open /disk/DOCS/EFFECT.ECPROJ
```
Aplikasi membuka Kota Hujan. Klik **Putar** atau tekan `Spasi`; putaran pertama mengisi bingkai (bilah hijau), putaran berikutnya lancar. Atas: gambar. Bawah: linimasa; setiap baris adalah satu layer.

### Karya pertama
1. **Berkas → Kosong**.
2. **Pustaka → Latar**, pilih misalnya *Aurora*.
3. Pilih alat **Teks**, klik di gambar, lalu ketik. `Esc` selesai.
4. **Pustaka → Teks**, pilih *Huruf naik*.
5. **Efek → Pendar**, lalu atur di panel **Efek**.
6. **Komposisi → Ekspor video → MP4**.

### Memberi kunci
- Di panel **Layer**, tekan **◆ Posisi** untuk memasang kunci di waktu ini.
- Pindahkan kepala putar, lalu geser layernya: kunci kedua terpasang sendiri.
- **Layer → Haluskan** membuat gerak mulai dan berhenti dengan lembut.
- ◆ berarti ada kunci tepat di waktu ini, ◇ berarti ada kunci di waktu lain, (f) berarti nilainya dari ekspresi.

### Linimasa
- Klik atau seret penggaris untuk memindahkan kepala putar.
- Seret balok untuk menggeser layer, seret ujungnya untuk memotong.
- Seret kunci pada baris di bawah layer terpilih untuk mengubah waktunya.
- Titik di depan nama menyembunyikan layer, gembok menguncinya.

### Gambar
- Klik untuk memilih, seret untuk memindahkan, `Shift`+klik untuk memilih lebih dari satu.
- Seret sudut untuk skala dan titik bulat untuk memutar.
- `Ctrl`+seret menggeser pandangan, roda mouse untuk zoom.
- Alat **Masker** menggambar elips di atas layer terpilih: hanya bagian itu yang terlihat.

### Berkas sendiri
**Berkas → Buka** menerima gambar, video, suara, SVG, Lottie, dan `.ecproj`. Gambar, video, dan suara masuk sebagai layer baru.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Buka berkas; 11 titik mulai; `.ecproj`; MP4, GIF, WebM, PNG, Lottie |
| Beranda | Tujuh alat, layer baru, Putar, Undo/Redo |
| Layer | Urutan, waktu, belah, duplikat, tengah, haluskan, pra-komposisi |
| Efek | Sepuluh efek populer; pustaka teks, gerak, transisi, latar |
| Tampilan | Zoom, lompat ke kunci, empat bagian panel, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `Spasi` | Putar / berhenti |
| `←` `→` `↑` `↓` | Geser layer terpilih; tanpa pilihan: pindah bingkai |
| `,` / `.` | Bingkai sebelum / sesudah |
| `J` / `K` | Kunci sebelum / sesudah |
| `V T R O P M` | Alat pilih, teks, kotak, elips, pena, masker |
| `[` / `]` / `S` | Mulai di sini / akhiri di sini / belah |
| `Enter` | Ketik di layer teks |
| `D` / `X` | Duplikat / hapus |
| `+` / `-` / `F` | Zoom / pas layar |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Semua digambar oleh CPU: adegan berat perlu beberapa ratus milidetik per bingkai, jadi putaran pertama tersendat.
- Video diekspor pada 50% ukuran komposisi kecuali dipilih lain di panel Komposisi; GIF pada setengahnya.
- Kurva, gradasi, garis masker, dan ekspresi belum bisa disunting di sini.
- Lottie yang diekspor hanya memuat yang dikenal format itu; efek piksel seperti hujan tidak ikut.

## English

### Getting started
Open **EffectCraft** from the Start Menu, or run `run effectcraft` in the console; `--open <file>` opens a file.
The app opens Rain City. Click **Play** or press `Space`; the first round fills the frames (green bar), the next ones run smoothly. Top: the picture. Bottom: the timeline; each row is a layer.

### A first piece
1. **File → Empty**.
2. **Library → Backgrounds**, pick *Aurora* for example.
3. Pick the **Text** tool, click on the picture and type. `Esc` ends.
4. **Library → Text**, pick *Fade up*.
5. **Effects → Glow**, then set it in the **Effects** panel.
6. **Composition → Export video → MP4**.

### Keyframes
- In the **Layer** panel press **◆ Position** to set a key at this time.
- Move the playhead and drag the layer: the second key is set by itself.
- **Layer → Easy ease** makes the movement start and stop softly.
- ◆ means a key right at this time, ◇ a key at another time, (f) a value that comes from an expression.

### Timeline
- Click or drag the ruler to move the playhead.
- Drag a bar to move a layer, drag its end to trim it.
- Drag a key on the rows below the selected layer to change its time.
- The dot before a name hides the layer, the padlock locks it.

### Picture
- Click to select, drag to move, `Shift`+click to select more.
- Drag a corner to scale and the round dot to rotate.
- `Ctrl`+drag moves the view, the mouse wheel zooms.
- The **Mask** tool draws an ellipse over the selected layer: only that part shows.

### Your own files
**File → Open** takes pictures, video, sound, SVG, Lottie and `.ecproj`. Pictures, video and sound become new layers.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Open a file; 11 starting points; `.ecproj`; MP4, GIF, WebM, PNG, Lottie |
| Home | Seven tools, new layers, Play, Undo/Redo |
| Layer | Order, time, split, duplicate, center, easy ease, precompose |
| Effects | Ten popular effects; libraries of text, motion, transitions, backdrops |
| View | Zoom, jump to keys, four panel sections, screen size |

### Keys
| Key | Function |
|---|---|
| `Spasi` | Play / stop |
| `←` `→` `↑` `↓` | Nudge the selection; without one: change frame |
| `,` / `.` | Previous / next frame |
| `J` / `K` | Previous / next key |
| `V T R O P M` | Select, text, rectangle, ellipse, pen, mask |
| `[` / `]` / `S` | Start here / end here / split |
| `Enter` | Type into the text layer |
| `D` / `X` | Duplicate / delete |
| `+` / `-` / `F` | Zoom / fit |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Close |

Use lower-case letters for the letter keys.

### Limits
- Everything is drawn by the CPU: heavy scenes need a few hundred milliseconds per frame, so the first round stutters.
- Video is exported at 50% of the composition's size unless the Composition panel says otherwise; GIF at half of that.
- Curves, gradients, mask outlines and expressions cannot be edited here yet.
- An exported Lottie file holds only what that format knows; pixel effects such as rain are left out.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas>` | Buka berkas / open a file |
| `--export <berkas.mp4\|.webm\|.mov\|.gif\|.wav\|.png\|.json\|.ecproj>` | Ekspor lalu keluar / export and exit |
| `--start <rain\|demo\|lower-third\|title-card\|logo-reveal\|kinetic-type\|social-square\|vertical-story\|slideshow\|text-orbit-3d\|empty>` | Titik mulai / starting point |
| `--time <detik/seconds>`, `--play 1` | Waktu, langsung putar / time, start playing |
| `--layer <nama/name>`, `--fx <nama efek/effect>` | Pilih layer, pasang efek / select a layer, apply an effect |
| `--section <layer\|effects\|library\|comp>` | Bagian panel / panel section |
| `--shelf <text\|motion\|transitions\|backgrounds\|…>` | Rak pustaka / library shelf |
| `--ribbon-tab <0..4>`, `--drawer` | Tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 23 uji otomatis / 23 automatic checks |
