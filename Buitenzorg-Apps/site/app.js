/* ==========================================================================
   Buitenzorg Apps Storefront — Bilingual ID/EN, 3D Tilt, Search, Filter,
   Direct .bzpkg Downloads, Lightbox Gallery & MKonsol Install Simulator
   ========================================================================== */

const I18N = {
  id: {
    nav_flagship: 'Unggulan',
    nav_catalog: 'Katalog',
    nav_install: 'Cara Install',
    nav_browser: 'App Browser',
    nav_os: 'Buitenzorg OS',
    nav_docs: 'Dokumentasi OS',
    os_eyebrow: 'SISTEM OPERASI HIBRIDA AI-NATIVE · RUST KERNEL + C#/.NET 10',
    os_title: 'Kenali Buitenzorg OS & Dokumentasi Teknis Lengkapnya.',
    os_sub: 'Pelajari arsitektur 10 lapisan (Kernel Rust no_std Ring 0 + RustCLR/.NET 10 & Blood v0.0.24 Ring 3), 3 arsitektur prosesor (x86-64, ARM64/Pi 4, RISC-V), 12 shell Every Screen, galeri 32 screenshot & 30 poster marketing resmi, serta 54 panduan dokumentasi interaktif.',
    os_cta_page: 'Jelajahi Buitenzorg OS',
    os_cta_docs: 'Dokumentasi OS (54 Panduan)',
    hero_eyebrow: 'EKOSISTEM BUITENZORG OS · 152 APLIKASI TERVERIFIKASI LIVE QEMU · 17 STUDIO ARTCRAFT',
    hero_t1: 'Satu Ekosistem',
    hero_t2: 'Aplikasi Native',
    hero_t3: 'untuk Buitenzorg OS.',
    hero_lead: 'Jelajahi seluruh 152 aplikasi resmi siap pakai: 17 studio ArtCraft Pure-Rust (WordCraft, LightCraft, TextureCraft, FilmCraft), agen koding DotCode dan Ocb, tim bot Marbots, PerambanServo, 38 profesi khusus (Data Scientist MlStudio v2 & RlStudio), 14 game 2D/3D, 22 widget, 20 AI hibrida & 6 aksesibilitas disabilitas. Dikemas sebagai paket universal .bzpkg.',
    hero_cta_explore: 'Jelajahi 152 Aplikasi',
    hero_cta_install: 'Cara Install di OS',
    stat_apps: 'Aplikasi OS',
    stat_cats: 'Kategori',
    stat_qemu: 'Lulus QEMU',
    stat_lang: 'Dwibahasa',
    flag_eyebrow: 'SOROTAN UTAMA · FLAGSHIP SHOWCASE',
    flag_title: 'Dibangun Khusus, Diuji Nyata di Kernel Rust.',
    flag_sub: 'Dari mesin peramban web modern Servo dan 17 studio kreatif ArtCraft hingga lab machine learning dan balap pseudo-3D bermodel Blender.',
    art_eyebrow: 'ARTCRAFT SUITE · 17 STUDIO · PURE RUST',
    art_title: 'Tulis, Gambar, Rancang, Rekam.',
    art_sub: 'Tujuh belas studio dari proyek sumber terbuka storytold, dipindahkan sebagai ELF Rust native dan diuji langsung di Buitenzorg OS.',
    agt_eyebrow: 'AGEN & KANVAS · WAVE 16 · BLOOD + .NET',
    agt_title: 'Minta, dan Programnya Jadi di Sini.',
    agt_sub: 'Agen koding, tim bot AI, papan desain, dan pengubah web ke Markdown. Para agen menulis, membangun, dan menjalankan program di dalam Buitenzorg OS, dengan model pilihan Anda.',
    cat_eyebrow: 'KATALOG LENGKAP · UNDUH .BZPKG LANGSUNG',
    cat_title: 'Semua Aplikasi Buitenzorg OS',
    cat_sub: 'Cari aplikasi, saring berdasarkan kategori, pilar kebutuhan, atau runtime, lalu unduh paket installer .bzpkg terverifikasi SHA-256.',
    search_ph: "Cari aplikasi, fitur, kategori, atau perintah (tekan '/')...",
    flt_pillar_all: 'Semua Pilar',
    flt_pillar_work: 'Kerja & Web',
    flt_pillar_learn: 'Belajar & Edukasi',
    flt_pillar_play: 'Bermain & Gaya Hidup',
    flt_origin_all: 'Semua Asal',
    flt_origin_orig: 'Original Buitenzorg',
    flt_origin_port: 'Flagship Port',
    flt_rt_all: 'Semua Runtime',
    sort_featured: 'Urut: Unggulan',
    sort_az: 'Nama A → Z',
    sort_za: 'Nama Z → A',
    sort_small: 'Ukuran Terkecil',
    sort_large: 'Ukuran Terbesar',
    sort_cat: 'Kategori',
    btn_reset_filters: 'Atur ulang filter',
    empty_title: 'Tidak ada aplikasi yang cocok',
    empty_sub: 'Coba ubah kata kunci pencarian atau pilih kategori lain.',
    inst_eyebrow: 'PANDUAN INSTALASI · UNIVERSAL .BZPKG',
    inst_title: 'Pasang Aplikasi di Buitenzorg OS dalam Hitungan Detik.',
    inst_sub: 'Setiap paket .bzpkg divalidasi otomatis dengan SHA-256 sebelum dipasang ke /disk — tersedia melalui 3 metode resmi.',
    inst_m1_t: 'Lewat Terminal (MKonsol)',
    inst_m1_d: 'Cara tercepat dari terminal bawaan Buitenzorg OS. Cocok untuk berkas .bzpkg lokal maupun dari repository aktif.',
    inst_m2_t: 'Lewat GUI Berkas & Pemasang',
    inst_m2_d: 'Unduh berkas .bzpkg dari situs ini, salin ke partisi /disk atau flashdisk USB (/usb0), buka Berkas, klik ganda berkasnya, lalu pilih Pasang.',
    inst_m2_s1: 'Unduh .bzpkg + opsional .sha256 dari katalog di atas',
    inst_m2_s2: 'Salin ke /disk atau /usb0 dan klik ganda di Berkas',
    inst_m2_s3: 'Ikon aplikasi langsung muncul di Menu Mulai Buitenzorg',
    inst_m3_t: 'Repo HTTP Lokal (PC → QEMU / Hardware)',
    inst_m3_d: 'Sajikan seluruh folder packages/ dari PC Anda menggunakan CLI bz, lalu pasang aplikasi langsung lewat jaringan di Buitenzorg OS.',
    ab_eyebrow: 'APLIKASI PENDAMPING DESKTOP · WINDOWS · MACOS · LINUX',
    ab_title: 'Buitenzorg App Browser',
    ab_sub: 'Aplikasi desktop lintas platform (.NET 10 + Avalonia UI 11) untuk menelusuri seluruh 152 aplikasi secara luring, memverifikasi struktur biner BZPK v1 + SHA-256, melihat dokumentasi Markdown, dan meninjau kode sumber langsung dari PC Anda.',
    ab_cta: 'Lihat di GitHub',
    ab_preview: 'Pratinjau Galeri',
    footer_note: 'Bagian resmi dari ekosistem Buitenzorg OS (Kernel Rust + Managed .NET 10 RustCLR + POSIX musl) — oleh Gravicode Studios & DotNetVibeCoderz.',
    all_cat: 'Semua',
    showing: (n, total, sz) => `Menampilkan ${n} dari ${total} produk · Total ${sz}`,
    btn_dl_pkg: 'Unduh .bzpkg',
    btn_open_repo: 'Buka di GitHub',
    btn_detail: 'Detail & Install',
    btn_copied: 'Tersalin ke clipboard!',
    pillar_work: 'Kerja & Web',
    pillar_learn: 'Belajar',
    pillar_play: 'Bermain',
    origin_original: 'Original',
    origin_port: 'Flagship Port',
    modal_dl_sha: 'Unduh .sha256',
    modal_source: 'Kode Sumber',
    modal_docs: 'Dokumentasi',
    modal_install_title: 'Cara Install di Buitenzorg OS',
    modal_tab_term: '1. Terminal (MKonsol)',
    modal_tab_gui: '2. GUI Berkas',
    modal_tab_repo: '3. Repo Lokal',
    modal_specs: 'Spesifikasi Paket',
    spec_id: 'ID Paket',
    spec_ver: 'Versi',
    spec_size: 'Ukuran',
    spec_rt: 'Runtime',
    spec_arch: 'Arsitektur',
    spec_qemu: 'Verifikasi',
    spec_lang: 'Bahasa',
    spec_lic: 'Lisensi',
    modal_gui_steps: (pkg, name) => [
      `Unduh berkas <strong>${pkg}</strong> lewat tombol hijau di atas.`,
      `Salin <code>${pkg}</code> ke partisi <code>/disk</code> atau flashdisk USB (<code>/usb0</code>) Buitenzorg OS.`,
      `Buka aplikasi <strong>Berkas</strong>, klik ganda <code>${pkg}</code>, lalu tekan <strong>Pasang</strong> di Pemasang Paket.`,
      `Buka <strong>${name}</strong> dari Menu Mulai Buitenzorg OS.`
    ],
    modal_pc_title: 'Cara Menjalankan di PC (Windows / macOS / Linux)',
    modal_zoom_hint: 'Klik gambar untuk memperbesar (Lightbox)'
  },
  en: {
    nav_flagship: 'Flagship',
    nav_catalog: 'Catalog',
    nav_install: 'How to Install',
    nav_browser: 'App Browser',
    nav_os: 'Buitenzorg OS',
    nav_docs: 'OS Docs',
    os_eyebrow: 'HYBRID AI-NATIVE OPERATING SYSTEM · RUST KERNEL + C#/.NET 10',
    os_title: 'Discover Buitenzorg OS & Its Complete Technical Docs.',
    os_sub: 'Explore the 10-layer architecture (Rust no_std Ring-0 Kernel + RustCLR/.NET 10 & Blood v0.0.24 Ring-3), 3 CPU architectures (x86-64, ARM64/Pi 4, RISC-V), 12 Every Screen shells, 32 real screenshots, 30 official marketing posters & 54 interactive docs.',
    os_cta_page: 'Explore Buitenzorg OS',
    os_cta_docs: 'OS Docs (54 Guides)',
    hero_eyebrow: 'BUITENZORG OS ECOSYSTEM · 152 APPS VERIFIED LIVE ON QEMU · 17 ARTCRAFT STUDIOS',
    hero_t1: 'One Native App',
    hero_t2: 'Ecosystem Built',
    hero_t3: 'for Buitenzorg OS.',
    hero_lead: 'Explore all 152 ready-to-run apps: 17 Pure-Rust ArtCraft studios (WordCraft, LightCraft, TextureCraft, FilmCraft), the coding agents DotCode and Ocb, the Marbots team of bots, PerambanServo, 38 specialized professions (Data Scientist MlStudio v2 & RlStudio), 14 2D/3D games, 22 widgets, 20 hybrid AI & 6 accessibility apps. Distributed as verified .bzpkg installers.',
    hero_cta_explore: 'Explore 152 Apps',
    hero_cta_install: 'Install on OS',
    stat_apps: 'OS Apps',
    stat_cats: 'Categories',
    stat_qemu: 'QEMU Pass',
    stat_lang: 'Bilingual',
    flag_eyebrow: 'FLAGSHIP HIGHLIGHTS · LIVE QEMU VERIFIED',
    flag_title: 'Purpose-Built, Live-Tested on a Rust Kernel.',
    flag_sub: 'From a pure-Rust Servo web engine and 17 ArtCraft creative studios to a machine learning lab and a Blender-modeled pseudo-3D racer.',
    art_eyebrow: 'ARTCRAFT SUITE · 17 STUDIOS · PURE RUST',
    art_title: 'Write, Draw, Design, Record.',
    art_sub: 'Seventeen studios from the open-source storytold projects, ported as native Rust ELFs and tested live in Buitenzorg OS.',
    agt_eyebrow: 'AGENTS & CANVAS · WAVE 16 · BLOOD + .NET',
    agt_title: 'Ask, and the Program Is Made Right Here.',
    agt_sub: 'Coding agents, a team of AI bots, a design board and a web-to-Markdown tool. The agents write, build and run programs inside Buitenzorg OS, with the model you choose.',
    cat_eyebrow: 'COMPLETE CATALOG · DIRECT .BZPKG DOWNLOADS',
    cat_title: 'All Buitenzorg OS Applications',
    cat_sub: 'Search instantly, filter by category, life pillar, or runtime, and download SHA-256 verified .bzpkg packages directly.',
    search_ph: "Search apps, features, categories, or commands (press '/')...",
    flt_pillar_all: 'All Pillars',
    flt_pillar_work: 'Work & Web',
    flt_pillar_learn: 'Learn & Education',
    flt_pillar_play: 'Play & Lifestyle',
    flt_origin_all: 'All Origins',
    flt_origin_orig: 'Buitenzorg Original',
    flt_origin_port: 'Flagship Port',
    flt_rt_all: 'All Runtimes',
    sort_featured: 'Sort: Featured',
    sort_az: 'Name A → Z',
    sort_za: 'Name Z → A',
    sort_small: 'Smallest First',
    sort_large: 'Largest First',
    sort_cat: 'By Category',
    btn_reset_filters: 'Reset filters',
    empty_title: 'No matching applications',
    empty_sub: 'Try another search keyword or reset your active filters.',
    inst_eyebrow: 'INSTALLATION GUIDE · UNIVERSAL .BZPKG',
    inst_title: 'Install Apps on Buitenzorg OS in Seconds.',
    inst_sub: 'Every .bzpkg archive is SHA-256 verified before extracting to /disk — installable via 3 official workflows.',
    inst_m1_t: 'Via Terminal (MKonsol)',
    inst_m1_d: 'Fastest workflow inside the built-in Buitenzorg OS shell. Supports both local .bzpkg files and active HTTP repos.',
    inst_m2_t: 'Via Berkas & GUI Installer',
    inst_m2_d: 'Download any .bzpkg from this storefront, copy it to /disk or USB (/usb0), double-click it in Berkas, and click Install.',
    inst_m2_s1: 'Download .bzpkg + optional .sha256 from the catalog above',
    inst_m2_s2: 'Copy to /disk or /usb0 and double-click inside Berkas',
    inst_m2_s3: 'The app icon appears immediately in the Buitenzorg Start Menu',
    inst_m3_t: 'Local HTTP Repo (PC → QEMU / Hardware)',
    inst_m3_d: 'Serve the entire packages/ directory from your PC via the bz CLI and install over the network straight inside Buitenzorg OS.',
    ab_eyebrow: 'DESKTOP COMPANION · WINDOWS · MACOS · LINUX',
    ab_title: 'Buitenzorg App Browser',
    ab_sub: 'Cross-platform desktop companion (.NET 10 + Avalonia UI 11) to browse all 152 apps offline, verify BZPK v1 + SHA-256 checksums, inspect Markdown documentation, and explore source code right on your PC.',
    ab_cta: 'View on GitHub',
    ab_preview: 'Preview Gallery',
    footer_note: 'Official app ecosystem of Buitenzorg OS (Rust Kernel + Managed .NET 10 RustCLR + POSIX musl) — by Gravicode Studios & DotNetVibeCoderz.',
    all_cat: 'All',
    showing: (n, total, sz) => `Showing ${n} of ${total} products · Total ${sz}`,
    btn_dl_pkg: 'Download .bzpkg',
    btn_open_repo: 'Open GitHub',
    btn_detail: 'Details & Install',
    btn_copied: 'Copied to clipboard!',
    pillar_work: 'Work & Web',
    pillar_learn: 'Learn',
    pillar_play: 'Play',
    origin_original: 'Original',
    origin_port: 'Flagship Port',
    modal_dl_sha: 'Download .sha256',
    modal_source: 'Source Code',
    modal_docs: 'Documentation',
    modal_install_title: 'How to Install on Buitenzorg OS',
    modal_tab_term: '1. Terminal (MKonsol)',
    modal_tab_gui: '2. Berkas GUI',
    modal_tab_repo: '3. Local HTTP Repo',
    modal_specs: 'Package Specifications',
    spec_id: 'Package ID',
    spec_ver: 'Version',
    spec_size: 'Size',
    spec_rt: 'Runtime',
    spec_arch: 'Architecture',
    spec_qemu: 'Verification',
    spec_lang: 'Languages',
    spec_lic: 'License',
    modal_gui_steps: (pkg, name) => [
      `Download <strong>${pkg}</strong> using the emerald download button above.`,
      `Copy <code>${pkg}</code> onto Buitenzorg OS <code>/disk</code> or a USB drive (<code>/usb0</code>).`,
      `Open <strong>Berkas</strong> (File Manager), double-click <code>${pkg}</code>, and click <strong>Install</strong>.`,
      `Launch <strong>${name}</strong> directly from the Buitenzorg Start Menu.`
    ],
    modal_pc_title: 'How to Run on PC (Windows / macOS / Linux)',
    modal_zoom_hint: 'Click image to inspect fullscreen (Lightbox)'
  }
};

