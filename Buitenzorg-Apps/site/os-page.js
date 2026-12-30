/* ==========================================================================
   Buitenzorg OS Showcase Controller — Bilingual ID/EN, Theme Sync,
   Interactive 10-Layer Architecture, Filterable Screenshot & Marketing Galleries
   ========================================================================== */

const I18N = {
  id: {
    nav_apps: '← Katalog Apps',
    nav_os: 'Buitenzorg OS',
    nav_arch: 'Arsitektur',
    nav_screens: 'Screenshot',
    nav_mkt: 'Marketing',
    nav_docs: 'Dokumentasi',
    hero_eyebrow: 'BUITENZORG OS v1.0 + SULUR v2.x · KERNEL RUST RING 0 + C#/.NET 10 RING 3',
    hero_t1: 'Sistem Operasi Hibrida',
    hero_t2: 'AI-Native dari Nol',
    hero_t3: 'untuk Semua Layar.',
    hero_lead: 'Buitenzorg — nama historis kota Bogor ("tanpa cemas" / zonder zorg) — memadukan kernel Rust no_std di Ring 0 dengan dunia aplikasi terkelola C#/.NET 10, Blood v0.0.24, Rust, Zig, C, JS/TS & Python di Ring 3. Berjalan nyata di laptop Dell Latitude 7290, Raspberry Pi 4, ARM64 & RISC-V. Karya Gravicode Studios (Kang Fadhil), lisensi MIT.',
    hero_cta_docs: 'Baca Dokumentasi Lengkap',
    hero_cta_apps: 'Jelajahi 147 Aplikasi OS',
    st_arch: 'x86·ARM64·RV64',
    st_lang: 'Poliglot Native',
    st_shell: 'Every Screen',
    st_docs: 'Panduan Resmi',
    float_hw: 'Dell Latitude 7290 · Pi 4 · MIT',
    arch_eyebrow: 'ARSITEKTUR 10 LAPISAN · RUST ↔ C# ABI v1',
    arch_title: 'Pemisahan Tegas: Kernel Aman di Rust, Dunia Produktif di C#/.NET.',
    arch_sub: 'Tidak seperti kernel C#, Buitenzorg menjaga Ring 0 tetap di Rust no_std sambil menghadirkan runtime .NET penuh (RustCLR + NativeAOT) di Ring 3 melalui kontrak ABI syscall stabil yang diuji dari kedua sisi.',
    cap_eyebrow: 'KEMAMPUAN INTI · V1.0 HINGGA SULUR V2.X',
    cap_title: 'Dibangun untuk Pekerjaan Nyata, Bukan Sekadar Demo Boot.',
    cap_sub: 'Kompiler Roslyn + NuGet di dalam OS, Blood v0.0.24 native, wadah kontainer, tulis NTFS, baca disk Mac APFS, GPU 3D, dan LLM GGUF lokal.',
    ms_eyebrow: 'JEJAK EVOLUSI · MILESTONE TERVERIFIKASI QEMU & HARDWARE',
    ms_title: 'Dari Benih hingga Sulur: Tumbuh Seperti Kebun Raya.',
    ss_eyebrow: 'TANGKAPAN LAYAR ASLI · DESKTOP, EVERY SCREEN & WALLPAPER',
    ss_title: 'Satu Kernel, Semua Bentuk Layar.',
    ss_sub: 'Seluruh gambar di bawah adalah tangkapan layar asli dari Buitenzorg OS di QEMU (x86-64, ARM64, RISC-V) dan perangkat fisik Raspberry Pi 4. Klik gambar untuk Lightbox.',
    mkt_eyebrow: 'GALERI KONTEN MARKETING RESMI · BUITENZORG/DOCS/MARKETING',
    mkt_title: '30 Poster Resmi Buitenzorg OS (Dwibahasa ID & EN).',
    mkt_sub: 'Seri poster publikasi resmi dari folder docs/marketing/ Buitenzorg OS — otomatis menampilkan versi Bahasa Indonesia atau English mengikuti tombol bahasa di bilah atas.',
    qs_eyebrow: 'MULAI CEPAT · QEMU, ISO INSTALLER & PERANGKAT FISIK',
    qs_title: 'Bangun dan Boot Buitenzorg OS dalam Beberapa Menit.',
    qs_c1_t: 'Quickstart Satu Perintah',
    qs_c1_d: 'Skrip otomatis memasang Rust nightly, .NET 10 SDK, QEMU & bflat, membangun citra OS lalu langsung boot.',
    qs_c2_t: 'Alur Kerja Harian & Uji ABI',
    qs_c2_d: 'Bangun kernel + runtime, jalankan smoke test 4 media boot (IDE/AHCI/NVMe/USB), dan uji kontrak ABI.',
    qs_c3_t: 'Buat & Kemas Aplikasi Anda',
    qs_c3_d: 'Gunakan CLI bz untuk membuat proyek C#, Blood, Rust, Zig, atau JS/Python lalu kemas ke .bzpkg.',
    doccta_eyebrow: 'PORTAL DOKUMENTASI INTERAKTIF · 54 PANDUAN RESMI',
    doccta_title: 'Jelajahi Seluruh Dokumentasi Teknis Buitenzorg OS.',
    doccta_sub: 'Baca langsung Tutorial, Getting Started, Syscall ABI v1, Blood v0.0.24, Roslyn csc, Containers, ISO Installer, Raspberry Pi 4 & Local LLM dengan pencarian instan dan dukungan ID/EN.',
    doccta_btn1: 'Buka Portal Dokumentasi OS',
    doccta_btn2: 'Kembali ke Katalog 147 Apps',
    footer_note: 'Buitenzorg OS — sistem operasi hibrida AI-native (Kernel Rust + Managed .NET 10 RustCLR + POSIX musl), dibuat oleh Gravicode Studios pimpinan Kang Fadhil (Lisensi MIT).',
    ft_apps: 'Katalog 147 Apps',
    ft_os: 'Buitenzorg OS',
    ft_docs: 'Dokumentasi OS',
    copied: 'Tersalin ke clipboard!',
    read_doc: 'Baca Panduan Terkait →',
  },
  en: {
    nav_apps: '← App Catalog',
    nav_os: 'Buitenzorg OS',
    nav_arch: 'Architecture',
    nav_screens: 'Screenshots',
    nav_mkt: 'Marketing',
    nav_docs: 'Docs',
    hero_eyebrow: 'BUITENZORG OS v1.0 + SULUR v2.x · RUST RING-0 KERNEL + C#/.NET 10 RING-3',
    hero_t1: 'A Hybrid AI-Native',
    hero_t2: 'Operating System',
    hero_t3: 'Built for Every Screen.',
    hero_lead: 'Codename Buitenzorg — the historic name for Bogor ("without worries" / zonder zorg) — pairs a from-scratch Rust no_std kernel in Ring 0 with a full C#/.NET 10, Blood v0.0.24, Rust, Zig, C, JS/TS & Python userland in Ring 3. Boots on physical Dell Latitude 7290 & Raspberry Pi 4. Crafted by Gravicode Studios (Kang Fadhil), MIT License.',
    hero_cta_docs: 'Read Full Documentation',
    hero_cta_apps: 'Explore 147 OS Apps',
    st_arch: 'x86·ARM64·RV64',
    st_lang: 'Polyglot Native',
    st_shell: 'Every Screen',
    st_docs: 'Official Guides',
    float_hw: 'Dell Latitude 7290 · Pi 4 · MIT',
    arch_eyebrow: '10-LAYER ARCHITECTURE · RUST ↔ C# ABI v1',
    arch_title: 'Clean Separation: Safe Rust Kernel, Productive C#/.NET World.',
    arch_sub: 'Unlike C# kernels, Buitenzorg keeps Ring 0 in Rust no_std while giving Ring 3 the full .NET runtime (RustCLR + NativeAOT) across a stable, lockstep-tested syscall ABI.',
    cap_eyebrow: 'CORE CAPABILITIES · V1.0 THROUGH SULUR V2.X',
    cap_title: 'Engineered for Real Work, Beyond a Boot Demo.',
    cap_sub: 'On-device Roslyn C# compiler + NuGet, native Blood v0.0.24, wadah containers, USB NTFS writes, Mac APFS reading, GPU 3D & local GGUF LLMs.',
    ms_eyebrow: 'EVOLUTION TIMELINE · VERIFIED ON QEMU & REAL HARDWARE',
    ms_title: 'From Seed (Benih) to Tendril (Sulur): Grown Like a Garden.',
    ss_eyebrow: 'REAL OS SCREENSHOTS · DESKTOP, EVERY SCREEN & WALLPAPERS',
    ss_title: 'One Kernel Image. Every Screen Form Factor.',
    ss_sub: 'Every image below is a real screenshot captured from Buitenzorg OS on QEMU (x86-64, ARM64, RISC-V) and physical Raspberry Pi 4 hardware. Click any image for Lightbox.',
    mkt_eyebrow: 'OFFICIAL OS MARKETING GALLERY · BUITENZORG/DOCS/MARKETING',
    mkt_title: '30 Official Buitenzorg OS Posters (Bilingual EN & ID).',
    mkt_sub: 'Official release visuals from Buitenzorg/docs/marketing/ — automatically switches between English and Indonesian poster editions via the top language toggle.',
    qs_eyebrow: 'QUICKSTART · QEMU, BOOTABLE ISO & PHYSICAL HARDWARE',
    qs_title: 'Build and Boot Buitenzorg OS in Minutes.',
    qs_c1_t: 'One-Command Quickstart',
    qs_c1_d: 'Automatically installs Rust nightly, .NET 10 SDK, QEMU & bflat, builds boot images and launches QEMU.',
    qs_c2_t: 'Daily Workflow & ABI Tests',
    qs_c2_d: 'Build kernel + runtime, run 4-media smoke tests (IDE/AHCI/NVMe/USB), and verify dual-side ABI contracts.',
    qs_c3_t: 'Scaffold & Pack Your App',
    qs_c3_d: 'Use the bz CLI to scaffold C#, Blood, Rust, Zig, or JS/Python apps, pack .bzpkg and live-deploy.',
    doccta_eyebrow: 'INTERACTIVE DOCUMENTATION PORTAL · 54 OFFICIAL GUIDES',
    doccta_title: 'Explore the Complete Buitenzorg OS Technical Docs.',
    doccta_sub: 'Read the Tutorial, Getting Started, Syscall ABI v1, Blood v0.0.24, Roslyn csc, Containers, Bootable Installer, Raspberry Pi 4 & Local LLM right inside GitHub Pages.',
    doccta_btn1: 'Open OS Documentation Portal',
    doccta_btn2: 'Back to 147 Apps Catalog',
    footer_note: 'Buitenzorg OS — hybrid AI-native operating system (Rust Kernel + Managed .NET 10 RustCLR + POSIX musl), created by Gravicode Studios led by Kang Fadhil (MIT License).',
    ft_apps: '147 Apps Catalog',
    ft_os: 'Buitenzorg OS',
    ft_docs: 'OS Docs',
    copied: 'Copied to clipboard!',
    read_doc: 'Read Technical Guide →',
  }
};

