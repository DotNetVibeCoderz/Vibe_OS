# Panduan Pengguna / User Guide — TextureCraft

## Bahasa Indonesia

### Memulai
Buka **TextureCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run texturecraft
run texturecraft --open /disk/DOCS/KENDI.TCRAFT
```
Aplikasi membuka bola material. Lukis dengan tombol kiri mouse di atas model; seret latar kosong untuk memutar model. Tekstur disusun di latar belakang, dan bilah di atas model menunjukkan kemajuannya. Untuk contoh lain, buka **Berkas** dan pilih **Kendi**.

### Melukis
- Pilih alat di Tab **Beranda** dan ukuran, kekerasan, serta warnanya di panel **Kuas**.
- Tombol **Warna**, **Kasar**, **Logam**, dan **Relief** menentukan apa yang ikut dilukis.
- **Cermin X** melukis kedua sisi model sekaligus.
- Kalau layer yang terpilih bukan layer lukis, aplikasi membuat yang baru.

### Memutar model
Seret latar kosong, atau pilih alat **Putar**. Ctrl+seret menggeser dan roda mouse mengatur jarak. Tab **Tampilan** punya sudut depan, kanan, atas, dan belakang.

### Layer dan material
Panel **Layer** mengatur urutan, keburaman, dan mode campur. Panel **Material** memasang material pintar sebagai folder layer yang tetap bisa diubah. Material polos bisa juga dipakai untuk kuas.

### Masker
Masker menentukan di mana sebuah layer terlihat. Pilih layer, lalu masker pintar seperti **Tepi aus** atau **Debu dari atas** di panel **Masker**. Dengan tombol **Masker** di panel Layer, kuas melukis maskernya: 1 menampilkan, 0 menyembunyikan.

### Klon dan teks
**Klon**: klik titik sumber, lalu lukis di tempat lain. **Teks**: ketik teksnya, lalu klik tempatnya di model.

### Menyimpan
**Berkas → .tcraft** menyimpan proyek ke `/disk/DOCS`. **Peta PNG** menulis warna dasar, logam, kekasaran, tinggi, normal, dan bayangan celah untuk setiap set tekstur.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Delapan model awal; `.tcraft`, peta PNG, GLB, PNG |
| Beranda | Delapan alat, empat material pintar, Undo/Redo |
| Layer | Layer baru, urutan, gandakan, hapus, masker |
| Efek | Delapan masker pintar, cermin X |
| Tampilan | Zoom, 3D/UV/belah, sudut kamera, kanal yang ditampilkan, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `B` / `E` / `G` / `I` / `R` | Kuas / hapus / isi bidang / ambil warna / putar |
| `[` / `]` | Kuas lebih kecil / lebih besar |
| `X` | Cermin X |
| `1` / `2` / `3` | 3D, belah, UV |
| `+` / `-` / `F` | Zoom / pas layar |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Material pintar pada tekstur 1024 atau 2048 piksel perlu waktu lama untuk disusun karena dihitung oleh prosesor.
- Tampilan 3D tidak menggambar bayangan jatuh, lapisan bening (coat), dan tembus cahaya; nilainya tetap tersimpan dan ikut diekspor.
- Nama set tekstur dan layer dari berkas proyek tidak diterjemahkan.

## English

### Getting started
Open **TextureCraft** from the Start Menu, or run `run texturecraft` in the console; `--open <file>` opens a file.
The app opens a material ball. Paint with the left mouse button on the model; drag the empty background to turn it. Textures are composed in the background, and the bar above the model shows the progress. For another sample, open **File** and choose **Kendi**, an Indonesian water jug.

### Painting
- Choose a tool in the **Home** tab and its size, hardness and color in the **Brush** panel.
- The **Color**, **Rough**, **Metal** and **Height** buttons decide what is painted.
- **Mirror X** paints both sides of the model at once.
- If the selected layer is not a paint layer, the app adds one.

### Turning the model
Drag the empty background, or choose the **Orbit** tool. Ctrl+drag moves the view and the mouse wheel sets the distance. The **View** tab has front, right, top and back.

### Layers and materials
The **Layers** panel sets order, opacity and blending. The **Materials** panel adds a smart material as a folder of layers that stay editable. Plain materials can also go on the brush.

### Masks
A mask decides where a layer shows. Select a layer, then a smart mask such as **Edge wear** or **Dust from top** in the **Mask** panel. With the **Mask** button in the Layers panel, the brush paints the mask: 1 shows, 0 hides.

### Clone and text
**Clone**: click the source, then paint elsewhere. **Text**: type the text, then click its place on the model.

### Saving
**File → .tcraft** saves the project to `/disk/DOCS`. **PNG maps** writes base color, metal, roughness, height, normal and occlusion for every texture set.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Eight models to start from; `.tcraft`, PNG maps, GLB, PNG |
| Home | Eight tools, four smart materials, Undo/Redo |
| Layer | New layers, order, duplicate, delete, mask |
| Effects | Eight smart masks, mirror X |
| View | Zoom, 3D/UV/split, camera angles, shown channel, screen size |

### Keys
| Key | Function |
|---|---|
| `B` / `E` / `G` / `I` / `R` | Paint / erase / fill / pick color / orbit |
| `[` / `]` | Smaller / larger brush |
| `X` | Mirror X |
| `1` / `2` / `3` | 3D, split, UV |
| `+` / `-` / `F` | Zoom / fit |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Close |

Use lower-case letters for the letter keys.

### Limits
- Smart materials on 1024 or 2048 pixel textures take a long time to compose, because the processor does the work.
- The 3D view draws no cast shadows, clear coat or transmission; their values are kept and exported.
- Names of texture sets and layers in a project file are not translated.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas>` | Buka berkas / open a file |
| `--export <berkas.tcraft\|glb\|png>` | Ekspor lalu keluar / export and exit |
| `--start <sample\|kendi\|crate\|sphere\|…>` | Model awal / model to start from |
| `--material <id>` | Pasang material seperti `copper_patina` / apply a material |
| `--show <model\|split\|uv>` | Bidang kerja / work area |
| `--section <layers\|material\|brush\|mask\|model>` | Bagian panel / panel section |
| `--view <baseColor\|roughness\|mask\|map:curvature\|…>` | Kanal yang ditampilkan / shown channel |
| `--light "Sunset"`, `--side <256…2048>`, `--tool <nama>` | Cahaya, ukuran tekstur, alat / light, texture size, tool |
| `--wait 1` | Tunggu tekstur selesai / wait for the textures |
| `--ribbon-tab <0..4>`, `--drawer` | Tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 21 uji otomatis / 21 automatic checks |