const state = {
  catalog: null,
  apps: [],
  lang: localStorage.getItem('bz_lang') || 'id',
  theme: localStorage.getItem('bz_theme') || 'dark',
  category: 'all',
  pillar: 'all',
  origin: 'all',
  runtime: 'all',
  sort: 'featured',
  search: '',
  stageIdx: 0,
  stageTimer: null,
  stagePaused: false,
  modalApp: null,
  modalTab: 'term',
  termTimers: []
};

const STAGE_ITEMS = [
  { slug: 'perambanservo', shot: 'assets/shots/perambanservo/01-home-dark.webp', tag: 'SERVO · RUST ELF', label: 'PerambanServo' },
  { slug: 'wordcraft', shot: 'assets/shots/wordcraft/01-report-dark-id.webp', tag: 'ARTCRAFT · DOCX', label: 'WordCraft' },
  { slug: 'lightcraft', shot: 'assets/shots/lightcraft/01-develop-dark-id.webp', tag: 'ARTCRAFT · RAW', label: 'LightCraft' },
  { slug: 'texturecraft', shot: 'assets/shots/texturecraft/01-kendi-dark-id.webp', tag: 'ARTCRAFT · 3D PBR', label: 'TextureCraft' },
  { slug: 'marbots', shot: 'assets/shots/marbots/01-chat-dark-id.webp', tag: 'AI TEAM · BLAZOR', label: 'Marbots' },
  { slug: 'napkin', shot: 'assets/shots/napkin/01-board-dark.webp', tag: 'HTML BOARD · BLOOD', label: 'Napkin Canvas' },
  { slug: 'filmcraft', shot: 'assets/shots/filmcraft/01-edit-dark-id.webp', tag: 'ARTCRAFT · VIDEO', label: 'FilmCraft' },
  { slug: 'balapnusantara', shot: 'assets/shots/balapnusantara/blender-3d-showcase.webp', tag: 'BLENDER 3D · SKIA', label: 'BalapNusantara 3D' },
  { slug: 'mlstudio', shot: 'assets/shots/mlstudio/01-main-dark-id.webp', tag: 'DATA SCIENTIST · 12 ML', label: 'MlStudio v2' },
  { slug: 'rlstudio', shot: 'assets/shots/rlstudio/01-cartpole-dark.webp', tag: 'RL STUDIO · 5 ENVS', label: 'RlStudio' },
  { slug: 'cybermaze3d', shot: 'assets/shots/cybermaze3d/01-3dmaze-dark-id.webp', tag: '3D RAYCASTER · WAVE 13', label: 'CyberMaze3D' },
  { slug: 'catur', shot: 'assets/shots/catur/01-opening-wood-dark.webp', tag: 'CHESS AI', label: 'Catur' },
  { slug: 'voiceboardaac', shot: 'assets/shots/voiceboardaac/01-main-dark-id.webp', tag: 'ACCESSIBILITY · AAC', label: 'VoiceBoardAAC' }
];

