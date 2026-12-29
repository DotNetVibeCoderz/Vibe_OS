#!/usr/bin/env python3
"""Builds WebP visual assets and structured JSON data for the Buitenzorg OS Showcase
(site/buitenzorg-os.html) and Buitenzorg OS Documentation Portal (site/os-docs.html)
directly from the sibling ../Buitenzorg/docs/ directory without modifying it."""

import json
import os
import re
import shutil
from PIL import Image

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
SITE_DIR = os.path.dirname(SCRIPT_DIR)
APPS_ROOT = os.path.dirname(SITE_DIR)
OS_ROOT = os.path.normpath(os.path.join(APPS_ROOT, "..", "Buitenzorg"))
OS_DOCS = os.path.join(OS_ROOT, "docs")
OS_IMG = os.path.join(OS_DOCS, "img")
OS_MKT = os.path.join(OS_DOCS, "marketing")

OUT_ASSETS = os.path.join(SITE_DIR, "assets", "os")
OUT_IMG = os.path.join(OUT_ASSETS, "img")
OUT_MKT = os.path.join(OUT_ASSETS, "marketing")
DATA_DIR = os.path.join(SITE_DIR, "data")

RAW_OS_DOCS = "https://raw.githubusercontent.com/DotNetVibeCoderz/Vibe_OS/main/Buitenzorg/docs"
BLOB_OS_DOCS = "https://github.com/DotNetVibeCoderz/Vibe_OS/blob/main/Buitenzorg/docs"
BLOB_OS_ROOT = "https://github.com/DotNetVibeCoderz/Vibe_OS/blob/main/Buitenzorg"


def save_webp(src: str, dst: str, max_w: int = 1280, quality: int = 82) -> tuple[int, int, int]:
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    im = Image.open(src)
    if im.mode not in ("RGB", "RGBA"):
        im = im.convert("RGBA")
    if im.width > max_w:
        nh = max(1, int(im.height * max_w / im.width))
        im = im.resize((max_w, nh), Image.Resampling.LANCZOS)
    im.save(dst, format="WEBP", quality=quality, method=4)
    return im.width, im.height, os.path.getsize(dst)


