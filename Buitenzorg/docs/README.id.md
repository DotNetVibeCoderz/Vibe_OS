# Dokumentasi

Indeks dokumentasi lengkap **Buitenzorg OS**. Dokumen tersedia dalam **English**
dan **Bahasa Indonesia**; spec teknis dan tracker perencanaan di root repo dalam
**Bahasa Indonesia** (ditandai *ID* di bawah).

[English](README.md) · **Bahasa Indonesia** · ← Kembali ke [README proyek](../README.id.md).

## Mulai di sini

| Dokumen | Isi |
|---|---|
| [**Tutorial**](tutorial.id.md) | Panduan berurutan nol→app: build → keliling desktop → shell → bikin app → debug/profil → keluar QEMU. **Baca ini dulu.** |
| [Getting Started](getting-started.id.md) | Prasyarat, quickstart satu perintah, alur harian, dan troubleshooting. |
| [App Pertama](first-app.id.md) | Dua cara membuat app (SDK & native), katalog library bawaan, dan aturan zerolib yang wajib diketahui tiap penulis app. |

## Jalankan & pasang

| Dokumen | Isi |
|---|---|
| [Pemasang OS Bootable (*Pasang Buitenzorg*)](installer.id.md) | ISO pemasang hibrida BIOS+UEFI untuk USB dan VM: partisi, format, multi-boot dengan Windows/Linux, dan tayangan fitur beranimasi. |
| [Jalankan di VM](run-in-vm.id.md) | Konversi image lalu jalankan di VMware Player, VirtualBox, atau Hyper-V. |
| [Daftar uji perangkat](hardware-test-checklist.id.md) | Yang dijalankan dan difoto di laptop dan Pi 4 untuk perubahan yang tak bisa dibuktikan QEMU. |
| [Pasang di Hardware](install-hardware.id.md) | Tulis image ke stik USB dan boot mesin fisik (BIOS/UEFI), dengan tabel kompatibilitas yang jujur. |
| [Kernel baru di Pi tanpa cabut kartu SD](raspberry-pi-ci.id.md) | `bz pi update`: kernel lewat jaringan, boot sekali dijaga watchdog, dipakai hanya bila lulus; CI di runner self-hosted. |
| [Buitenzorg Studio](studio.id.md) | IDE di dalam OS: proyek dari 52 template, editor kode, Jalankan (F5), Keluaran, Masalah, Terminal. |
| [C# Script (`.csx`)](csharp-script.id.md) | C# tanpa build: engine bytecode untuk C# tingkat atas, konsol dan UI (`Ui.Window`), 16x lebih cepat dari interpreter pohon. |
| [Compiler C# di Perangkat](csharp-compiler.md) | `csc`: Roslyn di dalam Buitenzorg mengompilasi berkas dan proyek `.csproj`, mengunduh paket NuGet, dan menjalankan hasilnya (bahasa Inggris). |
| [Aplikasi UI JS/TS/Python](script-ui.id.md) | Aplikasi berjendela tanpa C#: `window`, `button`, `text`, ... gaya immediate mode, berjalan sebagai proses sendiri. |
| [Terminal](terminal.id.md) | Warna, emoji, dan program satu layar penuh; tombol, 16 skema warna dan racikan sendiri, membaca masukan di C, Zig, dan .NET, terminal di dalam app. |
| [Shell & Skrip](shell.id.md) | Edit baris, pipe/redirect, variabel, coreutils, alias, skrip `.SH` dengan if/for/while, profil saat mulai. |
| [bz-link: perangkat yang berjalan dari PC](bz-link.id.md) | `bz deploy` app atau skrip ke OS yang sedang berjalan (tanpa build ulang image), `bz run`/`shell`/`push`/`pull`/`logs` lewat jaringan. |
| [Paket (`.bzpkg`)](packages.id.md) | Satu berkas yang memasang aplikasi (.NET, JS, TS, Python, C, Zig, Rust) begitu dibuka: membuatnya dengan `bz pack`, VS Code, Magic App Generator, atau Studio, memasang, menghapus, format, dan aturan keamanannya. |
| [Wadah (kontainer)](containers.id.md) | `wadah`: jalankan program di salinan sistemnya sendiri, dengan batas jaringan, memori, CPU, dan cakram. |
| [Membaca, labirin 3D, CHIP-8](entertainment.id.md) | Baca (EPUB/TXT), Labirin Kebun (3D ray-cast), emulator CHIP-8 dengan dua program orisinal, mode game. |
| [I/O asinkron](async-io.id.md) | `AIO_OP`, ring bergaya io_uring untuk program ring 3: berkas, timer, DNS dan TCP tanpa menunggu; API untuk C dan C# native. |
| [Program C, SDL2 dan DOOM](c-programs.id.md) | Runtime C (`userland/c`) dan subset SDL2-nya; DOOM dengan Freedoom di ketiga arsitektur. |
| [Program POSIX](posix.id.md) | Pustaka C musl di Buitenzorg: thread, soket, `poll`, `mmap` untuk program yang ditulis buat Linux. |
| [Program Rust](rust.id.md) | Proyek Cargo dengan crate `bz`: konsol, berkas, heap, jendela. |
| [Program Blood](blood.id.md) | Workspace Blood di atas `userland/posix` (musl + `epoll`) dengan SDK native `bz` (x86-64 dan ARM64). |
| [Fitur desktop](desktop-features.id.md) | Notifikasi dan pusat notifikasi, pencarian global, resolusi / ukuran teks / paket ikon / paket tema (disimpan di DESKTOP.CFG), permukaan tanpa salin, vsync, layar penuh. |
| [Fon](fonts.id.md) | Fon TrueType / OpenType untuk desktop, terminal dan app; memilihnya, katalog, `font` / `bz font install`. |
| [Peramban](browser.id.md) | Peramban native: tab, CSS modern, JavaScript, aplikasi web di jendela sendiri; mesinnya dan cara membangunnya. Lihat juga [evaluasi mesin peramban](browser-engines.id.md). |
| [Internet dan peramban web](internet.id.md) | `nslookup`, unduhan, Wi-Fi, firewall, dan `Buitenzorg.Net` (DNS, TCP, TLS, HttpClient) untuk program. |
| [Remote desktop, layanan, dan aplikasi saat mulai](remote-desktop.id.md) | VNC dan RDP ke layar ini, menyalakan/mematikan layanan dan antarmuka I/O, aplikasi yang berjalan setelah desktop tampil. |
| [Suara dan media](media.id.md) | Musik, Video dan Gambar, mixer kernel (stream per program, volume per aplikasi), WAV, MediaPlayer dan gambar PNG/JPEG/GIF untuk program. |
| [Game dan Buitenzorg.Game](games.id.md) | Ular, Ranjau, Bata, Balok, Kartu, dan framework game 2D (loop fixed-timestep, event tombol mentah, partikel, skor tertinggi). |
| [Debugging & Profiling](debugging.id.md) | Attach GDB ke kernel yang berjalan, dan profiler zona berbasis TSC. |

## Tangkapan layar: aplikasi skrip

| | |
|---|---|
| [![Form JS / TS / Python](img/script-ui-templates.png)](script-ui.id.md) | [![C# script](img/csharp-script-forms.png)](csharp-script.id.md) |
| Form pendaftaran, Pong, kalkulator BMI ([Aplikasi UI JS/TS/Python](script-ui.id.md)) | Buku kontak, daftar tugas, grafik ([C# script](csharp-script.id.md)) |
| [![Gambar dan utilitas](img/studio-ui-templates.png)](studio.id.md) | [![Studio](img/studio.png)](studio.id.md) |
| Spirograf, mandala, Pomodoro ([template Studio](studio.id.md)) | [Buitenzorg Studio](studio.id.md) |

## Referensi teknis

| Dokumen | Isi |
|---|---|
| [**Referensi Desain & Sistem Merek**](design-reference/README.id.md) | Paket logo SVG resmi, token warna Kebun Gelap/Terang (`tokens.css`/`tokens.json`), tipografi, pedoman `Buitenzorg.UI`, serta template slide presentasi 16:9 & dokumen A4 siap pakai. |
| [Syscall ABI](abi.id.md) | Tabel syscall v1, struct lintas-batas, model keamanan pointer, dan aturan evolusi. |
| [C# di Ring 3](csharp-userland.id.md) | Cara C# berjalan di user-space: pipeline bflat, ELF loader, dan shim `bzstart`. |
| [App Framework](app-framework.id.md) | Model aplikasi, manifest, SDK, dan window syscall. |
| [System Services](system-services.id.md) | VFS, service/init manager, async I/O, dan jaringan. |
| [Desktop Environment](desktop-environment.id.md) | Compositor, window manager, tema, workspace, dan shell. |
| [Graphics & Window System](window-system.id.md) | Stack rendering dan manajemen window. |
| [Komputasi GPU & LLM Lokal](ai-compute.id.md) | Model bahasa GGUF di perangkat (`llm`), GEMV `COMPUTE_OP` dan backend compute V3D. |
| [Subsistem AI & Power](ai-power.id.md) | Subsistem LLM / CV / GenAI lokal, Model Manager, dan power management. |

## Perencanaan & riwayat (root repo)

| Dokumen | Isi |
|---|---|
| [PLAN.md](../PLAN.md) *(ID)* | Roadmap produk, per-versi (v0.1 → v1.x). |
| [Progress.md](../Progress.md) *(ID)* | Tracker checklist per-fitur (selesai / sebagian / belum). |
| [CHANGELOG.md](../CHANGELOG.md) *(EN)* | Riwayat rilis per codename versi. |
| [requirements.md](../requirements.md) *(ID)* | Spec teknis penuh; §17 adalah checklist pengembangan. |
| [CONTRIBUTING.md](../CONTRIBUTING.md) *(EN)* | Standar koding dan alur kontribusi. |

---

*Buitenzorg OS dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*