const BENTO_SLUGS = [
  { slug: 'perambanservo', cls: 'bento-hero', extraBadge: 'SERVO ENGINE' },
  { slug: 'mlstudio', cls: 'bento-side', extraBadge: '12 ML ALGOS' },
  { slug: 'rlstudio', cls: 'bento-side', extraBadge: 'RL STUDIO' },
  { slug: 'cybermaze3d', cls: 'bento-wide', extraBadge: '3D RAYCASTER' },
  { slug: 'balapnusantara', cls: 'bento-wide', extraBadge: 'BLENDER 3D' }
];

// The storytold ports. Their cards carry a short line of their own; the full text is in the dialog.
const ARTCRAFT_SLUGS = [
  { slug: 'texturecraft', cls: 'bento-wide', extraBadge: '3D · PBR', id: 'Lukis warna, kekasaran, logam, dan relief langsung di atas model 3D, dengan 93 material siap pakai.', en: 'Paint color, roughness, metal and relief straight onto a 3D model, with 93 ready materials.' },
  { slug: 'effectcraft', cls: 'bento-wide', extraBadge: 'MOTION', id: 'Motion graphics berlayer dengan 308 efek, 61 animasi siap pakai, kamera 3D, dan ekspor MP4.', en: 'Layered motion graphics with 308 effects, 61 ready animations, 3D cameras and MP4 export.' },
  { slug: 'wordcraft', cls: 'bento-third', extraBadge: 'DOCX', id: 'Pengolah kata dengan tampilan halaman sebenarnya: DOCX, ODT, RTF, PDF, dan Markdown.', en: 'A true-page word processor for DOCX, ODT, RTF, PDF and Markdown.' },
  { slug: 'gridcraft', cls: 'bento-third', extraBadge: 'XLSX', id: 'Spreadsheet dengan 400+ fungsi, grafik, dan skenario what-if.', en: 'A spreadsheet with 400+ functions, charts and what-if scenarios.' },
  { slug: 'deckcraft', cls: 'bento-third', extraBadge: 'PPTX', id: 'Slide, grafik, dan tabel yang tersimpan sebagai PPTX, lalu tayang layar penuh.', en: 'Slides, charts and tables saved as PPTX, then shown full screen.' },
  { slug: 'pdfcraft', cls: 'bento-third', extraBadge: 'PDF', id: 'Baca, stempel, beri catatan, putar, gabung, dan pisah PDF.', en: 'Read, stamp, annotate, rotate, merge and split PDFs.' },
  { slug: 'photocraft', cls: 'bento-third', extraBadge: 'PSD', id: 'Editor foto berlapis dengan mode campuran, filter, kuas, dan PSD.', en: 'A layered photo editor with blend modes, filters, brushes and PSD.' },
  { slug: 'lightcraft', cls: 'bento-third', extraBadge: 'RAW', id: 'Atur cahaya dan warna foto RAW tanpa mengubah berkas aslinya.', en: 'Shape light and color in RAW photos without touching the original.' },
  { slug: 'designcraft', cls: 'bento-third', extraBadge: 'DTP', id: 'Tata letak majalah, brosur, dan poster dengan PDF siap cetak.', en: 'Magazine, brochure and poster layout with press-ready PDF.' },
  { slug: 'figcraft', cls: 'bento-third', extraBadge: 'UI/UX', id: 'Rancang antarmuka dengan frame, komponen, dan Auto Layout.', en: 'Design interfaces with frames, components and Auto Layout.' },
  { slug: 'vectorcraft', cls: 'bento-third', extraBadge: 'SVG', id: 'Ilustrasi vektor dengan pena Bézier dan Pathfinder.', en: 'Vector illustration with a Bézier pen and Pathfinder.' },
  { slug: 'cadcraft', cls: 'bento-third', extraBadge: 'DWG', id: 'Gambar teknik 2D dengan baris perintah, titik tangkap, dan ukuran.', en: '2D drafting with a command line, snaps and dimensions.' },
  { slug: 'stencilcraft', cls: 'bento-third', extraBadge: 'G-CODE', id: 'Stensil, puzzle, dan pola potong dalam milimeter untuk mesin laser.', en: 'Stencils, puzzles and cutting patterns in millimetres for laser cutters.' },
  { slug: 'materialcraft', cls: 'bento-third', extraBadge: 'NODE', id: 'Rangkai lebih dari 500 node menjadi material PBR dan lihat hasilnya di model 3D.', en: 'Wire 500+ nodes into PBR materials and preview them on a 3D model.' },
  { slug: 'filmcraft', cls: 'bento-third', extraBadge: 'VIDEO', id: 'Potong, susun, warnai, dan beri judul pada linimasa multi-trek.', en: 'Cut, arrange, grade and title on a multitrack timeline.' },
  { slug: 'anicraft', cls: 'bento-third', extraBadge: '2D', id: 'Animasi 2D dengan kunci, tween, bayangan frame, dan suara.', en: '2D animation with keyframes, tweens, onion skin and sound.' },
  { slug: 'soundcraft', cls: 'bento-third', extraBadge: 'MIDI', id: 'Musik multitrek dengan mixer, piano roll, serta ekspor WAV dan MIDI.', en: 'Multitrack music with a mixer, a piano roll, and WAV and MIDI export.' }
];