# Curated OS screenshots across categories (source relative to Buitenzorg/docs/img/)
OS_SCREENSHOTS = [
    # Desktop & Core
    ("desktop-start-menu.jpg", "desktop-start-menu.webp", "desktop",
     "Desktop Buitenzorg OS & Menu Mulai", "Buitenzorg OS Desktop & Start Menu",
     "Wallpaper resmi Kebun Raya Bogor, ikon aplikasi native, taskbar & Menu Mulai.",
     "Official Bogor Botanical Gardens wallpaper, native app icons, taskbar & Start Menu."),
    ("desktop-session.jpg", "desktop-session.webp", "desktop",
     "Sesi Multitasking Desktop", "Multi-Window Desktop Session",
     "Kompositor jendela, jam tray CMOS nyata & aplikasi berjalan bersamaan di Ring 3.",
     "Window compositor, live CMOS tray clock & concurrent Ring-3 desktop apps."),
    ("desktop-nalar.png", "desktop-nalar.webp", "ai",
     "Subsistem AI Lokal (Nalar)", "Local AI Subsystem (Nalar)",
     "LLM GGUF lokal, Computer Vision & Galeri Model bawaan di tingkat sistem operasi.",
     "OS-level local GGUF language model, Computer Vision & built-in Model Manager."),
    ("arm64-desktop-live.png", "arm64-desktop-live.webp", "hardware",
     "Desktop Live ARM64 (AArch64)", "Live ARM64 (AArch64) Desktop",
     "Satu basis kode berjalan native di x86-64, ARM64 (QEMU virt & Raspberry Pi 4), dan RISC-V.",
     "One codebase running natively on x86-64, ARM64 (QEMU virt & Pi 4) and RISC-V."),
    ("riscv64-desktop-live.png", "riscv64-desktop-live.webp", "hardware",
     "Desktop Live RISC-V 64-bit", "Live RISC-V 64-bit Desktop",
     "Kernel Rust & runtime C# RustCLR yang sama mem-boot desktop penuh di arsitektur RISC-V.",
     "The same Rust kernel & RustCLR C# runtime booting the full desktop on RISC-V."),
    ("rpi4-sd-desktop.png", "rpi4-sd-desktop.webp", "hardware",
     "Raspberry Pi 4 (4 Core HDMI)", "Raspberry Pi 4 (Quad-Core HDMI)",
     "Terverifikasi langsung di papan fisik Raspberry Pi 4 8 GB dengan output HDMI, USB & Ethernet.",
     "Verified on a physical 8 GB Raspberry Pi 4 board with HDMI, USB & Ethernet."),
    ("blood-heroui.png", "blood-heroui.webp", "dev",
     "Blood v0.0.24 & BloodHeroUI Native", "Native Blood v0.0.24 & BloodHeroUI",
     "74 kontrol UI bertipe, 245 ikon vektor Lucide & 7 tema OKLCH di atas libbz.a SDF + Bézier.",
     "74 typed UI controls, 245 vector Lucide icons & 7 OKLCH themes over libbz.a SDF + Bézier."),
    ("avalonia-desktop.png", "avalonia-desktop.webp", "dev",
     "Avalonia 11 FluentTheme Native", "Unmodified Avalonia 11 FluentTheme",
     "Paket NuGet Avalonia 11 berjalan utuh di atas Buitenzorg.Avalonia dan RustCLR.",
     "Unmodified Avalonia 11 NuGet packages running natively over Buitenzorg.Avalonia & RustCLR."),
    ("studio.png", "studio.webp", "dev",
     "Buitenzorg Studio IDE (52 Templat)", "Buitenzorg Studio IDE (52 Templates)",
     "IDE bawaan langsung di OS: editor kode, debugger source-level, 52 templat & Run (F5).",
     "Built-in on-device IDE: code editor, source-level debugger, 52 templates & Run (F5)."),
    ("terminal-konsol.png", "terminal-konsol.webp", "dev",
     "Konsol Grafis Modern 24-Bit & Sixel", "Modern 24-Bit & Sixel Graphical Console",
     "Multi-tab, 16 skema warna, grafis Sixel, emoji Twemoji & dukungan Spectre.Console.",
     "Multi-tab terminal with 16 color schemes, Sixel graphics, Twemoji & Spectre.Console."),
    ("ruang-3d-virgl.png", "ruang-3d-virgl.webp", "media",
     "Grafis 3D GPU & Lab Ruang 3D", "GPU 3D Graphics & Ruang 3D Lab",
     "Akselerasi GPU Intel UHD 620 / VirGL / Pi 4 V3D dengan API WebGPU-style Buitenzorg.GPU.",
     "Intel UHD 620 / VirGL / Pi 4 V3D GPU acceleration with WebGPU-style Buitenzorg.GPU API."),
    ("taman-main-skia.png", "taman-main-skia.webp", "dev",
     "SkiaSharp & System.Drawing Native", "Native SkiaSharp & System.Drawing",
     "Pustaka grafis 2D .NET asli dengan anti-aliasing, font TrueType & shaping RTL rustybuzz.",
     "Real .NET 2D graphics libraries with anti-aliasing, TrueType fonts & rustybuzz RTL shaping."),
    ("pemasang-pkg.png", "pemasang-pkg.webp", "desktop",
     "Pemasang Paket Universal .bzpkg", "Universal .bzpkg Package Installer",
     "Satu format paket bertanda tangan Ed25519 + SHA-256 untuk 9 bahasa & 3 arsitektur.",
     "One Ed25519-signed + SHA-256 package format spanning 9 languages & 3 architectures."),
    ("ntfs-write.png", "ntfs-write.webp", "hardware",
     "Dukungan NTFS, ext4, exFAT, APFS & HFS+", "NTFS, ext4, exFAT, APFS & HFS+ Filesystems",
     "Baca-tulis NTFS USB serta baca disk Linux ext4 (journal replay) & macOS APFS/HFS+.",
     "USB NTFS read/write plus Linux ext4 (in-memory journal replay) & macOS APFS/HFS+."),
    ("remote-rdp-client.png", "remote-rdp-client.webp", "desktop",
     "Remote Desktop RDP & VNC", "Built-in RDP & VNC Remote Desktop",
     "Akses layar desktop Buitenzorg OS dari komputer lain lewat protokol VNC & RDP.",
     "Access your Buitenzorg OS desktop remotely from any PC via built-in VNC & RDP servers."),
    ("managed-notes.png", "managed-notes.webp", "media",
     "Suite Aplikasi Bawaan Siap Kerja", "Production Built-in App Suite",
     "Catatan Markdown 2-panel, Kalkulator Ilmiah, Studio Gambar 16-Filter & Pembaca PDF/EPUB.",
     "2-pane Markdown Notes, Scientific Calculator, 16-filter Image Studio & native PDF/EPUB."),
    ("nes-arcade.png", "nes-arcade.webp", "media",
     "Konsol NES & 8 Game Homebrew Orisinal", "NES Console & 8 Original Homebrew Games",
     "8 kartrid 6502 buatan sendiri dengan filter scanline CRT, plus koleksi game 2D Buitenzorg.",
     "8 original 6502 homebrew cartridges with CRT scanlines plus built-in 2D arcade games."),
    ("quran/quran-playing.png", "quran-playing.webp", "media",
     "Al-Qur'an Digital (RTL Rustybuzz & 15 Qari)", "Digital Al-Qur'an (Rustybuzz RTL & 15 Reciters)",
     "Teks Uthmani Tanzil, terjemahan Kemenag & Saheeh, pencarian bebas harakat & murattal.",
     "Tanzil Uthmani script, Indonesian & English translations, harakat-free search & audio."),
    ("magicappgen.png", "magicappgen.webp", "ai",
     "MagicAppGen — Generator Aplikasi AI", "MagicAppGen — Host AI App Generator",
     "Tulis prompt di PC untuk menghasilkan, mendebug via DAP & men-deploy aplikasi Buitenzorg.",
     "Prompt-to-app AI generator on PC with live DAP debugging & direct bz-link deployment."),
    # Every Screen / Form Factors
    ("formfactors/phone-kebun-saku.png", "ff-phone-kebun-saku.webp", "formfactor",
     "Phone — Shell Kebun Saku", "Phone — Kebun Saku Shell",
     "Antarmuka ponsel dengan jam, kisi aplikasi, dock kaca & bilah gestur usap.",
     "Smartphone shell with clock, app launcher grid, glass dock & swipe gesture bar."),
    ("formfactors/phone-shade.png", "ff-phone-shade.webp", "formfactor",
     "Phone — Pengaturan Cepat", "Phone — Quick Settings Shade",
     "Panel tarik cepat untuk mode senyap, tema gelap/terang, rotasi & kecerahan.",
     "Pull-down quick settings for quiet mode, dark/light theme, rotation & brightness."),
    ("formfactors/phone-taman.png", "ff-phone-taman.webp", "formfactor",
     "Phone — Shell Taman", "Phone — Taman Paged Grid",
     "Tata letak halaman ber-dock kaca yang responsif untuk layar sentuh multi-touch.",
     "Paged grid layout with floating glass dock tailored for multi-touch screens."),
    ("formfactors/phone-keyboard.png", "ff-phone-keyboard.webp", "formfactor",
     "Keyboard Layar Satu Tangan", "One-Handed On-Screen Keyboard",
     "Tahan tombol huruf untuk karakter aksen (è é ê ë) sambil jendela otomatis menyesuaikan.",
     "Long-press keys for diacritics (è é ê ë) while active windows adapt above the keyboard."),
    ("formfactors/tablet.png", "ff-tablet.webp", "formfactor",
     "Tablet — Peluncur Layar Penuh", "Tablet — Full-Screen Launcher",
     "Satu citra kernel otomatis menawarkan shell tablet saat perangkat beralih mode.",
     "One kernel image smoothly offers the tablet shell when switching form factors."),
    ("formfactors/tv.png", "ff-tv.webp", "formfactor",
     "TV — Shell Layar Lebar", "TV — Layar Lebar 10-Foot UI",
     "Fokus XY penuh untuk navigasi remote TV (panah & OK) di layar lebar.",
     "Full XY directional focus navigation designed for living-room TV remotes."),
    ("formfactors/watch-round.png", "ff-watch-round.webp", "formfactor",
     "Watch — Shell Bezel Bundar 452×454", "Watch — Round 452×454 Bezel Shell",
     "Shell jam tangan pintar + profil Mikro untuk menjalankan aplikasi .NET di MCU Cortex-M.",
     "Smartwatch shell + Mikro profile running .NET apps on Cortex-M microcontrollers."),
    ("formfactors/kiosk.png", "ff-kiosk.webp", "formfactor",
     "Kiosk — Mode Akses Terkunci", "Kiosk — Assigned Access Mode",
     "Satu aplikasi terkunci layar penuh lengkap dengan watchdog restart otomatis.",
     "Single locked full-screen application guarded by an automatic crash watchdog."),
    # Wallpapers
    ("wallpapers/gallery.jpg", "wp-gallery.webp", "wallpaper",
     "Galeri 8 Wallpaper Resmi Buitenzorg OS", "8 Official Buitenzorg OS Wallpapers",
     "Delapan wallpaper bawaan dari fajar Kebun Raya Bogor hingga batik kawung modern (`bg <nama>`).",
     "Eight built-in wallpapers from Bogor Botanical Gardens dawn to modern batik (`bg <name>`)."),
    ("wallpapers/wallpaper-nature.jpg", "wp-nature.webp", "wallpaper",
     "nature — Fajar Kebun Raya Bogor", "nature — Bogor Botanical Gardens Dawn", "", ""),
    ("wallpapers/wallpaper-futuristic.jpg", "wp-futuristic.webp", "wallpaper",
     "futuristic — Kota Taman Neon", "futuristic — Neon Garden City", "", ""),
    ("wallpapers/wallpaper-art.jpg", "wp-art.webp", "wallpaper",
     "art — Batik Kawung & Parang Modern", "art — Modern Kawung & Parang Batik", "", ""),
    ("wallpapers/wallpaper-space.jpg", "wp-space.webp", "wallpaper",
     "space — Planet Bercincin & Nebula", "space — Ringed Planet & Nebula", "", ""),
]

