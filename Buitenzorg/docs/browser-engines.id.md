# Evaluasi Mesin Peramban untuk Buitenzorg OS

[English](browser-engines.md) · ← [Peramban](browser.id.md) · [Indeks dokumentasi](README.id.md)

Buitenzorg OS saat ini menyertakan **Peramban** (`userland/browser`), peramban native berbasis `netsurf-switch` + QuickJS-ng + curl/Mbed TLS + FreeType/HarfBuzz + patch mesin 595 KB (`userland/browser/engine.patch`), menghasilkan satu ELF statis **6,8–8,1 MB** per arsitektur (`x86_64`, `aarch64`, `riscv64`).

Walau Peramban terbuka dalam sekejap dan mulus membuka Wikipedia, GitHub, dokumentasi, berita, dan aplikasi web ringan, ia memiliki batasan bawaan arsitektur NetSurf (belum mendukung `<video>`/`<audio>`, WebGL/WebAssembly, JS + layout masih satu thread, HTTP/1.1 saja, dan SPA berat seperti YouTube belum berjalan).

Dokumen ini mengevaluasi seluruh kandidat mesin peramban native modern (2025–2026) terhadap **batasan nyata arsitektur Buitenzorg OS**.

---

## Batasan Arsitektur Buitenzorg OS

| Batasan | Kondisi Buitenzorg OS Saat Ini |
|---|---|
| **Model proses** | ELF userland proses-tunggal; `userland/posix` menyediakan musl, pthread, futex, soket, `poll`, `epoll` (`epoll_create1`/`epoll_ctl`/`epoll_wait`/`epoll_pwait2`), `mmap` — **tanpa `fork`/`exec`/IPC multi-proses Unix `SCM_RIGHTS`** |
| **Format biner** | ELF statis non-PIE, di-link ke `libbz.a` (musl + syscall Buitenzorg) |
| **Grafis** | Blit framebuffer software (`WIN_BLIT` / permukaan tanpa salin); 3D opsional (`GFX3D`/V3D/virgl), **bukan tumpukan OpenGL/Vulkan/Wayland/X11 desktop penuh** |
| **Arsitektur** | `x86_64`, `aarch64` (Raspberry Pi 4 + QEMU), `riscv64` |
| **Ukuran & RAM** | Partisi `/disk` FAT32 & ISO pemasang 77 MiB; target RAM umum 512 MiB–2 GiB |
| **Lisensi** | Open-source, bisa dikompilasi lintas-arsitektur tanpa biner tertutup |

---

## Matriks Perbandingan Kandidat (2025–2026)

| Mesin | Bahasa | Perkiraan Ukuran (statis musl) | Render Software | Proses Tunggal | Fitur Web Modern / SPA | Usaha Porting | Kesimpulan |
|---|---|---|---|---|---|---|---|
| **NetSurf + QuickJS-ng** *(Peramban saat ini)* | C | **7–8 MB** | Software 2D native | Ya | Baik untuk situs berita/dok/JS ringan; tanpa video/WASM/SPA berat | **Selesai** (3 arsitektur) | **Tetap default ringan saat ini** |
| **Servo** (`servo` crate + SpiderMonkey + Stylo + `vello_cpu`) | Rust + C++ (SpiderMonkey) | **45–85 MB** (stripped, tanpa WebGL/XR) | **`vello_cpu` (CPU 2D) + SWGL** | Ya (mode embedder) | **Tinggi** — SpiderMonkey ES2025 + WASM, Stylo CSS Grid/Flexbox/`:has()`, HTML5 | **Menengah–Tinggi** (2–4 minggu, x86-64/ARM64 dulu) | **Kandidat terbaik untuk web modern penuh** |
| **Blitz** (`Stylo` + `Taffy` + `Parley` + `vello_cpu`) + QuickJS-ng / Boa | Rust murni (+ C QuickJS) | **14–25 MB** | **`vello_cpu`** (CPU SIMD cepat) | Ya | **CSS/Layout: Sangat baik**; **JS/DOM: Masih awal** (harus tulis binding DOM sendiri) | **Menengah** (CSS cepat; WebIDL DOM penuh berbulan-bulan) | **Upgrade layout <25 MB terbaik, belum SPA penuh** |
| **WPE WebKit** | C++ (WebKit + JSC) | 60–120+ MB | Fallback Cairo/Skia CPU | Sulit (multi-proses WebProcess + NetworkProcess) | **Penuh** (setara Safari) | **Sangat Tinggi** (berbulan-bulan; asumsi glibc, GLib/ICU/libsoup) | **Tidak disarankan** |
| **Ladybird** (`LibWeb` + `LibJS`) | C++23 + Rust | 80–150+ MB | Skia CPU | Tidak (IPC multi-proses soket Unix) | Berkembang (alpha 2026) | **Sangat Tinggi** (multi-proses, Skia, C++23, FFmpeg, SQLite) | **Belum cocok di-embed ke OS hobi** |
| **Chromium / Blink / CEF** | C++ | 300–500+ MB | SwiftShader (berat) | Tidak (wajib multi-proses Mojo IPC) | **Penuh** | **Tidak realistis** | **Ditolak** |
| **Lightpanda** | Zig + V8 | ~25 MB | **Tidak ada** (khusus headless) | Ya | Hanya scraping headless | N/A | **Tidak cocok** (tidak punya renderer gambar) |
| **Gosub** | Rust | Kecil | Eksperimental | Ya | Sangat awal | Tinggi (mesin belum matang) | **Terlalu dini** |
| **Ultralight / Sciter** | C++ | 15–30 MB | Ya | Ya | Baik | Tertutup / berbayar | **Ditolak** (lisensi & arsitektur) |

