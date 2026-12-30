# Panduan Pengguna / User Guide — FigCraft

## Bahasa Indonesia

### Memulai
Buka **FigCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run figcraft
```
Berkas contoh berisi tiga frame: **Seluler**, **Komponen**, dan **Dasbor**. Klik objek di kanvas atau di panel **Lapisan** untuk memilihnya. Inspektur menampilkan posisi, ukuran, radius, opasitas, dan isian.

### Mouse
- **Klik** memilih objek. Klik lagi di dalam objek terpilih untuk masuk satu tingkat lebih dalam.
- **Seret objek terpilih** untuk memindahkannya. Di dalam Auto Layout, menyeret mengubah urutannya.
- **Seret area kosong** untuk menggeser kanvas. **Roda** memperbesar dan memperkecil.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Reset dokumen, ekspor SVG / PDF / PNG |
| Beranda | Undo/Redo, pilih objek berikutnya, isian warna, radius sudut, opasitas, tampil/sembunyi |
| Sisipkan | Persegi, elips, bintang, poligon, teks, grup Boolean |
| Tata Letak | Auto Layout horizontal/vertikal, gap, padding, garis alur prototipe, mode kerangka |
| Tampilan | Fokus frame, zoom, tema, panel, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `Tab` / `→` | Pilih objek berikutnya |
| `↑` / `↓` | Radius sudut +4 / −4 |
| `←` | Ganti arah Auto Layout |
| `+` / `-` / `0` | Perbesar / perkecil / pas |
| `Z` / `Y` | Undo / Redo |
| `O` | Mode kerangka |
| `Q` / `Esc` | Tutup |

### Batasan
- Garis alur prototipe hanya digambar; tidak ada mode presentasi interaktif.
- Berkas contoh selalu dimuat saat aplikasi dibuka. Simpan hasil kerja dengan ekspor; ekspor dari Ribbon ditulis ke `/disk/DOCS/FIGCRAFT.SVG`, `.PDF`, atau `.PNG` dan menimpa ekspor sebelumnya.

## English

### Getting started
Open **FigCraft** from the Start Menu, or run `run figcraft` in the console. The sample file has three frames: **Mobile**, **Components** and **Dashboard**. Click an object on the canvas or in the **Layers** panel to select it. The inspector shows its position, size, radius, opacity and fill.

### Mouse
- **Click** selects an object. Click again inside the selected object to go one level deeper.
- **Drag the selected object** to move it. Inside Auto Layout, dragging changes its order.
- **Drag an empty area** to pan the canvas. The **wheel** zooms in and out.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Reset the document, export SVG / PDF / PNG |
| Home | Undo/Redo, select the next object, fill colors, corner radius, opacity, show/hide |
| Insert | Rectangle, ellipse, star, polygon, text, Boolean group |
| Layout | Horizontal/vertical Auto Layout, gap, padding, prototype flow lines, outline mode |
| View | Frame focus, zoom, theme, panel, screen size |

The keys are the same as in the table above.

### Limits
- Prototype flow lines are only drawn; there is no interactive presentation mode.
- The sample file is loaded each time the app opens. Keep your work by exporting it; exports from the Ribbon are written to `/disk/DOCS/FIGCRAFT.SVG`, `.PDF` or `.PNG` and replace the previous export.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--lang <id\|en>` | Bahasa / language |
| `--theme <dark\|light>` | Tema / theme |
| `--ribbon-tab <0..4>` | Tab awal / initial tab |
| `--focus <mobile\|components\|dashboard\|all>` | Frame yang ditampilkan / frame to show |
| `--select <hero\|actions\|transactions\|logo\|kpi>` | Objek terpilih / selected object |
| `--vertical`, `--shapes-demo`, `--outline`, `--drawer` | Keadaan contoh / demo states |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--export <berkas.svg\|.pdf\|.png>` | Ekspor lalu keluar / export and exit |
| `--selftest` | 13 uji otomatis / 13 automatic checks |
