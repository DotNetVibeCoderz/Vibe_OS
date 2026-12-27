# PLAN.md — Roadmap Pengembangan Produk Buitenzorg OS

> Roadmap produk berorientasi versi. Sumber desain teknis: [requirements.md](requirements.md).
> Status tracking detail per-fitur: [Progress.md](Progress.md).
>
> Codename versi mengikuti pertumbuhan tanaman (penghormatan Kebun Raya Bogor):
> benih → akar → batang → tunas → dahan → daun → kanopi → kembang → serbuk →
> buah → cahaya → nalar → lapis → babel → matang → panen → rilis → rimba.
>
> **Dibuat oleh Gravicode Studios — dipimpin oleh Kang Fadhil.**

---

## Ringkasan Status

| Fase | Versi | Codename | Fokus | Status |
|---|---|---|---|---|
| Fondasi | v0.1 | Benih | Bootloader + kernel minimal | ✅ Selesai |
| Fondasi | v0.2 | Akar | Kernel core (memori, scheduler, syscall, IPC) | ✅ Selesai |
| Fondasi | v0.3 | Batang | Driver + storage + boot 4 media | ✅ Selesai |
| Runtime | v0.4 | Tunas | Managed runtime bring-up (C# di ring 3) | ✅ Selesai |
| Sistem | v0.5 | Dahan | VFS, service manager, async I/O, networking | ✅ Selesai |
| UI | v0.6 | Daun | Compositor + window manager | ✅ Selesai |
| UI | v0.7 | Kanopi | Desktop environment, terminal, tema, workspace | ✅ Selesai |
| App | v0.8 | Kembang | App framework + SDK + window syscall | ✅ Selesai |
| App | v0.9 | Serbuk | Web/Widget app, System.Drawing, Task Manager | ✅ Selesai |
| App | v0.10 | Buah | Theme engine, 8 tema, package manager | ✅ Selesai |
| GPU/UX | v0.11 | Cahaya | GPU compute + desktop polish (screensaver, personalisasi, micro-interaction, window controls) | ✅ Selesai |
| AI/Power | v0.12 | Nalar | Subsistem AI-native + Hugging Face; power (shutdown/restart/sleep) | ✅ Selesai |
| VM | v0.13 | Lapis | Virtualization (VMM tipe-2 + virtio + snapshot) | ✅ Selesai |
| Polyglot | v0.14 | Babel | JS/TS + Python runtime (interpreter bersama) | ✅ Selesai |
| Runtime | v0.15 | Matang | Managed runtime C#: PAL + heap + model memori GC + Buitenzorg.Bcl | 🟡 Jalur managed (RustCLR) lengkap: GC reklamasi, async/await, EH ✓; jalur native (bflat): async/await ✓, GC reklamasi ✓, EH ✓ (2026-11-21) |
| Rilis | v0.16 | Panen | Drawing + UI + audio + preloaded suite 8 app + optimization pass | ✅ Selesai |
| **Rilis** | **v1.0** | **Buitenzorg** | **Stable release x86-64** | ✅ **Rilis 2026-11-05** (PC fisik: Dell Latitude 7290; Hyper-V nyata belum diuji) |
| DevEx | pra/pasca-v1.0 | — | Developer Workstation: IDE, terminal, package manager, debug & deploy remote | ✅ Selesai (2026-11-08; debugger C# managed tingkat sumber 2026-12-13, semua thread + objek + evaluate 2026-12-16; compiler C# di dalam OS `csc` 2026-12-16; build paralel Roslyn, `csc` di ARM64/RISC-V dan evaluate yang menjalankan getter/metode 2026-12-18); sisa: operator di evaluate |
| Media | pasca-v1.0 | — | Multimedia, internet, game 2D/3D & hiburan | ✅ Selesai (2026-11-25); VP9 ✓ 2026-12-16; sisa: AV1, webcam UVC |
| Multi-arch | v1.x | Rimba | ARM64 + RISC-V (QEMU `virt`) + CI matrix | ✅ M0–M5 selesai (2026-11-02) |
| Raspberry Pi | v1.x | Pucuk | Raspberry Pi 4 & 5 (perangkat keras nyata) | 🟡 R1–R4 + R6 ✓ di Pi 4 fisik (Wi-Fi, audio HDMI/jack, V3D 3D + compute); R5 (Pi 5) menunggu papan |
| Ragam perangkat | v2.x | Sulur | Ponsel, tablet, TV, jam tangan, HMI/IoT | 🟡 S0–S8 di QEMU (S2, S8 selesai); `boot.img` untuk HP Android siap (2026-12-15); perangkat fisik belum |
| Sistem berkas | pasca-v1.0 | — | Nama panjang VFAT; exFAT baca-tulis; NTFS (termasuk terkompresi), ext2/3/4 (replay jurnal), UDF, ISO 9660 baca; semua partisi MBR (termasuk logical)/GPT di-mount | ✅ 2026-12-15/16; tulis ext2/3/4 + HFS+ baca + tulis NTFS (file/folder baru, hapus, ganti nama, memperbesar; tanpa memecah B-tree) ✅ 2026-12-20; APFS baca, HFS+ terkompresi + jurnal, NTFS folder ukuran berapa pun (dicek `chkdsk`) ✅ 2026-12-23; sisa: daftar atribut NTFS, menulis APFS/HFS+; belum diuji di disk fisik |
| Grafis C# | pasca-v1.0 | — | System.Drawing, SkiaSharp, Avalonia 11, Al-Qur'an (teks kanan-ke-kiri, tafsir, unduh surah) | ✅ 2026-12-13 (popup Avalonia 2026-12-14, tafsir 2026-12-15; `LockBits`, `SKPath.Op`, efek path, SkSL, PDF 2026-12-16); `CreateXps` 2026-12-19, PDF vektor 2026-12-23; sisa: GPU untuk Skia |

Legend: ✅ selesai · 🟡 sebagian · 🔜 sedang/berikutnya · ⏳ direncanakan *(status dirapikan 2026-12-14)*

---

## Sudah Tercapai (v0.1 – v0.16)

Kernel Rust boot dari BIOS & UEFI di QEMU pada 4 media (IDE/AHCI/NVMe/USB),
dengan: manajemen memori + paging + heap, scheduler kooperatif (preemptive
opsional), IPC, syscall ABI, driver IDE + FAT (read/write), mouse & keyboard
PS/2, VFS, service/init manager, async I/O io_uring-style, stack jaringan
(Ethernet/ARP/IPv4/ICMP loopback). Di atasnya: runtime C# NativeAOT berjalan di
ring 3, desktop environment penuh (compositor, window manager, terminal +
shell, tema dark/light, 4 virtual desktop), app framework, dan (v0.9)
**keempat varian app** (console/desktop/web/widget), library grafik
**`Buitenzorg.Drawing`** bergaya System.Drawing, serta **Task Manager**
(daftar proses + sumber daya + kill). v0.15–v0.16 menambah heap managed +
thread + futex + **Buitenzorg.Bcl**, renderer `Buitenzorg.Drawing`, toolkit
`Buitenzorg.UI`, audio AC'97, desktop shell (Start menu/ikon/tray), dan suite 8
app. Detail per-fitur: [Progress.md](Progress.md).

### Catatan v0.9 "Serbuk" (selesai)
- **Buitenzorg.Drawing** (`bzdraw.cs`): `Graphics`/`Pen`/`Brush`/`Color`/`Point`/
  `Rectangle`, bentuk (line/rect/ellipse fill+outline), `DrawString`/`DrawChars`.
  Draw op baru di window ABI (LINE/ELLIPSE/FILL_ELLIPSE/RECT). Demo: app Paint.
- **Task Manager** (`taskmgr.cs`): registry proses kernel (`process.rs`) +
  akuntansi CPU-time, ABI `PROC_LIST`/`PROC_KILL`/`SYS_STAT`, UI daftar proses +
  uptime/heap/RAM + bar, dan kill task (demo: kill `idle-demo`).
- **Varian app**: Widget (`widget.cs`, ter-dock di widget board) + WebView
  (`webview.cs`, mini renderer subset HTML) melengkapi console/desktop.
- *Belum (backlog)*: engine HTML/CSS/JS penuh, ~~tab terpisah + Details di Task
  Manager~~ (✓ 2026-11-24: Proses/Kinerja/Detail), template SDK web/widget, kill app lain (butuh multi-proses).
  *(`Bitmap`/`GraphicsPath`/`Font` sudah ada di `bzgfx.cs` sejak v0.16.)*

### Catatan v0.10 "Buah" (selesai)
- **Theme engine** (`theme.rs`): design token warna + style (border thickness,
  title flat/beveled/tab, shadow none/soft/hard-offset, desktop flat/gradient).
  Compositor merender per style. **8 tema** (Neo Brutalism, Clean, Material,
  Bento, Classic Linux, Classic Windows, Sun, BeOS) + dark/light; live switch
  via `theme <nama|cycle|list>`.
- **Package manager** (`pkg.rs`): registry paket + `bz install/remove/list/
  search`; `run` di-gate oleh status terpasang.
- *Belum (backlog)*: `.theme` package + theme SDK, hot-reload dari file, icon
  pack, sandbox/dependency, update paket. *(App store GUI ✓ v0.16.)*

---

## 🍎 v0.10 — "Buah" · Theme Engine, 8 Style & Package Manager ✅
Theme engine (design tokens + style), 8 tema bawaan + dark/light, package
manager (install/remove/list) + app registry. *(Tercapai — `.theme` kustom,
hot-reload, icon pack, sandbox/dependency menyusul.)*
**Milestone:** install app dari registry + ganti antar 8 tema live. ✅

## ⚡ v0.11 — "Cahaya" · GPU Compute & Desktop Polish ✅

Selesai: compute API (backend CPU, interface siap GPU) + penyempurnaan desktop
(screensaver, personalisasi, micro-interaction, kontrol window + rounded).
Driver GPU hardware nyata masih backlog (interface sudah siap).

### Catatan v0.11 "Cahaya" (selesai)
- **Compute API** (`compute.rs`): SAXPY/blend, backend CPU (SIMD-friendly),
  enum Backend Cpu/Gpu (GPU menyusul). "compute API siap untuk AI (v0.12)".
- **Screensaver** (`screensaver.rs`): 6 saver gaya Win 3.1/98 (Starfield,
  Mystify, 3D Pipes, Marquee, Bouncing, Blank); idle ~12s, dismiss on input.
- **Personalization**: `wallpaper.rs` (bawaan + BMP gambar user dari VFS),
  shell `settings/bg/saver/cursor/anim/theme`; kursor besar/normal.
- **Micro-interactions** (`wm.rs`): hover highlight tombol, click ripple
  beranimasi, loop desktop kontinu; `anim off` = reduce motion.
- **Kontrol window**: min/max/close di tiap window + sudut membulat + state
  normal/minimized/maximized + restore dari taskbar.
- **Bugfix laten**: `enter_user` re-enable interrupts setelah app ring-3 keluar
  (IF dulu tetap mati → timer mati di desktop loop → desktop interaktif rusak
  sejak v0.4).
- *Belum (backlog)*: driver GPU hardware + compositor GPU + zero-copy,
  animasi buka/tutup window, app Personalization GUI, simpan preferensi ke VFS,
  display resolusi/scaling.

### 11.x Rincian (ref)

### 11.1 Akselerasi GPU
- Driver GPU (Rust) + HAL grafis; compositor akselerasi GPU (animasi, transparansi).
- Compute API (abstraksi Vulkan/WebGPU-style) untuk workload paralel (dipakai AI v0.12).
- Fallback CPU (SIMD) bila GPU tak tersedia; zero-copy antara app ↔ GPU memory.

### 11.2 Screen Saver
- **Framework screensaver**: aktif setelah idle (tak ada input mouse/keyboard) sesuai timeout; nonaktif saat ada input.
- **Screensaver bawaan bergaya klasik** (Windows 3.1 / 98):
  - *Starfield / Flying Through Space* — bintang melesat dari titik pusat.
  - *Mystify* — poligon garis memantul warna-warni.
  - *3D Pipes* — pipa tumbuh 3D-ish mengisi layar.
  - *Marquee* — teks bergulir (scrolling text).
  - *Bouncing / Beziers* — kurva/objek memantul.
  - *Blank / Fade* — layar gelap sederhana.
- Idle detection di kompositor; screensaver di-render sebagai overlay full-screen.
- Konfigurasi: pilih screensaver, timeout, preview (via app Personalization).

### 11.3 Personalization & Display Settings (app)
App pengaturan untuk mengkustomisasi tampilan:
- **Desktop background**: pilih dari **wallpaper bawaan** (beberapa gradient/pattern/gambar) *atau* **file gambar milik user** (mis. dari VFS `/disk`, `/ram`).
- **Screensaver**: pilih jenis + timeout + tombol preview.
- **Theme**: pilih dark/light + 8 tema (v0.10), accent color.
- **Kursor**: gaya & ukuran kursor (mis. classic/besar), efek kursor.
- **Display**: info/atur resolusi framebuffer, scaling, orientasi (bila didukung).
- **Opsi lain**: efek animasi on/off, transparansi window, sudut membulat on/off.
- Preferensi disimpan (VFS) agar persist antar-boot (bila FS write siap).

### 11.4 Micro-interactions (UI/UX)
Menjadikan UI terasa hidup & responsif:
- **Hover**: highlight tombol/kontrol window/taskbar saat kursor di atasnya.
- **Klik**: feedback tekan (ripple/bevel), animasi tombol.
- **Window**: animasi buka/tutup/minimize/maximize (scale/fade), bayangan dinamis.
- **Kursor**: efek (trail halus, ripple klik, animasi loading).
- **Transisi**: fade saat ganti tema, slide saat pindah workspace.
- **Taskbar**: hover preview, indikator window aktif beranimasi.
- Hormati opsi "reduce motion" (bisa dimatikan di Personalization).

### 11.5 Kontrol Window (rounded + minimize/maximize/close)
- **Tombol title bar** di setiap window app: **minimize** (ke taskbar), **maximize/restore** (isi workspace), **close**.
- **State window**: normal / minimized / maximized (klik taskbar untuk restore).
- **Sudut membulat** (rounded window corners) — dengan anti-alias bila memungkinkan.
- Interaksi mouse: klik tombol → aksi; double-click title bar → maximize/restore.

**Milestone v0.11:** desktop & animasi dipercepat GPU; compute API siap untuk AI;
screensaver aktif saat idle; app Personalization mengatur background/tema/
screensaver/kursor; window punya tombol minimize/maximize/close + sudut membulat;
micro-interaction (hover/klik/transisi) aktif.

## 🧠 v0.12 — "Nalar" · Subsistem AI-Native & Power Management ✅

Selesai: subsistem AI (LLM/CV/GenAI toy-scale nyata + Model Manager Hugging
Face-style) plus manajemen daya (Shutdown/Restart/Sleep, shutdown teruji QEMU).

### Catatan v0.12 "Nalar" (selesai)
- **AI System API** (`ai.rs`): `llm_complete` (model bigram char-level nyata,
  jalan di kernel/CPU), `vision_edges` (deteksi tepi Sobel), `genai_image`
  (text-to-image prosedural). Shell `ask <prompt>`.
- **Model Manager** (`model.rs`): galeri gaya Hugging Face (TinyLlama, phi-2,
  whisper, trocr, sd-turbo, + model bawaan) dengan metadata; `bz model
  list/pull/info`.
- **Power** (`power.rs`): parser ACPI (RSDP dari bootloader → FADT → PM1a_CNT,
  scan DSDT `\_S5`); Shutdown (ACPI + fallback QEMU port 0x604/0xB004, VBox —
  **teruji: QEMU power off**), Restart (ACPI reset + kbd-controller + triple-
  fault), Sleep (light: blank + `hlt` sampai input). Shell `shutdown/restart/
  sleep` + `bz power`.
- *Belum (backlog)*: LLM skala produksi (GGUF/ONNX + GPU/NPU), inference
  scheduler, CV/GenAI audio/video, download model nyata (multi-GB), sandbox
  model, ACPI S3, power menu GUI + konfirmasi, flush/save-state sebelum power.

### 12.1 Subsistem AI-Native (ref)
LLM engine lokal (GPU/NPU), computer vision, GenAI image/audio/video, inference
scheduler, Model Manager + galeri Hugging Face, AI System API. Memanfaatkan
compute API (v0.11). **Milestone:** LLM lokal jalan & unduh model; app memakai AI API.

### 12.2 Power Management (Shutdown / Restart / Sleep)
Kontrol daya sistem, dari UI (menu Start/power) dan CLI (`bz power ...`), plus
API syscall agar app bisa memicu.
- **Shutdown (Matikan)** — matikan mesin lewat **ACPI** (parse FADT → PM1a_CNT,
  DSDT → nilai SLP_TYP `\_S5`; tulis SLP_TYP|SLP_EN). Fallback QEMU (port 0x604 /
  0xB004) untuk dev/VM.
- **Restart (Mulai Ulang)** — reboot via **ACPI reset register**, fallback ke
  reset keyboard-controller (port 0x64 ← 0xFE), lalu triple-fault sebagai upaya
  terakhir.
- **Sleep (Tidur / Suspend)** — hemat daya: mulai dari *light sleep* (blank layar
  + `hlt` CPU sampai ada input, mirip standby), lalu **ACPI S3** (suspend-to-RAM,
  simpan/restore konteks) — *ada sejak 2026-12-20 di PC (`suspend`, `s3.rs`;
  teruji di QEMU + SeaBIOS, belum di hardware)*.
- **Flush sebelum daya berubah** — sinkronkan VFS/disk & beri sinyal app agar
  simpan state sebelum shutdown/restart/sleep.
- **UI**: item power di shell/taskbar/Start (Shutdown, Restart, Sleep) dengan
  konfirmasi; **CLI**: `bz power off|restart|sleep`.
- **Prasyarat**: parser ACPI minimal (RSDP → RSDT/XSDT → FADT), dan (untuk S3)
  penyimpanan konteks + wake vector.

**Milestone v0.12:** LLM lokal jalan & unduh model dari Hugging Face; app memakai
AI API; sistem bisa **Shutdown, Restart, dan Sleep** (dari UI & `bz power`),
teruji di QEMU.

## 📦 v0.13 — "Lapis" · Virtualization ✅
Deteksi hardware VT-x/AMD-V (CPUID + MSR) dengan **fallback VMM software** —
sebuah **virtual CPU "BZVM"** (fetch/decode/execute, register, memori linier,
stack, port I/O virtio, virtual disk RAM, snapshot/restore penuh) yang
**benar-benar menjalankan guest OS mini "NanoOS"**. Virtualization Manager
(`vmm.rs`) + shell `vm list/create/start/snapshot/restore/remove` + `bz vm`,
`bz virt`. Driver native VMX/SVM (VMXON/EPT/VMCB) tetap backlog (nested HW tak
diekspos QEMU/TCG). **Milestone tercapai:** NanoOS boot, komputasi, cetak lewat
virtio console, baca host-tick via guest tools, lalu halt — snapshot terverifikasi.

## 🗣️ v0.14 — "Babel" · Polyglot App Support ✅
Runtime polyglot **di dalam OS** (`script.rs`): satu interpreter tree-walking
dengan AST/evaluator/**binding API seragam** (`print`/`console.log` → host
`emit` yang sama), front-end **JavaScript**, **TypeScript** (transpile nyata:
strip `interface`/`type`/anotasi `: Tipe` → JS), dan **Python** (subset,
indentasi). Fungsi+rekursi, if/else, while, for (C-style & `range()`), operator,
konkatenasi string. Shell `script <lang> [file]` + `js/ts/py` + `bz script`;
template app `sdk/templates/{js,ts,python}-app`. **Milestone tercapai:** program
sama (fib) di JS/TS/Python jalan berdampingan app C# — semua cetak fib(10)=55.
*(Engine V8/CPython penuh & app polyglot ring-3 native = backlog CoreCLR/GC.)*

## 🧩 v0.15 — "Matang" · Managed Runtime C# Lengkap (GC + .NET BCL) — *sebagian besar tercapai*
> **Status 2026-11-01:** inc 1–7 + `bzbcl2.cs` (IO/Encoding/Regex/Globalization/
> Diagnostics/Net-UDP/Tasks/Timers) selesai & terverifikasi. **GC statics ✓
> (2026-11-06):** shim menjalankan inisialisasi static NativeAOT (region GC-static
> di `__ReadyToRunHeader`) sebelum `Main` → field `static` referensi, delegate
> dan lambda jalan (`statics.cs`, `MILESTONE: STATICS OK`). **Cast + interface +
> array referensi ✓ (2026-11-06):** shim mengimplementasikan `RhTypeCast_*`,
> dispatch interface dan `RhpStelemRef` kovarian; `bzbcl3.cs` (Func/Action,
> Interlocked, TimeSpan, Guid lewat syscall `RANDOM`, LINQ generik OrderBy/
> GroupBy/Distinct) → `MILESTONE: BCL3 OK`. **Exception ✓ (2026-11-21):** bflat
> mematikan `EmitEHInfo` untuk zerolib, jadi program kini dikompilasi `bflat
> build-il` (C# → IL) + **ILCompiler 8.0.26 upstream** (IL → kode dengan
> `.eh_frame`, LSDA, tabel klausa; `scripts/prepare-ilc.*`, SHA-256 dipatok);
> dispatcher dua tahap di shim (`bzeh.rs`: unwinder CFI DWARF, klausa bertipe /
> filter / finally / fault, funclet, `throw;`, exception di dalam catch dan
> finally) → `exc.cs`, 13 cek, `MILESTONE: EXCEPTIONS OK` di x86-64 dan ARM64;
> `bzexc.cs` (System.Exception + tipe umum) ikut di setiap program, `await`
> melempar ulang exception task yang gagal.
> **Dua jalur C# (status 2026-11-19):** jalur **managed** RustCLR (`CLRHOST.ELF`,
> sejak 2026-11-02) sudah memberi C# lengkap -- GC mark-sweep yang mereklamasi,
> try/catch/finally, async/await, thread, LINQ, reflection (Conformance 515 cek).
> Yang dibahas di bawah adalah jalur **native** bflat/zerolib. **async/await ✓
> (2026-11-19):** `bzasync.cs` (Task/Task<T>, builder, awaiter, event loop
> `BzAsync`: Yield/Delay/WhenAll/WhenAny/Task.Run) → `MILESTONE: ASYNC OK`; ikut
> memperbaiki bug lama shim (flag MethodTable 0x20 = "punya pointer GC", bukan
> optional fields). **GC yang mereklamasi ✓ (2026-11-21):** `bzgc.rs`,
> mark-sweep tak-memindah di balik `RhpNewFast`/`RhpNewArray` (blok 64 KiB,
> kelas ukuran 16 B .. 8 KiB, objek besar = deretan blok; root konservatif =
> data/bss + stack + register callee-saved; array dipindai hanya bila
> MethodTable berisi referensi) → `gc.cs`: 128 MiB sampah, 18 koleksi, 187 MiB
> dibebaskan, puncak commit 14 MiB, `MILESTONE: GC OK` di x86-64 dan ARM64;
> `BzGC.Collect()` sungguhan. **Sisa jalur native:** koleksi saat thread lain
> hidup (sekarang dilewati), pemeriksaan zerolib (null/indeks/bagi nol/cast)
> sebagai exception yang bisa ditangkap, thread pool.
> **Increment 1 ✓:** fondasi **PAL memori** — syscall user `MMAP/MPROTECT/MUNMAP`
> (ABI 13–15, arena `memory.rs`), diverifikasi dari C# ring-3 (`matang.cs`).
>
> **Increment 2 ✓:** **thread ring-3 kooperatif** — syscall `THREAD_CREATE/JOIN/
> EXIT` (ABI 16–18). Tiap thread = kernel task dengan SYSCALL kernel stack
> sendiri (terpisah dari stack interrupt TSS, jadi tak ada tabrakan), konteks
> longjmp/user-rsp per-thread di-swap saat context switch; app non-thread tak
> terpengaruh. Diverifikasi dari C# (`thread.cs`: main+worker menaikkan counter
> bersama 2×1000 lalu join → `MILESTONE: THREAD OK`, lolos 4-media). Juga
> memperbaiki bug clobber register syscall (`r8/r9/r10`).
>
> **Increment 3 ✓:** **PAL sync + TLS + clock** — syscall `FUTEX_WAIT/WAKE`
> (ABI 19–20, state scheduler **Blocked** → blok sejati bukan busy-yield),
> `THREAD_SELF` (21, fondasi pthread_self/TLS), `CLOCK_MONO` (22, TSC). Shim
> `bz_mutex_lock/unlock` di atas futex. Diverifikasi dari C# (`sync.cs`: 2 worker
> rebutan mutex + uji **mutual-exclusion** sejati [stamp id di CS + yield] +
> thread-self benar + clock monotonik → `MILESTONE: SYNC OK`, lolos 4-media).
>
> **Increment 4 ✓:** **managed heap** — `new` / array / generic instance kini
> JALAN di ring-3 C# (zerolib `new`/`RhpNewArray` lewat `SystemNative_Malloc`,
> kini heap bump **tumbuh via mmap** + zeroed) + libc `malloc/free/calloc/realloc`
> (fondasi PAL CoreLib). Diverifikasi (`heap.cs`: `new int[100000]` [paksa
> pertumbuhan mmap] + linked-list objek + `Pair<T>` generic → `MILESTONE: HEAP
> OK`, lolos 4-media). *(Static reference fields masih belum — GC statics.)*
>
> **Increment 5 ✓:** **model memori GC** — `mmap PROT_NONE` = **reserve lazy**
> (tanpa frame), `mprotect` = **commit on-demand** (`memory.rs`), persis yang
> dibutuhkan GC .NET untuk memesan heap besar di muka. Diverifikasi (`gcmem.cs`:
> reserve 256 MiB lazy [tak OOM] + commit halaman → `MILESTONE: GCMEM OK`, lolos
> 4-media).
>
> **Increment 6 ✓:** **Buitenzorg.Bcl** — pustaka gaya .NET tulisan-sendiri di C#
> (`userland/hello-csharp/bzbcl.cs`) di atas heap inc4: `BzList<T>` generik,
> **LINQ** (`Where/Select/Sum`), **StringBuilder** (dgn output angka dinamis),
> **BitConverter**, **Base64**. Nyata & dipakai app ring-3 (bukan CoreLib resmi).
> Diverifikasi (`bcl.cs`: LINQ sumOfSquares=120, base64=`eFY0Eg==` → `MILESTONE:
> BCL OK`, lolos 4-media). *(Gotcha: konversi method-group→delegate di-cache di
> GC static [belum jalan] → pakai **function pointer** `delegate*<int,bool>`.)*
>
> **Investigasi CoreLib asli:** `--stdlib:dotnet` default link **dinamis ke
> glibc** + butuh glue entry internal bflat (`__managed__Startup`/`RhInitialize`)
> → link statik-freestanding manual = reverse-engineering; boot penuh = usaha
> multi-sesi (fault startup GC/EEType/cctor). Ditunda; jalur tulisan-sendiri
> dipilih utk nilai nyata sekarang.
>
> **Increment 7 ✓ (perluasan Bcl):** `BzStack<T>`, `BzQueue<T>` (circular),
> `BzIntMap<V>` (Dictionary int-keyed, open-addressing), LINQ `Count/Any/All/
> Max/Min`, `BzStringBuilder.AppendHex`. Diverifikasi (`bcl.cs` → `count(even)=5
> max=9 min=0 stack/queue/map=111`, `MILESTONE: BCL OK`, lolos 4-media).
> **Berikutnya:** lanjut perluas Bcl (HashSet, Dictionary<K,V> generik, sortir,
> lebih banyak format) atau lanjut ke v0.16 "Panen". Link CoreLib asli
> dijadwalkan sebagai **eksperimen pasca-v1.0** (lihat bawah).

Menaikkan app C# dari **zerolib (tanpa GC)** ke **.NET managed penuh** — runtime
yang "matang". Ini "make-or-break" Layer 4 dan **prasyarat** preloaded suite
(v0.16) yang kaya. Jalur: **NativeAOT + BCL penuh dulu** (`bflat --stdlib:dotnet`
/ ILC), **CoreCLR/JIT menyusul**.

- **GC + managed heap** untuk app ring-3 (ganti bump allocator zerolib dengan
  GC bawaan NativeAOT; init GC statics; syscall alokasi/commit/free halaman
  gaya mmap untuk user-space).
- **PAL (Platform Abstraction Layer)** untuk runtime .NET: memori, thread,
  sinkronisasi (mutex/condvar/futex), TLS, waktu presisi tinggi, environment,
  **exception unwinding** (EH funclets / DWARF).
- **Thread ring-3 sungguhan** (sekarang app kooperatif satu-satu) + primitif
  sync + **thread pool** — fondasi Multithreading/Timers/Tasks.
- **BCL penuh** → membuka: **Generics, Tuple, Collections** (List/Dictionary/
  HashSet/Queue/Stack), **LINQ**, **Regex**, **StringBuilder** + string
  interpolation, **ToString/format**, **Encoding** (UTF8/Unicode, **Base64**
  via `Convert`, **BitConverter**), **DateTime/TimeSpan/Guid**.
- **System.Threading**: Thread, ThreadPool, **Timer**, lock/Monitor,
  Interlocked, ManualResetEvent, dll.
- **Tasks & async/await (TPL)**: Task/Task<T>, `async`/`await`,
  SynchronizationContext di atas thread pool.
- **Streams / System.IO**: MemoryStream + FileStream di atas VFS kernel.
- **Uji kontrak + sample**: app C# yang benar-benar memakai GC + generics +
  LINQ + Regex + StringBuilder + Base64/Encoding + collections + Threads/Tasks/
  async + Streams, **diverifikasi jalan di ring 3 (QEMU)**.
- **(Menyusul) CoreCLR/JIT + reflection penuh + Reflection.Emit** — untuk
  skenario dinamis yang tak bisa NativeAOT (dibatasi trimming).
- **Jalur managed lewat RustCLR (RustNetRuntime)** — keputusan 2026-11-02: C#
  punya **dua jalur**: *native* (bflat/NativeAOT, cepat, tanpa GC) dan
  *managed* (RustCLR: re-implementasi CoreCLR di Rust — interpreter IL + GC +
  RustBCL — sebagai program ring-3 `CLRHOST.ELF`, DLL `dotnet build` jalan
  apa adanya, netral arsitektur). *(Increment 1 ✓ 2026-11-02: host di
  x86-64/ARM64/RISC-V, `CLR OK` + suite ModernSyntax 35/35. Increment 2 ✓:
  thread sungguhan (RustCLR `threads` + `rustclr-thread`; syscall
  `FUTEX_WAIT_TIMEOUT`/`CLOCK_NANOS`; futex per address space) → Conformance
  488/488 di ARM64/RISC-V. Increment 3 ✓: interop GUI lewat `Buitenzorg.App`
  (P/Invoke → host CLR, marshalling di host), `run app.dll` + menu Mulai, app
  jam `HELLOGUI.DLL` — `CLR GUI OK` di ketiga arsitektur. Buitenzorg.UI ✓:
  toolkit gaya Avalonia + folder **Managed Apps** berisi versi managed dari app
  contoh — `MANAGED UI OK` + `MANAGED APPS OK`; lihat `docs/managed-apps.md`.)*

**Milestone:** app C# ber-GC memakai LINQ/Regex/StringBuilder/Base64/
Collections/Tasks-async/Streams berjalan & terverifikasi di QEMU.

## 🌾 v0.16 — "Panen" · Preloaded Suite & Optimization Pass ✅
Dibangun **di atas BCL v0.15**. Utilities, multimedia, AI apps, games, themes,
productivity, store bawaan; optimization pass (fast boot, fast I/O, startup,
footprint, SIMD); benchmark regresi di CI. **Milestone:** OS ringan & cepat,
siap pakai.
> **Progres suite ✓ (mulai, `panen_suite_demo`):** **Kalkulator**
> (`calc.cs`→CALC.ELF) — `Buitenzorg.UI` Grid 4×4 tombol ter-tema (digit biru,
> operator oranye; rounded+gradient+shadow) di atas display numerik (render
> angka via `Graphics.DrawChars` char[], tanpa managed string); klik didispatch
> lewat `Button.Tag` ke engine `Calc`. Verified simulasi `12+3=`→15 →
> `MILESTONE: CALC OK` (IDE) + `SUITE OK` (4-media); screenshot
> `docs/img/desktop-calc.png`. **+ 2048** (`game2048.cs`→G2048.ELF) — game
> geser-ubin: `Board2048:UIElement` papan 4×4 (ubin rounded berwarna per-nilai +
> angka DrawChars) + engine slide/merge; verified `2+2`→4, `4 4 8 8`→`8 16` →
> `MILESTONE: GAME OK`, screenshot `docs/img/desktop-2048.png`. **+ Jam**
> (`clock.cs`→CLOCK.ELF) — jam analog (face AA + 12 tick + jarum jam/menit/detik
> rotasi `SinFx/CosFx`) + digital HH:MM:SS (DrawChars) → `MILESTONE: CLOCK OK`,
> screenshot `docs/img/desktop-clock.png`. **+ Piano** (`piano.cs`→PIANO.ELF)
> — keyboard 1 oktaf (tuts putih berlabel + tuts hitam) → klik main nada via
> `Buitenzorg.Audio` `Mixer.Beep`; verified arpeggio C-E-G-C → `MILESTONE:
> PIANO OK`, screenshot `docs/img/desktop-piano.png`. **+ App Store**
> (`store.cs`→STORE.ELF) — store front: `StoreView` katalog app (nama +
> kategori + badge TERPASANG/TERSEDIA) + tombol PASANG/HAPUS → `MILESTONE:
> STORE OK`, screenshot `docs/img/desktop-store.png` — **terhubung ke `pkg.rs`**
> via syscall `PKG_LIST`/`PKG_SET` (ABI 27-28 + `PkgInfo`), install nyata gating
> `run`, diverifikasi baca-ulang registry. **+ File Manager** (`filemgr.cs`→
> FILES.ELF) jelajah VFS via syscall `FS_LIST` (ABI 29 + `FsEntry`; mount/file,
> path bar + navigasi) → `MILESTONE: FILES OK`, screenshot desktop-files.png.
> **+ Text Editor** (`editor.cs`→EDITOR.ELF) editor multi-baris (`TextArea`
> buffer+caret+wrap, Type/Newline/Backspace) + Menu → `MILESTONE: EDITOR OK`,
> screenshot desktop-editor.png. **+ Image Viewer** (BMP/JPEG). **Suite kini 8 app** (semua kategori:
> productivity/game/utilitas/multimedia/store). **+ Optimization pass:** pangkas Sleep
> animasi demo → boot 69.8s→58.5s (~16%). **Fix penting:**
> Heisenbug `from_raw_parts` atas memori user (laten, dipicu geser layout kernel
> saat menambah suite demo) — di-harden dgn `copy_user_bytes` (read_volatile) di
> semua syscall string. App `/disk` hanya jalan di media IDE (driver ATA-PIO).

### 🎨 Framework grafis & UI (prasyarat suite)
> **Progres ✓:** **renderer software client-side** (`bzgfx.cs`) + **kernel BLIT
> op** (ABI draw_op 7): app menggambar ke `Bitmap` managed (semua primitif di C#)
> lalu blit 1-syscall ke window — model kompositor WPF/Avalonia. Sudah:
> `Bitmap`/`Color`/`Graphics` (Fill/DrawRectangle, DrawLine tebal, Circle/Ellipse,
> FillPolygon scanline, gradient, DrawImage, **alpha blending**). Verifikasi
> `draw.cs` → `MILESTONE: DRAW OK` (4-media) + screenshot
> `docs/img/desktop-drawing.png`. **+ transform 2D** (`Matrix` Translate/Scale/
> Rotate, sin/cos fixed-point), **`GraphicsPath`** (MoveTo/LineTo/AddRectangle/
> AddEllipse + FillPath/DrawPath), **BMP 24-bit load/save** (round-trip) — semua
> terverifikasi (`draw.cs`, kotak cyan ter-rotasi di screenshot). *(Gotcha kernel:
> JANGAN buat `&[u32]` slice dari pointer user memory — LLVM asумsikan region
> dereferenceable/immutable → korupsi boot; baca per-pixel `read_volatile`.)*
> **+ DrawString + Font 8×8 embedded + MeasureString** (teks dirender ke Bitmap),
> **SetClip/ResetClip**, **FillHatch** (6 pola), **DrawImageScaled** — semua
> terverifikasi (screenshot menampilkan teks "BUITENZORG.DRAWING", hatch, clip,
> gambar ter-skala). **+ Enhance visual ✓:** **FillRoundedRectangle**/
> **DrawRoundedRectangle** (sudut anti-alias via coverage), **FillRoundedGradientV**
> (tombol bergradasi + sudut membulat), **DrawShadow** (drop shadow lembut
> berlapis), **FillGradientH/FillGradient**, **FillCircleAA** — untuk mempercantik
> tampilan UI (diterapkan ke kontrol di Pendalaman UI). Diverifikasi (`draw.cs` →
> MILESTONE DRAW OK, 4-media). **Buitenzorg.Drawing ~selesai (usable-complete).**
> Menyusul (opsional): Region non-rect, PNG, texture brush, Pen dash, AA garis/teks
> penuh, font-pack penuh.
- **`Buitenzorg.Drawing` selengkap `System.Drawing`.** Lengkapi API: `Graphics`
  (transform/clip, `DrawImage`, `DrawPath`, `DrawString` + `Font`/`FontFamily`,
  `MeasureString`, gradient/`LinearGradientBrush`/`TextureBrush`, antialias/blend
  mode), `Pen` (width/dash/cap/join), `Brush` (solid/gradient/hatch), `Bitmap`
  (per-pixel, `LockBits`, load/save PNG/BMP), `Color` (named + HSL + alpha),
  `GraphicsPath`, `Region`, `Matrix`, `Point`/`Rectangle`/`Size` (F & int),
  `Image` (resize/crop/rotate). Target: mesin gambar 2D setara System.Drawing.
- **`Buitenzorg.UI` — toolkit UI gaya WPF/Avalonia.** Ringan & performa tinggi.
  > **Progres ✓ (increment 1–3, `bzui.cs`):** model retained (`UIElement` visual
  > tree, anak via linked-list) + layout Measure/Arrange (StackPanel V/H +
  > Padding/Spacing, **Grid** fixed+star, **Canvas** absolut; explicit
  > Width/Height menang atas stretch) + hit-testing (virtual) + **event mouse**
  > (`UIHost.Mouse`: hover Enter/Leave, press/capture/click/drag) + **set kontrol
  > lengkap-dasar** (TextBlock, Button, CheckBox, ProgressBar, Border, Slider,
  > RadioButton+RadioGroup, ListBox, TextBox, Menu, **ComboBox**, **TabControl**,
  > **TreeView**, **ScrollViewer**, **DataGrid**) + compositor software (render
  > tree ke Bitmap via Drawing, blit 1-syscall, `UIHost`). Diverifikasi (`ui.cs`
  > dua window: dasar + "Lanjutan" combo/tab/tree/scroll/grid → `MILESTONE: UI
  > OK`, screenshot `docs/img/desktop-ui.png`). *(Gotcha zerolib: store referensi
  > ke elemen OBJECT-ARRAY (`stelem.ref`→RhpStelemRef) fault → pakai linked-list;
  > `string ==` butuh `op_Equality` yg tak ada → banding by-reference / manual.)*
  > **Increment 4 ✓ Pendalaman UI:** (a) **popup/overlay layer** — ComboBox
  > dropdown dirender di atas seluruh tree + di-hit-test lebih dulu (`RenderPopup`/
  > `PopupHitTest`/`UIHost.WalkPopupHit`), memperbaiki "last-hit-wins"; (b) **tema
  > visual** — kontrol memakai primitif Drawing baru (Button rounded+gradient+
  > shadow, Slider/ProgressBar pill+gradient+thumb AA, CheckBox/Radio/ComboBox
  > rounded/AA) untuk tampilan modern (screenshot desktop-ui.png). Menyusul:
  > Dialog/ToolTip/menu popup berlapis, data-binding/MVVM, animasi 60fps, GPU.
  - **Model retained + tree visual/logical**, layout (Stack/Grid/Dock/Wrap/
    Canvas), `Measure`/`Arrange`, DPI-aware.
  - **Komponen lengkap:** Button, TextBox, CheckBox, RadioButton, Slider,
    ComboBox, ListBox, TreeView, TabControl, Menu, ScrollViewer, ProgressBar,
    ToolTip, Dialog/Window, DataGrid, Toggle, dsb.
  - **Data-binding + MVVM** (INotifyPropertyChanged, Command), **styles/templates**
    + integrasi **theme engine** (`theme.rs`), **XAML-like** markup (opsional) -- ✓ 2026-12-19: `Buitenzorg.UI.Xaml` + contoh `mxaml`, `docs/xaml.md`.
  - **Rendering halus + animasi:** compositor retained, dirty-region, double-buffer,
    easing/storyboard, transisi, **60 FPS**, hemat memori.
  - **Akselerasi GPU:** backend render lewat **compute/GPU API** (`compute.rs`,
    `Backend::Gpu`) — path CPU sebagai fallback; **lightweight & high-performance**.
- **Milestone:** app suite digambar & dianimasikan mulus via `Buitenzorg.UI`
  di atas `Buitenzorg.Drawing`, dengan akselerasi GPU (fallback CPU).

### 🔊 Subsistem audio OS (prasyarat multimedia)
  > **Progres ✓ (`audio.rs` + `bzaudio.cs`):** driver **AC'97** — enumerasi PCI
  > (kelas 0x04/0x01), cold-reset codec, mixer (master + PCM-out volume),
  > **playback speaker** PCM 16-bit stereo 48 kHz lewat **DMA bus-master** (BDL).
  > ABI: `AUDIO_STAT`/`AUDIO_SET_VOLUME`/`AUDIO_TONE`/`AUDIO_PLAY` (23–26) +
  > mirror C# + kontrak + `docs/abi.md`. Library `Buitenzorg.Audio` (`Mixer`,
  > `Tone`) + **panel pengaturan** `audiopanel.cs` (Buitenzorg.UI: slider
  > volume + checkbox mute + tombol tes nada, terhubung ke `Mixer`).
  > Diverifikasi (kernel tone 440 Hz DMA + `audio.cs` volume round-trip 45→45 +
  > PCM stream → `MILESTONE: AUDIO OK`; `audiopanel.cs` slider→35 / mute→0 →
  > `MILESTONE: AUDIO PANEL OK`, 4-media). Menyusul: mic capture, IRQ, Intel
  > HDA, mixer per-app, pilih perangkat, meter, widget volume taskbar.
- **Driver audio kernel** (Rust): HDA/AC'97 (QEMU `intel-hda`/`ac97`) →
  playback speaker ✓ + capture mic; ring buffer + mixer ✓; IRQ/DMA (DMA ✓).
- **ABI audio** (syscall): ✓ stat/volume/tone/play (PCM), format 48 kHz stereo
  16-bit; menyusul open/read-stream + mixer per-stream.
- **Layanan audio** (C#): `Buitenzorg.Audio` ✓ playback + **kontrol volume**
  (master) + mute + tone/PCM; menyusul record, per-app, pilih perangkat, meter.
- **UI pengaturan audio** ✓ (dasar): panel `Buitenzorg.UI` slider/mute/tes-nada
  terhubung ke `Mixer` (`audiopanel.cs`); menyusul pilih perangkat + widget.
- **UI pengaturan audio:** panel volume/perangkat/mute di desktop (pakai
  `Buitenzorg.UI`), plus widget volume + shortcut.
- **Milestone:** OS memutar nada/PCM ke speaker & merekam dari mic (di QEMU),
  dengan kontrol volume dari UI.

## 🧑‍💻 Developer Experience & Onboarding (dokumentasi + tooling)
Agar siapa pun — termasuk orang awam — bisa menjalankan & mengembangkan OS ini.
- **Getting-started ramah pemula** (`docs/getting-started.md`): langkah demi
  langkah dari nol (pasang dependency → build → boot di QEMU), plus
  troubleshooting umum. Untuk **jalur cepat**: skrip **`scripts/quickstart.ps1`**
  (Windows) & **`scripts/quickstart.sh`** (Linux/macOS) yang **memasang semua
  dependency otomatis** (Rust nightly + target, .NET SDK, QEMU, bflat) lalu
  build + boot OS di QEMU dengan satu perintah.
- **Panduan bikin app pertama** (`docs/first-app.md`): dari template SDK →
  tulis kode → build → jalankan di OS; plus **katalog contoh app** yang bisa
  dibuat memakai library built-in (`Buitenzorg.Drawing`/`UI`/`Audio`/`Bcl`) —
  mis. kalkulator, game, jam, piano, editor, dsb (dengan cuplikan kode).
- **Jalankan di VM lain** (`docs/run-in-vm.md` + skrip): konversi image mentah
  ke **VMware** (`.vmdk`) & **Oracle VirtualBox** (`.vdi`) via `qemu-img`, plus
  berkas konfigurasi/`.vmx` dan langkah setup — `scripts/make-vm-images.ps1`/`.sh`.
- **Ekstensi VS Code** (`sdk/vscode-extension`): verifikasi & lengkapi — buat
  proyek (+ **pemilih template**), build & run, validasi manifest, **deploy**,
  dan **debugging DAP** (saat ini baru dideklarasikan, adapter belum ada).
- **Milestone:** pengguna baru bisa `quickstart` → OS jalan di QEMU dalam
  hitungan menit; developer bisa scaffold + jalankan app pertama & bawa image
  ke VMware/VirtualBox mengikuti dokumentasi.

## 🖱️ Interaktivitas, Format Gambar & Desktop UX (pra-v1.0)
Item lanjutan sebelum v1.0 (permintaan 2026-07-24):
- **Keyboard input routing untuk app interaktif:** saat app ring-3 berjalan
  dari shell (`run editor` / `run files`), ketikan pengguna dirutekan ke app
  (via syscall `KEY_READ`) alih-alih ke terminal — Text Editor bisa benar-benar
  mengetik/hapus/newline dan File Manager bisa navigasi dengan keyboard;
  demo boot tetap tersimulasi (non-blocking).
- **Dukungan JPG di `Buitenzorg.Drawing`:** cek status (saat ini hanya BMP
  24-bit) — evaluasi decoder JPEG baseline (Huffman + IDCT integer, tanpa
  float) untuk `Jpeg.Load`, dipakai Image Viewer & wallpaper; progressive JPEG
  menyusul.
- **Enhance UI/UX desktop OS — taskbar, start menu, desktop:** ambil inspirasi
  terbaik dari **macOS** (dock terpusat + ikon besar + magnify, menu bar atas,
  spotlight), **Ubuntu/GNOME** (activities overview, dash, workspace switcher
  visual), dan **Windows XP** (start menu dua kolom dengan app tersemat +
  daftar semua program, taskbar dengan jam/tray, tombol Start hijau ikonik).
  Kombinasikan: taskbar dengan tombol Start + pinned apps terpusat + tray
  (jam/volume), start menu dua panel (app terpasang dari `pkg.rs` + aksi
  power/settings), dan desktop dengan ikon app yang bisa diklik dua kali —
  memakai primitif `Buitenzorg.Drawing` (rounded/gradient/shadow/AA) di
  `wm.rs`/`theme.rs`.
- **Milestone:** editor menerima ketikan nyata di QEMU; JPG terbaca (atau
  keputusan terdokumentasi); desktop baru (taskbar+start menu+ikon) tampil dan
  bisa dipakai meluncurkan app.

## 🧺 Fitur kecil/sedang yang tersisa — dirampungkan (2026-11-22) ✅

- **Desktop:** notifikasi + pusat notifikasi (`NOTIFY` 73, lonceng di tray), pencarian global (kotak cari menu Start, `cari`), animasi buka/tutup jendela, klik dua kali bilah judul = maksimalkan, konfirmasi sebelum matikan/mulai ulang.
- **Pengaturan:** resolusi layar (std VGA, berlaku saat mulai berikutnya) + ukuran teks 100/110/125 %; tema, wallpaper, screensaver, kursor, skala, paket ikon dan resolusi disimpan di `/disk/DESKTOP.CFG`.
- **Pengembang:** template SDK `web-app`, `widget-csharp`, `game-csharp`, `game-js` (+ MagicAppGen `managed-game` / `js-game`), fungsi game untuk skrip UI (`keydown`, `sprite`, `hit`, `near`, `sound`), paket tema pihak ketiga (`/disk/THEMES/*.THM`) dan paket ikon (`/disk/ICONS/*.BIN`). MVVM sudah ada di Buitenzorg.UI.
- **Grafis:** permukaan shared-memory tanpa salin, vsync, layar penuh eksklusif (`WIN_CTL` 74); SDL dan DOOM memakainya.
- **C# native:** null / indeks / bagi nol / cast / array store / overflow menjadi exception (ZerolibPatch v8 + `FAULT_HANDLER` 75); GC berjalan dengan thread hidup (stop-the-world di safepoint).
- Belum diuji di perangkat keras: sumber vblank Intel; resolusi hanya untuk std VGA.

## 🪄 MagicAppGen — Magic App Generator (tools host, pra-v1.0)
Aplikasi desktop **Avalonia UI** (cross-platform, .NET) bernama **Magic App
Generator (MagicAppGen)**: code editor + asisten AI untuk men-generate aplikasi
Buitenzorg OS dari prompt.
- **Asisten AI "Jack - The Code Bender"** via **Semantic Kernel**; LLM yang
  didukung: **OpenAI, Claude (Anthropic), Gemini, Ollama** — setting (model,
  API key, endpoint, temperature, system prompt) disimpan di **app.config**
  dan bisa diubah dari UI (dialog Settings).
- **Kernel functions** agar AI bisa membuat app Buitenzorg dengan benar (UI +
  backend): pengetahuan template/API `Buitenzorg.Drawing`/`UI`/`Audio`/`Bcl` +
  gotcha zerolib (no static ref fields, linked-list bukan object[], DrawChars),
  scaffold project, tulis/baca file project, build via bflat + link, jalankan
  smoke/QEMU, validasi manifest. **Common functions:** SearchInternet
  (**Tavily**), ScrapeWebPage, MathCalculation, CheckDateTime, dan util lain
  yang diperlukan.
- **UI (modern):** code editor (show/hide line number) + **panel chat di kanan**
  (bisa attach gambar, resize width, hide/show; kirim dengan **Ctrl+Enter**
  atau tombol Send; tombol clear chat thread; **pilihan model LLM di bagian
  atas panel**). Menu + toolbar: New Project (Blank / **From Template** —
  beberapa template jenis app berbeda), Open Project/File, Close Project,
  Go To Line Number, Build, Run, Deploy, Exit; **pilihan bahasa pemrograman**
  di toolbar (default **C#**; JS/TS/Python menyusul sesuai polyglot OS).
  **Status bar + logs panel** di bawah untuk memantau proses & output build/run.
- Lokasi: `tools/MagicAppGen` (app host .NET, bukan app ring-3 OS).
- **Milestone:** dari prompt ("buatkan app catatan sederhana") Jack menghasilkan
  project C# Buitenzorg yang ter-build dan jalan di QEMU dari dalam MagicAppGen.
- **STATUS ✓ (2026-07-24): TERPASANG & JALAN.** net10.0 + Avalonia 11.2 +
  AvaloniaEdit + Semantic Kernel 1.61 (+ `Anthropic.SDK` sbg jembatan Claude).
  Semua fungsi UI di atas ada; 8 template proyek (5 C# + js/ts/python), dan
  **kelima template C# diverifikasi ter-compile dengan bflat `--stdlib:zero`**.
  Bukti: `dotnet build` lolos, app berjalan, screenshot `docs/img/magicappgen*.png`.
  Menyusul (opsional): syntax highlighting TextMate, diff/apply patch dari chat,
  tab multi-file, dan rantai build→run satu tombol dari editor.

## 📚 Kelengkapan BCL & Adopsi di App (pra-v1.0)
Melengkapi **`Buitenzorg.Bcl`** agar menutupi namespace .NET yang lazim dipakai
app, lalu memastikan app/widget/tool yang sudah ada benar-benar memakainya
(permintaan 2026-07-24). Semua ditulis sendiri di atas heap zerolib
(function-pointer bukan delegate, linked-list bukan `object[]`, tanpa static
ref field) sampai eksperimen `--stdlib:dotnet` pasca-v1.0 berhasil.
- **`System.IO`** (`BzFile`/`BzDir`/`BzPath`/`BzStream`): baca/tulis file lewat
  syscall `FS_READ`/`FS_LIST` (+ FS_WRITE bila perlu), enumerasi direktori &
  mount, gabung/pisah path, stream baca-tulis di atas buffer.
- **`System.Text`** (`BzEncoding`): UTF-8/ASCII encode-decode byte↔char,
  melengkapi `BzStringBuilder` yang sudah ada.
- **`System.Text.RegularExpressions`** (`BzRegex`): mesin regex backtracking
  kecil — literal, `.`, kelas `[...]`, `^`/`$`, `*`/`+`/`?`, alternasi `|`,
  grup, `IsMatch`/`Match`/`Replace`/`Split`.
- **`System.Globalization`** (`BzCulture`): format angka (pemisah ribuan,
  desimal), tanggal/waktu, upper/lower invariant.
- **`System.Diagnostics`** (`BzProcess`/`BzStopwatch`/`BzDebug`): daftar &
  kill proses lewat `PROC_LIST`/`PROC_KILL`, stopwatch dari `CLOCK_MONO`,
  assert/trace ke serial lewat `DEBUG_WRITE`.
- **`System.Management`** (`BzSystemInfo`): info mesin — uptime/heap/RAM dari
  `SYS_STAT`, info audio dari `AUDIO_STAT`, daftar paket dari `PKG_LIST`.
- **`System.Net` / `Sockets` / `Http`** (`BzIPAddress`/`BzSocket`/`BzHttp`):
  di atas stack loopback Ethernet/ARP/IPv4/ICMP yang ada; butuh syscall socket
  + UDP/TCP di kernel — kirim/terima datagram dulu, HTTP client minimal
  (GET/POST teks) menyusul saat TCP siap.
- **`System.Threading.Tasks`** (`BzTask`): task cooperative di atas
  `THREAD_CREATE`/`JOIN` + futex — `Run`/`Wait`/`WhenAll`, tanpa thread pool.
- **`System.Timers`** (`BzTimer`): timer periodik/one-shot di atas
  `CLOCK_MONO`, dipompa dari loop app atau thread.
- **`GC` (System)** (`BzGC`): `Collect`/`GetTotalMemory`/`AddMemoryPressure`
  di atas bump-heap shim (statistik nyata; reklamasi menyusul dgn GC penuh).
- **`Pkg`** (`BzPkg`): API paket sendiri — `List`/`IsInstalled`/`Install`/
  `Remove`/`Search` di atas `PKG_LIST`/`PKG_SET`.
- **Audit adopsi:** periksa ulang seluruh app & widget yang sudah dibuat
  (Kalkulator, Editor, File Manager, Image Viewer, Jam, Piano, 2048, App Store,
  Task Manager, Paint, widget, webview, panel audio) agar memakai fungsi BCL
  yang tersedia (bukan kode ad-hoc), begitu pula tool host (`bz` CLI, ekstensi
  VS Code, MagicAppGen) memakai library/template resmi.
- **Milestone:** `bcl2.cs` memverifikasi tiap namespace baru di ring-3 QEMU
  (`MILESTONE: BCL2 OK`) dan minimal beberapa app suite direfaktor memakainya.
- **STATUS ✓ (2026-07-24): library SELESAI & terverifikasi** (`bzbcl2.cs` +
  `bcl2.cs` -> `MILESTONE: BCL2 OK`, smoke 4-media LOLOS, 0 fault). Syscall
  baru `FS_WRITE`=32, `CLOCK_RTC`=33, `NET_SOCKET/BIND/SEND/RECV/CLOSE/INFO`=34..39
  (COUNT=40) + struct `RtcTime`/`NetDatagram`/`NetInfo`; kernel dapat modul
  `rtc.rs` (CMOS) dan **UDP di `net.rs`** (socket + checksum pseudo-header).
  **Dua batas yang jujur dan belum tertutup:** (1) `System.Net.Http` baru
  lapisan pesan (build request / parse response) karena kernel belum punya
  **TCP** — `sock_kind::STREAM` ditolak; (2) `BzGC.Collect()` mengembalikan
  `false` karena heap ring-3 masih bump-only (statistiknya nyata, kolektornya
  belum). Perangkat jaringan juga masih loopback (driver e1000 menyusul).
- **Audit adopsi ✓ (2026-07-24): SELESAI.** 14 app/widget diperiksa: **7 diadopsi**
  (`clock` → waktu CMOS sungguhan + tanggal, `taskmgr`/`widget` → `BzProcess`/
  `BzSystemInfo` [menghapus dua salinan struct ABI buatan sendiri], `store` →
  `BzPkg`, `filemgr` → `BzDir`, `imgview` → `BzFile`/`BzPath`, `editor` →
  Open/Save NYATA lewat `BzFile`), **7 sengaja tidak** (menautkan ~30 KB library
  hanya untuk satu formatter angka lokal = rugi). Tool host: MagicAppGen
  `GetApiReference("bcl")` + system prompt diperluas ke katalog `bzbcl2.cs`;
  `docs/first-app.md` dapat tabel namespace. **Dua bug ketemu lewat audit ini:**
  `build-hello-csharp.sh` (jalur Linux/CI) kehilangan `imgview` + `jpgtest`
  (hanya masuk `.ps1`), dan README template SDK masih melarang `new T[]`
  padahal heap sudah jalan sejak v0.15. Smoke 4-media LOLOS, 0 fault.

## 🛠️ Developer Workstation — IDE, Terminal, Package Manager, Debug & Deploy (permintaan 2026-11-01)
Tujuan: developer bisa **menulis, menjalankan, men-debug, dan men-deploy app
langsung dari dalam Buitenzorg OS**, maupun dari **mesin lain (remote)** — tanpa
harus build ulang seluruh disk image tiap kali mengubah satu app.

**Kondisi awal (jujur):** shell punya ~30 perintah tapi tanpa history/pipe/
redirection/tab-completion; `bz` di OS hanya install/remove/list/search atas
registry statis di `pkg.rs` (tak ada format/berkas paket); "deploy" di ekstensi
VS Code = build ulang image + boot ulang QEMU; debugger hanya **level kernel**
(GDB ke stub QEMU) — belum ada debugger app ring-3; tak ada jalur host↔OS selain
serial log satu arah. Batas arsitektur yang menentukan urutan: **app ring-3 jalan
satu per satu (run-to-completion)**, **belum ada NIC nyata & TCP**, dan **`/disk`
belum bisa ditulis persisten** (FAT12 write hanya di `/ram`).

### Prasyarat lintas-fitur
- ✅ **Multi-proses ring-3 preemptif** *(increment 1 selesai 2026-11-01:
  address space per proses, preemption ring-3, kill, isolasi fault, fokus
  keyboard; `MILESTONE: MULTIPROC OK`)* — IDE + app yang dijalankan + debugger
  harus hidup bersamaan; tanpa ini IDE tak bisa "Run" lalu tetap tampil.
- ✅ **FS tulis persisten** *(selesai 2026-11-01: FAT12/16/32 write di `/disk`, ATA write + flush, `MILESTONE: DISK WRITE OK`)* — FAT16/32 write di `/disk` (atau FS journaled) agar app/
  paket hasil deploy bertahan setelah reboot.
- **Driver NIC** (virtio-net dulu — paling sederhana di QEMU — lalu e1000) +
  **TCP** — untuk deploy/remote via jaringan. UDP sudah ada.
- **Kernel log ring buffer** (`dmesg`) + saluran log per-app.

### A. Terminal & Shell
> **Fase 1 ✓ (2026-11-06):** line editing + history persisten + tab-completion,
> pipes/redirection/`; && ||`, variabel + `$?`, kutip, glob, coreutils
> (`coreutils.rs`), lalu alias, skrip `.SH` (if/for/while, argumen), `source`,
> `$PATH`/`which`, `test`/`[ ]`, `/disk/PROFILE.SH` (`bzsh.rs`) — diuji di QEMU.
> **Tab + job control tercapai (2026-11-08):** Terminal kernel punya tab
> (Ctrl+T/N/P/D, `tab`) dengan cwd/variabel sendiri, dan job (`&`, `jobs`,
> `fg`, `kill %N`, Ctrl+C/Ctrl+Z; keluaran program masuk ke tab-nya).
> **Tercapai 2026-11-19:** `$(...)` (dipecah jadi kata bila tanpa kutip), `$((...))`,
> fungsi (`nama() { ...; }`, argumen, `return`, rekursi), `echo -e`, warna ANSI di
> Terminal, `top`/`free`/`uptime`, papan klip sistem (syscall `CLIPBOARD`, Ctrl+V,
> `clip`/`paste`) → `MILESTONE: SHELL SCRIPT OK`; lalu `case ... esac`, `local`,
> here-document (`<<EOF`, `<<'EOF'`, `<<-EOF`). **App Terminal mandiri ✓
> (2026-11-19):** Konsol (`mkonsol`) -- tab dengan folder sendiri, scrollback,
> warna ANSI, salin/tempel, dua ukuran huruf, `jobs`/`kill %N`.
> **Terminal sungguhan ✓ 2026-12-26:** satu mesin terminal di kernel sekelas
> Windows Terminal untuk jendela Terminal, Konsol, dan app lain; Spectre.Console,
> PrettyConsole, dan RazorConsole jalan tanpa diubah; 16 skema warna yang bisa
> diracik; teks ditata ulang saat jendela diubah ukurannya. Touchpad presisi
> (HID lewat I2C) dan event mouse lengkap di Buitenzorg.UI.

- **Line editing**: kursor kiri/kanan, Home/End, Ctrl+A/E/U/K/W, **history**
  (↑/↓, `history`, simpan ke berkas), **tab-completion** perintah + path.
- **Pipes `|`, redirection `>`/`>>`/`<`**, `&&`/`||`/`;`, variabel environment
  (`export`, `env`, `$PATH`, `$?`), alias, **skrip shell** (`.bzsh`) + `source`.
- **Coreutils**: `cp mv rm mkdir rmdir touch head tail wc grep find hexdump
  which tee sort`; proses: `ps kill top`; sistem: `dmesg free uptime df`.
- **App Terminal mandiri** (`terminal.cs`, Buitenzorg.UI): multi-tab, scrollback,
  copy/paste, warna ANSI, ukuran font; job control (`&`, `jobs`, `fg`, Ctrl+C)
  setelah multi-proses.

### B. Package Manager (`bz`) untuk developer
> **Tahap 1 ✓ (2026-11-06):** format `.bzpkg` v1 (SHA-256 arsip + per berkas),
> `bz install/remove/info` di perangkat, state persisten `/disk/PKGS.CFG`,
> paket di daftar App Store, host `bz pack`/`bz inspect`, contoh
> `sdk/samples/halo-paket` (`MILESTONE: BZPKG OK`). Dependensi, repo jarak jauh
> dan rollback menyusul (2026-11-08). **Tanda tangan Ed25519 ✓ 2026-11-19:**
> `bz keygen`, `bz pack --sign`, `bz inspect`; di perangkat `bz trust add/remove/
> require on` (`/disk/TRUST.CFG`), tanda tangan rusak selalu ditolak.
> **Sub-folder ✓ 2026-11-19** (path sampai 4 tingkat, folder kosong dibersihkan).
> **Izin dari manifest ✓ 2026-11-19:** permission broker di batas syscall
> (`perm.rs`: network / audio / devices / system / filesystem.write), `bz perm`,
> galat `DENIED`, anak tak pernah mendapat lebih dari induknya
> (`MILESTONE: PERMISSIONS OK`).
> **Pemasang untuk semua bahasa ✓ 2026-12-25:** satu berkas `.bzpkg` untuk .NET,
> JS, TS, Python, web, C, Zig, dan Rust, dengan program untuk ketiga prosesor;
> dibuka dari Berkas (app *Pemasang*), dihapus dari menu Start; dibuat dengan
> `bz pack`, VS Code, MagicAppGen, atau Studio (F8).
- **Format paket `.bzpkg`**: arsip berisi `app.manifest` + ELF/skrip + aset +
  hash SHA-256 (tanda tangan menyusul). `bz install ./app.bzpkg` dari berkas.
- **Host CLI**: `bz pack` (buat `.bzpkg` dari proyek), `bz publish` (ke repo).
- **Repository index remote** + `bz update/upgrade/search` ✓ (2026-11-08: `repo.rs`,
  `bz repo serve` di PC; belum DNS/TLS/rollback);
  **versi + dependency resolution + rollback**; state terpasang **persisten**.
- **Library SDK sebagai paket** ber-versi (`Buitenzorg.Drawing/UI/Audio/Bcl`).
- **Izin dari manifest** (fs/net/audio/ai) ditegakkan permission broker.

### C. IDE di dalam OS — "Buitenzorg Studio"
> **Fase 1 ✓ (2026-11-06):** app managed `MStudio` — explorer proyek, tab,
> editor kode (nomor baris, pewarnaan C#/JS/TS/Python/shell/JSON, undo/redo,
> auto-indent, cari/ganti, ke baris), Jalankan (F5) JS/TS/Python/shell lewat
> syscall `SHELL_RUN`, panel Keluaran/Masalah (galat parse + baris)/Terminal,
> **C# script `.csx`** (engine bytecode `csx.rs`, konsol di kernel + UI di
> `CLRHOST.ELF`, `docs/csharp-script.md`) dengan 11 template; total **52 template**
> lintas bahasa dan kasus penggunaan, termasuk **21 aplikasi ber-UI** (form
> dengan kolom teks `input()`, utilitas, game, gambar -- di setiap bahasa) (API immediate-mode `window/button/text/...` di host
> `CLRHOST.ELF`, `docs/script-ui.md`). Belum: build C# di OS
> (remote build server), debugger/breakpoint. Seleksi (Shift+panah, seret mouse,
> Ctrl+A) + Ctrl+C/X/V lewat papan klip sistem ✓ 2026-11-19. **IntelliSense ✓
> 2026-12-19:** daftar completion (saat mengetik, setelah `.`, Ctrl+Space) dari
> API nyata tiap bahasa + simbol dokumen (fungsi+parameter, variabel dengan
> cakupan, tipe variabel C# untuk anggota) + kata kunci + kata; cocok prefix /
> inisial / substring; bantuan tanda tangan di dalam `f(`. Tanpa compiler
> (Roslyn terlalu lambat per ketukan). **Overload + tipe ekspresi ✓ 2026-12-20:**
> semua overload di bantuan tanda tangan (dipilih menurut jumlah argumen, ↑/↓
> berganti), dan anggota setelah ekspresi C# apa pun (`s.Trim().Split(',')[0].`,
> generik `Dictionary<K, V>`, `var`/`foreach` yang tipenya dari ekspresi).
- **Editor kode**: multi-tab, nomor baris, **syntax highlighting** (C#/JS/TS/
  Python/manifest), find/replace, go-to-line, auto-indent, undo/redo.
- **Explorer proyek** (pohon berkas + template "New Project"), **panel terminal
  terintegrasi**, **panel Problems** (error parser dengan baris/kolom), **Output**.
- **Run instan untuk JS/TS/Python** lewat `script.rs` (tanpa compiler — jalur
  pertama yang realistis di dalam OS).
- **C#**: fase awal = **remote build** ✓ (2026-11-08: Studio / `bz build` kirim
  sumber ke `bz build-server` di PC → `dotnet build` → .dll kembali dan jalan di
  RustCLR); compiler C# di dalam OS ✓ (Roslyn, `csc`, 2026-12-16; proyek `.csproj` + paket NuGet 2026-12-23;
  source generator, `.resx`, situs ASP.NET Core dan target MSBuild 2026-12-25).
- **Integrasi debugger** (breakpoint di gutter, panel variabel/call stack).

### D. Debugging & Diagnostik
- **Crash report app ring-3**: saat app fault, cetak register + **backtrace
  ter-simbolisasi** (frame pointer + symtab ELF tak-strip) alih-alih hanya
  "USER page fault"; simpan ke `/ram/crash/`.
- **Debugger app ring-3**: breakpoint `int3` + single-step (TF/#DB) dirutekan ke
  debugger, baca/tulis register & memori proses, syscall `DEBUG_ATTACH/...`;
  perintah OS `bz debug <app>`.
- **GDB remote stub di kernel** (lewat serial COM2, lalu TCP) — host GDB/VS Code
  men-debug app & kernel **di hardware nyata**, bukan hanya stub QEMU.
- **VS Code DAP adapter** di atas stub/GDB-MI: breakpoint, step, variabel, stack.
- **Debugger skrip JS/TS/Python** di interpreter `script.rs` (breakpoint/step/
  inspeksi variabel — murah karena tree-walking).
- **Profiler app**: zona `profile.rs` lewat syscall + sampling RIP user dari IRQ
  timer; `bz prof <app>`. **Log**: `bz logs [-f] [app]`.

> **Status 2026-11-22:** exception C# native yang tak ditangkap (throw, null,
> bagi nol) juga menjadi laporan crash dan menghentikan debugger
> (`MILESTONE: UNHANDLED REPORT OK`).
>
> **Status 2026-11-06: crash report tercapai** — fault program ring-3 menulis
> laporan dengan backtrace ter-simbolisasi (simbol ELF + pindaian stack) ke log
> dan `/ram/CRASH/P<pid>.TXT`, shell `crash`; x86-64/ARM64/RISC-V,
> `MILESTONE: CRASH REPORT OK`. **Debugger app ring-3 tercapai** (`dbg`:
> breakpoint, step, register, memori, backtrace, berhenti saat fault; x86/ARM64/
> RISC-V, dari PC lewat `bz run "dbg ..."`, `MILESTONE: DEBUGGER OK`).
> **Debugger skrip + Studio tercapai (2026-11-07):** JS/TS/Python/C# script,
> rekam-lalu-putar-ulang (breakpoint F9, Debug F6, tab Debug, F10/F11).
> **VS Code DAP tercapai (2026-11-08):** `bz dap` (adapter DAP di CLI `bz`,
> lewat bz-link) -- skrip: breakpoint, step over/in/out, step back, variabel;
> ELF native: breakpoint fungsi, step instruksi, register; F5 di ekstensi VS
> Code; diuji `bz dap --selftest` (CI) + `--check` di smoke `[bzlink]`.
> **Debugger skrip UI tercapai (2026-11-08):** aplikasi berjalan di jendelanya
> sambil merekam, hentinya diputar ulang di Studio / VS Code setelah ditutup.
> **Profiler per aplikasi tercapai (2026-11-08):** `prof app NAMA` / `bz prof`
> -- sampel timer per fungsi (simbol ELF), `MILESTONE: APP PROFILER OK`.
> **GDB stub tercapai (2026-11-08) untuk program ring-3:** `gdbserver PORT APP`
> (RSP lewat TCP, `gdbstub.rs`); debugging kernel tetap lewat stub QEMU.
> **Bagian D (Debugging & Diagnostik) selesai untuk app.**

### E. Deploy & Run — lokal maupun remote
> **Status 2026-11-03:** transport UDP **tercapai** — layanan `deploy.rs`
> (protokol **BZDP v1**, UDP 7070, mati bawaan, `deploy on [kode]` dengan kode
> pairing, unggah dengan CRC-32, RUN/LOG/KILL/LIST) + klien di **Magic App
> Generator** (panel Perangkat, mode `--deploy`). Akses shell jarak jauh lewat
> **SSH** (`ssh on`, port 22). Berikutnya: BZDP lewat TCP, VS Code.
> **Status 2026-11-06: bz-link tercapai** — CLI host `bz device connect`,
> `bz deploy <berkas|folder proyek>` (unggah ke `/disk` lalu jalan / pasang
> paket + jalankan, log perangkat mengalir balik), `bz run` (output + status),
> `bz shell`, `bz push/pull/ls/logs -f/kill`; agen menambah op READ/EXEC/OUTPUT
> dan bisa aktif saat boot (`/disk/DEPLOY.CFG`, fw_cfg); smoke `[bzlink]`;
> panduan `docs/bz-link.md`. Transport serial/TCP, hash + audit log ✓
> (2026-11-08). **`bz debug --remote` + hot reload ✓ (2026-11-19):** debugger
> konsol di PC (skrip: rekam + putar ulang; native: `dbg`), `run X.JS --watch`
> (skrip UI dimuat ulang di jendelanya saat berkas berubah; Run di Studio),
> `bz deploy --watch`. **Bagian Developer Workstation selesai** kecuali
> compiler C# di dalam OS (jangka panjang).
- **Lokal**: `run <path>` menjalankan ELF/skrip dari path mana pun (bukan hanya
  registry); "Run" dari Studio; hot-reload skrip.
- **Agen `bzd` (bz-link) di OS + perintah host `bz remote`**: `bz device list/
  pair`, `bz deploy <proyek> --target <qemu|serial:COM3|net:IP>`, `bz run`,
  `bz logs -f`, `bz shell` (shell remote), `bz push/pull` (transfer berkas),
  `bz debug --remote`. Deploy = kirim ELF/paket ke OS yang sedang berjalan →
  **tanpa build ulang image, tanpa reboot**.
- **Transport bertahap**: (1) **serial COM2** — jalan sekarang juga (QEMU
  `-serial tcp::4555,server`; hardware via kabel USB-serial/null-modem);
  (2) **UDP** setelah NIC; (3) **TCP** untuk throughput & banyak sesi.
- **Keamanan**: agen **mati default**, aktif via "Developer Mode"; pairing dengan
  token; tiap deploy diverifikasi hash; tercatat di log.
- **Tooling host diperbarui**: ekstensi VS Code (Deploy/Run/Debug → bz-link),
  MagicAppGen (Deploy ke perangkat), `bz` CLI host.

### Urutan fase
1. **Tanpa prasyarat baru:** shell line-editing/history/completion/pipes +
   coreutils + `dmesg`; crash report ter-simbolisasi; `run <path>`; format
   `.bzpkg` + `bz pack`/install dari berkas; Studio untuk JS/TS/Python;
   **bz-link lewat serial** (deploy/run/logs/shell dari host).
2. **Setelah multi-proses + FS persisten:** Studio + app berjalan bersamaan,
   debugger app ring-3, GDB stub kernel, VS Code DAP, Terminal app multi-tab +
   job control, paket persisten.
3. **Setelah NIC + TCP:** bz-link via jaringan, repo paket remote, remote build
   server C#, `BzHttp` jadi klien sungguhan.
4. ~~**Jangka panjang:** compiler C# di dalam OS~~ ✓ 2026-12-16: `csc` (Roslyn di RustCLR); proyek + NuGet ✓ 2026-12-23; situs web, generator, target ✓ 2026-12-25. Klien database (SQLite, LiteDB, PostgreSQL, MySQL) dan paket dengan pustaka native Linux ✓ 2026-12-25.

**Milestone:** dari VS Code di host, `bz deploy --target serial` mengirim app ke
Buitenzorg yang sedang berjalan (QEMU) **tanpa build ulang image**, app jalan,
log mengalir balik, dan breakpoint kena; di dalam OS, Studio mengedit & menjalankan
skrip Python, dan app yang crash menampilkan backtrace ter-simbolisasi.

## 🎮 Akselerasi GPU & 3D (permintaan 2026-11-03)

Tujuan: layar dan aplikasi digambar lebih cepat, lalu akselerasi 3D. Bertahap,
karena driver GPU sungguhan adalah pekerjaan terbesar di OS mana pun:

- **G1 — Compositor cepat (semua perangkat, tanpa GPU):** komposisi
  *dirty-rectangle* (hanya area yang berubah), permukaan jendela **shared-memory
  zero-copy** (ganti `BLIT` per piksel), komposisi paralel per-ubin di semua core,
  salinan SIMD di compositor ring-3. Dampak terbesar untuk Pi 4 & QEMU.
- **G2 — 2D di GPU:** virtio-gpu satu resource per jendela + `TRANSFER_TO_HOST_2D`
  hanya untuk rect yang berubah; di **Raspberry Pi 4** pakai **HVS** (Hardware
  Video Scaler VideoCore) sebagai plane overlay per jendela = komposisi hardware.
- **Status G2 (2026-11-03):** **virtio-gpu**: present hanya mentransfer + mem-flush baris
  damage (`TRANSFER_TO_HOST_2D` dengan offset per pita, bukan seluruh layar tiap frame) dan
  **kursor hardware** di antrean kursor (resource 64x64 ARGB, `UPDATE_CURSOR`/`MOVE_CURSOR`):
  GPU mendapat frame tanpa kursor software, gerakan mouse = satu perintah kecil — terverifikasi
  (QEMU VGA + virtio-gpu-pci: selisih kedua layar tepat kotak kursor 12x12, 58 gerakan via
  antrean kursor). **Raspberry Pi 4**: kursor hardware firmware (plane HVS lewat mailbox
  `SET_CURSOR_INFO`/`SET_CURSOR_STATE`, gambar 32x32 ARGB di bawah 1 GiB) dengan fallback
  otomatis ke kursor software bila firmware menolak (QEMU `raspi4b` tidak memodelkannya) —
  **uji di board fisik menunggu**. Keputusan: "satu resource per jendela" tidak dibuat —
  virtio-gpu 2D tidak punya komposisi di host (satu resource per scanout), jadi baru berguna
  dengan virgl (G3); plane HVS per jendela butuh mengambil alih HVS dari firmware (gaya
  `vc4` KMS), pekerjaan terpisah. `prof hw|sw` menyalakan/mematikan kursor hardware.
- **G3 — API 3D `Buitenzorg.Graphics3D`:** vertex/index buffer, transform, z-buffer,
  tekstur, shading sederhana; backend **software rasterizer** dulu (jalan di
  semua arsitektur), lalu **virgl** (QEMU `virtio-gpu-gl`) dan **V3D** Pi 4
  (VideoCore VI, mengikuti driver Mesa `v3d`). Demo: kubus/teapot berputar, game 3D kecil.
- **Status G3 (2026-11-04, langkah 1 ✓ — rasterizer software):** `gfx3d.rs` di kernel
  (semua arsitektur): konteks render (warna + depth 24-bit), mesh (vertex/index buffer),
  tekstur, transformasi model + view-projection, pencahayaan per-vertex (ambient +
  hingga 8 lampu directional/point, Lambert + Blinn-Phong, Gouraud), kabut linier,
  clipping homogen (near/far + guard band), rasterizer edge-function 28.4 fixed point
  dengan aturan top-left, tekstur perspektif-benar, blending, wireframe — semuanya
  integer (kernel soft-float), satu syscall `GFX3D` (56). Terkelola: `Buitenzorg.Graphics3D`
  (BZAPP.DLL: `Device3D`, `Mesh3D`, `Texture3D`, `Matrix4`, `Vector3`, `Lighting`) dan
  **`Buitenzorg.Three`** (BZTHREE.DLL, gaya ThreeNet: `Scene`, `Node`, `Geometry`
  box/plane/sphere/cylinder/cone/torus/OBJ, `Material` Basic/Lambert/Phong + map +
  transparan + wireframe, `Light`, `Camera`, `Renderer`). Demo **Ruang 3D** (`mruang`):
  taman 3D dengan orbit kamera. `MILESTONE: GFX3D OK` di ketiga arsitektur; self-test
  Ruang 3D (12 cek) ikut `MANAGED APPS OK`.
- **Optimasi boot (2026-11-04) ✓:** boot normal langsung ke desktop — demo, program uji,
  self-test dan milestone hanya di **boot self-test** (`bootmode.rs`: fw_cfg QEMU
  `opt/buitenzorg/selftest` atau `bz.selftest` di bootargs; hardware asli selalu boot normal;
  smoke + CI menyalakannya). Jalur normal hanya init yang dibutuhkan frame desktop pertama;
  wallpaper, suara, USB, jaringan (DHCP), seed RNG, akun dimuat di belakang desktop
  (`boot_background`, tanpa BKL). Di QEMU TCG: desktop tampil ~7–10 s setelah QEMU start
  (sebelumnya >3 menit); bagian kernel 0,2–1,5 s, sisanya firmware + loader emulasi. Image:
  log framebuffer loader BIOS dimatikan, kernel di image di-strip (4,5 → 3,0 MB), modul Limine
  ARM64/RISC-V dihapus. Langkah smoke `[fastboot]` menjaga anggaran (frame pertama ≤ 8 s
  sejak kernel mulai). **Putaran 2:** kernel dibangun `opt-level = "s"` (3,07 → 1,46 MB; di TCG
  kode boot sekali jalan → biaya utama = translasi), start AP dengan tunggu PIT kanal 2, VGA std
  QEMU dialihkan ke 32 bpp (Bochs DISPI), IDE `rep insw` + READ MULTIPLE, baca FAT per run cluster +
  cache sektor FAT, heap/framebuffer dipetakan per blok 2 MiB → desktop x86 ~4,4–5,2 s setelah
  QEMU start (kernel ~0,14 s), ARM64 ~6,8 s (kernel ~0,12 s), RISC-V ~9,1 s (kernel ~0,24 s). Berikutnya: hardware asli (Pi: firmware ~2–4 s sebelum kernel).
- **Status G3 (2026-11-04, langkah 2 ✓ — G3 selesai):** backend **GPU lewat virgl**
  (`virtio/virgl.rs`): bila virtio-gpu menawarkan 3D (QEMU `virtio-gpu-gl`), konteks render
  dibuat di GPU host — kernel tetap menjalankan vertex stage (hasil sama dengan software),
  verteks clip-space dikirim lewat `RESOURCE_INLINE_WRITE`, shader TGSI pass-through,
  depth/tekstur/blending/wireframe di GPU, hasil dibaca balik (`TRANSFER_FROM_HOST_3D`) saat
  present. Format depth/warna dipilih dari capset (host v1 tidak mengisi mask depth → Z24X8).
  Terverifikasi: self-test yang sama lolos di GPU (`MILESTONE: GFX3D VIRGL OK`) dan Ruang 3D
  12/12 di GPU. QEMU Windows tidak bisa membuat konteks GL di mesin ini, jadi
  `scripts/setup-virgl.ps1` menyiapkan salinan QEMU + Mesa (EGL/llvmpipe) untuk `egl-headless`;
  smoke `[virgl]` jalan bila salinan itu ada. **V3D Pi 4**: node DTB, power domain + clock
  lewat mailbox, IDENT dibaca (`MILESTONE: RPI4 V3D OK` di board — QEMU tidak memodelkan V3D);
  render lewat V3D (control list + shader QPU) belum, Pi tetap memakai rasterizer software.
  Pelengkap: raycast/picking (`Scene.Raycast`, `Renderer.Pick`), perilaku per node
  (`Node.Updating`, `Scene.Update`, `Spin`), game **Panen Buah 3D** (`mbuah`), op `GFX3D INFO`
  (backend per konteks), panduan `docs/graphics-3d.md`.
- Prasyarat: FPU/SIMD untuk kode grafis (ring-3), timer resolusi tinggi untuk frame pacing.
- **Status G1 (2026-11-03, langkah 1 ✓):** present per **ubin 64 px** dengan hash FNV
  (hanya ubin yang berubah ditulis ke framebuffer), `fill_rect` pakai slice fill,
  kanvas app di-blit per baris dengan clipping, bayangan & badan jendela hanya
  digambar di area yang terlihat. Terukur di x86 TCG per frame: compose 352M → 107M
  siklus, present 446M → 116M, total **786M → 223M (×3,5)** (`prof` mencetak statistik
  ubin). Sisa: biaya hashing present (~116M), cache taskbar/ikon, frame hanya-kursor,
  permukaan shared-memory, komposisi paralel.
- **Status G1 langkah 2 (2026-11-03 ✓):** **frame hanya-kursor** — bila satu-satunya input
  adalah gerakan pointer dan tak ada yang lain berubah (kunci: hover ikon/tombol/taskbar,
  jam, tema, wallpaper, posisi & isi jendela; tak ada compose lain sejak frame terakhir),
  desktop memulihkan piksel di bawah kursor lama, menggambar kursor baru dan mem-present
  baris itu saja: **~2,9M siklus vs ~150M** frame penuh (x86 TCG). **Cache lapisan** ikon
  desktop dan taskbar (dipakai ulang bila piksel di bawahnya + input sama): ikon 21M → 4M,
  taskbar 31M → 3M per frame. Hash ubin FNV per kata 64-bit: present 135M → ~75M.
  **Langkah 3 (✓):** cache glyph ASCII per gaya (hanya piksel berisi, tanpa cek batas bila
  glyph di dalam kanvas), blend dua kanal tanpa pembagian, fill lewat salinan blok
  bergandakan — jendela 41M → 32,5M, compose 55M → 45,5M per frame (juga mempercepat teks
  taskbar/menu dan op teks app terkelola).
- **Langkah 4 — G1 selesai (2026-11-03 ✓):** **damage tracking** — tiap frame dideskripsikan
  per elemen (tema/wallpaper/menu, ikon, taskbar, tiap jendela: urutan + rect + isi termasuk
  generasi kanvas app, kursor); present hanya menulis baris yang berubah (frame tanpa
  perubahan: present ~80M → ~0,13M siklus), frame penuh tiap 64 frame sebagai jaring
  pengaman. **Teks jendela** kini lewat cache glyph (sebelumnya `draw_text` masih per piksel):
  compose 45M → 34M. **BLIT** app native: salinan baris tervalidasi, bukan `read_volatile`
  per piksel. **Komposisi paralel**: dua pita baris, pita bawah digambar task pembantu tanpa
  BKL di CPU lain (34M → 29,5M di QEMU TCG 2 vCPU; `prof seq|par`). Permukaan *zero-copy*
  sungguhan (memori app dipetakan ke compositor) sengaja tidak dibuat: compose berjalan di
  ruang alamat kernel, dan kepemilikan frame bersama (munmap/exit) butuh dukungan paging
  di tiga arsitektur — BLIT cepat memberi sebagian besar manfaatnya.
- **Referensi G3:** SDK 3D terkelola tingkat tinggi mengikuti **ThreeNet**
  (`C:\experiment\VibeCoding\Vibe_Graphics\ThreeNet`, gaya three.js untuk .NET) —
  scene graph, kamera, mesh/material, loader — di atas `Buitenzorg.Graphics3D`.

## 🎬 Multimedia, Internet, Game (2D/3D) & Hiburan (permintaan 2026-11-01)
Tujuan: Buitenzorg layak dipakai untuk **memutar musik/video, menjelajah
internet, bermain game 2D dan 3D**, dan hiburan sehari-hari — bukan hanya demo.

**Kondisi awal (jujur):** grafis = framebuffer + compositor software, frame app
dikirim lewat `BLIT` yang menyalin **per piksel** (`read_volatile`) — cukup untuk
UI, berat untuk game 60 fps; **tak ada driver GPU**. Audio = AC'97 playback PCM
**tanpa IRQ** (polling), satu stream, tanpa mic. Input = PS/2, dan `KEY_READ`
hanya mengembalikan **karakter** — tak ada event tekan/lepas atau status tombol
yang dibutuhkan game; tak ada USB (gamepad/webcam). Jaringan = **UDP loopback**
saja (tanpa NIC, TCP, DNS, TLS). Format: BMP + JPEG baseline. WebView = subset
HTML mini. App ring-3 jalan **satu per satu**.

**Status 2026-11-20:** selesai -- musik WAV/FLAC/MP3/MIDI/Ogg Vorbis/Opus +
perpustakaan + Now Playing, perekam suara (AC'97, virtio-snd), suara di
ARM64/RISC-V lewat virtio-snd, gambar PNG/GIF/JPEG + thumbnail, video MJPEG/AVI,
browser dengan TLS + WebSocket + unduhan + **CSS subset**, game 2D dengan
sprite/tilemap/kamera/scene + **gamepad USB** (belum diuji pada pad nyata) +
platformer Lompat Kodok, 3D dengan **glTF**, **fisika rigid body**, **audio 3D**,
raycaster, **video WebM/MKV/MP4/MOV (VP8, Motion JPEG)**, **DOOM lewat runtime C +
subset SDL2** di ketiga arsitektur, **mikrofon HDA**. Sejak itu juga selesai: suara
DOOM (2026-11-24), animasi skeletal + glTF skin (2026-11-25), JavaScript + formulir +
kuki + `localStorage` di Peramban (2026-11-24/26), emulator NES, Radio & Podcast.
**VP9** profil 0 ✓ 2026-12-16 (oximedia-codec di-vendor no_std, bit-exact dengan libvpx), profil 1-3 ✓ 2026-12-19 (10/12-bit, 4:2:2/4:4:0/4:4:4), segmentasi antar-frame + penskalaan referensi ✓ 2026-12-20 (vektor resmi libvpx). **Belum:** AV1 (tidak ada dekoder Rust no_std yang lengkap; oximedia hanya keyframe), webcam UVC (QEMU tanpa model UVC); H.264/AAC terikat paten.

### Prasyarat bersama (kernel & driver)
- ✅ **Multi-proses preemptif** *(increment 1 selesai 2026-11-01)* — musik tetap jalan saat bermain game/browsing.
- **Surface shared-memory zero-copy** — app menggambar langsung ke buffer yang
  dipetakan ke compositor (ganti salinan per-piksel `BLIT`) + **vsync/frame
  pacing** + mode **fullscreen eksklusif**.
- **Timer resolusi tinggi** (APIC timer/HPET) untuk frame pacing & A/V sync. *(✓ 2026-11-24: LAPIC one-shot untuk tenggat tunggu di CPU 0; HPET belum.)*
- **Audio berbasis IRQ** + ring buffer latensi rendah + **driver Intel HDA**
  (hampir semua PC modern) + capture mic.
- **Input game**: syscall event keyboard **tekan/lepas + status tombol**, mouse
  relatif/capture; **stack USB (xHCI) + HID** untuk gamepad, keyboard/mouse USB,
  headset, webcam (UVC).
- **Storage besar & cepat** (AHCI/NVMe + FS tulis persisten) untuk berkas media
  dan aset game.
- **Matematika float/SIMD di ring-3** yang teruji (SSE/AVX untuk decoder & 3D).

### A. Multimedia — audio, gambar, video
- **`Buitenzorg.Media`**: pipeline sumber → demux → decode → render, jam media
  (A/V sync), `MediaPlayer` (play/pause/seek/volume/playlist), event media key.
- **Audio**: mixer software multi-stream + volume per-app, resampling; codec
  **WAV**, **FLAC**, **Ogg Vorbis/Opus**, **MP3**; synth **MIDI** (wavetable/FM)
  untuk musik game; perekam suara.
- **Gambar**: **PNG** (inflate/zlib), **GIF animasi**, JPEG progresif, thumbnail,
  orientasi EXIF.
- **Video**: **MJPEG** dulu (memakai ulang decoder JPEG — kemenangan cepat), lalu
  container MP4/MKV/WebM + codec software (**VP8/VP9/AV1** lebih aman lisensinya
  untuk OS MIT; H.264 perlu kajian paten), YUV→RGB SIMD, subtitle SRT; decode
  hardware setelah driver GPU.
- **App**: Media Player (audio+video), Music Player + perpustakaan musik, Photo
  Viewer (slideshow/zoom/rotasi), Sound Recorder, Camera (UVC), screenshot &
  perekam layar, widget "Now Playing" + OSD volume di tray.

### B. Internet
- **Status 2026-11-03:** ✅ **TCP** (`tcp.rs`: handshake server+klien, retransmit
  + backoff, window, FIN/RST; uji loopback `TCP OK`), ✅ **CSPRNG** (`rng.rs`:
  ChaCha20 + RDRAND/jitter/seed tersimpan), ✅ X25519/Ed25519/ChaCha20-Poly1305
  (crate no_std), ✅ **server SSH** (`ssh.rs`). Belum: socket `STREAM` untuk
  ring-3, DNS, TLS.
- **Stack jaringan**: driver **virtio-net** (QEMU) → **e1000** → Realtek;
  **TCP** penuh (state machine, retransmit, window), **DHCP**, **DNS resolver**,
  socket `STREAM` + `poll`, IPv6 menyusul; Wi-Fi jangka panjang. *(✓ 2026-11-24: Realtek RTL8139/8169 + IPv6 dasar — SLAAC, ND, ping6.)*
- **Kriptografi & TLS 1.3/1.2**: CSPRNG (RDRAND/RDSEED + jitter), SHA-2, AES-GCM,
  ChaCha20-Poly1305, X25519, verifikasi RSA/ECDSA, **store sertifikat root**.
- **`Buitenzorg.Net.Http`** jadi klien sungguhan (HTTP/1.1 + HTTPS, redirect,
  chunked), **WebSocket**, download manager — dipakai juga repo paket `bz`.
- **Browser**: tingkatkan WebView bertahap → parser HTML5, **CSS** (box model,
  flexbox, font), layout + gambar, **JS** (perluas `script.rs` ke subset ES + DOM
  binding), tab/bookmark/riwayat; mode "reader/teks dulu" sebagai langkah awal.
  *(✓ 2026-12-26: digantikan Peramban native -- NetSurf + QuickJS-ng di atas musl, lihat `docs/browser.md`.)*
- **App**: Web Browser, download manager, radio internet/podcast (streaming
  HTTP), klien chat (WebSocket), app pengaturan jaringan + **firewall** dan
  **izin jaringan per-app** (permission broker).

### C. Game 2D
- **`Buitenzorg.Game`**: game loop fixed-timestep + delta time, frame pacing,
  input (keyboard state, mouse, gamepad dengan pemetaan standar), sprite + sprite
  sheet + animasi, tilemap, kamera, collision (AABB/lingkaran), particle,
  scene manager, SFX + musik lewat mixer, loader aset (PNG/WAV/OGG), bitmap font,
  simpan progres ke disk.
- **Performa**: blit SIMD, dirty-rect, surface zero-copy, fullscreen.
- **Game bawaan**: Minesweeper, Solitaire, Snake, Tetris-like, Breakout,
  platformer demo; template game di SDK + MagicAppGen; game JS/Python lewat
  binding `Buitenzorg.Game`.

### D. Game 3D
- **Rasterizer software dulu** (`Buitenzorg.Graphics3D`): matematika vektor/
  matriks (float SIMD), transform + proyeksi perspektif, clipping, z-buffer,
  back-face culling, **texture mapping perspective-correct**, shading Gouraud/
  Phong ringan, loader **OBJ/glTF**, kamera. Kemenangan cepat: **raycaster**
  gaya Wolfenstein + kubus bertekstur berputar.
- **Jalur GPU**: **virtio-gpu** 2D → 3D (virgl) di QEMU → API gaya
  **Vulkan/WebGPU** `Buitenzorg.GPU` (command buffer, shader SPIR-V) yang juga
  mengisi `compute.rs` `Backend::Gpu`; driver GPU nyata (Intel dulu — dokumentasi
  terbuka) jangka panjang.
- **Engine**: scene graph, animasi skeletal, fisika rigid body, **audio 3D
  posisional**.
- **Port game yang ada**: lapisan **libc (port musl/newlib) + subset SDL2** agar
  game C/C++ open-source bisa di-port — target ikonik: **"Buitenzorg menjalankan
  DOOM"**.

### E. Hiburan & UX
- **Mode game**: fullscreen, tunda notifikasi, prioritas penjadwalan.
- Media key + OSD volume, hotkey screenshot (**✓ 2026-11-19**: Print Screen /
  `layar`, Volume +/−/Mute + OSD, `MEDIA KEYS OK`), perpustakaan media lintas app,
  kategori Game/Media di App Store.
- **E-book & komik** (TXT/EPUB = zip + HTML; CBZ), emulator klasik sebagai
  showcase (mis. NES/CHIP-8), launcher "big picture" ramah gamepad.
- Integrasi AI lokal: generate gambar/musik (GenAI v0.12) untuk wallpaper,
  aset game, dan playlist.

### Urutan fase
1. **Tanpa prasyarat baru:** decoder PNG/GIF/WAV/FLAC, synth MIDI, mixer
   software multi-stream, event tekan/lepas keyboard, `Buitenzorg.Game` 2D +
   Minesweeper/Snake/Breakout, rasterizer software + raycaster, player MJPEG,
   Media Player (WAV/FLAC), pembaca e-book TXT.
2. **Kernel & driver:** multi-proses, surface zero-copy + vsync, timer presisi,
   audio IRQ + HDA + mic, USB xHCI + HID gamepad, storage AHCI/NVMe.
3. **Jaringan:** virtio-net/e1000 → TCP/DHCP/DNS → TLS → HTTP/HTTPS → browser,
   radio internet, unduhan.
4. **GPU & ekosistem:** virtio-gpu → virgl 3D → API gaya Vulkan; codec video
   modern; lapisan libc + SDL2 → port DOOM; driver GPU nyata.

**Milestone:** musik Ogg/FLAC diputar di latar sambil memainkan game 2D 60 fps
dengan gamepad USB; video diputar dengan A/V sync; browser membuka halaman
HTTPS; adegan 3D bertekstur ≥30 fps lewat rasterizer software dan lewat
virtio-gpu.

## 🔤 Font & Tipografi (permintaan 2026-11-19, dikerjakan setelah Multimedia) -- ✓ 2026-11-20

**Status ✓ (2026-11-20):** mesin fon `font.rs` (ttf-parser + ab_glyph_rasterizer,
bukan fontdue: fontdue menyiapkan semua glyph saat memuat -- terlalu lambat di
TCG; kerning `kern` + GPOS, fon variabel, posisi seperempat piksel, cache 3
MiB), Plus Jakarta Sans (desktop) + JetBrains Mono (terminal) disertakan,
syscall `FONT_OP` 71 + draw op 14 + setting 10/11, Buitenzorg.UI mengukur teks
sungguhan, katalog 13 keluarga + `font install` (HTTPS lewat app Pengaturan,
SHA-256 dicek kernel) + `bz font install [--device]`, halaman Pengaturan > Fon,
`font()`/`textfont()`/`measure()` di skrip UI. **Belum:** hinting, shaping
(skrip kanan-ke-kiri / kompleks), emoji berwarna, TTF di program C# native
(bflat) dan C.


Kondisi sekarang: satu font bitmap monospace (`noto-sans-mono-bitmap`) dalam
tiga gaya (16 px, tebal 16 px, tebal 24 px), dipakai kernel dan app lewat draw
op. Tujuan: font TrueType/OpenType sungguhan plus pengelola font ala
[fontist](https://www.fontist.org/).

- **Mesin font**: `ttf-parser` + `fontdue` (keduanya `no_std`) -- rasterisasi
  anti-aliasing + kerning, cache glyph per (font, ukuran); di compositor kernel
  (judul jendela, Terminal, menu) dan untuk app.
- **ABI**: gambar teks dengan id font + ukuran (op baru / `DrawCmd.pad`) dan
  syscall `FONT_OP` (daftar / muat / metrik); Buitenzorg.UI `FontFamily` /
  `FontSize`; API skrip UI dan native sama.
- **Penyimpanan**: `/disk/FONTS/*.TTF|*.OTF`.
- **`bz font search|install|list|remove`**: indeks "formula" (nama, URL,
  SHA-256, lisensi) seperti fontist; font berlisensi bebas (OFL: Noto, Inter,
  JetBrains Mono, Plus Jakarta Sans, ...) dipasang langsung lewat HTTPS,
  lisensi lain minta persetujuan; dari PC `bz font install --from-pc`.
- **Pengaturan**: font sistem + font terminal/editor dipilih di Pengaturan.
- Perkiraan: 3-4 sesi kerja.

## 🎯 GPU: 3D di Raspberry Pi + Komputasi ML / LLM (permintaan 2026-11-20)

Dua lanjutan jalur GPU yang sudah ada: Intel UHD 620 sudah me-render 3D lewat
render engine (`intel_render.rs`, backend `gfx3d` native), virgl di QEMU, dan
V3D Pi 4 baru sampai langkah 2a (MMU GPU + job render-only CLEAR, terverifikasi
di papan). AI (`ai.rs`, `compute.rs`) masih CPU: `Backend::Gpu` di compute API
masih kosong.

### A. Render 3D lewat V3D di Raspberry Pi 4

Target: Ruang 3D / Panen Buah 3D / glTF di Pi digambar GPU, bukan rasterizer
software (sekarang Pi paling lambat untuk 3D).

- **2b — binning + segitiga:** control list binning (CL1: tile binning mode,
  tile state data, `VERTEX_ARRAY_PRIMS`) + render (RCL) dari daftar tile hasil
  binning; shader **QPU** kecil buatan tangan: coordinate/vertex shader
  pass-through (posisi sudah di screen space dari vertex stage CPU, seperti
  virgl/Intel) + fragment shader warna flat; shader record (GL shader state)
  + atribut. Verifikasi: satu segitiga oranye, dibaca balik piksel per piksel
  (pola yang sama dengan `gpu render` Intel langkah 3b). Referensi: Mesa
  `src/broadcom/` (v3dv/vc5 packet + QPU encoding, mirror chromium) dan Linux
  `drivers/gpu/drm/v3d`.
- **2c — Gouraud + depth + tekstur:** varyings (warna per-vertex), Z buffer
  (depth test LESS, clear lewat RCL), tekstur (TMU, sampler nearest/wrap),
  blending alpha, uji alpha (kill texel alpha 0) -- kemampuan yang sama dengan
  backend software agar `gfx3d::run_self_test` bisa dipakai apa adanya.
- **2d — backend `gfx3d` native:** `gfx3d::install_native` seperti Intel
  (create/clear/texture/draw/read), clip-space + viewport transform di GPU
  (perspektif benar), fallback otomatis ke software bila self-test gagal ->
  `MILESTONE: GFX3D NATIVE OK (V3D ...)` di papan; Ruang 3D / Panen Buah 3D
  lebih cepat terukur (fps sebelum/sesudah dicatat).
- **2e — present desktop lewat V3D (opsional):** salin/komposisi frame dengan
  TFU/TLB seperti blitter Intel (langkah 2b Intel), bila menghemat CPU di Pi.
- **Catatan uji:** QEMU `raspi4b` tidak memodelkan V3D, jadi setiap langkah
  hanya terverifikasi di papan (foto layar + `dmesg v3d`, pola yang sama dengan
  laptop). Pi 5 (V3D 7.1) menyusul setelah Pi 5 boot (R5).
- **Status 2026-11-20:** 2b-2d **terverifikasi di Pi 4** (`GFX3D NATIVE OK
  (V3D 4.2 ...)` saat boot, `gpu v3d` 3/3 cek 3D, Ruang 3D di GPU). Uji
  pertama macet di shader tekstur: harus ada `thrsw` antara memulai lookup TMU
  dan `ldtmu` (seperti Mesa); job yang macet kini me-reset V3D. Belum: 2e
  (`gpu on`) belum diuji, uji alpha (texel alpha 0 tetap tergambar), depth
  antar-job, ukur fps sebelum/sesudah.

### B. GPU untuk ML / LLM (compute)

Target: inferensi model (LLM + CV) memakai GPU bila ada, CPU sebagai fallback,
lewat satu API -- `compute.rs` `Backend::Gpu` diisi sungguhan.

- **Lapisan compute generik:** buffer GPU (alokasi, map, salin), dispatch
  kernel dengan ukuran grid, fence/tunggu, dan antrean per proses; syscall
  `COMPUTE_OP` (ABI append-only) + pustaka managed `Buitenzorg.Compute`
  (tensor: matmul, add, mul, softmax, RMSNorm, RoPE, SiLU, attention) dengan
  implementasi CPU yang sama persis sebagai referensi (hasil dibandingkan per
  elemen dalam toleransi).
- **Backend Intel Gen9 (laptop):** GPGPU lewat render engine yang sudah jalan
  -- `PIPELINE_SELECT` GPGPU, `MEDIA_VFE_STATE`, `GPGPU_WALKER`, kernel EU
  (dimulai dari matmul/GEMV f32 tangan, lalu kuantisasi int8 / Q4 untuk LLM);
  memakai GGTT pool dan aturan invalidasi cache yang sudah ditemukan di 3D.
- **Backend V3D (Pi 4):** compute shader QPU lewat CSD bila tersedia di V3D
  4.2, atau user-mode QPU job (seperti `py-videocore6` / Mesa `v3d` compute);
  GEMV f32 dulu.
- **Backend virgl / virtio-gpu (QEMU):** compute shader GL 4.3 lewat virgl
  (bila host mendukung) untuk menguji API di QEMU tanpa papan.
- **LLM sungguhan:** pembaca **GGUF** (header, tensor info, kuantisasi Q4_0 /
  Q8_0), model kecil (mis. TinyLlama / Qwen kecil dalam batas RAM) dari Model
  Manager (`model.rs`, Hugging Face), tokenizer BPE, loop inferensi
  (KV-cache), sampling; `ask` / API AI memakai GPU bila ada. Ukur token/detik
  CPU vs GPU di laptop dan Pi.
- **Verifikasi:** self-test compute (matmul acak, GPU vs CPU dalam toleransi)
  -> `MILESTONE: COMPUTE GPU OK (backend ...)`; di QEMU tanpa GPU compute,
  fallback CPU harus jalan dan dilaporkan jujur.
- **Urutan:** API + CPU referensi -> Intel GEMV -> GGUF + LLM kecil di CPU ->
  LLM di GPU Intel -> V3D -> virgl.
- **Status 2026-11-20:** urutan diubah karena papan Pi tersedia.
  - Selesai: syscall `COMPUTE_OP` (72) dengan buffer per proses, GEMV, dan
    backend referensi CPU di kernel (`MILESTONE: COMPUTE OK`).
  - Selesai: backend **V3D** (kernel QPU lewat CSD, dibuat dengan assembler
    py-videocore6). **Belum diuji di papan.**
  - Selesai: **LLM GGUF** di `CLRHOST.ELF` (`llm.rs`: F32/F16/Q8_0/Q4_0,
    llama + GQA + KV cache, tokenizer SentencePiece). Identik dengan
    referensi numpy; matriksnya di GPU bila ada backend.
    `/disk/STORIES.GGU` + shell `llm`, `MILESTONE: LLM OK`.
  - Selesai (2026-11-21): API managed **`Buitenzorg.AI`** (`LanguageModel`
    Generate / Begin().Next() / Stream, `Vision.Edges/Grayscale/Histogram`),
    fungsi `ai*` untuk skrip UI (JS/TS/Python/C# script), app contoh
    **Asisten AI** (`masisten`), template di Studio (3), MagicAppGen
    (`managed-ai`, `js-ai`) dan VS Code / `bz new` (`ai-csharp`, `ai-js`).
  - `ask` memakai LLM GGUF ini (2026-11-22; `MILESTONE: ASK OK`).
  - 2026-12-16: **GEMV langsung pada bobot Q8_0/Q4_0** (bobot disimpan
    terkuantisasi, dikalikan per blok; stories15M Q4_0 ~17,5 MiB alih-alih
    ~60 MiB f32) dan **unduh dari Model Manager** (`bz model pull
    stories15m-q4` -> `munduh --fetch` tanpa memblokir, SHA-256 diverifikasi,
    `llm stories15m-q4`; `MILESTONE: MODEL MANAGER OK`).
  - 2026-12-23: backend **virgl** (compute shader GL 4.3 di host QEMU).
  - Belum: backend compute Intel (tak bisa diuji tanpa perangkat keras).

### C. Perbaikan RustNetRuntime (RustCLR)

Masalah di runtime managed diperbaiki **langsung di repo
`C:\experiment\VibeCoding\Vibe_Runtime\RustNetRuntime`** (commit + push di
sana, lalu naikkan pin `rev` di `userland/clrhost/Cargo.toml`), bukan
di-workaround di app. Yang terbuka sekarang:

- **`Thread.Join` macet ✓ diperbaiki (2026-11-21).** Penyebabnya bukan RustCLR
  melainkan heap clrhost: `linked_list_allocator` menelusuri seluruh daftar
  lubang pada setiap alokasi dan pelepasan, dan thread yang keluar melepas
  salinan interpreternya (ribuan free) sebelum menandai dirinya selesai. Pada
  heap yang terfragmentasi itu makan puluhan detik (replay di PC: 265 s).
  `clrhost/src/heap.rs` kini memakai 28 kelas ukuran (<= 4 KiB) di atas
  allocator daftar (replay yang sama 0,39 s); self-test Pengaturan kembali ke
  `Join` biasa dan memeriksa Join < 5 s.
- Celah RustBCL yang ditemui app (dicatat di CLAUDE.md: `MemoryStream`,
  `BinaryWriter`, `string.Split(string)`, `List.RemoveAll`, format string
  `ToString("X")`/`"F1"`, `Array.Clone`, ...) diisi di RustBCL agar app tidak
  perlu jalan memutar.

## 🏛️ v1.0 — "Buitenzorg" · Stable Release (x86-64) — *dirilis 2026-11-05*
Stabilkan API & ABI, security hardening, dokumentasi + tutorial, debugger +
profiler, instalasi ke hardware nyata, image resmi VMware/QEMU/Hyper-V/VirtualBox.
**Milestone:** rilis stabil.

- **Security hardening ✓ (2026-07-24):** validasi pointer user di **semua**
  syscall berpointer (`memory::validate_user_range`/`validate_user_cstr`).
  Menutup lubang nyata: app ring-3 sebelumnya bisa membuat kernel **membaca**
  memorinya sendiri ke serial (`DEBUG_WRITE`) dan **menulis** hasil syscall ke
  memori kernel (`SYS_STAT`/`PROC_LIST`/`FS_READ`/`NET_RECV`) — tulis-sembarang
  alias eskalasi privilege — atau mematikan kernel dengan pointer tak-terpeta.
  Cek hanya di jalur ring-3 (`dispatch_from_user`). Diverifikasi 14 probe
  bermusuhan → `MILESTONE: SECURITY OK`.
- **ABI dibekukan ✓:** `abi_v1_is_frozen` + `AbiV1IsFrozen` memaku versi,
  `COUNT`, ukuran+alignment 10 struct, dan kode error; kebijakan di `docs/abi.md`.
- **Benchmark regresi di CI ✓:** `scripts/bench.sh` (boot-to-READY + async-I/O
  ops/s vs budget) sebagai job baru. **Sekaligus memperbaiki bug CI:** workflow
  memicu di `main` padahal branch repo `master` — CI tak pernah jalan saat push.
- **Boot USB hardware — perkakas + dokumentasi SIAP ✓ (2026-07-24):**
  `scripts/flash-usb.ps1`/`.sh` menulis image raw ke USB dengan pengaman
  berlapis (hanya disk removable, tolak disk sistem, konfirmasi ketik,
  verifikasi baca-ulang) + `docs/install-hardware.md` (pilih firmware, jalur
  GUI, boot menu, tabel kompatibilitas + checklist verifikasi HW). **Validasi di
  mesin fisik menyusul** — tak bisa dari lingkungan dev; ditandai eksperimental.
- **Debugger + profiler ✓ (2026-07-24):** `scripts/debug-kernel.ps1`/`.sh`
  (GDB attach ke QEMU-paused dgn simbol kernel + helper `debug-kernel.gdb`) dan
  profiler zona TSC ter-instrumentasi (`profile.rs` — inert saat off; jalur
  panas syscall/compositor terinstrumentasi; shell `prof`; verifikasi
  `MILESTONE: PROFILER OK`). Docs `docs/debugging.md`. (DAP VS Code menyusul.)
- **Dokumentasi/tutorial rilis ✓ (2026-07-24):** `CHANGELOG.md` (riwayat per
  codename), `docs/tutorial.md` (tutorial nol→app berurutan), `docs/README.md`
  (indeks docs), README di-refresh ke status v0.16 + jalur v1.0.
- **Image Hyper-V VHDX ✓ (2026-07-24):** `make-vm-images` emit
  `buitenzorg.vhdx` (64 MiB whole-MiB via create+`convert -n`, krn `-O vhdx`
  telanjang 5,47 MiB ditolak Hyper-V & vhdx tak bisa di-resize) +
  `scripts/make-hyperv-vm.ps1` (buat VM Gen-1/BIOS, guarded + fallback manual).
  Konversi & pembuatan VM terverifikasi; boot Hyper-V nyata menyusul.
- **Lisensi ✓ (2026-07-24):** **MIT** — berkas `LICENSE` (© 2026 Gravicode
  Studios).
- **Siap PC nyata (v1.0-rc1, 2026-11-04) ✓:** driver native AHCI, NVMe, USB mass storage
  (xHCI, Bulk-Only + SCSI), partisi GPT, `/disk` hanya pada volume berpenanda `BZDISK.ID`
  (disk lain tak tersentuh), e1000 + DHCP, heap mengikuti ukuran layar, layar panic, log boot
  `/disk/BOOTLOG.TXT`, versi di satu tempat (`shell::VERSION`). Langkah smoke `[realpc]`: q35
  tanpa PS/2, UEFI, 2560x1440, boot dari flash disk, plus disk FAT asing yang checksum-nya
  dijaga. Ini menemukan panic di setiap boot normal pada PC ber-xHCI (entri PML4 jendela MMIO
  dibuat setelah CPU sekunder menyalin tabelnya).
- **PC fisik pertama ✓ (2026-11-05): Dell Latitude 7290** — desktop, `/disk` dari flash disk
  USB, app (Kalkulator, Catatan, Ruang 3D, Panen Buah 3D), keyboard + touchpad, restart/shutdown.
  Perbaikan dari uji itu: tunggu tanpa batas pada COM1 yang tidak ada (layar hitam), log boot di
  layar, cadangan tanpa PIT, xHCI menunggu port stabil, `dmesg`/`lspci`, pemindaian PCI lewat
  bridge, driver **Intel HD Audio** (terbukti di codec Realtek laptop: Piano berbunyi), SSD NVMe
  terdeteksi. Jaringan I219 belum didukung.
- **Berikutnya (dikerjakan, menunggu uji di laptop):** driver jaringan **Intel I219** (`e1000e.rs`) dan
  **dukungan GPU Intel tahap 1** (identifikasi + baca konfigurasi firmware, `gpu`). Tahap 2: mesin
  blitter untuk 2D; tahap 3: render engine untuk 3D (proyek besar, tak bisa diuji di QEMU).
  **Uji pertama (2026-11-05): GPU tahap 1 ✓** — UHD 620, stolen 32 MiB @ 0x7d800000, pipe A
  1366x768, plane 1A di GGTT 0x0 -> halaman 0x7d800000; framebuffer GOP = aperture + 0, jadi
  pemahaman GGTT terbukti (siap tahap 2). **I219: belum ada kartu di `ipconfig`**; sebabnya
  belum terlihat -> `ipconfig` kini menampilkan status bring-up dan `netup` mencoba lagi.
  Uji kedua: driver I219 lolos bring-up, tetapi DHCP tak dijawab -> penghitung kirim/terima +
  status link di `ipconfig`, setelan TX ala Linux untuk I219.
  **Uji keempat: jaringan I219 ✓** — DHCP 192.168.68.108, ping router berhasil (`NIC OK`).
  Penyebab: errata Tx-hang Kaby Lake (TARC0 2 permintaan) dan bit MULR `TCTL` yang terhapus.
- **GPU tahap 2a (dikerjakan, menunggu uji laptop):** mesin blitter Gen9 lewat ring buffer
  legacy, uji `gpu blit` (isi warna, salin dari memori sistem, baca balik, waktu GPU vs CPU).
  Tahap 2b: present desktop lewat blitter dengan cadangan CPU.
  **Uji laptop: tahap 2a ✓** (isi 1024x512: GPU 1,6 ms vs CPU 64,8 ms; kotak terlihat, baca balik
  4/4). **Tahap 2b dikerjakan** (menunggu uji): desktop dipresent lewat blitter sejak boot
  (`gpu on`/`gpu cpu`), jalur framebuffer-nya terbukti di QEMU dengan `gpu soft`.
- **GPU tahap 3 (3D, dikerjakan):** CPU tetap mengerjakan vertex, GPU meraster dengan pixel
  shader kecil rakitan tangan. 3a: render engine (RCS) jalan, uji `gpu render` (menunggu uji
  laptop); 3b segitiga solid; 3c Gouraud + depth + tekstur; 3d backend `gfx3d` ketiga.
  **Uji laptop: 2b ✓ (desktop lewat blitter, ~1,5 ms/frame GPU) dan 3a ✓ (RCS mode ring
  legacy jalan).** **3b ✓** (segitiga oranye dari render engine terlihat, baca balik cocok).
  **3c ✓** (Gouraud, depth test, tekstur terbukti di laptop setelah cache GPU di-invalidate).
  3d dikerjakan: render engine jadi backend `gfx3d` ketiga (native, self-test saat boot) --
  Ruang 3D / Panen Buah 3D digambar GPU. Batasan awal: tekstur belum dikali pencahayaan,
  koordinat tekstur affine.
  **3d ✓ (2026-11-05): `GFX3D NATIVE OK` di laptop, Ruang 3D dan Panen Buah 3D lebih lancar.**
  Dukungan GPU Intel tahap 1-3 selesai (UHD 620, Gen9). **Tekstur x pencahayaan ✓** (MUL rakitan
  sendiri, terbukti di laptop); screensaver tak lagi berkedip dengan app 3D. Sisa: tekstur
  perspektif, buang texel alpha 0, generasi Intel lain. **Perspektif + alpha test ✓ (terbukti di
  laptop dengan v1.0).** Sisa: generasi GPU Intel lain.
- **Terminal bisa digulir** (roda mouse, PageUp/PageDown, End), riwayat 1000 baris.
- *Sisa untuk v1.0 final:* **Hyper-V nyata** (butuh mesin + izin
  admin, langkah di `docs/install-hardware.md`), perbaiki temuannya, lalu versi `v1.0` + tag rilis.

## 🌍 v1.x — "Rimba" · Multi-Arch (ARM64 + RISC-V)
Port ARM64 lalu RISC-V lewat **HAL** yang dipisahkan dulu di x86-64, lalu
optimasi per-arsitektur. **Milestone:** boot ke desktop & jalankan app di
QEMU `-M virt` untuk ARM64 dan RISC-V.

### Audit keterikatan arsitektur (2026-11-01)
Dari 47 modul kernel, **24 sudah netral arsitektur** (WM/compositor, VFS, FAT,
shell/terminal, interpreter JS/TS/Python, AI, VMM perangkat lunak, net, pkg,
process, wallpaper/ikon, theme, …) — itu yang ikut pindah gratis. **23 modul
terikat x86**, dalam tiga kelompok:

| Kelompok | Modul | Pengganti di ARM64 / RISC-V |
|---|---|---|
| **Inti CPU** | `gdt` (GDT/TSS), `interrupts` (IDT), `usermode` (SYSCALL/SYSRET), `task` (asm context switch + FXSAVE), `smp` (LAPIC/INIT-SIPI), `memory`/`aspace`/`elf`/`allocator` (page table `x86_64::`), `profile`/`syscall` (RDTSC) | Vektor eksepsi EL1 + `SVC` / `stvec` + `ECALL`; tabel halaman TTBR0/TTBR1 (ARM) / Sv39–Sv48 (RISC-V); simpan-pulih FP/NEON / F-D; PSCI / SBI HSM untuk start core; counter `CNTVCT` / `rdtime` |
| **Perangkat PC (I/O port)** | `serial` (16550), `ata` (IDE PIO), `mouse`/`keyboard` (PS/2), `pci` (CF8/CFC), `rtc` (CMOS), `power` (ACPI PM1 + port QEMU), `audio` (AC'97) | PL011 / 16550-MMIO; **virtio-mmio/PCIe ECAM**: virtio-blk, virtio-input, virtio-gpu, virtio-net, virtio-sound; PL031 / Goldfish RTC; PSCI / SBI SRST untuk shutdown |
| **Boot** | `bootloader` 0.11 (BIOS/UEFI x86 saja), `BootInfo`, ACPI-only | Protokol boot multi-arch (**Limine**: x86-64/aarch64/riscv64) atau stub UEFI sendiri; penemuan platform **ACPI *atau* Device Tree** |

Yang sudah netral: **ABI syscall** (`bz-abi`: nomor + struct `#[repr(C)]`,
little-endian di ketiga arsitektur — hanya *instruksi* syscall yang beda),
mirror C#, format disk (FAT), format aset (BMP/ICONS.BIN).

### Rencana bertahap
1. **M0 — Ekstraksi HAL di x86-64 (tanpa ubah perilaku)** *(✓ 2026-11-01 dalam 3 increment: `arch/x86` + `platform/pc` + fasad `arch::cpu`; `arch::context`; `arch::paging` + `aspace` pindah ke `arch/x86` — allowlist pemeriksa batas CI kini **kosong**. Sisa antarmuka `irq`/`timer`/`console`/`smp` ikut dirapikan saat M1–M3 membutuhkannya)*. Modul `arch/`
   dengan antarmuka: `cpu` (halt, irq on/off, relax, timestamp), `irq`
   (controller + EOI + vektor), `timer`, `paging` (map/unmap/switch address
   space — termasuk model PDPT-swap saat ini), `context` (switch + entri user +
   entri syscall + simpan FPU), `smp` (start core, IPI), `console`. Driver port
   I/O pindah ke `platform/pc`. Gerbang: kernel x86-64 identik perilakunya
   (smoke 4-media + UEFI lolos), dan **CI cek bahwa modul generik tak lagi
   memakai `x86_64::`/`asm!`/port I/O**.
2. **M1 — Boot & penemuan platform multi-arch.** *(✓ 2026-11-01: increment 1 `boot::BootInfo` + `dtb.rs` (`DTB OK`); increment 2 boot lewat Limine (UEFI) sampai READY dengan set milestone yang sama — smoke `[limine]`)* Abstraksi `BootInfo` (peta
   memori, framebuffer, RSDP/DTB, offset peta fisik); dukungan Limine; parser
   Device Tree kecil di samping ACPI.
3. **M2 — Driver virtio** *(✓ 2026-11-01: blk/input/net/gpu/snd di atas virtio-PCI modern, smoke `[virtio]`; polling, virtio-mmio menyusul di M3)* (blk, input, gpu, net, sound) — juga mempercepat x86
   di QEMU dan menggantikan IDE PIO/PS/2/AC'97 di semua arsitektur.
4. **M3 — ARM64 (`aarch64-unknown-none`, QEMU `virt`).** *(increment 1 ✓ 2026-11-01: boot via Limine, vektor exception, DTB hidup, PL011, GICv3 + timer — `ARM64 BOOT OK`; target `aarch64-unknown-none-softfloat`. Increment 2 ✓: memori generik + heap berpaging + address space TTBR0 per proses — `ARM64 MEMORY OK`, `ARM64 ASPACE OK`. Increment 3 ✓: context switch + EL0 + syscall `SVC` — `ARM64 CONTEXT OK`, `ARM64 EL0 OK`. Increment 4 ✓: ELF + app C# (bflat linux-arm64) — `ARM64 CSHARP OK`. Increment 5 ✓: scheduler + proses + thread — `ARM64 MULTIPROC OK`. Increment 6 ✓: virtio-mmio — `/disk` (`ARM64 DISK OK`), PL031, virtio-gpu. Increment 7 ✓: seluruh kernel generik + app GUI C# + frame desktop — `ARM64 DESKTOP FRAME OK`. Increment 8 ✓: desktop interaktif (input virtio, tampil lewat virtio-gpu). Increment 9 ✓: SMP lewat PSCI CPU_ON — `ARM64 SMP SCHED OK`. **M3 selesai.**)* PL011, GICv3,
   generic timer, MMU 4K (TTBR0 = user, TTBR1 = kernel: address space per
   proses jadi lebih alami), EL0/EL1 + `SVC`, PSCI. Userland C#: bflat
   `linux-arm64` + shim `bzstart.rs` versi aarch64 (`svc #0`).
5. **M4 — RISC-V (`riscv64gc-unknown-none-elf`, QEMU `virt` + OpenSBI).**
   16550-MMIO, PLIC + timer SBI, Sv39/Sv48, U/S-mode + `ECALL`, SBI HSM.
   *(Increment 1 ✓ 2026-11-02: boot OpenSBI → edk2 → Limine → S-mode, NS16550 dari DTB, trap `stvec`, memori + heap di atas Sv48, address space per proses, timer SBI — `RISCV BOOT OK`. Increment 2 ✓: context switch + U-mode + `ECALL`, fault terisolasi — `RISCV UMODE OK`. Increment 3 ✓: program ELF (Rust) sebagai proses preemptif di scheduler bersama, thread + futex — `RISCV MULTIPROC OK`, `RISCV PROCESSES OK`. Increment 4 ✓: PLIC, Goldfish RTC, virtio-mmio `/disk` (baca/tulis) + virtio-gpu — `RISCV PLIC OK`, `RISCV DISK OK`. Increment 5 ✓: kernel generik penuh + desktop interaktif, JS/TS/Python, app GUI — `RISCV DESKTOP FRAME OK`, `VIRTIO INPUT OK`. Increment 6 ✓: SMP lewat SBI HSM, RFENCE + IPI — `RISCV SMP SCHED OK`. **M4 selesai (2026-11-02).**)*
   **Batas jujur:** .NET NativeAOT untuk RISC-V belum didukung resmi — app
   pertama di RISC-V berjalan lewat runtime JS/TS/Python (netral arsitektur);
   C# menyusul saat toolchain-nya siap.
6. **M5 — CI matrix** `qemu-system-{x86_64,aarch64,riscv64}` dengan smoke
   test yang sama (marker MILESTONE) per arsitektur. *(✓ 2026-11-02: job
   build + matrix smoke per arsitektur, mode strict, log sebagai artifact.
   Roadmap multi-arsitektur M0–M5 selesai.)*

## 🍓 v1.x — "Pucuk" · Raspberry Pi 4 & 5 (perangkat keras nyata, permintaan 2026-11-02)

Port ARM64 (M3) sudah berjalan di QEMU `virt`. Raspberry Pi adalah langkah ke
**perangkat keras nyata** pertama di luar PC, dan ternyata berbeda di banyak
tempat yang penting:

| | QEMU `virt` (sudah jalan) | Raspberry Pi 4 (BCM2711) | Raspberry Pi 5 (BCM2712) |
|---|---|---|---|
| CPU | Cortex-A72 (emulasi) | 4× Cortex-A72 1.5–1.8 GHz | 4× Cortex-A76 2.4 GHz |
| Interrupt | GICv3 | **GIC-400 (GICv2)** | **GIC-400 (GICv2)** |
| Firmware → kernel | edk2 → Limine | GPU firmware → **UEFI (pftf/RPi4 edk2)** → Limine | EEPROM bootloader → **UEFI (rpi5-uefi, edk2)** → Limine |
| Konsol | PL011 dari DTB | PL011 / mini-UART (GPIO 14/15) | UART di **RP1** (lewat PCIe) + header debug UART |
| Layar | ramfb / virtio-gpu | GOP dari UEFI → nanti mailbox VideoCore VI | GOP dari UEFI |
| Penyimpanan | virtio-blk | **EMMC2 (SDHCI)** kartu SD, USB lewat **VL805 xHCI** (PCIe) | **SDHCI** kartu SD, NVMe lewat PCIe 2.0, USB di RP1 |
| Jaringan | virtio-net | **GENET** (Broadcom) | Ethernet **Cadence GEM** di RP1 |
| Input | virtio keyboard/tablet | **USB HID** (keyboard/mouse) | USB HID lewat RP1 |
| Jam | PL031 | tidak ada RTC (NTP / tanpa jam) | **RTC bawaan** (baterai opsional) |

Jalur yang dipilih: **boot lewat UEFI + Limine**, sama dengan QEMU — firmware
komunitas edk2 untuk Pi 4 dan Pi 5 sudah menyerahkan Device Tree, framebuffer
GOP dan peta memori, jadi `limine.rs`, `boot::BootInfo`, `dtb.rs` dan paging
ARM64 dipakai apa adanya. Yang baru adalah **driver perangkat keras nyata**
(tanpa virtio) dan pengujian di papan sungguhan (tidak bisa diemulasikan
penuh di CI — QEMU `raspi4b` tidak memodelkan PCIe/USB/GENET; Pi 5 tidak ada
modelnya sama sekali).

1. **R1 — Boot Pi 4 ke konsol.** Image SD (`dist/buitenzorg-rpi4.img`: partisi
   FAT berisi firmware Pi + `RPI_EFI.fd` + Limine + kernel ARM64), driver
   **GICv2** (distributor + CPU interface; kernel saat ini hanya GICv3),
   PL011/mini-UART dari DTB, timer generik ARM. Marker: `RPI4 BOOT OK` lewat
   UART serial ke host. Uji awal di QEMU `-M raspi4b` (sebatas yang dimodelkan).
   *(Status 2026-11-02: `RPI4 BOOT OK` tercapai di QEMU `raspi4b` **dan di
   Raspberry Pi 4 Model B fisik (8 GB)** lewat UART; papan fisik menemukan bug
   sinkronisasi cache instruksi yang tidak terlihat di QEMU, sudah diperbaiki. Perubahan dari rencana: rute UEFI tidak bisa diuji di QEMU
   -- firmware berhenti di register RNG yang tidak dimodelkan, dan `raspi4b`
   tidak punya SD/PCIe -- jadi jalur "cadangan" `kernel8.img` dibangun dan
   menjadi bawaan image SD. Rute UEFI + Limine tetap ada di image, tinggal
   diaktifkan di `config.txt`, tetapi belum pernah berjalan. R2 harus memutuskan
   ulang: tanpa UEFI tidak ada GOP dan PSCI, jadi layar butuh mailbox VideoCore
   dan SMP butuh spin-table. Panduan: `docs/install-raspberry-pi.md`.)*
2. **R2 — Desktop di layar Pi 4.** Framebuffer GOP dari UEFI → window manager +
   desktop yang sama; SMP 4 core lewat PSCI (firmware UEFI menyediakannya).
   *(Selesai 2026-11-02, di rute langsung alih-alih UEFI: framebuffer lewat
   mailbox VideoCore, 4 core lewat spin table; desktop tampil di HDMI Pi 4
   fisik.)*
3. **R3 — Penyimpanan Pi 4.** Driver **SDHCI/EMMC2** (baca-tulis kartu SD) →
   `/disk` FAT seperti di PC; boot program & app dari kartu SD.
   *(Selesai 2026-11-02: driver SDHCI v3 PIO, slot EMMC2 dicoba lebih dulu;
   kartu 32 GB di Pi 4 fisik terpasang rw sebagai `/disk`, wallpaper, ikon,
   program C# dan app managed dimuat dari kartu.)*
4. **R4 — Input + jaringan Pi 4.** **PCIe** (bridge BCM2711) + **xHCI** (VL805) +
   **USB HID** keyboard/mouse; **GENET** Ethernet → stack jaringan yang ada.
   *(Selesai 2026-11-02, terverifikasi di Pi 4 fisik: PCIe gen 2 x1, VL805 +
   hub USB 2.0, keyboard full-speed + mouse; GENET 100 Mb/s, alamat dari DHCP,
   ping ke router; restart/shutdown lewat watchdog PM, sleep. Belum: perangkat
   USB low-speed di belakang hub VL805. Hot-plug USB ✓ 2026-11-19 (port root +
   hub USB 2.0, flashdisk dipasang di `/usb0`; diuji di QEMU).)*
5. **R5 — Raspberry Pi 5.** Image `buitenzorg-rpi5.img` (EEPROM bootloader →
   rpi5-uefi → Limine), CPU Cortex-A76, **RP1** lewat PCIe (UART, USB, Ethernet
   GEM), SDHCI, RTC bawaan; NVMe lewat PCIe memakai driver NVMe yang dirancang
   untuk PC.
6. **R6 — Matang di perangkat nyata.** *(Sebagian, 2026-11-02: GPIO/I2C/SPI/UART2-5/LED/sensor
   firmware untuk aplikasi lewat syscall `HW_*` + `Buitenzorg.Devices` (managed) /
   `bzhw.cs` (native), sampel Lab Perangkat + hwdemo; jam lewat SNTP. **Uji
   otomatis di papan ✓ 2026-11-19:** `bz pi update` mengirim kernel lewat jaringan,
   boot sekali lewat flag tryboot firmware dijaga watchdog PM (macet → kembali ke
   kernel lama), cek, lalu `pi promote`; workflow `.github/workflows/pi.yml`
   untuk runner self-hosted -- tanpa relay; diuji di QEMU kecuali flag tryboot
   dan timeout watchdog (perlu papan). **GPU V3D langkah 2a ✓ di papan** (V3D dinyalakan
   lewat power manager SoC seperti `bcm2835-power`, MMU GPU, job render control list:
   clear 256x128 dalam 23 us, setiap piksel benar → `V3D RENDER OK`). R5 (Pi 5) ditunda: belum ada
   papan.)* GPIO/I2C/SPI untuk proyek IoT (selaras
   dengan HAL RustCLR `rustclr-hal`), audio (PWM/HDMI), power (reboot/shutdown
   lewat firmware), validasi di papan fisik + dokumentasi instalasi
   (`docs/install-raspberry-pi.md`), dan uji otomatis di papan nyata
   (runner CI self-hosted dengan Pi yang dinyalakan lewat relay/PoE).

**Batas jujur:** Pi tidak bisa diuji penuh di QEMU — R1 bisa dicoba sebagian di
`raspi4b`, sisanya butuh papan fisik dan kabel serial USB-TTL. Firmware UEFI
Pi adalah proyek komunitas (bukan Raspberry Pi Ltd.); bila suatu saat tidak
memadai, jalur cadangannya adalah boot langsung dari firmware GPU
(`kernel8.img` + `config.txt`, entri ARM64 tanpa UEFI) — butuh entry point
sendiri tetapi tidak mengubah sisa kernel. *(Jalur ini kini sudah ada:
`arch/aarch64/rpi.rs`, dan menjadi bawaan sejak R1.)*

## 🌿 v2.x — "Sulur" · Ragam Perangkat: Ponsel, Tablet, TV, Jam Tangan, HMI/IoT (permintaan 2026-11-29)

Sulur adalah tunas yang merambat ke segala arah. Di versi ini kernel dan runtime
yang sama menjangkau **smartphone, tablet, TV, smartwatch, dan HMI/perangkat IoT**.
Shell (UI/UX) dipisahkan dari kernel dan WM, sehingga tiap kelas perangkat bisa
memakai shell yang berbeda dan bisa dikustomisasi. Prasyarat yang sudah ada:
port ARM64 + RISC-V (M3/M4), Pi 4 di perangkat nyata, `UI_SCALE`, event pointer
per jendela, layar penuh, launcher gamepad (navigasi d-pad di menu Mulai),
virtio-input, USB HID, dan sistem tema/ikon berbasis paket.

### Batas jujur (dicatat sebelum mulai)

- **Kernel ini butuh CPU 64-bit dengan MMU** (x86-64, ARMv8-A, RV64 + Sv39/48).
  Itu cocok untuk ponsel, tablet, TV, HMI, dan jam tangan kelas Cortex-A (misalnya
  Cortex-A53/A55). Jam tangan kelas **MCU** (Cortex-M, nRF52 seperti PineTime,
  tanpa MMU, RAM ratusan KiB) tidak bisa menjalankan kernel ini. Untuk kelas itu
  disiapkan profil terpisah **"Buitenzorg Mikro"**: shell jam + app C# di build MCU
  RustCLR (`tests/embedded.sh` di Vibe_Runtime sudah ada), tanpa proses/MMU.
- **Gaya shell = pola interaksi, bukan tiruan.** Shell terinspirasi pola Windows
  Phone, Windows Mobile, iOS, Android, Android TV, Apple TV, Windows IoT,
  HarmonyOS, Tizen, dan BlackBerry OS. Nama, logo, ikon, font, suara, dan aset
  merek tersebut **tidak** dipakai atau ditiru. Setiap shell punya nama dan aset
  Buitenzorg sendiri.
- **Ponsel sungguhan** butuh modem seluler, manajemen baterai, dan suspend yang
  matang. Ini pekerjaan perangkat keras yang panjang. Target perangkat nyata
  pertama adalah yang dokumentasinya terbuka (lihat §Perangkat keras nyata).
- **Cuttlefish** berjalan di host Linux dengan KVM (crosvm/QEMU). Di Windows
  pengembang, artinya perlu WSL2 dengan nested virtualization atau mesin Linux/CI.

### Lapisan baru (prasyarat semua shell)

| Lapisan | Isi | Sudah ada |
|---|---|---|
| **Profil perangkat** | `device.rs`: kelas perangkat (desktop/tablet/phone/tv/watch/hmi), dideteksi dari ukuran layar + DPI + jenis input, bisa dipaksa lewat `/disk/DEVICE.CFG`, `bz.profile=` di bootargs, atau fw_cfg; setting `DEVICE_PROFILE`, `ORIENTATION` | `UI_SCALE` 100/110/125, deteksi resolusi |
| **Multi-touch** | virtio-input multitouch (`ABS_MT_SLOT/TRACKING_ID/POSITION_X/Y`, QEMU `virtio-multitouch-*`), USB HID digitizer (touchscreen/pen), I2C-HID (tablet/laptop), touchscreen DSI Pi (FT5406 lewat mailbox firmware), goldfish events (emulator Android); hingga 10 kontak | input absolut tablet (1 kontak) |
| **ABI sentuh** | event pointer baru `TOUCH_DOWN/MOVE/UP/CANCEL` (id kontak, x, y, tekanan) + `GESTURE` (tap, double-tap, long-press, swipe, pinch, rotate, edge-swipe); `WIN_CTL TOUCH` agar app memilih event mentah atau gesture (append-only: kedua mirror + kedua tes + `docs/abi.md`) | event pointer/wheel/resize/relative |
| **Pengenal gesture** | di WM: tap vs drag (ambang jarak/waktu), long-press, flick dengan kecepatan, pinch/rotate dua jari, gesture tepi layar untuk shell (home, kembali, notifikasi, multitasking); app lama tetap jalan (kontak pertama = pointer utama) | - |
| **Keyboard layar (OSK)** | komponen shell seperti menu Mulai: muncul saat app memfokuskan teks (`WIN_CTL TEXT_INPUT` on/off + tipe: teks/angka/email/sandi/URL); tata letak QWERTY / angka / simbol; shift/caps; tahan untuk huruf beraksen; tombol besar dengan navigasi d-pad untuk TV; mode satu tangan. Ketikan masuk ke antrean keyboard biasa, jadi app lama tetap jalan. Nanti: prediksi kata dari LLM lokal | - |
| **Rotasi & area aman** | orientasi potret/lanskap (manual, lalu akselerometer), event RESIZE ke app, `safe area` (notch, layar bundar jam, overscan TV) | event RESIZE |
| **Daya perangkat mobile** | baterai (fuel gauge / ACPI battery), lampu latar, layar mati + suspend-to-idle, wake lock per app (`IDLE_INHIBIT` diperluas), getar | ACPI S5/reset, sleep ringan, `IDLE_INHIBIT` |
| **Sensor** | akselerometer/giroskop/cahaya/kompas lewat I2C (`HW_I2C`) dan virtio sensor bila ada; API managed `Buitenzorg.Devices.Sensors` | `HW_I2C` di Pi |
| **Remote TV** | HDMI-CEC di Pi (tombol remote → tombol navigasi), remote IR/USB, gamepad; navigasi fokus XY di Buitenzorg.UI | launcher gamepad |
| **App adaptif** | Buitenzorg.UI: breakpoint/AdaptiveTrigger, layout per orientasi, target sentuh ≥ 44 px, `TouchEventArgs`, manipulasi (pan/zoom/inersia), fokus XY untuk TV, `VirtualKeyboard.Show/Hide`; manifest `formFactors=` + `input=` sehingga App Store menyaring app per perangkat | Buitenzorg.UI desktop |

### Shell per kelas perangkat (paket shell, bisa diganti seperti tema)

Shell menjadi **paket** (`/disk/SHELLS/*.SHL`: nama, kelas perangkat, token tata
letak, perilaku gesture) di atas mesin shell bersama di `wm.rs` (status bar, area
notifikasi, launcher, multitasking, OSK). Setiap shell bisa disesuaikan pengguna:
warna lewat tema, ukuran ubin/ikon, urutan, dan gesture.

| Shell (nama Buitenzorg) | Kelas | Pola interaksi yang dirujuk | Inti |
|---|---|---|---|
| **Ubin** | phone/tablet | Windows Phone / Windows 10 Mobile | layar mulai berisi ubin hidup 1×1/2×2/4×2 yang menampilkan data app, daftar semua app A–Z, navigasi panorama/pivot, tombol kembali |
| **Saku** | ponsel kecil / perangkat genggam industri | Windows Mobile / PDA | menu Mulai + taskbar mini, tombol fisik/soft key, stylus, layar "Hari Ini" |
| **Taman** | phone/tablet | iOS / iPadOS | grid ikon berhalaman + dock, pusat kontrol dan notifikasi dari tepi atas, garis home + swipe untuk multitasking, widget di layar utama, split view di tablet |
| **Kebun Saku** | phone/tablet | Android | layar utama + laci app, panel notifikasi tarik dengan pengaturan cepat, navigasi 3 tombol atau gesture, widget, daftar app terbaru |
| **Layar Lebar** | tv | Android TV / Apple TV / Tizen TV | baris kartu konten, fokus d-pad dengan efek membesar, remote/CEC, mode overscan, OSK TV, screensaver foto |
| **Kartu Layanan** | phone/tablet/watch | HarmonyOS | kartu layanan (widget app yang bisa ditarik ke layar), kontrol perangkat sekitar, alur antar-perangkat (nanti, lewat bz-link) |
| **Bezel** | watch | Tizen / Wear | layar bundar atau kotak, wajah jam yang bisa diganti, navigasi bezel/crown (roda = rotasi), kartu notifikasi, daftar app melingkar |
| **Kotak Masuk** | ponsel dengan keyboard fisik | BlackBerry OS 10 | hub kotak masuk terpadu (notifikasi + pesan + email), gesture "intip", pintasan keyboard fisik satu huruf |
| **Kios** | hmi/iot | Windows IoT (assigned access) | satu app layar penuh tanpa shell, mode headless, watchdog app (restart otomatis), panel servis tersembunyi dengan PIN, mode sentuh industri (sarung tangan, target besar) |
| **Kebun** (yang ada) | desktop/laptop | gabungan Windows/macOS/GNOME | desktop + taskbar + menu Mulai sekarang, ditambah mode tablet (menu Mulai layar penuh, jendela dimaksimalkan, OSK) |

### Pemilihan shell: otomatis (berparameter) atau manual

Shell aktif ditentukan oleh **mode shell** dengan dua pilihan:

- **Otomatis** (bawaan): sistem memilih shellpack dari kondisi perangkat.
- **Manual**: pengguna memilih sendiri lewat Pengaturan.

Keduanya memakai data yang sama dan bisa digabung. Contohnya, mode otomatis
dengan shellpack pilihan sendiri untuk kelas "tablet".

**1. Fakta perangkat (`device.rs`, dihitung saat boot dan diperbarui saat ada perubahan)**

| Fakta | Sumber |
|---|---|
| Ukuran layar dalam piksel, rasio, orientasi | framebuffer / virtio-gpu / mailbox |
| Ukuran fisik (diagonal, DPI) | EDID (HDMI/eDP), DTB `width-mm/height-mm` panel, ACPI; jika tidak ada, ditebak dari resolusi |
| Bentuk layar (kotak/bundar), notch, overscan | DTB / paket profil / EDID (TV) |
| Input yang ada | sentuh (jumlah kontak), pena, keyboard fisik, mouse/touchpad, gamepad, remote/CEC, crown/bezel |
| Fitur lain | baterai, modem, sensor gerak, kamera, jaringan |
| Layar kedua / dok | hot-plug HDMI/DP, keyboard + mouse USB dipasang |

**2. Aturan (berparameter, bisa diubah)**

- **Kelas perangkat** diturunkan dari fakta lewat tabel aturan di
  `/disk/SHELLRULES.CFG`, dengan bawaan di kernel. Contoh aturan:
  - diagonal < 2" atau layar bundar → `watch`
  - diagonal 4–7" + sentuh + baterai → `phone`
  - 7–13" + sentuh tanpa keyboard → `tablet`
  - layar ≥ 32" dari EDID TV, atau remote/CEC tanpa mouse → `tv`
  - profil `hmi` dipaksa lewat konfigurasi → `hmi`
  - selain itu → `desktop`
  Setiap ambang (inci, DPI, jumlah kontak) adalah parameter yang bisa diubah.
- **Setiap shellpack menyatakan kecocokannya** di manifest `.SHL`. Contohnya
  `suits=phone,tablet`, `needs=touch`, `prefers=portrait`, `min_width=600`,
  `max_width=...`, `round=yes|no|any`, `input=dpad|touch|pointer`, dan bobot
  skor. Mode otomatis memilih shellpack dengan skor tertinggi untuk kelas itu.
  Jika skornya sama, pilihan terakhir pengguna untuk kelas tersebut yang menang.
- **Perpindahan saat berjalan** terjadi pada kejadian seperti memasang keyboard
  + mouse ke tablet, mencolok layar eksternal, atau rotasi:
  - Ada histeresis: kondisi baru harus stabil ±2 s sebelum dianggap berubah.
  - Perpindahan tidak memaksa. Muncul notifikasi "Beralih ke mode desktop?"
    dengan pilihan *Ya / Selalu / Tidak pernah*, yang disimpan per kejadian.
  - Aplikasi menerima event RESIZE/`DEVICE_CHANGED`, dan jendelanya dipertahankan.
- **Shell per layar**: dengan monitor eksternal, layar ponsel/tablet bisa tetap
  memakai shell sentuh, sementara layar eksternal memakai Kebun (desktop).

**3. Manual lewat Pengaturan**

- Lokasinya di **Pengaturan > Tampilan > Shell**, dengan isi:
  - Mode: Otomatis / Manual.
  - Shellpack untuk tiap kelas perangkat.
  - Kustomisasi shell aktif: tata letak, ukuran ubin/ikon, gesture, gaya
    navigasi 3 tombol atau gesture, posisi dock/taskbar.
  - Tombol **"Kenapa shell ini?"**, yang menampilkan fakta dan aturan yang
    menang.
  - Pratinjau sebelum menerapkan.
- **Shell terminal**:
  - `shell` menampilkan status;
  - `shell auto`;
  - `shell set NAMA [--class tablet]`;
  - `shell list`;
  - `shell why`;
  - `shell rules reload`;
  - `shell preview NAMA`.
- **Override saat boot**: `bz.shell=` / `bz.profile=` di bootargs atau fw_cfg,
  berguna untuk emulator dan CI. Override boot mengalahkan konfigurasi.
- **Penyimpanan**: `/disk/SHELL.CFG` (mode, pilihan per kelas, kustomisasi);
  jawaban "Selalu/Tidak pernah" ikut tersimpan di sini.
- **ABI**: kunci `SETTING` baru `SHELL_MODE`, `SHELL_PACK`, `DEVICE_PROFILE`
  (append-only), dan query fakta perangkat untuk app (`DEVICE_INFO`) sehingga
  app adaptif membaca data yang sama dengan shell.

**4. Pengaman**

- Shellpack yang gagal dimuat, atau tidak cocok dengan layar (misalnya shell jam
  di layar 4K), dibatalkan dan sistem kembali ke shell bawaan kelasnya. Ada
  catatan di log dan notifikasi.
- Kombinasi tombol pemulihan, **Super + Ctrl + Esc** atau tahan tombol daya 5 s
  di perangkat sentuh, mengembalikan mode ke Otomatis dengan shell bawaan.
- Shell **Kios** terkunci: keluar dari Kios atau mengganti shell butuh PIN servis.
  Pemilihan otomatis tidak boleh mengganti Kios.

### Pengujian di emulator

| Target | Untuk | Cara | Catatan |
|---|---|---|---|
| **QEMU** (`virt` ARM64/RISC-V, x86 q35) | semua profil, CI | `-device virtio-multitouch-pci` / `virtio-multitouch-device`, virtio-gpu dengan resolusi potret (mis. 720×1600, 1080×2400 lewat `xres/yres`), `bz.profile=phone` di bootargs/fw_cfg; skrip mengirim sentuhan lewat QMP `input-send-event` (`abs` + `btn touch`, multi-slot) | perangkatnya sudah ada di QEMU 10.2 di mesin dev; smoke baru `[phone]`, `[tablet]`, `[tv]`, `[watch]` |
| **Emulator Android** (Android Studio, "ranchu" berbasis QEMU) | phone/tablet/tv | `emulator -avd <AVD arm64> -kernel <Image ARM64> -no-snapshot -show-kernel -qemu ...`; perangkat: virtio-gpu, virtio-input multitouch, goldfish events/battery/pipe | kernel perlu **header Image arm64 Linux** (`code0/code1`, `text_offset`, `image_size`, magic `ARM\x64`) di depan entri langsung yang sudah dipakai Pi: entri MMU-mati dengan DTB di x0 sama dengan protokol boot arm64 Linux. Driver goldfish battery/events menyusul |
| **Cuttlefish** (crosvm/QEMU, host Linux + KVM) | phone/tablet/tv, perangkat virtual CI | kernel dikemas sebagai **Android boot image** (`mkbootimg`: kernel + ramdisk + cmdline `bz.profile=phone`) dan dimuat U-Boot Cuttlefish; semua perangkat virtio (gpu, input multitouch, console, vsock, net, blk) | butuh Linux atau WSL2 dengan nested KVM; target arm64 dan x86_64; vsock untuk bz-link tanpa jaringan |
| **Renode** (Antmicro) | hmi/iot, watch, regresi otomatis | platform RISC-V 64 (SiFive FU540 / HiFive Unleashed) dan platform Cortex-A yang didukung (daftar dicek dulu), ditambah model sensor/I2C/UART/touch; uji Robot Framework di CI | juga profil **Mikro** (Cortex-M, nRF52/STM32) untuk jam tangan MCU; deterministik, cocok untuk uji HMI |

### Perangkat keras nyata (urutan yang realistis)

1. **Pi 4 + layar sentuh DSI 7" resmi** (HMI/kios + tablet kecil): touch FT5406
   lewat mailbox firmware, lampu latar lewat firmware. Papan Pi 4 sudah ada.
2. **Pi 4 sebagai TV box**: HDMI-CEC (remote TV), shell Layar Lebar, video layar penuh.
3. **PinePhone / PinePhone Pro, PineTab2**: dokumentasi terbuka (Allwinner A64,
   RK3399, RK3566), panel MIPI-DSI + touch Goodix, PMIC + baterai, modem Quectel
   lewat USB (SMS/panggilan lewat AT command menyusul).
4. **Jam tangan Cortex-A** (bila ada papan terbuka), atau **PineTime** untuk profil Mikro.
5. **Panel PC industri x86** dengan touchscreen USB HID: jalur PC + driver USB digitizer.

### Fase

- **S0 — Profil perangkat + header Image arm64** ✓ (2026-11-29): `device.rs`, setting profil, `bz.profile=`; kernel ARM64 bisa di-boot loader bergaya Linux (`qemu -kernel`, emulator Android, U-Boot Cuttlefish). Smoke `[phone]` di QEMU ARM64 dengan layar potret. Fakta perangkat + tabel aturan kelas (`SHELLRULES.CFG`) + `shell why`.
- **S1 — Multi-touch + gesture** (sebagian, 2026-11-29: virtio multitouch, ABI, gesture, Buitenzorg.UI selesai; digitizer USB/I2C-HID/FT5406/goldfish belum): driver virtio multitouch, USB HID digitizer, ABI sentuh, pengenal gesture, routing ke app; Buitenzorg.UI `TouchEventArgs` + manipulasi. Self-test menyuntikkan urutan sentuh (tap, drag, pinch) → `MILESTONE: TOUCH OK`.
- **S2 — Keyboard layar** ✓ (2026-11-29, dilengkapi 2026-12-11): OSK + `WIN_CTL TEXT_INPUT`; TextBox Buitenzorg.UI memintanya otomatis; tata letak teks/angka/simbol/TV; huruf beraksen (tahan huruf), mode satu tangan (`OSK_HAND` 26), kebijakan + tangan disimpan di `DESKTOP.CFG`, jendela terlalu tinggi dipendekkan di atas keyboard → `OSK OK`.
- **S3 — Mesin shell + paket shell** *(selesai sebagian, 2026-11-29: `shellpack.rs` + `wm_mobile.rs`, Kebun tablet / Kebun Saku / Taman / Kios, otomatis + manual + tombol pemulihan → `SHELL PACKAGES OK`, `SHELL SELECT OK`, `SHELL LAYOUTS OK`; 2026-12-11: tawaran beralih *Ya/Selalu/Tidak pernah/Nanti* + shell baru memudar masuk; 2026-12-20: shell per layar untuk layar virtio-gpu, `displays.rs` + `wm_displays.rs` → `DISPLAY SHELLS OK`)*: shell Kebun dipisah dari `wm.rs` menjadi mesin bersama + paket `.SHL`; mode tablet untuk Kebun; shell pertama **Kebun Saku** dan **Taman** (pola yang paling umum); **pemilihan shell otomatis** (skor `suits/needs/prefers`, histeresis, tawaran beralih saat dok/rotasi, shell per layar) **dan manual** (Pengaturan > Tampilan > Shell, perintah `shell`, `bz.shell=`, `SHELL.CFG`, kunci `SETTING` `SHELL_MODE`/`SHELL_PACK`/`DEVICE_PROFILE`, tombol pemulihan) → `SHELL PACKAGES OK`, `SHELL SELECT OK` (self-test: fakta palsu ponsel/tablet/TV/jam/desktop memilih shell yang benar, override manual menang, Kios tidak tergantikan).
- **S4 — Ponsel/tablet** *(selesai sebagian, 2026-12-08)*: rotasi + area aman (`display.rs`, `ROTATION OK`), status bar (sinyal/baterai/jam), notifikasi tarik + **pengaturan cepat** (senyap, tema, putar layar, kecerahan, Pengaturan), app terbaru, baterai + lampu latar + layar mati saat diam (`handheld.rs`, `HANDHELD OK`, syscall `DEVICE_INFO` 79); shell **Ubin**, **Saku**, **Kotak Masuk**, **Kartu Layanan**; shell non-desktop mulai di berandanya. **Belum:** boot di emulator Android (emulator di mesin ini hanya punya image x86_64, dan emulator Android tidak menjalankan tamu arm64 di host x86), Cuttlefish (butuh host Linux/WSL2 + KVM; WSL tidak terpasang). Suspend-to-idle + wake lock selesai 2026-12-11 (proses user dibekukan 30 s setelah layar mati, `IDLE_INHIBIT` / Kios menahan).
- **S5 — TV** *(selesai sebagian, 2026-12-08)*: shell **Layar Lebar** (baris kartu, fokus d-pad), **fokus XY** di Buitenzorg.UI (`Window.XYFocus`, `MoveFocus`, `BringIntoView`), OSK TV, overscan (setting `OVERSCAN`, area aman); Kalkulator bisa dipakai dengan remote. **Belum:** HDMI-CEC di Pi 4 (register CEC vc4 tak bisa diuji di QEMU; perlu papan + TV), uji di emulator Android TV.
- **S6 — Jam tangan** *(selesai sebagian, 2026-12-08)*: shell **Bezel** (bundar/kotak, empat wajah jam, cincin app, crown = roda), profil 320×320 / 454×454 di QEMU (smoke `[watch]`: 454×454 bulat → Bezel; ramfb QEMU meminta baris kelipatan 16 byte, jadi lebar dibulatkan ke kelipatan 4 = 452). Profil **Mikro** (MCU): `userland/mikro` = firmware Cortex-M4 tanpa MMU/OS yang menjalankan app jam .NET (`MIKROJAM.DLL`, `dotnet build` biasa) dengan RustCLR tanpa `std`/thread, di QEMU `mps2-an386` (UART CMSDK, SysTick 1 kHz, keluar lewat semihosting) -> `MIKRO OK` (smoke `[mikro]` bila `scripts/build-mikro.*` sudah dijalankan; CI tidak membangunnya). **Belum:** Mikro di papan nyata (PineTime/nRF52) dan Renode.
- **S7 — HMI/IoT** *(selesai sebagian, 2026-12-08)*: shell **Kios** dengan **assigned access** (`kiosk.allow=`: hanya program Kios + yang diizinkan boleh dimulai), **watchdog app** (`kiosk.watchdog=`: jendela yang tak membaca input sekian detik → program dimulai ulang; `KIOSK OK`), **headless** (`bz.headless=1` atau tanpa layar: shell di konsol serial, `HEADLESS OK`, smoke `[headless]`), PIN servis, **target sentuh besar** (setting `TOUCH_MODE` → tombol/combo/baris list Buitenzorg.UI ≥ 48 px); driver sentuh layar DSI 7" resmi Pi (**FT5406** lewat buffer firmware, `platform/virt/ft5406.rs`). **Belum diuji:** FT5406 di papan (belum ada layar DSI); Robot Framework di Renode (Renode tidak terpasang).
- **S9 — HP Android bekas** *(sebagian, 2026-12-15)*: kernel ARM64 dikemas sebagai Android `boot.img` (`bzimage bootimg`, header v0/v2, preset MSM8916 lewat lk2nd dan SDM845 lewat ABL) untuk `fastboot boot` dari RAM; layar dari `simple-framebuffer`, /disk dari ramdisk boot image, reserved-memory dihormati, UART debug Qualcomm (UARTDM/GENI). Diuji di QEMU sebagai pengganti bootloader HP (smoke `[phone-bootimg]`). **Berikutnya:** boot di HP sungguhan (Galaxy A5 2015 / Redmi 2 dengan lk2nd, atau Poco F1), lalu layar sentuh I2C (Focaltech/Goodix/Synaptics), USB OTG (DWC3 mode host), dan eMMC (SDHCI msm). Panduan `docs/install-android-phone.md`.
- **S8 — App adaptif & toko** ✓ (2026-12-08): manifest `formFactors=` / `input=` (bzpkg + `PKGS.CFG`, `AppManifest` + skema + `bz pack`), App Store (`PKG_LIST`) dan `bz list` menyaring per perangkat, template `bz new phone-csharp | tv-csharp | watch-csharp | kiosk-csharp` (masing-masing dengan `--selftest`), panduan `docs/form-factors.md`; kelas ukuran `Window.Compact/Medium/Expanded` + `Window.Adaptive`; layout ponsel/TV untuk Kalkulator, Catatan, Musik, Peramban, Pengaturan (dicek di self-test masing-masing).

## 🔮 Pasca-1.x (jangka panjang)
SMP/NUMA matang · driver GPU modern + NPU · WiFi/Bluetooth/USB luas ·
~~container & sandboxing lanjut~~ ✓ 2026-12-24 (`wadah`, [docs](docs/containers.id.md)) ·
~~marketplace app/tema/game/model AI~~ ✓ 2026-12-24 (Pasar + repo resmi, [docs](docs/packages.id.md)) ·
GenAI video/audio real-time.

### 🧪 Eksperimen pasca-v1.0: link CoreLib .NET ASLI (`--stdlib:dotnet`)
Proyek riset tersendiri (multi-sesi, hasil tak pasti) untuk menautkan **BCL .NET
resmi + GC WorkstationGC** dari bflat, menggantikan Buitenzorg.Bcl tulisan-sendiri
dengan **LINQ/Regex/Tasks/StringBuilder resmi**. Investigasi v0.15 inc 6 memetakan
jalurnya:
- `--stdlib:dotnet` default link **dinamis ke glibc** (`libc.so.6`/`libpthread`/
  `libdl`/`ld-linux`) → perlu **link statik-freestanding** dengan PAL & crt sendiri.
- Butuh **glue entry internal bflat** (`__managed__Startup`/`RhInitialize`) yang
  tak muncul di output `-c` → reverse-engineering.
- ~150 simbol leaf PAL (banyak SUDAH ADA dari v0.15: mmap+reserve/commit, thread,
  futex→mutex, clock, thread-self, malloc/free/calloc/realloc, memcpy/memset;
  sisanya stdio/TLS `__tls_get_addr`/pthread_key/`SystemNative_LowLevelMonitor_*`/
  C++ new-delete/getenv/sigaction — banyak bisa stub).
- Link `libbootstrapperdll.o` + `libRuntime.WorkstationGC.a`, lalu tembus **fault
  startup GC/EEType/cctor** (banyak cctor CoreLib butuh GC+statics; sulit di-debug
  bare-metal).
Dijadwalkan **setelah v1.0** karena berisiko & tak boleh menghambat rilis stabil.

---

## Utang Teknis Lintas-Versi (backlog)

Item yang belum tuntas dan dijadwalkan menyusul (lihat anotasi di [Progress.md](Progress.md)):

- [x] Pi 4 (QEMU raspi4b): `programs done; frames leaked: 1` ✓ 2026-12-24: benar frame permanen kursor firmware (`rpi_io::cursor_image`), dialokasikan saat program pertama menggerakkan kursor; kini dikecualikan dari hitungan dan smoke mewajibkan 0 juga di raspi4b.
- **JIT untuk C# managed** — selesai (2026-12-23): satu penghasil kode untuk **x86-64, ARM64 dan RISC-V** mengompilasi semua metode kecuali yang runtime-async; instruksi yang tak punya padanan kode mesin dijalankan interpreter di tengah metode terkompilasi. **`Reflection.Emit`** ✓ 2026-12-16 (`DynamicMethod` + `ILGenerator`), `AssemblyBuilder`/`TypeBuilder` lengkap ✓ 2026-12-20; compiler C# di dalam OS ✓ 2026-12-16 (`csc` = Roslyn 4.12 di RustCLR, `docs/csharp-compiler.md`). Sisa: on-stack replacement, frame terkompilasi di `Exception.StackTrace`, uji di perangkat keras ARM64/RISC-V.
- **APIC + SMP** — sebagian (2026-11-01): LAPIC BSP (virtual wire), MADT, AP dibangunkan (`SMP OK`); increment 2: GDT/TSS per-AP, timer LAPIC di AP, IPI ping + TLB shootdown, state per-CPU via ID LAPIC (`SMP PERCPU OK`). Increment 3: proses ring-3 paralel di semua core (`SMP SCHED OK`). Increment 4: kernel SMP simetris dengan Big Kernel Lock — syscall & task kernel di semua core (`SMP KERNEL OK`). Increment 5: lock berbutir halus — syscall memori/scheduler/konsol tanpa BKL (`SMP FINELOCK OK`, ×2,25 di 4 CPU). WM/KEY_READ/registry proses/RTC menyusul. I/O APIC ✓ (`IOAPIC OK`). Lock WM dipecah (kanvas per jendela + komposisi dari snapshot); thread paralel dalam satu proses (`SMP THREADS OK`). FS tanpa BKL; syscall dengan interrupt menyala. Proses (spawn/wait), jaringan, paket, audio kini juga tanpa BKL. Siklus hidup proses/thread tanpa BKL (2026-11-24). 2026-12-15: HW_* papan, AUDIO_READ (klaim mikrofon dengan CAS), DEVICE_INFO, FS_LIST_LONG dan SETTING GET juga tanpa BKL; **NUMA** dari SRAT/SLIT (frame dari node CPU sendiri dulu, `NUMA OK`). Sengaja tetap di bawah BKL: SETTING SET dan SHELL_RUN (keduanya mengubah subsistem yang juga dijalankan desktop), CRASH_REPORT (program sedang mati). 2026-12-16: **penjadwalan sadar-NUMA** (tiap task punya node rumah; CPU memilih task rumahnya dulu) dan **heap kernel per node** (alokasi dari heap node CPU sendiri, tumpah ke heap boot).
- ~~**Driver native NVMe/AHCI/USB & e1000**~~ — ✓ 2026-11-04 (AHCI, NVMe, USB mass storage, e1000, e1000e I219, Realtek, Wi-Fi Intel 8265 + CYW43 Pi).
- ~~**Filesystem journaled**~~ — ✓ 2026-11-24 (`JOURNAL.SYS`, subfolder ✓ 2026-11-03, nama panjang VFAT ✓ 2026-12-15). Sistem berkas lain ✓ 2026-12-15: exFAT baca-tulis; NTFS, ext2/3/4, ISO 9660 baca. 2026-12-16: replay jurnal ext4, kompresi NTFS, UDF, partisi extended; 2026-12-19: UDF sparable/VAT/metadata 2.50. 2026-12-20: menulis ext2/3/4, HFS+ baca, menulis NTFS. 2026-12-23: APFS baca, HFS+ terkompresi + replay jurnal, NTFS memecah/menggabung B-tree.
- ~~**TCP**~~ — ✓ 2026-11-03 (IPv4) dan 2026-11-25 (IPv6), plus DNS, TLS 1.3, HTTP, WebSocket.
- ~~**Boot manager multi-OS**~~ — ✓ 2026-12-19: `boot scan/apply/default/timeout/clear` menulis sistem lain (Windows, distro Linux, systemd-boot, GRUB, rEFInd, `EFI/BOOT`) dari partisi GPT disk lain ke menu Limine (`protocol: efi`, `guid(...)`); smoke `[bootmgr]` me-*chainload* program UEFI uji setelah restart. Hanya image Limine UEFI; belum diuji di PC ber-Windows/Linux. Panduan `docs/boot-manager.md`.
- ~~**Multi-proses preemptive di ring 3**~~ — ✓ (argv/`wait`, tutup jendela = proses berakhir, reklamasi frame, SMP).
- ~~**Tiling WM**~~ — ✓ 2026-12-18: mode ubin master-stack per desktop (`tile on|off|ratio N|master`, menu klik-kanan "Mode ubin"), jendela baru/ditutup/diminimalkan ikut tertata, seret ke petak lain = tukar tempat. Disimpan di DESKTOP.CFG. Pintasan keyboard ✓ 2026-12-19 (Super+T/Enter/H/L/J/K, Shift+J/K). Hapus aplikasi dari Pengaturan (halaman Aplikasi) ✓ 2026-12-19. Kompresi bawaan (zip/7z/tar.gz/tar.xz/cab, buka tar.bz2/RAR-store; Terminal, Berkas, C#, skrip) ✓ 2026-12-19. Sisa: tata letak lain (grid/monocle). Settings ✓, notifikasi ✓, pipe/redirect shell ✓.
- ~~**VS Code DAP debugging + debug bridge**~~ — ✓ 2026-11-08 (skrip, native) dan 2026-12-13 (C# managed tingkat sumber). Banyak thread, membuka objek, *evaluate* (2026-12-16); evaluate yang menjalankan getter/`ToString`/metode (2026-12-18). Sisa: operator, panggilan statis.
- ~~**Popup Avalonia**~~ — ✓ 2026-12-14 (overlay layer jendela).
- ~~**System.Drawing / SkiaSharp**~~ — ✓ 2026-12-16: `LockBits`/`UnlockBits`, `SKPath.Op`/`Simplify`/`SKPathOpBuilder`, semua efek path, Perlin noise, PDF (`SKDocument.CreatePdf`; halaman vektor sejak 2026-12-23), `SKRuntimeEffect` (SkSL diinterpretasi CPU), iterator region. Sisa: GPU.
- ~~**Teks bidi campuran**~~ — ✓ 2026-12-15, lengkap 2026-12-16: UAX #9 penuh (`unicode-bidi`), termasuk bidi di dalam satu kata dan karakter kontrol arah (LRM/RLM/ALM, embedding, override, isolate).

---

## Urutan & Ketergantungan Kritis

1. **GPU (v0.11) sebelum AI (v0.12)** — AI butuh compute API + fallback CPU.
2. **Runtime C# penuh (GC/CoreCLR)** membuka library kaya (`Buitenzorg.Drawing`
   penuh, task manager kaya, BCL) — dikerjakan bertahap dari v0.9.
3. **Multi-proses** adalah prasyarat task manager yang benar-benar "kill proses
   lain"; versi awal (v0.9) memantau task kernel + app tunggal, disempurnakan
   saat multi-proses matang.
4. **HAL multi-arch** disiapkan sejak awal; port ARM64/RISC-V setelah stabil x86-64.
5. **Ragam perangkat (v2.x "Sulur")** berdiri di atas port ARM64/RISC-V dan Pi 4:
   profil perangkat + multi-touch + keyboard layar dulu (S0–S2), baru mesin shell
   dan shell per kelas perangkat (S3–S7); jam tangan MCU memakai profil Mikro.
