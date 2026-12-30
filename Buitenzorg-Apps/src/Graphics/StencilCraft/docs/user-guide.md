# Panduan Pengguna / User Guide — StencilCraft

## Bahasa Indonesia

### Memulai
Buka **StencilCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run stencilcraft
run stencilcraft --open /disk/DOCS/KAWUNG.STENCILCRAFT
```
Aplikasi membuka stensil batik kawung. Klik sebuah bentuk untuk memilihnya, seret untuk menggeser, dan tarik gagangnya untuk mengubah ukuran. Contoh lain ada di Tab **Berkas** dan panel **Templat**.

### Menggambar
- Pilih alat di Tab **Beranda** atau bentuk di Tab **Bentuk**, lalu seret di papan.
- **Garis**: klik titik demi titik, Enter untuk selesai, atau klik titik awal untuk menutup bentuk.
- **Teks** dan **QR**: ketik isinya, lalu klik papan.
- **Pas mm** membulatkan posisi ke milimeter.

### Mengubah bentuk
Shift+klik memilih beberapa bentuk. Gagang bulat di atas bingkai memutar. Alat **Titik** menarik titik bentuk, **Pisau** membelah, dan **Hapus** menghapus di sepanjang goresan. Tab **Susun** meratakan, menggabung, dan mengelompokkan.

### Proses
Panel **Objek** menentukan proses bentuk yang terpilih: potong, ukir, lipat, dan seterusnya. Panel **Proses** menampilkan urutannya serta daya, laju, ulangan, dan lebar potong masing-masing.

### Membuat pola
Pilih bentuk, buka panel **Buat**, pilih pembangkit seperti **Puzzle** atau **Kisi**, atur angkanya, lalu tekan **Buat**. Untuk huruf stensil, pakai **Jembatan** supaya bagian tengah huruf tidak lepas.

### Gambar menjadi garis
Buka PNG atau JPG lewat **☰**, lalu tekan **Lacak jadi garis** di panel Objek.

### Memeriksa dan mengekspor
Tombol **1** sampai **4** mengganti tampilan: desain, hasil, jalur alat, dan lembar. Panel **Mesin** mengatur kerf serta menampilkan panjang potong dan perkiraan waktunya. **Simpan lembar** menulis satu PDF per lembar ke `/disk/DOCS`.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Tujuh contoh; `.stencilcraft`, G-code, SVG, DXF, PDF, PNG |
| Beranda | Sepuluh alat, empat tampilan, Undo/Redo |
| Bentuk | 14 bentuk siap pakai, QR, Code 128 |
| Susun | Rata, gabung, salin, cermin, kelompok |
| Efek | 12 pembangkit yang paling sering dipakai |
| Tampilan | Zoom, tampilan, grid, pas mm, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `V` / `N` / `M` / `L` | Pilih / titik / kotak / elips |
| `P` / `B` / `K` / `T` | Garis / pensil / pisau / teks |
| `1` – `4` | Desain, hasil, jalur alat, lembar |
| `A` / `D` / `G` / `Delete` | Pilih semua / duplikat / kelompok / hapus |
| `←` `→` `↑` `↓` | Geser pilihan 1 mm |
| `Spasi / Space` | Jalankan jalur alat |
| `+` / `-` / `F` | Zoom / pas layar |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Mesin potong tidak dikendalikan langsung; ekspor berkasnya lalu buka di perangkat lunak mesin.
- G-code hanya untuk laser. Proses Lipat, Pena, Lubangi, dan Cetak & potong tidak ikut.
- Periksa G-code dengan daya rendah dan bahan sisa dulu; perkiraan waktu tidak menghitung percepatan mesin.
- Mesin upstream masih muda (v0.1.1).

## English

### Getting started
Open **StencilCraft** from the Start Menu, or run `run stencilcraft` in the console; `--open <file>` opens a file.
The app opens a batik kawung stencil. Click a shape to select it, drag to move it, and pull its handles to resize it. More samples are in the **File** tab and the **Templates** panel.

### Drawing
- Choose a tool in the **Home** tab or a shape in the **Shapes** tab, then drag on the board.
- **Pen**: click point by point, Enter to end, or click the first point to close the shape.
- **Text** and **QR**: type the content, then click the board.
- **Snap mm** rounds positions to whole millimetres.

### Changing shapes
Shift+click selects several shapes. The round handle above the frame turns them. The **Nodes** tool drags the points of a shape, **Knife** divides and **Eraser** removes along a stroke. The **Arrange** tab aligns, combines and groups.

### Passes
The **Object** panel sets the pass of the selected shapes: cut, engrave, score and so on. The **Passes** panel shows their order and the power, speed, repeats and cut width of each.

### Making patterns
Select a shape, open the **Make** panel, choose a maker such as **Puzzle** or **Lattice**, set its numbers and press **Make**. For stencil letters use **Bridges**, so that the middle of a letter does not fall out.

### Pictures into lines
Open a PNG or JPG with **☰**, then press **Trace to lines** in the Object panel.

### Checking and exporting
Keys **1** to **4** change the view: design, result, tool path and sheets. The **Machine** panel sets the kerf and shows the length of the cut and the estimated time. **Save the sheets** writes one PDF per sheet to `/disk/DOCS`.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Seven samples; `.stencilcraft`, G-code, SVG, DXF, PDF, PNG |
| Home | Ten tools, four views, Undo/Redo |
| Shapes | 14 ready shapes, QR, Code 128 |
| Arrange | Align, combine, copy, mirror, group |
| Effects | The 12 most used makers |
| View | Zoom, views, grid, snap, screen size |

### Keys
| Key | Function |
|---|---|
| `V` / `N` / `M` / `L` | Select / nodes / rectangle / ellipse |
| `P` / `B` / `K` / `T` | Pen / pencil / knife / text |
| `1` – `4` | Design, result, tool path, sheets |
| `A` / `D` / `G` / `Delete` | Select all / duplicate / group / delete |
| `←` `→` `↑` `↓` | Move the selection by 1 mm |
| `Spasi / Space` | Play the tool path |
| `+` / `-` / `F` | Zoom / fit |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Close |

Use lower-case letters for the letter keys.

### Limits
- Cutting machines are not driven directly; export a file and open it in the machine's software.
- G-code is for lasers only. Score, Pen, Punch and Print then cut passes are left out.
- Try G-code with low power and scrap material first; the time estimate ignores the acceleration of the machine.
- The upstream engine is young (v0.1.1).

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas>` | Buka berkas / open a file |
| `--export <berkas.stencilcraft\|svg\|dxf\|pdf\|png\|gcode>` | Ekspor lalu keluar / export and exit |
| `--start <kawung\|letters\|keychain\|puzzle\|botanical\|rosette\|herbs\|…>` | Contoh atau templat / sample or template |
| `--show <design\|result\|work\|sheets>` | Tampilan / view |
| `--section <object\|passes\|make\|pages\|machine>` | Bagian panel / panel section |
| `--pick <nomor,…\|all>` | Bentuk terpilih / selected shapes |
| `--make <puzzle\|lattice\|…>` | Jalankan pembangkit / run a maker |
| `--at <0…1>`, `--sheet <0…4>`, `--tool <nama>` | Posisi alat, ukuran lembar, alat / tool position, sheet size, tool |
| `--ribbon-tab <0..4>`, `--drawer` | Tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 24 uji otomatis / 24 automatic checks |