const ARCH_LAYERS = [
  {
    idx: '10', ring: 'Ring 3', ringCls: 'ring3', doc: 'packages',
    nameId: 'Aplikasi Pengguna & Ekosistem 147 Apps', nameEn: 'User Applications & 147 App Ecosystem',
    descId: 'Suite aplikasi bawaan (Kalkulator Ilmiah, Catatan Markdown, Studio Gambar 16-Filter, Musik, Video VP9, Baca PDF/EPUB, Al-Qur\'an, Konsol NES) ditambah 147 aplikasi komunitas di Buitenzorg-Apps & Pasar.',
    descEn: 'Built-in production suite (Scientific Calc, Markdown Notes, 16-Filter Image Studio, Music, VP9 Video, PDF/EPUB Reader, Al-Qur\'an, NES Console) plus 147 apps in Buitenzorg-Apps & Pasar.',
    tags: ['147 Apps', 'Pasar (mpasar)', '.bzpkg Ed25519', 'Buitenzorg-Apps']
  },
  {
    idx: '09', ring: 'Ring 3', ringCls: 'ring3', doc: 'app-framework',
    nameId: 'Framework Poliglot (9 Bahasa · 4 Varian)', nameEn: 'Polyglot App Framework (9 Languages · 4 Variants)',
    descId: 'Satu model aplikasi (`app.manifest`) untuk 4 varian (Console, Desktop, Web, Widget) yang dapat ditulis dalam C#, Blood v0.0.24, Rust, Zig, C (SDL2), JavaScript, TypeScript, atau Python.',
    descEn: 'One unified app manifest model across 4 variants (Console, Desktop, Web, Widget) writable in C#, Blood v0.0.24, Rust, Zig, C (SDL2), JavaScript, TypeScript, or Python.',
    tags: ['C# .NET 10', 'Blood v0.0.24', 'Rust / Zig / C', 'JS / TS / Python']
  },
  {
    idx: '08', ring: 'Ring 3', ringCls: 'ring3', doc: 'shells',
    nameId: 'Lingkungan Desktop, Kompositor & 12 Shell', nameEn: 'Desktop Environment, Compositor & 12 Shells',
    descId: 'Kompositor zero-copy ber-vsync, window manager, mesin 8+ tema, ruang kerja virtual, dan 12 shell adaptif (Desktop, Phone Kebun Saku/Taman/Ubin, Tablet, TV Layar Lebar, Watch Bezel, Kiosk).',
    descEn: 'Zero-copy vsync compositor, window manager, multi-theme engine, virtual workspaces & 12 device-adaptive shells (Desktop, Phone, Tablet, TV, Watch, Kiosk).',
    tags: ['Buitenzorg.UI', 'Avalonia 11', 'SkiaSharp', 'BloodHeroUI']
  },
  {
    idx: '07', ring: 'Ring 3', ringCls: 'ring3', doc: 'ai-compute',
    nameId: 'Subsistem AI Lokal, GenAI & Secret Vault', nameEn: 'OS-Level AI Subsystem, GenAI & Secret Vault',
    descId: 'LLM GGUF lokal via COMPUTE_OP, visi komputer (Sobel/histogram), Model Manager ala Hugging Face, Galeri GenAI multi-model, dan brankas kunci terenkripsi ChaCha20 (`SECRET_OP`).',
    descEn: 'Local GGUF inference via COMPUTE_OP, computer vision, Hugging Face-style Model Manager, multi-provider GenAI Gallery & ChaCha20+HMAC encrypted Secret Vault.',
    tags: ['GGUF LLM', 'COMPUTE_OP', 'Buitenzorg.AI', 'ChaCha20 Vault']
  },
  {
    idx: '06', ring: 'Ring 3', ringCls: 'ring3', doc: 'system-services',
    nameId: 'Layanan Sistem (VFS, Wadah, Jaringan & RDP)', nameEn: 'System Services (VFS, Containers, Net & RDP)',
    descId: 'VFS multi-filesystem (FAT, NTFS tulis, ext4, exFAT, APFS/HFS+), manajer init paralel, kontainer `wadah`, stack TCP/TLS 1.3, server SSH/VNC/RDP, dan mixer audio per-aplikasi.',
    descEn: 'Multi-FS VFS (FAT, NTFS R/W, ext4, exFAT, APFS/HFS+), parallel service init, `wadah` containers, Ethernet/Wi-Fi/TLS 1.3 stack, SSH/VNC/RDP & kernel audio mixer.',
    tags: ['VFS NTFS/ext4/APFS', 'wadah Containers', 'TLS 1.3 / RDP / VNC', 'AIO_OP io_uring']
  },
  {
    idx: '05', ring: 'Ring 3', ringCls: 'ring3', doc: 'csharp-userland',
    nameId: 'Runtime Managed: RustCLR JIT, Roslyn & POSIX musl', nameEn: 'Managed Runtime: RustCLR JIT, Roslyn & POSIX musl',
    descId: 'Jembatan kritikal sistem: RustCLR dengan kompilasi JIT (22× lebih cepat), pustaka `Buitenzorg.Bcl`, kompiler C# Roslyn `csc` + NuGet langsung di perangkat, serta lapisan POSIX `musl` + `libbz.a`.',
    descEn: 'The critical bridge: RustCLR with JIT (22× speedup), `Buitenzorg.Bcl`, on-device Roslyn `csc` + NuGet, plus patched `musl` POSIX + `libbz.a` for Rust, Blood & C programs.',
    tags: ['RustCLR JIT', 'Roslyn csc + NuGet', 'POSIX musl', 'DAP Debugger']
  },
  {
    idx: '04', ring: 'ABI v1', ringCls: 'abi', doc: 'abi',
    nameId: 'Kontrak Syscall ABI v1 (Rust ↔ C# Lockstep)', nameEn: 'Syscall ABI v1 Contract (Rust ↔ C# Lockstep)',
    descId: 'Tabel syscall bernomor stabil (append-only), struct `#[repr(C)]`, validasi pointer ketat, shared memory zero-copy untuk framebuffer/tensor, dan uji kontrak identik di `kernel/abi` & `Buitenzorg.Runtime`.',
    descEn: 'Append-only numbered syscall table, `#[repr(C)]` structs, strict pointer validation, zero-copy shared memory & identical lockstep contract test suites on both sides.',
    tags: ['bz-abi', '#[repr(C)]', 'Zero-Copy SHM', 'Permission Broker']
  },
  {
    idx: '03', ring: 'Ring 0', ringCls: 'ring0', doc: 'install-hardware',
    nameId: 'Driver Perangkat Keras Native (Rust)', nameEn: 'Native Rust Hardware Drivers',
    descId: 'Driver penyimpanan AHCI/NVMe/IDE/USB-MSC, jaringan Intel e1000/I219/VirtIO, grafis Intel UHD 620 / VirGL / Raspberry Pi 4 V3D, audio HD Audio / AC\'97 / USB Audio, serta multi-touch & gamepad USB.',
    descEn: 'AHCI/NVMe/IDE/USB storage, Intel e1000/I219/VirtIO NICs, Intel UHD 620 / VirGL / Pi 4 V3D GPU, HD Audio / AC\'97 / USB audio, multi-touch & USB gamepads.',
    tags: ['AHCI / NVMe / USB', 'Intel UHD 620 & V3D', 'HD & USB Audio', 'e1000 / VirtIO']
  },
  {
    idx: '02', ring: 'Ring 0', ringCls: 'ring0', doc: 'debugging',
    nameId: 'Kernel Mikro-Hibrida Rust (`no_std` · Ring 0)', nameEn: 'Rust `no_std` Hybrid Kernel (Ring 0)',
    descId: 'Manajemen memori paging & heap, penjadwal preemptif SMP multi-core, IPC ber-checksum, isolasi ruang alamat, broker izin syscall, VMM virtualisasi perangkat lunak, GDB stub & profiler TSC.',
    descEn: 'Paging & heap allocator, preemptive SMP scheduler, checksummed IPC, address-space isolation, syscall permission broker, software VMM, GDB stub & TSC zone profiler.',
    tags: ['Rust no_std', 'SMP Multi-Core', 'Software VMM', 'GDB + TSC Profiler']
  },
  {
    idx: '01', ring: 'Boot', ringCls: 'ring0', doc: 'installer',
    nameId: 'Bootloader BIOS/UEFI, Limine & 3 Arsitektur CPU', nameEn: 'BIOS/UEFI Bootloader, Limine & 3 CPU Architectures',
    descId: 'Satu basis kode mem-boot x86-64 (BIOS & UEFI + ISO Installer Hibrida), ARM64 (QEMU virt & Raspberry Pi 4 8 GB), RISC-V 64-bit, dan profil Mikro Cortex-M untuk perangkat terbenam.',
    descEn: 'Single codebase booting x86-64 (BIOS/UEFI + Hybrid Installer ISO), ARM64 (QEMU virt & Raspberry Pi 4 8 GB), RISC-V 64-bit, and Cortex-M Mikro embedded profile.',
    tags: ['x86-64 BIOS/UEFI', 'ARM64 / Pi 4', 'RISC-V 64', 'Mikro Cortex-M']
  }
];

