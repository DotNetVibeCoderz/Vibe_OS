# Panduan Pengguna / User Guide — CadCraft

## Bahasa Indonesia

### Memulai
Buka **CadCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run cadcraft
run cadcraft --open /disk/DOCS/GAMBAR.DXF
```
Aplikasi membuka denah rumah tipe 36. Tengah: kertas gambar. Bawah: baris perintah. Kanan: layer dan sifat objek. Klik kanan berarti **Enter**, `Esc` membatalkan.

### Garis pertama
1. **Berkas → Kosong**.
2. Klik **Beranda → Garis**, atau ketik `LINE` lalu Enter.
3. Klik titik pertama, lalu titik berikutnya. Kotak hijau berarti titiknya tepat pada ujung, tengah, atau pusat objek lain.
4. Untuk ukuran yang pasti, ketik `@3000,0` (3000 ke kanan) atau `@2000<90` (2000 ke atas).
5. Klik kanan untuk selesai, atau klik **Close** untuk menutup bentuknya.

### Memilih
- Klik sebuah objek, atau seret kotak: **ke kanan** memilih yang seluruhnya di dalam, **ke kiri** memilih semua yang tersentuh.
- Seret kotak kecil pada objek terpilih untuk mengubah bentuknya.
- `Backspace` menghapus yang terpilih.

### Mengubah
Pilih perintahnya di Ribbon, lalu ikuti pertanyaan di baris perintah. Contoh **Sejajar**: isi jarak, klik objeknya, klik sisinya. Kata yang ditawarkan perintah tampil sebagai tombol di sebelah pertanyaan.

### Layer
Klik nama layer untuk memakainya; objek baru masuk ke situ. **Tampil**, **Beku**, **Terkunci**, dan warnanya diatur di bawah daftar.

### Ukuran
**Anotasi → Datar/tegak**, klik dua titik, lalu klik letak garis ukurannya. Angkanya dihitung dari gambar.

### Mencetak
Buka panel **Lembar**, pilih **Layout1**, lalu **Berkas → PDF**. Dari **Model**, PDF berisi seluruh gambar yang dipaskan ke A4.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Buka berkas; enam contoh; simpan DXF/DWG; PDF, SVG, PNG |
| Beranda | Tujuh alat gambar, sepuluh alat ubah, Undo/Redo |
| Anotasi | Enam jenis ukuran, teks, keterangan, jarak, luas, rincian |
| Susun | Larik baris dan putar, serong, tarik, uraikan, gabung, putus, layer |
| Tampilan | Zoom, geser, enam alat bantu, bagian panel, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| huruf dan angka | Baris perintah |
| `Enter` / `Spasi` / klik kanan | Kirim; mengulang perintah terakhir |
| `Esc` | Batal |
| `Backspace` | Hapus huruf atau objek terpilih |
| panah / `Ctrl`+seret | Geser pandangan |
| roda mouse / `PgUp` `PgDn` | Zoom |
| `Home` / klik tengah | Lihat semua |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Pesan balasan mesin di atas baris perintah tetap berbahasa Inggris; pertanyaannya sudah diterjemahkan.
- Huruf dari font Windows diganti dengan font bawaan aplikasi.
- Kode font SHX asing dan gambar 3D hanya ditampilkan sejauh didukung upstream.

## English

### Getting started
Open **CadCraft** from the Start Menu, or run `run cadcraft` in the console; `--open <file>` opens a file.
The app opens the plan of a small house. Middle: the drawing. Bottom: the command line. Right: layers and the properties of objects. A right click means **Enter**, `Esc` cancels.

### A first line
1. **File → Empty**.
2. Click **Home → Line**, or type `LINE` and press Enter.
3. Click the first point, then the next one. A green box means that the point is exactly at the end, middle or center of another object.
4. For exact sizes type `@3000,0` (3000 to the right) or `@2000<90` (2000 up).
5. Right-click to finish, or click **Close** to close the shape.

### Selecting
- Click an object, or drag a box: **to the right** takes what is completely inside, **to the left** takes everything it touches.
- Drag the small squares of a selected object to change its shape.
- `Backspace` erases the selection.

### Modifying
Pick the command in the Ribbon and follow the questions on the command line. **Offset**, for example: type the distance, click the object, click the side. The words a command offers are buttons next to its question.

### Layers
Click a layer's name to use it; new objects go there. **On**, **Frozen**, **Locked** and its color are below the list.

### Dimensions
**Annotate → Linear**, click two points, then where the dimension line goes. The number is measured from the drawing.

### Plotting
Open the **Sheets** panel, pick **Layout1**, then **File → PDF**. From **Model**, the PDF holds the whole drawing fitted to A4.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Open a file; six examples; save DXF/DWG; PDF, SVG, PNG |
| Home | Seven draw tools, ten modify tools, Undo/Redo |
| Annotate | Six kinds of dimensions, text, leaders, distance, area, list |
| Arrange | Grid and polar arrays, chamfer, stretch, explode, join, break, layers |
| View | Zoom, pan, six drafting aids, panel sections, screen size |

### Keys
| Key | Function |
|---|---|
| huruf dan angka | The command line |
| `Enter` / `Spasi` / klik kanan | Submit; repeats the last command |
| `Esc` | Cancel |
| `Backspace` | Delete a letter or the selection |
| panah / `Ctrl`+seret | Pan |
| roda mouse / `PgUp` `PgDn` | Zoom |
| `Home` / klik tengah | Show everything |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Close |

Use lower-case letters for the letter keys.

### Limits
- The engine's replies above the command line stay in English; its questions are translated.
- Text in Windows fonts is shown in the app's own fonts.
- Foreign SHX fonts and 3D objects are shown as far as upstream supports them.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas>` | Buka berkas / open a file |
| `--export <berkas.dxf\|.dwg\|.pdf\|.svg\|.png>` | Ekspor lalu keluar / export and exit |
| `--start <empty\|house\|gear\|bracket\|plan\|apartment>` | Contoh / example |
| `--type <perintah;perintah>` | Ketik di baris perintah, `;` = Enter / type on the command line |
| `--view x,y,tinggi`, `--at x,y` | Pandangan, letak penunjuk / view, pointer |
| `--section <object\|layers\|snap\|tools\|sheets>` | Bagian panel / panel section |
| `--sheet <nama>`, `--pick <layer>`, `--layer <nama>` | Lembar, pilih isi layer, layer aktif / sheet, select a layer's objects, current layer |
| `--ribbon-tab <0..4>`, `--drawer` | Tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 20 uji otomatis / 20 automatic checks |
