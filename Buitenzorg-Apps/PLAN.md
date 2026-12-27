# PLAN.md — Roadmap Ekosistem Aplikasi Buitenzorg-Apps

> Roadmap pengembangan aplikasi sehari-hari (**Kerja**, **Belajar**, dan **Bermain/Hiburan**) untuk melengkapi ekosistem **[Buitenzorg OS](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg)**.
>
> Pedoman standar repo: [Instructions.txt](Instructions.txt) · Tracking progres harian: [Progress.md](Progress.md) · Katalog terpasang: [README.md](README.md)
>
> **Tanggal Analisa & Penyusunan:** 27 Desember 2026

---

## Ringkasan Eksekutif

Buitenzorg OS sudah memiliki fondasi sistem operasi dan rangkaian **44+ aplikasi bawaan** (plus 5 paket resmi di Marketplace) yang kuat di level inti: penjelajah berkas, catatan Markdown, kalkulator ilmiah, peramban web modern (`Peramban`), IDE (`Studio`), pemutar musik/video/gambar, pembaca PDF/EPUB, klien IRC, Al-Qur'an, subsistem AI lokal & awan, serta koleksi game arcade/retro.

Namun, ketika pengguna memakai Buitenzorg OS secara penuh sebagai komputer harian untuk **bekerja**, **belajar**, dan **bermain/hiburan**, masih terdapat kesenjangan nyata pada:
- **Peramban Web Modern Penuh**: `Peramban` bawaan (`NetSurf` + `QuickJS-ng`, 7–8 MB) sangat cepat dan ringan, namun masih terbatas untuk web modern/SPA berat (belum ada WebAssembly, `<video>`/`<audio>`, WebGL, HTTP/2, `:has()`, serta JS + layout masih satu thread). Oleh karena itu, port **Servo** ("Peramban 2") masuk sebagai proyek *flagship* utama.
- **Produktivitas Perkantoran & Harian**: spreadsheet, pengolah dokumen WYSIWYG, presentasi, kalender/agenda, Kanban, email, brankas sandi, dan pembukuan.
- **Perangkat Belajar Interaktif**: flashcard *spaced repetition*, kamus offline, kalkulator grafik, latihan mengetik, mind-map, serta lab kimia/geografi.
- **Hiburan & Kreasi Modern**: catur, sudoku, permainan kata, studio pixel art, beat sequencer/mini-DAW, pembaca RSS, tower defense, game balap, roguelike, dan emulator handheld.

