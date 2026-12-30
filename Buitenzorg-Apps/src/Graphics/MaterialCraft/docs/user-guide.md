# Panduan Pengguna / User Guide — MaterialCraft

## Bahasa Indonesia

### Memulai
Buka **MaterialCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run materialcraft
run materialcraft --open /disk/DOCS/BATA.MCRAFT
```
Aplikasi membuka material bata. Kiri: model 3D. Kanan: grafnya. Pilih material lain di panel **Material**, atau klik **Acak ulang** untuk variasi baru. Bilah di bawah model menunjukkan kemajuan pengolahan.

### Graf
- Klik kartu untuk memilih node; setelannya muncul di panel **Node**.
- Seret kartu untuk memindahkannya, seret area kosong untuk menggeser pandangan.
- Seret dari titik di sisi kanan kartu ke titik di sisi kiri kartu lain untuk menyambungkannya.
- Seret titik masukan menjauh untuk melepas kabelnya.

### Menambah node
Pakai Tab **Node** untuk node yang sering dipakai, atau panel **Pustaka** untuk semuanya. Node baru muncul di tengah graf.

### Model 3D
Seret model untuk memutarnya dan pakai roda mouse untuk jaraknya. Tab **Model** mengganti bentuk dan cahaya. Panel **Model 3D** mengatur arah cahaya, pajanan, ulangan, dan tinggi relief.

### Peta
Panel **Peta** menampilkan semua keluaran. Klik salah satu untuk melihatnya besar. Ukuran 512 dan 1024 lebih tajam, tetapi pengolahannya jauh lebih lama.

### Menyimpan
**Berkas → Semua peta** menulis setiap peta sebagai PNG ke `/disk/DOCS`. **.mcraft** menyimpan grafnya supaya bisa dibuka lagi.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Buka berkas; graf kosong atau dasar; `.mcraft`, semua peta, gambar 3D; ukuran peta |
| Beranda | Acak ulang, enam material siap pakai, bagian panel, Undo/Redo |
| Node | Tambah node umum; gandakan, hapus, lewati, kembalikan ke bawaan |
| Model | Bentuk, cahaya, relief, lantai |
| Tampilan | Zoom, bidang kerja belah/3D/graf/peta, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `1`–`4` | Belah, model, graf, peta |
| `R` | Acak ulang |
| `D` / `X` | Gandakan / hapus node |
| `+` / `-` / `F` | Zoom / pas layar |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Material rumit perlu 11–24 detik untuk diolah pertama kali pada 256 piksel. Setelah itu hanya node yang berubah yang diolah lagi.
- Kontrol yang namanya tidak umum tetap berbahasa Inggris, seperti di pustaka aslinya.
- Belum ada penyunting untuk graf fungsi dan graf MDL.

## English

### Getting started
Open **MaterialCraft** from the Start Menu, or run `run materialcraft` in the console; `--open <file>` opens a file.
The app opens a brick material. Left: the 3D model. Right: its graph. Pick another one in the **Materials** panel, or click **Reshuffle** for a new variation. The bar below the model shows the progress of cooking.

### Graph
- Click a card to select the node; its settings appear in the **Node** panel.
- Drag a card to move it, drag empty space to move the view.
- Drag from a dot on the right side of a card to one on the left side of another to wire them.
- Drag an input dot away to take its wire off.

### Adding nodes
Use the **Node** tab for common nodes, or the **Library** panel for all of them. A new node appears in the middle of the graph.

### 3D model
Drag the model to turn it and use the mouse wheel for its distance. The **Model** tab changes shape and light. The **3D model** panel sets the direction of the light, exposure, repeats and relief height.

### Maps
The **Maps** panel shows every output. Click one to see it large. Sizes 512 and 1024 are sharper, but take much longer to cook.

### Saving
**File → All maps** writes every map as PNG to `/disk/DOCS`. **.mcraft** saves the graph so that it can be opened again.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Open a file; empty or base graph; `.mcraft`, all maps, 3D picture; map size |
| Home | Reshuffle, six ready materials, panel sections, Undo/Redo |
| Node | Add common nodes; duplicate, delete, bypass, back to defaults |
| Model | Shape, light, relief, floor |
| View | Zoom, split/3D/graph/map work area, screen size |

### Keys
| Key | Function |
|---|---|
| `1`–`4` | Split, model, graph, map |
| `R` | Reshuffle |
| `D` / `X` | Duplicate / delete node |
| `+` / `-` / `F` | Zoom / fit |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Close |

Use lower-case letters for the letter keys.

### Limits
- Complex materials need 11–24 seconds for their first cook at 256 pixels. After that, only changed nodes are cooked.
- Controls with uncommon names stay in English in the Indonesian interface, as in the original library.
- There is no editor for function graphs and MDL graphs yet.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas>` | Buka berkas / open a file |
| `--export <berkas.png\|.mcraft>` | Ekspor lalu keluar / export and exit |
| `--material <nama>` | Bagian dari nama material, seperti `tiles_002` / part of a material's name |
| `--show <split\|model\|graph\|map>` | Bidang kerja / work area |
| `--section <gallery\|node\|library\|model\|maps>` | Bagian panel / panel section |
| `--shape`, `--light`, `--pick <node>`, `--map-size` | Bentuk, cahaya, node terpilih, ukuran / shape, light, selected node, size |
| `--wait 1` | Tunggu pengolahan selesai / wait for the cook |
| `--ribbon-tab <0..4>`, `--drawer` | Tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 17 uji otomatis / 17 automatic checks |
