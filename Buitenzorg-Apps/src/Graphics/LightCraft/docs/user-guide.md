# Panduan Pengguna / User Guide — LightCraft

## Bahasa Indonesia

### Memulai
Buka **LightCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run lightcraft
run lightcraft --open /disk/DOCS/FOTO.JPG
```
Tiga foto contoh langsung dimuat. Pilih bagian di panel kanan (Cahaya, Warna, Kurva, …), lalu seret penggesernya. **Otomatis** memberi titik awal yang baik.

### Foto sendiri
Simpan foto di `/disk/DOCS` atau `/disk/PICTURES`, lalu pilih **Berkas → Buka**. Foto baru muncul di strip film. Klik bintang pada gambar kecilnya untuk memberi nilai.

### Mouse
- Seret penggeser; dekat nilai bawaan ia menempel.
- **Kurva**: klik untuk menambah titik, seret untuk memindahkannya. **Hapus titik** membuang titik terpilih, atau seluruh kurva kalau tidak ada yang terpilih.
- **Grading**: seret di dalam roda warna; arah menentukan rona, jarak menentukan saturasi.
- Roda mouse memperbesar foto; seret untuk menggesernya.
- Klik kanan menampilkan foto sebelum disunting.

### Masker
Pilih alat di bagian **Masker**, lalu seret di foto: **Gradien** dari efek penuh ke tanpa efek, **Radial** dari pusat ke luar, **Kuas** untuk menyapu (tahan `Shift` untuk menghapus). **Warna** memilih semua warna yang mirip dengan yang diklik. Setelah itu atur penggeser masker. **Warnai** menampilkan daerah masker dengan warna merah.

### Potong
**Alat → Potong** menampilkan bingkai. Seret sudut, sisi, atau isinya, dan pilih rasio di panel. **Luruskan** memutar foto dan menjaga bingkai tetap di dalamnya.

### Preset
Klik preset untuk memasangnya, lalu atur **Kekuatan preset**. Preset berikutnya menggantikan yang sebelumnya.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Buka berkas; ekspor JPEG, PNG, TIFF 16 bit, setelan; pindah foto |
| Beranda | Otomatis, hitam putih, reset, salin/tempel setelan, enam preset, Undo/Redo |
| Kembangkan | Sepuluh bagian panel; keseimbangan putih otomatis atau bawaan |
| Alat | Potong, putar, cermin, empat alat masker, hapus noda |
| Tampilan | Zoom, sebelum/sesudah, layar belah, peringatan terpotong, strip film, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `A` | Setel otomatis |
| `B` | Sebelum / sesudah |
| `\` | Layar belah |
| `C` | Potong |
| `0`–`5` | Nilai bintang |
| `+` / `-` / `F` | Zoom / pas layar |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Foto yang sisi panjangnya di atas 6000 piksel diperkecil saat dibuka.
- Ekspor dari Ribbon ditulis ke `/disk/DOCS` dengan nama foto dan menimpa ekspor sebelumnya. Aplikasi berhenti merespons sampai ekspor selesai.
- HEIC, JPEG XL, dan AVIF belum didukung. Pemilihan subjek atau langit dengan AI tidak tersedia.

## English

### Getting started
Open **LightCraft** from the Start Menu, or run `run lightcraft` in the console; `--open <file>` opens a file.
Three demo photos load by themselves. Pick a section in the panel on the right (Light, Color, Curve, …) and drag its sliders. **Auto** gives a good starting point.

### Your own photos
Put photos in `/disk/DOCS` or `/disk/PICTURES` and choose **File → Open**. New photos appear in the filmstrip. Click the stars on a small picture to rate it.

### Mouse
- Drag a slider; it snaps to its default when it is near.
- **Curve**: click to add a point, drag to move it. **Drop point** removes the selected point, or the whole curve when none is selected.
- **Grading**: drag inside the color wheel; direction sets the hue, distance the saturation.
- The mouse wheel zooms; drag to move the photo.
- A right click shows the photo before editing.

### Masks
Pick a tool in **Masks**, then drag on the photo: **Linear** from full effect to none, **Radial** from the center outward, **Brush** to paint (hold `Shift` to erase). **Color** selects everything similar to the color you click. Then set the sliders of the mask. **Tint** shows the masked area in red.

### Crop
**Tools → Crop** shows the frame. Drag a corner, a side or the inside, and pick a shape in the panel. **Straighten** turns the photo and keeps the frame inside it.

### Presets
Click a preset to apply it, then set **Preset amount**. The next preset replaces the one before.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Open a file; export JPEG, PNG, 16-bit TIFF, settings; switch photos |
| Home | Auto, black and white, reset, copy/paste settings, six presets, Undo/Redo |
| Develop | The ten sections of the panel; automatic or as-shot white balance |
| Tools | Crop, rotate, mirror, four mask tools, remove spot |
| View | Zoom, before/after, split view, clipping warnings, filmstrip, screen size |

### Keys
| Key | Function |
|---|---|
| `A` | Automatic settings |
| `B` | Before / after |
| `\` | Split view |
| `C` | Crop |
| `0`–`5` | Rating |
| `+` / `-` / `F` | Zoom / fit |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Close |

Use lower-case letters for the letter keys.

### Limits
- Photos with a long side above 6000 pixels are reduced when opened.
- Exports from the Ribbon are written to `/disk/DOCS` under the name of the photo and replace the previous export. The app does not respond while it exports.
- HEIC, JPEG XL and AVIF are not supported yet. AI selection of subject or sky is not available.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas>` | Buka berkas / open a file |
| `--export <berkas.jpg\|.png\|.tif\|.json>` | Ekspor lalu keluar / export and exit |
| `--photo <0..2>` | Foto contoh / demo photo |
| `--section <light\|color\|curve\|hsl\|grading\|effects\|detail\|frame\|masks\|presets>` | Bagian panel / panel section |
| `--preset "Teal & Orange"`, `--auto` | Preset, setelan otomatis / preset, automatic settings |
| `--split`, `--crop`, `--mask`, `--curve` | Tampilan contoh / demo views |
| `--ribbon-tab <0..4>`, `--drawer` | Tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 17 uji otomatis / 17 automatic checks |