# Curated marketing posters from Buitenzorg/docs/marketing/ (supports bilingual ID/EN variants!)
# Tuple: (id, cat, src_id, src_en, title_id, title_en, desc_id, desc_en)
OS_MARKETING = [
    ("01-hero", "arch", "01-hero.png", "01-hero.png",
     "Buitenzorg OS 1.0 — Kernel Rust, Dunia C#", "Buitenzorg OS 1.0 — Rust Kernel, C# World",
     "OS hibrida AI-native dibangun dari nol: kernel Rust no_std (Ring 0) + runtime .NET/C# di Ring 3.",
     "Hybrid AI-native OS built from scratch: Rust no_std kernel (Ring 0) + C#/.NET runtime (Ring 3)."),
    ("00-updates", "arch", "00-updates-id.png", "00-updates.png",
     "Tumbuh ke Segala Arah", "Growing in Every Direction",
     "Satu pohon sistem operasi: 3 arsitektur prosesor, 8 kategori perangkat & 9 bahasa pemrograman.",
     "One OS tree spanning 3 CPU architectures, 8 device classes & 9 programming languages."),
    ("02-three-architectures", "arch", "02-three-architectures.png", "02-three-architectures.png",
     "Satu OS. Tiga Arsitektur.", "One OS. Three Architectures.",
     "x86-64, ARM64 (Raspberry Pi 4) dan RISC-V 64-bit dari satu kode sumber tunggal yang diuji CI.",
     "x86-64, ARM64 (Raspberry Pi 4) and RISC-V 64-bit built and CI-booted from a single codebase."),
    ("08-real-hardware", "arch", "08-real-hardware.png", "08-real-hardware.png",
     "Berjalan di Perangkat Keras Asli", "Runs on Real Hardware",
     "Mem-boot fisik di laptop Dell Latitude 7290 (Intel UHD 620, HD Audio, I219) & Raspberry Pi 4.",
     "Boots on physical Dell Latitude 7290 laptop (Intel UHD 620, HD Audio) & Raspberry Pi 4."),
    ("39-bootable-installer", "arch", "id/39-bootable-installer.png", "en/39-bootable-installer.png",
     "Satu ISO. Boot lalu Pasang.", "One ISO. Boot and Install.",
     "ISO installer hibrida BIOS+UEFI dengan partisi GPT/MBR interaktif & deteksi multi-boot Windows/Linux.",
     "Hybrid BIOS+UEFI bootable installer ISO with interactive GPT/MBR partitioning & multi-boot."),
    ("07-security", "arch", "07-security.png", "07-security.png",
     "Aman Sejak Rancangan Dasar", "Secure by Design",
     "Broker izin per-aplikasi di syscall, paket bertanda tangan Ed25519 & isolasi ruang alamat.",
     "Per-app syscall permission broker, Ed25519-signed packages & isolated address spaces."),
    ("31-containers", "arch", "id/31-containers.png", "en/31-containers.png",
     "Coba Dulu di Wadah (Containers)", "Try It in a Container First",
     "Isolasi program di `wadah` dengan batas CPU, memori, disk & kebijakan jaringan sendiri.",
     "Run untrusted apps inside isolated `wadah` containers with custom CPU, memory, disk & network limits."),
    ("11-every-screen", "shell", "11-every-screen.png", "11-every-screen.png",
     "Satu OS. Semua Layar (Sulur v2.x)", "One OS. Every Screen (Sulur v2.x)",
     "12 shell adaptif untuk Desktop, Phone, Tablet, TV, Watch & Kiosk — plus profil MCU Mikro.",
     "12 adaptive shells across Desktop, Phone, Tablet, TV, Watch & Kiosk — plus Cortex-M Mikro profile."),
    ("12-adapts", "shell", "12-adapts.png", "12-adapts.png",
     "Beradaptasi Secara Cerdas", "It Adapts to the Moment",
     "Menawarkan perpindahan shell tablet secara halus & keyboard satu tangan berbaris aksen.",
     "Graceful shell switching prompts, one-handed accent keyboard & smart idle suspend."),
    ("26-remote-desktop", "shell", "id/26-remote-desktop.png", "en/26-remote-desktop.png",
     "Remote Desktop VNC & RDP", "Your Desktop, From the Next Room",
     "Kendalikan desktop Buitenzorg OS jarak jauh melalui server VNC & RDP bawaan.",
     "Control your Buitenzorg OS desktop remotely over the built-in VNC & RDP servers."),
    ("30-store", "shell", "id/30-store.png", "en/30-store.png",
     "Pasar Aplikasi Resmi", "The Store is Open",
     "Pasar (`mpasar`) dengan indeks bertanda tangan Ed25519, SHA-256 & 140 paket siap pasang.",
     "Official Pasar app store with Ed25519-signed index, SHA-256 verification & 140 packages."),
    ("42-third-party-ecosystem", "shell", "id/42-third-party-ecosystem.png", "en/42-third-party-ecosystem.png",
     "Ekosistem Aplikasi Pihak Ketiga", "Open Third-Party Ecosystem",
     "130+ aplikasi resmi di Buitenzorg-Apps + aplikasi desktop lintas OS Buitenzorg App Browser.",
     "130+ official apps in Buitenzorg-Apps alongside the cross-platform Buitenzorg App Browser."),
    ("43-polyglot-packages", "dev", "id/43-polyglot-packages.png", "en/43-polyglot-packages.png",
     "Satu Paket .bzpkg untuk 9 Bahasa", "One Package. Every Language.",
     "Format installer universal untuk C#, Blood, Rust, Zig, C, JS, TS, Python & Web di 3 arsitektur.",
     "One universal Ed25519-signed installer for C#, Blood, Rust, Zig, C, JS, TS, Python & Web."),
    ("37-blood-benchmark", "dev", "id/37-blood-benchmark.png", "en/37-blood-benchmark.png",
     "Blood v0.0.24 Jalan Native", "Blood Runs Native Here",
     "Puncak memori terendah (2,6 MiB) di antara bahasa terkompilasi pada benchmark penuh `langbench`.",
     "Lowest peak memory footprint (2.6 MiB) of any compiled language in full `langbench`."),
    ("44-blood-heroui", "dev", "id/44-blood-heroui.png", "en/44-blood-heroui.png",
     "BloodHeroUI, Native & Tajam", "BloodHeroUI, Native & Crisp",
     "74 kontrol UI, 245 ikon Lucide & 7 tema OKLCH di Blood v0.0.24 over `libbz.a` SDF + Bézier.",
     "74 UI controls, 245 Lucide icons & 7 OKLCH themes running natively in Blood v0.0.24."),
    ("32-csharp-speed", "dev", "id/32-csharp-speed.png", "en/32-csharp-speed.png",
     "C# JIT 22× Lebih Cepat", "22× Faster Managed C#",
     "Kompilasi JIT menyeluruh di RustCLR memangkas waktu 4 benchmark C# dari 5.597 ms menjadi 248 ms.",
     "Full RustCLR JIT compilation slashed 4 C# benchmarks from 5,597 ms down to 248 ms."),
    ("16-csharp-compiler", "dev", "16-csharp-compiler-id.png", "16-csharp-compiler.png",
     "Kompiler C# Roslyn di Dalam OS", "Write C#. Compile It Right Here.",
     "Tulis berkas `.cs` dan jalankan `csc kebun.cs --run` langsung di dalam Buitenzorg OS tanpa PC.",
     "Compile and run C# records, LINQ & lambdas directly on-device via Roslyn 4.12 on RustCLR."),
    ("33-nuget", "dev", "id/33-nuget.png", "en/33-nuget.png",
     "NuGet Langsung Tanpa PC", "NuGet, No PC Needed",
     "`csc` mengunduh paket langsung dari nuget.org (mis. Newtonsoft.Json), mengompilasi & menjalankannya.",
     "`csc` fetches NuGet packages from nuget.org, compiles `.csproj` & executes natively on-device."),
    ("14-draw-your-way", "dev", "14-draw-your-way-id.png", "14-draw-your-way.png",
     "System.Drawing, SkiaSharp & Avalonia 11", "Draw It Your Way",
     "Pustaka grafis .NET populer berjalan utuh tanpa modifikasi lengkap dengan shaping RTL rustybuzz.",
     "System.Drawing, SkiaSharp & unmodified Avalonia 11 FluentTheme running live on RustCLR."),
    ("15-debug-managed", "dev", "15-debug-managed-id.png", "15-debug-managed.png",
     "Debugging Source-Level & Multi-Thread", "Stop on Any Line",
     "Pasang breakpoint, inspeksi call stack & variabel langsung di Studio OS atau dari PC via DAP.",
     "Set breakpoints, inspect call stacks & locals live in Studio on-device or remotely over DAP."),
    ("41-modern-console", "dev", "id/41-modern-console.png", "en/41-modern-console.png",
     "Konsol Modern 24-Bit & Spectre.Console", "A Terminal Built for Today",
     "Multi-tab, 16 tema warna, grafis Sixel, Twemoji & Spectre.Console berjalan tanpa perubahan.",
     "Multi-tab console with 24-bit color, Sixel graphics, Twemoji & unmodified Spectre.Console."),
    ("09-local-ai", "ai", "09-local-ai.png", "09-local-ai.png",
     "AI Lokal Langsung di Mesin Anda", "AI on Your Machine",
     "Model GGUF lokal via COMPUTE_OP, visi komputer & API `Buitenzorg.AI` yang privat tanpa awan.",
     "Private on-device GGUF LLM behind COMPUTE_OP, computer vision & first-class `Buitenzorg.AI`."),
    ("20-genai-gallery", "ai", "id/20-genai-gallery.png", "en/20-genai-gallery.png",
     "Galeri GenAI Multi-Model", "Every Model. One Gallery.",
     "Bandingkan model lokal & cloud (GPT, Claude, DeepSeek, Llama, FLUX, Azure MAI-Image) dalam satu aplikasi.",
     "Compare local & cloud LLMs and image models side by side from a single native gallery."),
    ("22-secret-vault", "ai", "id/22-secret-vault.png", "en/22-secret-vault.png",
     "Brankas Kunci Terenkripsi (ChaCha20)", "Your Keys Stay Locked",
     "Simpan kunci API di `SECRET_OP` Vault terenkripsi ChaCha20 + HMAC-SHA256 secara terpusat.",
     "Centralized `SECRET_OP` OS Vault encrypted with ChaCha20 + HMAC-SHA256 for AI & cloud apps."),
    ("25-buitenzorg-gpu", "ai", "id/25-buitenzorg-gpu.png", "en/25-buitenzorg-gpu.png",
     "API GPU Bergaya WebGPU", "A GPU API in the WebGPU Style",
     "`Buitenzorg.GPU` menghadirkan pipeline render & compute modern di Intel UHD 620 & Raspberry Pi V3D.",
     "`Buitenzorg.GPU` delivers a clean WebGPU-style rendering & compute pipeline across GPUs."),
    ("38-production-apps", "media", "id/38-production-apps.png", "en/38-production-apps.png",
     "Aplikasi Bawaan Siap Kerja", "Built-in Apps, Ready for Work",
     "Kalkulator Ilmiah, Jam Dunia, Catatan Markdown, Studio Gambar 16-Filter, Musik, Video & PDF.",
     "Scientific Calc, World Clock, Markdown Notes, 16-Filter Image Studio, Music, Video & PDF."),
    ("13-quran", "media", "13-quran-id.png", "13-quran.png",
     "Al-Qur'an Digital dengan Harakat Lega", "Al-Qur'an, Set with Care",
     "Teks Uthmani Tanzil, terjemahan Kemenag/Saheeh, tema Isya/Subuh & 15 qari murattal.",
     "Tanzil Uthmani script via rustybuzz, ID/EN translations, Isya/Subuh themes & 15 reciters."),
    ("40-nes-arcade", "media", "id/40-nes-arcade.png", "en/40-nes-arcade.png",
     "Konsol NES & 8 Game Orisinal", "Eight Games, Built From Scratch",
     "Emulator NES 6502 dengan 8 kartrid homebrew buatan sendiri & toggle scanline CRT.",
     "Native 6502 NES console with 8 original homebrew cartridges & retro CRT scanline toggle."),
    ("18-vp9-video", "media", "18-vp9-video-id.png", "18-vp9-video.png",
     "Pemutar Video VP9 & Opus Rust Murni", "VP9, Frame for Frame",
     "Dekoder VP9 `no_std` Rust murni diverifikasi bit-per-bit terhadap ffmpeg/libvpx.",
     "Pure-Rust `no_std` VP9 + Opus video playback verified frame-for-frame against libvpx."),
    ("23-ntfs-writes", "media", "id/23-ntfs-writes.png", "en/23-ntfs-writes.png",
     "Baca & Tulis Disk Windows NTFS + Mac", "Windows NTFS Write & Mac Disks",
     "Dukung baca-tulis NTFS USB serta pembacaan penuh disk Linux ext4, exFAT, UDF & macOS APFS/HFS+.",
     "Read/write Windows NTFS USB drives plus full read support for ext4, exFAT, UDF, APFS & HFS+."),
]