// Wave 16: agents that work in the system, and the tools they use.
const AGENT_SLUGS = [
  { slug: 'marbots', cls: 'bento-wide', extraBadge: 'AI TEAM', id: 'Beri satu tujuan. Boss Man membagi tugas ke tim bot, meninjau hasilnya, lalu melapor; semuanya tampil di Peramban.', en: 'Set one goal. Boss Man shares the work out to a team of bots, reviews it and reports, all in the browser.' },
  { slug: 'dotcode', cls: 'bento-wide', extraBadge: 'CODING AGENT', id: 'Agen koding buatan Indonesia yang menulis, membangun, dan menguji program C# di perangkat ini.', en: 'A coding agent made in Indonesia that writes, builds and tests C# programs on this device.' },
  { slug: 'ocb', cls: 'bento-third', extraBadge: 'BLOOD', id: 'Agen koding untuk Konsol dengan model pilihan Anda, subagen, dan MCP.', en: 'A terminal coding agent with the model you choose, subagents and MCP.' },
  { slug: 'napkin', cls: 'bento-third', extraBadge: 'HTML', id: 'Semua desain HTML Anda di satu papan, untuk Anda dan agen koding.', en: 'All your HTML designs on one board, for you and for coding agents.' },
  { slug: 'fcb', cls: 'bento-third', extraBadge: 'MARKDOWN', id: 'Halaman web, seluruh situs, dan dokumen menjadi Markdown bersih.', en: 'Web pages, whole sites and documents become clean Markdown.' }
];

const TERM_SLUGS = ['perambanservo', 'wordcraft', 'lightcraft', 'texturecraft', 'dotcode', 'fcb', 'mlstudio', 'rlstudio', 'cybermaze3d', 'balapnusantara', 'voiceboardaac'];

const $ = (sel) => document.querySelector(sel);
const $$ = (sel) => Array.from(document.querySelectorAll(sel));

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function getAppDesc(app) {
  const raw = state.lang === 'en' ? (app.descEn || app.descId || app.summary) : (app.descId || app.descEn || app.summary);
  if (!raw) return '';
  if (app.descId === app.descEn && raw.includes(' / ')) {
    const parts = raw.split(' / ');
    return state.lang === 'en' ? parts.slice(1).join(' / ').trim() : parts[0].trim();
  }
  return raw;
}

function getCatLabel(app) {
  const base = app.categoryLabel?.[state.lang] || app.category;
  return app.subCategory ? `${base} · ${app.subCategory}` : base;
}

function getAppIcon(app) {
  if (app.icon) return `<img src="${esc(app.icon)}" alt="${esc(app.name)}" loading="lazy" />`;
  return `<div style="width:100%;height:100%;display:grid;place-items:center;font-family:'Space Grotesk',sans-serif;font-weight:800;font-size:16px;color:var(--emerald);background:var(--emerald-soft)">${esc(app.name.slice(0, 2).toUpperCase())}</div>`;
}

function showToast(msg) {
  const toast = $('#toast');
  if (!toast) return;
  toast.textContent = msg;
  toast.classList.add('show');
  clearTimeout(toast._t);
  toast._t = setTimeout(() => toast.classList.remove('show'), 2200);
}

async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
  } catch {
    const ta = document.createElement('textarea');
    ta.value = text;
    ta.style.position = 'fixed';
    ta.style.opacity = '0';
    document.body.appendChild(ta);
    ta.select();
    document.execCommand('copy');
    ta.remove();
  }
  showToast(I18N[state.lang].btn_copied);
}

/* ==========================================================================
   Theme, Language & Mobile Drawer Controls
   ========================================================================== */
function applyTheme(theme) {
  state.theme = theme === 'light' ? 'light' : 'dark';
  document.documentElement.dataset.theme = state.theme;
  localStorage.setItem('bz_theme', state.theme);
  window.dispatchEvent(new CustomEvent('buitenzorg-theme', { detail: { theme: state.theme } }));
}

function applyI18n() {
  const dict = I18N[state.lang];
  document.documentElement.lang = state.lang;
  const badge = $('#langBadge');
  if (badge) badge.textContent = state.lang.toUpperCase();

  $$('[data-i18n]').forEach((el) => {
    const k = el.dataset.i18n;
    if (typeof dict[k] === 'string') el.textContent = dict[k];
  });

  const searchInput = $('#searchInput');
  if (searchInput) searchInput.placeholder = dict.search_ph;

  if (state.catalog) {
    renderFlagshipBento();
    renderCategoryPills();
    renderCatalog();
    if (state.modalApp) renderModalContent();
  }
}

function setupControls() {
  applyTheme(state.theme);

  $('#themeToggle')?.addEventListener('click', () => {
    applyTheme(state.theme === 'dark' ? 'light' : 'dark');
  });

  $('#langToggle')?.addEventListener('click', () => {
    state.lang = state.lang === 'id' ? 'en' : 'id';
    localStorage.setItem('bz_lang', state.lang);
    applyI18n();
  });

  // Mobile Drawer
  const menuBtn = $('#menuToggle');
  const drawer = $('#mobileDrawer');
  const setDrawer = (open) => {
    menuBtn?.classList.toggle('open', open);
    menuBtn?.setAttribute('aria-expanded', String(open));
    drawer?.classList.toggle('open', open);
    drawer?.setAttribute('aria-hidden', String(!open));
    document.body.style.overflow = open ? 'hidden' : '';
  };
  menuBtn?.addEventListener('click', () => setDrawer(!drawer?.classList.contains('open')));
  $$('.drawer-link').forEach((a) => a.addEventListener('click', () => setDrawer(false)));

  // Static copy buttons (Install Guide & App Browser)
  $$('.copy-code-btn').forEach((btn) => {
    btn.addEventListener('click', () => copyText(btn.dataset.copy || ''));
  });

  // Keyboard shortcuts ('/' to search, 'Escape' to close overlays)
  window.addEventListener('keydown', (e) => {
    if (e.key === '/' && document.activeElement?.tagName !== 'INPUT' && document.activeElement?.tagName !== 'TEXTAREA') {
      e.preventDefault();
      $('#searchInput')?.focus();
      $('#catalog')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    } else if (e.key === 'Escape') {
      if ($('#lightbox')?.classList.contains('open')) closeLightbox();
      else if ($('#detailModal')?.classList.contains('open')) closeModal();
      else if (drawer?.classList.contains('open')) setDrawer(false);
    }
  });
}