const CAPABILITIES = [
  {
    span: 'span-7', doc: 'csharp-compiler',
    imgId: 'assets/os/marketing/32-csharp-speed-id.webp', imgEn: 'assets/os/marketing/32-csharp-speed-en.webp',
    badge: 'RUSTCLR JIT · ROSLYN · NUGET',
    titleId: 'C# 22× Lebih Cepat + Kompiler Roslyn & NuGet di Perangkat',
    titleEn: '22× Faster C# JIT + On-Device Roslyn Compiler & NuGet',
    descId: 'Tulis berkas .cs atau .csproj langsung di Buitenzorg OS, unduh paket dari nuget.org (seperti Newtonsoft.Json), kompilasi lewat `csc`, dan jalankan native dengan kompilasi JIT RustCLR serta dukungan Avalonia 11, SkiaSharp & System.Drawing tanpa modifikasi.',
    descEn: 'Author .cs or .csproj directly inside Buitenzorg OS, pull NuGet packages from nuget.org, compile via on-device Roslyn `csc`, and run 22× faster on RustCLR JIT with unmodified Avalonia 11, SkiaSharp & System.Drawing.'
  },
  {
    span: 'span-5', doc: 'blood',
    imgId: 'assets/os/marketing/44-blood-heroui-id.webp', imgEn: 'assets/os/marketing/44-blood-heroui-en.webp',
    badge: 'BLOOD v0.0.24 · 2.6 MiB PEAK',
    titleId: 'Dukungan Native Blood v0.0.24 & BloodHeroUI',
    titleEn: 'Native Blood v0.0.24 & BloodHeroUI Toolkit',
    descId: 'Bahasa Blood berjalan native di x86-64 & ARM64 dengan puncak memori terendah (2,6 MiB) di `langbench`, lengkap dengan 74 kontrol UI & 245 ikon vektor BloodHeroUI di atas SDF + Bézier `libbz.a`.',
    descEn: 'Blood runs natively on x86-64 & ARM64 with the lowest peak memory (2.6 MiB) in `langbench`, powering 74 typed controls & 245 vector Lucide icons in BloodHeroUI.'
  },
  {
    span: 'span-4', doc: 'ai-compute',
    imgId: 'assets/os/marketing/20-genai-gallery-id.webp', imgEn: 'assets/os/marketing/20-genai-gallery-en.webp',
    badge: 'AI-NATIVE · VAULT',
    titleId: 'LLM Lokal GGUF, GenAI & ChaCha20 Vault',
    titleEn: 'Local GGUF LLM, GenAI & ChaCha20 Vault',
    descId: 'Inferensi GGUF offline via COMPUTE_OP, Galeri GenAI multi-provider, serta Brankas Kunci OS terenkripsi ChaCha20 + HMAC-SHA256.',
    descEn: 'Offline GGUF inference via COMPUTE_OP, multi-model GenAI Gallery & centralized ChaCha20 + HMAC-SHA256 OS Secret Vault.'
  },
  {
    span: 'span-4', doc: 'containers',
    imgId: 'assets/os/marketing/31-containers-id.webp', imgEn: 'assets/os/marketing/31-containers-en.webp',
    badge: 'ISOLASI · KEAMANAN',
    titleId: 'Kontainer `wadah` & Paket Ed25519',
    titleEn: '`wadah` Containers & Ed25519 Security',
    descId: 'Uji program baru di kontainer terisolasi dengan kuota CPU/RAM/disk/jaringan serta verifikasi tanda tangan Ed25519 + SHA-256.',
    descEn: 'Sandbox untrusted apps inside isolated `wadah` containers with strict CPU/RAM/network limits and Ed25519-signed `.bzpkg`.'
  },
  {
    span: 'span-4', doc: 'installer',
    imgId: 'assets/os/marketing/39-bootable-installer-id.webp', imgEn: 'assets/os/marketing/39-bootable-installer-en.webp',
    badge: 'ISO HIBRIDA · MULTI-FS',
    titleId: 'Bootable ISO, NTFS Tulis & Disk Mac',
    titleEn: 'Bootable ISO, NTFS Write & Mac Disks',
    descId: 'Satu ISO BIOS+UEFI dengan multi-boot Windows/Linux, tulis NTFS USB, baca ext4 journal replay & disk macOS APFS/HFS+.',
    descEn: 'Hybrid BIOS+UEFI installer ISO with multi-boot detection, USB NTFS read/write, ext4 journal replay & macOS APFS/HFS+.'
  }
];

