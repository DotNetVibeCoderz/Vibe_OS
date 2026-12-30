# Panduan Pengguna / User Guide — SoundCraft

## Bahasa Indonesia

### Memulai
Buka **SoundCraft** dari Menu Mulai, atau dari MKonsol:
```sh
run soundcraft
run soundcraft --open /disk/DOCS/LAGU.MID
```
Lagu contoh langsung dimuat. Tekan `Spasi` atau **Putar** untuk mendengarkannya. Kalau komputer tidak punya kartu suara, playhead dan meter tetap berjalan tanpa suara. Pada komputer yang lebih lambat dari lagunya, SoundCraft menyiapkan suaranya dulu (persentasenya tampil di baris status), lalu memutarnya tanpa putus. Setelah lagu diubah, suara disiapkan lagi.

### Tiga layar
- **Aransemen**: semua trek dan klip di garis waktu. Seret klip untuk memindahkannya (menempel ke 1/16). Klik atau seret penggaris untuk memindahkan playhead.
- **Mixer**: satu lajur per trek dengan fader, pan, mute (M), solo (S), plugin, dan meter. Seret fader untuk mengatur volume.
- **Piano Roll**: not trek terpilih. Klik kotak kosong untuk menulis not, seret not untuk memindahkannya, klik not untuk menghapusnya.

### Tab Ribbon
| Tab | Isi |
|---|---|
| Berkas | Reset lagu, ekspor WAV / MIDI / sesi |
| Beranda | Putar, ke awal, loop, tempo, Undo/Redo, mute, solo, volume, pan |
| Trek & MIDI | Tambah synth atau drum, hapus trek, quantize 1/16, transpos |
| Efek | EQ, kompresor, drive, chorus, delay, room reverb untuk trek terpilih |
| Tampilan | Pilih layar, zoom, ukuran layar |

### Tombol
| Tombol | Fungsi |
|---|---|
| `Spasi` | Putar / berhenti |
| `Home` / `End` | Ke awal / ke akhir |
| `←` / `→` | Mundur / maju satu birama |
| `↑` / `↓` | Trek sebelumnya / berikutnya |
| `+` / `-` | Volume trek +1 / −1 dB |
| `1` / `2` / `3` | Aransemen / Mixer / Piano Roll |
| `M` / `S` / `L` | Mute / solo / loop |
| `Z` / `Y` | Undo / Redo |
| `Q` / `Esc` | Tutup |

Gunakan huruf kecil untuk tombol huruf.

### Batasan
- Ekspor dari Ribbon ditulis ke `/disk/DOCS/SOUND.WAV`, `SOUND.MID`, atau `SOUND.SCZ` dan menimpa ekspor sebelumnya.
- Ekspor WAV me-render seluruh lagu, jadi aplikasi berhenti merespons sampai selesai.
- Belum ada perekaman dari mikrofon. Plugin pihak ketiga (VST3, CLAP) tidak didukung.
- Berkas MIDI dibuka dengan tempo pertamanya saja, dalam birama 4/4.

## English

### Getting started
Open **SoundCraft** from the Start Menu, or run `run soundcraft` in the console; `--open <file>` opens a `.scraftz` session or a `.mid` file. The demo song loads by itself. Press `Space` or **Play** to hear it. On a computer without a sound card, the playhead and meters run silently. On a computer that is slower than the song, SoundCraft prepares the sound first (the status bar shows how far it is) and then plays it without breaks. After a change to the song, the sound is prepared again.

### Three screens
- **Arrange**: all tracks and clips on a timeline. Drag a clip to move it (it snaps to 1/16). Click or drag the ruler to move the playhead.
- **Mixer**: one strip per track with a fader, pan, mute (M), solo (S), plugins and a meter. Drag a fader to set the volume.
- **Piano Roll**: the notes of the selected track. Click an empty cell to write a note, drag a note to move it, click a note to remove it.

### Ribbon tabs
| Tab | Contents |
|---|---|
| File | Reset the song, export WAV / MIDI / session |
| Home | Play, start, loop, tempo, Undo/Redo, mute, solo, volume, pan |
| Track & MIDI | Add a synth or drums, delete a track, quantize to 1/16, transpose |
| Effects | EQ, compressor, drive, chorus, delay and room reverb for the selected track |
| View | Choose a screen, zoom, screen size |

The keys are the same as in the table above. Use lower-case letters for the letter keys.

### Limits
- Exports from the Ribbon are written to `/disk/DOCS/SOUND.WAV`, `SOUND.MID` or `SOUND.SCZ` and replace the previous export.
- WAV export renders the whole song, and the app does not respond until it is done.
- There is no microphone recording yet. Third-party plugins (VST3, CLAP) are not supported.
- MIDI files are opened with their first tempo only, in 4/4.

## Opsi Baris Perintah / Command Line
| Opsi / Option | Arti / Meaning |
|---|---|
| `--open <berkas.scraftz\|.mid>` | Buka berkas / open a file |
| `--export <berkas.wav\|.mid\|.scraftz>` | Ekspor lalu keluar / export and exit |
| `--play` | Langsung memutar / start playing |
| `--view <arrange\|mixer\|roll>` | Layar awal / first screen |
| `--select <drums\|bass\|pad\|pluck\|lead\|rain\|reverb\|master>` | Trek terpilih / selected track |
| `--bar <0..16>`, `--zoom <100..800>`, `--ribbon-tab <0..4>`, `--drawer` | Posisi, zoom, tab, panel / position, zoom, tab, panel |
| `--lang <id\|en>`, `--theme <dark\|light>` | Bahasa, tema / language, theme |
| `--device <auto\|phone\|tablet\|desktop\|tv>`, `--size <w> <h>` | Tata letak layar / screen layout |
| `--selftest` | 13 uji otomatis / 13 automatic checks |