/* ==========================================================================
   3D Hero Floating Perspective Stage
   ========================================================================== */
function setupHeroStage() {
  const stage = $('#heroStage3d');
  const switcher = $('#stageSwitcher');
  if (!stage || !switcher) return;

  switcher.innerHTML = STAGE_ITEMS.map((item, idx) =>
    `<button type="button" class="stage-pill${idx === 0 ? ' active' : ''}" data-idx="${idx}">${esc(item.label)}</button>`
  ).join('');

  function showStage(idx) {
    state.stageIdx = idx % STAGE_ITEMS.length;
    const item = STAGE_ITEMS[state.stageIdx];
    const app = state.apps.find((a) => a.slug === item.slug);
    const img = $('#stageImg');
    const title = $('#stageTitle');
    const badge = $('#stageBadge');
    const cmd = $('#stageCmd');
    const ms = $('#stageMilestone');

    if (img) {
      const targetShot = item.shot || app?.screenshots?.[0] || 'assets/shots/perambanservo/01-home-dark.webp';
      img.style.opacity = '0.25';
      setTimeout(() => {
        img.onerror = () => {
          img.onerror = null;
          if (app?.screenshots?.[0] && img.src !== app.screenshots[0]) img.src = app.screenshots[0];
        };
        img.src = targetShot;
        img.alt = `${app?.name || item.label} — Buitenzorg OS Preview`;
        img.style.opacity = '1';
      }, 140);
    }
    if (title) title.textContent = `${app?.name || item.label} v${app?.version || '1.0.0'} — QEMU Live`;
    if (badge) badge.textContent = item.tag;
    if (cmd) cmd.textContent = app?.installCmd || `bz install ${item.slug}`;
    if (ms) ms.textContent = `${app?.selftest || 'OK'} · QEMU`;

    switcher.querySelectorAll('.stage-pill').forEach((btn, i) => {
      btn.classList.toggle('active', i === state.stageIdx);
    });
  }

  switcher.addEventListener('click', (e) => {
    const btn = e.target.closest('.stage-pill');
    if (!btn) return;
    showStage(Number(btn.dataset.idx));
  });

  $('#stageCopyBtn')?.addEventListener('click', () => {
    copyText($('#stageCmd')?.textContent || 'bz install perambanservo');
  });

  $('.stage-screen')?.addEventListener('click', () => {
    const item = STAGE_ITEMS[state.stageIdx];
    const app = state.apps.find((a) => a.slug === item.slug);
    if (app) openModal(app);
  });

  // Smooth desktop 3D tilt & specular light
  stage.addEventListener('pointermove', (e) => {
    if (window.innerWidth <= 768) return;
    const rect = stage.getBoundingClientRect();
    const px = (e.clientX - rect.left) / rect.width;
    const py = (e.clientY - rect.top) / rect.height;
    const rotY = (px - 0.5) * 14;
    const rotX = (0.5 - py) * 11;
    stage.style.transform = `rotateX(${rotX.toFixed(2)}deg) rotateY(${rotY.toFixed(2)}deg)`;
    stage.style.setProperty('--gx', `${(px * 100).toFixed(1)}%`);
    stage.style.setProperty('--gy', `${(py * 100).toFixed(1)}%`);
  });

  stage.addEventListener('pointerenter', () => { state.stagePaused = true; });
  stage.addEventListener('pointerleave', () => {
    state.stagePaused = false;
    stage.style.transform = 'rotateX(0deg) rotateY(0deg)';
  });

  showStage(0);
  clearInterval(state.stageTimer);
  state.stageTimer = setInterval(() => {
    if (!state.stagePaused && !document.hidden) showStage(state.stageIdx + 1);
  }, 6500);
}

/* ==========================================================================
   Asymmetrical Flagship Bento Showcase
   ========================================================================== */
function renderFlagshipBento() {
  if (!state.apps.length) return;
  const flagship = $('#flagshipBento');
  const artcraft = $('#artcraftBento');
  if (flagship) flagship.innerHTML = bentoCards(BENTO_SLUGS);
  if (artcraft) artcraft.innerHTML = bentoCards(ARTCRAFT_SLUGS);
  const agents = $('#agentsBento');
  if (agents) agents.innerHTML = bentoCards(AGENT_SLUGS);
}

function bentoCards(items) {
  const dict = I18N[state.lang];

  return items.map(({ slug, cls, extraBadge, ...text }, idx) => {
    const app = state.apps.find((a) => a.slug === slug);
    if (!app) return '';
    const shot = slug === 'balapnusantara' && app.model3d
      ? app.model3d
      : ((state.lang === 'en' && app.screenshots?.find((p) => /-en\.\w+$/.test(p))) || app.screenshots?.[0] || app.marketingId);
    const badgeCls = extraBadge.includes('3D') ? 'badge-gold' : (app.runtimeKey === 'rust' ? '' : 'badge-cyan');
    return `
      <article class="bezel-shell ${cls} reveal in" style="--delay:${Math.min(idx, 6) * 70}ms">
        <div class="bezel-core bento-card-inner" data-open-slug="${esc(app.slug)}">
          <div class="bento-head">
            <div class="app-id-row">
              <div class="app-icon">${getAppIcon(app)}</div>
              <div style="min-width:0">
                <h3 class="app-title">${esc(app.name)}</h3>
                <div class="app-meta mono">v${esc(app.version)} · ${esc(app.pkgSize)} · ${esc(app.selftest)}</div>
              </div>
            </div>
            <span class="badge-pill ${badgeCls}">${esc(extraBadge)}</span>
          </div>
          <div class="bento-shot">
            <img src="${esc(shot)}" alt="${esc(app.name)}" loading="lazy" />
          </div>
          ${cls === 'bento-hero' && app.screenshots?.[1] ? `<div class="bento-shot bento-shot-fill"><img src="${esc(app.screenshots[1])}" alt="${esc(app.name)}" loading="lazy" /></div>` : ''}
          <p class="bento-desc">${esc(text[state.lang] || getAppDesc(app))}</p>
          <div class="bento-foot">
            <span class="mono" style="font-size:11.5px;color:var(--emerald)">$ ${esc(app.installCmd)}</span>
            <div style="display:flex;gap:8px">
              <a class="btn-dl" style="padding:0 14px;flex:none" href="${esc(app.downloadUrl)}" download="${esc(app.pkgFile)}" data-stop-modal="1">
                ${esc(dict.btn_dl_pkg)}
              </a>
              <button type="button" class="btn-info" data-open-slug="${esc(app.slug)}">${esc(dict.btn_detail)}</button>
            </div>
          </div>
        </div>
      </article>
    `;
  }).join('');
}

/* ==========================================================================
   Category Pills, Search, Faceted Filters & 3D Tilt Product Grid
   ========================================================================== */
function renderCategoryPills() {
  const wrap = $('#categoryPills');
  if (!wrap || !state.catalog) return;
  const dict = I18N[state.lang];

  const pills = [
    `<button type="button" class="cat-pill${state.category === 'all' ? ' active' : ''}" data-cat="all" role="tab">
      <span>${esc(dict.all_cat)}</span><span class="cnt">${state.apps.length}</span>
    </button>`
  ];

  const sortedCats = [...state.catalog.categories].sort((a, b) => b.count - a.count || a.key.localeCompare(b.key));
  for (const cat of sortedCats) {
    const label = cat.label?.[state.lang] || cat.key;
    pills.push(`
      <button type="button" class="cat-pill${state.category === cat.key ? ' active' : ''}" data-cat="${esc(cat.key)}" role="tab">
        <span>${esc(label)}</span><span class="cnt">${cat.count}</span>
      </button>
    `);
  }
  wrap.innerHTML = pills.join('');
}