const MILESTONES = [
  { ver: 'v0.1 – v0.4', code: 'Benih → Tunas', id: 'Boot BIOS/UEFI, paging/heap, scheduler preemptif, syscall ABI v1, IPC, PCI, IDE+FAT & C# berjalan di Ring 3.', en: 'BIOS/UEFI boot, memory/paging, scheduler, syscall ABI v1, IPC, PCI, IDE+FAT & C# running in Ring 3.' },
  { ver: 'v0.5 – v0.7', code: 'Dahan → Kanopi', id: 'VFS + tulis FAT, manajer layanan paralel, Async I/O (`AIO_OP`), stack jaringan, kompositor jendela, tema & multi-desktop.', en: 'VFS + FAT write, parallel service manager, io_uring-style Async I/O, networking, compositor, themes & workspaces.' },
  { ver: 'v0.8 – v0.12', code: 'Kembang → Nalar', id: 'Framework 4 varian app, `Buitenzorg.Drawing`, Task Manager, GPU Compute, screensaver & subsistem AI lokal (LLM/CV/GenAI).', en: '4-variant app framework, `Buitenzorg.Drawing`, Task Manager, GPU compute, screensaver & local AI subsystem.' },
  { ver: 'v0.13 – v0.16', code: 'Lapis → Panen', id: 'VMM virtualisasi, runtime poliglot (JS/TS/Python), RustCLR + BCL, audio AC\'97, `Buitenzorg.UI` & 8 aplikasi bawaan.', en: 'Software VMM virtualization, polyglot JS/TS/Python, RustCLR + BCL, AC\'97 audio, `Buitenzorg.UI` & preloaded suite.' },
  { ver: 'v1.0 (2026-11)', code: 'Buitenzorg', id: 'Freeze ABI v1, hardening keamanan, GDB + profiler TSC, NVMe/AHCI/USB + e1000, boot fisik di Dell Latitude 7290 & Pi 4.', en: 'ABI freeze, security hardening, GDB + TSC profiler, native AHCI/NVMe/USB + e1000, real boots on Dell Latitude 7290 & Pi 4.' },
  { ver: 'v1.x (Des 2026)', code: 'Panen Raya', id: 'ARM64 + RISC-V, RustCLR JIT 22×, Roslyn `csc` + NuGet, Blood v0.0.24 & BloodHeroUI, kontainer `wadah`, ISO Installer & APFS/NTFS.', en: 'ARM64 + RISC-V, 22× RustCLR JIT, Roslyn `csc` + NuGet, Blood v0.0.24 & BloodHeroUI, `wadah` containers, Installer ISO & APFS/NTFS.' },
  { ver: 'v2.x (Aktif)', code: 'Sulur — Every Screen', id: '12 shell adaptif (Phone, Tablet, TV, Watch, Kiosk), multi-touch, keyboard layar, fokus XY & profil MCU Cortex-M Mikro.', en: '12 adaptive shells (Phone, Tablet, TV, Watch, Kiosk), multi-touch, on-screen keyboard, XY focus & Cortex-M Mikro profile.' },
  { ver: 'Ekosistem', code: '147 Apps · 157 Pasar', id: '17 Studio ArtCraft & PerambanServo Rust, MlStudio v2 & RlStudio, 38 Profesi, 22 Widget, 20 AI Hibrida, 6 Aksesibilitas & 14 Game 2D/3D.', en: '17 ArtCraft Studios & Rust PerambanServo, MlStudio v2 & RlStudio, 38 Professions, 22 Widgets, 20 Hybrid AI, 6 Accessibility & 14 2D/3D Games.' }
];

