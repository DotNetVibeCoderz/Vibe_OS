# Panduan Pengguna / User Guide — FilmCraft

## Bahasa Indonesia

### Memulai
Buka **FilmCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run filmcraft
run filmcraft --open /disk/DOCS/FILM.JSON
```
Film contoh langsung dimuat. Tekan `Spasi`, klik monitor, atau pilih **Putar** untuk menontonnya. Kalau komputer tidak punya kartu suara, film tetap diputar tanpa suara.

### Dua ruang kerja
- **Sunting**: monitor di atas, linimasa di bawah dengan trek subtitel (CC), judul (V2), gambar (V1), dan suara (A1). Sakelar di kiri mematikan satu trek.
- **Warna**: monitor besar dengan waveform, vectorscope, dan histogram dari gambar yang tampil.

### Mouse
- Klik klip untuk memilihnya. Seret bagian tengahnya untuk memindahkan, seret tepinya untuk trim. Klip menempel ke potongan dan playhead di dekatnya.
- Klik atau seret penggaris, atau bagian kosong linimasa, untuk memindahkan playhead.
- Seret penggeser di panel kanan untuk mengoreksi warna klip terpilih.
- Roda mouse memajukan atau memundurkan film setengah detik. Saat linimasa diperbesar, roda menggulirnya.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Reset film; ekspor klip terpilih ke MOV, GIF, atau PNG; ekspor WAV dan proyek |
| Beranda | Putar, lompat antar-potongan, Undo/Redo, belah, hapus, rapatkan, trim |
| Sisipkan | Tambah adegan di akhir film, judul, transisi di akhir klip, kecepatan klip |
| Warna | Look, eksposur, kontras, suhu, saturasi, bandingkan tanpa efek |
| Tampilan | Ruang kerja, subtitel, efek, zoom, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `Spasi` | Putar / berhenti |
| `Home` / `End` | Ke awal / ke akhir |
| `←` / `→` | Mundur / maju satu bingkai |
| `↑` / `↓` | Potongan sebelumnya / berikutnya |
| `Tab` | Klip berikutnya |
| `C` | Belah di playhead |
| `D` | Transisi larut di akhir klip |
| `Backspace` / `X` | Hapus / hapus dan rapatkan |
| `E` | Dengan / tanpa efek |
| `+` / `-` | Zoom linimasa |
| `1` / `2` | Sunting / Warna |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Hapus dan Rapatkan
**Hapus** meninggalkan celah. **Rapatkan** menghapus klip lalu menutup celahnya. Kalau ada judul atau klip lain di atas bagian itu, potongan waktu tersebut dihapus dari semua trek, termasuk subtitelnya.

### Batasan
- Bahan filmnya enam adegan bawaan. Mengimpor berkas video belum didukung.
- Ekspor dari Ribbon ditulis ke `/disk/DOCS/FILM.MOV`, `FILM.GIF`, `FILM.PNG`, `FILM.WAV`, atau `FILM.JSON` dan menimpa ekspor sebelumnya. MOV berisi klip terpilih pada 640×360, dan GIF berisi paling lama 3 detik pertamanya pada 320×180. Untuk seluruh film, pakai `run filmcraft --export /disk/DOCS/FILM.MOV`.
- Selama mengekspor, aplikasi berhenti merespons sampai selesai.
- Di komputer lambat, pemutaran melewati sebagian bingkai dan pratinjaunya lebih kasar agar tetap selaras dengan suara. Kalau pengolahan suaranya juga lambat, suara disiapkan dulu dan kemajuannya tampil di baris status.

## English

### Getting started
Open **FilmCraft** from the Start Menu, or run `run filmcraft` in the console; `--open <file>` opens a saved project. The demo film loads by itself. Press `Space`, click the monitor or choose **Play** to watch it. On a computer without a sound card, the film plays silently.

### Two workspaces
- **Edit**: the monitor on top, the timeline below with tracks for subtitles (CC), titles (V2), pictures (V1) and sound (A1). The switches on the left turn a track off.
- **Color**: a large monitor with a waveform, a vectorscope and a histogram of the picture you see.

### Mouse
- Click a clip to select it. Drag its middle to move it, or an edge to trim it. Clips snap to cuts and to the playhead when they are near.
- Click or drag the ruler, or an empty part of the timeline, to move the playhead.
- Drag the sliders in the panel on the right to correct the color of the selected clip.
- The mouse wheel moves the film by half a second. When the timeline is zoomed in, the wheel scrolls it.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Reset the film; export the selected clip as MOV, GIF or PNG; export WAV and the project |
| Home | Play, jump between cuts, Undo/Redo, razor, delete, ripple delete, trim |
| Insert | Add a scene at the end of the film, a title, a transition at the end of a clip, clip speed |
| Color | Looks, exposure, contrast, temperature, saturation, compare without effects |
| View | Workspace, subtitles, effects, zoom, screen size |

The keys are the same as in the table above. Use lower-case letters for the letter keys.

### Delete and Ripple
**Delete** leaves a gap. **Ripple** deletes the clip and closes the gap. When a title or another clip lies over that part, the same stretch of time is removed from every track, subtitles included.

### Limits
- The material is six built-in scenes. Importing video files is not supported yet.
- Exports from the Ribbon are written to `/disk/DOCS/FILM.MOV`, `FILM.GIF`, `FILM.PNG`, `FILM.WAV` or `FILM.JSON` and replace the previous export. The MOV has the selected clip at 640×360, and the GIF at most its first 3 seconds at 320×180. For the whole film, use `run filmcraft --export /disk/DOCS/FILM.MOV`.
- The app does not respond while it exports.
- On a slow computer, playback skips frames and shows a coarser preview to stay in step with the sound. If mixing the sound is slow too, it is prepared first and the status bar shows how far it is.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas.json>` | Buka proyek / open a project |
| `--export <berkas.mov\|.gif\|.png\|.wav\|.json>` | Ekspor lalu keluar / export and exit |
| `--at <detik>`, `--seconds <detik>` | Posisi playhead, panjang ekspor / playhead position, length to export |
| `--play` | Langsung memutar / start playing |
| `--view <edit\|color>` | Ruang kerja awal / first workspace |
| `--select <1..4\|title>`, `--look <0..8>` | Klip terpilih, look / selected clip, look |
| `--zoom <100..800>`, `--ribbon-tab <0..4>`, `--drawer` | Zoom, tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 14 uji otomatis / 14 automatic checks |