function getFilteredApps() {
  const q = state.search.trim().toLowerCase();
  const filtered = state.apps.filter((app) => {
    if (state.category !== 'all' && app.category !== state.category) return false;
    if (state.pillar !== 'all' && app.pillar !== state.pillar) return false;
    if (state.origin !== 'all' && app.origin !== state.origin) return false;
    if (state.runtime !== 'all' && app.runtimeKey !== state.runtime) return false;
    if (q) {
      const hay = [
        app.name, app.slug, app.id, app.category, app.subCategory,
        app.categoryLabel?.id, app.categoryLabel?.en,
        app.descId, app.descEn, app.summary,
        app.runtime, app.installCmd, app.author
      ].join(' ').toLowerCase();
      if (!hay.includes(q)) return false;
    }
    return true;
  });

  switch (state.sort) {
    case 'name_asc':
      filtered.sort((a, b) => a.name.localeCompare(b.name));
      break;
    case 'name_desc':
      filtered.sort((a, b) => b.name.localeCompare(a.name));
      break;
    case 'size_asc':
      filtered.sort((a, b) => (a.pkgBytes || 0) - (b.pkgBytes || 0));
      break;
    case 'size_desc':
      filtered.sort((a, b) => (b.pkgBytes || 0) - (a.pkgBytes || 0));
      break;
    case 'category':
      filtered.sort((a, b) => getCatLabel(a).localeCompare(getCatLabel(b)) || a.name.localeCompare(b.name));
      break;
    default:
      filtered.sort((a, b) => (a.featuredRank - b.featuredRank) || a.name.localeCompare(b.name));
  }
  return filtered;
}

function renderCatalog() {
  const grid = $('#catalogGrid');
  const countEl = $('#resultsCount');
  const resetBtn = $('#resetFiltersBtn');
  const empty = $('#emptyState');
  if (!grid || !state.catalog) return;

  const dict = I18N[state.lang];
  const list = getFilteredApps();
  const hasFilter = state.category !== 'all' || state.pillar !== 'all' || state.origin !== 'all' || state.runtime !== 'all' || state.search.trim() !== '';

  if (countEl) countEl.textContent = dict.showing(list.length, state.apps.length, state.catalog.stats.totalPkgHuman);
  if (resetBtn) resetBtn.hidden = !hasFilter;
  if (empty) empty.hidden = list.length > 0;

  grid.innerHTML = list.map((app) => {
    const thumb = app.screenshots?.[0] || app.marketingId || 'assets/shots/perambanservo/01-home-dark.webp';
    const isDesktop = !app.pkgFile;
    const rtBadge = app.runtimeKey === 'rust'
      ? 'RUST ELF'
      : app.runtimeKey === 'blood' ? 'BLOOD ELF'
      : (app.model3d ? '3D BLENDER' : (isDesktop ? 'DESKTOP PC' : app.selftest || 'QEMU OK'));
    const pillarLabel = dict[`pillar_${app.pillar}`] || app.pillar;
    const dlBtn = isDesktop
      ? `<a class="btn-dl" href="${esc(app.sourceUrl)}" target="_blank" rel="noopener">${esc(dict.btn_open_repo)} ↗</a>`
      : `<a class="btn-dl" href="${esc(app.downloadUrl)}" download="${esc(app.pkgFile)}">
          <svg class="ico-sm" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v12m0 0l-4-4m4 4l4-4M4 20h16"/></svg>
          <span>${esc(dict.btn_dl_pkg)}</span>
        </a>`;

    return `
      <article class="bezel-shell app-card-shell" data-tilt-card="1">
        <div class="bezel-core app-card-core">
          <div class="card-glare"></div>
          <div class="card-preview" data-open-slug="${esc(app.slug)}">
            <img src="${esc(thumb)}" alt="${esc(app.name)} preview" loading="lazy" />
            <div class="card-preview-badges">
              <span class="preview-chip">${esc(getCatLabel(app))}</span>
              <span class="preview-chip mono" style="color:${app.model3d ? '#fbbf24' : '#6ee7b7'}">${esc(rtBadge)}</span>
            </div>
          </div>

          <div class="card-body">
            <div class="app-id-row">
              <div class="app-icon">${getAppIcon(app)}</div>
              <div style="min-width:0">
                <h3 class="app-title" style="font-size:17px">${esc(app.name)}</h3>
                <div class="app-meta mono">v${esc(app.version)} · ${esc(app.pkgSize)}</div>
              </div>
            </div>

            <p class="card-desc">${esc(getAppDesc(app))}</p>

            <div class="card-tags">
              <span class="micro-tag">${esc(pillarLabel)}</span>
              <span class="micro-tag">${esc(app.origin === 'port' ? dict.origin_port : dict.origin_original)}</span>
              <span class="micro-tag mono">${esc((app.languages || ['id', 'en']).join('·').toUpperCase())}</span>
            </div>

            <div class="card-cmd mono">
              <span title="${esc(app.installCmd)}">$ ${esc(app.installCmd)}</span>
              <button type="button" data-copy-cmd="${esc(app.installCmd)}">Copy</button>
            </div>

            <div class="card-actions">
              ${dlBtn}
              <button type="button" class="btn-info" data-open-slug="${esc(app.slug)}">${esc(dict.btn_detail)}</button>
            </div>
          </div>
        </div>
      </article>
    `;
  }).join('');

  bindCard3DTilt();
}