---

## Analisa Mendalam

### 1. Mengapa Chromium, WPE WebKit, dan Ladybird Tidak "Minimum Effort"
- **Chromium / Blink / CEF** menuntut ratusan syscall Linux (`clone`, `pidfd`, `seccomp`, `memfd_create`, `SCM_RIGHTS`), tumpukan Skia/ANGLE/Ozone, biner >300 MB, dan RAM beberapa gigabita. Tidak cocok untuk kernel mikro/hibrida tanpa multi-process sandbox Linux.
- **WPE WebKit** jauh lebih ramping dari Chromium, namun tetap arsitektur multi-proses C++20 yang terikat erat pada GLib, GObject, libsoup, ICU, dan internal glibc (`StackBounds`) yang terkenal sulit dikompilasi statis dengan `musl`.
- **Ladybird** bersih secara arsitektur, tetapi memecah `WebContent`, `RequestServer`, dan `ImageDecoder` ke proses terpisah lewat soket Unix, serta menarik Skia, FFmpeg, SQLite, dan toolchain C++23+Rust.

### 2. Mengapa **Servo** Kini Paling Layak — Terobosan 2025–2026
Catatan lama sebelumnya menilai Servo terlalu berat karena butuh OpenGL dan lapisan POSIX lengkap. **Dua kemajuan besar mengubah peta tersebut:**
1. **Di sisi Servo:** Servo kini tersedia sebagai pustaka embeddable di `crates.io`, mendukung mode satu proses, dan mengadopsi **`vello_cpu`** (rasterizer 2D CPU berbasis SIMD murni Rust) serta fallback SWGL — **tidak lagi wajib OpenGL hardware**.
2. **Di sisi Buitenzorg OS:** `userland/posix` kini sudah memiliki **`epoll` penuh (`epoll_create1`, `epoll_ctl`, `epoll_wait`, `epoll_pwait2`)** di atas musl, pthread, futex, soket, dan `mmap` (ditambahkan bersamaan dengan dukungan bahasa Blood) — tepat seperti yang dibutuhkan Rust `std` dan loop event jaringan.

**Sisa pekerjaan untuk port Servo:**
- **Ukuran biner:** Bahkan dengan WebGL/WebGPU/WebXR/GStreamer dimatikan + `opt-level = "z"` + LTO + strip, SpiderMonkey + Stylo tetap sekitar **45–85 MB** (dibanding 8 MB pada Peramban saat ini). Ini berdampak pada ukuran ISO pemasang dan waktu muat di QEMU TCG / Raspberry Pi.
- **Kompilasi silang SpiderMonkey (`mozjs_sys`):** Membangun C++ SpiderMonkey secara statis ke sysroot `musl` Buitenzorg membutuhkan host Linux/WSL2 dan konfigurasi khusus non-JIT pada arsitektur target.
- **Lapisan jendela:** Menyambungkan trait embedder Servo ke `WIN_CREATE` + `WIN_BLIT` + input Buitenzorg (~1.000–2.000 baris Rust).

### 3. Blitz + QuickJS-ng / Boa (Alternatif Rust Ringan <25 MB)
**Blitz** (ekosistem Dioxus) memadukan **Stylo** (mesin CSS penuh milik Firefox/Servo), **Taffy** (Flexbox & CSS Grid), **Parley** (shaping teks kompleks), dan **`vello_cpu`** dalam biner satu proses **~14–25 MB**. Kekurangannya: Blitz secara sengaja tidak membawa mesin JS/DOM browser penuh, sehingga menyambungkan ribuan API WebIDL DOM ke QuickJS/Boa justru membutuhkan usaha pemeliharaan jangka panjang lebih besar dibanding memakai Servo yang sudah menyertakan SpiderMonkey + WebIDL lengkap.

---

## Rekomendasi & Peta Jalan Dua Tahap

Tidak ada mesin "kelas Chromium berukuran <15 MB dengan effort minimal" di dunia open-source saat ini. Strategi paling efektif untuk Buitenzorg OS:

1. **Jangka Pendek (Aktif Sekarang):**
   - Pertahankan **Peramban (`PERAMBAN.ELF`, 7–8 MB)** sebagai satu-satunya peramban utama di seluruh menu pada `x86_64`, `aarch64`, dan `riscv64`.
   - Sembunyikan/pensiunkan `MWeb` dari menu pengguna (tetap simpan `MWEB.DLL` hanya sebagai fallback bila `PERAMBAN.ELF` belum dibangun dan sebagai pustaka tata letak HTML internal untuk *Baca*).
   - Perkuat `engine.patch` secara bertahap: aktifkan HTTP/2 (`nghttp2` di curl), kontrol form `<input type="range|color|date">`, selektor `:has()`, dan `outline`.

2. **Milestone Berikutnya ("Peramban 2" — Web Modern Penuh):**
   - Port **Servo** mode embedder satu proses dengan renderer **`vello_cpu` / SWGL** di atas `userland/posix` (`musl` + `epoll` + `libbz.a`) untuk `x86_64` dan `aarch64`.
   - Distribusikan sebagai paket opsional berkapabilitas penuh (`peramban-servo.bzpkg` di Pasar atau bawaan image desktop berkapasitas ≥256 MiB), sementara Peramban 8 MB tetap menjadi pilihan super-ringan untuk ISO dan perangkat terbatas.

---

*Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*