# Documentation sections matching Buitenzorg/docs/README.md
DOC_CATALOG = [
    # Start here
    ("start", "tutorial.md", "Tutorial: Nol ke Aplikasi Pertama", "Tutorial: Zero to First App",
     "Panduan langkah demi langkah: build, jelajahi desktop, shell, tulis aplikasi, debug & keluar QEMU.",
     "Sequential zero-to-app walkthrough: build, explore desktop, shell, write an app, debug & profile."),
    ("start", "getting-started.md", "Mulai Cepat (Getting Started)", "Getting Started",
     "Prasyarat, quickstart 1 perintah, alur kerja harian & pemecahan masalah.",
     "Prerequisites, one-command quickstart, daily workflow & troubleshooting."),
    ("start", "first-app.md", "Membuat Aplikasi Pertama", "Your First App",
     "Dua cara membangun aplikasi (SDK & native), katalog pustaka & aturan zerolib.",
     "Building apps via SDK or native toolchain, built-in library catalog & zerolib rules."),
    ("start", "README.md", "Indeks Dokumentasi OS", "OS Documentation Index",
     "Daftar resmi seluruh dokumentasi teknis dan panduan pengguna Buitenzorg OS.",
     "Complete master index of all official Buitenzorg OS technical & user guides."),

    # Install & Hardware
    ("install", "installer.md", "ISO Pemasang Bootable (Pasang Buitenzorg)", "Bootable OS Installer ISO",
     "ISO hibrida BIOS+UEFI untuk USB & VM: partisi, format, multi-boot Windows/Linux.",
     "Hybrid BIOS+UEFI installer ISO for USB & VMs: partitioning, formatting & multi-boot."),
    ("install", "install-hardware.md", "Pasang di Perangkat Keras Fisik", "Install on Real Hardware",
     "Flash citra ke flashdisk USB dan boot PC fisik (BIOS/UEFI) + matriks kemampuan.",
     "Flash image to USB stick and boot physical PCs (Dell Latitude 7290, BIOS/UEFI)."),
    ("install", "install-raspberry-pi.md", "Raspberry Pi 4 (4 Core HDMI)", "Raspberry Pi 4 Guide",
     "Menjalankan desktop penuh Buitenzorg OS di papan fisik Raspberry Pi 4 8 GB.",
     "Full desktop on a real Raspberry Pi 4's HDMI display across all four cores."),
    ("install", "run-in-vm.md", "Jalankan di VM (VMware / VirtualBox / Hyper-V)", "Run in a VM",
     "Konversi citra VMDK/VDI/VHDX dan konfigurasi jaringan di VMware, VirtualBox & Hyper-V.",
     "Convert images and boot inside VMware Player, VirtualBox or Hyper-V."),
    ("install", "form-factors.md", "Every Screen & Form Factors (Sulur)", "Form Factors & Every Screen",
     "Aplikasi untuk Phone, Tablet, TV, Watch, Kiosk, fokus XY, headless & profil MCU Mikro.",
     "Phone, tablet, TV, watch & kiosk shells, XY focus, kiosk watchdog & Mikro MCU profile."),
    ("install", "install-android-phone.md", "Boot di Ponsel Android (boot.img)", "Boot on Android Phone",
     "Menjalankan Buitenzorg OS pada framebuffer ponsel & citra `phone-bootimg`.",
     "Booting Buitenzorg OS via simplefb & `phone-bootimg` on mobile hardware."),
    ("install", "raspberry-pi-ci.md", "Update Kernel Pi Lewat Jaringan", "Raspberry Pi Network Kernel Update",
     "`bz pi update`: kirim kernel lewat jaringan dengan watchdog otomatis & self-hosted CI.",
     "`bz pi update` over-the-network kernel testing with watchdog rollback & CI."),
    ("install", "hardware-test-checklist.md", "Daftar Uji Perangkat Keras", "Hardware Test Checklist",
     "Daftar verifikasi fisik di laptop & Raspberry Pi 4 untuk fitur di luar QEMU.",
     "Physical verification checklist on laptop & Raspberry Pi 4 beyond QEMU."),

    # Developer & Languages
    ("dev", "packages.md", "Format Paket Universal (.bzpkg)", "Universal Packages (.bzpkg)",
     "Pembuatan paket dengan `bz pack`, Studio, VS Code, tanda tangan Ed25519 & aturan keamanan.",
     "Building, signing (Ed25519), installing & distributing `.bzpkg` apps across 9 languages."),
    ("dev", "studio.md", "Buitenzorg Studio (IDE Bawaan)", "Buitenzorg Studio IDE",
     "IDE di dalam OS dengan 52 templat proyek, editor, Run (F5), Debugger & Terminal.",
     "On-device IDE with 52 project templates, code editor, Run (F5), Output & Debugger."),
    ("dev", "managed-apps.md", "Aplikasi Managed & Buitenzorg.UI", "Managed Apps & Buitenzorg.UI",
     "RustCLR, toolkit UI bergaya Avalonia, arsitektur rendering & pengujian headless.",
     "RustCLR managed runtime, Avalonia-style Buitenzorg.UI toolkit & headless testing."),
    ("dev", "csharp-compiler.md", "Kompiler C# Roslyn di OS (csc & NuGet)", "On-Device C# Compiler (csc)",
     "Roslyn 4.12 di dalam Buitenzorg OS mengompilasi `.cs`/`.csproj` & mengunduh NuGet.",
     "Roslyn compiles C# files & `.csproj`, downloads NuGet packages and runs them on-device."),
    ("dev", "csharp-script.md", "Skrip C# (.csx) Bytecode", "C# Script (.csx)",
     "Menjalankan C# top-level tanpa tahap build, konsol maupun jendela UI `Ui.Window`.",
     "Build-free C# scripting bytecode VM for console and immediate-mode UI apps."),
    ("dev", "blood.md", "Pemrograman Blood v0.0.24 Native", "Blood v0.0.24 Programs",
     "Workspace Blood di `userland/posix`, SDK native `bz` & BloodHeroUI (x86-64 / ARM64).",
     "Native Blood workspaces over `userland/posix` (musl + epoll), `bz` SDK & BloodHeroUI."),
    ("dev", "rust.md", "Program Native Rust (crate bz)", "Native Rust Programs",
     "Proyek Cargo dengan crate `bz` untuk konsol, berkas, heap & jendela grafis.",
     "Building Cargo projects with the `bz` crate for console, filesystem, heap & windows."),
    ("dev", "zig.md", "Program Native Zig (bz.zig)", "Native Zig Programs",
     "Membangun program Zig 0.13 di atas runtime C dengan `bz.zig` & `std.mem.Allocator`.",
     "Native Zig 0.13 programs over `bz.zig` syscalls and standard allocators."),
    ("dev", "c-programs.md", "Program C, SDL2 & DOOM", "C Programs, SDL2 & DOOM",
     "Runtime C (`userland/c`), subset SDL2 & porting Freedoom di 3 arsitektur.",
     "C runtime (`userland/c`), SDL2 graphics/input subset & Freedoom on all 3 architectures."),
    ("dev", "posix.md", "Kompatibilitas POSIX (musl)", "POSIX Programs (musl)",
     "Pustaka C musl di Buitenzorg: thread, socket, `poll` & `mmap` untuk program Linux.",
     "musl libc layer on Buitenzorg: pthreads, sockets, `poll` & `mmap` for Linux ports."),
    ("dev", "script-ui.md", "Aplikasi UI JS / TS / Python", "UI Apps in JS / TS / Python",
     "Membuat aplikasi berjendela langsung dari JavaScript, TypeScript, atau Python.",
     "Build windowed immediate-mode UI apps in JS, TS, or Python without compilation."),
    ("dev", "language-benchmark.md", "Benchmark 9 Bahasa (langbench)", "9-Language Benchmark (langbench)",
     "Perbandingan kecepatan komputasi & puncak RAM: C, Zig, Rust, Blood, C#, JS & Python.",
     "Compute time and peak memory benchmarks across C, Zig, Rust, Blood, C#, JS & Python."),
    ("dev", "avalonia.md", "Avalonia 11 & XAML di Buitenzorg", "Avalonia 11 & FluentTheme",
     "Menjalankan aplikasi Avalonia 11 tanpa modifikasi di atas `Buitenzorg.Avalonia`.",
     "Running unmodified Avalonia 11 FluentTheme apps over `Buitenzorg.Avalonia`."),
    ("dev", "graphics-2d.md", "Grafis 2D (System.Drawing & SkiaSharp)", "2D Graphics (Skia & Drawing)",
     "Rendering vektor anti-aliased, RTL `rustybuzz`, gambar PNG/JPEG & kanvas Skia.",
     "System.Drawing, SkiaSharp, anti-aliased paths, RTL text shaping & image codecs."),
    ("dev", "graphics-3d.md", "Grafis 3D & Buitenzorg.GPU", "3D Graphics & Buitenzorg.GPU",
     "Pipeline 3D WebGPU-style, VirGL, Intel UHD 620, Pi 4 V3D & model glTF.",
     "WebGPU-style `Buitenzorg.GPU`, hardware 3D backends, glTF models & Lab GPU."),
    ("dev", "bz-link.md", "bz-link: Deploy & Kontrol Jarak Jauh", "bz-link Remote Workflow",
     "`bz deploy`, `bz run`, `push`, `pull`, `shell` & `logs` ke perangkat/QEMU live.",
     "Deploy apps, run commands, transfer files & stream logs to a live device over network."),
    ("dev", "debugging.md", "Debugging (GDB / DAP) & Profiler TSC", "Debugging & Profiling",
     "GDB kernel, source-level C# DAP multi-thread & zona profiler TSC.",
     "Kernel GDB attach, multi-thread managed C# DAP debugging & TSC zone profiler."),

    # Desktop, Shell & Media
    ("desktop", "desktop-features.md", "Fitur Desktop, Tema & Pencarian Global", "Desktop Features & Themes",
     "Pusat notifikasi, pencarian global, paket tema/ikon, zero-copy surface & vsync.",
     "Notifications, action center, global search, theme/icon packages, zero-copy & vsync."),
    ("desktop", "shells.md", "Arsitektur 12 Shell Perangkat", "12 Device Shells Architecture",
     "Kebun Saku, Taman, Ubin, Kartu Layanan, Layar Lebar, Bezel & Kiosk.",
     "Detailed overview of all 12 shells across desktop, mobile, TV, watch & kiosk."),
    ("desktop", "terminal.md", "Terminal & Konsol Modern 24-Bit", "Modern 24-Bit Console",
     "Warna 24-bit, Sixel, emoji Twemoji, 16 skema warna & Spectre.Console.",
     "24-bit truecolor, Sixel graphics, color emoji, 16 themes & Spectre.Console."),
    ("desktop", "shell.md", "Shell Perintah & Skrip .SH", "Shell & .SH Scripting",
     "Pipe, pengalihan, variabel, coreutils, alias, loop if/for/while & profil startup.",
     "Line editing, pipes/redirection, coreutils, `.SH` control flow & startup scripts."),
    ("desktop", "containers.md", "Wadah (OS Containers)", "Containers (wadah)",
     "Menjalankan program dalam salinan sistem terisolasi dengan kuota CPU, RAM, disk & jaringan.",
     "Isolated system containers (`wadah`) with CPU, memory, disk & network limits."),
    ("desktop", "filesystems.md", "Sistem Berkas (FAT, NTFS, ext4, APFS)", "Filesystems Support",
     "FAT16/32, tulis NTFS USB, baca ext4/ext2/exFAT/UDF serta macOS APFS & HFS+.",
     "FAT, USB NTFS writes, ext4 journal replay, exFAT, UDF, macOS APFS & HFS+."),
    ("desktop", "browser.md", "Peramban Web Bawaan", "Peramban Web Browser",
     "Tab, CSS modern, JavaScript, aplikasi web mandiri & integrasi mesin web.",
     "Built-in browser tabs, CSS/JS engine & standalone web apps."),
    ("desktop", "internet.md", "Jaringan, Wi-Fi, TLS 1.3 & Buitenzorg.Net", "Networking & Internet",
     "Stack Ethernet/DHCP/DNS/TCP/TLS 1.3, firewall & API `Buitenzorg.Net`.",
     "Ethernet/Wi-Fi, DNS, TCP, TLS 1.3, firewall & `Buitenzorg.Net` HttpClient."),
    ("desktop", "remote-desktop.md", "Remote Desktop (VNC/RDP) & Layanan", "Remote Desktop & Services",
     "Server VNC/RDP bawaan, pengelola layanan/I/O & daftar aplikasi startup.",
     "Built-in VNC & RDP servers, service/I/O toggles & post-boot startup apps."),
    ("desktop", "media.md", "Audio, Mixer Kernel, Video & Gambar", "Sound & Media Stack",
     "HD Audio, AC'97, USB Audio, mixer per-aplikasi, FLAC/MP3/Opus & VP9/AVI.",
     "Kernel audio mixer, per-app volume, HD/USB audio, FLAC/Opus & VP9 video."),
    ("desktop", "quran.md", "Aplikasi Al-Qur'an Digital", "Al-Qur'an Reader Guide",
     "Shaping Uthmani rustybuzz, terjemahan Kemenag/Saheeh, pencarian & 15 qari.",
     "Uthmani RTL shaping, translations, bookmarks & 15 ayah-by-ayah reciters."),
    ("desktop", "games.md", "Framework Game 2D (Buitenzorg.Game)", "2D Games & Buitenzorg.Game",
     "Loop fixed-timestep, `KEY_EVENT` mentah, partikel & 5 game 2D bawaan.",
     "Fixed-timestep 2D game framework, raw key events, particles & built-in arcade."),
    ("desktop", "entertainment.md", "Baca EPUB/PDF, Labirin 3D & CHIP-8", "Reading, 3D Maze & CHIP-8",
     "Pembaca buku Baca, ray-cast 3D Labirin Kebun & emulator CHIP-8.",
     "Baca EPUB/PDF reader, Labirin Kebun 3D raycaster & CHIP-8 emulator."),
    ("desktop", "fonts.md", "Sistem Font TrueType & OpenType", "TrueType & OpenType Fonts",
     "Kerning, penempatan subpixel, katalog font & pemasangan via `bz font install`.",
     "Kerning, subpixel rendering, font catalog & `bz font install`."),

    # Architecture & Reference
    ("tech", "abi.md", "Spesifikasi Syscall ABI v1 (Rust ↔ C#)", "Syscall ABI v1 Specification",
     "Tabel syscall bernomor stabil, struct `#[repr(C)]`, keamanan pointer & kontrak dua sisi.",
     "Stable numbered syscall table, `#[repr(C)]` structs, pointer validation & lockstep tests."),
    ("tech", "ai-compute.md", "GPU Compute & LLM Lokal (COMPUTE_OP)", "GPU Compute & Local LLM",
     "Menjalankan model bahasa GGUF lokal (`llm`), GEMV `COMPUTE_OP` & backend V3D.",
     "Local GGUF inference (`llm`), `COMPUTE_OP` GEMV & Raspberry Pi V3D compute."),
    ("tech", "ai-power.md", "Subsistem AI & Manajemen Daya", "AI Subsystem & Power Management",
     "Arsitektur LLM/CV/GenAI tingkat OS, Model Manager & suspend-to-idle.",
     "OS-level LLM/CV/GenAI services, Model Manager & idle power management."),
    ("tech", "genai.md", "Galeri GenAI & Secret Vault", "GenAI Gallery & Secret Vault",
     "Integrasi multi-model teks/gambar/audio & penyimpanan aman ChaCha20 `SECRET_OP`.",
     "Multi-provider text/image/audio AI gallery & ChaCha20 `SECRET_OP` secret vault."),
    ("tech", "async-io.md", "Asynchronous I/O (`AIO_OP` Ring)", "Asynchronous I/O (AIO_OP)",
     "Antrean SQ/CQ bergaya `io_uring` untuk berkas, timer, DNS & TCP tanpa blokir.",
     "io_uring-style SQ/CQ rings for non-blocking files, timers, DNS & TCP in Ring 3."),
    ("tech", "csharp-userland.md", "C# di Ring 3 (bflat, ELF & RustCLR)", "C# in Ring 3",
     "Alur kompilasi NativeAOT bflat, pemuat ELF, shim `bzstart` & runtime managed.",
     "How C# runs in user-space: bflat NativeAOT, ELF loader, `bzstart` & RustCLR."),
    ("tech", "app-framework.md", "Framework & Manifest Aplikasi", "App Framework & Manifest",
     "Model 4 varian aplikasi, format `app.manifest`, SDK & syscall jendela.",
     "Unified 4-variant app model, manifest schema, SDK & windowing syscalls."),
    ("tech", "system-services.md", "Layanan Sistem (VFS, Init & Jaringan)", "System Services",
     "VFS, manajer layanan paralel berdasar dependensi, async I/O & jaringan.",
     "VFS, dependency-ordered parallel init manager, async I/O & network stack."),
    ("tech", "desktop-environment.md", "Lingkungan Desktop & Kompositor", "Desktop Environment",
     "Kompositor jendela, window manager, mesin tema, ruang kerja & shell.",
     "Compositor, window manager, theme engine, virtual workspaces & desktop shell."),
    ("tech", "window-system.md", "Sistem Grafis & Jendela", "Graphics & Window System",
     "Tumpukan rendering framebuffer, zero-copy surface & manajemen jendela.",
     "Framebuffer rendering stack, zero-copy surfaces & window lifecycle."),
    ("tech", "design-reference/README.md", "Sistem Merek & Panduan Desain", "Design Reference & Brand System",
     "Logo SVG resmi, palet warna Kebun Dark/Light (`tokens.css`) & panduan UI.",
     "Official SVG logo suite, Kebun Dark/Light tokens & `Buitenzorg.UI` design guidelines."),
]