Dokumen ini memetakan:
1. **Audit Lengkap Built-in Apps Buitenzorg OS** sebagai *baseline* agar tidak terjadi duplikasi.
2. **Roadmap 38 Aplikasi Baru** (termasuk proyek *flagship* port **Browser Servo**) yang disusun berdasarkan 3 pilar kebutuhan harian (**Kerja & Web Modern**, **Belajar**, **Bermain/Hiburan**).
3. **Pentahapan Rilis (Wave 0 – Wave 4)** dan rekomendasi bahasa resmi Buitenzorg OS (**C# .NET Managed JIT**, **Blood**, **Rust**, **Zig**, **C**, **JS/TS/Python**, **Web**).
4. **Standar Kualitas (*Definition of Done*)** sesuai [Instructions.txt](Instructions.txt).

---

## 1. Audit Built-in Apps Buitenzorg OS (Baseline Saat Ini)

Berdasarkan audit langsung terhadap `Buitenzorg/kernel/bzkernel/src/wm.rs`, `pkg.rs`, `userland/clr-apps/`, `userland/browser/`, `userland/c/doom/`, dan `marketplace/INDEX.TXT`, berikut inventaris aplikasi yang **sudah tersedia**:

### 1.1. Kantor & Produktivitas (9 Built-in + 1 Marketplace + 1 Buitenzorg-Apps)

| Kode / Paket | Nama | Kategori OS | Kemampuan Saat Ini |
|---|---|---|---|
| `mnotes` | **Catatan** | Kantor | Editor Markdown 2-panel (tulis/split/pratinjau), cari & ganti, undo/redo, simpan otomatis |
| `mcalc` | **Kalkulator** | Kantor | Mode Standar, Ilmiah (trig/log/faktorial), Programmer (HEX/DEC/OCT/BIN), memori & riwayat |
| `mfiles` | **Berkas** | Kantor | Penjelajah berkas, Quick Access, breadcrumb, grid/detail, pratinjau gambar, kompresi/ekstrak arsip |
| `mstudio` + `mcsc` | **Buitenzorg Studio** | Kantor | IDE 60 template (C#, CSX, JS, TS, Python, SH), IntelliSense, debugger (F6), pack `.bzpkg` (F8), compiler `csc` di perangkat |
| `peramban` (`mweb`) | **Peramban** | Kantor | Browser native (NetSurf + QuickJS-ng + curl/MbedTLS + HarfBuzz), HTML5/CSS/ES2023/SVG, tab, markah, mode `--app` |
| `masisten` | **Asisten AI** | Kantor | Antarmuka LLM lokal (`/disk/STORIES.GGU`) + Computer Vision |
| `mgenai` | **Galeri GenAI** | Kantor | AI generatif lokal & awan (`Buitenzorg.AI`): obrolan, gambar, suara, keputusan, baca gambar |
| `mobrol` | **Obrolan** | Kantor | Klien chat IRC (RFC 1459/2812, TLS 6697, kanal & pesan pribadi) |
| `mquran` | **Al-Qur'an** | Kantor | Mushaf Arab RTL (`rustybuzz`), terjemahan, tafsir, pencarian, murattal per ayat |
| `fokus` *(Marketplace)* | **Fokus** | Produktivitas | Timer kerja Pomodoro dengan kebun tanaman |
| **Adwam** *(Buitenzorg-Apps ✅)* | **Adwam** | `Lifestyle` | Ibadah harian Muslim 100% offline: jadwal shalat, kiblat, 75.561 masjid, 406 doa, tasbih, hafalan Leitner |

### 1.2. Multimedia & Kreasi (8 Built-in)

| Kode / Paket | Nama | Kategori OS | Kemampuan Saat Ini |
|---|---|---|---|
| `mmusik` | **Musik** | Multimedia | Pemutar ala Winamp (WAV/FLAC/MP3/Ogg/Opus/MIDI), 4 visualizer live, 5-band EQ, antrean putar |
| `mvideo` | **Video** | Multimedia | Pemutar ala VLC (AVI/MKV/WebM/MP4/MOV, VP8/VP9/MJPEG, Opus/Vorbis/MP3/PCM), SRT/VTT, kecepatan, playlist |
| `mimage` | **Gambar** | Multimedia | Penampil foto, EXIF, GIF animasi, 16 filter SIMD artistik, ekspor PNG/JPG/BMP & konversi massal |
| `mpaint` | **Paint** | Multimedia | Aplikasi gambar coretan garis sederhana (palet warna, ukuran kuas, undo, bersihkan) |
| `mpiano` | **Piano** | Multimedia | Keyboard piano sintetis 1 oktaf (C4–C5) |
| `mrekam` | **Perekam Suara** | Multimedia | Perekam mikrofon 48 kHz stereo ke WAV + pemutaran ulang |
| `mradio` | **Radio & Podcast** | Multimedia | Streaming radio internet (Icecast/SHOUTcast) & langganan podcast |
| `mgallery` | **Galeri Kontrol** | Multimedia | Katalog live semua kontrol `Buitenzorg.UI` |

### 1.3. Permainan & Hiburan (16 Built-in + 1 Marketplace)

| Kode / Paket | Nama | Kategori OS | Kemampuan Saat Ini |
|---|---|---|---|
| `mbaca` | **Baca** | Hiburan | Pembaca dokumen & e-book multi-format: PDF 1.x, EPUB, komik CBZ, Markdown, HTML, TXT |
| `m2048` | **2048** | Permainan | Puzzle geser ubin 2048 |
| `mxox` | **Tic-Tac-Toe** | Permainan | XOX lawan komputer (acak / minimax) |
| `mular` | **Ular** | Permainan | Snake animasi halus, 5 level kebun, buah bonus & musuh kumbang opsional |
| `mranjau` | **Ranjau** | Permainan | Minesweeper 4 preset kesulitan, smiley interaktif, chord |
| `mbata` | **Bata** | Permainan | Pemecah bata (Breakout/Arkanoid) |
| `mbalok` | **Balok** | Permainan | Susun balok jatuh (Tetris-style) |
| `mkartu` | **Kartu** | Permainan | Klondike Solitaire |
| `mlompat` | **Lompat Kodok** | Hiburan | Platformer 2D (`Buitenzorg.Game`) |
| `mbuah` | **Panen Buah 3D** | Permainan | Game 3D tangkap buah (`Buitenzorg.Three`) |
| `mlabirin` | **Labirin Kebun** | Hiburan | Labirin 3D first-person raycast |
| `mruang` | **Ruang 3D** | Hiburan | Demo adegan 3D interaktif |
| `mtaman` | **Taman Main** | Hiburan | Mini-game, galeri animasi 2D/3D, dan peliharaan virtual (SkiaSharp / System.Drawing) |
| `mchip8` | **CHIP-8** | Hiburan | Emulator CHIP-8 (1977) + 2 program orisinal |
| `mnes` | **NES** | Hiburan | Emulator 6502/PPU/APU + 8 cartridge arcade homebrew orisinal |
| `doom` | **DOOM** | Permainan | Port native C Freedoom |
| `congklak` *(Marketplace)* | **Congklak** | Permainan | Permainan papan tradisional Nusantara (lawan AI / 2 pemain) |

### 1.4. Utilitas, Pengaturan & Developer Showcase (11 Built-in + 3 Marketplace)

- **Utilitas & Sistem:** `mpasar` (Pasar / App Store), `mpasang` (Pemasang `.bzpkg`), `mclock` (Jam Dunia/Stopwatch/Timer/Kalender statis), `mtasks` (Task Manager & Layanan), `mkonsol` (Terminal multi-tab modern 24-bit/Sixel), `munduh` (Download Manager resumable), `mhwlab` (Lab Perangkat Raspberry Pi), `msetting` (Pengaturan), `mwaktu` (Tanggal & Waktu), `mjaring` (Jaringan Ethernet/Wi-Fi), `mtanam` (Pemasang OS Live).
- **Developer Showcase:** `managed` (Folder Managed Apps), `mgpu` (Lab GPU), `mavalon` (Avalonia 11), `mxaml` (Formulir XAML), `mlbench` (`langbench` 9 bahasa), `etalase-pretty`, `etalase-razor`, `etalase-spectre`.

### 1.5. Ringkasan Kesenjangan (Gap Analysis)

| Pilar Harian | Sudah Kuat di OS | Celah Utama yang Belum Ada |
|---|---|---|
| **Kerja, Web Modern & Produktivitas** | File manager, catatan Markdown, browser ringan (`Peramban` NetSurf 8 MB), kalkulator, IDE, terminal, AI API | **Peramban Web Modern Penuh (Port Servo)** untuk SPA/WASM/CSS modern, **Office suite** (Spreadsheet, Word WYSIWYG + PDF, Presentasi), **Kalender/Agenda + pengingat**, **Kanban/Task Manager**, **Kontak**, **Klien Email**, **Password Manager + 2FA**, **Keuangan/Invoice**, **REST/WS API Client**, **DevKit utilitas**, **Editor Vektor/Diagram**, **Clipboard + Anotasi Screenshot**, **Konverter Satuan/Kurs** |
| **Belajar & Edukasi** | Pembaca PDF/EPUB, Al-Qur'an, Adwam, Studio/IDE, Asisten AI | **Flashcard Spaced Repetition (Anki-style)**, **Kamus Offline (KBBI + EN↔ID)**, **Kalkulator Grafik 2D/Matematika**, **Tabel Periodik & Lab Kimia**, **Latihan Mengetik 10 Jari**, **Mind-Map / Peta Pikiran**, **Atlas Dunia/Nusantara + Kuis**, **Tutor Belajar & Generator Kuis AI**, **Pelatih Teori Musik & Metronom** |
| **Bermain, Kreasi & Hiburan** | Arcade retro (Snake, Tetris, Minesweeper, Breakout, Solitaire, Platformer), NES/CHIP-8/DOOM, Musik/Video/Gambar/Radio | **Catur FIDE + AI**, **Sudoku + Daily Puzzle**, **Tebak Kata (Wordle ID/EN)**, **Papan Klasik (Othello/Dam/Connect4)**, **Pixel Art & Sprite Animator**, **Beat Sequencer / Mini DAW**, **Audio Waveform Editor**, **RSS/Atom News Reader**, **Prakiraan Cuaca**, **Jurnal Harian & Habit Tracker**, **Tower Defense**, **Game Balap**, **Dungeon Roguelike**, **Emulator Game Boy / GBC** |

---

## 2. Daftar Aplikasi yang Direncanakan (38 Aplikasi)

Seluruh bahasa pemrograman dan pustaka yang dipilih mengacu langsung pada kemampuan resmi Buitenzorg OS:
- **C# (.NET 10 Managed JIT / RustCLR)**: universal di `x86_64` / `aarch64` / `riscv64`, penuh akses ke `Buitenzorg.UI`, `Avalonia 11`, `SkiaSharp` (termasuk ekspor **PDF vektor**), `Buitenzorg.Game`, `Buitenzorg.Media`, `Buitenzorg.Net` (HTTP/HTTPS/TLS/WebSocket), `Buitenzorg.AI`, dan `Buitenzorg.Security.Cryptography`.
- **Blood (`v0.0.24` + `bz` SDK)**: native ELF super cepat untuk `x86_64` & `aarch64` — cocok untuk utilitas ringan, engine permainan berkecepatan tinggi, dan showcase ekosistem native.
- **Rust (`sdk/native/rust/bz`)**: native ELF performa tinggi untuk `x86_64` / `aarch64` / `riscv64` — ideal untuk emulator dan pemrosesan DSP/kriptografi berat.

---

### Pilar A — Kerja, Web Modern & Produktivitas Sehari-hari (15 Aplikasi)

| ID | Aplikasi & Path (`src/...`) | Wave | Prioritas | Bahasa / Stack | Kesenjangan yang Diisi & Fitur Utama |
|---|---|---:|---|---|---|
| `W-15` | **PerambanServo** (`Internet/PerambanServo`) *(Flagship Port)* | Wave 1 *(Track Flagship)* | `P0` | **Rust** + C++ (`servo` crate + SpiderMonkey + Stylo + `vello_cpu`/SWGL di atas `userland/posix` musl + `epoll` + `libbz.a`) | **Peramban Web Modern Penuh ("Peramban 2")**: port mesin **Servo** (selaras evaluasi `Buitenzorg/docs/browser-engines.id.md`) untuk melengkapi `Peramban` NetSurf 8 MB — menghadirkan **SpiderMonkey ES2025 + WebAssembly**, mesin CSS **Stylo** (Grid, Flexbox, `:has()`, variabel, animasi penuh), HTML5 & DOM modern untuk SPA berat, rasterizer software **`vello_cpu` / SWGL** tanpa wajib OpenGL hardware, mode embedder proses-tunggal terhubung ke `WIN_CREATE`/`WIN_BLIT`/input Buitenzorg, tab, markah, riwayat, unduhan, dan target `x86_64` + `aarch64` (`peramban-servo.bzpkg`). |
| `W-01` | **LembarKerja** (`Office/LembarKerja`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Spreadsheet / Pengolah Angka**: grid virtual sel (`A1..ZZ999`), formula engine (`SUM`, `AVG`, `IF`, `MIN`, `MAX`, `COUNT`, `VLOOKUP`, aritmetika & range), format angka/Rp/%, sortir & filter, impor/ekspor `.CSV`/`.TSV`/`.BZS`, grafik batang/garis/lingkaran & ekspor PDF/PNG. |
| `W-02` | **Naskah** (`Office/Naskah`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Pengolah Dokumen WYSIWYG**: format teks kaya (heading, tebal/miring/garis bawah, perataan, daftar, tabel, sisip gambar), pratinjau halaman A4/Letter, header/footer & nomor halaman, template surat resmi/CV/laporan, hitung kata, ekspor langsung ke **PDF vektor**, HTML, dan Markdown. |
| `W-03` | **Slaid** (`Office/Slaid`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Pembuat & Penampil Presentasi**: editor slide berbasis kanvas & outline, blok teks/poin/bentuk/gambar/kode, tema profesional, mode presenter (catatan pembicara + timer), presentasi layar penuh (`F5`), ekspor dek ke PDF/PNG. |
| `W-04` | **Kalender** (`Productivity/Kalender`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI`) | **Kalender, Agenda & Pengingat**: tampilan Bulan / Minggu / Hari / Agenda, acara berkategori warna, pengulangan (harian/mingguan/bulanan), notifikasi pengingat desktop (`NOTIFY`), hari libur nasional Indonesia, impor/ekspor standar `.ICS` (iCalendar). |
| `W-05` | **Tuntas** (`Productivity/Tuntas`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI`) | **Manajer Tugas & Papan Kanban**: proyek multipel, daftar tugas & sub-tugas, prioritas, tenggat waktu, tag, tampilan **Papan Kanban** (*Backlog → Dikerjakan → Tinjau → Selesai*), statistik produktivitas, simpan lokal JSON/Markdown. |
| `W-06` | **Kontak** (`Productivity/Kontak`) | Wave 3 | `P1` | C# JIT (`Buitenzorg.UI`) | **Buku Kontak & Direktori**: simpan nama, telepon, email, perusahaan, alamat, ulang tahun, grup, catatan, pencarian instan, impor/ekspor **vCard (`.VCF`)** & `.CSV`. |
| `W-07` | **Surat** (`Communication/Surat`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Net`) | **Klien Email Desktop**: multi-akun IMAP/POP3 + SMTP (TLS), folder Inbox/Sent/Drafts/Archive, pembaca teks & HTML aman, komposer balasan & lampiran berkas `/disk`, cache offline lokal. |
| `W-08` | **KunciBrankas** (`Security/KunciBrankas`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Security.Cryptography`) | **Password Manager & 2FA TOTP**: brankas offline terenkripsi (ChaCha20/AES + PBKDF2/HMAC), simpan akun login/catatan rahasia/kartu, generator sandi kuat, **Authenticator TOTP (RFC 6238)** real-time, auto-lock & auto-clear clipboard. |
| `W-09` | **KasHarian** (`Finance/KasHarian`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Keuangan Pribadi & Pembukuan UMKM**: catat pemasukan/pengeluaran multi-dompet, anggaran bulanan, grafik tren & kategori, tagihan berulang, generator **Invoice & Kwitansi PDF**, ekspor CSV laporan keuangan. |
| `W-10` | **ApiLab** (`Developer/ApiLab`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Net` + `WebSocket`) | **Klien REST API & WebSocket**: ala Postman/Bruno — kirim HTTP/HTTPS (`GET`/`POST`/`PUT`/`PATCH`/`DELETE`), header, auth Bearer/Basic, body JSON/Form, penampil respons JSON terformat & timing, koleksi & variabel lingkungan, tester WebSocket live. |
| `W-11` | **DevKit** (`Developer/DevKit`) | Wave 3 | `P1` | **Blood** (`desktop-blood`) atau C# JIT | **Swiss-Army Knife Pengembang**: pembanding teks side-by-side (*Diff*), formatter/validator JSON, penguji Regex interaktif, dekoder JWT/Base64/URL, generator Hash (SHA-256/MD5) & UUID, konverter Epoch Timestamp, pemilih warna HEX/RGB/HSL, parser Cron. |
| `W-12` | **SketsaVektor** (`Graphics/SketsaVektor`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Editor Vektor, Diagram & Whiteboard**: jauh melampaui `MPaint` — kanvas tak terbatas, objek vektor (kotak, elips, panah berkonektor, poligon, teks, kurva Bezier), multi-layer, *snap-to-grid*, template flowchart/ERD/arsitektur/wireframe, ekspor **SVG / PNG / PDF**. |
| `W-13` | **KlipLayar** (`Utilities/KlipLayar`) | Wave 3 | `P2` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Manajer Clipboard & Anotasi Screenshot**: riwayat teks salinan (pin & cari cepat) + editor anotasi tangkapan layar `/disk/LAYAR/*.BMP` (potong/crop, panah, kotak sorot, penomoran langkah, blur sensor data sensitif, simpan PNG/JPG). |
| `W-14` | **Konversi** (`Utilities/Konversi`) | Wave 3 | `P2` | **Blood** (`desktop-blood`) atau C# JIT | **Konverter Satuan & Mata Uang**: konversi instan 15+ kategori (panjang, massa, suhu, luas, volume, kecepatan, data biner/desimal, tekanan, energi, waktu, sudut, masak) + konverter kurs mata uang (cache offline + pembaruan opsional online). |

---

### Pilar B — Belajar, Riset & Pengembangan Diri (9 Aplikasi)

| ID | Aplikasi & Path (`src/...`) | Wave | Prioritas | Bahasa / Stack | Kesenjangan yang Diisi & Fitur Utama |
|---|---|---:|---|---|---|
| `L-01` | **IngatKartu** (`Education/IngatKartu`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI`) | **Flashcard & Spaced Repetition (Anki-style)**: penjadwalan ulang pintar **SM-2 / FSRS**, dek kustom (teks Markdown, gambar, audio), mode balik kartu & ketik jawaban, impor/ekspor `.CSV`/`.TSV`, dek awal bawaan (Inggris, Jepang Kana, Sains, Istilah IT), heatmap belajar & streak harian. |
| `L-02` | **KamusNusantara** (`Education/KamusNusantara`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI`) | **Kamus Offline & Penerjemah**: pencarian super cepat 100% offline **KBBI ringkas + Inggris↔Indonesia + Sinonim/Antonim**, saran kata (*fuzzy search*), tanda buku & riwayat, *Kata Hari Ini*, serta mode terjemahan kalimat opsional via `Buitenzorg.AI`. |
| `L-03` | **GrafikaMath** (`Education/GrafikaMath`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Kalkulator Grafik & Lab Matematika (Desmos-lite)**: plot multi-fungsi 2D (`y = f(x)`), polar & parametrik dengan zoom/pan mulus, cari titik potong/akar/ekstremum otomatis, turunan & integral numerik, kalkulator matriks & SPL, statistik deskriptif & regresi linear, tabel nilai. |
| `L-04` | **UnsurKimia** (`Education/UnsurKimia`) | Wave 3 | `P2` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Tabel Periodik & Lab Kimia Interaktif**: 118 unsur lengkap offline (massa atom, konfigurasi elektron, visualisasi orbital Bohr, titik leleh/didih, tren periodik warna heatmap), kalkulator massa molar rumus kimia (mis. `H2SO4`), penyeimbang persamaan reaksi otomatis, kuis unsur. |
| `L-05` | **KetikCepat** (`Education/KetikCepat`) | Wave 1 | `P0` | **Blood** (`desktop-blood`) atau C# JIT | **Pelatih Mengetik 10 Jari**: kurikulum bertahap (home row → huruf → angka → tanda baca → paragraf ID/EN → cuplikan kode C#/Rust/Blood), peta keyboard interaktif + warna panduan jari, statistik **WPM** & akurasi real-time, deteksi tombol terlemah, tes 1 menit & riwayat skor. |
| `L-06` | **PetaPikir** (`Education/PetaPikir`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Mind-Map & Peta Pengetahuan**: buat cabang pikiran visual (layout radial/pohon otomatis), ikon & kode warna, catatan detail per simpul, lipat/buka cabang, navigasi keyboard cepat (`Tab`/`Enter`), ekspor ke Markdown outline, PNG, dan PDF. |
| `L-07` | **AtlasDunia** (`Education/AtlasDunia`) | Wave 3 | `P2` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Atlas Vektor Nusantara & Dunia + Kuis**: peta vektor interaktif 100% offline (38 provinsi Indonesia + 195 negara dunia), profil ibu kota/populasi/bahasa/zona waktu/bendera, mode kuis tebak lokasi di peta, tebak bendera, dan tebak ibu kota. |
| `L-08` | **TutorBelajar** (`Education/TutorBelajar`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.AI`) | **Asisten Belajar & Generator Kuis AI**: manfaatkan OS AI-native — muat catatan pelajaran `.MD`/`.TXT`, buat ringkasan poin penting, hasilkan latihan soal pilihan ganda/isian otomatis, mode tanya-jawab Socratic (lokal maupun cloud API), dan pelacakan penguasaan materi. |
| `L-09` | **NadaLatih** (`Education/NadaLatih`) | Wave 3 | `P2` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Media`) | **Teori Musik, Metronom & Ear Training**: metronom presisi (30–240 BPM, birama 2/4–7/8, aksen ketukan), generator nada referensi/tuner, kamus akor & tangga nada visual (keyboard 3 oktaf + fretboard gitar), dan latihan tebak interval/akor berbasis audio. |

---

### Pilar C — Bermain, Kreasi Santai & Hiburan (14 Aplikasi)

| ID | Aplikasi & Path (`src/...`) | Wave | Prioritas | Bahasa / Stack | Kesenjangan yang Diisi & Fitur Utama |
|---|---|---:|---|---|---|
| `P-01` | **Catur** (`Games/Catur`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI`) atau **Blood** (`desktop-blood`) | **Catur Nusantara (FIDE Lengkap)**: aturan penuh (rokade, *en passant*, promosi, remis 50 langkah/3× repetisi), engine AI Alpha-Beta + Quiescence (5 tingkat ELO), mode 2 pemain lokal, jam catur (Blitz/Rapid/Klasik), riwayat notasi SAN/PGN, petunjuk langkah, dan paket **50+ teka-teki catur** offline. |
| `P-02` | **Sudoku** (`Games/Sudoku`) | Wave 1 | `P0` | C# JIT (`Buitenzorg.UI`) | **Sudoku & Teka-Teki Logika**: generator papan solusi tunggal (Mudah/Sedang/Sulit/Ahli), catatan pensil (*candidates*), sorotan baris/kolom/angka sama, deteksi kesalahan opsional, petunjuk logis (*smart hint*), undo tak terbatas, timer, dan **Tantangan Harian** (*Daily Puzzle*). |
| `P-03` | **TebakKata** (`Games/TebakKata`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI`) | **Permainan Kata Harian (Wordle/Katla + Cari Kata)**: mode 5-huruf harian & bebas dengan kamus Bahasa Indonesia dan Inggris 100% offline, keyboard visual, statistik streak & distribusi tebakan, plus mode *Word Search* (Cari Kata di kisi huruf). |
| `P-04` | **PapanKlasik** (`Games/PapanKlasik`) | Wave 3 | `P2` | C# JIT (`Buitenzorg.Game`) atau **Blood** | **Koleksi Permainan Papan Strategi**: 3 permainan papan abadi dalam 1 aplikasi — **Othello (Reversi)**, **Dam (Checkers)**, dan **Empat Beruntun (Connect Four)** — masing-masing dengan AI 3 level, mode 2 pemain, undo, dan rekor kemenangan. |
| `P-05` | **PikselKarya** (`Graphics/PikselKarya`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `SkiaSharp`) | **Studio Pixel Art & Animator Sprite**: kanvas 16×16 hingga 128×128 dengan zoom/grid, Pensil/Penghapus/Ember Isi/Eyedropper/Garis/Kotak/Lingkaran, cermin simetri X/Y, multi-layer, timeline animasi + *onion skinning*, palet warna retro, ekspor PNG, Sprite Sheet, dan kode siap tempel untuk `Buitenzorg.Game`! |
| `P-06` | **IramaBeat** (`Multimedia/IramaBeat`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Media`) | **Beat Sequencer & Pembuat Musik Chiptune**: step sequencer 16-langkah × 4 track (Drum Kit sintetis + Bass + Lead Chiptune + Pad), kontrol BPM/Swing/Volume/Mute/Solo, preset genre (Lo-Fi, Chiptune, Pop, Nusantara), pemutaran loop real-time, ekspor karya ke **`.WAV`** & **`.MID`**. |
| `P-07` | **PotongAudio** (`Multimedia/PotongAudio`) | Wave 4 | `P2` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Media`) | **Editor Waveform Audio Ringkas**: muat berkas WAV/MP3/Ogg/Opus, tampilkan gelombang suara (*waveform*) yang dapat di-zoom, pilih rentang untuk potong (*trim/cut*), *fade-in/fade-out*, normalisasi volume, ubah kecepatan/pitch, simpan ke WAV. |
| `P-08` | **KabarFeed** (`Internet/KabarFeed`) | Wave 2 | `P1` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Net`) | **Pembaca Berita & Blog RSS/Atom**: agregator RSS 2.0 & Atom offline-first tanpa gangguan iklan, manajemen langganan & folder topik, mode baca bersih tipografi nyaman, tandai dibaca/simpan favorit, baca offline, impor/ekspor **OPML**. |
| `P-09` | **Cuaca** (`Lifestyle/Cuaca`) | Wave 3 | `P2` | C# JIT (`Buitenzorg.UI` + `Buitenzorg.Net`) | **Prakiraan Cuaca & Kondisi Langit**: cuaca multi-kota via API terbuka (Open-Meteo tanpa API key) + cache offline, suhu & terasa seperti, prakiraan per jam (24j) & 7 hari, angin/kelembapan/UV, matahari terbit-terbenam & fase bulan, latar visual kondisi langit. |
| `P-10` | **JurnalHarian** (`Lifestyle/JurnalHarian`) | Wave 3 | `P2` | C# JIT (`Buitenzorg.UI`) | **Jurnal Pribadi, Mood & Habit Tracker**: tulis refleksi harian, pencatat suasana hati (*mood*), pelacak kebiasaan rutin (olahraga, minum air, baca buku, dll.) dengan kalender streak visual & ringkasan bulanan, opsional kunci PIN. |
| `P-11` | **BentengKebun** (`Games/BentengKebun`) | Wave 4 | `P2` | C# JIT (`Buitenzorg.Game`) | **Tower Defense Strategi Bertema Kebun Raya**: lindungi taman dari gelombang hama dengan berbagai menara botani unik (pemanah duri, embun perlambat, serbuk area, kantong semar), sistem upgrade 3 tingkat, 5 peta berbeda, penyimpanan progres, dan dukungan percepatan 2×. |
| `P-12` | **BalapNusantara** (`Games/BalapNusantara`) | Wave 4 | `P2` | **Blood** (`desktop-blood`) atau **Rust** | **Game Balap Retro Top-Down / Pseudo-3D**: fisika kemudi & drift responsif, 4 lintasan tematik (Sirkuit Bogor, Jalur Pantura, Pantai Selatan, Kota Malam), mode Balap AI & Time Trial dengan ghost, efek suara mesin sintetis, dukungan keyboard & gamepad USB (`RawKey.Pad*`). |
| `P-13` | **RimbaQuest** (`Games/RimbaQuest`) | Wave 4 | `P2` | **Blood** (`desktop-blood`) atau C# JIT | **Dungeon Roguelike & Petualangan RPG**: eksplorasi ruang bawah tanah/rimba prosedural berbasis giliran, sistem inventaris/senjata/ramuan, pertarungan taktis, bos lantai, permadeath + leaderboard, serta opsi narasi dinamis ditenagai `Buitenzorg.AI`. |
| `P-14` | **BoyEmu** (`Games/BoyEmu`) | Wave 4 | `P2` | **Rust** (`sdk/native/rust/bz`) atau **Blood** | **Emulator Game Boy / Game Boy Color**: emulasi CPU SM83, PPU (palet klasik DMG hijau & warna GBC), dan APU audio 4-kanal; disertai cartridge homebrew legal/orisinal bawaan, dukungan memuat `.GB`/`.GBC` dari `/disk`, save state, dan kontrol keyboard/gamepad USB. |

---

## 3. Rencana Teknis Khusus: Port Browser Servo (`W-15` — `Internet/PerambanServo`)

Mengacu pada evaluasi resmi **`Buitenzorg/docs/browser-engines.id.md`**, **Servo** adalah kandidat terbaik dan paling realistis untuk menghadirkan peramban web modern penuh di Buitenzorg OS karena mendukung **mode embedder proses-tunggal**, memiliki rasterizer software CPU (**`vello_cpu` / SWGL**), serta cocok dengan lapisan `userland/posix` Buitenzorg OS yang kini sudah menyediakan **musl + pthread + futex + socket + `epoll` penuh**.

### Tahapan Eksekusi Port Servo
1. **Tahap S1 — Toolchain & Cross-Compile `mozjs_sys` (SpiderMonkey) + `servo` ke Sysroot `musl` Buitenzorg**
   - Siapkan lingkungan build Linux/WSL2 untuk kompilasi silang Rust + C++ (`mozjs_sys` non-JIT / konfigurasi statis) ke sysroot `userland/posix` (`libbz.a` + musl, non-PIE `user.ld`, target awal `x86_64`, dilanjutkan `aarch64`).
   - Matikan fitur yang bergantung pada stack GPU/multimedia berat (WebGL, WebGPU, WebXR, GStreamer) dan aktifkan rasterizer software **`vello_cpu`** / SWGL + `opt-level = "z"` + strip untuk menekan ukuran biner (~45–85 MB).
   - Verifikasi seluruh simbol POSIX/C++ yang dibutuhkan `servo` + `mozjs_sys` ter-resolve bersih terhadap `userland/posix` (tambahkan shim di `userland/posix` bila masih ada syscall minor yang belum ada).
2. **Tahap S2 — Lapisan Embedder Buitenzorg OS (`Window` + `WIN_BLIT` + Input + Font/TLS)**
   - Implementasikan trait embedder Servo yang menghubungkan framebuffer software `vello_cpu`/SWGL ke `WIN_CREATE` / `WIN_BLIT` / `WIN_PRESENT` serta merutekan event pointer, scroll, keyboard, dan resize Buitenzorg OS (~1.000–2.000 baris Rust).
   - Hubungkan pemuatan font sistem (Noto/Arimo/Tinos di `/disk/PERAMBAN` atau `/disk/FONTS`) dan bundel sertifikat root TLS untuk HTTPS.
3. **Tahap S3 — Antarmuka Peramban Lengkap & Uji Situs Nyata di QEMU**
   - Bangun chrome browser: bilah alamat, multi-tab, navigasi mundur/maju/muat ulang, markah, riwayat, unduhan ke `/disk/UNDUHAN`, pintasan keyboard, dan `--selftest` terhadap server web lokal.
   - Uji stabilitas RAM & performa render di QEMU (`≥512 MiB` RAM) untuk halaman HTML5, CSS Grid/Flexbox/`:has()`, JavaScript ES2025, WebAssembly, dan aplikasi SPA modern.
4. **Tahap S4 — Pengemasan & Distribusi (`packages/Internet/PerambanServo/`)**
   - Kemas sebagai **`peramban-servo.bzpkg`** (atau artefak paket khusus untuk image desktop berkapasitas besar, mengingat biner ~45–85 MB melebihi batas unggah BZDP 8 MiB sehingga dipasang via `/disk`, USB, atau `bz repo` HTTP), lengkap dengan `README.md`, dokumentasi arsitektur/build, tangkapan layar QEMU, dan materi marketing.
   - `Peramban` bawaan (NetSurf 8 MB) tetap dipertahankan sebagai opsi ultra-ringan untuk ISO pemasang dan perangkat dengan memori terbatas.

---

## 4. Pentahapan Rilis (Release Waves)

| Gelombang | Fokus Utama | Jumlah App | Daftar Aplikasi | Status |
|---|---|---:|---|---|
| **Wave 0** | Fondasi Ekosistem & Aplikasi Perdana | 1 app + 1 tool | `Lifestyle/Adwam`, `tools/app-browser`, katalog `README.md`, `.gitignore` | ✅ **Selesai** |
| **Wave 1** | **Esensial Harian (`P0`) + Flagship Web Modern** — produktivitas inti, belajar inti, 2 puzzle abadi, & port **Servo** | **11** | `PerambanServo` *(Flagship)*, `LembarKerja`, `Naskah`, `Kalender`, `Tuntas`, `KunciBrankas`, `IngatKartu`, `KamusNusantara`, `KetikCepat`, `Catur`, `Sudoku` | 🔜 **Berikutnya** |
| **Wave 2** | **Produktivitas, Edukasi & Kreasi Menengah (`P1`)** | **12** | `Slaid`, `Surat`, `KasHarian`, `ApiLab`, `SketsaVektor`, `GrafikaMath`, `PetaPikir`, `TutorBelajar`, `TebakKata`, `PikselKarya`, `IramaBeat`, `KabarFeed` | ⏳ Direncanakan |
| **Wave 3** | **Utilitas Harian, Sains & Gaya Hidup (`P1/P2`)** | **10** | `Kontak`, `DevKit`, `KlipLayar`, `Konversi`, `UnsurKimia`, `AtlasDunia`, `NadaLatih`, `PapanKlasik`, `Cuaca`, `JurnalHarian` | ⏳ Direncanakan |
| **Wave 4** | **Hiburan Lanjutan & Showcase Performa Native (`P2`)** | **5** | `PotongAudio`, `BentengKebun`, `BalapNusantara`, `RimbaQuest`, `BoyEmu` | ⏳ Direncanakan |

> **Ringkasan Distribusi:**
> - **Total Aplikasi Roadmap Baru:** **38 aplikasi** (15 Kerja, Web Modern & Produktivitas · 9 Belajar & Edukasi · 14 Bermain, Kreasi & Hiburan)
> - **Total Jika Termasuk Wave 0:** **39 aplikasi Buitenzorg OS** + **1 aplikasi pendukung lintas-OS (`Buitenzorg App Browser`)**

---

## 5. Standar Struktur Kategori Repository

Setiap aplikasi baru wajib mengikuti struktur 2 tingkat sesuai [Instructions.txt](Instructions.txt) agar otomatis terdeteksi oleh **`Buitenzorg App Browser`**:

```text
src/<Kategori>/<NamaAplikasi>/
├── app.manifest                 # Manifest resmi Buitenzorg OS (id, name, type, language, permissions, dll.)
├── icon.png                     # Ikon aplikasi beresolusi bersih
├── README.md                    # Penjelasan fitur, asal (Original vs Port/Clone + atribusi), cara build & jalankan
├── docs/
│   ├── architecture.md          # Arsitektur teknis & keputusan desain
│   ├── user-guide.md            # Panduan pemakaian & pintasan keyboard
│   ├── testing.md               # Hasil self-test PC & verifikasi QEMU Buitenzorg OS
│   ├── screenshot/              # Minimal 2-5 screenshot live dari emulator Buitenzorg OS (QEMU)
│   └── marketing/               # Grafis siap posting media sosial (MCP Rodin / GPT Image Flare) + marketing-copy.md
└── ... (kode sumber & aset)

packages/<Kategori>/<NamaAplikasi>/
├── <namaapp>.bzpkg              # Paket installer universal / multi-arch siap pasang via bz install / Pemasang
├── <namaapp>.bzpkg.sha256       # Checksum SHA-256 terverifikasi
└── README.md                    # Panduan instalasi singkat
```

Kategori resmi yang digunakan pada `src/` dan `packages/`:
`Office`, `Productivity`, `Communication`, `Finance`, `Security`, `Developer`, `Education`, `Games`, `Graphics`, `Multimedia`, `Internet`, `Lifestyle`, `Utilities`.

---

## 6. Definition of Done (DoD) Setiap Aplikasi

Sebuah aplikasi baru baru boleh ditandai `[x]` (**Selesai**) di [Progress.md](Progress.md) apabila seluruh kriteria berikut terpenuhi:

1. **Bahasa & Toolchain Resmi**: Dibangun dengan bahasa yang didukung resmi Buitenzorg OS (`C#`, `Blood`, `Rust`, `Zig`, `C`, `JS/TS/Python`, atau `Web`) tanpa dependensi eksternal terlarang.
2. **Kualitas UI/UX & Multi-Bahasa (Wajib ID + EN)**: Tampilan modern, responsif, mendukung tema gelap/terang, **minimal mendukung 2 bahasa (Bahasa Indonesia & English)** — mengikuti pengaturan bahasa OS (`SETTING LANGUAGE`) maupun dapat diganti langsung di dalam aplikasi — serta pintasan keyboard yang rapi dan tidak membeku (*non-blocking* saat I/O/jaringan).
3. **Verifikasi Otomatis (`--selftest`)**: Lulus 100% uji otomatis di PC **dan** di emulator **Buitenzorg OS (QEMU)** dengan penanda `MILESTONE: <APP> OK`.
4. **Kemasan Installer (`.bzpkg`)**: Berhasil dikemas dengan `bz pack` (ukuran di bawah batas pengunggahan/distribusi wajar, terpasang mulus via `bz install` / `bz repo`), dilengkapi berkas `.sha256` dan `packages/.../README.md`.
5. **Dokumentasi & Visual Lengkap**: Tersedia `README.md` (dengan info jelas *Original* vs *Port/Clone*), dokumentasi teknis di `docs/`, tangkapan layar asli QEMU di `docs/screenshot/`, dan paket promosi di `docs/marketing/`.
6. **Sinkronisasi Katalog**: Terdaftar rapi di [README.md](README.md) root, terdeteksi mulus di `tools/app-browser` (`--selftest` lulus), dan diperbarui di [Progress.md](Progress.md).