const STAGE_ITEMS = [
  { imgId: 'assets/os/img/desktop-start-menu.webp', imgEn: 'assets/os/img/desktop-start-menu.webp', tag: 'DESKTOP · LIVE', label: 'Desktop', title: 'Buitenzorg OS — Desktop & Menu Mulai', cmd: '.\\scripts\\run-qemu.ps1 -Uefi' },
  { imgId: 'assets/os/marketing/02-three-architectures.webp', imgEn: 'assets/os/marketing/02-three-architectures.webp', tag: 'x86 · ARM64 · RV64', label: '3 Arsitektur', title: 'One OS · Three CPU Architectures', cmd: 'cargo run --release -p bzimage -- --run' },
  { imgId: 'assets/os/marketing/11-every-screen.webp', imgEn: 'assets/os/marketing/11-every-screen.webp', tag: 'SULUR · 12 SHELLS', label: 'Every Screen', title: 'Phone · Tablet · TV · Watch · Kiosk', cmd: 'bz.profile=phone / tablet / tv / watch' },
  { imgId: 'assets/os/marketing/44-blood-heroui-id.webp', imgEn: 'assets/os/marketing/44-blood-heroui-en.webp', tag: 'BLOOD v0.0.24', label: 'BloodHeroUI', title: 'BloodHeroUI — 74 Controls Native', cmd: 'bz new hero-blood my-ui && run heroui' },
  { imgId: 'assets/os/marketing/32-csharp-speed-id.webp', imgEn: 'assets/os/marketing/32-csharp-speed-en.webp', tag: 'RUSTCLR JIT', label: 'C# 22×', title: 'RustCLR JIT + Roslyn csc + NuGet', cmd: 'csc /disk/kebun.cs --run' },
  { imgId: 'assets/os/marketing/39-bootable-installer-id.webp', imgEn: 'assets/os/marketing/39-bootable-installer-en.webp', tag: 'BIOS + UEFI ISO', label: 'Installer ISO', title: 'Pasang Buitenzorg — Bootable ISO', cmd: 'dist/buitenzorg-installer.iso' }
];