function bindCard3DTilt() {
  if (window.innerWidth <= 768 || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  $$('[data-tilt-card="1"]').forEach((card) => {
    card.addEventListener('pointermove', (e) => {
      if (window.innerWidth <= 768) return;
      const r = card.getBoundingClientRect();
      const px = (e.clientX - r.left) / r.width;
      const py = (e.clientY - r.top) / r.height;
      const rx = (0.5 - py) * 9.5;
      const ry = (px - 0.5) * 11;
      card.style.transform = `perspective(950px) rotateX(${rx.toFixed(2)}deg) rotateY(${ry.toFixed(2)}deg) translateY(-4px)`;
      card.style.setProperty('--mx', `${(px * 100).toFixed(1)}%`);
      card.style.setProperty('--my', `${(py * 100).toFixed(1)}%`);
    });
    card.addEventListener('pointerleave', () => {
      card.style.transform = '';
    });
  });
}

function resetFilters() {
  state.category = 'all';
  state.pillar = 'all';
  state.origin = 'all';
  state.runtime = 'all';
  state.sort = 'featured';
  state.search = '';
  if ($('#searchInput')) $('#searchInput').value = '';
  if ($('#pillarFilter')) $('#pillarFilter').value = 'all';
  if ($('#originFilter')) $('#originFilter').value = 'all';
  if ($('#runtimeFilter')) $('#runtimeFilter').value = 'all';
  if ($('#sortSelect')) $('#sortSelect').value = 'featured';
  renderCategoryPills();
  renderCatalog();
}

function setupCatalogFilters() {
  $('#searchInput')?.addEventListener('input', (e) => {
    state.search = e.target.value;
    renderCatalog();
  });
  $('#pillarFilter')?.addEventListener('change', (e) => {
    state.pillar = e.target.value;
    renderCatalog();
  });
  $('#originFilter')?.addEventListener('change', (e) => {
    state.origin = e.target.value;
    renderCatalog();
  });
  $('#runtimeFilter')?.addEventListener('change', (e) => {
    state.runtime = e.target.value;
    renderCatalog();
  });
  $('#sortSelect')?.addEventListener('change', (e) => {
    state.sort = e.target.value;
    renderCatalog();
  });

  $('#categoryPills')?.addEventListener('click', (e) => {
    const btn = e.target.closest('.cat-pill');
    if (!btn) return;
    state.category = btn.dataset.cat;
    renderCategoryPills();
    renderCatalog();
  });

  $('#resetFiltersBtn')?.addEventListener('click', resetFilters);
  $('#emptyResetBtn')?.addEventListener('click', resetFilters);

  // Delegated click handlers for cards & flagship bento
  document.addEventListener('click', (e) => {
    const copyBtn = e.target.closest('[data-copy-cmd]');
    if (copyBtn) {
      e.stopPropagation();
      copyText(copyBtn.dataset.copyCmd);
      return;
    }
    if (e.target.closest('[data-stop-modal]')) return;
    const openEl = e.target.closest('[data-open-slug]');
    if (openEl) {
      const app = state.apps.find((a) => a.slug === openEl.dataset.openSlug);
      if (app) openModal(app);
    }
  });

  $('#openAppBrowserModal')?.addEventListener('click', () => {
    const ab = state.apps.find((a) => a.slug === 'app-browser');
    if (ab) openModal(ab);
  });
}

/* ==========================================================================
   Product Detail, Screenshot/Marketing/3D Gallery, Download & Install Modal
   ========================================================================== */
function openModal(app) {
  state.modalApp = app;
  state.modalTab = 'term';
  renderModalContent();
  const modal = $('#detailModal');
  modal?.classList.add('open');
  modal?.setAttribute('aria-hidden', 'false');
  document.body.style.overflow = 'hidden';
}

function closeModal() {
  const modal = $('#detailModal');
  modal?.classList.remove('open');
  modal?.setAttribute('aria-hidden', 'true');
  document.body.style.overflow = '';
  state.modalApp = null;
}

function openLightbox(src) {
  const lb = $('#lightbox');
  const img = $('#lightboxImg');
  if (!lb || !img) return;
  img.src = src;
  lb.classList.add('open');
  lb.setAttribute('aria-hidden', 'false');
}

function closeLightbox() {
  const lb = $('#lightbox');
  lb?.classList.remove('open');
  lb?.setAttribute('aria-hidden', 'true');
}

function renderModalContent() {
  const app = state.modalApp;
  const body = $('#modalBody');
  if (!app || !body) return;
  const dict = I18N[state.lang];
  const isDesktop = !app.pkgFile;

  // Build gallery list: screenshots + preferred marketing banner + alternate marketing banner
  const media = [...(app.screenshots || [])];
  const mktPrimary = state.lang === 'en' ? app.marketingEn : app.marketingId;
  const mktAlt = state.lang === 'en' ? app.marketingId : app.marketingEn;
  if (mktPrimary && !media.includes(mktPrimary)) media.push(mktPrimary);
  if (mktAlt && !media.includes(mktAlt)) media.push(mktAlt);
  const firstImg = media[0] || '';

  const installPanel = isDesktop
    ? `
      <div class="code-box">
        <pre class="mono">git clone https://github.com/DotNetVibeCoderz/Vibe_OS.git
cd Vibe_OS/Buitenzorg-Apps
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj</pre>
        <button class="copy-code-btn" type="button" data-copy-cmd="dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj">Copy</button>
      </div>`
    : renderInstallTabPanel(app, state.modalTab);

  body.innerHTML = `
    <div class="modal-top">
      <div class="app-id-row">
        <div class="app-icon" style="width:58px;height:58px;border-radius:16px">${getAppIcon(app)}</div>
        <div>
          <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap">
            <h2 class="app-title" style="font-size:26px">${esc(app.name)}</h2>
            <span class="badge-pill">${esc(getCatLabel(app))}</span>
            ${app.model3d ? '<span class="badge-pill badge-gold">BLENDER 3D</span>' : ''}
            ${app.runtimeKey === 'rust' ? '<span class="badge-pill badge-cyan">RUST ELF</span>' : ''}
            ${app.runtimeKey === 'blood' ? '<span class="badge-pill badge-cyan">BLOOD ELF</span>' : ''}
          </div>
          <div class="app-meta mono" style="margin-top:4px">${esc(app.id)} · v${esc(app.version)} · ${esc(app.selftest)}</div>
        </div>
      </div>

      <div style="display:flex;flex-wrap:wrap;gap:8px">
        ${isDesktop
          ? `<a href="${esc(app.sourceUrl)}" target="_blank" rel="noopener" class="cta-primary">
              <span>${esc(dict.btn_open_repo)}</span>
              <span class="cta-icon-circle">↗</span>
            </a>`
          : `<a href="${esc(app.downloadUrl)}" download="${esc(app.pkgFile)}" class="cta-primary">
              <span>${esc(dict.btn_dl_pkg)} (${esc(app.pkgSize)})</span>
              <span class="cta-icon-circle">↓</span>
            </a>
            <a href="${esc(app.shaUrl)}" download="${esc(app.pkgFile)}.sha256" class="cta-secondary">${esc(dict.modal_dl_sha)}</a>`
        }
        <a href="${esc(app.sourceUrl)}" target="_blank" rel="noopener" class="cta-secondary">${esc(dict.modal_source)}</a>
        <a href="${esc(app.docsUrl)}" target="_blank" rel="noopener" class="cta-secondary">${esc(dict.modal_docs)}</a>
      </div>
    </div>

    <p style="font-size:14.5px;color:var(--ink-2)">${esc(getAppDesc(app))}</p>

    ${firstImg ? `
      <div>
        <div class="modal-gallery-main" id="modalMainImgWrap" title="${esc(dict.modal_zoom_hint)}">
          <img id="modalMainImg" src="${esc(firstImg)}" alt="${esc(app.name)} screenshot" />
        </div>
        ${media.length > 1 ? `
          <div class="modal-thumbs" style="margin-top:10px">
            ${media.map((src, i) => `
              <button type="button" class="modal-thumb${i === 0 ? ' active' : ''}" data-thumb="${esc(src)}">
                <img src="${esc(src)}" alt="Preview ${i + 1}" loading="lazy" />
              </button>
            `).join('')}
          </div>
        ` : ''}
      </div>
    ` : ''}

    <div class="modal-grid">
      <div>
        <h3 style="font-family:'Space Grotesk',sans-serif;font-size:17px;margin-bottom:10px">${esc(isDesktop ? dict.modal_pc_title : dict.modal_install_title)}</h3>
        ${!isDesktop ? `
          <div class="tab-strip">
            <button type="button" class="tab-btn${state.modalTab === 'term' ? ' active' : ''}" data-inst-tab="term">${esc(dict.modal_tab_term)}</button>
            <button type="button" class="tab-btn${state.modalTab === 'gui' ? ' active' : ''}" data-inst-tab="gui">${esc(dict.modal_tab_gui)}</button>
            <button type="button" class="tab-btn${state.modalTab === 'repo' ? ' active' : ''}" data-inst-tab="repo">${esc(dict.modal_tab_repo)}</button>
          </div>
        ` : ''}
        <div id="modalInstallBox">${installPanel}</div>

        ${app.sha256 ? `
          <div style="margin-top:12px">
            <div class="spec-k" style="margin-bottom:5px">SHA-256 CHECKSUM</div>
            <div class="sha-box mono">
              <span>${esc(app.sha256)}</span>
              <button type="button" class="mini-copy" data-copy-cmd="${esc(app.sha256)}">Copy</button>
            </div>
          </div>
        ` : ''}
      </div>

      <div>
        <h3 style="font-family:'Space Grotesk',sans-serif;font-size:17px;margin-bottom:10px">${esc(dict.modal_specs)}</h3>
        <div class="spec-list">
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_id)}</div><div class="spec-v mono">${esc(app.id)}</div></div>
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_ver)}</div><div class="spec-v mono">v${esc(app.version)}</div></div>
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_size)}</div><div class="spec-v mono">${esc(app.pkgSize)}</div></div>
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_qemu)}</div><div class="spec-v mono" style="color:var(--emerald)">${esc(app.selftest)}</div></div>
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_rt)}</div><div class="spec-v">${esc(app.runtime)}</div></div>
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_arch)}</div><div class="spec-v">${esc(app.arch)}</div></div>
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_lang)}</div><div class="spec-v">Bahasa Indonesia · English</div></div>
          <div class="spec-item"><div class="spec-k">${esc(dict.spec_lic)}</div><div class="spec-v">${esc(app.license)}</div></div>
        </div>
      </div>
    </div>
  `;

  // Bind gallery thumb switches & lightbox zoom
  body.querySelectorAll('[data-thumb]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const mainImg = $('#modalMainImg');
      if (mainImg) mainImg.src = btn.dataset.thumb;
      body.querySelectorAll('[data-thumb]').forEach((b) => b.classList.toggle('active', b === btn));
    });
  });

  $('#modalMainImgWrap')?.addEventListener('click', () => {
    const src = $('#modalMainImg')?.src;
    if (src) openLightbox(src);
  });

  // Bind install tab switches
  body.querySelectorAll('[data-inst-tab]').forEach((btn) => {
    btn.addEventListener('click', () => {
      state.modalTab = btn.dataset.instTab;
      body.querySelectorAll('[data-inst-tab]').forEach((b) => b.classList.toggle('active', b === btn));
      const box = $('#modalInstallBox');
      if (box) box.innerHTML = renderInstallTabPanel(app, state.modalTab);
    });
  });
}