def rewrite_md_images(md_text: str, rel_doc: str, local_img_map: dict[str, str]) -> str:
    """Rewrites relative markdown image paths to local optimized WebP or raw GitHub URLs."""
    doc_dir = os.path.dirname(rel_doc).replace("\\", "/")

    def repl(match):
        alt, target = match.group(1), match.group(2).strip()
        if target.startswith(("http://", "https://", "data:", "#")):
            return match.group(0)
        # Resolve relative to Buitenzorg/docs/
        joined = os.path.normpath(os.path.join(doc_dir, target)).replace("\\", "/")
        if joined.startswith("img/"):
            sub = joined[4:]
            if sub in local_img_map:
                return f"![{alt}]({local_img_map[sub]})"
        if joined.startswith("marketing/"):
            return f"![{alt}]({RAW_OS_DOCS}/{joined})"
        if joined.startswith("../"):
            return f"![{alt}](https://raw.githubusercontent.com/DotNetVibeCoderz/Vibe_OS/main/Buitenzorg/{joined[3:]})"
        return f"![{alt}]({RAW_OS_DOCS}/{joined})"

    return re.sub(r"!\[([^\]]*)\]\(([^)]+)\)", repl, md_text)


def main():
    if os.path.exists(OUT_ASSETS):
        shutil.rmtree(OUT_ASSETS)
    os.makedirs(OUT_IMG, exist_ok=True)
    os.makedirs(OUT_MKT, exist_ok=True)
    os.makedirs(DATA_DIR, exist_ok=True)

    total_bytes = 0
    local_img_map = {}

    # 1. Convert curated OS screenshots
    screenshots_out = []
    for src_rel, dst_name, cat, t_id, t_en, d_id, d_en in OS_SCREENSHOTS:
        src_full = os.path.join(OS_IMG, *src_rel.split("/"))
        if not os.path.isfile(src_full):
            print(f"WARN missing OS img: {src_rel}")
            continue
        dst_full = os.path.join(OUT_IMG, dst_name)
        max_w = 1280 if cat != "wallpaper" or dst_name == "wp-gallery.webp" else 960
        w, h, sz = save_webp(src_full, dst_full, max_w=max_w, quality=82)
        total_bytes += sz
        web_rel = f"assets/os/img/{dst_name}"
        local_img_map[src_rel] = web_rel
        screenshots_out.append({
            "id": dst_name.replace(".webp", ""),
            "category": cat,
            "src": web_rel,
            "width": w,
            "height": h,
            "titleId": t_id,
            "titleEn": t_en,
            "descId": d_id,
            "descEn": d_en,
        })

    # 2. Convert curated OS marketing posters (ID & EN variants)
    marketing_out = []
    converted_mkt_cache = {}
    for mid, cat, src_id_rel, src_en_rel, t_id, t_en, d_id, d_en in OS_MARKETING:
        def ensure_mkt(rel_path: str, tag: str) -> str | None:
            if rel_path in converted_mkt_cache:
                return converted_mkt_cache[rel_path]
            full = os.path.join(OS_MKT, *rel_path.split("/"))
            if not os.path.isfile(full):
                return None
            out_name = f"{mid}-{tag}.webp" if src_id_rel != src_en_rel else f"{mid}.webp"
            out_full = os.path.join(OUT_MKT, out_name)
            _, _, sz = save_webp(full, out_full, max_w=1200, quality=80)
            nonlocal total_bytes
            total_bytes += sz
            web_p = f"assets/os/marketing/{out_name}"
            converted_mkt_cache[rel_path] = web_p
            return web_p

        web_id = ensure_mkt(src_id_rel, "id")
        web_en = ensure_mkt(src_en_rel, "en")
        if not web_id and not web_en:
            print(f"WARN missing OS marketing: {mid}")
            continue
        marketing_out.append({
            "id": mid,
            "category": cat,
            "srcId": web_id or web_en,
            "srcEn": web_en or web_id,
            "titleId": t_id,
            "titleEn": t_en,
            "descId": d_id,
            "descEn": d_en,
            "bilingualArt": src_id_rel != src_en_rel,
        })

    # 3. Export OS showcase JSON
    showcase = {
        "osVersion": "v1.0 + v2.x Sulur",
        "repoUrl": "https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg",
        "docsRepoUrl": BLOB_OS_DOCS,
        "screenshots": screenshots_out,
        "marketing": marketing_out,
    }
    with open(os.path.join(DATA_DIR, "os-showcase.json"), "w", encoding="utf-8") as f:
        json.dump(showcase, f, ensure_ascii=False, separators=(",", ":"))

    # 4. Build OS Documentation JSON (50+ real Markdown docs, EN + ID where available!)
    docs_out = []
    for cat, rel_en, t_id, t_en, sum_id, sum_en in DOC_CATALOG:
        en_full = os.path.join(OS_DOCS, *rel_en.split("/"))
        if not os.path.isfile(en_full):
            print(f"WARN missing OS doc: {rel_en}")
            continue
        rel_id = rel_en[:-3] + ".id.md" if rel_en.endswith(".md") else rel_en
        id_full = os.path.join(OS_DOCS, *rel_id.split("/"))
        has_id = os.path.isfile(id_full)

        en_md = rewrite_md_images(open(en_full, "r", encoding="utf-8", errors="replace").read(), rel_en, local_img_map)
        id_md = rewrite_md_images(open(id_full, "r", encoding="utf-8", errors="replace").read(), rel_id, local_img_map) if has_id else en_md

        slug = rel_en.replace("/", "-").replace(".md", "").lower()
        docs_out.append({
            "slug": slug,
            "category": cat,
            "fileEn": rel_en,
            "fileId": rel_id if has_id else rel_en,
            "hasNativeId": has_id,
            "githubEn": f"{BLOB_OS_DOCS}/{rel_en}",
            "githubId": f"{BLOB_OS_DOCS}/{rel_id if has_id else rel_en}",
            "titleId": t_id,
            "titleEn": t_en,
            "summaryId": sum_id,
            "summaryEn": sum_en,
            "contentEn": en_md,
            "contentId": id_md,
        })

    docs_payload = {
        "totalDocs": len(docs_out),
        "nativeIdCount": sum(1 for d in docs_out if d["hasNativeId"]),
        "categories": [
            {"key": "start",   "id": "Mulai Cepat",              "en": "Start Here"},
            {"key": "install", "id": "Instalasi & Perangkat",    "en": "Install & Hardware"},
            {"key": "dev",     "id": "Pengembangan & Bahasa",    "en": "Dev & Languages"},
            {"key": "desktop", "id": "Desktop, Shell & Media",   "en": "Desktop, Shell & Media"},
            {"key": "tech",    "id": "Arsitektur & Referensi",   "en": "Architecture & Reference"},
        ],
        "docs": docs_out,
    }
    docs_json_path = os.path.join(DATA_DIR, "os-docs.json")
    with open(docs_json_path, "w", encoding="utf-8") as f:
        json.dump(docs_payload, f, ensure_ascii=False, separators=(",", ":"))

    print(f"Built os-showcase.json: {len(screenshots_out)} OS screenshots, {len(marketing_out)} marketing posters")
    print(f"Built os-docs.json: {len(docs_out)} docs ({docs_payload['nativeIdCount']} with native ID .id.md), {os.path.getsize(docs_json_path)/1024:.1f} KiB")
    print(f"Total OS WebP assets: {total_bytes / (1024 * 1024):.2f} MiB")


if __name__ == "__main__":
    main()