const SS_CATS = [
  { key: 'all', id: 'Semua', en: 'All' },
  { key: 'desktop', id: 'Desktop & Inti', en: 'Desktop & Core' },
  { key: 'formfactor', id: 'Every Screen (12 Shell)', en: 'Every Screen (12 Shells)' },
  { key: 'hardware', id: '3 Arsitektur & Hardware', en: '3 Arch & Hardware' },
  { key: 'dev', id: 'Developer & Bahasa', en: 'Dev & Languages' },
  { key: 'ai', id: 'AI & MagicAppGen', en: 'AI & MagicAppGen' },
  { key: 'media', id: 'Media, 3D & Game', en: 'Media, 3D & Games' },
  { key: 'wallpaper', id: 'Wallpaper Resmi', en: 'Official Wallpapers' },
];

const MKT_CATS = [
  { key: 'all', id: 'Semua (30)', en: 'All (30)' },
  { key: 'arch', id: 'Arsitektur, Hardware & Keamanan', en: 'Arch, Hardware & Security' },
  { key: 'dev', id: 'Bahasa, Blood, C# & Dev', en: 'Languages, Blood, C# & Dev' },
  { key: 'shell', id: 'Every Screen, Shell & Pasar', en: 'Every Screen, Shells & Store' },
  { key: 'ai', id: 'AI Lokal, GenAI & GPU', en: 'Local AI, GenAI & GPU' },
  { key: 'media', id: 'Aplikasi, Media & Filesystem', en: 'Apps, Media & Filesystems' },
];

const state = {
  lang: localStorage.getItem('bz_lang') || 'id',
  theme: localStorage.getItem('bz_theme') || 'dark',
  data: null,
  archIdx: 0,
  stageIdx: 0,
  stageTimer: null,
  ssCat: 'all',
  mktCat: 'all',
};

const $ = (s) => document.querySelector(s);
const $$ = (s) => Array.from(document.querySelectorAll(s));
const esc = (s) => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

function showToast(msg) {
  const t = $('#toast');
  if (!t) return;
  t.textContent = msg;
  t.classList.add('show');
  clearTimeout(t._tm);
  t._tm = setTimeout(() => t.classList.remove('show'), 2200);
}

function openLightbox(src, alt) {
  const lb = $('#lightbox');
  const img = $('#lightboxImg');
  img.src = src;
  img.alt = alt || 'Preview';
  lb.classList.add('open');
  lb.setAttribute('aria-hidden', 'false');
}

function closeLightbox() {
  const lb = $('#lightbox');
  lb.classList.remove('open');
  lb.setAttribute('aria-hidden', 'true');
}

function applyTheme() {
  document.documentElement.setAttribute('data-theme', state.theme);
  localStorage.setItem('bz_theme', state.theme);
}

