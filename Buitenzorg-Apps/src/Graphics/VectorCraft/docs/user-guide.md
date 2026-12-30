# Panduan Pengguna / User Guide — VectorCraft

## Bahasa Indonesia

### Memulai
Buka **VectorCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run vectorcraft
run vectorcraft --open /disk/DOCS/GAMBAR.SVG
```
Berkas contoh berisi dua artboard: **Poster Bogor** dan **Lab Pathfinder**. Klik objek di kanvas atau di panel **Lapisan** untuk memilihnya. Titik jangkar dan gagang Bézier objek terpilih digambar di kanvas.

### Mouse
- **Klik** memilih objek; **Shift+klik** menambah atau melepas objek dari pilihan.
- **Seret objek terpilih** untuk memindahkannya, juga beberapa objek sekaligus.
- **Seret area kosong** untuk menggeser kanvas. **Roda** memperbesar dan memperkecil.

### Alat Pena
1. Buka tab **Sisipkan** lalu pilih **Pena Bézier** (atau tekan `P`).
2. Klik titik-titik di kanvas. Kurva dihaluskan melewati setiap titik.
3. Tekan `Enter` untuk selesai, atau klik titik pertama untuk menutup kurva. `Esc` membatalkan.

### Pathfinder
Pilih **A + B** di tab **Pathfinder**, lalu pilih **Unite**, **Minus Front**, **Intersect**, **Exclude**, atau **Divide**. Tekan `Z` untuk membatalkan dan mencoba operasi lain.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Reset dokumen, ekspor SVG / PDF / PNG |
| Beranda | Undo/Redo, isian warna, gradasi, tebal garis, opasitas, bayangan |
| Sisipkan | Pena Bézier, persegi, elips, poligon, bintang, spiral, teks, duplikat, putar, hapus |
| Pathfinder | Pilih A + B, operasi boolean, offset, sederhanakan, urai garis |
| Tampilan | Artboard, zoom, kerangka, tema, panel, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| Panah | Geser objek 4 pt |
| `Tab` | Pilih objek berikutnya |
| `P` / `Enter` / `Esc` | Pena / selesai / batal |
| `Z` / `Y` | Undo / Redo |
| `D` / `Del` | Duplikat / hapus |
| `[` / `]` | Tebal garis −1 / +1 |
| `+` / `-` / `0` | Perbesar / perkecil / pas |
| `O` | Mode kerangka |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Ekspor dari Ribbon ditulis ke `/disk/DOCS/VECTOR.SVG`, `.PDF`, atau `.PNG` dan menimpa ekspor sebelumnya. SVG dan PNG berisi satu artboard; PDF berisi satu halaman per artboard.
- Hanya font Inter yang tersedia. Teks dari berkas lain yang memakai font lain ditampilkan dengan font pengganti.
- Titik jangkar ditampilkan, tetapi belum bisa diseret satu per satu.

## English

### Getting started
Open **VectorCraft** from the Start Menu, or run `run vectorcraft` in the console; `--open <file>` opens an SVG or PDF. The sample file has two artboards: **Bogor Poster** and **Pathfinder Lab**. Click an object on the canvas or in the **Layers** panel to select it. The selected object's anchors and Bézier handles are drawn on the canvas.

### Mouse
- **Click** selects an object; **Shift+click** adds it to the selection or takes it out.
- **Drag the selection** to move it, one object or several.
- **Drag an empty area** to pan the canvas. The **wheel** zooms in and out.

### Pen tool
1. Open the **Insert** tab and choose **Bézier Pen** (or press `P`).
2. Click points on the canvas. The curve is smoothed through every point.
3. Press `Enter` to finish, or click the first point to close the curve. `Esc` cancels.

### Pathfinder
Choose **A + B** on the **Pathfinder** tab, then **Unite**, **Minus Front**, **Intersect**, **Exclude** or **Divide**. Press `Z` to undo and try another operation.

The Ribbon tabs and keys are the same as in the tables above. Use lower-case letters for the letter keys.

### Limits
- Exports from the Ribbon are written to `/disk/DOCS/VECTOR.SVG`, `.PDF` or `.PNG` and replace the previous export. SVG and PNG hold one artboard; PDF holds one page per artboard.
- Only the Inter fonts are available. Text from other files that uses another font is shown in a substitute.
- Anchors are shown but cannot be dragged one by one yet.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas.svg\|.pdf>` | Buka berkas / open a file |
| `--export <berkas.svg\|.pdf\|.png>` | Ekspor lalu keluar / export and exit |
| `--focus <poster\|lab\|all>` | Artboard yang ditampilkan / artboard to show |
| `--select <a\|b\|pair\|pen\|bloom\|title>` | Objek terpilih / selected object |
| `--pathfinder <unite\|minus\|intersect\|exclude\|divide>` | Operasi pada A + B / operation on A + B |
| `--pen-demo`, `--shapes-demo`, `--outline`, `--drawer` | Keadaan contoh / demo states |
| `--zoom <40..400>`, `--ribbon-tab <0..4>` | Zoom, tab awal / initial tab |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 13 uji otomatis / 13 automatic checks |
