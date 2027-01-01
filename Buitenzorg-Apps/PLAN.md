# PLAN.md — Roadmap Ekosistem Aplikasi Buitenzorg-Apps

> Roadmap pengembangan aplikasi sehari-hari (**Kerja**, **Belajar**, **Bermain/Hiburan**), **Aplikasi Profesi Khusus**, **Widget Desktop Harian**, **Aplikasi Berbasis AI & Internet**, serta **Aplikasi Aksesibilitas & Dukungan Disabilitas** untuk melengkapi ekosistem **[Buitenzorg OS](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg)**.
>
> Pedoman standar repo: [Instructions.txt](Instructions.txt) · Tracking progres harian: [Progress.md](Progress.md) · Katalog terpasang: [README.md](README.md) · Katalog Web 3D: [dotnetvibecoderz.github.io/Vibe_OS](https://dotnetvibecoderz.github.io/Vibe_OS/)
>
> **Tanggal Analisa & Penyusunan:** 27 Desember 2026 · **Ekspansi Fase 2 (Profesi, Widget, AI/Internet & Aksesibilitas Disabilitas):** 28 Desember 2026 · **Ekspansi Fase 3 (Wave 14 — Storytold Craft Suite · 10 Flagship Pure-Rust Ports):** 30 Desember 2026 · **Wave 15 (7 port Storytold lanjutan):** 31 Desember 2026 · **Wave 16 (5 port agen AI, web & kanvas):** 2 Januari 2027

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

| Gelombang | Fokus Utama | Jumlah Produk | Daftar Produk | Status |
|---|---|---:|---|---|
| **Wave 0** | Fondasi Ekosistem & Aplikasi Perdana | 1 app + 1 tool | `Lifestyle/Adwam`, `tools/app-browser`, katalog `README.md`, `.gitignore` | ✅ **Selesai** |
| **Wave 1** | **Esensial Harian (`P0`) + Flagship Web Modern** — produktivitas inti, belajar inti, 2 puzzle abadi, & port **Servo** | **11** | `PerambanServo` *(Flagship)*, `LembarKerja`, `Naskah`, `Kalender`, `Tuntas`, `KunciBrankas`, `IngatKartu`, `KamusNusantara`, `KetikCepat`, `Catur`, `Sudoku` | ✅ **Selesai (11/11)** |
| **Wave 2** | **Produktivitas, Edukasi & Kreasi Menengah (`P1`)** | **12** | `Slaid`, `Surat`, `KasHarian`, `ApiLab`, `SketsaVektor`, `GrafikaMath`, `PetaPikir`, `TutorBelajar`, `TebakKata`, `PikselKarya`, `IramaBeat`, `KabarFeed` | ✅ **Selesai (12/12)** |
| **Wave 3** | **Utilitas Harian, Sains & Gaya Hidup (`P1/P2`)** | **10** | `Kontak`, `DevKit`, `KlipLayar`, `Konversi`, `UnsurKimia`, `AtlasDunia`, `NadaLatih`, `PapanKlasik`, `Cuaca`, `JurnalHarian` | ✅ **Selesai (10/10)** |
| **Wave 4** | **Hiburan Lanjutan & Showcase Performa Native (`P2`)** | **5** | `PotongAudio`, `BentengKebun`, `BalapNusantara`, `RimbaQuest`, `BoyEmu` | ✅ **Selesai (5/5)** |
| **Wave 5** | **Fase 2 — Aplikasi Profesi Batch 1** *(Ritel, Otomotif, Parkir, Pertahanan, Maritim & Penerbangan)* | **10** | `PosKasir`, `ObdReader`, `PlateGate`, `GuidedMissileSim`, `DroneMissionPlanner`, `GroundWarSim`, `SonarSimulator`, `BridgeNavSim`, `AtcRadarSim`, `FlightPlanner` | ✅ **Selesai (10/10)** |
| **Wave 6** | **Fase 2 — Aplikasi Profesi Batch 2** *(Arsitektur, Lalu Lintas, Feri, Pendidikan, Teknik Sipil & BPN)* | **10** | `BuitenzorgCAD`, `SunPathStudio`, `TrafficLightSim`, `FerryLoadBalance`, `InteractiveWhiteboard`, `GradeBook`, `StructSim`, `RoadBridgeInspect`, `RabEstimator`, `PetaBidang` | ✅ **Selesai (10/10)** |
| **Wave 7** | **Fase 2 — Aplikasi Profesi Batch 3** *(Kesehatan, Farmasi, Elektro, Logistik, Pertanian, Kuliner, Hukum, Tambang, Jaringan & Media)* | **12** | `KlinikEMR`, `EcgVitalMonitor`, `ApotekDesk`, `CircuitLab`, `GudangWMS`, `ContainerLoad3D`, `TaniSmart`, `KitchenCosting`, `PerkaraDesk`, `BoreholeLog`, `NetTopoLab`, `TeleprompterPro` | 12 paket lulus QEMU, 3 parsial. Lihat Progress.md |
| **Wave 8** | **Fase 2 — Widget Desktop Harian** *(Work, Education, Home & Entertainment)* | **22** | 6 Work (`Stocks`, `WorldClock`, `FocusTimer`, `StickyNotes`, `CurrencyRate`, `SystemPulse`), 5 Education, 6 Home, 5 Entertainment | ✅ Selesai (22/22) |
| **Wave 9** | **Fase 2 — Aplikasi AI & Internet Batch 1** *(Edukasi, Kerja & Produktivitas · Local LLM + Vault/Cloud)* | **10** | `SpeakEnglish`, `CodeMentorAI`, `PaperDigest`, `ScanBusinessCard`, `MeetingScribe`, `ResumeCraft`, `DocTranslate`, `ReceiptScan`, `MailDrafter`, `SecondBrain` | Berjalan (10/10 teruji, 6 parsial), berikutnya SmartPlanner |
| **Wave 10** | **Fase 2 — Aplikasi AI & Internet Batch 2** *(Produktivitas, Rumahan, Gaya Hidup, Multimedia, Dev & Hiburan)* | **10** | `SmartPlanner`, `ChefFridge`, `HomeFixAI`, `FitCoachAI`, `TripGenius`, `PodcastStudioAI`, `VisionCaption`, `SqlPilot`, `StoryForge`, `TriviaArenaAI` | ✅ Selesai (10/10) |
| **Wave 11** | **Fase 2 — Aplikasi Aksesibilitas & Dukungan Disabilitas** *(Tuna Rungu/Wicara, Tuna Netra, Braille, AAC, Disleksia & Motorik)* | **6** | `SignBridge`, `SightGuide`, `BrailleStudio`, `VoiceBoardAAC`, `DyslexiaReader`, `EyeSwitchControl` | ✅ Selesai (6/6) |
| **Wave 12** | **Fase 2 — Profesi Khusus: Data Scientist & ML Suite** *(Visual ML Studio, EDA/Cleaning, ROC-AUC Eval, Notebook `.IPYNB` & Feature/Drift Vault)* | **5** | `MlStudio`, `DataWrangler`, `ModelEvalLab`, `NotebookLab`, `FeatureVault` | 🔄 Sedang Dikerjakan |

> **Ringkasan Total Roadmap Ekosistem:**
> - **Fase 1 (Wave 0–4 — Selesai 100%):** **39 aplikasi Buitenzorg OS** + **1 Supporting Tool (`Buitenzorg App Browser`)** + **GitHub Pages 3D Storefront**
> - **Fase 2 (Wave 5–12 — Ekspansi Baru):** **85 produk baru** (**37 Aplikasi Profesi** di 25 profesi · **22 Widget Harian** di 4 kategori · **20 Aplikasi AI/Internet** · **6 Aplikasi Aksesibilitas/Disabilitas**)
> - **Grand Total Target Buitenzorg-Apps:** **124 paket `.bzpkg` Buitenzorg OS** + **1 Supporting Tool PC** (0 duplikat fungsi!)

---

## 4B. Ekspansi Fase 2 — Aplikasi Profesi Khusus, Widget Harian, AI/Internet & Aksesibilitas Disabilitas (80 Produk Baru)

> **Prinsip Anti-Duplikasi (Wajib):** Seluruh daftar di bawah telah diaudit terhadap 44+ built-in apps Buitenzorg OS dan 39 aplikasi Fase 1 agar **tidak ada satupun fungsi yang tumpang tindih/duplikat**.
> - `PosKasir` (kasir ritel/barcode/shift/struk) ≠ `KasHarian` (pembukuan pribadi/UMKM & invoice)
> - `BuitenzorgCAD` (CAD presisi berskala & DXF) ≠ `SketsaVektor` (diagram/flowchart umum)
> - `InteractiveWhiteboard` (papan tulis mengajar layar penuh + alat ukur) ≠ `Slaid` (presentasi) ≠ `MPaint` (coretan dasar)
> - `ScanBusinessCard` (OCR kamera → CRM/vCard) ≠ `Kontak` (buku alamat)
> - `SecondBrain` (pencarian semantik lintas dokumen / RAG) ≠ `Catatan` (editor Markdown tunggal)
> - Widget (`PrayerTimes`, `WeatherMini`, `FocusTimer`, dll.) adalah **ubin ringkas real-time di desktop**, bukan duplikat aplikasi penuh.

---

### Pilar D — Aplikasi Profesi Khusus (`src/Profession/<ProfessionName>/<AppName>` · 37 Aplikasi di 25 Profesi)

Satu profesi dapat didukung oleh lebih dari 1 aplikasi. Seluruh aplikasi profesi yang mengelola data transaksi/aset menggunakan **SQLite DB** lokal yang persisten di `/disk`, serta mendukung **mode simulasi sensor/perangkat keras otomatis** saat diuji di PC/QEMU (`Buitenzorg.Devices` / `Webcam` / `Serial UART`).

| ID | Profesi | Aplikasi & Path (`src/Profession/...`) | Wave | Prioritas | Bahasa / Stack | Deskripsi & Fitur Utama |
|---|---|---|---:|---|---|---|
| `PR-01` | **Cashier** | **PosKasir** (`Profession/Cashier/PosKasir`) | Wave 5 | `P0` | C# JIT + Skia + SQLite | **Point of Sale (POS) Kasir**: katalog SKU & pemindai barcode (keyboard/webcam), keranjang transaksi cepat, diskon/PPN, pembayaran Tunai/QRIS/Split, cetak struk termal ESC/POS & PDF, laporan kas shift & tutup kasir harian (SQLite). |
| `PR-02` | **Mechanic** | **ObdReader** (`Profession/Mechanic/ObdReader`) | Wave 5 | `P0` | C# JIT + Skia + `Buitenzorg.Devices` (UART) + SQLite | **OBD-II Vehicle Analyzer**: pembaca & penghapus kode DTC (`P0xxx/C0xxx/B0xxx/U0xxx`) + kamus diagnosis kerusakan, telemetri live RPM/suhu coolant/O2/MAF/throttle via adapter ELM327 (+ simulator mesin live), grafik osiloskop sensor Skia, & log servis kendaraan. |
| `PR-03` | **ParkingGateAttendant** | **PlateGate** (`Profession/ParkingGateAttendant/PlateGate`) | Wave 5 | `P0` | C# JIT + Skia + Webcam/CV + SQLite | **Plate Detector & Parking Gate Manager**: pindai & baca pelat nomor kendaraan via webcam/kamera (+ mode uji foto), pencatatan *vehicle-in* & *vehicle-out*, tarif progresif/langganan, pembayaran & buka palang (GPIO/serial), laporan pendapatan shift/harian, & **SQLite DB**. |
| `PR-04` | **MissileExpert** | **GuidedMissileSim** (`Profession/MissileExpert/GuidedMissileSim`) | Wave 5 | `P1` | C# JIT + Skia / `Buitenzorg.Three` | **Missile / Guided Missile Simulator**: simulasi balistik & kendali rudal terpandu (*Proportional Navigation* PN/APN, fase boost-midcourse-terminal), model aerodinamika (angin, hambat, gravitasi, multi-stage), visualisasi lintasan 2D/3D, radar target bergerak, & laporan akurasi intercept. |
| `PR-05` | **DronePilot** | **DroneMissionPlanner** (`Profession/DronePilot/DroneMissionPlanner`) | Wave 5 | `P0` | C# JIT + Skia + `Buitenzorg.Three` | **Mission Planner, Drone Route & Flight Simulator**: perencana rute *waypoint* & grid pemetaan udara, estimasi baterai/angin/RTH, zona geofence, ekspor misi MAVLink/JSON, dan simulator terbang quadcopter/fixed-wing dengan HUD horizon buatan. |
| `PR-06` | **Army** | **GroundWarSim** (`Profession/Army/GroundWarSim`) | Wave 5 | `P1` | C# JIT + Skia | **Tactical Ground War Simulator**: simulasi taktik pertempuran darat pada peta topografi/kontur & garis pandang (*Line-of-Sight*), formasi satuan (infanteri, lapis baja, artileri, pertahanan udara), simulasi logistik amunisi/BBM, & laporan evaluasi taktis (AAR). |
| `PR-07` | **Navy** | **SonarSimulator** (`Profession/Navy/SonarSimulator`) | Wave 5 | `P1` | C# JIT + Skia + `Buitenzorg.Media` | **Naval Active/Passive Sonar Simulator**: tampilan PPI sonar-radar & *waterfall* B-scan/LOFAR, propagasi akustik laut (termoklin, salinitas, derau lingkungan), klasifikasi kontak bawah air/permukaan, serta analisis *Target Motion Analysis* (TMA). |
| `PR-08` | **Navy** | **BridgeNavSim** (`Profession/Navy/BridgeNavSim`) | Wave 5 | `P2` | C# JIT + Skia | **Maritime Bridge & ARPA Radar Simulator**: simulasi navigasi anjungan kapal, plot ARPA anti-tubrukan (CPA/TCPA sesuai COLREG), kompas giro, peta batimetri & arus pasang surut. |
| `PR-09` | **Aviation** | **AtcRadarSim** (`Profession/Aviation/AtcRadarSim`) | Wave 5 | `P1` | C# JIT + Skia | **Air Traffic Control (ATC) Radar Simulator**: layar radar ruang udara terminal/approach, instruksi heading/ketinggian/kecepatan, separasi aman antar pesawat, manajemen antrean runway, sel cuaca badai, & penilaian keselamatan. |
| `PR-10` | **Aviation** | **FlightPlanner** (`Profession/Aviation/FlightPlanner`) | Wave 5 | `P2` | C# JIT + Skia + `Buitenzorg.Net` | **Flight Dispatch, Weight & Balance & METAR**: rencana rute penerbangan, kalkulasi *Weight & Balance* (CG envelope), perhitungan bahan bakar trip/alternate/reserve, serta dekoder cuaca penerbangan METAR/TAF. |
| `PR-11` | **Architect** | **BuitenzorgCAD** (`Profession/Architect/BuitenzorgCAD`) | Wave 6 | `P0` | C# JIT + Skia | **2D/2.5D Architectural CAD**: gambar denah berskala presisi (mm/cm/m), dinding/pintu/jendela parametrik, dimensi & anotasi otomatis, layer CAD, *object snap* (endpoint/midpoint/ortho), kalkulasi luas lantai, dan impor/ekspor **DXF / SVG / PDF**. |
| `PR-12` | **Architect** | **SunPathStudio** (`Profession/Architect/SunPathStudio`) | Wave 6 | `P2` | C# JIT + Skia | **Solar Path & Daylighting Analyzer**: diagram lintasan matahari tahunan berdasarkan lintang/bujur proyek, simulasi bayangan fasad bangunan & evaluasi pencahayaan/panas tropis. |
| `PR-13` | **TrafficPolice** | **TrafficLightSim** (`Profession/TrafficPolice/TrafficLightSim`) | Wave 6 | `P0` | C# JIT + Skia | **Traffic Light & Intersection Flow Simulator**: simulasi persimpangan 4 lengan/bundaran/koridor arteri, pengaturan fase lampu (*fixed* vs adaptif sensor), simulasi kendaraan (motor/mobil/bus/ambulans prioritas), analisis panjang antrean & *Level of Service* (LOS A–F), serta optimasi *green wave*. |
| `PR-14` | **FerryFieldOfficer** | **FerryLoadBalance** (`Profession/FerryFieldOfficer/FerryLoadBalance`) | Wave 6 | `P0` | C# JIT + Skia + SQLite | **Ferry Vehicle Deck Parking & Ship Balance Simulator**: simulasi penataan parkir kendaraan di geladak kapal feri Ro-Ro (motor, sedan, bus, truk tronton), kalkulasi real-time **Trim, Heel/List, Titik Berat (CoG), & Stabilitas GM**, peringatan bahaya miring, serta cetak rencana muat (*stowage plan*). |
| `PR-15` | **Teacher** | **InteractiveWhiteboard** (`Profession/Teacher/InteractiveWhiteboard`) | Wave 6 | `P0` | C# JIT + Skia | **Classroom Interactive Whiteboard**: papan tulis digital layar penuh (pena anti-aliased, stabilo, penggaris/busur derajat/jangka interaktif, latar kisi/garis/koordinat Kartesius, sisip gambar soal, sorotan fokus, timer kelas, & ekspor papan ke PDF/PNG). |
| `PR-16` | **Teacher** | **GradeBook** (`Profession/Teacher/GradeBook`) | Wave 6 | `P1` | C# JIT + Skia + SQLite | **Buku Nilai, Presensi & Analisis Kelas**: kelola rombongan belajar, absensi harian, pembobotan tugas/UTS/UAS, grafik distribusi nilai & ketuntasan KKM, serta ekspor rapor PDF/CSV. |
| `PR-17` | **CivilEngineer** | **StructSim** (`Profession/CivilEngineer/StructSim`) | Wave 6 | `P0` | C# JIT + Skia | **Simulator Struktur Bangunan (Truss & Portal FEM)**: pemodelan struktur 2D rangka batang & portal gedung bertingkat, input beban mati/hidup/angin/gempa (SNI), visualisasi diagram **Gaya Geser (SFD), Momen Lentur (BMD), Gaya Aksial, & Deformasi elastis**, plus cek faktor keamanan material. |
| `PR-18` | **CivilEngineer** | **RoadBridgeInspect** (`Profession/CivilEngineer/RoadBridgeInspect`) | Wave 6 | `P0` | C# JIT + Skia + CV/AI + SQLite | **Inspeksi Kerusakan Jalan & Jembatan (Computer Vision)**: analisis foto/kamera permukaan aspal & struktur jembatan (deteksi retak buaya, lubang/*pothole*, *spalling* beton, korosi), pemetaan keparahan PCI/kondisi jembatan, penandaan koordinat, & laporan inspeksi PDF + SQLite. |
| `PR-19` | **CivilEngineer** | **RabEstimator** (`Profession/CivilEngineer/RabEstimator`) | Wave 6 | `P1` | C# JIT + Skia + SQLite | **Estimator RAB & AHSP Konstruksi**: perhitungan volume item pekerjaan & Rencana Anggaran Biaya berdasarkan koefisien AHSP (bahan, upah, alat), grafik Kurva-S jadwal proyek, & ekspor RAB ke CSV/PDF. |
| `PR-20` | **BPN** | **PetaBidang** (`Profession/BPN/PetaBidang`) | Wave 6 | `P0` | C# JIT + Skia + SQLite | **Pendataan & Pemetaan Tanah dan Bangunan (Kadastral)**: input & plot poligon bidang tanah (TM-3°/UTM/WGS84 atau jarak-azimuth ukur lapangan), hitung luas otomatis, deteksi tumpang tindih (*overlap*) antar bidang, basis data NIB/pemilik/hak/NJOP/bangunan (SQLite), cetak Peta Bidang / Surat Ukur PDF & ekspor GeoJSON. |
| `PR-21` | **Healthcare** | **KlinikEMR** (`Profession/Healthcare/KlinikEMR`) | Wave 7 | `P1` | C# JIT + Skia + SQLite | **Rekam Medis Klinik (EMR) & Resep Digital**: registrasi pasien, catatan klinis SOAP, pencarian kode ICD-10 offline, tren tanda vital, peringatan alergi obat, & cetak resep PDF (SQLite). |
| `PR-22` | **Healthcare** | **EcgVitalMonitor** (`Profession/Healthcare/EcgVitalMonitor`) | Wave 7 | `P2` | C# JIT + Skia | **ECG & Vital Signs Monitor Simulator**: simulasi real-time gelombang EKG 12-lead, SpO2 pletismograf, NIBP, laju napas, & skenario pelatihan deteksi aritmia bagi dokter/perawat/paramedis. |
| `PR-23` | **Pharmacist** | **ApotekDesk** (`Profession/Pharmacist/ApotekDesk`) | Wave 7 | `P1` | C# JIT + SQLite | **Manajemen Obat Apotek, FEFO & Kalkulator Dosis**: inventaris batch & tanggal kadaluarsa (peringatan FEFO), kalkulator dosis pediatrik/berat badan, cek interaksi obat dasar, & laporan stok SQLite. |
| `PR-24` | **ElectricalEngineer** | **CircuitLab** (`Profession/ElectricalEngineer/CircuitLab`) | Wave 7 | `P1` | C# JIT + Skia | **Electronic Circuit & Digital Logic Simulator**: perancangan rangkaian analog/digital (R, L, C, dioda, transistor, op-amp, gerbang logika & flip-flop), simulasi arus/tegangan DC/AC/transient live dengan osiloskop virtual. |
| `PR-25` | **Logistics** | **GudangWMS** (`Profession/Logistics/GudangWMS`) | Wave 7 | `P1` | C# JIT + Skia + SQLite | **Warehouse Management & Rack Map**: peta rak gudang 2D, pencatatan *inbound/outbound*, *stock opname* barcode/webcam, peringatan *reorder point*, & laporan pergerakan stok SQLite. |
| `PR-26` | **Logistics** | **ContainerLoad3D** (`Profession/Logistics/ContainerLoad3D`) | Wave 7 | `P2` | C# JIT + Skia / `Buitenzorg.Three` | **3D Container & Truck Cargo Optimizer**: optimasi *bin-packing* 3D muatan boks untuk kontainer 20ft/40ft & truk boks, perhitungan distribusi beban sumbu, serta panduan susun bertahap. |
| `PR-27` | **Agriculture** | **TaniSmart** (`Profession/Agriculture/TaniSmart`) | Wave 7 | `P1` | C# JIT + Skia + CV/AI + SQLite | **Manajemen Lahan, Dosis Pupuk & Kesehatan Tanaman**: kalkulator dosis pupuk NPK per luas & fase tumbuh, kalender tanam/irigasi, pencatatan hasil panen & HPP per petak (SQLite), plus deteksi gejala hama/penyakit daun dari foto. |
| `PR-28` | **Culinary** | **KitchenCosting** (`Profession/Culinary/KitchenCosting`) | Wave 7 | `P2` | C# JIT + SQLite | **Recipe Scaler, Food Cost & Kitchen Display**: kalkulasi HPP resep & margin menu (*food cost %*), penskalaan porsi otomatis, manajemen stok bahan dapur, & tampilan antrean pesanan (*KDS*). |
| `PR-29` | **Legal** | **PerkaraDesk** (`Profession/Legal/PerkaraDesk`) | Wave 7 | `P2` | C# JIT + SQLite | **Manajemen Perkara, Tenggat Sidang & Draf Kontrak**: pelacakan nomor perkara, pengingat jadwal sidang & batas banding/kasasi, repositori dokumen bukti, & templat klausul kontrak hukum Indonesia. |
| `PR-30` | **Mining** | **BoreholeLog** (`Profession/Mining/BoreholeLog`) | Wave 7 | `P2` | C# JIT + Skia + SQLite | **Drillhole Stratigraphy & Reserve Estimator**: pencatatan log bor litologi, penampang stratigrafi 2D Skia, kalkulasi kadar rata-rata & estimasi volume cadangan mineral (SQLite + CSV). |
| `PR-31` | **NetworkAdmin** | **NetTopoLab** (`Profession/NetworkAdmin/NetTopoLab`) | Wave 7 | `P1` | C# JIT + Skia + `Buitenzorg.Net` | **Network Subnetting, Topology & Diagnostics**: kalkulator IPv4/IPv6 CIDR & VLSM, desainer topologi VLAN/router/firewall, simulasi tabel routing, & utilitas diagnostik ping/DNS/TCP port. |
| `PR-32` | **Media** | **TeleprompterPro** (`Profession/Media/TeleprompterPro`) | Wave 7 | `P2` | C# JIT + Skia | **Studio Teleprompter & Broadcast Rundown**: teleprompter 60fps ultra-halus dengan kontrol kecepatan/ukuran font/mode cermin (*mirror flip* glass rig), penanda segmen & stopwatch rundown siaran. |
| `PR-33` | **DataScientist** | **MlStudio** (`Profession/DataScientist/MlStudio`) | Wave 12 | `P0` | C# JIT + `Buitenzorg.AI` + SQLite 3 | **Visual ML Pipeline Studio (ala Azure Machine Learning Studio)**: desainer alur kerja node visual (*Dataset → Clean → Normalize Z-Score → Split 80/20 → Train [Linear/Logistic Regression/K-Means] → Evaluate*), pelatihan & evaluasi model ML pure-C# nyata ($R^2$/RMSE/F1/Confusion Matrix/Centroid), grafik *loss/scatter*, riwayat eksperimen **SQLite 3 (`MLSTUDIO.DB`)**, ekspor `.JSON` & AI Copilot. |
| `PR-34` | **DataScientist** | **DataWrangler** (`Profession/DataScientist/DataWrangler`) | Wave 12 | `P0` | C# JIT + `Buitenzorg.AI` + CSV | **Interactive EDA, Data Profiler & Cleaning Studio**: profil statistik lengkap tiap kolom (Missing %, Mean/Median/StdDev/Q1/Q3/Skewness, deteksi **Outlier IQR 1.5×**), *heatmap* **Korelasi Pearson $r$**, operasi cleaning 1-klik (Imputasi Mean/Median, Hapus Duplikat, Winsorize Outlier, Normalisasi Min-Max/Z-Score), & ekspor dataset bersih `.CSV` + laporan `.MD`. |
| `PR-35` | **DataScientist** | **ModelEvalLab** (`Profession/DataScientist/ModelEvalLab`) | Wave 12 | `P0` | C# JIT + `Buitenzorg.AI` | **ML Model Evaluation, ROC-AUC & Fairness Auditor**: bandingkan 3 model kandidat (*Logistic*, *Random Forest*, *GBDT*), slider threshold klasifikasi interaktif (`0.20–0.85`), **Confusion Matrix 2×2** real-time, kurva **ROC & kalkulasi AUC Trapezoidal nyata**, *Feature Importance*, audit *Demographic Parity Fairness*, & ekspor Model Card `.MD` / `.CSV`. |
| `PR-36` | **DataScientist** | **NotebookLab** (`Profession/DataScientist/NotebookLab`) | Wave 12 | `P1` | C# JIT + `Buitenzorg.AI` + `.IPYNB` | **Interactive Data Science Notebook (`.IPYNB`)**: notebook multi-sel (Markdown + Kode Statistik) dengan evaluator ekspresi vektor live (`mean`, `std`, `corr`, `linreg`, `zscore`, `sum`, `min`, `max`), tombol *Run Cell / Run All*, pratinjau grafik batang mini, & ekspor format asli **Jupyter Notebook v4 `.IPYNB`**. |
| `PR-37` | **DataScientist** | **FeatureVault** (`Profession/DataScientist/FeatureVault`) | Wave 12 | `P1` | C# JIT + `Buitenzorg.AI` + SQLite 3 | **MLOps Feature Store, Drift Monitor (PSI/KS) & Experiment Registry**: registri fitur persisten **SQLite 3 (`FEATVAULT.DB`)**, detektor **Data Drift statistik nyata** (**PSI — Population Stability Index** & **KS-Statistic**) antara baseline vs produksi dengan grafik distribusi ganda, *hyperparameter leaderboard*, & laporan `.MD`/`.CSV`. |

---

### Pilar E — Widget Desktop Harian (`src/Widget/<Category>/<NamaWidget>` · 22 Widget di 4 Kategori)

Widget dirancang ultra-ringan, berformat ubin kompak (*compact glanceable tile* / jendela tanpa bingkai atau *always-on-desktop*), hemat RAM & CPU, dwibahasa ID/EN, dan mendukung tema Gelap/Terang Buitenzorg OS.

| ID | Kategori | Widget & Path (`src/Widget/...`) | Wave | Prioritas | Deskripsi & Fungsi Harian |
|---|---|---|---:|---|---|
| `WG-01` | **Work** | **Stocks** (`Widget/Work/Stocks`) | Wave 8 | `P0` | Ticker saham IHSG/IDX, saham global & aset kripto dengan grafik *sparkline* mini, persentase perubahan harian, & daftar pantau kustom (cache offline + update HTTP). |
| `WG-02` | **Work** | **WorldClock** (`Widget/Work/WorldClock`) | Wave 8 | `P0` | Jam multi-zona waktu kerja (WIB/WITA/WIT, UTC, Tokyo, London, New York) lengkap dengan indikator siang/malam & jam kerja aktif. |
| `WG-03` | **Work** | **FocusTimer** (`Widget/Work/FocusTimer`) | Wave 8 | `P0` | Widget cincin timer fokus/Pomodoro mini 1-klik mulai/jeda di sudut layar lengkap penghitung sesi harian. |
| `WG-04` | **Work** | **StickyNotes** (`Widget/Work/StickyNotes`) | Wave 8 | `P0` | Kertas tempel (*sticky notes*) warna pastel/obsidian langsung di desktop untuk catatan kilat & daftar ceklis mini. |
| `WG-05` | **Work** | **CurrencyRate** (`Widget/Work/CurrencyRate`) | Wave 8 | `P1` | Papan kurs mata uang mini (USD/EUR/SGD/JPY/MYR/SAR ↔ IDR + emas XAU) dengan konversi instan 1 baris. |
| `WG-06` | **Work** | **SystemPulse** (`Widget/Work/SystemPulse`) | Wave 8 | `P1` | Monitor telemetri sistem ringkas (CPU, memori, kapasitas `/disk`, & trafik jaringan RX/TX) secara live di desktop. |
| `WG-07` | **Education** | **WordOfTheDay** (`Widget/Education/WordOfTheDay`) | Wave 8 | `P0` | Kartu kosakata harian (KBBI baku + English IELTS/TOEFL) lengkap arti, contoh kalimat & tombol ganti cepat. |
| `WG-08` | **Education** | **ExamCountdown** (`Widget/Education/ExamCountdown`) | Wave 8 | `P1` | Hitung mundur menuju tanggal ujian/skripsi/beasiswa dilengkapi bilah progres target jam belajar harian. |
| `WG-09` | **Education** | **FormulaCard** (`Widget/Education/FormulaCard`) | Wave 8 | `P1` | Kartu rumus cepat bergilir (Matematika, Fisika, Kimia, Kompleksitas Algoritma) dengan tombol pin & acak. |
| `WG-10` | **Education** | **StudyStreak** (`Widget/Education/StudyStreak`) | Wave 8 | `P1` | Heatmap mini konsistensi belajar 7 minggu terakhir & tombol catat sesi 1-klik untuk menjaga *streak*. |
| `WG-11` | **Education** | **FlashPeek** (`Widget/Education/FlashPeek`) | Wave 8 | `P2` | Kuis mikro 1 kartu flashcard langsung di desktop (baca dek `IngatKartu` atau dek bawaan) untuk hafalan sambil lalu. |
| `WG-12` | **Home** | **PrayerTimes** (`Widget/Home/PrayerTimes`) | Wave 8 | `P0` | Jadwal shalat 5 waktu ringkas + hitung mundur waktu shalat berikutnya & tanggal Hijriah langsung di desktop. |
| `WG-13` | **Home** | **WeatherMini** (`Widget/Home/WeatherMini`) | Wave 8 | `P0` | Widget cuaca atmosferik ringkas: suhu aktual, prakiraan hujan 6 jam, indeks UV, & kualitas udara (AQI). |
| `WG-14` | **Home** | **SmartHomeTile** (`Widget/Home/SmartHomeTile`) | Wave 8 | `P1` | Panel sakelar rumah pintar (*MQTT / HTTP REST / GPIO*) untuk lampu, suhu ruang, & status sensor IoT rumah. |
| `WG-15` | **Home** | **WaterHabit** (`Widget/Home/WaterHabit`) | Wave 8 | `P1` | Pelacak hidrasi harian (target gelas air minum) dengan animasi level air & tombol tambah 1-klik. |
| `WG-16` | **Home** | **ShoppingMini** (`Widget/Home/ShoppingMini`) | Wave 8 | `P2` | Daftar belanja dapur/rumah tangga ringkas langsung centang di desktop + estimasi total belanja. |
| `WG-17` | **Home** | **BillReminder** (`Widget/Home/BillReminder`) | Wave 8 | `P2` | Pengingat tanggal jatuh tempo tagihan bulanan rumah (PLN, PDAM, internet, iuran) dengan indikator warna H-3. |
| `WG-18` | **Entertainment** | **NowPlaying** (`Widget/Entertainment/NowPlaying`) | Wave 8 | `P0` | Kontrol pemutar musik mini (Putar/Jeda/Lanjut), sampul album, & bar equalizer spektrum mini di desktop. |
| `WG-19` | **Entertainment** | **PhotoFrame** (`Widget/Entertainment/PhotoFrame`) | Wave 8 | `P1` | Bingkai foto digital (*slideshow*) bergaya minimalis dari folder foto pilihan di `/disk`. |
| `WG-20` | **Entertainment** | **DailyQuote** (`Widget/Entertainment/DailyQuote`) | Wave 8 | `P1` | Kartu kutipan inspiratif, peribahasa Nusantara, & fakta sains unik harian (ID/EN) dengan tombol salin. |
| `WG-21` | **Entertainment** | **SportsScore** (`Widget/Entertainment/SportsScore`) | Wave 8 | `P2` | Papan skor ringkas & jadwal pertandingan olahraga favorit (sepak bola, bulu tangkis, balap) dengan cache offline. |
| `WG-22` | **Entertainment** | **MiniPet** (`Widget/Entertainment/MiniPet`) | Wave 8 | `P2` | Peliharaan virtual botani/kucing mini interaktif di desktop yang bereaksi pada waktu & sentuhan kursor. |

---

### Pilar F — Aplikasi Berbasis AI & Internet (`src/<Category>/<AppName>` · 20 Aplikasi)

Seluruh aplikasi di pilar ini wajib mengimplementasikan **Arsitektur AI Hibrida Buitenzorg OS**:
1. **Mode Lokal (Offline / Gratis)**: menggunakan `Buitenzorg.AI` (`LocalChatClient` GGUF `/disk/STORIES.GGU`, pemrosesan CV/OCR/DSP & indeks vektor lokal).
2. **Mode Awan / Eksternal**: mendukung `OpenAIChatClient` (OpenAI, Azure OpenAI, DeepSeek, Ollama/endpoint kompatibel OpenAI), **Azure Cognitive Services** (Vision/Speech/Language), **Hugging Face Inference API**, **Google AI / Gemini API**, `AnthropicChatClient`, `ReplicateChatClient` / `ReplicateCaptioner`, `ElevenLabsAudioGenerator`, serta **Decision Models** (**TypeSafe JEV** & **Microsoft Decision 1.1**).
3. **Konfigurasi Fleksibel & Aman**: otomatis membaca daftar penyedia `/disk/AIPROV.CFG` & kunci terenkripsi dari **Brankas Rahasia OS** (`Buitenzorg.Security.SecretVault` `/disk/VAULT.BIN`, izin manifest `ai.cloud`), **atau** memungkinkan pengguna mengisi Endpoint, Model, & API Key **secara manual** di halaman Pengaturan aplikasi (disimpan tersamar / per sesi). Untuk ujicoba lokal pengembang di PC, referensi lokasi berkas kunci sandbox (`CodeSandbox\*.txt`) dicatat di [Instructions.txt](Instructions.txt) dan **tidak pernah di-commit** ke repository.

| ID | Kategori | Aplikasi & Path (`src/...`) | Wave | Prioritas | Model Lokal & Eksternal | Deskripsi & Fitur Utama |
|---|---|---|---:|---|---|---|
| `AI-01` | **Education** | **SpeakEnglish** (`Education/SpeakEnglish`) | Wave 9 | `P0` | Lokal LLM + Cloud LLM / STT-TTS (Vault/Manual) | **AI English Speaking & Pronunciation Coach**: latihan percakapan bahasa Inggris real-time (skenario wawancara, kerja, travel, IELTS), input suara/teks, koreksi *grammar* & pelafalan instan, skor CEFR (A1–C2), serta audio balasan. |
| `AI-02` | **Education** | **CodeMentorAI** (`Education/CodeMentorAI`) | Wave 9 | `P1` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI Code Reviewer & Algorithm Tutor**: bedah kode C#/Rust/Python/Blood baris-per-baris, analisis Big-O, deteksi potensi bug & saran refactor, serta latihan soal pemrograman adaptif. |
| `AI-03` | **Education** | **PaperDigest** (`Education/PaperDigest`) | Wave 9 | `P1` | Lokal LLM/RAG + Cloud LLM (Vault/Manual) | **AI Research Paper & PDF Analyzer**: muat jurnal/PDF ilmiah, hasilkan ringkasan terstruktur (Latar Belakang, Metodologi, Temuan, Keterbatasan), tanya-jawab langsung isi makalah, & ekspor sitasi BibTeX/APA. |
| `AI-04` | **Work** | **ScanBusinessCard** (`Work/ScanBusinessCard`) | Wave 9 | `P0` | Lokal OCR/CV + Cloud Vision LLM (Vault/Manual) | **AI Business Card Scanner & CRM Extractor**: pindai kartu nama via webcam/foto, ekstrak otomatis nama, jabatan, perusahaan, telepon, email, & website ke database prospek SQLite, serta ekspor 1-klik ke **vCard (`.VCF`)** / CSV. |
| `AI-05` | **Work** | **MeetingScribe** (`Work/MeetingScribe`) | Wave 9 | `P0` | Lokal Audio/LLM + Cloud STT/LLM (Vault/Manual) | **AI Meeting Transcriber & Minutes of Meeting**: rekam rapat atau impor WAV/MP3, buat transkrip, ringkasan keputusan rapat (MoM), & daftar *action items* + tenggat siap ekspor ke Markdown/`Tuntas`. |
| `AI-06` | **Work** | **ResumeCraft** (`Work/ResumeCraft`) | Wave 9 | `P1` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI CV Tailor, ATS Optimizer & Interview Prep**: analisis kecocokan CV terhadap lowongan kerja, skor ATS, saran perbaikan pencapaian, generator surat lamaran ID/EN, & simulasi tanya-jawab wawancara. |
| `AI-07` | **Work** | **DocTranslate** (`Work/DocTranslate`) | Wave 9 | `P1` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI Document & Subtitle Translator**: terjemahkan dokumen panjang (`.MD`/`.TXT`/`.HTML`) & subtitle (`.SRT`/`.VTT`) dengan glosarium konsisten, editor paralel *side-by-side*, serta kontrol gaya bahasa. |
| `AI-08` | **Work** | **ReceiptScan** (`Work/ReceiptScan`) | Wave 9 | `P1` | Lokal OCR + Cloud Vision LLM (Vault/Manual) | **AI Receipt & Invoice OCR Scanner**: pindai struk belanja/faktur lewat kamera/gambar, baca nama merchant, tanggal, rincian item, & total PPN secara otomatis ke rekap CSV siap impor ke `KasHarian`. |
| `AI-09` | **Work** | **MailDrafter** (`Work/MailDrafter`) | Wave 9 | `P2` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI Executive Email & Proposal Assistant**: susun draf email bisnis, surat resmi, & proposal penawaran (ID/EN) dengan pengatur nada (*Formal/Persuasif/Ringkas*) serta templat siap kirim. |
| `AI-10` | **Productivity** | **SecondBrain** (`Productivity/SecondBrain`) | Wave 9 | `P0` | Lokal Index/RAG + Cloud LLM (Vault/Manual) | **Semantic Personal Knowledge Base (Local RAG)**: indeks seluruh dokumen `.MD`/`.TXT` di `/disk`, cari berdasarkan makna/konteks, tanya-jawab lintas catatan pribadi, & visualisasi graf keterkaitan topik. |
| `AI-11` | **Productivity** | **SmartPlanner** (`Productivity/SmartPlanner`) | Wave 10 | `P1` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI Time-Blocker & Goal Breakdown**: pecah target besar menjadi jadwal blok waktu harian otomatis, deteksi kelebihan beban jadwal, & ekspor kalender `.ICS`. |
| `AI-12` | **Home** | **ChefFridge** (`Home/ChefFridge`) | Wave 10 | `P0` | Lokal LLM + Cloud Vision/LLM (Vault/Manual) | **AI Fridge-to-Recipe & Meal Planner**: foto isi kulkas atau ketik bahan yang tersedia, dapatkan resep masakan Nusantara/global sesuai diet/alergi, estimasi gizi, rencana menu 7 hari, & daftar belanja. |
| `AI-13` | **Home** | **HomeFixAI** (`Home/HomeFixAI`) | Wave 10 | `P1` | Lokal LLM + Cloud Vision/LLM (Vault/Manual) | **AI Home Repair & Appliance Troubleshooter**: foto kerusakan rumah/peralatan atau tulis keluhan (AC, listrik, pipa, kode error mesin cuci), peroleh diagnosis, daftar perkakas, langkah perbaikan aman, & estimasi biaya. |
| `AI-14` | **Lifestyle** | **FitCoachAI** (`Lifestyle/FitCoachAI`) | Wave 10 | `P1` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI Personal Workout & Nutrition Coach**: program latihan adaptif rumahan/gym sesuai target & alat yang tersedia, target kalori/makro harian, & log progres kebugaran mingguan. |
| `AI-15` | **Lifestyle** | **TripGenius** (`Lifestyle/TripGenius`) | Wave 10 | `P1` | Lokal LLM + Cloud LLM / Web (Vault/Manual) | **AI Travel Itinerary & Budget Planner**: susun rencana perjalanan harian lengkap (destinasi, rute efisien, kuliner lokal/halal, estimasi anggaran, & daftar perlengkapan) dengan simpan offline. |
| `AI-16` | **Multimedia** | **PodcastStudioAI** (`Multimedia/PodcastStudioAI`) | Wave 10 | `P1` | Lokal Audio/LLM + ElevenLabs/Cloud LLM (Vault/Manual) | **AI Podcast Script, Voiceover & Show-Notes**: tulis naskah siaran, sintesis sulih suara/efek via `Buitenzorg.AI` (`ElevenLabs`/lokal), rapikan jeda audio, & hasilkan *chapter timestamps* otomatis. |
| `AI-17` | **Multimedia** | **VisionCaption** (`Multimedia/VisionCaption`) | Wave 10 | `P2` | Lokal CV + ReplicateCaptioner/Vision LLM (Vault/Manual) | **AI Photo Organizer, Smart Tagger & Alt-Text**: pindai galeri foto `/disk`, hasilkan takarir/alt-text otomatis, tag semantik, & pencarian foto berbahasa alami (*"matahari terbenam di pantai"*). |
| `AI-18` | **Developer** | **SqlPilot** (`Developer/SqlPilot`) | Wave 10 | `P0` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI Natural-Language to SQLite Studio**: muat berkas `.db`/`.sqlite`, ketik pertanyaan dalam bahasa manusia, hasilkan & jalankan kueri SQL aman (*read-only guard*), jelaskan *query plan*, & tampilkan grafik tabel. |
| `AI-19` | **Entertainment** | **StoryForge** (`Entertainment/StoryForge`) | Wave 10 | `P1` | Lokal LLM/Img + Cloud LLM/Img/TTS (Vault/Manual) | **AI Interactive Fiction & Dungeon Master**: petualangan cerita interaktif dinamis (fantasi Nusantara, detektif, sci-fi) lengkap dengan status karakter, inventaris, ilustrasi adegan, & opsi narasi suara. |
| `AI-20` | **Games** | **TriviaArenaAI** (`Games/TriviaArenaAI`) | Wave 10 | `P2` | Lokal LLM + Cloud LLM (Vault/Manual) | **AI Dynamic Quiz & Party Trivia Host**: kuis interaktif dengan topik kustom tak terbatas, mode 1–4 pemain lokal, tingkat kesulitan adaptif, & penjelasan fakta menarik di tiap ronde. |

---

### Pilar G — Aplikasi Aksesibilitas & Dukungan Disabilitas (`src/Accessibility/<AppName>` · 6 Aplikasi · Wave 11)

Dirancang khusus untuk inklusivitas penyandang disabilitas (*tuna rungu/wicara*, *tuna netra / low vision*, *disabilitas motorik*, dan *disleksia / kesulitan belajar*) dengan kontras tinggi WCAG AAA, target sentuh/klik besar, navigasi penuh keyboard & saklar tunggal, serta dukungan AI Hibrida (Lokal offline + Azure Cognitive Services / Google / Hugging Face / LLM via OS Vault atau pengaturan manual).

| ID | Kategori | Aplikasi & Path (`src/...`) | Wave | Prioritas | Stack & Model | Deskripsi & Fitur Utama |
|---|---|---|---:|---|---|---|
| `AC-01` | **Accessibility** | **SignBridge** (`Accessibility/SignBridge`) | Wave 11 | `P0` | C# JIT + Skia + CV/AI Vision + Audio (`ID/EN`) | **Penerjemah Bahasa Isyarat BISINDO/ASL & Live Caption (Tuna Rungu/Wicara)**: deteksi gestur jari/isyarat via webcam CV + AI Vision (Lokal/Azure/Google/HF), papan frasa cepat Teks-ke-Suara (TTS), dan *Live Caption* transkripsi percakapan berhuruf besar kontras tinggi. |
| `AC-02` | **Accessibility** | **SightGuide** (`Accessibility/SightGuide`) | Wave 11 | `P0` | C# JIT + Skia + OCR/AI Vision + TTS (`ID/EN`) | **Asisten Tuna Netra & Low Vision**: deskripsi adegan kamera berbasis AI Vision (Lokal/Azure Cognitive/Google/HF), pembaca dokumen & detektor nominal uang Rupiah/USD (*OCR-to-Speech*), kaca pembesar kontras tinggi 2×–8×, & navigasi audio penuh via keyboard. |
| `AC-03` | **Accessibility** | **BrailleStudio** (`Accessibility/BrailleStudio`) | Wave 11 | `P1` | C# JIT + Skia + Audio (`ID/EN`) | **Konverter Teks↔Braille 6-Titik, Papan Ketik Perkins & Ekspor `.BRF`**: transliterasi dua arah teks Latin (ID & English UEB Grade 1) ↔ sel Braille Unicode (`⠀–⣿`), mode ketik Perkins 6-tombol (`F/D/S`+`J/K/L`), pelatih interaktif bersuara, & ekspor format embosser **`.BRF`**. |
| `AC-04` | **Accessibility** | **VoiceBoardAAC** (`Accessibility/VoiceBoardAAC`) | Wave 11 | `P0` | C# JIT + Skia + Audio + SQLite 3 (`ID/EN`) | **Papan Komunikasi AAC (Disabilitas Wicara & Motorik)**: grid simbol bergambar kontras tinggi 3×3 / 4×4 berkode warna, penyusun kalimat 1-ketuk & mode **Switch Scanning 1-Tombol**, sintesis suara TTS (Lokal/Azure Speech), serta profil frasa Rumah/Medis/Sekolah/Darurat (`SQLite 3`). |
| `AC-05` | **Accessibility** | **DyslexiaReader** (`Accessibility/DyslexiaReader`) | Wave 11 | `P1` | C# JIT + Skia + TTS (`ID/EN`) | **Pembaca Dokumen Ramah Disleksia & ADHD**: mode *Bionic Reading* (tebal awal kata), *Reading Ruler* anti-loncat baris, palet kertas rendah-silau (*Cream*, *Mint*, *Soft Blue*), spasi huruf/baris lebar, pemecah suku kata ID/EN, & *Read-Aloud* sinkron per kalimat. |
| `AC-06` | **Accessibility** | **EyeSwitchControl** (`Accessibility/EyeSwitchControl`) | Wave 11 | `P1` | C# JIT + Skia + Webcam CV (`ID/EN`) | **Kendali Saklar Tunggal & Pelacak Kepala/Kedipan (Disabilitas Motorik)**: kendali papan ketik on-screen berukuran besar & makro desktop menggunakan *Single-Switch Scanning* (Spasi/Enter/saklar eksternal), kode Morse-ke-Teks, atau pelacak gerakan kepala/kedipan webcam CV dengan prediksi kata ID/EN. |

---

### Ekspansi Lanjutan — Data Scientist RL Studio (`PR-38`) & Wave 13: 5 Game 2D & 3D Baru (GPT Image Flare)

Melengkapi suite **Data Scientist** dengan studio **Reinforcement Learning (`RlStudio`, terinspirasi `RLNet`)** serta memperluas ekspansi **MlStudio v2** ke 12 algoritma murni C# (`GraviLearn`), dan menghadirkan **5 game baru 2D & 3D lintas genre** (kartu taktis, papan 2.5D, kasual manajemen waktu, petualangan maritim, dan raycasting 3D orang pertama) dengan aset visual karya **MCP GPT Image 2.5 Flare**:

| ID | Kategori | Aplikasi & Path (`src/...`) | Wave | Prioritas | Stack & Visual | Deskripsi & Fitur Utama |
|---|---|---|---:|---|---|---|
| `PR-38` | **Profession / DataScientist** | **RlStudio** (`Profession/DataScientist/RlStudio`) | Wave 12 | `P0` | C# JIT + Skia + SQLite 3 + `RLNet` (`ID/EN`) | **Studio Simulasi Reinforcement Learning**: 5 lingkungan (*CartPole-v1*, *GridWorld 6×6*, *MountainCar-v0*, *LunarLander-v2*, *AlgoTrading-ID*) × 5 agen (*PPO, DQN, A2C, SAC, Q-Table*), kurva reward MA-8, benchmark 5 agen, SQLite 3 & ekspor kebijakan `.JSON`. |
| `G-15` | **Games** | **KartuNusantara** (`Games/KartuNusantara`) | Wave 13 | `P1` | C# JIT + Skia + GPT Image Flare (`ID/EN`) | **Tactical Mythic Card Battler**: 10 kartu pahlawan & jurus Nusantara (*Garuda, Gatotkaca, Naga Jawa, Keris Emas, Embun Rinjani*), sistem mana bertumbuh, perisai armor & 3 bos AI di arena lukisan epik. |
| `G-16` | **Games** | **UlarTangga3D** (`Games/UlarTangga3D`) | Wave 13 | `P1` | C# JIT + Skia + GPT Image Flare (`ID/EN`) | **Board Game 2.5D Kepulauan Nusantara**: papan 10×10 bernomor boustrophedon, 7 tangga bambu, 8 ular tropis, dadu 3D besar, dan mode vs AI atau 2 Pemain lokal. |
| `G-17` | **Games** | **KopiDash** (`Games/KopiDash`) | Wave 13 | `P1` | C# JIT + Skia + GPT Image Flare (`ID/EN`) | **Game Kasual Barista Manajemen Waktu**: racik 4 menu kopi & kedai khas dari 5 stasiun bahan untuk 3 antrean pelanggan simultan dengan bar kesabaran & kombo tip Rupiah. |
| `G-18` | **Games** | **SamudraQuest** (`Games/SamudraQuest`) | Wave 13 | `P1` | C# JIT + Skia + GPT Image Flare (`ID/EN`) | **Petualangan Maritim Kapal Pinisi 2D**: berlayar di Kepulauan Rempah (*Sunda Kelapa, Makassar, Ternate, Banda Neira*) memakai sprite transparan Pinisi, berburu 4 peti harta karun & duel meriam perompak. |
| `G-19` | **Games** | **CyberMaze3D** (`Games/CyberMaze3D`) | Wave 13 | `P0` | C# JIT + Real-Time 3D DDA Raycaster (`ID/EN`) | **Penjelajah Labirin 3D First-Person Nyata**: engine DDA Raycasting tekstur dinding **Kawung Cyber Neon 128×128**, kabut jarak, kristal energi 3D ber-Z-buffer, Pulse Laser & radar taktis 2D `12×12` live. |

---

### Pilar H — Storytold ArtCraft Creative & Office Suite (`Wave 14` & `Wave 15` · 17 Port Flagship Pure-Rust Native ELF)

Ekspansi **Fase 3** menghadirkan seluruh keluarga proyek sumber terbuka **[storytold (ArtCraft Suite)](https://github.com/storytold)** (`Apache-2.0 OR MIT`, 100% Pure Rust, bebas C/C++/X11/Wayland) sebagai aplikasi **flagship native ELF statis** di Buitenzorg OS — melengkapi suite perkantoran, desain grafis, penerbitan desktop, UI/UX, penyuntingan foto, ilustrasi vektor, penyuntingan video non-linear, dan audio DAW kelas profesional di atas mesin bersama `storytold/craft-libs` & **Vello CPU**.

**Standar Arsitektur Porting Craft Suite untuk Buitenzorg OS:**
- **Target Biner**: Static non-PIE `ET_EXEC` ELF (`x86_64-unknown-linux-musl` linked dengan `../Buitenzorg/kernel/target/posix/x86_64/libbz.a` via `zig cc`), zero `eframe`/`wgpu`/`aws-lc-sys`/CMake.
- **Anggaran Memori Kernel (`bz install`)**: Wajib menggunakan `opt-level = "z"`, `lto = "fat"`, `codegen-units = 1`, `-C force-unwind-tables=no`, `-Wl,--gc-sections`, serta linking langsung ke crate inti upstream agar `.bzpkg` sekecil mungkin. Sasaran: **di bawah 16 MiB**, yang masih bisa dipasang di Buitenzorg OS dari sebelum 2026-12-30 (paket ditampung di heap kernel 72 MiB). Batas OS-nya **64 MiB** (`bzpkg.rs` `MAX_TOTAL`): sejak 2026-12-30 paket dan program besar dibaca per potongan 1 MiB, jadi port yang lebih besar (VectorCraft) dipasang utuh tanpa memangkas fitur; tulis kebutuhan versi OS itu di README aplikasinya.
- **Antarmuka & Kepatuhan DoD**: GUI native Buitenzorg ABI v1 (modul bersama `craft-bz-ui::win`) dengan Vello CPU / rasterizer software murni Rust, dwibahasa **ID/EN**, tema **Gelap/Terang**, mode CLI headless (`--selftest` / `--convert`), verifikasi live QEMU, tangkapan layar, kit marketing dwibahasa, serta atribusi penuh ke `storytold` (`Apache-2.0 OR MIT`).

| ID | Kategori | Aplikasi & Path (`src/...`) | Upstream Repository | Wave | Prioritas | Deskripsi & Kemampuan Utama |
|---|---|---|---|---:|---|---|
| `CR-01` | **Office** | **WordCraft** (`Office/WordCraft`) | [`storytold/wordcraft`](https://github.com/storytold/wordcraft) | Wave 14 | `P0` | **Pengolah Kata Profesional Pure-Rust**: baca/tulis `.DOCX`, `.ODT`, `.RTF`, `.MD`, `.HTML`, `.TXT`, ekspor `.PDF` native via `krilla`, tata letak halaman & rasterizer WYSIWYG **Vello CPU** (`wordcraft-doc`, `wordcraft-layout`, `wordcraft-render`, `wordcraft-docx`, `wordcraft-pdf`, `wordcraft-formats`), mode Kertas Gelap, & konverter CLI. |
| `CR-02` | **Office** | **GridCraft** (`Office/GridCraft`) | [`storytold/gridcraft`](https://github.com/storytold/gridcraft) | Wave 14 | `P0` | **Spreadsheet & Analitik Data Pure-Rust**: baca/tulis `.XLSX`, `.XLS`, `.ODS`, `.CSV`, mesin formula modern (fungsi finansial/statistik/lookup, grafik ketergantungan sel), pemformatan kondisional, grafik Vello CPU, & ekspor `.PDF`/`.CSV`. |
| `CR-03` | **Office** | **DeckCraft** (`Office/DeckCraft`) | [`storytold/deckcraft`](https://github.com/storytold/deckcraft) | Wave 14 | `P0` | **Studio Presentasi & Slide Deck Pure-Rust**: baca/tulis `.PPTX`, `.ODP`, ekspor `.PDF`/PNG via `krilla`/Vello CPU, tata letak master slide, tipografi `harfrust`/`skrifa`, bentuk vektor, tabel, & mode presentasi layar penuh. |
| `CR-04` | **Office** | **PdfCraft** (`Office/PdfCraft`) | [`storytold/pdfcraft`](https://github.com/storytold/pdfcraft) | Wave 14 | `P0` | **PDF Workbench & Studio Dokumen Pure-Rust**: baca/render PDF akurat (`hayro` + Vello CPU), gabung (*merge*), pisah (*split*), putar & susun ulang halaman, anotasi, redaksi teks, kompresi, & proteksi enkripsi `.PDF`. |
| `CR-05` | **Graphics** | **DesignCraft** (`Graphics/DesignCraft`) | [`storytold/designcraft`](https://github.com/storytold/designcraft) | Wave 14 | `P1` | **Desktop Publishing & Tata Letak Halaman Pure-Rust**: editor tata letak multi-halaman (majalah, buku, brosur), *master pages*, alur teks bertautan (*threaded text frames*), grid/bleed/margin presisi, & ekspor `.PDF` siap cetak. |
| `CR-06` | **Graphics** | **PhotoCraft** (`Graphics/PhotoCraft`) | [`storytold/photocraft`](https://github.com/storytold/photocraft) | Wave 14 | `P0` | **Editor Foto & Raster Berlapis Pure-Rust**: baca/tulis `.PSD` nyata, `.PNG`/`.JPG`/`.WebP`/`.BMP`, tumpukan layer & *blend modes*, masker non-destruktif, penyesuaian warna (Exposure/Curves/HSL), kuas & lapisan tipografi. |
| `CR-07` | **Graphics** | **FigCraft** (`Graphics/FigCraft`) | [`storytold/figcraft`](https://github.com/storytold/figcraft) | Wave 14 | `P1` | **Studio Desain Antarmuka UI/UX & Prototyping Pure-Rust**: kanvas tak terbatas, *frames* & *auto-layout*, komponen berulang, *design tokens*/variabel warna, pratinjau alur prototipe, & ekspor `.SVG`/`.PNG`/CSS. |
| `CR-08` | **Graphics** | **VectorCraft** (`Graphics/VectorCraft`) | [`storytold/vectorcraft`](https://github.com/storytold/vectorcraft) | Wave 14 | `P1` | **Ilustrasi Vektor & Desain Presisi Pure-Rust**: kurva Bézier kubik/pena, operasi boolean (*Union/Subtract/Intersect/Exclude*), gradien linear/radial, stroke & lapisan vektor, serta impor/ekspor `.SVG` & `.PDF` via Vello CPU. |
| `CR-09` | **Multimedia** | **FilmCraft** (`Multimedia/FilmCraft`) | [`storytold/filmcraft`](https://github.com/storytold/filmcraft) | Wave 14 | `P1` | **Non-Linear Video Editor (NLE) Pure-Rust**: timeline multi-trek video & audio, pemotongan/transisi klip, koreksi warna (*color grading* LUT/lift-gamma-gain), pratinjau frame real-time, mixer audio, & ekspor berkas video. |
| `CR-10` | **Multimedia** | **SoundCraft** (`Multimedia/SoundCraft`) | [`storytold/soundcraft`](https://github.com/storytold/soundcraft) | Wave 14 | `P1` | **Digital Audio Workstation (DAW) & Editor Gelombang Pure-Rust**: tampilan waveform & spektrogram multi-trek, potong/fade/normalisasi non-destruktif, efek DSP murni Rust (EQ parametrik, kompresor, reverb), perekaman & ekspor `.WAV`/`.FLAC`. |
| `CR-11` | **Graphics** | **LightCraft** (`Graphics/LightCraft`) | [`storytold/lightcraft`](https://github.com/storytold/lightcraft) | Wave 15 | `P1` | **Studio Cuci Foto Non-Destruktif**: membuka RAW kamera dan JPG/PNG, pajanan, kurva nada, HSL, gradasi warna, masker, dan 41 preset; ekspor JPG/PNG/TIFF. |
| `CR-12` | **Multimedia** | **EffectCraft** (`Multimedia/EffectCraft`) | [`storytold/effectcraft`](https://github.com/storytold/effectcraft) | Wave 15 | `P1` | **Studio Motion Graphics & Komposisi**: layer, kunci, 308 efek, animasi huruf, masker dan matte, layer 3D dengan kamera, suara; pratinjau dan ekspor MP4/WebM/MOV/GIF di latar. |
| `CR-13` | **Multimedia** | **AniCraft** (`Multimedia/AniCraft`) | [`storytold/anicraft`](https://github.com/storytold/anicraft) | Wave 15 | `P1` | **Studio Animasi 2D Berlinimasa**: alat vektor, kunci, gerak klasik/bentuk/gerak dengan 28 laju, simbol, bayangan frame, suara; ekspor GIF/WebP/Lottie/HTML/SVG. |
| `CR-14` | **Graphics** | **CadCraft** (`Graphics/CadCraft`) | [`storytold/cadcraft`](https://github.com/storytold/cadcraft) | Wave 15 | `P1` | **Studio Gambar Teknik CAD 2D**: baris perintah, snap objek, layer, ukuran, arsir, lembar cetak; membuka dan menyimpan DXF/DWG, ekspor PDF/SVG. |
| `CR-15` | **Graphics** | **TextureCraft** (`Graphics/TextureCraft`) | [`storytold/texturecraft`](https://github.com/storytold/texturecraft) | Wave 15 | `P1` | **Studio Lukis Tekstur 3D**: melukis warna, kekasaran, logam, dan relief langsung di model, 93 material, masker pintar dari ukuran model, tampilan UV; ekspor peta PNG dan GLB. |
| `CR-16` | **Graphics** | **MaterialCraft** (`Graphics/MaterialCraft`) | [`storytold/materialcraft`](https://github.com/storytold/materialcraft) | Wave 15 | `P1` | **Perancang Material Prosedural**: graf dengan lebih dari 500 jenis simpul, 30 material siap pakai, pratinjau 3D langsung; ekspor peta PNG. |
| `CR-17` | **Graphics** | **StencilCraft** (`Graphics/StencilCraft`) | [`storytold/stencilcraft`](https://github.com/storytold/stencilcraft) | Wave 15 | `P1` | **Studio Stensil & Pola Potong**: papan berskala milimeter, sepuluh jenis proses, 24 pembangkit pola, koreksi lebar potong, pembagian lembar; ekspor SVG/DXF/PDF/PNG dan G-code laser. |

---

### Pilar I — Agen AI, Web & Kanvas (`Wave 16` · 5 Port: 3 Blood Native ELF + 2 .NET)

Program yang membuat program. Tiga port memakai bahasa **Blood** (ELF statis dengan musl dan `libbz.a`, lewat `src/Common/blood-port`), dua lainnya **.NET 10** di atas RustCLR (lewat `src/Common/dotnet-port`). Ketiga agennya membawa panduan yang sama tentang Buitenzorg OS (`src/Common/agent-guide`), sehingga bisa membangun program konsol, desktop, dan Blazor di perangkat dengan `csc`.

| ID | Kategori | Aplikasi | Upstream | Gelombang | Prioritas | Ringkasan |
|---|---|---|---|---|:-:|---|
| `AG-01` | **Internet** | **Fcb** (`Internet/Fcb`) | [`firecrawl/firecrawl-blood`](https://github.com/firecrawl/firecrawl-blood) | Wave 16 | `P1` | **Web dan Dokumen menjadi Markdown**: satu halaman, seluruh situs yang bisa dilanjutkan, PDF/DOCX/PPTX/XLSX/EPUB, API Firecrawl v2, dan server MCP. |
| `AG-02` | **Developer** | **Ocb** (`Developer/Ocb`) | [`DanielOu1208/ocb`](https://github.com/DanielOu1208/ocb) | Wave 16 | `P1` | **Agen Koding untuk Konsol**: aplikasi terminal OpenCode dalam bahasa Blood; model bebas, sesi bertab, subagen, MCP, dan membangun program dengan `csc`. |
| `AG-03` | **Graphics** | **Napkin Canvas** (`Graphics/NapkinCanvas`) | [`rassul-red/napkin-canvas`](https://github.com/rassul-red/napkin-canvas) | Wave 16 | `P1` | **Papan Desain HTML**: semua desain satu folder di satu papan, catatan dan coretan, ubah langsung di kartu, ekspor PNG/PDF, dan agen koding lewat MCP. |
| `AG-04` | **Developer** | **DotCode** (`Developer/DotCode`) | [`DotNetVibeCoderz/Vibe_Dev`](https://github.com/DotNetVibeCoderz/Vibe_Dev/tree/main/DotCode) | Wave 16 | `P1` | **Agen Koding .NET Buatan Indonesia**: menulis, membangun, dan menguji program konsol, desktop, dan Blazor di perangkat ini; bertanya dulu sebelum tindakan berisiko. |
| `AG-05` | **Productivity** | **Marbots** (`Productivity/Marbots`) | [`DotNetVibeCoderz/Vibe_Dev`](https://github.com/DotNetVibeCoderz/Vibe_Dev/tree/main/Marbots) | Wave 16 | `P1` | **Tim Bot AI di Peramban**: Boss Man menyusun rencana, membagi tugas, meninjau, dan melapor; 58 templat peran, persetujuan, memori, server MCP bawaan, dan jadwal. |

---

### Pembaruan Infrastruktur Pendukung untuk Fase 2
- **Upgrade `tools/app-browser` & `site/scripts/build_catalog.py`**: memperluas pemindai katalog agar mengenali sekaligus struktur **2 tingkat** (`src/<Category>/<App>`) dan **3 tingkat** (`src/Profession/<ProfessionName>/<AppName>` serta `src/Widget/<Category>/<NamaWidget>`), lengkap dengan filter **Profesi**, **Widget**, dan **AI/Internet** di App Browser maupun GitHub Pages 3D Storefront.

---

## 5. Standar Struktur Kategori Repository

Setiap produk baru wajib mengikuti salah satu dari 3 pola struktur resmi sesuai [Instructions.txt](Instructions.txt) agar otomatis terdeteksi oleh **`Buitenzorg App Browser`** dan generator GitHub Pages:

```text
# 1. Aplikasi Umum & Aplikasi AI/Internet (2 level):
src/<Kategori>/<NamaAplikasi>/
packages/<Kategori>/<NamaAplikasi>/

# 2. Aplikasi Profesi Khusus (3 level — 1 profesi dapat memiliki >1 aplikasi):
src/Profession/<ProfessionName>/<AppName>/
packages/Profession/<ProfessionName>/<AppName>/

# 3. Widget Desktop Harian (3 level):
src/Widget/<Category>/<NamaWidget>/
packages/Widget/<Category>/<NamaWidget>/

# Struktur internal standar di setiap folder produk:
├── app.manifest                 # Manifest resmi Buitenzorg OS (id, name, type, language, permissions, mis. ai.cloud)
├── icon.png                     # Ikon aplikasi/widget beresolusi bersih
├── README.md                    # Penjelasan fitur, asal (Original vs Port/Clone + atribusi), cara build & jalankan
├── docs/
│   ├── architecture.md          # Arsitektur teknis, skema DB SQLite / AI Vault & keputusan desain
│   ├── user-guide.md            # Panduan pemakaian & pintasan keyboard
│   ├── testing.md               # Hasil self-test PC & verifikasi QEMU Buitenzorg OS
│   ├── screenshot/              # Minimal 2-5 screenshot live dari emulator Buitenzorg OS (QEMU)
│   └── marketing/
│       ├── id/                  # Grafis promosi Bahasa Indonesia (GPT Image Flare) + marketing-copy.md
│       └── en/                  # Grafis promosi English (GPT Image Flare) + marketing-copy.md
└── ... (kode sumber & aset)
```

Kategori resmi yang digunakan pada `src/` dan `packages/`:
- **Aplikasi Umum, Aksesibilitas & AI/Internet:** `Office`, `Work`, `Productivity`, `Communication`, `Finance`, `Security`, `Developer`, `Education`, `Games`, `Entertainment`, `Graphics`, `Multimedia`, `Internet`, `Lifestyle`, `Home`, `Utilities`, `Accessibility`.
- **Aplikasi Profesi (`Profession/<ProfessionName>`):** `Cashier`, `Mechanic`, `ParkingGateAttendant`, `MissileExpert`, `DronePilot`, `Army`, `Navy`, `Aviation`, `Architect`, `TrafficPolice`, `FerryFieldOfficer`, `Teacher`, `CivilEngineer`, `BPN`, `Healthcare`, `Pharmacist`, `ElectricalEngineer`, `Logistics`, `Agriculture`, `Culinary`, `Legal`, `Mining`, `NetworkAdmin`, `Media`, `DataScientist`.
- **Widget Harian (`Widget/<Category>`):** `Work`, `Education`, `Home`, `Entertainment`.

---

## 6. Definition of Done (DoD) Setiap Aplikasi

Sebuah aplikasi baru baru boleh ditandai `[x]` (**Selesai**) di [Progress.md](Progress.md) apabila seluruh kriteria berikut terpenuhi:

1. **Bahasa, Toolchain Resmi & Anti-Duplikasi**: Dibangun dengan bahasa yang didukung resmi Buitenzorg OS (`C#`, `Blood`, `Rust`, `Zig`, `C`, `JS/TS/Python`, atau `Web`) tanpa dependensi eksternal terlarang, serta **tidak menduplikasi fungsi** built-in apps maupun aplikasi yang sudah ada di repository.
2. **Kualitas UI/UX, Multi-Bahasa (Wajib ID + EN) & Standar AI Hibrida**: Tampilan modern, responsif, mendukung tema gelap/terang, **minimal mendukung 2 bahasa (Bahasa Indonesia & English)** — mengikuti pengaturan bahasa OS (`SETTING LANGUAGE`) maupun toggle langsung di aplikasi — dan khusus aplikasi AI/Internet wajib menyediakan **mode AI lokal (`Buitenzorg.AI`) serta mode eksternal/awan dengan konfigurasi manual maupun baca otomatis dari OS Secret Vault (`Buitenzorg.Security.SecretVault`, izin `ai.cloud`)**.
3. **Verifikasi Otomatis (`--selftest`)**: Lulus 100% uji otomatis di PC **dan** di emulator **Buitenzorg OS (QEMU)** dengan penanda `MILESTONE: <APP> OK`.
4. **Kemasan Installer (`.bzpkg`)**: Berhasil dikemas dengan `bz pack` (ukuran di bawah batas pengunggahan/distribusi wajar, terpasang mulus via `bz install` / `bz repo`), dilengkapi berkas `.sha256` dan `packages/.../README.md`.
5. **Dokumentasi & Visual Lengkap**: Tersedia `README.md` (dengan info jelas *Original* vs *Port/Clone*), dokumentasi teknis di `docs/`, tangkapan layar asli QEMU di `docs/screenshot/`, dan paket promosi di `docs/marketing/`.
6. **Sinkronisasi Katalog**: Terdaftar rapi di [README.md](README.md) root, terdeteksi mulus di `tools/app-browser` (`--selftest` lulus), dan diperbarui di [Progress.md](Progress.md).