function applyLang() {
  document.documentElement.lang = state.lang;
  localStorage.setItem('bz_lang', state.lang);
  $('#langBadge').textContent = state.lang.toUpperCase();
  const dict = I18N[state.lang];
  $$('[data-i18n]').forEach((el) => {
    const k = el.getAttribute('data-i18n');
    if (dict[k]) el.textContent = dict[k];
  });
  renderStage(state.stageIdx);
  renderArch();
  renderBento();
  renderMilestones();
  renderScreenshots();
  renderMarketing();
}

function renderStage(idx) {
  state.stageIdx = idx;
  const item = STAGE_ITEMS[idx];
  const src = state.lang === 'en' ? item.imgEn : item.imgId;
  $('#osStageImg').src = src;
  $('#osStageImg').alt = item.title;
  $('#osStageTitle').textContent = item.title;
  $('#osStageBadge').textContent = item.tag;
  $('#osStageCmd').textContent = item.cmd;
  const sw = $('#osStageSwitcher');
  sw.innerHTML = STAGE_ITEMS.map((it, i) => `<button type="button" class="stage-pill ${i === idx ? 'active' : ''}" data-sidx="${i}">${esc(it.label)}</button>`).join('');
}

function renderArch() {
  const stack = $('#archStack');
  stack.innerHTML = ARCH_LAYERS.map((l, i) => `
    <button type="button" class="arch-layer ${i === state.archIdx ? 'active' : ''}" data-aidx="${i}">
      <span class="arch-idx mono">${l.idx}</span>
      <span class="arch-meta"><span class="arch-name">${esc(state.lang === 'en' ? l.nameEn : l.nameId)}</span></span>
      <span class="arch-ring mono ${l.ringCls}">${esc(l.ring)}</span>
    </button>
  `).join('');

  const cur = ARCH_LAYERS[state.archIdx];
  $('#archDetail').innerHTML = `
    <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap">
      <span class="eyebrow-pill mono">LAYER ${cur.idx} · ${esc(cur.ring)}</span>
    </div>
    <h3 class="arch-detail-title">${esc(state.lang === 'en' ? cur.nameEn : cur.nameId)}</h3>
    <p class="arch-detail-desc">${esc(state.lang === 'en' ? cur.descEn : cur.descId)}</p>
    <div class="arch-tags">${cur.tags.map((t) => `<span class="arch-tag mono">${esc(t)}</span>`).join('')}</div>
    <div style="margin-top:8px">
      <a href="os-docs.html#${cur.doc}" class="cta-secondary" style="display:inline-flex;align-items:center;gap:8px;padding:10px 18px;font-size:13px">${esc(I18N[state.lang].read_doc)}</a>
    </div>
  `;
}

function renderBento() {
  $('#osBento').innerHTML = CAPABILITIES.map((c) => {
    const img = state.lang === 'en' ? c.imgEn : c.imgId;
    const title = state.lang === 'en' ? c.titleEn : c.titleId;
    const desc = state.lang === 'en' ? c.descEn : c.descId;
    return `
      <div class="bezel-shell os-bento-card ${c.span}">
        <div class="bezel-core os-bento-core">
          <div class="os-bento-thumb" data-lb-src="${img}" data-lb-alt="${esc(title)}">
            <img src="${img}" alt="${esc(title)}" loading="lazy" />
          </div>
          <span class="eyebrow-pill mono" style="width:max-content">${esc(c.badge)}</span>
          <h3>${esc(title)}</h3>
          <p>${esc(desc)}</p>
          <a href="os-docs.html#${c.doc}" class="mono" style="font-size:12.5px;color:var(--emerald);margin-top:auto">${esc(I18N[state.lang].read_doc)}</a>
        </div>
      </div>
    `;
  }).join('');
}

function renderMilestones() {
  $('#milestoneGrid').innerHTML = MILESTONES.map((m) => `
    <div class="bezel-shell">
      <div class="bezel-core milestone-core">
        <span class="ms-ver mono">${esc(m.ver)}</span>
        <div class="ms-code">${esc(m.code)}</div>
        <p class="ms-desc">${esc(state.lang === 'en' ? m.en : m.id)}</p>
      </div>
    </div>
  `).join('');
}

function renderScreenshots() {
  if (!state.data) return;
  $('#ssTabs').innerHTML = SS_CATS.map((c) => `
    <button type="button" class="g-pill ${state.ssCat === c.key ? 'active' : ''}" data-sscat="${c.key}">${esc(state.lang === 'en' ? c.en : c.id)}</button>
  `).join('');

  const items = state.data.screenshots.filter((s) => state.ssCat === 'all' || s.category === state.ssCat);
  $('#ssGrid').innerHTML = items.map((s) => {
    const t = state.lang === 'en' ? s.titleEn : s.titleId;
    const d = state.lang === 'en' ? s.descEn : s.descId;
    return `
      <div class="bezel-shell media-card" data-lb-src="${s.src}" data-lb-alt="${esc(t)}">
        <div class="bezel-core">
          <div class="media-shot-wrap">
            <img src="${s.src}" alt="${esc(t)}" loading="lazy" />
            <span class="media-badge mono">${esc(s.category)}</span>
          </div>
          <div class="media-body">
            <h4>${esc(t)}</h4>
            ${d ? `<p>${esc(d)}</p>` : ''}
          </div>
        </div>
      </div>
    `;
  }).join('');
}