function renderInstallTabPanel(app, tab) {
  const dict = I18N[state.lang];
  if (tab === 'gui') {
    const steps = dict.modal_gui_steps(app.pkgFile, app.name);
    return `<ul class="clean-list" style="background:var(--core-2);padding:14px 16px;border-radius:14px;border:1px solid var(--shell-ring)">
      ${steps.map((s) => `<li>${s}</li>`).join('')}
    </ul>`;
  }
  if (tab === 'repo') {
    const cmd = `bz repo http://10.0.2.2:8095\nbz update\n${app.installCmd}\n${app.runCmd}`;
    return `<div class="code-box">
      <pre class="mono">${esc(cmd)}</pre>
      <button class="copy-code-btn" type="button" data-copy-cmd="${esc(cmd)}">Copy</button>
    </div>`;
  }
  const fatName = `${app.slug.slice(0, 8).toUpperCase()}.BZP`;
  const cmd = `# Dari repo aktif:\n${app.installCmd}\n# Atau dari berkas lokal /disk:\nbz install /disk/${fatName}\n${app.runCmd}`;
  return `<div class="code-box">
    <pre class="mono">${esc(cmd)}</pre>
    <button class="copy-code-btn" type="button" data-copy-cmd="${esc(app.installCmd + '\n' + app.runCmd)}">Copy</button>
  </div>`;
}

function setupModalEvents() {
  $('#modalClose')?.addEventListener('click', closeModal);
  $('#detailModal')?.addEventListener('click', (e) => {
    if (e.target.id === 'detailModal') closeModal();
  });
  $('#lightboxClose')?.addEventListener('click', closeLightbox);
  $('#lightbox')?.addEventListener('click', (e) => {
    if (e.target.id === 'lightbox') closeLightbox();
  });
}

/* ==========================================================================
   Interactive Buitenzorg MKonsol Terminal Simulator
   ========================================================================== */
function setupTerminalSimulator() {
  const picks = $('#termPicks');
  const body = $('#termBody');
  if (!picks || !body) return;

  const apps = TERM_SLUGS.map((s) => state.apps.find((a) => a.slug === s)).filter(Boolean);
  picks.innerHTML = apps.map((a, i) =>
    `<button type="button" class="term-pick${i === 0 ? ' active' : ''}" data-term-slug="${esc(a.slug)}">${esc(a.name)}</button>`
  ).join('');

  function playInstall(app) {
    state.termTimers.forEach((t) => clearTimeout(t));
    state.termTimers = [];
    body.innerHTML = '';

    const shortSha = (app.sha256 || '').slice(0, 24) + '...';
    const lines = [
      `<span class="t-prompt">buitenzorg@os:/disk$</span> ${esc(app.installCmd)}`,
      `<span class="t-dim">[bzpkg] Fetching ${esc(app.pkgFile)} (${esc(app.pkgSize)})...</span>`,
      `<span class="t-dim">[bzpkg] Header BZPK v1 · ID=${esc(app.id)} · v${esc(app.version)}</span>`,
      `<span class="t-gold">[sha256] Verified ${esc(shortSha)} ✓</span>`,
      `<span class="t-dim">[fs] Extracting to /disk/apps/${esc(app.slug)}/ &amp; registering Start Menu...</span>`,
      `<span class="t-ok">✓ Installed ${esc(app.name)} (${esc(app.runtime)})</span>`,
      `<span class="t-prompt">buitenzorg@os:/disk$</span> ${esc(app.runCmd)} --selftest`,
      `<span class="t-ok">MILESTONE: ${esc(app.slug.toUpperCase())} OK (${esc(app.selftest)})</span>`
    ];

    lines.forEach((html, idx) => {
      const id = setTimeout(() => {
        const div = document.createElement('div');
        div.innerHTML = html;
        body.appendChild(div);
      }, idx * 210);
      state.termTimers.push(id);
    });
  }

  picks.addEventListener('click', (e) => {
    const btn = e.target.closest('.term-pick');
    if (!btn) return;
    const app = apps.find((a) => a.slug === btn.dataset.termSlug);
    if (!app) return;
    picks.querySelectorAll('.term-pick').forEach((b) => b.classList.toggle('active', b === btn));
    playInstall(app);
  });

  if (apps[0]) playInstall(apps[0]);
}

/* ==========================================================================
   Scroll Reveal (IntersectionObserver — GPU Transform + Opacity Only)
   ========================================================================== */
function setupReveals() {
  const els = $$('.reveal');
  const revealVisible = () => {
    const vh = window.innerHeight || 900;
    els.forEach((el) => {
      const r = el.getBoundingClientRect();
      if (r.top < vh * 1.1 && r.bottom > -80) el.classList.add('in');
    });
  };

  if (!('IntersectionObserver' in window)) {
    els.forEach((el) => el.classList.add('in'));
    return;
  }

  const io = new IntersectionObserver((entries) => {
    entries.forEach((entry) => {
      if (entry.isIntersecting) {
        entry.target.classList.add('in');
        io.unobserve(entry.target);
      }
    });
  }, { threshold: 0.02, rootMargin: '80px 0px 80px 0px' });

  els.forEach((el) => io.observe(el));
  revealVisible();
  window.addEventListener('hashchange', () => setTimeout(revealVisible, 60));
  // Guarantee deep-linked or fast-jumped sections never stay hidden
  setTimeout(revealVisible, 350);
}

/* ==========================================================================
   Bootstrap
   ========================================================================== */
async function init() {
  setupControls();
  setupModalEvents();
  setupCatalogFilters();
  setupReveals();

  try {
    const res = await fetch('./data/catalog.json', { cache: 'no-cache' });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    state.catalog = await res.json();
    state.apps = state.catalog.apps || [];

    if ($('#statApps')) $('#statApps').textContent = String(state.catalog.stats.osApps);
    if ($('#statCats')) $('#statCats').textContent = String(state.catalog.stats.categories);

    applyI18n();
    setupHeroStage();
    setupTerminalSimulator();

    // If opened with a section hash (#catalog, #install-guide, etc.), re-align after dynamic content renders
    if (window.location.hash && window.location.hash.length > 1) {
      const anchor = document.querySelector(window.location.hash);
      if (anchor) {
        anchor.scrollIntoView({ behavior: 'instant', block: 'start' });
        $$('.reveal').forEach((el) => {
          const r = el.getBoundingClientRect();
          if (r.top < window.innerHeight * 1.15 && r.bottom > -120) el.classList.add('in');
        });
      }
    }

    // Support direct product deep link: ?app=perambanservo
    const params = new URLSearchParams(window.location.search);
    const deepSlug = params.get('app');
    if (deepSlug) {
      const target = state.apps.find((a) => a.slug === deepSlug.toLowerCase());
      if (target) openModal(target);
    }
  } catch (err) {
    console.error('Failed to load catalog:', err);
    const grid = $('#catalogGrid');
    if (grid) {
      grid.innerHTML = `<div class="bezel-shell" style="grid-column:1/-1"><div class="bezel-core empty-core"><p class="mono">Failed to load data/catalog.json (${esc(err.message)})</p></div></div>`;
    }
  }
}

init();
