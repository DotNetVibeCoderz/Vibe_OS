# Buitenzorg-Apps

Kumpulan aplikasi resmi dan perangkat pendukung ekosistem **[Buitenzorg OS](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg)** — sistem operasi hibrida berbasis kernel **Rust** (ring 0) dan dunia aplikasi **C# / .NET** (ring 3).

Seluruh aplikasi di repository ini dibangun menggunakan bahasa pemrograman resmi yang didukung Buitenzorg OS, dikemas menjadi paket installer universal **`.bzpkg`**, dan **diuji langsung di emulator Buitenzorg OS (QEMU)**.

> **Katalog Web 3D & Unduhan Resmi (GitHub Pages):** **[https://dotnetvibecoderz.github.io/Vibe_OS/](https://dotnetvibecoderz.github.io/Vibe_OS/)** — jelajahi **152 aplikasi OS + App Browser (162 Paket Pasar!)** secara interaktif (pencarian instan, filter 20 kategori termasuk **Wave 16 Agen & Kanvas** (`Marbots v0.3.1`, `DotCode v0.9.1`, `Ocb v0.1.0`, `Napkin Canvas v0.6.1`, `Fcb v0.6.0`), **Wave 14–15 Storytold ArtCraft Pure-Rust Suite (`WordCraft v0.22.2`, `GridCraft v0.20.2`, `DeckCraft v0.20.1`, `PdfCraft v0.24.1`, `DesignCraft v0.23.1`, `PhotoCraft v0.26.1`, `FigCraft v0.21.0`, `VectorCraft v0.25.3`, `FilmCraft v0.21.1`, `SoundCraft v0.21.0`, `LightCraft v0.24.0`, `EffectCraft v0.27.1`, `AniCraft v0.4.0`, `CadCraft v0.22.1`, `TextureCraft v0.7.4`, `MaterialCraft v0.5.1`, `StencilCraft v0.1.1` + `craft-bz-ui` Ribbon Multi-Tab & Responsif HP/PC/TV) & `PerambanServo`**, **38 aplikasi Profesi Khusus** Wave 5–7 & Wave 12 Data Scientist `MlStudio v2` + `RlStudio`, **14 Game 2D/3D** Wave 13, **22 Widget Desktop** Wave 8, **20 Aplikasi AI Hibrida** Wave 9–10, dan **6 Aplikasi Aksesibilitas & Dukungan Disabilitas** Wave 11, pratinjau QEMU & Blender 3D, unduh langsung `.bzpkg`/`.sha256`, serta halaman **[Buitenzorg OS & Dokumentasi Resmi](https://dotnetvibecoderz.github.io/Vibe_OS/buitenzorg-os.html)**). Lihat galeri screenshot & kit marketing siap publikasi (ID/EN) di **[docs/README.md](docs/README.md)**.

![Adwam for Buitenzorg OS — Showcase Banner](src/Lifestyle/Adwam/docs/marketing/id/02-keynote-banner-landscape.png)

---

## Struktur Repository

Repository ini mengikuti struktur standar 3 folder utama dengan organisasi 2 tingkat (`<Kategori>/<NamaAplikasi>`) untuk aplikasi harian dan 3 tingkat (`Profession/<Profesi>/<Aplikasi>` & `Widget/<Kategori>/<Widget>`) pada `src/` dan `packages/`:

```text
Buitenzorg-Apps/
├── README.md                              # Dokumentasi utama & katalog 152 aplikasi OS (berkas ini)
├── PLAN.md                                # Roadmap 152 produk (Fase 1 Harian + Fase 2 Profesi/Widget/AI/Aksesibilitas + Fase 3 Wave 14–15 Storytold Craft Suite + Wave 16 Agen & Kanvas)
├── Progress.md                            # Tracker pengembangan per gelombang & siklus (152 aplikasi terverifikasi live QEMU!)
├── Instructions.txt                       # Pedoman standar pengembangan ekosistem (termasuk dwibahasa ID+EN)
├── docs/                                  # Galeri screenshot & kit konten marketing gambar ID/EN (GPT Image Flare)
├── site/                                  # GitHub Pages 3D Interactive Marketing & Download Storefront (ID/EN)
├── src/                                   # Kode sumber aplikasi (Level 1: Kategori / Level 2: Aplikasi)
│   ├── Accessibility/BrailleStudio/       # Konverter Latin↔Braille 6-Titik UEB, Perkins & Embosser .BRF (Original · ID/EN)
│   ├── Accessibility/DyslexiaReader/      # Pembaca Ramah Disleksia: Bionic, Reading Ruler & 4 Palet Tenang (Original · ID/EN)
│   ├── Accessibility/EyeSwitchControl/    # Kendali Saklar Tunggal 4×6, Kode Morse & Pelacak Kedipan CV (Original · ID/EN)
│   ├── Accessibility/SightGuide/          # Asisten Tuna Netra AI, Detektor Rupiah/USD & Pembesar OCR 8× (Original · ID/EN)
│   ├── Accessibility/SignBridge/          # Penerjemah Bahasa Isyarat BISINDO/ASL & Live Caption Besar (Original · ID/EN)
│   ├── Accessibility/VoiceBoardAAC/       # Papan Komunikasi AAC 3×3 Fitzgerald Key, Switch Scan & SQLite 3 (Original · ID/EN)
│   ├── Common/agent-guide/               # Buitenzorg OS Notes for Coding Agents: Shell, csc, Buitenzorg.UI API (DotCode, Ocb & Marbots)
│   ├── Common/blood-port/                # Build & Pack of the Blood Ports: Fcb, Ocb & Napkin Canvas
│   ├── Common/craft-bz-app/               # Shared Pure-Rust Frame of the Wave 15 Craft Apps: Window, Panel, Files & Self-Test
│   ├── Common/craft-bz-ui/                # Shared Pure-Rust MS-Office Multi-Tab Ribbon & Phone/Tablet/PC/TV Responsive Chrome
│   ├── Common/dotnet-port/               # Build & Pack of the .NET Ports: DotCode & Marbots
│   ├── Communication/Surat/               # Klien Email Eksekutif 3-Panel, .MBX & RFC 5322 .EML (Original · ID/EN)
│   ├── Developer/ApiLab/                  # Klien REST API, Inspektor JSON Berwarna & cURL (Original · ID/EN)
│   ├── Developer/DevKit/                  # 6-in-1 Base64, SHA-256/CRC32, JWT, Regex, UUID & Epoch (Original · ID/EN)
│   ├── Developer/SqlPilot/                # Studio NL-to-SQLite 3 AI, Guard Read-Only & EXPLAIN Plan (Original · ID/EN)
│   ├── Developer/DotCode/                # .NET Coding Agent: Writes, Builds & Tests C#, Desktop & Blazor on the Device · Gravicode DotCode v0.9 (Port · ID/EN)
│   ├── Developer/Ocb/                    # Terminal Coding Agent: Any Model, Subagents, Skills & MCP · DanielOu1208/ocb v0.1 (Port · EN)
│   ├── Education/AtlasDunia/              # Atlas Kartografi Skia, Busur Geodesik Haversine & Kuis (Original · ID/EN)
│   ├── Education/GrafikaMath/             # Kalkulator Grafik 2D & Studio Kalkulus Skia (Original · ID/EN)
│   ├── Education/IngatKartu/              # Studio Flashcard & Spaced Repetition SM-2 (Original · ID/EN)
│   ├── Education/KamusNusantara/          # Kamus Offline KBBI & EN↔ID + Fuzzy Levenshtein (Original · ID/EN)
│   ├── Education/KetikCepat/              # Pelatih Mengetik 10 Jari, Peta QWERTY & WPM (Original · ID/EN)
│   ├── Education/NadaLatih/               # Teori Musik, Piano 2 Oktaf, Pelog Nusantara & Ekspor WAV (Original · ID/EN)
│   ├── Education/PetaPikir/               # Studio Mind Map Kurva Bezier Skia & Outline MD (Original · ID/EN)
│   ├── Education/TutorBelajar/            # Pendamping Belajar Sokratik & Kuis Adaptif STEM (Original · ID/EN)
│   ├── Education/UnsurKimia/              # Tabel Periodik 50 Unsur, Model Bohr Skia & Massa Molar (Original · ID/EN)
│   ├── Entertainment/StoryForge/          # Fiksi Interaktif & Dungeon Master AI, 3 Dunia & D20 (Original · ID/EN)
│   ├── Finance/KasHarian/                 # Buku Kas Multi-Dompet, Donat Skia & Invoice PPN 11% (Original · ID/EN)
│   ├── Games/BalapNusantara/              # Balap Arkade Pseudo-3D Sirkuit Nusantara + Aset 3D Blender & GPT Image Flare (Original · ID/EN)
│   ├── Games/BentengKebun/                # Tower Defense Kebun Raya Nusantara 3 Menara + Aset GPT Image Flare (Original · ID/EN)
│   ├── Games/BoyEmu/                      # Emulator Game Boy Sharp SM83, PPU 160×144 & Debugger Live (Original · ID/EN)
│   ├── Games/Catur/                       # Catur Nusantara FIDE, AI Alpha-Beta & 12 Puzzle (Original · ID/EN)
│   ├── Games/CyberMaze3D/                 # Labirin 3D First-Person DDA Raycasting Tekstur Kawung Neon & Radar 2D (Original · ID/EN)
│   ├── Games/KartuNusantara/              # Duel Kartu Taktis Mitologi Nusantara 10 Pahlawan & 3 Bos AI (Original · ID/EN)
│   ├── Games/KopiDash/                    # Game Kasual Barista Kedai Kopi Nusantara, 5 Bahan & Kombo Tip (Original · ID/EN)
│   ├── Games/PapanKlasik/                 # Reversi 8×8 & Empat Beruntun 6×7 AI Alpha-Beta Skia (Original · ID/EN)
│   ├── Games/RimbaQuest/                  # RPG Petualangan Aksi 2D Rimba & Candi + Aset GPT Image Flare (Original · ID/EN)
│   ├── Games/SamudraQuest/                # Petualangan Maritim Kapal Pinisi, 4 Pelabuhan Rempah & Meriam (Original · ID/EN)
│   ├── Games/Sudoku/                      # Studio Sudoku 9×9 Solusi Tunggal & Harian (Original · ID/EN)
│   ├── Games/TebakKata/                   # Tebak Kata 5 Huruf Katla ID & Wordle EN Luring (Original · ID/EN)
│   ├── Games/TriviaArenaAI/               # Arena Kuis Trivia AI 1–4 Pemain, Streak & Topik Kustom (Original · ID/EN)
│   ├── Games/UlarTangga3D/                # Game Papan 2.5D Ular Tangga 10×10 Kepulauan Nusantara & Dadu 3D (Original · ID/EN)
│   ├── Graphics/DesignCraft/              # Flagship Pure-Rust DTP & Print Layout: storytold/designcraft v0.23 · Vello CPU, HarfRust 2-Col & Krilla PDF (Port · ID/EN)
│   ├── Graphics/PhotoCraft/               # Flagship Pure-Rust Photo Editor: storytold/photocraft v0.26 · Layers, RGB Histogram, CPU Filters & .PSD (Port · ID/EN)
│   ├── Graphics/FigCraft/                 # Flagship Pure-Rust UI/UX Design: storytold/figcraft v0.21 · Auto Layout, Boolean Groups & SVG/PDF/PNG (Port · ID/EN)
│   ├── Graphics/VectorCraft/              # Flagship Pure-Rust Vector Illustration: storytold/vectorcraft v0.25 · Bézier Pen, Pathfinder & SVG/PDF (Port · ID/EN)
│   ├── Graphics/PikselKarya/              # Studio Pixel Art 16×16, Animasi 4-Frame & PNG (Original · ID/EN)
│   ├── Graphics/SketsaVektor/             # Studio Diagram & Flowchart Vektor 2D Skia + SVG (Original · ID/EN)
│   ├── Graphics/LightCraft/              # Flagship Pure-Rust Photo Developer: RAW, Tone Curve, HSL, Masks & 41 Presets · storytold/lightcraft v0.24 (Port · ID/EN)
│   ├── Graphics/CadCraft/                # Flagship Pure-Rust 2D CAD Drafting: Command Line, Snaps, Dimensions & DXF/DWG/PDF · storytold/cadcraft v0.22 (Port · ID/EN)
│   ├── Graphics/TextureCraft/            # Flagship Pure-Rust 3D Texture Painting: PBR Layers, 93 Materials & Smart Masks · storytold/texturecraft v0.7 (Port · ID/EN)
│   ├── Graphics/MaterialCraft/           # Flagship Pure-Rust Procedural PBR Materials: 500+ Nodes, 3D Preview & PNG Maps · storytold/materialcraft v0.5 (Port · ID/EN)
│   ├── Graphics/StencilCraft/            # Flagship Pure-Rust Stencil & Cutting: Puzzles, Kerf, Sheets & Laser G-code · storytold/stencilcraft v0.1 (Port · ID/EN)
│   ├── Graphics/NapkinCanvas/            # HTML Design Board for People & Agents: Notes, Live Edit, PNG/PDF & MCP · rassul-red/napkin-canvas v0.6 (Port · EN)
│   ├── Home/ChefFridge/                   # Asisten Kulkas-ke-Resep AI, Filter Diet, Nutrisi & Menu 7 Hari (Original · ID/EN)
│   ├── Home/HomeFixAI/                    # Diagnosis Perbaikan Rumah & Peralatan AI Berbasis Keselamatan (Original · ID/EN)
│   ├── Internet/Fcb/                     # Web, Sites & Documents to Markdown: Scrape, Crawl, Firecrawl v2 API & MCP · firecrawl/firecrawl-blood v0.6 (Port · ID/EN)
│   ├── Internet/KabarFeed/                # Pembaca Berita RSS 2.0/Atom 1.0 3-Panel & OPML (Original · ID/EN)
│   ├── Internet/PerambanServo/            # Peramban Web Modern Native Rust: Servo Stylo + Vello CPU + Boa ES2025 (Port · ID/EN)
│   ├── Lifestyle/Adwam/                   # Pendamping ibadah harian Muslim (Port · Android Adwam)
│   ├── Lifestyle/Cuaca/                   # Dasbor Cuaca Atmosferik, Kurva 24 Jam Skia & 7 Hari (Original · ID/EN)
│   ├── Lifestyle/FitCoachAI/              # Pelatih Kebugaran AI, Kalori/Makro Mifflin-St Jeor & Latihan 4 Hari (Original · ID/EN)
│   ├── Lifestyle/JurnalHarian/            # Buku Harian Pribadi Luring, Pelacak Mood & Markdown (Original · ID/EN)
│   ├── Lifestyle/TripGenius/              # Perencana Itinerary Wisata Terklaster, Kuliner Halal & Bujet AI (Original · ID/EN)
│   ├── Multimedia/IramaBeat/              # Mesin Drum 6×16, Synthesizer PCM & Ekspor WAV (Original · ID/EN)
│   ├── Multimedia/PodcastStudioAI/        # Studio Naskah Podcast AI, Penanda Bab WPM & Intro Jingle WAV (Original · ID/EN)
│   ├── Multimedia/PotongAudio/            # Pemotong Waveform Peak/RMS Skia, DSP -1dB & WAV (Original · ID/EN)
│   ├── Multimedia/VisionCaption/          # Galeri Foto Semantik AI, Palet HEX, Tag & Alt-Text WCAG (Original · ID/EN)
│   ├── Multimedia/FilmCraft/              # Flagship Pure-Rust Video Editor: storytold/filmcraft v0.21 · Timeline, Color Grading, Scopes & MOV/GIF (Port · ID/EN)
│   ├── Multimedia/SoundCraft/             # Flagship Pure-Rust Music Studio: storytold/soundcraft v0.21 · Mixer, Piano Roll, Live Playback & WAV/MIDI (Port · ID/EN)
│   ├── Multimedia/EffectCraft/           # Flagship Pure-Rust Motion Graphics: 308 Effects, Keyframes, 3D Layers & MP4/WebM/GIF · storytold/effectcraft v0.27 (Port · ID/EN)
│   ├── Multimedia/AniCraft/              # Flagship Pure-Rust 2D Animation: Timeline, Tweens, Symbols, Sound & GIF/Lottie/HTML · storytold/anicraft v0.4 (Port · ID/EN)
│   ├── Office/DeckCraft/                  # Flagship Pure-Rust Presentation Studio: storytold/deckcraft v0.20 · .PPTX, Vello CPU & Searchable .PDF (Port · ID/EN)
│   ├── Office/GridCraft/                  # Flagship Pure-Rust Spreadsheet: storytold/gridcraft v0.20.1 · 400+ Rumus Excel, Multi-Tab Ribbon & PDF 1.7 (Port · ID/EN)
│   ├── Office/LembarKerja/                # Spreadsheet 28+ formula & Live Chart Studio (Original · ID/EN)
│   ├── Office/Naskah/                     # Pengolah Dokumen & Pratinjau Halaman A4 Skia (Original · ID/EN)
│   ├── Office/PdfCraft/                   # Flagship Pure-Rust PDF Workbench: storytold/pdfcraft v0.24 · Hayro/Vello, Stempel, Gabung/Pisah & Ekstrak Teks (Port · ID/EN)
│   ├── Office/Slaid/                      # Studio Presentasi 16:9 Skia, Mode F5 & Ekspor HTML (Original · ID/EN)
│   ├── Office/WordCraft/                  # Flagship Pure-Rust Word Processor: storytold/wordcraft v0.22.1 + Multi-Tab Ribbon + Vello CPU + Krilla PDF (Port · ID/EN)
│   ├── Productivity/Kalender/             # Kalender Masehi/Hijriah, Libur Nasional & .ICS (Original · ID/EN)
│   ├── Productivity/Kontak/               # Buku Alamat 3-Panel, Grup & Ekspor vCard 3.0 (Original · ID/EN)
│   ├── Productivity/Marbots/             # Team of AI Bots Led by Boss Man: Tasks, Approvals, Memory, MCP & Schedules (Blazor) · Gravicode Marbots v0.3 (Port · ID/EN)
│   ├── Productivity/SmartPlanner/         # Perencana Blok Waktu Harian AI, Guard Overload & Ekspor .ICS (Original · ID/EN)
│   ├── Productivity/Tuntas/               # Papan Kanban 3 Kolom & Pomodoro Fokus Skia (Original · ID/EN)
│   ├── Profession/Architect/BuitenzorgCAD/ # Studio CAD Arsitektur 2D/2.5D, Snap 0.25m, BOQ & AutoCAD .DXF/.SVG (Original · ID/EN)
│   ├── Profession/Architect/SunPathStudio/ # Diagram Matahari Stereografik, Bayangan 2.5D, Overhang & Radiasi GHI (Original · ID/EN)
│   ├── Profession/Army/GroundWarSim/      # Simulator Pertempuran Darat 16×10 LOS, Satuan Gabungan & AAR (Original · ID/EN)
│   ├── Profession/Aviation/AtcRadarSim/   # Simulator Layar Radar ATC TMA 36 NM, STCA, ILS 3° & Flight Strips (Original · ID/EN)
│   ├── Profession/Aviation/FlightPlanner/ # Perencana Rute Udara Nusantara, Amplop CG % MAC, Fuel ICAO & METAR (Original · ID/EN)
│   ├── Profession/BPN/PetaBidang/         # Peta Bidang Kadastral TM-3°, Detektor Overlap, Surat Ukur, GeoJSON & SQLite 3 (Original · ID/EN)
│   ├── Profession/Cashier/PosKasir/       # Point of Sale (POS) Kasir, Barcode, Struk 58mm & SQLite 3 (Original · ID/EN)
│   ├── Profession/CivilEngineer/RabEstimator/      # Estimator RAB Konstruksi, AHSP PUPR, Kurva-S 12 Minggu & SQLite 3 (Original · ID/EN)
│   ├── Profession/CivilEngineer/RoadBridgeInspect/ # Inspeksi Jalan & Jembatan CV Sobel/Blob, Skor PCI/NK & SQLite 3 (Original · ID/EN)
│   ├── Profession/CivilEngineer/StructSim/# Simulator Struktur 2D FEM Pratt Truss, Balok WF, SFD/BMD & SNI (Original · ID/EN)
│   ├── Profession/DataScientist/DataWrangler/ # Studio EDA, Profil Statistik, Outlier IQR, Heatmap Pearson r & CSV (Original · ID/EN)
│   ├── Profession/DataScientist/FeatureVault/ # Feature Store MLOps SQLite 3 & Monitor Data Drift PSI/KS (Original · ID/EN)
│   ├── Profession/DataScientist/MlStudio/     # Visual ML Pipeline Designer v2: 12 Algo GraviLearn, 4-Fold CV, SHAP & SQLite 3 (Original · ID/EN)
│   ├── Profession/DataScientist/ModelEvalLab/ # Evaluasi Model ML, Kurva ROC-AUC Nyata, Threshold & Fairness Audit (Original · ID/EN)
│   ├── Profession/DataScientist/NotebookLab/  # Notebook Data Science Multi-Sel & Ekspor Asli Jupyter .IPYNB v4 (Original · ID/EN)
│   ├── Profession/DataScientist/RlStudio/     # Studio Reinforcement Learning RLNet: 5 Envs × 5 Agen (PPO/DQN/A2C/SAC/Q-Table) & SQLite 3 (Original · ID/EN)
│   ├── Profession/DronePilot/DroneMissionPlanner/ # Perencana Misi UAV, Geofence 520m, MAVLink .PLAN & HUD Skia (Original · ID/EN)
│   ├── Profession/ElectricalEngineer/CircuitLab/  # Simulator Rangkaian RC/Dioda/Logika Digital, Osiloskop 2-Ch, Bode & SPICE .CIR (Original · ID/EN)
│   ├── Profession/Logistics/GudangWMS/  # Peta rak, opname barcode dan mutasi SQLite (ID/EN)
│   ├── Profession/Logistics/ContainerLoad3D/  # Simulasi 3D kontainer dan truk (ID/EN)
│   ├── Profession/Media/TeleprompterPro/  # Teleprompter dan rundown (ID/EN)
│   ├── Profession/NetworkAdmin/NetTopoLab/  # Simulasi topologi luring (ID/EN)
│   ├── Profession/Mining/BoreholeLog/  # Log bor dan penampang (ID/EN)
│   ├── Profession/Legal/PerkaraDesk/  # Agenda, bukti dan draf (ID/EN)
│   ├── Profession/Culinary/KitchenCosting/  # HPP dan layar dapur (ID/EN)
│   ├── Profession/Agriculture/TaniSmart/  # Jurnal petak dan kalender (ID/EN)
│   ├── Profession/FerryFieldOfficer/FerryLoadBalance/ # Simulator Parkir Geladak Feri Ro-Ro, Heel/Trim/GM & SQLite 3 (Original · ID/EN)
│   ├── Profession/Healthcare/EcgVitalMonitor/     # Simulator Monitor ICU 3-Kanal, 4-Lead EKG, SpO2, EtCO2 & Aritmia ACLS (Original · ID/EN)
│   ├── Profession/Healthcare/KlinikEMR/           # Rekam Medis Klinik SOAP, ICD-10 Luring, Guard Alergi Obat & SQLite 3 (Original · ID/EN)
│   ├── Profession/Mechanic/ObdReader/     # Penganalisis OBD-II ELM327, Osiloskop Skia, DTC & SQLite 3 (Original · ID/EN)
│   ├── Profession/MissileExpert/GuidedMissileSim/ # Simulator Rudal Terpandu PN/APN, Mach/G-Load Skia & CSV (Original · ID/EN)
│   ├── Profession/Navy/BridgeNavSim/      # Simulator Anjungan Kapal, ECDIS Batimetri, Radar ARPA COLREG & Pasang (Original · ID/EN)
│   ├── Profession/Navy/SonarSimulator/    # Simulator Sonar PPI 360°, LOFAR Waterfall, Termoklin & TMA (Original · ID/EN)
│   ├── Profession/ParkingGateAttendant/PlateGate/ # Detektor & OCR Pelat Nomor Webcam, Tarif & SQLite 3 (Original · ID/EN)
│   ├── Profession/Pharmacist/ApotekDesk/  # Manajemen Apotek FEFO, Dosis Anak Spuit Skia, Interaksi Obat & SQLite 3 (Original · ID/EN)
│   ├── Profession/Teacher/GradeBook/      # Buku Nilai Kelas, Presensi, Grafik KKM Skia & SQLite 3 (Original · ID/EN)
│   ├── Profession/Teacher/InteractiveWhiteboard/ # Papan Tulis Interaktif, Busur 180° Virtual, Slide STEM & PNG/SVG (Original · ID/EN)
│   ├── Profession/TrafficPolice/TrafficLightSim/  # Simulator Lampu Lalu Lintas Polantas, Adaptif AI, Ambulans & LOS (Original · ID/EN)
│   ├── Security/KunciBrankas/             # Brankas Sandi PBKDF2/HMAC & 2FA TOTP RFC 6238 (Original · ID/EN)
│   ├── Utilities/KlipLayar/               # Studio Anotasi Vektor Skia, Sensor Privasi & PNG (Original · ID/EN)
│   └── Utilities/Konversi/                # Konverter Satuan Ilmiah SI/IEC, Suhu & Kurs FX (Original · ID/EN)
├── packages/                              # Paket installer siap pasang (.bzpkg + SHA-256 + README)
│   ├── Accessibility/BrailleStudio/braillestudio.bzpkg
│   ├── Accessibility/DyslexiaReader/dyslexiareader.bzpkg
│   ├── Accessibility/EyeSwitchControl/eyeswitchcontrol.bzpkg
│   ├── Accessibility/SightGuide/sightguide.bzpkg
│   ├── Accessibility/SignBridge/signbridge.bzpkg
│   ├── Accessibility/VoiceBoardAAC/voiceboardaac.bzpkg
│   ├── Communication/Surat/surat.bzpkg
│   ├── Developer/ApiLab/apilab.bzpkg
│   ├── Developer/DevKit/devkit.bzpkg
│   ├── Developer/SqlPilot/sqlpilot.bzpkg
│   ├── Developer/DotCode/dotcode.bzpkg
│   ├── Developer/Ocb/ocb.bzpkg
│   ├── Education/AtlasDunia/atlasdunia.bzpkg
│   ├── Education/GrafikaMath/grafikamath.bzpkg
│   ├── Education/IngatKartu/ingatkartu.bzpkg
│   ├── Education/KamusNusantara/kamusnusantara.bzpkg
│   ├── Education/KetikCepat/ketikcepat.bzpkg
│   ├── Education/NadaLatih/nadalatih.bzpkg
│   ├── Education/PetaPikir/petapikir.bzpkg
│   ├── Education/TutorBelajar/tutorbelajar.bzpkg
│   ├── Education/UnsurKimia/unsurkimia.bzpkg
│   ├── Entertainment/StoryForge/storyforge.bzpkg
│   ├── Finance/KasHarian/kasharian.bzpkg
│   ├── Games/BalapNusantara/balapnusantara.bzpkg
│   ├── Games/BentengKebun/bentengkebun.bzpkg
│   ├── Games/BoyEmu/boyemu.bzpkg
│   ├── Games/Catur/catur.bzpkg
│   ├── Games/PapanKlasik/papanklasik.bzpkg
│   ├── Games/RimbaQuest/rimbaquest.bzpkg
│   ├── Games/Sudoku/sudoku.bzpkg
│   ├── Games/TebakKata/tebakkata.bzpkg
│   ├── Games/TriviaArenaAI/triviaarenaai.bzpkg
│   ├── Graphics/DesignCraft/designcraft.bzpkg
│   ├── Graphics/PhotoCraft/photocraft.bzpkg
│   ├── Graphics/FigCraft/figcraft.bzpkg
│   ├── Graphics/VectorCraft/vectorcraft.bzpkg
│   ├── Graphics/PikselKarya/pikselkarya.bzpkg
│   ├── Graphics/SketsaVektor/sketsavektor.bzpkg
│   ├── Graphics/LightCraft/lightcraft.bzpkg
│   ├── Graphics/CadCraft/cadcraft.bzpkg
│   ├── Graphics/TextureCraft/texturecraft.bzpkg
│   ├── Graphics/MaterialCraft/materialcraft.bzpkg
│   ├── Graphics/StencilCraft/stencilcraft.bzpkg
│   ├── Graphics/NapkinCanvas/napkin.bzpkg
│   ├── Home/ChefFridge/cheffridge.bzpkg
│   ├── Home/HomeFixAI/homefixai.bzpkg
│   ├── Internet/Fcb/fcb.bzpkg
│   ├── Internet/KabarFeed/kabarfeed.bzpkg
│   ├── Internet/PerambanServo/perambanservo.bzpkg
│   ├── Lifestyle/Adwam/adwam.bzpkg
│   ├── Lifestyle/Cuaca/cuaca.bzpkg
│   ├── Lifestyle/FitCoachAI/fitcoachai.bzpkg
│   ├── Lifestyle/JurnalHarian/jurnalharian.bzpkg
│   ├── Lifestyle/TripGenius/tripgenius.bzpkg
│   ├── Multimedia/IramaBeat/iramabeat.bzpkg
│   ├── Multimedia/PodcastStudioAI/podcaststudioai.bzpkg
│   ├── Multimedia/PotongAudio/potongaudio.bzpkg
│   ├── Multimedia/VisionCaption/visioncaption.bzpkg
│   ├── Multimedia/FilmCraft/filmcraft.bzpkg
│   ├── Multimedia/SoundCraft/soundcraft.bzpkg
│   ├── Multimedia/EffectCraft/effectcraft.bzpkg
│   ├── Multimedia/AniCraft/anicraft.bzpkg
│   ├── Office/LembarKerja/lembarkerja.bzpkg
│   ├── Office/Naskah/naskah.bzpkg
│   ├── Office/Slaid/slaid.bzpkg
│   ├── Office/WordCraft/wordcraft.bzpkg
│   ├── Office/GridCraft/gridcraft.bzpkg
│   ├── Productivity/Kalender/kalender.bzpkg
│   ├── Productivity/Kontak/kontak.bzpkg
│   ├── Productivity/Marbots/marbots.bzpkg
│   ├── Productivity/SmartPlanner/smartplanner.bzpkg
│   ├── Productivity/Tuntas/tuntas.bzpkg
│   ├── Profession/Architect/BuitenzorgCAD/buitenzorgcad.bzpkg
│   ├── Profession/Architect/SunPathStudio/sunpathstudio.bzpkg
│   ├── Profession/Army/GroundWarSim/groundwarsim.bzpkg
│   ├── Profession/Aviation/AtcRadarSim/atcradarsim.bzpkg
│   ├── Profession/Aviation/FlightPlanner/flightplanner.bzpkg
│   ├── Profession/BPN/PetaBidang/petabidang.bzpkg
│   ├── Profession/Cashier/PosKasir/poskasir.bzpkg
│   ├── Profession/CivilEngineer/RabEstimator/rabestimator.bzpkg
│   ├── Profession/CivilEngineer/RoadBridgeInspect/roadbridgeinspect.bzpkg
│   ├── Profession/CivilEngineer/StructSim/structsim.bzpkg
│   ├── Profession/DataScientist/DataWrangler/datawrangler.bzpkg
│   ├── Profession/DataScientist/FeatureVault/featurevault.bzpkg
│   ├── Profession/DataScientist/MlStudio/mlstudio.bzpkg
│   ├── Profession/DataScientist/ModelEvalLab/modelevallab.bzpkg
│   ├── Profession/DataScientist/NotebookLab/notebooklab.bzpkg
│   ├── Profession/DronePilot/DroneMissionPlanner/dronemissionplanner.bzpkg
│   ├── Profession/ElectricalEngineer/CircuitLab/circuitlab.bzpkg
│   ├── Profession/Logistics/GudangWMS/gudangwms.bzpkg
│   ├── Profession/Logistics/ContainerLoad3D/containerload3d.bzpkg
│   ├── Profession/Media/TeleprompterPro/teleprompterpro.bzpkg
│   ├── Profession/NetworkAdmin/NetTopoLab/nettopolab.bzpkg
│   ├── Profession/Mining/BoreholeLog/boreholelog.bzpkg
│   ├── Profession/Legal/PerkaraDesk/perkaradesk.bzpkg
│   ├── Profession/Culinary/KitchenCosting/kitchencosting.bzpkg
│   ├── Profession/Agriculture/TaniSmart/tanismart.bzpkg
│   ├── Profession/FerryFieldOfficer/FerryLoadBalance/ferryloadbalance.bzpkg
│   ├── Profession/Healthcare/EcgVitalMonitor/ecgvitalmonitor.bzpkg
│   ├── Profession/Healthcare/KlinikEMR/klinikemr.bzpkg
│   ├── Profession/Mechanic/ObdReader/obdreader.bzpkg
│   ├── Profession/MissileExpert/GuidedMissileSim/guidedmissilesim.bzpkg
│   ├── Profession/Navy/BridgeNavSim/bridgenavsim.bzpkg
│   ├── Profession/Navy/SonarSimulator/sonarsimulator.bzpkg
│   ├── Profession/ParkingGateAttendant/PlateGate/plategate.bzpkg
│   ├── Profession/Pharmacist/ApotekDesk/apotekdesk.bzpkg
│   ├── Profession/Teacher/GradeBook/gradebook.bzpkg
│   ├── Profession/Teacher/InteractiveWhiteboard/interactivewhiteboard.bzpkg
│   ├── Profession/TrafficPolice/TrafficLightSim/trafficlightsim.bzpkg
│   ├── Security/KunciBrankas/kuncibrankas.bzpkg
│   ├── Utilities/KlipLayar/kliplayar.bzpkg
│   └── Utilities/Konversi/konversi.bzpkg
└── tools/                                 # Aplikasi pendukung lintas OS
    └── app-browser/                       # Buitenzorg App Browser (.NET 10 + Avalonia UI — Win/Mac/Linux)
```

---

## Daftar Aplikasi (Application Catalog)

| # | Aplikasi | Kategori | Versi | Bahasa / Runtime | Asal (Origin) | Ukuran `.bzpkg` | Status Uji OS | Keterangan Singkat | Tautan |
|---:|---|---|---|---|---|---:|---|---|---|
| 1 | **Adwam** | `Lifestyle` (`GAYA HIDUP`) | `1.44.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Port** dari Android `adwam-1.44.0.apk` (berbantuan REA) | `7.05 MiB` (40 berkas) | ✅ **34/34 OK** (`MILESTONE: ADWAM OK` di QEMU) | Pendamping ibadah harian Muslim 100% offline: jadwal shalat Kemenag RI & 7 metode global, ceklis fardhu/rawatib + mode safar, kompas kiblat (3 gaya dial), 75.561 masjid OSM, 34.210 kota dunia, 406 doa Hisnul Muslim + Arab RTL (`rustybuzz`) + audio Opus, tasbih digital, dan hafalan Leitner 4 tahap. | [Source & README](src/Lifestyle/Adwam/README.md) · [Docs](src/Lifestyle/Adwam/docs/architecture.md) · [Package](packages/Lifestyle/Adwam/README.md) · [Marketing ID](src/Lifestyle/Adwam/docs/marketing/id/marketing-copy.md) · [EN](src/Lifestyle/Adwam/docs/marketing/en/marketing-copy.md) |
| 2 | **LembarKerja** | `Office` (`PRODUKTIVITAS`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `162 KiB` (4 berkas) | ✅ **30/30 OK** (`MILESTONE: LEMBARKERJA OK` di QEMU) | Pengolah angka (*Spreadsheet & Live Chart Studio*) 100% offline & dwibahasa **ID/EN**: kisi multi-lembar `26×99`, 28+ fungsi Excel (`SUM`, `AVERAGE`, `MEDIAN`, `IF`, `VLOOKUP`, deteksi `#DIV/0!` & `#CIRC!`), grafik Batang/Garis/Donat anti-aliased, 3 templat bawaan, sortir A–Z/Z–A, ekspor `.CSV` & `.BZS`, tema Gelap & Terang. | [Source & README](src/Office/LembarKerja/README.md) · [Docs](src/Office/LembarKerja/docs/architecture.md) · [Package](packages/Office/LembarKerja/README.md) · [Marketing ID](src/Office/LembarKerja/docs/marketing/id/marketing-copy.md) · [EN](src/Office/LembarKerja/docs/marketing/en/marketing-copy.md) |
| 3 | **IngatKartu** | `Education` (`EDUKASI`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `175 KiB` (4 berkas) | ✅ **20/20 OK** (`MILESTONE: INGATKARTU OK` di QEMU) | Studio Flashcard & *Spaced Repetition* (**SM-2**) 100% offline & dwibahasa **ID/EN**: 4 dek bawaan (80 kartu: Inggris, Jepang, Ilmu Komputer & Buitenzorg OS, Sains), Mode Balik Kartu & Mode Ketik, editor kartu kustom, ekspor `.CSV`, heatmap aktivitas 10 minggu, donat penguasaan kartu, tema Gelap & Terang. | [Source & README](src/Education/IngatKartu/README.md) · [Docs](src/Education/IngatKartu/docs/architecture.md) · [Package](packages/Education/IngatKartu/README.md) · [Marketing ID](src/Education/IngatKartu/docs/marketing/id/marketing-copy.md) · [EN](src/Education/IngatKartu/docs/marketing/en/marketing-copy.md) |
| 4 | **Catur** *(Catur Nusantara)* | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `191 KiB` (4 berkas) | ✅ **20/20 OK** (`MILESTONE: CATUR OK` di QEMU) | Permainan Catur FIDE lengkap 100% offline & dwibahasa **ID/EN**: rokade, *en passant*, promosi pion, mesin AI Negamax Alpha-Beta + Quiescence (4 level), mode 2 Pemain Lokal, 12 teka-teki skakmat + *Hint*, 3 gaya papan (*Jati*, *Zamrud*, *Sabak*), bidak Staunton vektor, jam catur, SAN & ekspor `.PGN`. | [Source & README](src/Games/Catur/README.md) · [Docs](src/Games/Catur/docs/architecture.md) · [Package](packages/Games/Catur/README.md) · [Marketing ID](src/Games/Catur/docs/marketing/id/marketing-copy.md) · [EN](src/Games/Catur/docs/marketing/en/marketing-copy.md) |
| 5 | **Naskah** | `Office` (`PRODUKTIVITAS`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `138 KiB` (4 berkas) | ✅ **19/19 OK** (`MILESTONE: NASKAH OK` di QEMU) | Pengolah dokumen & studio pratinjau halaman **A4** langsung (`RustBCL Skia`) 100% offline & dwibahasa **ID/EN**: editor Markdown kaya, bilah sisip cepat (`H1`/`H2`/`B`/daftar/kutipan/tabel), 3 templat (*Laporan*, *Surat Resmi*, *CV*), statistik kata & waktu baca, ekspor `.MD` & `.HTML` siap cetak. | [Source & README](src/Office/Naskah/README.md) · [Docs](src/Office/Naskah/docs/architecture.md) · [Package](packages/Office/Naskah/README.md) · [Marketing ID](src/Office/Naskah/docs/marketing/id/marketing-copy.md) · [EN](src/Office/Naskah/docs/marketing/en/marketing-copy.md) |
| 6 | **Kalender** | `Productivity` (`PRODUKTIVITAS`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `126 KiB` (4 berkas) | ✅ **20/20 OK** (`MILESTONE: KALENDER OK` di QEMU) | Kalender & Agenda 100% offline dwibahasa **ID/EN**: tampilan Bulan & Agenda mendatang, tanggal ganda **Masehi + Hijriah**, 26 hari libur nasional Indonesia (2026–2027), tambah/hapus acara berkategori warna, simpan `.KLD`, dan ekspor standar RFC 5545 **`.ICS`**. | [Source & README](src/Productivity/Kalender/README.md) · [Docs](src/Productivity/Kalender/docs/architecture.md) · [Package](packages/Productivity/Kalender/README.md) · [Marketing ID](src/Productivity/Kalender/docs/marketing/id/marketing-copy.md) · [EN](src/Productivity/Kalender/docs/marketing/en/marketing-copy.md) |
| 7 | **Tuntas** | `Productivity` (`PRODUKTIVITAS`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `140 KiB` (4 berkas) | ✅ **21/21 OK** (`MILESTONE: TUNTAS OK` di QEMU) | Papan **Kanban 3 kolom** & studio fokus **Pomodoro** 100% offline dwibahasa **ID/EN**: alur *Akan Dikerjakan → Berjalan → Selesai*, prioritas & filter, cincin hitung mundur Pomodoro 25/5/15 (`RustBCL Skia`), mini-timer header, simpan `.TNT`, dan ekspor checklist Markdown. | [Source & README](src/Productivity/Tuntas/README.md) · [Docs](src/Productivity/Tuntas/docs/architecture.md) · [Package](packages/Productivity/Tuntas/README.md) · [Marketing ID](src/Productivity/Tuntas/docs/marketing/id/marketing-copy.md) · [EN](src/Productivity/Tuntas/docs/marketing/en/marketing-copy.md) |
| 8 | **Sudoku** | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `140 KiB` (4 berkas) | ✅ **19/19 OK** (`MILESTONE: SUDOKU OK` di QEMU) | Studio **Sudoku 9×9** 100% offline dwibahasa **ID/EN**: generator solusi tunggal terverifikasi MRV (Mudah/Sedang/Sulit/Ahli) + **Tantangan Harian**, mode Catatan Pensil 3×3, deteksi konflik, Petunjuk Cerdas MRV, Urung multi-langkah, papan angka 1–9, timer & statistik. | [Source & README](src/Games/Sudoku/README.md) · [Docs](src/Games/Sudoku/docs/architecture.md) · [Package](packages/Games/Sudoku/README.md) · [Marketing ID](src/Games/Sudoku/docs/marketing/id/marketing-copy.md) · [EN](src/Games/Sudoku/docs/marketing/en/marketing-copy.md) |
| 9 | **KunciBrankas** | `Security` (`UTILITY`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `151 KiB` (4 berkas) | ✅ **21/21 OK** (`MILESTONE: KUNCIBRANKAS OK` di QEMU) | Brankas kata sandi terenkripsi **100% offline** & **Autentikator 2FA TOTP (RFC 6238)** dwibahasa **ID/EN**: PBKDF2-HMAC-SHA256 + Encrypt-then-MAC (`.KBR`), kode 2FA 6 digit langsung, generator sandi + meter entropi, salin cepat & layar kunci *Master Password*. | [Source & README](src/Security/KunciBrankas/README.md) · [Docs](src/Security/KunciBrankas/docs/architecture.md) · [Package](packages/Security/KunciBrankas/README.md) · [Marketing ID](src/Security/KunciBrankas/docs/marketing/id/marketing-copy.md) · [EN](src/Security/KunciBrankas/docs/marketing/en/marketing-copy.md) |
| 10 | **KamusNusantara** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `146 KiB` (4 berkas) | ✅ **20/20 OK** (`MILESTONE: KAMUSNUSANTARA OK` di QEMU) | Kamus 100% luring dwibahasa **ID/EN** lintas 4 bidang (**KBBI baku**, **EN↔ID**, **Teknologi**, **Sains**): pencarian instan + koreksi salah ketik **Fuzzy Levenshtein**, fonetik IPA, sinonim/antonim, contoh kalimat dwibahasa, Kata Hari Ini & Markah. | [Source & README](src/Education/KamusNusantara/README.md) · [Docs](src/Education/KamusNusantara/docs/architecture.md) · [Package](packages/Education/KamusNusantara/README.md) · [Marketing ID](src/Education/KamusNusantara/docs/marketing/id/marketing-copy.md) · [EN](src/Education/KamusNusantara/docs/marketing/en/marketing-copy.md) |
| 11 | **KetikCepat** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `122 KiB` (4 berkas) | ✅ **13/13 OK** (`MILESTONE: KETIKCEPAT OK` di QEMU) | Pelatih mengetik **10 jari** & tes kecepatan **WPM** 100% luring dwibahasa **ID/EN**: 6 kurikulum (Baris Utama, Prosa ID/EN, **Kode C#/Rust**, Simbol), peta papan ketik QWERTY berkode warna jari interaktif, pelacak tombol terlemah & rekor WPM. | [Source & README](src/Education/KetikCepat/README.md) · [Docs](src/Education/KetikCepat/docs/architecture.md) · [Package](packages/Education/KetikCepat/README.md) · [Marketing ID](src/Education/KetikCepat/docs/marketing/id/marketing-copy.md) · [EN](src/Education/KetikCepat/docs/marketing/en/marketing-copy.md) |
| 12 | **Slaid** | `Office` (`OFFICE`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `114 KiB` (4 berkas) | ✅ **15/15 OK** (`MILESTONE: SLAID OK` di QEMU) | Studio presentasi **16:9** anti-aliased (`RustBCL Skia`) 100% luring dwibahasa **ID/EN**: 3 tema dek (*Obsidian*, *Sapphire*, *Ivory*), 4 tata letak (*Hero*, *Bullets*, *Metrics 2×2*, *Quote*), mode **Presentasi Layar Penuh (F5)**, catatan pembicara, simpan `.SLD` & ekspor dek **HTML**. | [Source & README](src/Office/Slaid/README.md) · [Docs](src/Office/Slaid/docs/architecture.md) · [Package](packages/Office/Slaid/README.md) · [Marketing ID](src/Office/Slaid/docs/marketing/id/marketing-copy.md) · [EN](src/Office/Slaid/docs/marketing/en/marketing-copy.md) |
| 13 | **KasHarian** | `Finance` (`FINANCE`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `120 KiB` (4 berkas) | ✅ **16/16 OK** (`MILESTONE: KASHARIAN OK` di QEMU) | Pembukuan arus kas & **Studio Invoice** 100% luring dwibahasa **ID (`Rp`) / EN (`$`)**: 4 kartu KPI, saldo **multi-dompet** (*Kas*, *Bank*, *E-Wallet*), grafik donat pengeluaran anti-aliased (`Skia`), faktur **PPN 11%**, simpan `.KAS`, ekspor **`.CSV`** & faktur **`.HTML`**. | [Source & README](src/Finance/KasHarian/README.md) · [Docs](src/Finance/KasHarian/docs/architecture.md) · [Package](packages/Finance/KasHarian/README.md) · [Marketing ID](src/Finance/KasHarian/docs/marketing/id/marketing-copy.md) · [EN](src/Finance/KasHarian/docs/marketing/en/marketing-copy.md) |
| 14 | **GrafikaMath** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `135 KiB` (4 berkas) | ✅ **18/18 OK** (`MILESTONE: GRAFIKAMATH OK` di QEMU) | Kalkulator grafik **2D** & studio eksplorasi kalkulus 100% luring dwibahasa **ID/EN**: parser *recursive-descent* 17 fungsi, plot **3 kurva serentak** (`Skia`), turunan $f'(x_0)$ & garis singgung klik-kanvas, integral **Simpson**, pencari akar real, 4 preset STEM, Tabel Nilai, simpan `.GRF` & ekspor **`.CSV`**. | [Source & README](src/Education/GrafikaMath/README.md) · [Docs](src/Education/GrafikaMath/docs/architecture.md) · [Package](packages/Education/GrafikaMath/README.md) · [Marketing ID](src/Education/GrafikaMath/docs/marketing/id/marketing-copy.md) · [EN](src/Education/GrafikaMath/docs/marketing/en/marketing-copy.md) |
| 15 | **TebakKata** | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `133 KiB` (4 berkas) | ✅ **17/17 OK** (`MILESTONE: TEBAKKATA OK` di QEMU) | Permainan tebak kata 5 huruf luring (**Katla ID & Wordle EN**): **160 kata terkurasi** (80 ID + 80 EN), evaluasi huruf ganda 2-lintasan, papan **QWERTY interaktif** berkode warna, mode Harian & Bebas, petunjuk 2-tingkat, statistik beruntun & distribusi 1–6 (`.TKT`). | [Source & README](src/Games/TebakKata/README.md) · [Docs](src/Games/TebakKata/docs/architecture.md) · [Package](packages/Games/TebakKata/README.md) · [Marketing ID](src/Games/TebakKata/docs/marketing/id/marketing-copy.md) · [EN](src/Games/TebakKata/docs/marketing/en/marketing-copy.md) |
| 16 | **SketsaVektor** | `Graphics` (`GRAPHICS`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `117 KiB` (4 berkas) | ✅ **13/13 OK** (`MILESTONE: SKETSAVEKTOR OK` di QEMU) | Studio diagram arsitektur, *flowchart* & vektor 2D 100% luring dwibahasa **ID/EN**: kanvas Skia anti-aliased, 4 bentuk, konektor panah berlabel, seret + snap kisi 10 px, 3 templat, simpan `.VKTR` & ekspor standar **SVG 1.1**. | [Source & README](src/Graphics/SketsaVektor/README.md) · [Docs](src/Graphics/SketsaVektor/docs/architecture.md) · [Package](packages/Graphics/SketsaVektor/README.md) · [Marketing ID](src/Graphics/SketsaVektor/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/SketsaVektor/docs/marketing/en/marketing-copy.md) |
| 17 | **PetaPikir** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `132 KiB` (4 berkas) | ✅ **14/14 OK** (`MILESTONE: PETAPIKIR OK` di QEMU) | Studio *Mind Map* & kerangka konsep 100% luring dwibahasa **ID/EN**: tata letak radial seimbang dengan kurva **Bezier Skia**, tampilan ganda *Peta Visual* + *Kerangka Teks*, 3 templat, simpan `.PMAP` & ekspor **Markdown `.MD`**. | [Source & README](src/Education/PetaPikir/README.md) · [Docs](src/Education/PetaPikir/docs/architecture.md) · [Package](packages/Education/PetaPikir/README.md) · [Marketing ID](src/Education/PetaPikir/docs/marketing/id/marketing-copy.md) · [EN](src/Education/PetaPikir/docs/marketing/en/marketing-copy.md) |
| 18 | **PikselKarya** | `Graphics` (`GRAPHICS`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `131 KiB` (4 berkas) | ✅ **14/14 OK** (`MILESTONE: PIKSELKARYA OK` di QEMU) | Studio seni piksel **16×16** & animator sprite **4-frame** 100% luring dwibahasa **ID/EN**: Pena, Penghapus, Ember BFS, Pipet, Simetri-X, Onion Skin, palet 16 warna Nusantara, 3 sprite animasi (*Robot*, *Kujang*, *Garuda*), `.PXL` & ekspor **PNG Sprite Sheet**. | [Source & README](src/Graphics/PikselKarya/README.md) · [Docs](src/Graphics/PikselKarya/docs/architecture.md) · [Package](packages/Graphics/PikselKarya/README.md) · [Marketing ID](src/Graphics/PikselKarya/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/PikselKarya/docs/marketing/en/marketing-copy.md) |
| 19 | **IramaBeat** | `Multimedia` (`MULTIMEDIA`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `127 KiB` (4 berkas) | ✅ **16/16 OK** (`MILESTONE: IRAMABEAT OK` di QEMU) | Studio mesin drum **6×16** & synthesizer PCM 16-bit 100% luring dwibahasa **ID/EN**: *Kick 808*, *Snare*, *Hi-Hat*, *Clap*, **Kendang**, *Bass Synth*, 4 *groove* (Lo-Fi/House/Nusantara/Synthwave), osiloskop gelombang & spektrum Skia, simpan `.IRM` & ekspor audio **`.WAV`**. | [Source & README](src/Multimedia/IramaBeat/README.md) · [Docs](src/Multimedia/IramaBeat/docs/architecture.md) · [Package](packages/Multimedia/IramaBeat/README.md) · [Marketing ID](src/Multimedia/IramaBeat/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/IramaBeat/docs/marketing/en/marketing-copy.md) |
| 20 | **Surat** | `Communication` (`COMMUNICATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `120 KiB` (4 berkas) | ✅ **12/12 OK** (`MILESTONE: SURAT OK` di QEMU) | Klien email eksekutif **3-panel** 100% luring dwibahasa **ID/EN**: 5 folder (*Kotak Masuk*, *Berbintang*, *Terkirim*, *Draf*, *Arsip*), pencarian instan, editor tulis/balas surat, simpan `.MBX` & ekspor standar **RFC 5322 `.EML`**. | [Source & README](src/Communication/Surat/README.md) · [Docs](src/Communication/Surat/docs/architecture.md) · [Package](packages/Communication/Surat/README.md) · [Marketing ID](src/Communication/Surat/docs/marketing/id/marketing-copy.md) · [EN](src/Communication/Surat/docs/marketing/en/marketing-copy.md) |
| 21 | **ApiLab** | `Developer` (`DEVELOPER`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `109 KiB` (4 berkas) | ✅ **12/12 OK** (`MILESTONE: APILAB OK` di QEMU) | Klien **REST API** & inspektor JSON berwarna (*JetBrains Mono*) dwibahasa **ID/EN**: metode GET/POST/PUT/PATCH/DELETE, koleksi endpoint, pretty-printer JSON, sandbox luring `bz://` + HTTP live, simpan `.API` & ekspor skrip **cURL**. | [Source & README](src/Developer/ApiLab/README.md) · [Docs](src/Developer/ApiLab/docs/architecture.md) · [Package](packages/Developer/ApiLab/README.md) · [Marketing ID](src/Developer/ApiLab/docs/marketing/id/marketing-copy.md) · [EN](src/Developer/ApiLab/docs/marketing/en/marketing-copy.md) |
| 22 | **TutorBelajar** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `147 KiB` (4 berkas) | ✅ **13/13 OK** (`MILESTONE: TUTORBELAJAR OK` di QEMU) | Pendamping belajar Sokratik & studio **kuis adaptif** 100% luring dwibahasa **ID/EN**: 4 bidang STEM (*Matematika*, *Ilmu Komputer*, *Fisika*, *Bahasa/Sejarah*), kartu rumus kunci, batang penguasaan dinamis, simpan `.TTR` & ekspor catatan `.MD`. | [Source & README](src/Education/TutorBelajar/README.md) · [Docs](src/Education/TutorBelajar/docs/architecture.md) · [Package](packages/Education/TutorBelajar/README.md) · [Marketing ID](src/Education/TutorBelajar/docs/marketing/id/marketing-copy.md) · [EN](src/Education/TutorBelajar/docs/marketing/en/marketing-copy.md) |
| 23 | **KabarFeed** | `Internet` (`INTERNET`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `129 KiB` (4 berkas) | ✅ **13/13 OK** (`MILESTONE: KABARFEED OK` di QEMU) | Pembaca berita **RSS 2.0 / Atom 1.0** & majalah editorial 3-panel bebas iklan dwibahasa **ID/EN**: parser XML RSS/Atom murni, 5 kanal, pencarian judul/isi, markah baca, simpan `.KBF` & ekspor langganan **OPML 2.0**. | [Source & README](src/Internet/KabarFeed/README.md) · [Docs](src/Internet/KabarFeed/docs/architecture.md) · [Package](packages/Internet/KabarFeed/README.md) · [Marketing ID](src/Internet/KabarFeed/docs/marketing/id/marketing-copy.md) · [EN](src/Internet/KabarFeed/docs/marketing/en/marketing-copy.md) |
| 24 | **Kontak** | `Productivity` (`PRODUCTIVITY`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `116 KiB` (4 berkas) | ✅ **11/11 OK** (`MILESTONE: KONTAK OK` di QEMU) | Buku alamat **3-panel** 100% luring dwibahasa **ID/EN**: 5 grup (*Semua*, *Favorit*, *Kerja*, *Keluarga*, *Komunitas*), avatar monogram, pencarian instan, formulir tambah cepat, simpan `.KTK` & ekspor **RFC 2426 vCard 3.0 (`.VCF`)**. | [Source & README](src/Productivity/Kontak/README.md) · [Docs](src/Productivity/Kontak/docs/architecture.md) · [Package](packages/Productivity/Kontak/README.md) · [Marketing ID](src/Productivity/Kontak/docs/marketing/id/marketing-copy.md) · [EN](src/Productivity/Kontak/docs/marketing/en/marketing-copy.md) |
| 25 | **DevKit** | `Developer` (`DEVELOPER`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `121 KiB` (4 berkas) | ✅ **18/18 OK** (`MILESTONE: DEVKIT OK` di QEMU) | Pisau Swiss Army developer **6-in-1** luring dwibahasa **ID/EN**: Base64/Hex, **FIPS 180-4 SHA-256 & IEEE CRC32**, **Dekoder JWT**, **Lab Regex .NET**, **RFC 4122 UUID v4**, serta **Unix Epoch (UTC/WIB) & Konverter Warna HEX/RGB/HSL**. | [Source & README](src/Developer/DevKit/README.md) · [Docs](src/Developer/DevKit/docs/architecture.md) · [Package](packages/Developer/DevKit/README.md) · [Marketing ID](src/Developer/DevKit/docs/marketing/id/marketing-copy.md) · [EN](src/Developer/DevKit/docs/marketing/en/marketing-copy.md) |
| 26 | **Konversi** | `Utilities` (`UTILITY`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `132 KiB` (4 berkas) | ✅ **18/18 OK** (`MILESTONE: KONVERSI OK` di QEMU) | Konverter satuan ilmiah **SI & IEC 80000** + kurs FX luring dwibahasa **ID/EN**: 6 kategori (Panjang, Massa, Suhu `°C/°F/K/°Ré`, Data `GB`/`GiB`, Kecepatan, Kurs FX), **Matriks Konversi Serentak**, riwayat & ekspor **`.CSV`**. | [Source & README](src/Utilities/Konversi/README.md) · [Docs](src/Utilities/Konversi/docs/architecture.md) · [Package](packages/Utilities/Konversi/README.md) · [Marketing ID](src/Utilities/Konversi/docs/marketing/id/marketing-copy.md) · [EN](src/Utilities/Konversi/docs/marketing/en/marketing-copy.md) |
| 27 | **UnsurKimia** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `167 KiB` (4 berkas) | ✅ **14/14 OK** (`MILESTONE: UNSURKIMIA OK` di QEMU) | Laboratorium kimia interaktif luring dwibahasa **ID/EN**: **Tabel Periodik 50 Unsur IUPAC**, **Model Atom Bohr Skia** (kulit K–Q + elektron valensi), **Kalkulator Massa Molar** rumus bersarang (`C6H12O6`, `Ca(OH)2`, `Fe2(SO4)3`) & ekspor **`.CSV`**. | [Source & README](src/Education/UnsurKimia/README.md) · [Docs](src/Education/UnsurKimia/docs/architecture.md) · [Package](packages/Education/UnsurKimia/README.md) · [Marketing ID](src/Education/UnsurKimia/docs/marketing/id/marketing-copy.md) · [EN](src/Education/UnsurKimia/docs/marketing/en/marketing-copy.md) |
| 28 | **KlipLayar** | `Utilities` (`UTILITY`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `114 KiB` (4 berkas) | ✅ **10/10 OK** (`MILESTONE: KLIPLAYAR OK` di QEMU) | Studio tangkapan layar & anotasi vektor **Skia** luring dwibahasa **ID/EN**: 6 alat (*Panah*, *Kotak*, *Elips*, *Stabilo*, **Sensor Mosaik Privasi**, **Lencana Langkah**), 5 warna, 3 kanvas, `.KLP` & ekspor **`.PNG`**. | [Source & README](src/Utilities/KlipLayar/README.md) · [Docs](src/Utilities/KlipLayar/docs/architecture.md) · [Package](packages/Utilities/KlipLayar/README.md) · [Marketing ID](src/Utilities/KlipLayar/docs/marketing/id/marketing-copy.md) · [EN](src/Utilities/KlipLayar/docs/marketing/en/marketing-copy.md) |
| 29 | **AtlasDunia** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `156 KiB` (4 berkas) | ✅ **10/10 OK** (`MILESTONE: ATLASDUNIA OK` di QEMU) | Atlas kartografi dunia & **Nusantara** luring dwibahasa **ID/EN**: peta vektor Skia 28 negara, **busur jarak geodesik Haversine (SLERP)**, arah azimuth, estimasi terbang, **Kuis Ibu Kota** & ekspor **`.CSV`**. | [Source & README](src/Education/AtlasDunia/README.md) · [Docs](src/Education/AtlasDunia/docs/architecture.md) · [Package](packages/Education/AtlasDunia/README.md) · [Marketing ID](src/Education/AtlasDunia/docs/marketing/id/marketing-copy.md) · [EN](src/Education/AtlasDunia/docs/marketing/en/marketing-copy.md) |
| 30 | **NadaLatih** | `Education` (`EDUCATION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `116 KiB` (4 berkas) | ✅ **10/10 OK** (`MILESTONE: NADALATIH OK` di QEMU) | Studio teori musik & **Piano Interaktif 2 Oktaf** (`C4–B5`) dwibahasa **ID/EN**: 6 akor, 6 tangga nada termasuk **Pelog Nusantara**, **gelombang harmonik Skia (`A4 = 440 Hz`)**, Kuis Interval & sintesis **PCM `.WAV`**. | [Source & README](src/Education/NadaLatih/README.md) · [Docs](src/Education/NadaLatih/docs/architecture.md) · [Package](packages/Education/NadaLatih/README.md) · [Marketing ID](src/Education/NadaLatih/docs/marketing/id/marketing-copy.md) · [EN](src/Education/NadaLatih/docs/marketing/en/marketing-copy.md) |
| 31 | **PapanKlasik** | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `139 KiB` (4 berkas) | ✅ **10/10 OK** (`MILESTONE: PAPANKLASIK OK` di QEMU) | Studio permainan papan strategi luring dwibahasa **ID/EN**: **Reversi 8×8** (AI Heuristik Sudut) & **Empat Beruntun 6×7** (AI Alpha-Beta 4-Ply), papan & keping 3D **Skia**, mode AI / 2 Pemain & catatan skor `.PPK`. | [Source & README](src/Games/PapanKlasik/README.md) · [Docs](src/Games/PapanKlasik/docs/architecture.md) · [Package](packages/Games/PapanKlasik/README.md) · [Marketing ID](src/Games/PapanKlasik/docs/marketing/id/marketing-copy.md) · [EN](src/Games/PapanKlasik/docs/marketing/en/marketing-copy.md) |
| 32 | **Cuaca** | `Lifestyle` (`LIFESTYLE`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `121 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: CUACA OK` di QEMU) | Dasbor prakiraan cuaca atmosferik dwibahasa **ID/EN**: 7 kota Nusantara & dunia (*Bogor — Kota Hujan*, Jakarta, Bandung, Yogyakarta, Bali, Tokyo, London), **kurva suhu 24 jam & hujan Skia**, UV/Angin, 7 hari, `°C/°F` & `.CSV`. | [Source & README](src/Lifestyle/Cuaca/README.md) · [Docs](src/Lifestyle/Cuaca/docs/architecture.md) · [Package](packages/Lifestyle/Cuaca/README.md) · [Marketing ID](src/Lifestyle/Cuaca/docs/marketing/id/marketing-copy.md) · [EN](src/Lifestyle/Cuaca/docs/marketing/en/marketing-copy.md) |
| 33 | **JurnalHarian** | `Lifestyle` (`LIFESTYLE`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `111 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: JURNALHARIAN OK` di QEMU) | Buku harian pribadi 100% privat & luring dwibahasa **ID/EN**: linimasa harian, **5 pelacak mood + Spektrum Mood**, sorotan syukur, simpan `.JRN` & ekspor antologi **Markdown `.MD`**. | [Source & README](src/Lifestyle/JurnalHarian/README.md) · [Docs](src/Lifestyle/JurnalHarian/docs/architecture.md) · [Package](packages/Lifestyle/JurnalHarian/README.md) · [Marketing ID](src/Lifestyle/JurnalHarian/docs/marketing/id/marketing-copy.md) · [EN](src/Lifestyle/JurnalHarian/docs/marketing/en/marketing-copy.md) |
| 34 | **PotongAudio** | `Multimedia` (`MULTIMEDIA`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `98 KiB` (4 berkas) | ✅ **10/10 OK** (`MILESTONE: POTONGAUDIO OK` di QEMU) | Editor pemotong waveform **Peak & RMS Skia** & DSP 32-bit float luring dwibahasa **ID/EN**: batas potong IN/OUT interaktif, **Normalisasi `-1.0 dBFS`**, Fade In/Out kosinus, Reverse, meter Peak/RMS & ekspor **PCM `.WAV`**. | [Source & README](src/Multimedia/PotongAudio/README.md) · [Docs](src/Multimedia/PotongAudio/docs/architecture.md) · [Package](packages/Multimedia/PotongAudio/README.md) · [Marketing ID](src/Multimedia/PotongAudio/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/PotongAudio/docs/marketing/en/marketing-copy.md) |
| 35 | **BentengKebun** | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `154 KiB` (4 berkas) | ✅ **10/10 OK** (`MILESTONE: BENTENGKEBUN OK` di QEMU) | Game strategi **Tower Defense Kebun Raya Nusantara** dwibahasa **ID/EN**: 3 menara botani (*Panah Bambu*, *Meriam Anggrek*, *Embun Bogor -45%*), simulasi gelombang real-time di medan `10×7` Skia & skor `.BKB`. | [Source & README](src/Games/BentengKebun/README.md) · [Docs](src/Games/BentengKebun/docs/architecture.md) · [Package](packages/Games/BentengKebun/README.md) · [Marketing ID](src/Games/BentengKebun/docs/marketing/id/marketing-copy.md) · [EN](src/Games/BentengKebun/docs/marketing/en/marketing-copy.md) |
| 36 | **BalapNusantara** | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `159 KiB` (4 berkas) | ✅ **6/6 OK** (`MILESTONE: BALAPNUSANTARA OK` di QEMU) | Balap arkade **pseudo-3D** sirkuit ikonik Indonesia (*Puncak Pass Bogor*, *Sirkuit Mandalika*, *Jembatan Suramadu*) dwibahasa **ID/EN**: proyeksi 54-lapis Skia, Turbo Nitro ganda, 6 mobil rival, model 3D **Blender 5.2** & rekor `.BLP`. | [Source & README](src/Games/BalapNusantara/README.md) · [Docs](src/Games/BalapNusantara/docs/architecture.md) · [Package](packages/Games/BalapNusantara/README.md) · [Marketing ID](src/Games/BalapNusantara/docs/marketing/id/marketing-copy.md) · [EN](src/Games/BalapNusantara/docs/marketing/en/marketing-copy.md) |
| 37 | **RimbaQuest** | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `188 KiB` (4 berkas) | ✅ **10/10 OK** (`MILESTONE: RIMBAQUEST OK` di QEMU) | RPG petualangan aksi **2D Rimba & Candi Nusantara** dwibahasa **ID/EN**: peta tile `16×10` Skia, 3 Kristal Pusaka, 5 monster + *Raja Candi*, jurus Pedang, Bola Api & Pulih, Mata Air Suci, Tetua Desa & simpan `.RMQ`. | [Source & README](src/Games/RimbaQuest/README.md) · [Docs](src/Games/RimbaQuest/docs/architecture.md) · [Package](packages/Games/RimbaQuest/README.md) · [Marketing ID](src/Games/RimbaQuest/docs/marketing/id/marketing-copy.md) · [EN](src/Games/RimbaQuest/docs/marketing/en/marketing-copy.md) |
| 38 | **BoyEmu** | `Games` (`GAME`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `144 KiB` (4 berkas) | ✅ **11/11 OK** (`MILESTONE: BOYEMU OK` di QEMU) | Emulator **Game Boy DMG-01** berbasis CPU **Sharp SM83 (LR35902)** asli & PPU `160×144` 2bpp dwibahasa **ID/EN**: 3 ROM homebrew rakitan asli (*Demo Nusantara*, *Brick Boy*, *Uji CPU SM83*), 3 palet LCD, Debugger & Disassembler live + state `.GBS`. | [Source & README](src/Games/BoyEmu/README.md) · [Docs](src/Games/BoyEmu/docs/architecture.md) · [Package](packages/Games/BoyEmu/README.md) · [Marketing ID](src/Games/BoyEmu/docs/marketing/id/marketing-copy.md) · [EN](src/Games/BoyEmu/docs/marketing/en/marketing-copy.md) |
| 39 | **PerambanServo** *(Flagship)* | `Internet` (`INTERNET`) | `1.0.1` | **Rust Native ELF** (`Servo Stylo 0.26` + `html5ever` + `Taffy` + `Vello CPU 0.5` + `Boa ES2025` + `Rustls TLS 1.3` di atas POSIX `musl` + `libbz.a`) | **Port** (Flagship Servo Engine Stack untuk Buitenzorg OS) | `14.09 MiB` (2 berkas, `x86_64` + CI `aarch64`) | ✅ **12/12 OK** (`MILESTONE: PERAMBANSERVO OK` di QEMU) | **Peramban Web Modern ("Peramban 2")** native Rust 100% murni dwibahasa **ID/EN**: CSS Grid, Flexbox, `:has()`, `--var`, inline SVG (`usvg` + `vello_cpu` SIMD), eksekusi live JavaScript ES2025 (`Boa`), HTTP/HTTPS TLS 1.3, multi-tab, 5 portal `servo://`, & **DevTools Inspector** live. | [Source & README](src/Internet/PerambanServo/README.md) · [Docs](src/Internet/PerambanServo/docs/architecture.md) · [Package](packages/Internet/PerambanServo/README.md) · [Marketing ID](src/Internet/PerambanServo/docs/marketing/id/marketing-copy.md) · [EN](src/Internet/PerambanServo/docs/marketing/en/marketing-copy.md) |
| 40 | **PosKasir** *(Profesi: Kasir)* | `Profession/Cashier` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `157 KiB` (4 berkas) | ✅ **9/9 OK** (`MILESTONE: POSKASIR OK` di QEMU) | **Point of Sale (POS) Kasir Ritel** dwibahasa **ID/EN**: 12 SKU & pemindai barcode `F1`, diskon & PPN 11%, pembayaran QRIS/Tunai/Debit, pratinjau struk termal 58mm Skia + `.TXT`, grafik shift, & database **SQLite 3 asli (`POSKASIR.DB`)**. | [Source & README](src/Profession/Cashier/PosKasir/README.md) · [Docs](src/Profession/Cashier/PosKasir/docs/architecture.md) · [Package](packages/Profession/Cashier/PosKasir/README.md) · [Marketing ID](src/Profession/Cashier/PosKasir/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Cashier/PosKasir/docs/marketing/en/marketing-copy.md) |
| 41 | **ObdReader** *(Profesi: Mekanik)* | `Profession/Mechanic` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Devices` + `Skia` + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `163 KiB` (4 berkas) | ✅ **9/9 OK** (`MILESTONE: OBDREADER OK` di QEMU) | **Penganalisis Kendaraan OBD-II ELM327** dwibahasa **ID/EN**: dekoder Mode 01/03/04 (UART + simulator ECU 4 profil), takometer/spidometer & osiloskop 3-kanal Skia, kamus DTC `P/C/B/U` + langkah perbaikan, reset MIL, & **SQLite 3 (`OBDLOG.DB`)**. | [Source & README](src/Profession/Mechanic/ObdReader/README.md) · [Docs](src/Profession/Mechanic/ObdReader/docs/architecture.md) · [Package](packages/Profession/Mechanic/ObdReader/README.md) · [Marketing ID](src/Profession/Mechanic/ObdReader/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Mechanic/ObdReader/docs/marketing/en/marketing-copy.md) |
| 42 | **PlateGate** *(Profesi: Gerbang Parkir)* | `Profession/ParkingGateAttendant` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + CV OCR + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `143 KiB` (4 berkas) | ✅ **11/11 OK** (`MILESTONE: PLATEGATE OK` di QEMU) | **Detektor & OCR Pelat Nomor Gerbang Parkir** dwibahasa **ID/EN**: lokalisasi & OCR pelat Computer Vision via webcam, alur *Vehicle-In*, *Vehicle-Out*, tarif progresif & pembayaran QRIS/Tunai/E-Money, kendali palang, laporan okupansi Skia, & **SQLite 3 (`PLATEGATE.DB`)**. | [Source & README](src/Profession/ParkingGateAttendant/PlateGate/README.md) · [Docs](src/Profession/ParkingGateAttendant/PlateGate/docs/architecture.md) · [Package](packages/Profession/ParkingGateAttendant/PlateGate/README.md) · [Marketing ID](src/Profession/ParkingGateAttendant/PlateGate/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/ParkingGateAttendant/PlateGate/docs/marketing/en/marketing-copy.md) |
| 43 | **GuidedMissileSim** *(Profesi: Ahli Rudal)* | `Profession/MissileExpert` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `135 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: GUIDEDMISSILESIM OK` di QEMU) | **Simulator Lintasan Rudal Terpandu & Balistik** dwibahasa **ID/EN**: fisika dorong roket & hambat atmosfer, pemanduan **PN/APN** + batas G-load, 3 skenario (*SAM APN*, *Sea-Skimmer*, *Balistik*), grafik Mach/G-load Skia & ekspor `.CSV`. | [Source & README](src/Profession/MissileExpert/GuidedMissileSim/README.md) · [Docs](src/Profession/MissileExpert/GuidedMissileSim/docs/architecture.md) · [Package](packages/Profession/MissileExpert/GuidedMissileSim/README.md) · [Marketing ID](src/Profession/MissileExpert/GuidedMissileSim/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/MissileExpert/GuidedMissileSim/docs/marketing/en/marketing-copy.md) |
| 44 | **DroneMissionPlanner** *(Profesi: Pilot Drone)* | `Profession/DronePilot` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `141 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: DRONEMISSIONPLANNER OK` di QEMU) | **Perencana Misi UAV & Simulator Kokpit Drone** dwibahasa **ID/EN**: klik peta tambah Waypoint, 3 preset (*Fotogrametri*, *Koridor*, *Perimeter*), geofence 520 m, kalkulator baterai RTH, ekspor **MAVLink `.PLAN` JSON**, & **HUD Artificial Horizon Skia**. | [Source & README](src/Profession/DronePilot/DroneMissionPlanner/README.md) · [Docs](src/Profession/DronePilot/DroneMissionPlanner/docs/architecture.md) · [Package](packages/Profession/DronePilot/DroneMissionPlanner/README.md) · [Marketing ID](src/Profession/DronePilot/DroneMissionPlanner/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/DronePilot/DroneMissionPlanner/docs/marketing/en/marketing-copy.md) |
| 45 | **GroundWarSim** *(Profesi: TNI AD / Army)* | `Profession/Army` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `165 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: GROUNDWARSIM OK` di QEMU) | **Simulator Operasi Tempur Darat Gabungan** dwibahasa **ID/EN**: peta kontur topografi 16×10 & kalkulasi **Line-of-Sight (LOS)**, satuan 5v5 (*Infanteri*, *Tank*, *Artileri*, *Arhanud*), logistik amunisi/BBM, simbol taktis NATO Skia & laporan **AAR `.TXT`**. | [Source & README](src/Profession/Army/GroundWarSim/README.md) · [Docs](src/Profession/Army/GroundWarSim/docs/architecture.md) · [Package](packages/Profession/Army/GroundWarSim/README.md) · [Marketing ID](src/Profession/Army/GroundWarSim/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Army/GroundWarSim/docs/marketing/en/marketing-copy.md) |
| 46 | **SonarSimulator** *(Profesi: TNI AL / Navy)* | `Profession/Navy` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `121 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: SONARSIMULATOR OK` di QEMU) | **Simulator Sonar Maritim Aktif/Pasif** dwibahasa **ID/EN**: layar **PPI 360°** fosfor zamrud, spektrogram **LOFAR Waterfall** (0–300 Hz), profil kecepatan suara **Mackenzie** & lapisan termoklin tropis, TMA (`CPA`/`TCPA`) & log `.CSV`. | [Source & README](src/Profession/Navy/SonarSimulator/README.md) · [Docs](src/Profession/Navy/SonarSimulator/docs/architecture.md) · [Package](packages/Profession/Navy/SonarSimulator/README.md) · [Marketing ID](src/Profession/Navy/SonarSimulator/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Navy/SonarSimulator/docs/marketing/en/marketing-copy.md) |
| 47 | **BridgeNavSim** *(Profesi: TNI AL / Maritim)* | `Profession/Navy` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `156 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: BRIDGENAVSIM OK` di QEMU) | **Simulator Anjungan Kapal & Radar ARPA** dwibahasa **ID/EN**: peta **ECDIS batimetri** Selat Sunda TSS, anti-tubrukan **CPA/TCPA & COLREG 13/14/15**, kemudi & telegraf mesin, kompas giro 360°, kurva pasang surut 24 jam & `.CSV`. | [Source & README](src/Profession/Navy/BridgeNavSim/README.md) · [Docs](src/Profession/Navy/BridgeNavSim/docs/architecture.md) · [Package](packages/Profession/Navy/BridgeNavSim/README.md) · [Marketing ID](src/Profession/Navy/BridgeNavSim/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Navy/BridgeNavSim/docs/marketing/en/marketing-copy.md) |
| 48 | **AtcRadarSim** *(Profesi: Penerbangan / ATC)* | `Profession/Aviation` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `122 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: ATCRADARSIM OK` di QEMU) | **Simulator Layar Radar ATC TMA WIII** dwibahasa **ID/EN**: ruang udara **36 NM**, 6 pesawat aktif, instruksi *HDG/ALT/SPD/ILS 25L*, deteksi konflik **STCA** (<3 NM & <1.000 ft), sel badai cuaca, profil **ILS 3°** & Flight Strips `.CSV`. | [Source & README](src/Profession/Aviation/AtcRadarSim/README.md) · [Docs](src/Profession/Aviation/AtcRadarSim/docs/architecture.md) · [Package](packages/Profession/Aviation/AtcRadarSim/README.md) · [Marketing ID](src/Profession/Aviation/AtcRadarSim/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Aviation/AtcRadarSim/docs/marketing/en/marketing-copy.md) |
| 49 | **FlightPlanner** *(Profesi: Penerbangan / Dispatch)* | `Profession/Aviation` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `154 KiB` (4 berkas) | ✅ **9/9 OK** (`MILESTONE: FLIGHTPLANNER OK` di QEMU) | **Perencana Rute Udara & Flight Dispatch EFB** dwibahasa **ID/EN**: peta airway Nusantara (*CGK–DPS/SIN/UPG*) Great-Circle Haversine, amplop **Weight & Balance (% MAC)**, bahan bakar **ICAO**, dekoder **METAR/TAF** & ekspor **OFP `.TXT`**. | [Source & README](src/Profession/Aviation/FlightPlanner/README.md) · [Docs](src/Profession/Aviation/FlightPlanner/docs/architecture.md) · [Package](packages/Profession/Aviation/FlightPlanner/README.md) · [Marketing ID](src/Profession/Aviation/FlightPlanner/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Aviation/FlightPlanner/docs/marketing/en/marketing-copy.md) |
| 50 | **BuitenzorgCAD** *(Profesi: Arsitek)* | `Profession/Architect` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `156 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: BUITENZORGCAD OK` di QEMU) | **Studio CAD Arsitektur 2D/2.5D** dwibahasa **ID/EN**: denah metrik 1:50 (dinding ganda, pintu berbusur 90°, jendela, kolom, snap 0,25 m), 4 layer CAD, 3 templat, **aksonometri 2.5D Skia**, BOQ otomatis & ekspor **AutoCAD `.DXF` + `.SVG`**. | [Source & README](src/Profession/Architect/BuitenzorgCAD/README.md) · [Docs](src/Profession/Architect/BuitenzorgCAD/docs/architecture.md) · [Package](packages/Profession/Architect/BuitenzorgCAD/README.md) · [Marketing ID](src/Profession/Architect/BuitenzorgCAD/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Architect/BuitenzorgCAD/docs/marketing/en/marketing-copy.md) |
| 51 | **SunPathStudio** *(Profesi: Arsitek)* | `Profession/Architect` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `111 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: SUNPATHSTUDIO OK` di QEMU) | **Analisa Lintasan Matahari & Pencahayaan Tropis** dwibahasa **ID/EN**: diagram polar stereografik 5 kota, **proyeksi bayangan bangunan 2.5D** real-time, efisiensi tritisan/overhang, kurva radiasi GHI, beban panas fasad U/T/S/B & `.CSV`. | [Source & README](src/Profession/Architect/SunPathStudio/README.md) · [Docs](src/Profession/Architect/SunPathStudio/docs/architecture.md) · [Package](packages/Profession/Architect/SunPathStudio/README.md) · [Marketing ID](src/Profession/Architect/SunPathStudio/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Architect/SunPathStudio/docs/marketing/en/marketing-copy.md) |
| 52 | **TrafficLightSim** *(Profesi: Polantas)* | `Profession/TrafficPolice` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `138 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: TRAFFICLIGHTSIM OK` di QEMU) | **Simulator Lampu Lalu Lintas & Simpang 4 Lengan** dwibahasa **ID/EN**: kendali **Adaptif Sensor AI** vs siklus tetap, **Prioritas Ambulans Darurat**, tunda Webster & **HCM LOS A–F**, diagram koridor **Green Wave** & laporan `.CSV`. | [Source & README](src/Profession/TrafficPolice/TrafficLightSim/README.md) · [Docs](src/Profession/TrafficPolice/TrafficLightSim/docs/architecture.md) · [Package](packages/Profession/TrafficPolice/TrafficLightSim/README.md) · [Marketing ID](src/Profession/TrafficPolice/TrafficLightSim/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/TrafficPolice/TrafficLightSim/docs/marketing/en/marketing-copy.md) |
| 53 | **FerryLoadBalance** *(Profesi: Petugas Feri)* | `Profession/FerryFieldOfficer` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `134 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: FERRYLOADBALANCE OK` di QEMU) | **Simulator Parkir Geladak Feri Ro-Ro & Stabilitas Kapal** dwibahasa **ID/EN**: geladak 4×10 bay (*Motor/MPV/Bus/Tronton*), kalkulasi live **Heel/List (°)**, **Trim (m)**, **CoG** & **GM**, klinometer Skia, **Auto-Balance**, Stowage `.TXT` & **SQLite 3 (`FERRYLOAD.DB`)**. | [Source & README](src/Profession/FerryFieldOfficer/FerryLoadBalance/README.md) · [Docs](src/Profession/FerryFieldOfficer/FerryLoadBalance/docs/architecture.md) · [Package](packages/Profession/FerryFieldOfficer/FerryLoadBalance/README.md) · [Marketing ID](src/Profession/FerryFieldOfficer/FerryLoadBalance/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/FerryFieldOfficer/FerryLoadBalance/docs/marketing/en/marketing-copy.md) |
| 54 | **InteractiveWhiteboard** *(Profesi: Guru)* | `Profession/Teacher` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `129 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: INTERACTIVEWHITEBOARD OK` di QEMU) | **Papan Tulis Digital Kelas Interaktif** dwibahasa **ID/EN**: 5 alat pena/stabilo/bentuk Skia, **Busur Derajat 180° & Penggaris Metrik virtual**, 4 latar kelas, 3 slide STEM, timer kelas & ekspor **`.PNG` + `.SVG`**. | [Source & README](src/Profession/Teacher/InteractiveWhiteboard/README.md) · [Docs](src/Profession/Teacher/InteractiveWhiteboard/docs/architecture.md) · [Package](packages/Profession/Teacher/InteractiveWhiteboard/README.md) · [Marketing ID](src/Profession/Teacher/InteractiveWhiteboard/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Teacher/InteractiveWhiteboard/docs/marketing/en/marketing-copy.md) |
| 55 | **GradeBook** *(Profesi: Guru)* | `Profession/Teacher` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `125 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: GRADEBOOK OK` di QEMU) | **Buku Nilai Kelas, Presensi & Analitik KKM** dwibahasa **ID/EN**: bobot *Tugas 25%/UTS 35%/UAS 40%*, ambang KKM interaktif, absensi 1-klik, histogram & donat ketuntasan Skia, rapor `.CSV` & **SQLite 3 (`GRADEBOOK.DB`)**. | [Source & README](src/Profession/Teacher/GradeBook/README.md) · [Docs](src/Profession/Teacher/GradeBook/docs/architecture.md) · [Package](packages/Profession/Teacher/GradeBook/README.md) · [Marketing ID](src/Profession/Teacher/GradeBook/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Teacher/GradeBook/docs/marketing/en/marketing-copy.md) |
| 56 | **StructSim** *(Profesi: Teknik Sipil)* | `Profession/CivilEngineer` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `121 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: STRUCTSIM OK` di QEMU) | **Simulator Struktur Bangunan 2D FEM** dwibahasa **ID/EN**: rangka jembatan **Pratt 12m**, balok WF 8m & kantilever, kombinasi **SNI 1727**, gaya aksial tarik/tekan, diagram **SFD & BMD Skia**, lendutan `L/360` & `.CSV`. | [Source & README](src/Profession/CivilEngineer/StructSim/README.md) · [Docs](src/Profession/CivilEngineer/StructSim/docs/architecture.md) · [Package](packages/Profession/CivilEngineer/StructSim/README.md) · [Marketing ID](src/Profession/CivilEngineer/StructSim/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/CivilEngineer/StructSim/docs/marketing/en/marketing-copy.md) |
| 57 | **RoadBridgeInspect** *(Profesi: Teknik Sipil)* | `Profession/CivilEngineer` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + CV + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `147 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: ROADBRIDGEINSPECT OK` di QEMU) | **Inspeksi Kerusakan Jalan & Jembatan Computer Vision** dwibahasa **ID/EN**: detektor tepi **Sobel 3×3**, blob lubang/*pothole*, retak buaya, *spalling* & karat tulangan girder beton, skor **PCI (0–100)** & **Bina Marga NK**, `.CSV` & **SQLite 3 (`INSPECT.DB`)**. | [Source & README](src/Profession/CivilEngineer/RoadBridgeInspect/README.md) · [Docs](src/Profession/CivilEngineer/RoadBridgeInspect/docs/architecture.md) · [Package](packages/Profession/CivilEngineer/RoadBridgeInspect/README.md) · [Marketing ID](src/Profession/CivilEngineer/RoadBridgeInspect/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/CivilEngineer/RoadBridgeInspect/docs/marketing/en/marketing-copy.md) |
| 58 | **RabEstimator** *(Profesi: Teknik Sipil)* | `Profession/CivilEngineer` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `140 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: RABESTIMATOR OK` di QEMU) | **Estimator RAB Konstruksi & AHSP PUPR** dwibahasa **ID/EN**: 8 item pekerjaan (Material/Upah/Alat), stepper volume, Overhead 10% & PPN 11%, **Kurva-S 12 Minggu** & split biaya Skia, `.CSV` & **SQLite 3 (`RAB_AHSP.DB`)**. | [Source & README](src/Profession/CivilEngineer/RabEstimator/README.md) · [Docs](src/Profession/CivilEngineer/RabEstimator/docs/architecture.md) · [Package](packages/Profession/CivilEngineer/RabEstimator/README.md) · [Marketing ID](src/Profession/CivilEngineer/RabEstimator/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/CivilEngineer/RabEstimator/docs/marketing/en/marketing-copy.md) |
| 59 | **PetaBidang** *(Profesi: BPN / ATR)* | `Profession/BPN` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + GeoJSON + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `171 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: PETABIDANG OK` di QEMU) | **Pemetaan Bidang Tanah Kadastral BPN TM-3°** dwibahasa **ID/EN**: luas eksak **Shoelace**, **Detektor Overlap** otomatis + koreksi batas 1-klik, **Surat Ukur** ber-azimut Skia, NIB/SHM/HGB/Wakaf/NJOP, **RFC 7946 `.GEOJSON`** & **SQLite 3 (`PETABIDANG.DB`)**. | [Source & README](src/Profession/BPN/PetaBidang/README.md) · [Docs](src/Profession/BPN/PetaBidang/docs/architecture.md) · [Package](packages/Profession/BPN/PetaBidang/README.md) · [Marketing ID](src/Profession/BPN/PetaBidang/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/BPN/PetaBidang/docs/marketing/en/marketing-copy.md) |
| 60 | **KlinikEMR** *(Profesi: Kesehatan)* | `Profession/Healthcare` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `136 KiB` (4 berkas) | ✅ **7/7 OK** (`MILESTONE: KLINIKEMR OK` di QEMU) | **Rekam Medis Klinik (EMR) & Resep Digital** dwibahasa **ID/EN**: catatan klinis **SOAP**, kamus **ICD-10 luring**, **Guard Alergi Obat otomatis**, grafik tren Tekanan Darah & Suhu Skia, `RESEP.TXT`, & **SQLite 3 (`KLINIKEMR.DB`)**. | [Source & README](src/Profession/Healthcare/KlinikEMR/README.md) · [Docs](src/Profession/Healthcare/KlinikEMR/docs/architecture.md) · [Package](packages/Profession/Healthcare/KlinikEMR/README.md) · [Marketing ID](src/Profession/Healthcare/KlinikEMR/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Healthcare/KlinikEMR/docs/marketing/en/marketing-copy.md) |
| 61 | **EcgVitalMonitor** *(Profesi: Kesehatan)* | `Profession/Healthcare` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `122 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: ECGVITALMONITOR OK` di QEMU) | **Simulator Monitor Pasien ICU & Pelatihan Aritmia** dwibahasa **ID/EN**: osiloskop 3-kanal (**EKG Lead II**, **SpO2 Pleth**, **EtCO2**), 4 ritme (*NSR*, *VTach CRITICAL*, *AFib*, *Brady*), strip **4-Lead**, *Kardioversi 100J* & `.CSV`. | [Source & README](src/Profession/Healthcare/EcgVitalMonitor/README.md) · [Docs](src/Profession/Healthcare/EcgVitalMonitor/docs/architecture.md) · [Package](packages/Profession/Healthcare/EcgVitalMonitor/README.md) · [Marketing ID](src/Profession/Healthcare/EcgVitalMonitor/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Healthcare/EcgVitalMonitor/docs/marketing/en/marketing-copy.md) |
| 62 | **ApotekDesk** *(Profesi: Apoteker)* | `Profession/Pharmacist` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia` + SQLite 3) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `140 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: APOTEKDESK OK` di QEMU) | **Manajemen Obat Apotek FEFO & Dosis Pediatrik** dwibahasa **ID/EN**: urut batch **FEFO** (`<=60d`), kalkulator dosis `mg/kgBB` + **Spuit Sirup Oral Skia**, pemeriksa interaksi obat, `.CSV`, & **SQLite 3 (`APOTEK.DB`)**. | [Source & README](src/Profession/Pharmacist/ApotekDesk/README.md) · [Docs](src/Profession/Pharmacist/ApotekDesk/docs/architecture.md) · [Package](packages/Profession/Pharmacist/ApotekDesk/README.md) · [Marketing ID](src/Profession/Pharmacist/ApotekDesk/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/Pharmacist/ApotekDesk/docs/marketing/en/marketing-copy.md) |
| 63 | **CircuitLab** *(Profesi: Teknik Elektro)* | `Profession/ElectricalEngineer` (`PROFESSION`) | `1.0.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `Skia`) | **Original** (dibangun dari nol untuk Buitenzorg OS) | `132 KiB` (4 berkas) | ✅ **8/8 OK** (`MILESTONE: CIRCUITLAB OK` di QEMU) | **Simulator Rangkaian Elektronik & Logika Digital** dwibahasa **ID/EN**: Filter RC AC, Penyearah Dioda 1N4007, Lab Logika Half-Adder/NAND, **Osiloskop 2-Kanal**, **Plot Bode logaritmik** Skia & ekspor **SPICE 3f5 `.CIR`**. | [Source & README](src/Profession/ElectricalEngineer/CircuitLab/README.md) · [Docs](src/Profession/ElectricalEngineer/CircuitLab/docs/architecture.md) · [Package](packages/Profession/ElectricalEngineer/CircuitLab/README.md) · [Marketing ID](src/Profession/ElectricalEngineer/CircuitLab/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/ElectricalEngineer/CircuitLab/docs/marketing/en/marketing-copy.md) |
| 64 | **GudangWMS** (Logistik) | `Profession/Logistics` | `1.0.0` | C# .NET 10 + Buitenzorg.UI + SQLite | Original | 40 KiB (4 berkas) | 11/11 OK di QEMU | Peta 12 rak, opname barcode, peringatan stok dan riwayat mutasi ID/EN. | [Source](src/Profession/Logistics/GudangWMS/README.md) · [Paket](packages/Profession/Logistics/GudangWMS/README.md) |
| 65 | **ContainerLoad3D** (Logistik) | `Profession/Logistics` | `1.0.0` | C# .NET 10 + Buitenzorg.UI + Skia | Original | 41 KiB (4 berkas) | 17/17 OK di QEMU | Simulasi penataan 3D, distribusi muatan dan panduan bertahap ID/EN. | [Source](src/Profession/Logistics/ContainerLoad3D/README.md) · [Paket](packages/Profession/Logistics/ContainerLoad3D/README.md) |
| 66 | **TaniSmart** (Pertanian) | `Profession/Agriculture` | `1.0.0` | C# .NET 10 + SQLite + CV | Original | 46 KiB (4 berkas) | 13/13 OK di QEMU | Jurnal petak, alokasi NPK, kalender, HPP dan indikator warna daun. Layanan awan belum diuji. | [Source](src/Profession/Agriculture/TaniSmart/README.md) · [Paket](packages/Profession/Agriculture/TaniSmart/README.md) |
| 67 | **KitchenCosting** (Kuliner) | `Profession/Culinary` | `1.0.0` | C# .NET 10 + SQLite | Original | 46 KiB (4 berkas) | 13/13 OK di QEMU | HPP, skala porsi, persediaan empat bahan dan antrean dapur SQLite. | [Source](src/Profession/Culinary/KitchenCosting/README.md) · [Paket](packages/Profession/Culinary/KitchenCosting/README.md) |
| 68 | **PerkaraDesk** (Hukum) | `Profession/Legal` | `1.0.0` | C# .NET 10 + SQLite | Original | 43 KiB (4 berkas) | 11/11 OK di QEMU | Agenda perkara, salinan bukti lokal dan templat klausul Indonesia. | [Source](src/Profession/Legal/PerkaraDesk/README.md) · [Paket](packages/Profession/Legal/PerkaraDesk/README.md) |
| 69 | **BoreholeLog** (Pertambangan) | `Profession/Mining` | `1.0.0` | C# .NET 10 + SQLite | Original | 42 KiB (4 berkas) | 12/12 OK di QEMU | Log tiga lubang bor, penampang 2D, kadar tertimbang, simulasi volume dan CSV. | [Source](src/Profession/Mining/BoreholeLog/README.md) · [Paket](packages/Profession/Mining/BoreholeLog/README.md) |
| 70 | **NetTopoLab** (Jaringan) | `Profession/NetworkAdmin` | `1.0.0` | C# .NET 10 + Buitenzorg.UI | Original | 33 KiB (4 berkas) | 13/13 OK di QEMU | CIDR IPv4/IPv6, VLSM, tiga VLAN virtual dan simulasi rute. Diagnostik jaringan langsung belum tersedia. | [Source](src/Profession/NetworkAdmin/NetTopoLab/README.md) · [Paket](packages/Profession/NetworkAdmin/NetTopoLab/README.md) |
| 71 | **TeleprompterPro** (Media) | `Profession/Media` | `1.0.0` | C# .NET 10 + Skia | Original | 34 KiB (4 berkas) | 11/11 OK di QEMU | Naskah TXT, cermin, fokus dan stopwatch segmen. QEMU mencapai 24–29 fps pada pengujian ini. | [Source](src/Profession/Media/TeleprompterPro/README.md) · [Paket](packages/Profession/Media/TeleprompterPro/README.md) |
| 72 | **Stocks** | `Widget/Work` | `1.0.0` | C# .NET 10 | Original | 26 KiB | 8/8 OK di QEMU | Pantau empat simbol dengan riwayat harga dari CSV Anda. | [Source](src/Widget/Work/Stocks/README.md) · [Paket](packages/Widget/Work/Stocks/README.md) |
| 73 | **WorldClock** | `Widget/Work` | `1.0.0` | C# .NET 10 | Original | 24 KiB | 7/7 OK di QEMU | Cari jam kerja yang beririsan di tujuh zona waktu. | [Source](src/Widget/Work/WorldClock/README.md) · [Paket](packages/Widget/Work/WorldClock/README.md) |
| 74 | **FocusTimer** | `Widget/Work` | `1.0.0` | C# .NET 10 | Original | 22 KiB | 6/6 OK di QEMU | Mulai satu sesi fokus langsung dari desktop. | [Source](src/Widget/Work/FocusTimer/README.md) · [Paket](packages/Widget/Work/FocusTimer/README.md) |
| 75 | **StickyNotes** | `Widget/Work` | `1.0.0` | C# .NET 10 | Original | 19 KiB | 6/6 OK di QEMU | Catat tugas kecil dan centang langsung di desktop. | [Source](src/Widget/Work/StickyNotes/README.md) · [Paket](packages/Widget/Work/StickyNotes/README.md) |
| 76 | **CurrencyRate** | `Widget/Work` | `1.0.0` | C# .NET 10 | Original | 23 KiB | 7/7 OK di QEMU | Konversi tujuh satuan ke rupiah dengan kurs pilihan Anda. | [Source](src/Widget/Work/CurrencyRate/README.md) · [Paket](packages/Widget/Work/CurrencyRate/README.md) |
| 77 | **SystemPulse** | `Widget/Work` | `1.0.0` | C# .NET 10 | Original | 22 KiB | 7/7 OK di QEMU | Lihat beban CPU dan ruang disk dari desktop. | [Source](src/Widget/Work/SystemPulse/README.md) · [Paket](packages/Widget/Work/SystemPulse/README.md) |
| 78 | **WordOfTheDay** | `Widget/Education` | `1.0.0` | C# .NET 10 | Original | 24 KiB | 6/6 OK di QEMU | Temukan satu kata dan contoh pemakaiannya setiap hari. | [Source](src/Widget/Education/WordOfTheDay/README.md) · [Paket](packages/Widget/Education/WordOfTheDay/README.md) |
| 79 | **ExamCountdown** | `Widget/Education` | `1.0.0` | C# .NET 10 | Original | 19 KiB | 7/7 OK di QEMU | Lihat sisa hari dan kemajuan belajar hari ini. | [Source](src/Widget/Education/ExamCountdown/README.md) · [Paket](packages/Widget/Education/ExamCountdown/README.md) |
| 80 | **FormulaCard** | `Widget/Education` | `1.0.0` | C# .NET 10 | Original | 20 KiB | 7/7 OK di QEMU | Pilih rumus dan sematkan di desktop. | [Source](src/Widget/Education/FormulaCard/README.md) · [Paket](packages/Widget/Education/FormulaCard/README.md) |
| 81 | **StudyStreak** | `Widget/Education` | `1.0.0` | C# .NET 10 | Original | 19 KiB | 8/8 OK di QEMU | Lihat kebiasaan belajar selama tujuh minggu. | [Source](src/Widget/Education/StudyStreak/README.md) · [Paket](packages/Widget/Education/StudyStreak/README.md) |
| 82 | **FlashPeek** | `Widget/Education` | `1.0.0` | C# .NET 10 | Original | 20 KiB | 7/7 OK di QEMU | Uji ingatan dengan satu kartu setiap kali. | [Source](src/Widget/Education/FlashPeek/README.md) · [Paket](packages/Widget/Education/FlashPeek/README.md) |
| 83 | **PrayerTimes** | `Widget/Home` | `1.0.0` | C# .NET 10 | Original | 37 KiB | 8/8 OK di QEMU | Lihat waktu salat berikutnya | [Source](src/Widget/Home/PrayerTimes/README.md) · [Paket](packages/Widget/Home/PrayerTimes/README.md) |
| 84 | **WeatherMini** | `Widget/Home` | `1.0.0` | C# .NET 10 | Original | 25 KiB | 8/8 OK di QEMU | Cek peluang hujan enam jam ke depan | [Source](src/Widget/Home/WeatherMini/README.md) · [Paket](packages/Widget/Home/WeatherMini/README.md) |
| 85 | **SmartHomeTile** | `Widget/Home` | `1.0.0` | C# .NET 10 | Original | 23 KiB | 8/8 OK di QEMU | Pantau pintu dan kendalikan lampu | [Source](src/Widget/Home/SmartHomeTile/README.md) · [Paket](packages/Widget/Home/SmartHomeTile/README.md) |
| 86 | **WaterHabit** | `Widget/Home` | `1.0.0` | C# .NET 10 | Original | 19 KiB | 7/7 OK di QEMU | Catat setiap gelas air | [Source](src/Widget/Home/WaterHabit/README.md) · [Paket](packages/Widget/Home/WaterHabit/README.md) |
| 87 | **ShoppingMini** | `Widget/Home` | `1.0.0` | C# .NET 10 | Original | 23 KiB | 7/7 OK di QEMU | Lihat sisa belanja dalam rupiah | [Source](src/Widget/Home/ShoppingMini/README.md) · [Paket](packages/Widget/Home/ShoppingMini/README.md) |
| 88 | **BillReminder** | `Widget/Home` | `1.0.0` | C# .NET 10 | Original | 22 KiB | 8/8 OK di QEMU | Kenali tagihan yang segera jatuh tempo | [Source](src/Widget/Home/BillReminder/README.md) · [Paket](packages/Widget/Home/BillReminder/README.md) |
| 89 | **NowPlaying** | `Widget/Entertainment` | `1.0.0` | C# .NET 10 | Original | 26 KiB | 10/10 OK di QEMU | Putar audio dari folder pilihan | [Source](src/Widget/Entertainment/NowPlaying/README.md) · [Paket](packages/Widget/Entertainment/NowPlaying/README.md) |
| 90 | **PhotoFrame** | `Widget/Entertainment` | `1.0.0` | C# .NET 10 | Original | 22 KiB | 10/10 OK di QEMU | Jadikan desktop bingkai foto | [Source](src/Widget/Entertainment/PhotoFrame/README.md) · [Paket](packages/Widget/Entertainment/PhotoFrame/README.md) |
| 91 | **DailyQuote** | `Widget/Entertainment` | `1.0.0` | C# .NET 10 | Original | 24 KiB | 8/8 OK di QEMU | Temukan satu bacaan singkat setiap hari | [Source](src/Widget/Entertainment/DailyQuote/README.md) · [Paket](packages/Widget/Entertainment/DailyQuote/README.md) |
| 92 | **SportsScore** | `Widget/Entertainment` | `1.0.0` | C# .NET 10 | Original | 23 KiB | 9/9 OK di QEMU | Pantau skor dan jadwal tim pilihan | [Source](src/Widget/Entertainment/SportsScore/README.md) · [Paket](packages/Widget/Entertainment/SportsScore/README.md) |
| 93 | **MiniPet** | `Widget/Entertainment` | `1.0.0` | C# .NET 10 | Original | 20 KiB | 9/9 OK di QEMU | Rawat tanaman kecil di desktop | [Source](src/Widget/Entertainment/MiniPet/README.md) · [Paket](packages/Widget/Entertainment/MiniPet/README.md) |
| 94 | **SpeakEnglish** | `Education` | `1.0.0` | C# .NET 10 | Original | 45 KiB | 18/18 OK di QEMU | Latih percakapan Inggris satu giliran demi satu giliran | [Source](src/Education/SpeakEnglish/README.md) · [Paket](packages/Education/SpeakEnglish/README.md) |
| 95 | **CodeMentorAI** | `Education` | `1.0.0` | C# .NET 10 | Original | 39 KiB | 17/17 OK di QEMU | Telusuri kode dan latih analisis kompleksitas | [Source](src/Education/CodeMentorAI/README.md) · [Paket](packages/Education/CodeMentorAI/README.md) |
| 96 | **PaperDigest** | `Education` | `1.0.0` | C# .NET 10 | Original | 53 KiB | 18/18 OK di QEMU | Temukan bukti dan halaman sumber dalam makalah | [Source](src/Education/PaperDigest/README.md) · [Paket](packages/Education/PaperDigest/README.md) |
| 97 | **ScanBusinessCard** | `Work` | `1.0.0` | C# .NET 10 | Original | 66 KiB | 15/15 OK di QEMU | Buat daftar kontak dari kartu nama | [Source](src/Work/ScanBusinessCard/README.md) · [Paket](packages/Work/ScanBusinessCard/README.md) |
| 98 | **ReceiptScan** | `Work` | `1.0.0` | C# .NET 10 | Original | 59 KiB | 18/18 OK di QEMU | Ubah nota menjadi catatan pengeluaran | [Source](src/Work/ReceiptScan/README.md) · [Paket](packages/Work/ReceiptScan/README.md) |
| 99 | **MeetingScribe** | `Work` | `1.0.0` | C# .NET 10 | Original | 40 KiB | 13/13 OK di QEMU | Ubah transkrip menjadi catatan rapat | [Source](src/Work/MeetingScribe/README.md) · [Paket](packages/Work/MeetingScribe/README.md) |
| 100 | **ResumeCraft** | `Work` | `1.0.0` | C# .NET 10 | Original | 32 KiB | 15/15 OK di QEMU | Bandingkan CV dengan kebutuhan posisi | [Source](src/Work/ResumeCraft/README.md) · [Paket](packages/Work/ResumeCraft/README.md) |
| 101 | **MailDrafter** | `Work` | `1.0.0` | C# .NET 10 | Original | 31 KiB | 13/13 OK di QEMU | Siapkan draf email, surat dan proposal | [Source](src/Work/MailDrafter/README.md) · [Paket](packages/Work/MailDrafter/README.md) |
| 102 | **DocTranslate** | `Work` | `1.0.0` | C# .NET 10 | Original | 34 KiB | 14/14 OK di QEMU | Terjemahkan teks sambil memeriksa sumber | [Source](src/Work/DocTranslate/README.md) · [Paket](packages/Work/DocTranslate/README.md) |
| 103 | **SecondBrain** | `Productivity` | `1.0.0` | C# .NET 10 | Original | 38 KiB | 15/15 OK di QEMU | Telusuri hubungan antarcatatan | [Source](src/Productivity/SecondBrain/README.md) · [Paket](packages/Productivity/SecondBrain/README.md) |
| 104 | **SmartPlanner** | `Productivity` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 33 KiB | ✅ **14/14 OK** (`MILESTONE: SMARTPLANNER OK` di QEMU) | Perencana blok waktu harian AI, detektor kelebihan beban jadwal & ekspor kalender RFC 5545 `.ICS`. | [Source & README](src/Productivity/SmartPlanner/README.md) · [Paket](packages/Productivity/SmartPlanner/README.md) · [Marketing ID](src/Productivity/SmartPlanner/docs/marketing/id/marketing-copy.md) · [EN](src/Productivity/SmartPlanner/docs/marketing/en/marketing-copy.md) |
| 105 | **ChefFridge** | `Home` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 134 KiB | ✅ **12/12 OK** (`MILESTONE: CHEFFRIDGE OK` di QEMU) | Pencocok bahan isi kulkas (ID/EN) ke resep Nusantara & sehat, filter diet/alergi, makro nutrisi, menu 7 hari & daftar belanja `.TXT`. | [Source & README](src/Home/ChefFridge/README.md) · [Paket](packages/Home/ChefFridge/README.md) · [Marketing ID](src/Home/ChefFridge/docs/marketing/id/marketing-copy.md) · [EN](src/Home/ChefFridge/docs/marketing/en/marketing-copy.md) |
| 106 | **HomeFixAI** | `Home` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 151 KiB | ✅ **11/11 OK** (`MILESTONE: HOMEFIXAI OK` di QEMU) | Diagnosis perbaikan rumah & peralatan (AC E1, MCB, pipa, mesin cuci OE/UE, kulkas) berbasis keselamatan, daftar alat, biaya DIY vs teknisi & `.TXT`. | [Source & README](src/Home/HomeFixAI/README.md) · [Paket](packages/Home/HomeFixAI/README.md) · [Marketing ID](src/Home/HomeFixAI/docs/marketing/id/marketing-copy.md) · [EN](src/Home/HomeFixAI/docs/marketing/en/marketing-copy.md) |
| 107 | **FitCoachAI** | `Lifestyle` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 136 KiB | ✅ **11/11 OK** (`MILESTONE: FITCOACHAI OK` di QEMU) | Pelatih kebugaran & nutrisi AI: kalkulator BMI/BMR/TDEE/makro Mifflin-St Jeor, program 4 hari adaptif (*Bodyweight/Dumbbell/Gym*) & ekspor `.MD`. | [Source & README](src/Lifestyle/FitCoachAI/README.md) · [Paket](packages/Lifestyle/FitCoachAI/README.md) · [Marketing ID](src/Lifestyle/FitCoachAI/docs/marketing/id/marketing-copy.md) · [EN](src/Lifestyle/FitCoachAI/docs/marketing/en/marketing-copy.md) |
| 108 | **TripGenius** | `Lifestyle` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 143 KiB | ✅ **10/10 OK** (`MILESTONE: TRIPGENIUS OK` di QEMU) | Perencana itinerary wisata terklaster per wilayah Nusantara, rekomendasi kuliner halal, rincian bujet 3 kelas + 10% cadangan & ekspor `.MD`. | [Source & README](src/Lifestyle/TripGenius/README.md) · [Paket](packages/Lifestyle/TripGenius/README.md) · [Marketing ID](src/Lifestyle/TripGenius/docs/marketing/id/marketing-copy.md) · [EN](src/Lifestyle/TripGenius/docs/marketing/en/marketing-copy.md) |
| 109 | **PodcastStudioAI** | `Multimedia` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + Audio PCM | Original | 145 KiB | ✅ **10/10 OK** (`MILESTONE: PODCASTSTUDIOAI OK` di QEMU) | Studio produksi naskah podcast AI, kalkulator bab & *timestamps* WPM otomatis, sintesis intro jingle 16-bit PCM `.WAV` & ekspor *show-notes* `.MD`. | [Source & README](src/Multimedia/PodcastStudioAI/README.md) · [Paket](packages/Multimedia/PodcastStudioAI/README.md) · [Marketing ID](src/Multimedia/PodcastStudioAI/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/PodcastStudioAI/docs/marketing/en/marketing-copy.md) |
| 110 | **VisionCaption** | `Multimedia` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + CV | Original | 143 KiB | ✅ **11/11 OK** (`MILESTONE: VISIONCAPTION OK` di QEMU) | Galeri foto semantik AI, pratinjau palet warna HEX, tag otomatis dwibahasa, pencarian alami bersinonim ID/EN, takarir aksesibilitas WCAG & ekspor `.CSV`. | [Source & README](src/Multimedia/VisionCaption/README.md) · [Paket](packages/Multimedia/VisionCaption/README.md) · [Marketing ID](src/Multimedia/VisionCaption/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/VisionCaption/docs/marketing/en/marketing-copy.md) |
| 111 | **SqlPilot** | `Developer` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + SQLite 3 | Original | 137 KiB | ✅ **11/11 OK** (`MILESTONE: SQLPILOT OK` di QEMU) | Studio bahasa alami ke kueri `SELECT` SQLite 3 dengan **Guard Read-Only** ketat (blokir `DROP`/`DELETE`/`UPDATE`), `EXPLAIN QUERY PLAN`, DB biner `SQLPILOT.DB` & `.CSV`. | [Source & README](src/Developer/SqlPilot/README.md) · [Paket](packages/Developer/SqlPilot/README.md) · [Marketing ID](src/Developer/SqlPilot/docs/marketing/id/marketing-copy.md) · [EN](src/Developer/SqlPilot/docs/marketing/en/marketing-copy.md) |
| 112 | **StoryForge** | `Entertainment` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 155 KiB | ✅ **10/10 OK** (`MILESTONE: STORYFORGE OK` di QEMU) | Studio fiksi interaktif & Dungeon Master AI lintas 3 dunia (*Rimba Pusaka*, *Kota Hujan 1928*, *Stasiun Garuda*), statistik HP/Energi/D20 & ekspor kronik `.MD`. | [Source & README](src/Entertainment/StoryForge/README.md) · [Paket](packages/Entertainment/StoryForge/README.md) · [Marketing ID](src/Entertainment/StoryForge/docs/marketing/id/marketing-copy.md) · [EN](src/Entertainment/StoryForge/docs/marketing/en/marketing-copy.md) |
| 113 | **TriviaArenaAI** | `Games` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 155 KiB | ✅ **10/10 OK** (`MILESTONE: TRIVIAARENAAI OK` di QEMU) | Arena kuis trivia AI 1–4 pemain lokal lintas 4 topik, skor adaptif + bonus *streak*, fakta singkat instan, topik kustom AI & ekspor rekap `.TXT`. | [Source & README](src/Games/TriviaArenaAI/README.md) · [Paket](packages/Games/TriviaArenaAI/README.md) · [Marketing ID](src/Games/TriviaArenaAI/docs/marketing/id/marketing-copy.md) · [EN](src/Games/TriviaArenaAI/docs/marketing/en/marketing-copy.md) |
| 114 | **SignBridge** *(Aksesibilitas)* | `Accessibility` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + CV + Audio | Original | 123 KiB | ✅ **11/11 OK** (`MILESTONE: SIGNBRIDGE OK` di QEMU) | Penerjemah bahasa isyarat **BISINDO & ASL** (gestur 5 jari CV), papan **Live Caption** huruf besar kontras tinggi, frasa cepat 1-ketuk & sinyal TTS `.WAV`. | [Source & README](src/Accessibility/SignBridge/README.md) · [Paket](packages/Accessibility/SignBridge/README.md) · [Marketing ID](src/Accessibility/SignBridge/docs/marketing/id/marketing-copy.md) · [EN](src/Accessibility/SignBridge/docs/marketing/en/marketing-copy.md) |
| 115 | **SightGuide** *(Aksesibilitas)* | `Accessibility` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + Vision + Audio | Original | 127 KiB | ✅ **11/11 OK** (`MILESTONE: SIGHTGUIDE OK` di QEMU) | Asisten **tuna netra & low vision**: narasi adegan arah jam, detektor nominal uang **Rupiah & USD**, kaca pembesar OCR kontras tinggi **`2×–8×`** & panduan audio `.WAV`. | [Source & README](src/Accessibility/SightGuide/README.md) · [Paket](packages/Accessibility/SightGuide/README.md) · [Marketing ID](src/Accessibility/SightGuide/docs/marketing/id/marketing-copy.md) · [EN](src/Accessibility/SightGuide/docs/marketing/en/marketing-copy.md) |
| 116 | **BrailleStudio** *(Aksesibilitas)* | `Accessibility` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + UEB `.BRF` | Original | 120 KiB | ✅ **11/11 OK** (`MILESTONE: BRAILLESTUDIO OK` di QEMU) | Konverter dua arah Latin ↔ **Braille 6-titik UEB Grade 1**, matriks titik taktil `2×3` besar di layar, **papan ketik Perkins (`F/D/S`+`J/K/L`)** & ekspor embosser **`.BRF`**. | [Source & README](src/Accessibility/BrailleStudio/README.md) · [Paket](packages/Accessibility/BrailleStudio/README.md) · [Marketing ID](src/Accessibility/BrailleStudio/docs/marketing/id/marketing-copy.md) · [EN](src/Accessibility/BrailleStudio/docs/marketing/en/marketing-copy.md) |
| 117 | **VoiceBoardAAC** *(Aksesibilitas)* | `Accessibility` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + SQLite 3 | Original | 142 KiB | ✅ **11/11 OK** (`MILESTONE: VOICEBOARDAAC OK` di QEMU) | Papan komunikasi **AAC `3×3` Fitzgerald Key** WCAG AAA (4 profil: Rumah/Medis/Sekolah/Darurat), **Switch Scanning 1-Tombol**, SQLite 3 asli (`VOICEAAC.DB`) & `.WAV`. | [Source & README](src/Accessibility/VoiceBoardAAC/README.md) · [Paket](packages/Accessibility/VoiceBoardAAC/README.md) · [Marketing ID](src/Accessibility/VoiceBoardAAC/docs/marketing/id/marketing-copy.md) · [EN](src/Accessibility/VoiceBoardAAC/docs/marketing/en/marketing-copy.md) |
| 118 | **DyslexiaReader** *(Aksesibilitas)* | `Accessibility` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + Audio | Original | 118 KiB | ✅ **11/11 OK** (`MILESTONE: DYSLEXIAREADER OK` di QEMU) | Pembaca ramah **disleksia & ADHD**: mode *Bionic Reading*, *Reading Ruler* anti-loncat baris, 4 palet kertas rendah-silau, pemecah suku kata ID/EN, tempo `.WAV` & `.MD`. | [Source & README](src/Accessibility/DyslexiaReader/README.md) · [Paket](packages/Accessibility/DyslexiaReader/README.md) · [Marketing ID](src/Accessibility/DyslexiaReader/docs/marketing/id/marketing-copy.md) · [EN](src/Accessibility/DyslexiaReader/docs/marketing/en/marketing-copy.md) |
| 119 | **EyeSwitchControl** *(Aksesibilitas)* | `Accessibility` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + CV | Original | 115 KiB | ✅ **11/11 OK** (`MILESTONE: EYESWITCHCONTROL OK` di QEMU) | Kendali **disabilitas motorik**: papan ketik **Row-Column Single-Switch 4×6**, dekoder **Kode Morse (`A–Z`, `0–9`)**, simulator pelacak kepala & kedipan CV & prediksi kata ID/EN. | [Source & README](src/Accessibility/EyeSwitchControl/README.md) · [Paket](packages/Accessibility/EyeSwitchControl/README.md) · [Marketing ID](src/Accessibility/EyeSwitchControl/docs/marketing/id/marketing-copy.md) · [EN](src/Accessibility/EyeSwitchControl/docs/marketing/en/marketing-copy.md) |
| 120 | **MlStudio** *(Profesi: Data Scientist)* | `Profession/DataScientist` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + SQLite 3 | Original | 146 KiB | ✅ **11/11 OK** (`MILESTONE: MLSTUDIO OK` di QEMU) | **Visual ML Pipeline Designer** bergaya *Azure ML Studio*: kanvas 6 node visual, pelatihan pure-C# nyata (**Linear/Logistic Regression, K-Means K=3**), kurva *loss*, SQLite 3 (`MLSTUDIO.DB`) & `.JSON`. | [Source & README](src/Profession/DataScientist/MlStudio/README.md) · [Paket](packages/Profession/DataScientist/MlStudio/README.md) · [Marketing ID](src/Profession/DataScientist/MlStudio/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/DataScientist/MlStudio/docs/marketing/en/marketing-copy.md) |
| 121 | **DataWrangler** *(Profesi: Data Scientist)* | `Profession/DataScientist` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + CSV | Original | 132 KiB | ✅ **12/12 OK** (`MILESTONE: DATAWRANGLER OK` di QEMU) | Studio **EDA & Data Cleaning**: profil statistik kolom, detektor **Outlier IQR 1.5×**, **Heatmap Korelasi Pearson $r$ `4×4`**, imputasi median/dedup/winsorize 1-klik & ekspor `.CSV` bersih. | [Source & README](src/Profession/DataScientist/DataWrangler/README.md) · [Paket](packages/Profession/DataScientist/DataWrangler/README.md) · [Marketing ID](src/Profession/DataScientist/DataWrangler/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/DataScientist/DataWrangler/docs/marketing/en/marketing-copy.md) |
| 122 | **ModelEvalLab** *(Profesi: Data Scientist)* | `Profession/DataScientist` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` | Original | 118 KiB | ✅ **10/10 OK** (`MILESTONE: MODELEVALLAB OK` di QEMU) | Laboratorium **Evaluasi Model ML**: bandingkan 3 model kandidat, slider threshold (`0.25–0.80`), **Confusion Matrix `2×2`** live, plot **Kurva ROC & AUC Trapezoidal nyata**, & audit *Fairness*. | [Source & README](src/Profession/DataScientist/ModelEvalLab/README.md) · [Paket](packages/Profession/DataScientist/ModelEvalLab/README.md) · [Marketing ID](src/Profession/DataScientist/ModelEvalLab/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/DataScientist/ModelEvalLab/docs/marketing/en/marketing-copy.md) |
| 123 | **NotebookLab** *(Profesi: Data Scientist)* | `Profession/DataScientist` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + `.IPYNB` | Original | 120 KiB | ✅ **11/11 OK** (`MILESTONE: NOTEBOOKLAB OK` di QEMU) | **Notebook Data Science Multi-Sel** dengan evaluator vektor statistik live (`mean`, `std`, `corr`, `linreg`, `zscore`), grafik batang mini, & ekspor asli **Jupyter Notebook v4 (`.IPYNB`)**. | [Source & README](src/Profession/DataScientist/NotebookLab/README.md) · [Paket](packages/Profession/DataScientist/NotebookLab/README.md) · [Marketing ID](src/Profession/DataScientist/NotebookLab/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/DataScientist/NotebookLab/docs/marketing/en/marketing-copy.md) |
| 124 | **FeatureVault** *(Profesi: Data Scientist)* | `Profession/DataScientist` | `1.0.0` | C# .NET 10 + `Buitenzorg.AI` + SQLite 3 | Original | 134 KiB | ✅ **10/10 OK** (`MILESTONE: FEATUREVAULT OK` di QEMU) | **MLOps Feature Store SQLite 3 (`FEATVAULT.DB`)** & monitor **Data Drift statistik nyata (`PSI` & `KS-Statistic`)** dengan histogram distribusi ganda 6-bin & laporan audit `.MD`. | [Source & README](src/Profession/DataScientist/FeatureVault/README.md) · [Paket](packages/Profession/DataScientist/FeatureVault/README.md) · [Marketing ID](src/Profession/DataScientist/FeatureVault/docs/marketing/id/marketing-copy.md) · [EN](src/Profession/DataScientist/FeatureVault/docs/marketing/en/marketing-copy.md) |
| 131 | **WordCraft** *(Flagship Port · Wave 14)* | `Office` (`OFFICE`) | `0.22.0` | Pure Rust Static ELF (`storytold/wordcraft` + `Vello CPU` + `Krilla`) | **Port** ([`storytold/wordcraft`](https://github.com/storytold/wordcraft), Apache-2.0/MIT) | `14.90 MiB` (`14.81 MiB` ELF) | ✅ **12/12 OK** (`MILESTONE: WORDCRAFT OK` di QEMU) | **Pengolah Kata Flagship Pure-Rust** dwibahasa **ID/EN**: baca/tulis `.DOCX` OOXML, `.ODT`, `.RTF`, `.MD`, `.HTML`, `.TXT`, ekspor `.PDF` native `krilla`, rasterizer halaman WYSIWYG **Vello CPU**, Kertas Gelap, Ribbon Format, Outline & CLI `--convert`. | [Source & README](src/Office/WordCraft/README.md) · [Docs](src/Office/WordCraft/docs/testing.md) · [Paket](packages/Office/WordCraft/README.md) · [Marketing ID](src/Office/WordCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Office/WordCraft/docs/marketing/en/marketing-copy.md) |
| 132 | **GridCraft** *(Flagship Port · Wave 14)* | `Office` (`OFFICE`) | `0.20.0` | Pure Rust Static ELF (`storytold/gridcraft` + `fontdue` + `PDF 1.7`) | **Port** ([`storytold/gridcraft`](https://github.com/storytold/gridcraft), Apache-2.0/MIT) | `6.85 MiB` (`6.78 MiB` ELF) | ✅ **12/12 OK** (`MILESTONE: GRIDCRAFT OK` di QEMU) | **Spreadsheet & Studio Analitik Pure-Rust** dwibahasa **ID/EN**: mesin kalkulasi graf ketergantungan **400+ fungsi Excel nyata** (`SUM`, `IF`, `PMT`, `FV`, `STDEV`, `PERCENTILE`, `LET`, `INDEX`), baca/tulis `.XLSX`/`.CSV`/`.TSV`, impor `.XLS`/`.XLSB`/`.ODS`, ekspor vektor `.PDF` 1.7, grafik analitik live & What-If +10%. | [Source & README](src/Office/GridCraft/README.md) · [Docs](src/Office/GridCraft/docs/testing.md) · [Paket](packages/Office/GridCraft/README.md) · [Marketing ID](src/Office/GridCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Office/GridCraft/docs/marketing/en/marketing-copy.md) |
| 133 | **DeckCraft** *(Flagship Port · Wave 14)* | `Office` (`OFFICE`) | `0.20.1` | Pure Rust Static ELF (`storytold/deckcraft` + `craft-bz-ui`) | **Port** ([`storytold/deckcraft`](https://github.com/storytold/deckcraft), Apache-2.0/MIT) | `8.91 MiB` | ✅ **12/12 OK** (`MILESTONE: DECKCRAFT OK` di QEMU) | **Studio Presentasi** dwibahasa: slide, tema, tabel dan bagan; baca/tulis `.PPTX`, ekspor `.PDF` dan PNG. | [Source & README](src/Office/DeckCraft/README.md) · [Paket](packages/Office/DeckCraft/README.md) · [Marketing ID](src/Office/DeckCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Office/DeckCraft/docs/marketing/en/marketing-copy.md) |
| 134 | **PdfCraft** *(Flagship Port · Wave 14)* | `Office` (`OFFICE`) | `0.24.1` | Pure Rust Static ELF (`storytold/pdfcraft` + `craft-bz-ui`) | **Port** ([`storytold/pdfcraft`](https://github.com/storytold/pdfcraft), Apache-2.0/MIT) | `8.45 MiB` | ✅ **12/12 OK** (`MILESTONE: PDFCRAFT OK` di QEMU) | **Meja Kerja PDF** dwibahasa: tampilkan, stempel, anotasi, putar, gabung, pisah, dan ambil teks. | [Source & README](src/Office/PdfCraft/README.md) · [Paket](packages/Office/PdfCraft/README.md) · [Marketing ID](src/Office/PdfCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Office/PdfCraft/docs/marketing/en/marketing-copy.md) |
| 135 | **DesignCraft** *(Flagship Port · Wave 14)* | `Graphics` (`GRAPHICS`) | `0.23.1` | Pure Rust Static ELF (`storytold/designcraft` + `craft-bz-ui`) | **Port** ([`storytold/designcraft`](https://github.com/storytold/designcraft), Apache-2.0/MIT) | `15.48 MiB` | ✅ **12/12 OK** (`MILESTONE: DESIGNCRAFT OK` di QEMU) | **Tata Letak Majalah & Cetak** dwibahasa: halaman berkolom, bingkai teks, `.PDF` dengan bleed dan tanda potong. | [Source & README](src/Graphics/DesignCraft/README.md) · [Paket](packages/Graphics/DesignCraft/README.md) · [Marketing ID](src/Graphics/DesignCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/DesignCraft/docs/marketing/en/marketing-copy.md) |
| 136 | **PhotoCraft** *(Flagship Port · Wave 14)* | `Graphics` (`GRAPHICS`) | `0.26.1` | Pure Rust Static ELF (`storytold/photocraft` + `craft-bz-ui`) | **Port** ([`storytold/photocraft`](https://github.com/storytold/photocraft), Apache-2.0/MIT) | `10.96 MiB` | ✅ **12/12 OK** (`MILESTONE: PHOTOCRAFT OK` di QEMU) | **Editor Foto Berlapis** dwibahasa: layer, histogram RGB, filter, dan ekspor `.PSD`. | [Source & README](src/Graphics/PhotoCraft/README.md) · [Paket](packages/Graphics/PhotoCraft/README.md) · [Marketing ID](src/Graphics/PhotoCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/PhotoCraft/docs/marketing/en/marketing-copy.md) |
| 137 | **FigCraft** *(Flagship Port · Wave 14)* | `Graphics` (`GRAPHICS`) | `0.21.0` | Pure Rust Static ELF (`storytold/figcraft` + `craft-bz-ui`) | **Port** ([`storytold/figcraft`](https://github.com/storytold/figcraft), Apache-2.0/MIT) | `9.92 MiB` | ✅ **13/13 OK** (`MILESTONE: FIGCRAFT OK` di QEMU) | **Desain UI/UX** dwibahasa: auto layout, komponen, grup boolean, ekspor SVG/PDF/PNG. | [Source & README](src/Graphics/FigCraft/README.md) · [Paket](packages/Graphics/FigCraft/README.md) · [Marketing ID](src/Graphics/FigCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/FigCraft/docs/marketing/en/marketing-copy.md) |
| 138 | **VectorCraft** *(Flagship Port · Wave 14)* | `Graphics` (`GRAPHICS`) | `0.25.3` | Pure Rust Static ELF (`storytold/vectorcraft` + `craft-bz-ui`) | **Port** ([`storytold/vectorcraft`](https://github.com/storytold/vectorcraft), Apache-2.0/MIT) | `36.01 MiB` | ✅ **13/13 OK** (`MILESTONE: VECTORCRAFT OK` di QEMU) | **Ilustrasi Vektor** dwibahasa: pena Bézier, Pathfinder, gradasi, teks pada garis, SVG/PDF. | [Source & README](src/Graphics/VectorCraft/README.md) · [Paket](packages/Graphics/VectorCraft/README.md) · [Marketing ID](src/Graphics/VectorCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/VectorCraft/docs/marketing/en/marketing-copy.md) |
| 139 | **FilmCraft** *(Flagship Port · Wave 14)* | `Multimedia` (`MULTIMEDIA`) | `0.21.1` | Pure Rust Static ELF (`storytold/filmcraft` + `craft-bz-ui`) | **Port** ([`storytold/filmcraft`](https://github.com/storytold/filmcraft), Apache-2.0/MIT) | `8.41 MiB` | ✅ **15/15 OK** (`MILESTONE: FILMCRAFT OK` di QEMU) | **Editor Video** dwibahasa: linimasa multi-trek, transisi, koreksi warna, scope, ekspor MOV/GIF. | [Source & README](src/Multimedia/FilmCraft/README.md) · [Paket](packages/Multimedia/FilmCraft/README.md) · [Marketing ID](src/Multimedia/FilmCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/FilmCraft/docs/marketing/en/marketing-copy.md) |
| 140 | **SoundCraft** *(Flagship Port · Wave 14)* | `Multimedia` (`MULTIMEDIA`) | `0.21.0` | Pure Rust Static ELF (`storytold/soundcraft` + `craft-bz-ui`) | **Port** ([`storytold/soundcraft`](https://github.com/storytold/soundcraft), Apache-2.0/MIT) | `5.26 MiB` | ✅ **14/14 OK** (`MILESTONE: SOUNDCRAFT OK` di QEMU) | **Studio Musik Multitrack** dwibahasa: mixer, piano roll, synth, efek, pemutaran langsung, WAV/MIDI. | [Source & README](src/Multimedia/SoundCraft/README.md) · [Paket](packages/Multimedia/SoundCraft/README.md) · [Marketing ID](src/Multimedia/SoundCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/SoundCraft/docs/marketing/en/marketing-copy.md) |
| 141 | **LightCraft** *(Flagship Port · Wave 15)* | `Graphics` (`GRAPHICS`) | `0.24.0` | Pure Rust Static ELF (`storytold/lightcraft` + `craft-bz-ui`) | **Port** ([`storytold/lightcraft`](https://github.com/storytold/lightcraft), Apache-2.0/MIT) | `12.25 MiB` | ✅ **17/17 OK** (`MILESTONE: LIGHTCRAFT OK` di QEMU) | **Studio Cuci Foto Non-Destruktif**: membuka RAW kamera dan JPG/PNG, pajanan, kurva nada, HSL, gradasi warna, masker, dan 41 preset; ekspor JPG/PNG/TIFF. | [Source & README](src/Graphics/LightCraft/README.md) · [Paket](packages/Graphics/LightCraft/README.md) · [Marketing ID](src/Graphics/LightCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/LightCraft/docs/marketing/en/marketing-copy.md) |
| 142 | **EffectCraft** *(Flagship Port · Wave 15)* | `Multimedia` (`MULTIMEDIA`) | `0.27.1` | Pure Rust Static ELF (`storytold/effectcraft` + `craft-bz-ui`) | **Port** ([`storytold/effectcraft`](https://github.com/storytold/effectcraft), Apache-2.0/MIT) | `35.43 MiB` | ✅ **23/23 OK** (`MILESTONE: EFFECTCRAFT OK` di QEMU) | **Studio Motion Graphics & Komposisi**: layer, kunci, 308 efek, animasi huruf, masker dan matte, layer 3D dengan kamera, suara; pratinjau dan ekspor MP4/WebM/MOV/GIF di latar. | [Source & README](src/Multimedia/EffectCraft/README.md) · [Paket](packages/Multimedia/EffectCraft/README.md) · [Marketing ID](src/Multimedia/EffectCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/EffectCraft/docs/marketing/en/marketing-copy.md) |
| 143 | **AniCraft** *(Flagship Port · Wave 15)* | `Multimedia` (`MULTIMEDIA`) | `0.4.0` | Pure Rust Static ELF (`storytold/anicraft` + `craft-bz-ui`) | **Port** ([`storytold/anicraft`](https://github.com/storytold/anicraft), Apache-2.0/MIT) | `15.28 MiB` | ✅ **18/18 OK** (`MILESTONE: ANICRAFT OK` di QEMU) | **Studio Animasi 2D Berlinimasa**: alat vektor, kunci, gerak klasik/bentuk/gerak dengan 28 laju, simbol, bayangan frame, suara; ekspor GIF/WebP/Lottie/HTML/SVG. | [Source & README](src/Multimedia/AniCraft/README.md) · [Paket](packages/Multimedia/AniCraft/README.md) · [Marketing ID](src/Multimedia/AniCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Multimedia/AniCraft/docs/marketing/en/marketing-copy.md) |
| 144 | **CadCraft** *(Flagship Port · Wave 15)* | `Graphics` (`GRAPHICS`) | `0.22.1` | Pure Rust Static ELF (`storytold/cadcraft` + `craft-bz-ui`) | **Port** ([`storytold/cadcraft`](https://github.com/storytold/cadcraft), Apache-2.0/MIT) | `24.31 MiB` | ✅ **20/20 OK** (`MILESTONE: CADCRAFT OK` di QEMU) | **Studio Gambar Teknik CAD 2D**: baris perintah, snap objek, layer, ukuran, arsir, lembar cetak; membuka dan menyimpan DXF/DWG, ekspor PDF/SVG. | [Source & README](src/Graphics/CadCraft/README.md) · [Paket](packages/Graphics/CadCraft/README.md) · [Marketing ID](src/Graphics/CadCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/CadCraft/docs/marketing/en/marketing-copy.md) |
| 145 | **TextureCraft** *(Flagship Port · Wave 15)* | `Graphics` (`GRAPHICS`) | `0.7.4` | Pure Rust Static ELF (`storytold/texturecraft` + `craft-bz-ui`) | **Port** ([`storytold/texturecraft`](https://github.com/storytold/texturecraft), Apache-2.0/MIT) | `17.49 MiB` | ✅ **21/21 OK** (`MILESTONE: TEXTURECRAFT OK` di QEMU) | **Studio Lukis Tekstur 3D**: melukis warna, kekasaran, logam, dan relief langsung di model, 93 material, masker pintar dari ukuran model, tampilan UV; ekspor peta PNG dan GLB. | [Source & README](src/Graphics/TextureCraft/README.md) · [Paket](packages/Graphics/TextureCraft/README.md) · [Marketing ID](src/Graphics/TextureCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/TextureCraft/docs/marketing/en/marketing-copy.md) |
| 146 | **MaterialCraft** *(Flagship Port · Wave 15)* | `Graphics` (`GRAPHICS`) | `0.5.1` | Pure Rust Static ELF (`storytold/materialcraft` + `craft-bz-ui`) | **Port** ([`storytold/materialcraft`](https://github.com/storytold/materialcraft), Apache-2.0/MIT) | `24.76 MiB` | ✅ **17/17 OK** (`MILESTONE: MATERIALCRAFT OK` di QEMU) | **Perancang Material Prosedural**: graf dengan lebih dari 500 jenis simpul, 30 material siap pakai, pratinjau 3D langsung; ekspor peta PNG. | [Source & README](src/Graphics/MaterialCraft/README.md) · [Paket](packages/Graphics/MaterialCraft/README.md) · [Marketing ID](src/Graphics/MaterialCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/MaterialCraft/docs/marketing/en/marketing-copy.md) |
| 147 | **StencilCraft** *(Flagship Port · Wave 15)* | `Graphics` (`GRAPHICS`) | `0.1.1` | Pure Rust Static ELF (`storytold/stencilcraft` + `craft-bz-ui`) | **Port** ([`storytold/stencilcraft`](https://github.com/storytold/stencilcraft), Apache-2.0/MIT) | `32.48 MiB` | ✅ **24/24 OK** (`MILESTONE: STENCILCRAFT OK` di QEMU) | **Studio Stensil & Pola Potong**: papan berskala milimeter, sepuluh jenis proses, 24 pembangkit pola, koreksi lebar potong, pembagian lembar; ekspor SVG/DXF/PDF/PNG dan G-code laser. | [Source & README](src/Graphics/StencilCraft/README.md) · [Paket](packages/Graphics/StencilCraft/README.md) · [Marketing ID](src/Graphics/StencilCraft/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/StencilCraft/docs/marketing/en/marketing-copy.md) |
| 148 | **Fcb** *(Port · Wave 16)* | `Internet` (`INTERNET`) | `0.6.0` | Blood 0.0.26 Static ELF (musl + `libbz.a`) | **Port** ([`firecrawl/firecrawl-blood`](https://github.com/firecrawl/firecrawl-blood), AGPL-3.0) | `21.14 MiB` | ✅ **13/13 OK** (`MILESTONE: FCB OK` di QEMU) | **Web dan Dokumen menjadi Markdown**: satu halaman, seluruh situs yang bisa dilanjutkan, PDF/DOCX/PPTX/XLSX/EPUB, API Firecrawl v2, dan server MCP. | [Source & README](src/Internet/Fcb/README.md) · [Paket](packages/Internet/Fcb/README.md) · [Marketing ID](src/Internet/Fcb/docs/marketing/id/marketing-copy.md) · [EN](src/Internet/Fcb/docs/marketing/en/marketing-copy.md) |
| 149 | **Ocb** *(Port · Wave 16)* | `Developer` (`DEVELOPER`) | `0.1.0` | Blood 0.0.25 Static ELF (musl + `libbz.a`) | **Port** ([`DanielOu1208/ocb`](https://github.com/DanielOu1208/ocb), MIT) | `24.12 MiB` | ✅ **15/15 OK** (`MILESTONE: OCB OK` di QEMU) | **Agen Koding untuk Konsol**: aplikasi terminal OpenCode dalam bahasa Blood; model bebas, sesi bertab, subagen, MCP, dan membangun program dengan `csc`. | [Source & README](src/Developer/Ocb/README.md) · [Paket](packages/Developer/Ocb/README.md) · [Marketing ID](src/Developer/Ocb/docs/marketing/id/marketing-copy.md) · [EN](src/Developer/Ocb/docs/marketing/en/marketing-copy.md) |
| 150 | **Napkin Canvas** *(Port · Wave 16)* | `Graphics` (`GRAPHICS`) | `0.6.1` | Blood 0.0.23 Static ELF (musl + `libbz.a`) | **Port** ([`rassul-red/napkin-canvas`](https://github.com/rassul-red/napkin-canvas), MIT) | `36.44 MiB` | ✅ **7/7 OK** (`MILESTONE: NAPKIN OK` di QEMU) | **Papan Desain HTML**: semua desain satu folder di satu papan, catatan dan coretan, ubah langsung di kartu, ekspor PNG/PDF, dan agen koding lewat MCP. | [Source & README](src/Graphics/NapkinCanvas/README.md) · [Paket](packages/Graphics/NapkinCanvas/README.md) · [Marketing ID](src/Graphics/NapkinCanvas/docs/marketing/id/marketing-copy.md) · [EN](src/Graphics/NapkinCanvas/docs/marketing/en/marketing-copy.md) |
| 151 | **DotCode** *(Port · Wave 16)* | `Developer` (`DEVELOPER`) | `0.9.1` | C# .NET 10 Managed JIT (`RustCLR`) | **Port** ([`DotNetVibeCoderz/Vibe_Dev`](https://github.com/DotNetVibeCoderz/Vibe_Dev/tree/main/DotCode), MIT) | `2.86 MiB` | ✅ **13/13 OK** (`MILESTONE: DOTCODE OK` di QEMU) | **Agen Koding .NET Buatan Indonesia**: menulis, membangun, dan menguji program konsol, desktop, dan Blazor di perangkat ini; bertanya dulu sebelum tindakan berisiko. | [Source & README](src/Developer/DotCode/README.md) · [Paket](packages/Developer/DotCode/README.md) · [Marketing ID](src/Developer/DotCode/docs/marketing/id/marketing-copy.md) · [EN](src/Developer/DotCode/docs/marketing/en/marketing-copy.md) |
| 152 | **Marbots** *(Port · Wave 16)* | `Productivity` (`PRODUCTIVITY`) | `0.3.1` | C# .NET 10 Managed JIT (`RustCLR`) + Blazor Server | **Port** ([`DotNetVibeCoderz/Vibe_Dev`](https://github.com/DotNetVibeCoderz/Vibe_Dev/tree/main/Marbots), MIT) | `46.99 MiB` | ✅ **22/22 OK** (`MILESTONE: MARBOTS OK` di QEMU) | **Tim Bot AI di Peramban**: Boss Man menyusun rencana, membagi tugas, meninjau, dan melapor; 58 templat peran, persetujuan, memori, server MCP bawaan, dan jadwal. | [Source & README](src/Productivity/Marbots/README.md) · [Paket](packages/Productivity/Marbots/README.md) · [Marketing ID](src/Productivity/Marbots/docs/marketing/id/marketing-copy.md) · [EN](src/Productivity/Marbots/docs/marketing/en/marketing-copy.md) |

---

## Sorotan Aplikasi

### 1. Adwam (`v1.44.0`) — Kategori: `Lifestyle`

- **Source Code**: [`src/Lifestyle/Adwam`](src/Lifestyle/Adwam/README.md)
- **Installer Package**: [`packages/Lifestyle/Adwam/adwam.bzpkg`](packages/Lifestyle/Adwam/adwam.bzpkg) (`7.05 MiB`, universal `x86_64` / `aarch64` / `riscv64`)
- **Asal & Pembuat Asli**: Port resmi dari aplikasi Android **Adwam** (`adwam-1.44.0.apk` / `id.haho.adwam`) karya **[Hosni Rachmani (`@hystericmoon`)](https://github.com/hystericmoon)** — repository original: **[https://github.com/hystericmoon/muslimdaily](https://github.com/hystericmoon/muslimdaily)** — dengan analisis static reverse engineering **REA** ([Laporan REA](src/Lifestyle/Adwam/docs/reverse-engineering.md)), ditulis ulang penuh dalam **C# .NET 10 Managed JIT** menggunakan `Buitenzorg.UI`, `System.Drawing` (`rustybuzz` RTL shaping), dan `Buitenzorg.Media` (dekoder Opus native).
- **Verifikasi Emulator**: Terpasang melalui `bz repo` / `bz install adwam` pada Buitenzorg OS QEMU x86-64 dan lulus seluruh **34/34 self-test** (`MILESTONE: ADWAM OK`, 322.145 pemanggilan terkompilasi JIT).

#### Tangkapan Layar Adwam di Buitenzorg OS

| Hari Ini (Dashboard, Masjid Art & Ceklis Rawatib) | Kompas Kiblat Presisi (Tetesan · Cincin · Bintang) |
|---|---|
| ![Adwam Hari Ini](src/Lifestyle/Adwam/docs/screenshot/01-today-dark.png) | ![Adwam Kiblat](src/Lifestyle/Adwam/docs/screenshot/02-salat-qibla.png) |
| **Masjid Terdekat (75.561 Masjid OpenStreetMap Offline)** | **Pustaka 406 Doa Hisnul Muslim (Arabic RTL `rustybuzz`)** |
| ![Adwam Masjid Terdekat](src/Lifestyle/Adwam/docs/screenshot/03-salat-mosques.png) | ![Adwam Doa Hisnul Muslim](src/Lifestyle/Adwam/docs/screenshot/04-duas-hisnul.png) |
| **Penghitung Tasbih Digital** | **Sesi Hafalan Leitner 4 Tahap (Dengar · Bangun · Ingat · Cek)** |
| ![Adwam Tasbih Digital](src/Lifestyle/Adwam/docs/screenshot/05-duas-tasbih.png) | ![Adwam Hafalan Leitner](src/Lifestyle/Adwam/docs/screenshot/06-memorize-session.png) |

| Pengaturan & Tema Terang (*Emas Pasir*) | Materi Marketing & Apresiasi Kreator Asli (`@hystericmoon`) |
|---|---|
| ![Adwam Pengaturan Terang](src/Lifestyle/Adwam/docs/screenshot/07-settings-light.png) | ![Adwam Apresiasi Kreator Asli](src/Lifestyle/Adwam/docs/marketing/id/04-creator-attribution-square.png) |

---

### 2. LembarKerja (`v1.0.0`) — Kategori: `Office`

- **Source Code**: [`src/Office/LembarKerja`](src/Office/LembarKerja/README.md)
- **Installer Package**: [`packages/Office/LembarKerja/lembarkerja.bzpkg`](packages/Office/LembarKerja/lembarkerja.bzpkg) (`162 KiB`, universal `x86_64` / `aarch64` / `riscv64`)
- **Asal**: **Original** — Dibangun dari nol dalam **C# .NET 10 Managed JIT**, dwibahasa **ID/EN**, tema Gelap & Terang.
- **Verifikasi Emulator**: Terpasang melalui `bz install lembarkerja` di QEMU x86-64 dan lulus **30/30 self-test** (`MILESTONE: LEMBARKERJA OK`, 246.534 pemanggilan terkompilasi JIT).

| Anggaran Bulanan + Grafik Batang (Gelap · ID) | Penjualan UMKM + Grafik Donat Omzet (Gelap · ID) |
|---|---|
| ![LembarKerja Budget Bar Dark](src/Office/LembarKerja/docs/screenshot/01-budget-bar-dark.png) | ![LembarKerja Sales Donut Dark](src/Office/LembarKerja/docs/screenshot/02-sales-donut-dark.png) |
| **Student Grades + Line Chart (Dark · English)** | **Mode Terang (*Paper Ivory* · ID)** |
| ![LembarKerja Grades Line EN](src/Office/LembarKerja/docs/screenshot/03-grades-line-en.png) | ![LembarKerja Budget Light](src/Office/LembarKerja/docs/screenshot/04-budget-light.png) |

---

### 3. IngatKartu (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/IngatKartu`](src/Education/IngatKartu/README.md)
- **Installer Package**: [`packages/Education/IngatKartu/ingatkartu.bzpkg`](packages/Education/IngatKartu/ingatkartu.bzpkg) (`175 KiB`, universal `x86_64` / `aarch64` / `riscv64`)
- **Asal**: **Original** — Dibangun dari nol dalam **C# .NET 10 Managed JIT**, dwibahasa **ID/EN**, tema Gelap & Terang.
- **Verifikasi Emulator**: Terpasang melalui `bz install ingatkartu` di QEMU x86-64 dan lulus **20/20 self-test** (`MILESTONE: INGATKARTU OK`, 6.224 pemanggilan terkompilasi JIT).

| Dasbor 4 Dek & Streak (Gelap · ID) | Sesi Belajar SM-2 — Jawaban Terbuka (Gelap · ID) |
|---|---|
| ![IngatKartu Decks Dark](src/Education/IngatKartu/docs/screenshot/01-decks-dark.png) | ![IngatKartu Study Revealed](src/Education/IngatKartu/docs/screenshot/02-study-revealed-dark.png) |
| **Learning Analytics & 10-Week Heatmap (Dark · English)** | **Mode Terang (*Warm Parchment* · ID)** |
| ![IngatKartu Stats EN](src/Education/IngatKartu/docs/screenshot/03-stats-heatmap-en.png) | ![IngatKartu Decks Light](src/Education/IngatKartu/docs/screenshot/04-decks-light.png) |

---

### 4. Catur — Catur Nusantara (`v1.0.0`) — Kategori: `Games`

- **Source Code**: [`src/Games/Catur`](src/Games/Catur/README.md)
- **Installer Package**: [`packages/Games/Catur/catur.bzpkg`](packages/Games/Catur/catur.bzpkg) (`191 KiB`, universal `x86_64` / `aarch64` / `riscv64`)
- **Asal**: **Original** — Dibangun dari nol dalam **C# .NET 10 Managed JIT**, dwibahasa **ID/EN**, 3 tema papan turnamen (*Jati*, *Zamrud*, *Sabak*).
- **Verifikasi Emulator**: Terpasang melalui `bz install catur` di QEMU x86-64 dan lulus **20/20 self-test** (`MILESTONE: CATUR OK`, 7.006 pemanggilan terkompilasi JIT).

| Pembukaan Italia — Papan Jati (Gelap · ID) | Teka-Teki Skakmat — Papan Zamrud (Gelap · ID) |
|---|---|
| ![Catur Opening Wood Dark](src/Games/Catur/docs/screenshot/01-opening-wood-dark.png) | ![Catur Puzzle Emerald Dark](src/Games/Catur/docs/screenshot/02-puzzle-emerald-dark.png) |
| **Italian Game — Slate Board (Dark · English)** | **Mode Terang — Papan Jati (ID)** |
| ![Catur Opening Slate EN](src/Games/Catur/docs/screenshot/03-opening-slate-en.png) | ![Catur Opening Light](src/Games/Catur/docs/screenshot/04-opening-light.png) |

---

### 5. Naskah (`v1.0.0`) — Kategori: `Office`

- **Source Code**: [`src/Office/Naskah`](src/Office/Naskah/README.md) · **Installer**: [`naskah.bzpkg`](packages/Office/Naskah/naskah.bzpkg) (`138 KiB`, universal) · **QEMU**: ✅ **19/19 OK** (`MILESTONE: NASKAH OK`).

| Laporan Progres — Split A4 (Gelap · ID) | Professional Resume — Split A4 (Dark · English) |
|---|---|
| ![Naskah Report Dark](src/Office/Naskah/docs/screenshot/01-report-split-dark.png) | ![Naskah CV EN](src/Office/Naskah/docs/screenshot/03-cv-split-en.png) |

---

### 6. Kalender (`v1.0.0`) — Kategori: `Productivity`

- **Source Code**: [`src/Productivity/Kalender`](src/Productivity/Kalender/README.md) · **Installer**: [`kalender.bzpkg`](packages/Productivity/Kalender/kalender.bzpkg) (`126 KiB`, universal) · **QEMU**: ✅ **20/20 OK** (`MILESTONE: KALENDER OK`).

| Kalender Bulan + Tanggal Hijriah (Gelap · ID) | Tampilan Agenda & Libur Nasional 2026–2027 (Gelap · ID) |
|---|---|
| ![Kalender Month Dark](src/Productivity/Kalender/docs/screenshot/01-month-dark.png) | ![Kalender Agenda Dark](src/Productivity/Kalender/docs/screenshot/02-agenda-dark.png) |

---

### 7. Tuntas (`v1.0.0`) — Kategori: `Productivity`

- **Source Code**: [`src/Productivity/Tuntas`](src/Productivity/Tuntas/README.md) · **Installer**: [`tuntas.bzpkg`](packages/Productivity/Tuntas/tuntas.bzpkg) (`140 KiB`, universal) · **QEMU**: ✅ **21/21 OK** (`MILESTONE: TUNTAS OK`).

| Papan Kanban 3 Kolom (Gelap · ID) | Studio Fokus Pomodoro — Cincin Skia (Gelap · ID) |
|---|---|
| ![Tuntas Kanban Dark](src/Productivity/Tuntas/docs/screenshot/01-kanban-dark.png) | ![Tuntas Focus Dark](src/Productivity/Tuntas/docs/screenshot/02-focus-dark.png) |

---

### 8. Sudoku (`v1.0.0`) — Kategori: `Games`

- **Source Code**: [`src/Games/Sudoku`](src/Games/Sudoku/README.md) · **Installer**: [`sudoku.bzpkg`](packages/Games/Sudoku/sudoku.bzpkg) (`140 KiB`, universal) · **QEMU**: ✅ **19/19 OK** (`MILESTONE: SUDOKU OK`).

| Mode Sedang + Catatan Pensil 3×3 (Gelap · ID) | Mode Sedang — Tema Terang (*Paper Ivory* · ID) |
|---|---|
| ![Sudoku Medium Dark](src/Games/Sudoku/docs/screenshot/01-medium-notes-dark.png) | ![Sudoku Medium Light](src/Games/Sudoku/docs/screenshot/04-medium-light.png) |

---

### 9. KunciBrankas (`v1.0.0`) — Kategori: `Security`

- **Source Code**: [`src/Security/KunciBrankas`](src/Security/KunciBrankas/README.md) · **Installer**: [`kuncibrankas.bzpkg`](packages/Security/KunciBrankas/kuncibrankas.bzpkg) (`151 KiB`, universal) · **QEMU**: ✅ **21/21 OK** (`MILESTONE: KUNCIBRANKAS OK`).

| Brankas Sandi + Detail 2FA Langsung (Gelap · ID) | Autentikator 2FA TOTP RFC 6238 (Gelap · ID) |
|---|---|
| ![KunciBrankas Vault Dark](src/Security/KunciBrankas/docs/screenshot/01-vault-dark.png) | ![KunciBrankas TOTP Dark](src/Security/KunciBrankas/docs/screenshot/02-totp-dark.png) |

---

### 10. KamusNusantara (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/KamusNusantara`](src/Education/KamusNusantara/README.md) · **Installer**: [`kamusnusantara.bzpkg`](packages/Education/KamusNusantara/kamusnusantara.bzpkg) (`146 KiB`, universal) · **QEMU**: ✅ **20/20 OK** (`MILESTONE: KAMUSNUSANTARA OK`).

| Pencarian Kamus KBBI & EN↔ID (Gelap · ID) | Kamus Mode Terang (ID) |
|---|---|
| ![Kamus Search Dark](src/Education/KamusNusantara/docs/screenshot/01-search-dark.png) | ![Kamus Search Light](src/Education/KamusNusantara/docs/screenshot/04-search-light.png) |

---

### 11. KetikCepat (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/KetikCepat`](src/Education/KetikCepat/README.md) · **Installer**: [`ketikcepat.bzpkg`](packages/Education/KetikCepat/ketikcepat.bzpkg) (`122 KiB`, universal) · **QEMU**: ✅ **13/13 OK** (`MILESTONE: KETIKCEPAT OK`).

| Latihan Prosa Indonesia + Peta 10 Jari (Gelap · ID) | Latihan Kode C# & Rust (Gelap · ID) |
|---|---|
| ![KetikCepat Prose Dark](src/Education/KetikCepat/docs/screenshot/01-prose-id-dark.png) | ![KetikCepat Code Dark](src/Education/KetikCepat/docs/screenshot/02-code-drill-dark.png) |

---

### 12. Slaid (`v1.0.0`) — Kategori: `Office`

- **Source Code**: [`src/Office/Slaid`](src/Office/Slaid/README.md) · **Installer**: [`slaid.bzpkg`](packages/Office/Slaid/slaid.bzpkg) (`114 KiB`, universal) · **QEMU**: ✅ **15/15 OK** (`MILESTONE: SLAID OK`).

| Studio Editor 16:9 Obsidian (Gelap · ID) | Mode Presentasi Safir F5 (Gelap · ID) |
|---|---|
| ![Slaid Editor Dark](src/Office/Slaid/docs/screenshot/01-editor-dark.png) | ![Slaid Present Sapphire](src/Office/Slaid/docs/screenshot/02-present-dark.png) |

---

### 13. KasHarian (`v1.0.0`) — Kategori: `Finance`

- **Source Code**: [`src/Finance/KasHarian`](src/Finance/KasHarian/README.md) · **Installer**: [`kasharian.bzpkg`](packages/Finance/KasHarian/kasharian.bzpkg) (`120 KiB`, universal) · **QEMU**: ✅ **16/16 OK** (`MILESTONE: KASHARIAN OK`).

| Buku Kas + Grafik Donat Skia (Gelap · ID) | Studio Invoice PPN 11% (Gelap · ID) |
|---|---|
| ![KasHarian Ledger Dark](src/Finance/KasHarian/docs/screenshot/01-ledger-dark.png) | ![KasHarian Invoice Dark](src/Finance/KasHarian/docs/screenshot/02-invoice-dark.png) |

---

### 14. GrafikaMath (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/GrafikaMath`](src/Education/GrafikaMath/README.md) · **Installer**: [`grafikamath.bzpkg`](packages/Education/GrafikaMath/grafikamath.bzpkg) (`135 KiB`, universal) · **QEMU**: ✅ **18/18 OK** (`MILESTONE: GRAFIKAMATH OK`).

| Plot 3 Kurva + Integral & Garis Singgung (Gelap · ID) | Tabel Evaluasi Numerik Polinomial (Gelap · ID) |
|---|---|
| ![GrafikaMath Trig Dark](src/Education/GrafikaMath/docs/screenshot/01-graph-trig-dark.png) | ![GrafikaMath Table Dark](src/Education/GrafikaMath/docs/screenshot/02-table-dark.png) |

---

### 15. TebakKata (`v1.0.0`) — Kategori: `Games`

- **Source Code**: [`src/Games/TebakKata`](src/Games/TebakKata/README.md) · **Installer**: [`tebakkata.bzpkg`](packages/Games/TebakKata/tebakkata.bzpkg) (`133 KiB`, universal) · **QEMU**: ✅ **17/17 OK** (`MILESTONE: TEBAKKATA OK`).

| Tantangan Harian Katla ID (Gelap · ID) | Daily Wordle English (Dark · EN) |
|---|---|
| ![TebakKata Katla Dark](src/Games/TebakKata/docs/screenshot/01-katla-id-dark.png) | ![TebakKata Wordle EN](src/Games/TebakKata/docs/screenshot/03-wordle-en-dark.png) |

---

### 16. SketsaVektor (`v1.0.0`) — Kategori: `Graphics`

- **Source Code**: [`src/Graphics/SketsaVektor`](src/Graphics/SketsaVektor/README.md) · **Installer**: [`sketsavektor.bzpkg`](packages/Graphics/SketsaVektor/sketsavektor.bzpkg) (`117 KiB`, universal) · **QEMU**: ✅ **13/13 OK** (`MILESTONE: SKETSAVEKTOR OK`).

| Diagram Arsitektur Sistem (Gelap · ID) | Flowchart Pengujian (Gelap · ID) |
|---|---|
| ![SketsaVektor Arch Dark](src/Graphics/SketsaVektor/docs/screenshot/01-arch-dark.png) | ![SketsaVektor Flow Dark](src/Graphics/SketsaVektor/docs/screenshot/02-flowchart-dark.png) |

---

### 17. PetaPikir (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/PetaPikir`](src/Education/PetaPikir/README.md) · **Installer**: [`petapikir.bzpkg`](packages/Education/PetaPikir/petapikir.bzpkg) (`132 KiB`, universal) · **QEMU**: ✅ **14/14 OK** (`MILESTONE: PETAPIKIR OK`).

| Peta Pikiran Bezier Skia (Gelap · ID) | Kerangka Teks Markdown (Gelap · ID) |
|---|---|
| ![PetaPikir Map Dark](src/Education/PetaPikir/docs/screenshot/01-osmap-dark.png) | ![PetaPikir Outline Dark](src/Education/PetaPikir/docs/screenshot/02-outline-dark.png) |

---

### 18. PikselKarya (`v1.0.0`) — Kategori: `Graphics`

- **Source Code**: [`src/Graphics/PikselKarya`](src/Graphics/PikselKarya/README.md) · **Installer**: [`pikselkarya.bzpkg`](packages/Graphics/PikselKarya/pikselkarya.bzpkg) (`131 KiB`, universal) · **QEMU**: ✅ **14/14 OK** (`MILESTONE: PIKSELKARYA OK`).

| Robot Buitenzorg 16×16 4-Frame (Gelap · ID) | Kujang Emas Nusantara (Gelap · ID) |
|---|---|
| ![PikselKarya Robot Dark](src/Graphics/PikselKarya/docs/screenshot/01-robot-dark.png) | ![PikselKarya Kujang Dark](src/Graphics/PikselKarya/docs/screenshot/02-kujang-dark.png) |

---

### 19. IramaBeat (`v1.0.0`) — Kategori: `Multimedia`

- **Source Code**: [`src/Multimedia/IramaBeat`](src/Multimedia/IramaBeat/README.md) · **Installer**: [`iramabeat.bzpkg`](packages/Multimedia/IramaBeat/iramabeat.bzpkg) (`127 KiB`, universal) · **QEMU**: ✅ **16/16 OK** (`MILESTONE: IRAMABEAT OK`).

| Sequencer Lo-Fi + Osiloskop Skia (Gelap · ID) | Groove Kendang Nusantara 132 BPM (Gelap · ID) |
|---|---|
| ![IramaBeat LoFi Dark](src/Multimedia/IramaBeat/docs/screenshot/01-lofi-dark.png) | ![IramaBeat Nusantara Dark](src/Multimedia/IramaBeat/docs/screenshot/02-nusantara-dark.png) |

---

### 20. Surat (`v1.0.0`) — Kategori: `Communication`

- **Source Code**: [`src/Communication/Surat`](src/Communication/Surat/README.md) · **Installer**: [`surat.bzpkg`](packages/Communication/Surat/surat.bzpkg) (`120 KiB`, universal) · **QEMU**: ✅ **12/12 OK** (`MILESTONE: SURAT OK`).

| Kotak Masuk 3-Panel (Gelap · ID) | Editor Tulis Surat RFC 5322 (Gelap · ID) |
|---|---|
| ![Surat Inbox Dark](src/Communication/Surat/docs/screenshot/01-inbox-dark.png) | ![Surat Compose Dark](src/Communication/Surat/docs/screenshot/02-compose-dark.png) |

---

### 21. ApiLab (`v1.0.0`) — Kategori: `Developer`

- **Source Code**: [`src/Developer/ApiLab`](src/Developer/ApiLab/README.md) · **Installer**: [`apilab.bzpkg`](packages/Developer/ApiLab/apilab.bzpkg) (`109 KiB`, universal) · **QEMU**: ✅ **12/12 OK** (`MILESTONE: APILAB OK`).

| GET Catalog JSON Berwarna (Gelap · ID) | POST Verify 201 Created (Gelap · ID) |
|---|---|
| ![ApiLab GET Dark](src/Developer/ApiLab/docs/screenshot/01-get-dark.png) | ![ApiLab POST Dark](src/Developer/ApiLab/docs/screenshot/02-post-dark.png) |

---

### 22. TutorBelajar (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/TutorBelajar`](src/Education/TutorBelajar/README.md) · **Installer**: [`tutorbelajar.bzpkg`](packages/Education/TutorBelajar/tutorbelajar.bzpkg) (`147 KiB`, universal) · **QEMU**: ✅ **13/13 OK** (`MILESTONE: TUTORBELAJAR OK`).

| Dialog Tutor Sokratik STEM (Gelap · ID) | Kuis Latihan Adaptif + Pembahasan (Gelap · ID) |
|---|---|
| ![TutorBelajar Tutor Dark](src/Education/TutorBelajar/docs/screenshot/01-tutor-dark.png) | ![TutorBelajar Quiz Dark](src/Education/TutorBelajar/docs/screenshot/02-quiz-dark.png) |

---

### 23. KabarFeed (`v1.0.0`) — Kategori: `Internet`

- **Source Code**: [`src/Internet/KabarFeed`](src/Internet/KabarFeed/README.md) · **Installer**: [`kabarfeed.bzpkg`](packages/Internet/KabarFeed/kabarfeed.bzpkg) (`129 KiB`, universal) · **QEMU**: ✅ **13/13 OK** (`MILESTONE: KABARFEED OK`).

| Pembaca Editorial 3-Panel (Gelap · ID) | All Stories English (Dark · EN) |
|---|---|
| ![KabarFeed All Dark](src/Internet/KabarFeed/docs/screenshot/01-feed-dark.png) | ![KabarFeed EN Dark](src/Internet/KabarFeed/docs/screenshot/03-feed-en.png) |

---

### 24. Kontak (`v1.0.0`) — Kategori: `Productivity`

- **Source Code**: [`src/Productivity/Kontak`](src/Productivity/Kontak/README.md) · **Installer**: [`kontak.bzpkg`](packages/Productivity/Kontak/kontak.bzpkg) (`116 KiB`, universal) · **QEMU**: ✅ **11/11 OK** (`MILESTONE: KONTAK OK`).

| Direktori 3-Panel (Gelap · ID) | Formulir Tambah Kontak & vCard 3.0 (Gelap · ID) |
|---|---|
| ![Kontak Directory Dark](src/Productivity/Kontak/docs/screenshot/01-directory-dark.png) | ![Kontak Add Dark](src/Productivity/Kontak/docs/screenshot/02-add-contact-dark.png) |

---

### 25. DevKit (`v1.0.0`) — Kategori: `Developer`

- **Source Code**: [`src/Developer/DevKit`](src/Developer/DevKit/README.md) · **Installer**: [`devkit.bzpkg`](packages/Developer/DevKit/devkit.bzpkg) (`121 KiB`, universal) · **QEMU**: ✅ **18/18 OK** (`MILESTONE: DEVKIT OK`).

| SHA-256 & CRC32 (Gelap · ID) | Dekoder JWT Lokal (Gelap · ID) |
|---|---|
| ![DevKit Hash Dark](src/Developer/DevKit/docs/screenshot/01-hash-dark.png) | ![DevKit JWT Dark](src/Developer/DevKit/docs/screenshot/02-jwt-dark.png) |

---

### 26. Konversi (`v1.0.0`) — Kategori: `Utilities`

- **Source Code**: [`src/Utilities/Konversi`](src/Utilities/Konversi/README.md) · **Installer**: [`konversi.bzpkg`](packages/Utilities/Konversi/konversi.bzpkg) (`132 KiB`, universal) · **QEMU**: ✅ **18/18 OK** (`MILESTONE: KONVERSI OK`).

| Panjang SI & Matriks Serentak (Gelap · ID) | Kurs Mata Uang Referensi Luring (Gelap · ID) |
|---|---|
| ![Konversi Length Dark](src/Utilities/Konversi/docs/screenshot/01-length-dark.png) | ![Konversi Currency Dark](src/Utilities/Konversi/docs/screenshot/02-currency-dark.png) |

---

### 27. UnsurKimia (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/UnsurKimia`](src/Education/UnsurKimia/README.md) · **Installer**: [`unsurkimia.bzpkg`](packages/Education/UnsurKimia/unsurkimia.bzpkg) (`167 KiB`, universal) · **QEMU**: ✅ **14/14 OK** (`MILESTONE: UNSURKIMIA OK`).

| Tabel Periodik & Model Bohr Emas `Au` (Gelap · ID) | Kalkulator Massa Molar `C6H12O6` (Gelap · ID) |
|---|---|
| ![UnsurKimia Periodic Dark](src/Education/UnsurKimia/docs/screenshot/01-periodic-dark.png) | ![UnsurKimia Molar Dark](src/Education/UnsurKimia/docs/screenshot/02-molar-dark.png) |

---

### 28. KlipLayar (`v1.0.0`) — Kategori: `Utilities`

- **Source Code**: [`src/Utilities/KlipLayar`](src/Utilities/KlipLayar/README.md) · **Installer**: [`kliplayar.bzpkg`](packages/Utilities/KlipLayar/kliplayar.bzpkg) (`114 KiB`, universal) · **QEMU**: ✅ **10/10 OK** (`MILESTONE: KLIPLAYAR OK`).

| Anotasi Terminal & Sensor Privasi (Gelap · ID) | Audit UI Dasbor Skia (Gelap · ID) |
|---|---|
| ![KlipLayar Terminal Dark](src/Utilities/KlipLayar/docs/screenshot/01-terminal-markup-dark.png) | ![KlipLayar Audit Dark](src/Utilities/KlipLayar/docs/screenshot/02-audit-markup-dark.png) |

---

### 29. AtlasDunia (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/AtlasDunia`](src/Education/AtlasDunia/README.md) · **Installer**: [`atlasdunia.bzpkg`](packages/Education/AtlasDunia/atlasdunia.bzpkg) (`156 KiB`, universal) · **QEMU**: ✅ **10/10 OK** (`MILESTONE: ATLASDUNIA OK`).

| Peta Kartografi & Busur Geodesik Jakarta → Tokyo (Gelap · ID) | Kuis Ibu Kota Dunia (Gelap · ID) |
|---|---|
| ![AtlasDunia Map Dark](src/Education/AtlasDunia/docs/screenshot/01-world-arc-dark.png) | ![AtlasDunia Quiz Dark](src/Education/AtlasDunia/docs/screenshot/02-quiz-dark.png) |

---

### 30. NadaLatih (`v1.0.0`) — Kategori: `Education`

- **Source Code**: [`src/Education/NadaLatih`](src/Education/NadaLatih/README.md) · **Installer**: [`nadalatih.bzpkg`](packages/Education/NadaLatih/nadalatih.bzpkg) (`116 KiB`, universal) · **QEMU**: ✅ **10/10 OK** (`MILESTONE: NADALATIH OK`).

| Piano 2 Oktaf, C Mayor 7 & Pelog Nusantara (Gelap · ID) | Kuis Interval & Gelombang Harmonik (Gelap · ID) |
|---|---|
| ![NadaLatih Piano Dark](src/Education/NadaLatih/docs/screenshot/01-piano-pelog-dark.png) | ![NadaLatih Ear Quiz Dark](src/Education/NadaLatih/docs/screenshot/02-ear-quiz-dark.png) |

---

### 31. PapanKlasik (`v1.0.0`) — Kategori: `Games`

- **Source Code**: [`src/Games/PapanKlasik`](src/Games/PapanKlasik/README.md) · **Installer**: [`papanklasik.bzpkg`](packages/Games/PapanKlasik/papanklasik.bzpkg) (`139 KiB`, universal) · **QEMU**: ✅ **10/10 OK** (`MILESTONE: PAPANKLASIK OK`).

| Reversi 8×8 Papan Jati & Zamrud (Gelap · ID) | Empat Beruntun 6×7 AI Alpha-Beta (Gelap · ID) |
|---|---|
| ![PapanKlasik Reversi Dark](src/Games/PapanKlasik/docs/screenshot/01-reversi-dark.png) | ![PapanKlasik Connect4 Dark](src/Games/PapanKlasik/docs/screenshot/02-connect4-dark.png) |

---

### 32. Cuaca (`v1.0.0`) — Kategori: `Lifestyle`

- **Source Code**: [`src/Lifestyle/Cuaca`](src/Lifestyle/Cuaca/README.md) · **Installer**: [`cuaca.bzpkg`](packages/Lifestyle/Cuaca/cuaca.bzpkg) (`121 KiB`, universal) · **QEMU**: ✅ **8/8 OK** (`MILESTONE: CUACA OK`).

| Bogor — Kota Hujan & Kurva 24 Jam Skia (Gelap · ID) | Mode Terang Bogor (ID) |
|---|---|
| ![Cuaca Bogor Dark](src/Lifestyle/Cuaca/docs/screenshot/01-bogor-dark.png) | ![Cuaca Bogor Light](src/Lifestyle/Cuaca/docs/screenshot/04-bogor-light.png) |

---

### 33. JurnalHarian (`v1.0.0`) — Kategori: `Lifestyle`

- **Source Code**: [`src/Lifestyle/JurnalHarian`](src/Lifestyle/JurnalHarian/README.md) · **Installer**: [`jurnalharian.bzpkg`](packages/Lifestyle/JurnalHarian/jurnalharian.bzpkg) (`111 KiB`, universal) · **QEMU**: ✅ **8/8 OK** (`MILESTONE: JURNALHARIAN OK`).

| Buku Harian & Spektrum Mood (Gelap · ID) | Mode Terang Kertas Hangat (ID) |
|---|---|
| ![JurnalHarian Dark](src/Lifestyle/JurnalHarian/docs/screenshot/01-journal-dark.png) | ![JurnalHarian Light](src/Lifestyle/JurnalHarian/docs/screenshot/04-journal-light.png) |

---

### 34. PotongAudio (`v1.0.0`) — Kategori: `Multimedia`

- **Source Code**: [`src/Multimedia/PotongAudio`](src/Multimedia/PotongAudio/README.md) · **Installer**: [`potongaudio.bzpkg`](packages/Multimedia/PotongAudio/potongaudio.bzpkg) (`98 KiB`, universal) · **QEMU**: ✅ **10/10 OK** (`MILESTONE: POTONGAUDIO OK`).

| Waveform Peak/RMS & Normalisasi -1.0 dBFS (Gelap · ID) | Mode Terang Studio (ID) |
|---|---|
| ![PotongAudio Jingle Dark](src/Multimedia/PotongAudio/docs/screenshot/01-jingle-dark.png) | ![PotongAudio Light](src/Multimedia/PotongAudio/docs/screenshot/04-jingle-light.png) |

---

### 35. BentengKebun (`v1.0.0`) — Kategori: `Games`

- **Source Code**: [`src/Games/BentengKebun`](src/Games/BentengKebun/README.md) · **Installer**: [`bentengkebun.bzpkg`](packages/Games/BentengKebun/bentengkebun.bzpkg) (`154 KiB`, universal) · **QEMU**: ✅ **10/10 OK** (`MILESTONE: BENTENGKEBUN OK`).

| Pertempuran Menara Botani Real-Time (Gelap · ID) | Mode Terang Kebun Raya (ID) |
|---|---|
| ![BentengKebun Battle Dark](src/Games/BentengKebun/docs/screenshot/01-battle-dark.png) | ![BentengKebun Battle Light](src/Games/BentengKebun/docs/screenshot/04-battle-light.png) |

### 36. BalapNusantara (`v1.0.0`) — Kategori: `Games` *(Original · ID/EN)*
- **Source & Package**: [`src/Games/BalapNusantara`](src/Games/BalapNusantara/README.md) · [`balapnusantara.bzpkg`](packages/Games/BalapNusantara/balapnusantara.bzpkg) (`159 KiB`, `6/6 OK` di QEMU) · **Model 3D Blender 5.2**: [`nusantara-gtr.blend`](src/Games/BalapNusantara/docs/3d-model/nusantara-gtr.blend)

| Puncak Pass Bogor Pseudo-3D (Gelap · ID) | Jembatan Suramadu Malam (Gelap · EN) |
|---|---|
| ![BalapNusantara Puncak Dark](src/Games/BalapNusantara/docs/screenshot/01-puncak-dark.png) | ![BalapNusantara Suramadu EN](src/Games/BalapNusantara/docs/screenshot/03-suramadu-en.png) |

### 37. RimbaQuest (`v1.0.0`) — Kategori: `Games` *(Original · ID/EN)*
- **Source & Package**: [`src/Games/RimbaQuest`](src/Games/RimbaQuest/README.md) · [`rimbaquest.bzpkg`](packages/Games/RimbaQuest/rimbaquest.bzpkg) (`188 KiB`, `10/10 OK` di QEMU)

| Pelataran Candi Kuno & Bola Api (Gelap · ID) | Mode Terang Rimba Nusantara (ID) |
|---|---|
| ![RimbaQuest Temple Dark](src/Games/RimbaQuest/docs/screenshot/01-temple-dark.png) | ![RimbaQuest Temple Light](src/Games/RimbaQuest/docs/screenshot/04-temple-light.png) |

### 38. BoyEmu (`v1.0.0`) — Kategori: `Games` *(Original · ID/EN)*
- **Source & Package**: [`src/Games/BoyEmu`](src/Games/BoyEmu/README.md) · [`boyemu.bzpkg`](packages/Games/BoyEmu/boyemu.bzpkg) (`144 KiB`, `11/11 OK` di QEMU)

| Demo Nusantara DMG Olive + Debugger SM83 (Gelap · ID) | Brick Boy Arcade · Amber CRT (Gelap · ID) |
|---|---|
| ![BoyEmu Nusantara DMG](src/Games/BoyEmu/docs/screenshot/01-nusantara-dmg.png) | ![BoyEmu Brick Boy Amber](src/Games/BoyEmu/docs/screenshot/02-brickboy-amber.png) |

### 39. PerambanServo (`v1.0.0`) — Kategori: `Internet` *(Flagship Port · Native Rust ELF · ID/EN)*
- **Source & Package**: [`src/Internet/PerambanServo`](src/Internet/PerambanServo/README.md) · [`perambanservo.bzpkg`](packages/Internet/PerambanServo/perambanservo.bzpkg) (`14.09 MiB`, `12/12 OK` di QEMU) · **CI**: [`.github/workflows/peramban-servo.yml`](../.github/workflows/peramban-servo.yml)

| Beranda Servo Stylo + Vello CPU (Gelap · ID) | Lab JS ES2025 + DevTools Live (Gelap · EN) |
|---|---|
| ![PerambanServo Home Dark](src/Internet/PerambanServo/docs/screenshot/01-home-dark.png) | ![PerambanServo JS DevTools EN](src/Internet/PerambanServo/docs/screenshot/03-js-devtools-en.png) |
| **Uji CSS Grid & Flexbox (Gelap · ID)** | **Galeri SVG Vello CPU (Terang · ID)** |
| ![PerambanServo CSS Grid](src/Internet/PerambanServo/docs/screenshot/02-css-grid.png) | ![PerambanServo SVG Light](src/Internet/PerambanServo/docs/screenshot/04-home-light.png) |

### 40–71. Suite Aplikasi Profesi Khusus (Fase 2 · Wave 5–7 · 32 Aplikasi Live QEMU)

Koleksi aplikasi khusus lintas profesi di bawah struktur 3-level `src/Profession/<Profesi>/<Aplikasi>` — dilengkapi mesin simulasi fisika/teknik/klinis, Computer Vision, grafik Skia, standar pertukaran industri (`.DXF`, `.GEOJSON`, `SPICE .CIR`, `MAVLink .PLAN`, `OFP`, `AAR`), serta basis data **SQLite 3** murni C# (`PosKasir`, `ObdReader`, `PlateGate`, `FerryLoadBalance`, `GradeBook`, `RoadBridgeInspect`, `RabEstimator`, `PetaBidang`, `KlinikEMR`, `ApotekDesk`).

| PosKasir (Kasir POS + SQLite 3) | ObdReader (Mekanik OBD-II + SQLite 3) |
|---|---|
| ![PosKasir Dark](src/Profession/Cashier/PosKasir/docs/screenshot/01-register-dark.png) | ![ObdReader Dark](src/Profession/Mechanic/ObdReader/docs/screenshot/01-gauges-dark.png) |
| **PlateGate (Gerbang Parkir OCR + SQLite 3)** | **GuidedMissileSim (Ahli Rudal PN/APN)** |
| ![PlateGate Dark](src/Profession/ParkingGateAttendant/PlateGate/docs/screenshot/01-scanner-dark.png) | ![GuidedMissileSim Dark](src/Profession/MissileExpert/GuidedMissileSim/docs/screenshot/01-sam-dark.png) |
| **DroneMissionPlanner (Pilot UAV + HUD)** | **GroundWarSim (TNI AD Topografi LOS)** |
| ![DroneMissionPlanner Dark](src/Profession/DronePilot/DroneMissionPlanner/docs/screenshot/01-map-dark.png) | ![GroundWarSim Dark](src/Profession/Army/GroundWarSim/docs/screenshot/01-tactical-dark.png) |
| **SonarSimulator (TNI AL PPI + LOFAR)** | **BridgeNavSim (Anjungan ECDIS + ARPA)** |
| ![SonarSimulator Dark](src/Profession/Navy/SonarSimulator/docs/screenshot/01-ppi-lofar-dark.png) | ![BridgeNavSim Dark](src/Profession/Navy/BridgeNavSim/docs/screenshot/01-ecdis-arpa-dark.png) |
| **AtcRadarSim (Penerbangan Radar TMA)** | **FlightPlanner (Flight Dispatch + CG % MAC)** |
| ![AtcRadarSim Dark](src/Profession/Aviation/AtcRadarSim/docs/screenshot/01-radar-tma-dark.png) | ![FlightPlanner Dark](src/Profession/Aviation/FlightPlanner/docs/screenshot/02-weight-cg-dark.png) |
| **BuitenzorgCAD (Arsitek CAD 2D/2.5D + DXF)** | **SunPathStudio (Arsitek Lintasan Matahari)** |
| ![BuitenzorgCAD Dark](src/Profession/Architect/BuitenzorgCAD/docs/screenshot/01-floorplan-dark.png) | ![SunPathStudio Dark](src/Profession/Architect/SunPathStudio/docs/screenshot/01-sunpath-dark.png) |
| **TrafficLightSim (Polantas Sinyal Adaptif)** | **FerryLoadBalance (Feri Ro-Ro + GM + SQLite 3)** |
| ![TrafficLightSim Dark](src/Profession/TrafficPolice/TrafficLightSim/docs/screenshot/01-intersection-dark.png) | ![FerryLoadBalance Dark](src/Profession/FerryFieldOfficer/FerryLoadBalance/docs/screenshot/01-roro-deck-dark.png) |
| **InteractiveWhiteboard (Guru Papan Tulis STEM)** | **GradeBook (Guru Buku Nilai & KKM + SQLite 3)** |
| ![InteractiveWhiteboard Dark](src/Profession/Teacher/InteractiveWhiteboard/docs/screenshot/01-trig-board-dark.png) | ![GradeBook Dark](src/Profession/Teacher/GradeBook/docs/screenshot/02-analytics-dark.png) |
| **StructSim (Teknik Sipil Pratt Truss FEM)** | **RoadBridgeInspect (Inspeksi Jalan/Jembatan CV + SQLite 3)** |
| ![StructSim Truss Dark](src/Profession/CivilEngineer/StructSim/docs/screenshot/01-truss-dark.png) | ![RoadBridgeInspect Dark](src/Profession/CivilEngineer/RoadBridgeInspect/docs/screenshot/01-cv-asphalt-dark.png) |
| **RabEstimator (RAB AHSP PUPR & Kurva-S + SQLite 3)** | **PetaBidang (BPN Kadastral TM-3°, Overlap & GeoJSON)** |
| ![RabEstimator S-Curve Dark](src/Profession/CivilEngineer/RabEstimator/docs/screenshot/02-scurve-dark.png) | ![PetaBidang Cadastral Dark](src/Profession/BPN/PetaBidang/docs/screenshot/01-cadastral-dark.png) |
| **KlinikEMR (Rekam Medis SOAP, ICD-10 & SQLite 3)** | **EcgVitalMonitor (Monitor ICU 3-Kanal & VTach ACLS)** |
| ![KlinikEMR Dark](src/Profession/Healthcare/KlinikEMR/docs/screenshot/01-soap-emr-dark.png) | ![EcgVitalMonitor VTach Dark](src/Profession/Healthcare/EcgVitalMonitor/docs/screenshot/02-vtach-alarm-dark.png) |
| **ApotekDesk (Apotek FEFO & Spuit Dosis Anak Skia)** | **CircuitLab (Filter RC, Osiloskop 2-Ch & SPICE .CIR)** |
| ![ApotekDesk Dose Dark](src/Profession/Pharmacist/ApotekDesk/docs/screenshot/02-pediatric-dose-dark.png) | ![CircuitLab Scope Dark](src/Profession/ElectricalEngineer/CircuitLab/docs/screenshot/01-rc-scope-dark.png) |

### 120–130. Suite Data Scientist (MlStudio v2 & RlStudio) + Wave 13: 5 Game 2D & 3D Baru (GPT Image Flare)

| MlStudio v2 (12 Algoritma GraviLearn + SHAP) | RlStudio (RLNet: 5 Lingkungan × 5 Agen RL) |
|---|---|
| ![MlStudio v2 Dark](src/Profession/DataScientist/MlStudio/docs/screenshot/01-main-dark-id.png) | ![RlStudio CartPole Dark](src/Profession/DataScientist/RlStudio/docs/screenshot/01-cartpole-dark.png) |
| **CyberMaze3D (3D First-Person Raycasting Kawung Neon)** | **SamudraQuest (Pinisi Nusantara + Duel Meriam)** |
| ![CyberMaze3D Dark](src/Games/CyberMaze3D/docs/screenshot/01-3dmaze-dark-id.png) | ![SamudraQuest Dark](src/Games/SamudraQuest/docs/screenshot/01-voyage-dark-id.png) |
| **KartuNusantara (Tactical Mythic Card Battler)** | **UlarTangga3D (Papan Kepulauan 10×10 + Dadu 3D)** |
| ![KartuNusantara Dark](src/Games/KartuNusantara/docs/screenshot/01-duel-dark-id.png) | ![UlarTangga3D Dark](src/Games/UlarTangga3D/docs/screenshot/01-board-dark-id.png) |
| **KopiDash (Barista Kedai Kopi Bogor + Kombo)** | **BalapNusantara (Skybox + Sprite GT-R GPT Image Flare)** |
| ![KopiDash Dark](src/Games/KopiDash/docs/screenshot/01-cafe-dark-id.png) | ![BalapNusantara Dark](src/Games/BalapNusantara/docs/screenshot/01-puncak-dark.png) |

### 131. WordCraft (`v0.22.0`) — Flagship Pure-Rust Word Processor (Port Resmi `storytold/wordcraft` · Wave 14)

- **Source Code**: [`src/Office/WordCraft`](src/Office/WordCraft/README.md) · **Installer**: [`wordcraft.bzpkg`](packages/Office/WordCraft/wordcraft.bzpkg) (`14.90 MiB`, `14.81 MiB` static non-PIE `ET_EXEC` ELF `x86_64`) · **QEMU**: ✅ **12/12 OK** (`MILESTONE: WORDCRAFT OK`).
- **Atribusi Upstream**: Port resmi berbasis crate inti murni Rust [`storytold/wordcraft`](https://github.com/storytold/wordcraft) (`v0.22.0`, `Apache-2.0 OR MIT`) — `wordcraft-doc`, `wordcraft-fonts` (6-face OFL), `wordcraft-layout`, `wordcraft-render` (Vello CPU), `wordcraft-docx`, `wordcraft-pdf` (Krilla), dan `wordcraft-formats` (`.ODT`, `.RTF`, `.MD`, `.HTML`, `.TXT`).

| WordCraft Dark Mode (Laporan Ekosistem ID · Vello CPU) | WordCraft Light Mode & Dark Paper (Surat Resmi) |
|---|---|
| ![WordCraft Dark ID](src/Office/WordCraft/docs/screenshot/01-report-dark-id.png) | ![WordCraft Dark Paper](src/Office/WordCraft/docs/screenshot/04-letter-darkpaper-id.png) |

### 132. GridCraft (`v0.20.0`) — Flagship Pure-Rust Spreadsheet & Data Analytics Studio (Port Resmi `storytold/gridcraft` · Wave 14)

- **Source Code**: [`src/Office/GridCraft`](src/Office/GridCraft/README.md) · **Installer**: [`gridcraft.bzpkg`](packages/Office/GridCraft/gridcraft.bzpkg) (`6.85 MiB`, `6.78 MiB` static non-PIE `ET_EXEC` ELF `x86_64`) · **QEMU**: ✅ **12/12 OK** (`MILESTONE: GRIDCRAFT OK`).
- **Atribusi Upstream**: Port resmi berbasis crate inti murni Rust [`storytold/gridcraft`](https://github.com/storytold/gridcraft) (`v0.20.0`, `Apache-2.0 OR MIT`) — `gridcraft-core`, `gridcraft-formula`, `gridcraft-model`, `gridcraft-calc` (400+ fungsi Excel nyata), `gridcraft-numfmt`, `gridcraft-xlsx` (`.XLSX/.XLS/.XLSB/.ODS/.CSV/.TSV`), dan `gridcraft-pdf` (PDF 1.7).

| GridCraft Keuangan 2026 & Grafik Live (Dark ID) | GridCraft Formula Lab (`PMT`, `STDEV`, `PERCENTILE`, `LET`) |
|---|---|
| ![GridCraft Finance Dark ID](src/Office/GridCraft/docs/screenshot/01-finance-dark-id.png) | ![GridCraft Formula Lab](src/Office/GridCraft/docs/screenshot/04-formulalab-dark-id.png) |

---

## Aplikasi Pendukung: Buitenzorg App Browser (`tools/app-browser`)

**Buitenzorg App Browser** adalah aplikasi desktop lintas platform (**Windows, macOS, dan Linux**) yang dibangun dengan **.NET 10 + Avalonia UI** untuk menjelajahi seluruh aplikasi dan kode sumber di repository ini secara visual.

- **Lokasi Source**: [`tools/app-browser`](tools/app-browser/README.md)
- **Target OS**: **Windows** (`win-x64`), **macOS** (`osx-arm64`, `osx-x64`), **Linux** (`linux-x64`, `linux-arm64`)
- **Fitur Utama**:
  - **Browsing per Kategori** secara otomatis dari struktur folder `src/<Kategori>/<Aplikasi>` dengan indikator jumlah aplikasi & ukuran total repository.
  - **Pencarian & Filtering Instan**: cari berdasarkan nama, kategori, deskripsi, author, bahasa, atau isi `README.md`, dilengkapi filter **Origin** (*Ported* / *Original*) dan status **Installer (`.bzpkg`)**.
  - **Multi-Parameter Sorting (Asc/Desc)**: urutkan berdasarkan **Nama Aplikasi**, **Tanggal Pembuatan**, **Tanggal Modifikasi**, **Ukuran Total**, **Ukuran `.bzpkg`**, atau **Kategori**.
  - **5 Tab Detail Terpadu**:
    1. **Overview (README)** — renderer Markdown native lengkap dengan gambar, tabel, callout, blok kode, dan kartu metadata.
    2. **Screenshots** — galeri seluruh `docs/screenshot/` lengkap dengan **Lightbox** layar penuh.
    3. **Documentation** — penjelajah seluruh berkas dokumentasi `.md` di `docs/`.
    4. **Marketing Kit** — pratinjau grafis media sosial & naskah promosi di `docs/marketing/`.
    5. **Package & Source** — inspektor biner `BZPK v1` (`.bzpkg`) dengan verifikasi checksum **SHA-256** + pratinjau kode sumber.
  - **Desain UI/UX Modern**: Tema *Ethereal Botanical Obsidian (Dark)* & *Morning Glasshouse (Light)*, kartu *Double-Bezel (Doppelrand)*, tombol CTA *Button-in-Button*, tipografi tersemat **Plus Jakarta Sans** & **JetBrains Mono** (SIL OFL), serta transisi spring halus.

#### Tangkapan Layar Buitenzorg App Browser

| Katalog Aplikasi (Obsidian Dark) | Detail Aplikasi & Pratinjau README |
|---|---|
| ![App Browser Catalog Dark](tools/app-browser/docs/screenshot/app-browser-catalog-dark.png) | ![App Browser Detail README](tools/app-browser/docs/screenshot/app-browser-detail-readme.png) |
| **Galeri Screenshot & Lightbox** | **Mode Terang (Morning Glasshouse)** |
| ![App Browser Detail Screenshots](tools/app-browser/docs/screenshot/app-browser-detail-screenshots.png) | ![App Browser Catalog Light](tools/app-browser/docs/screenshot/app-browser-catalog-light.png) |

#### Menjalankan Buitenzorg App Browser
```bash
# Windows / macOS / Linux (deteksi otomatis root repo)
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj

# Uji otomatis (self-test)
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj -- --selftest

# Publish multi-OS (win-x64, osx-arm64, osx-x64, linux-x64, linux-arm64)
./tools/app-browser/scripts/publish.ps1   # atau ./tools/app-browser/scripts/publish.sh
```

---

## Cara Memasang Aplikasi di Buitenzorg OS

1. **Lewat Berkas / Pemasang (GUI)**: Salin berkas `.bzpkg` dari `packages/<Kategori>/<NamaAplikasi>/` ke `/disk` atau USB (`/usb0`), klik ganda di **Berkas**, lalu pilih **Pasang**.
2. **Lewat Terminal / Konsol**:
   ```sh
   bz install /disk/ADWAM.BZP
   run adwam
   ```
3. **Lewat Repository HTTP Lokal (`bz repo`)**:
   ```powershell
   # Di PC:
   bz repo serve packages/Lifestyle/Adwam --port 8095
   ```
   ```sh
   # Di Buitenzorg OS (QEMU host = 10.0.2.2):
   bz repo http://10.0.2.2:8095
   bz update
   bz install adwam
   ```

---

*Bagian dari ekosistem **[Buitenzorg OS](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg)** — dibuat oleh Gravicode Studios.*