function renderMarketing() {
  if (!state.data) return;
  $('#mktTabs').innerHTML = MKT_CATS.map((c) => `
    <button type="button" class="g-pill ${state.mktCat === c.key ? 'active' : ''}" data-mktcat="${c.key}">${esc(state.lang === 'en' ? c.en : c.id)}</button>
  `).join('');

  const items = state.data.marketing.filter((m) => state.mktCat === 'all' || m.category === state.mktCat);
  $('#mktGrid').innerHTML = items.map((m) => {
    const src = state.lang === 'en' ? m.srcEn : m.srcId;
    const t = state.lang === 'en' ? m.titleEn : m.titleId;
    const d = state.lang === 'en' ? m.descEn : m.descId;
    const langTag = m.bilingualArt ? state.lang.toUpperCase() : 'EN/INTL';
    return `
      <div class="bezel-shell media-card" data-lb-src="${src}" data-lb-alt="${esc(t)}">
        <div class="bezel-core">
          <div class="media-shot-wrap poster">
            <img src="${src}" alt="${esc(t)}" loading="lazy" />
            <span class="media-badge mono">${langTag}</span>
          </div>
          <div class="media-body">
            <h4>${esc(t)}</h4>
            <p>${esc(d)}</p>
          </div>
        </div>
      </div>
    `;
  }).join('');
}

function setupStage3D() {
  const stage = $('#heroStage3d');
  if (!stage) return;
  stage.addEventListener('pointermove', (e) => {
    const r = stage.getBoundingClientRect();
    const x = (e.clientX - r.left) / r.width - 0.5;
    const y = (e.clientY - r.top) / r.height - 0.5;
    stage.style.transform = `perspective(1200px) rotateY(${x * 9}deg) rotateX(${-y * 7}deg)`;
  });
  stage.addEventListener('pointerleave', () => { stage.style.transform = ''; });
  state.stageTimer = setInterval(() => renderStage((state.stageIdx + 1) % STAGE_ITEMS.length), 5600);
}

function setupReveals() {
  const els = $$('.reveal');
  const revealVisible = () => {
    const vh = window.innerHeight || 900;
    els.forEach((el) => {
      const r = el.getBoundingClientRect();
      if (r.top < vh * 1.15 && r.bottom > -120) el.classList.add('in');
    });
  };
  const io = new IntersectionObserver((entries) => {
    entries.forEach((en) => {
      if (en.isIntersecting) { en.target.classList.add('in'); io.unobserve(en.target); }
    });
  }, { threshold: 0.04, rootMargin: '80px 0px' });
  els.forEach((el) => io.observe(el));
  revealVisible();
  window.addEventListener('hashchange', () => setTimeout(revealVisible, 60));
  setTimeout(revealVisible, 250);
}

async function init() {
  applyTheme();
  setupReveals();
  setupStage3D();

  // Events
  $('#themeToggle').addEventListener('click', () => {
    state.theme = state.theme === 'dark' ? 'light' : 'dark';
    applyTheme();
  });
  $('#langToggle').addEventListener('click', () => {
    state.lang = state.lang === 'id' ? 'en' : 'id';
    applyLang();
  });

  const menuBtn = $('#menuToggle'), drawer = $('#mobileDrawer');
  menuBtn.addEventListener('click', () => {
    const open = drawer.classList.toggle('open');
    menuBtn.classList.toggle('open', open);
    menuBtn.setAttribute('aria-expanded', String(open));
    drawer.setAttribute('aria-hidden', String(!open));
  });
  drawer.addEventListener('click', (e) => {
    if (e.target.matches('a')) { drawer.classList.remove('open'); menuBtn.classList.remove('open'); }
  });

  $('#osStageSwitcher').addEventListener('click', (e) => {
    const b = e.target.closest('[data-sidx]');
    if (!b) return;
    clearInterval(state.stageTimer);
    renderStage(Number(b.dataset.sidx));
  });
  $('#osStageImg').addEventListener('click', () => openLightbox($('#osStageImg').src, $('#osStageImg').alt));
  $('#osStageCopy').addEventListener('click', () => {
    navigator.clipboard?.writeText($('#osStageCmd').textContent || '');
    showToast(I18N[state.lang].copied);
  });

  $('#archStack').addEventListener('click', (e) => {
    const btn = e.target.closest('[data-aidx]');
    if (!btn) return;
    state.archIdx = Number(btn.dataset.aidx);
    renderArch();
  });

  $('#ssTabs').addEventListener('click', (e) => {
    const b = e.target.closest('[data-sscat]');
    if (!b) return;
    state.ssCat = b.dataset.sscat;
    renderScreenshots();
  });

  $('#mktTabs').addEventListener('click', (e) => {
    const b = e.target.closest('[data-mktcat]');
    if (!b) return;
    state.mktCat = b.dataset.mktcat;
    renderMarketing();
  });

  document.addEventListener('click', (e) => {
    const copyBtn = e.target.closest('.copy-code-btn');
    if (copyBtn) {
      navigator.clipboard?.writeText(copyBtn.dataset.copy || '');
      showToast(I18N[state.lang].copied);
      return;
    }
    const lbCard = e.target.closest('[data-lb-src]');
    if (lbCard) {
      openLightbox(lbCard.dataset.lbSrc, lbCard.dataset.lbAlt);
      return;
    }
    const lbImg = e.target.closest('img[data-lb="1"]');
    if (lbImg) {
      openLightbox(lbImg.src, lbImg.alt);
    }
  });

  $('#lightboxClose').addEventListener('click', closeLightbox);
  $('#lightbox').addEventListener('click', (e) => { if (e.target.id === 'lightbox') closeLightbox(); });
  document.addEventListener('keydown', (e) => { if (e.key === 'Escape') closeLightbox(); });

  try {
    const res = await fetch('data/os-showcase.json');
    state.data = await res.json();
  } catch (err) {
    console.error('Failed to load os-showcase.json', err);
  }
  applyLang();
}

init();
