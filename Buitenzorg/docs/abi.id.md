# Syscall ABI v1 — Kontrak Rust ↔ C#

Sumber kebenaran: [`kernel/abi/src/lib.rs`](../kernel/abi/src/lib.rs) (`bz-abi`).
Mirror C#: [`runtime/Buitenzorg.Runtime/Sys/`](../runtime/Buitenzorg.Runtime/Sys/).
Keduanya dijaga selaras oleh test kontrak identik (`cargo test -p bz-abi` ↔
`AbiContractTests.cs`).

[English](abi.md) · **Bahasa Indonesia** · ← [Indeks dokumentasi](README.id.md)

## Aturan (requirements.md §4)

1. **C ABI saja** — `extern "C"` + P/Invoke (`[LibraryImport("bzsys")]`).
2. **Marshalling minimal** — hanya primitif, pointer, dan struct `#[repr(C)]` /
   `[StructLayout(LayoutKind.Sequential)]`.
3. **Nomor stabil** — append-only; tidak pernah dinomori ulang setelah rilis.
4. **Zero-copy** — data besar (framebuffer, file, tensor) lewat shared memory.
5. **GC-aware pinning** — objek managed di-`fixed`/pin selama pointer dipegang Rust.

## Tabel syscall v1

| # | Nama | a0 | a1 | Hasil |
|---|---|---|---|---|
| 0 | `ABI_VERSION` | — | — | versi ABI (saat ini `1`) |
| 1 | `DEBUG_WRITE` | ptr (u64) | len (u64) | byte tertulis |
| 2 | `EXIT` | exit code | — | tidak kembali |
| 3 | `YIELD` | — | — | 0 |
| 4 | `TICKS` | — | — | tick timer sejak boot (PIT ~18,2 Hz) |
| 5 | `FB_INFO` | ptr → `FramebufferInfo` | — | 0 = sukses |
| 6 | `WIN_CREATE` | title ptr | title len | window id (a2 = (w≪32)\|h) |
| 7 | `WIN_CMD` | window id | ptr → `DrawCmd` | 0 = sukses |
| 8 | `WIN_PRESENT` | window id | — | 0 (recompose desktop) |
| 9 | `KEY_READ` | — | — | 1 char (0 bila kosong) |
| 10 | `PROC_LIST` | buffer ptr (ProcInfo[]) | max count | jumlah entri ditulis |
| 11 | `PROC_KILL` | pid | — | 0 = sukses |
| 12 | `SYS_STAT` | ptr → `SysStat` | — | 0 = sukses |
| 13 | `MMAP` | size (u64) | prot (u64) | base VA (syserr di rentang tinggi bila gagal) |
| 14 | `MPROTECT` | addr (u64) | size (u64) | 0 = sukses (a2 = prot) |
| 15 | `MUNMAP` | addr (u64) | size (u64) | 0 = sukses |
| 16 | `THREAD_CREATE` | entry rip (u64) | arg (u64) | thread id (a2 = user stack top); syserr bila gagal |
| 17 | `THREAD_JOIN` | thread id (u64) | — | 0 setelah thread selesai |
| 18 | `THREAD_EXIT` | exit code (u64) | — | tidak kembali |
| 19 | `FUTEX_WAIT` | addr (u64) | expected (u64) | 0 (blok bila *addr==expected sampai di-wake) |
| 20 | `FUTEX_WAKE` | addr (u64) | count (u64) | jumlah thread yang dibangunkan |
| 21 | `THREAD_SELF` | — | — | id thread pemanggil |
| 22 | `CLOCK_MONO` | — | — | pencacah monotonik (siklus TSC) |
| 23 | `AUDIO_STAT` | ptr → `AudioInfo` | — | 0 = sukses |
| 24 | `AUDIO_SET_VOLUME` | volume 0..=100 (u64) | — | 0 = sukses (non-zero = un-mute) |
| 25 | `AUDIO_TONE` | frekuensi Hz (u64) | durasi ms (u64) | 0 = sukses (DMA, non-blocking) |
| 26 | `AUDIO_PLAY` | ptr PCM i16 stereo | panjang byte (u64) | 0 = sukses |
| 27 | `PKG_LIST` | ptr `PkgInfo[]` | max count (u64) | jumlah entri ditulis |
| 28 | `PKG_SET` | ptr nama | panjang nama (u64) | 0 = sukses (a2 = 1 pasang / 0 hapus) |
| 29 | `FS_LIST` | ptr path (NUL-term) | ptr `FsEntry[]` | jumlah entri (a2 = max; path kosong = daftar mount) |
| 30 | `FS_READ` | ptr path (NUL-term) | ptr buffer keluaran | jumlah byte dibaca (a2 = max byte; 0 = tidak ada) |
| 31 | `IS_INTERACTIVE` | — | — | 1 bila sesi interaktif (desktop hidup), 0 saat boot-demo headless |
| 32 | `FS_WRITE` | ptr path (NUL-term) | ptr buffer sumber | jumlah byte ditulis (a2 = jumlah byte; 0 = gagal/read-only) |
| 33 | `CLOCK_RTC` | ptr `RtcTime` | — | 0 = sukses (tahun/bulan/hari/jam/menit/detik dari CMOS RTC) |
| 34 | `NET_SOCKET` | kind (0 = UDP) | — | handle socket (≥ 1), 0 = gagal |
| 35 | `NET_BIND` | handle | port | 0 = sukses |
| 36 | `NET_SEND` | handle | ptr `NetDatagram` + payload | jumlah byte payload terkirim (a2 = panjang payload) |
| 37 | `NET_RECV` | handle | ptr `NetDatagram` + ruang payload | panjang payload; 0 = tidak ada (non-blocking, a2 = max) |
| 38 | `NET_CLOSE` | handle | — | 0 = sukses |
| 39 | `NET_INFO` | ptr `NetInfo` | — | 0 = sukses (alamat + status + counter) |
| 40-69 | *(lihat tabel lengkap di [abi.md](abi.md), bahasa Inggris)* | | | |
| 70 | `FS_READ_AT` | path NUL-terminated | buffer | byte terbaca dari offset `a2 >> 24`, maks `a2 & 0xFFFFFF` (maks 4 MiB per panggilan); lebih sedikit di akhir berkas, 0 setelahnya. Membaca berkas besar per bagian (runtime C memuat data game dengannya) |
| 72 | `COMPUTE_OP` | operasi \| handle << 8 | sesuai operasi | Komputasi GPU (`bz_abi::compute_op`): INFO -> jenis \| perataan baris << 16 \| perataan kolom << 32 (`compute_kind`: 0 referensi CPU kernel, 1 V3D, 2 virgl, 3 Intel); ALLOC -> handle; WRITE / READ (a2 = offset << 32 \| panjang); FREE; GEMV (a0 = op \| W << 8, a1 = x \| y << 32, a2 = baris \| kolom << 32) -> mikrodetik GPU. Buffer milik proses, dibebaskan saat proses keluar. |
| 71 | `FONT_OP` | operasi \| id fon << 8 \| ukuran piksel << 24 | sesuai operasi | Fon TrueType / OpenType (`bz_abi::font_op`): COUNT, INFO (`keluarga TAB Regular\|Bold TAB mono TAB berkas`), FIND (keluarga, bold) -> id, METRICS -> ascent \| descent << 16 \| tinggi baris << 32, MEASURE (teks) -> lebar, INSTALL (`SUMBER
| 78 | `PROF_ZONE` | nama zona NUL-terminated (<= 31 byte) | lama dalam nanodetik | 0. Satu kali jalan sebuah zona profil; shell `prof zones [PID]` menampilkannya. Dengan `a2` != 0 panggilan ini menamai kode yang dibuat program selagi berjalan (JIT): `a0` = nama (<= 255 byte), `a1` = awal, `a2` = panjang dalam byte; dipakai `prof`, laporan crash, dan `dbg` |
| 81 | `FS_LIST_LONG` | ptr path (UTF-8, NUL-term; kosong = daftar mount) | ptr buffer | ukuran seluruh daftar dalam byte (a2 = ukuran buffer); buffer diisi hanya bila muat. Rekaman: `u16 panjang (LE) \| u8 flag (1 = folder) \| nama UTF-8` -- nama panjang VFAT, yang terpotong di `FsEntry` 23 byte milik `FS_LIST`. Setiap argumen path berupa UTF-8 paling panjang `PATH_MAX` = 1024 byte (sebelum 2026-12-15: 255 byte, dibaca sebagai Latin-1) |
| 82 | `SECRET_OP` | op ([`secret_op`]: GET 0, SET 1, DELETE 2, LIST 3, MASKED 4) \| kapasitas << 8 | ptr nama (NUL-term, <= 64 byte) | GET/LIST/MASKED: panjang (buffer di a2, diisi bila muat); SET/DELETE: 0 (a2 = nilai, NUL-term, <= 4096 byte). Brankas rahasia (`vault.rs`): nilai terenkripsi di `/disk`, tidak pernah dicatat di log. SET/DELETE butuh `system`, GET butuh `ai.cloud` dan paket hanya mencapai nama berawalan `ai/`; ditolak = `DENIED` |
| 83 | `SCREEN_OP` | op ([`screen_op`]: INFO 0, CAPTURE 1, KEY 2, POINTER 3, TEXT 4, VIEWERS 5) | CAPTURE: buffer `u32`; KEY: kode set-1 (`\| 0x100` setelah E0); POINTER: `x \| y << 16`; TEXT: skalar Unicode; VIEWERS: jumlah | CAPTURE: panjang buffer dalam piksel; KEY: 1 ditekan / 0 dilepas; POINTER: tombol (bit 0 kiri, 1 kanan, 2 tengah) `\|` takik roda (i8) << 8 | INFO/CAPTURE: `lebar \| tinggi << 16 \| frame << 32` (desktop yang tersusun, 0x00RRGGBB, tanpa penunjuk); lainnya 0. Untuk server remote desktop (VNC, RDP): masukan masuk ke antrean yang sama dengan keyboard dan mouse lokal. Hanya `system` |
| 84 | `AIO_OP` | op ([`aio_op`]: SETUP 0, ENTER 1, CLOSE 2) \| ring << 8 | SETUP: memori ring (rata 64 byte); ENTER: jumlah hasil yang ditunggu | SETUP (a2 = jumlah permintaan, pangkat dua 2..=1024): id ring; ENTER (a2 = paling lama sekian nanodetik, 0 = tanpa batas): jumlah hasil yang bisa dibaca; CLOSE: 0. I/O asinkron (gaya io_uring): `AioRing` (64 byte), lalu `AioSqe` (64 byte, masing-masing satu syscall dengan argumennya), lalu `AioCqe` dua kali jumlahnya (16 byte). Lihat [async-io.id.md](async-io.id.md) |
| 85 | `FS_WRITE_AT` | path (NUL-term) berkas yang sudah ada | data | byte tertulis (a2 = `offset << 24 \| panjang`, paling banyak 1 MiB per panggilan), 0 bila filesystem menolak. Isi lama di tempat itu diganti, berkas memanjang bila data melewati akhirnya; celah sebelum `offset` terbaca sebagai nol. FAT (`/disk`, `/ram`) hanya mengubah cluster yang bersangkutan; di filesystem lain yang bisa ditulis, berkasnya ditulis ulang. Aturan izinnya sama dengan `FS_WRITE` |
| 86 | `TTY_OP` | operasi ([`tty_op`]) \| terminal << 8 (0 = milik program sendiri) | sesuai operasi | terminal tempat program berjalan: ukuran, kursor, tombol satu per satu, Ctrl+C, apakah alirannya dialihkan; untuk aplikasi yang menampilkan terminal: buka, ubah ukuran, tombol, penunjuk, tempel, keadaan. Lihat [Terminal](#terminal-tty_op-86). `INVAL` = tidak punya terminal |
| 87 | `THREAD_TLS` | penunjuk thread (0 atau alamat milik program) | -- | 0. Penyimpanan per thread: basis FS di x86-64, `TPIDR_EL0` di ARM64 (program juga boleh menulisnya sendiri), tidak perlu apa-apa di RISC-V (`tp` register biasa). Mengikuti thread saat berganti tugas. |
BERKAS
SHA256`, perlu `system`), REMOVE (nama 8.3, perlu `system`), GENERATION. Alias id 0xFFF0 UI, 0xFFF1 UI tebal, 0xFFF2 judul UI, 0xFFFE monospace. Draw op 14 `DRAW_TEXT_FONT` menggambar dengan satu fon (`_pad` = id \| px << 16, `w` > 0 memotong, `h` > 0 = lebar sel monospace); setting 10 `UI_FONT` / 11 `MONO_FONT` memilih fon desktop |

Error dikembalikan di rentang atas `u64`: `NOSYS = u64::MAX`, `INVAL = u64::MAX - 1`.

## 🔒 Model keamanan pointer (hardening v1.0)

**Setiap pointer dari ring 3 tidak dipercaya.** Sebelum hardening ini, syscall
menyalin lewat pointer mentah apa adanya, sehingga app tak-istimewa bisa:

- `DEBUG_WRITE(alamat_kernel, len)` → kernel mencetak memorinya sendiri ke serial
  (**kebocoran informasi**);
- `SYS_STAT` / `PROC_LIST` / `PKG_LIST` / `FS_READ` / `NET_RECV` dengan
  `out_ptr = alamat_kernel` → kernel **menulis hasil ke memori kernel**
  (**tulis-sembarang = eskalasi privilege penuh**);
- pointer tak-terpeta → kernel **page fault di dalam syscall** lalu mati.

Sekarang `memory::validate_user_range(ptr, len, need_write)` mensyaratkan:

1. rentang tidak `wrap` dan seluruhnya **di bawah `USER_ADDR_MAX` = 0x20_0000_0000** (128 GiB)
   (semua peta kernel — heap `0x4444_4444_0000`, jendela memori fisik, image
   kernel — ada di atasnya);
2. **setiap halaman** dalam rentang **present** dan `USER_ACCESSIBLE`;
3. untuk buffer keluaran, halamannya juga **writable** (`user_write`).

`validate_user_cstr` melakukan hal sama untuk path NUL-terminated (dicek ulang
tiap batas halaman). Pengecekan hanya berlaku pada jalur **ring 3**
(`dispatch_from_user`, dipanggil dari entry SYSCALL); pemanggil kernel-internal
(`dispatch`) memang mengirim alamatnya sendiri dan tetap dipercaya.

Diverifikasi headless oleh `syscall::security_self_test()` — 14 probe bermusuhan
(alamat kernel, halaman tak-terpeta, rentang meluap, panjang wrap, null) harus
semuanya ditolak dengan `INVAL` → `MILESTONE: SECURITY OK`.

## 🧊 Pembekuan ABI v1 (v1.0)

Tabel v1 **beku**: nomor syscall append-only, layout struct tidak boleh berubah.
Penjaganya mekanis — `abi_v1_is_frozen` (Rust) + `AbiV1IsFrozen` (C#) memaku
`ABI_VERSION`, `COUNT`, serta **ukuran + alignment tiap struct** dan kode error.
Menambah syscall = tambah konstanta, naikkan `COUNT`, perbarui kedua test.
Mengubah syscall/struct yang sudah ada = **versi ABI mayor baru**, bukan edit.

## Kelompok syscall

**Kelengkapan BCL (pra-v1.0):** `FS_WRITE` melengkapi `System.IO` (tulis file —
butuh mount writable, mis. RAM disk FAT12 `/ram`); `CLOCK_RTC` memberi
`System.Globalization` / `BzDateTime` jam dinding sungguhan (`rtc.rs`, CMOS,
BCD/biner + 12/24 jam, dibaca ulang sampai dua sampel sama agar tak ter-tear);
`NET_*` memberi `System.Net.Sockets` socket **UDP nyata** di atas stack loopback
(`net.rs`: Ethernet/ARP/IPv4/ICMP + UDP dengan checksum pseudo-header). Wrapper
shim: `bz_fs_write`, `bz_clock_rtc`, `bz_net_socket`/`bind`/`send`/`recv`/`close`/`info`.

> **Batas jujur:** hanya **UDP** yang ada. `sock_kind::STREAM` (TCP) ditolak
> dengan `INVAL`, jadi `System.Net.Http` (`BzHttp`) baru lapisan pesan (build
> request / parse response), bukan klien — begitu TCP mendarat, klien = `BzHttp`
> + stream. Perangkatnya juga masih **loopback** (belum ada driver NIC, e1000
> menyusul), jadi datagram hanya sampai ke mesin ini sendiri.

**Package manager (v0.16 App Store):** `PKG_LIST` mengembalikan katalog registry
(`pkg.rs`) + status terpasang; `PKG_SET` memasang/menghapus paket by nama (gating
`run`). Shim: `bz_pkg_list` / `bz_pkg_set`.

**File I/O (v0.16):** `FS_LIST` menjelajah direktori VFS; `FS_READ` membaca isi
file ke buffer klien (mis. Image Viewer memuat `PHOTO.BMP`, editor membuka file).
Shim: `bz_fs_list` / `bz_fs_read`.

**Audio (v0.16):** driver AC'97 (`audio.rs`) — enumerasi PCI (kelas 0x04/0x01),
cold-reset codec, mixer (master + PCM-out volume), dan playback PCM 16-bit stereo
48 kHz lewat DMA bus-master (buffer descriptor list). `AUDIO_TONE` membangkitkan
sinus di kernel; `AUDIO_PLAY` menyalin PCM klien ke buffer DMA. Shim:
`bz_audio_stat`/`set_volume`/`tone`/`play`; library `Buitenzorg.Audio`
(`Mixer`/`Tone`) di atasnya.

**Sync/TLS/clock (v0.15 increment 3):** `FUTEX_WAIT`/`FUTEX_WAKE` menambah state
scheduler **Blocked** (thread benar-benar diblok, bukan busy-yield) — fondasi
mutex/cond. Shim menyediakan `bz_mutex_lock`/`unlock` di atasnya. `THREAD_SELF` =
fondasi `pthread_self`/TLS. `CLOCK_MONO` = TSC (PAL memasangkannya dengan
frekuensi untuk `Stopwatch`/`GetTimestamp`).

**Threading (v0.15 increment 2, kooperatif):** `THREAD_CREATE` menjalankan
`entry(arg)` di ring 3 pada stack `a2`, berbagi address space; thread dijadwalkan
kooperatif (yield lewat `YIELD`). Tiap thread punya SYSCALL kernel stack sendiri
(terpisah dari stack interrupt TSS). Shim:
`bz_thread_create`/`join`/`exit`/`bz_yield`.

**SMP:** proses *dan* thread dalam satu proses berjalan paralel di semua CPU.
Memori yang dibagi antar-thread harus diakses dengan atomik shim (`bz_atomic_add`,
`bz_atomic_add32`, `bz_atomic_cas32`) atau di bawah mutex futex (`bz_mutex_lock`
/ `BzMutex`); heap runtime (`new`, array) aman-thread. `TICKS` dan `CLOCK_MONO` dijawab tanpa lock kernel. Syscall
lain dijalankan di CPU pemanggil: syscall memori (`MMAP`/`MPROTECT`/`MUNMAP`),
scheduler (`YIELD`, `THREAD_SELF`, `FUTEX_*`), konsol (`DEBUG_WRITE`), sistem
jendela (`WIN_*`, `FB_INFO`, `KEY_READ`), file (`FS_*`), registry dan kontrol
proses (`PROC_LIST`, `PROC_ARGS`, `PROC_SPAWN`, `PROC_WAIT`, `SYS_STAT`), jam
(`CLOCK_RTC`), jaringan (`NET_*`), paket (`PKG_*`) dan audio (`AUDIO_*`) hanya
memakai lock subsistemnya sendiri sehingga berjalan paralel antar-CPU;
`EXIT`, `THREAD_EXIT`, `PROC_KILL`, `THREAD_CREATE` dan `THREAD_JOIN` di bawah
Big Kernel Lock.

> **Catatan register (penting):** syscall meng-clobber `rcx` + `r11` (instruksi
> `syscall`) **dan** `r8`/`r9`/`r10` plus register caller-saved lain (marshaling
> kernel entry + C dispatch). Inline-asm syscall sisi user harus mendeklarasikan
> `r8`/`r9`/`r10` (dan register argumen) sebagai clobbered, kalau tidak nilai yang
> disimpan di sana bisa rusak melintasi syscall.

**Memory PAL (v0.15).** `prot` (flag `mmap_prot`, OR-kan): `NONE=0`, `READ=1`,
`WRITE=2`, `EXEC=4`. `MMAP` memetakan `ceil(size/4096)` halaman anonim di arena
mmap user (0x2000_0000..0x6000_0000), di-reset per proses. Ini fondasi memori
yang dipakai runtime .NET/GC untuk managed heap.

**Reserve/commit (increment 5):** `MMAP` dengan `prot=NONE` hanya **mereservasi**
rentang alamat (tanpa frame) — pola yang dipakai GC .NET untuk memesan heap besar
di muka. `MPROTECT` dengan akses (READ/WRITE) **meng-commit on demand**: halaman
yang belum ter-map dapat frame zeroed baru; yang sudah ter-map hanya di-re-flag.
Jadi reservasi 256 MiB tak menghabiskan RAM fisik sampai benar-benar dipakai.

**Saat disentuh (`LAZY=8`, 2026-12-25):** bersama flag akses, `MMAP` dan
`MPROTECT` langsung menjawab, dan sebuah halaman baru mendapat frame (berisi nol,
64 KiB sekali) saat pertama kali disentuh program, atau saat menjadi bagian buffer
yang diberikan ke syscall. Dipakai untuk heap dan stack: stack 16 MiB hanya memakan
yang benar-benar dipakai. Panggilannya tetap gagal bila frame bebas di mesin lebih
sedikit daripada halaman rentangnya; program yang menyentuh halaman saat frame sudah
habis dihentikan. Dengan `EXEC`, dan di wadah yang memorinya dibatasi, flag ini
diabaikan: halaman langsung di-commit. Kernel yang lebih tua juga mengabaikannya.

## Struct bersama

`FramebufferInfo` — `#[repr(C)]`, 7 × u64 = **56 byte**:
`address, size, width, height, stride, bytes_per_pixel, pixel_format`.
Pixel format: `0 = RGB`, `1 = BGR`, `2 = GRAY`, `255 = UNKNOWN`.

`DrawCmd` (v0.8) — `#[repr(C)]`, **48 byte**:
`op:u64, x,y,w,h:i32, color:u32, _pad:u32, text_ptr:u64, text_len:u64`.
Op: `0 = fill_rect`, `1 = draw_text`, `2 = clear`, `3 = line`, `4 = ellipse`,
`5 = fill_ellipse`, `6 = rect` (v0.9), `7 = blit` (v0.16). Warna `0x00RRGGBB`.
**`blit`**: `text_ptr` = buffer piksel ARGB klien (`w`×`h` `u32`, `text_len`
byte), disalin ke canvas window di (x,y). Ini fondasi renderer software sisi-klien
`Buitenzorg.Drawing` (model compositor WPF/Avalonia).

`ProcInfo` (v0.9) — `#[repr(C)]`, **64 byte**:
`pid:u64, state:u64, cpu_ticks:u64, kind:u64, name:[u8;32]`.
State: `0=runnable, 1=running, 2=finished`. Kind: `0=kernel task, 1=user app`.

`SysStat` (v0.9) — `#[repr(C)]`, **48 byte**:
`uptime_ticks, tick_hz, heap_used, heap_total, task_count, mem_total_mib` (semua u64).

`AudioInfo` (v0.16) — `#[repr(C)]`, **48 byte**:
`present, sample_rate, channels, bits, volume, muted` (semua u64). `present`/`muted`
= 0/1; `volume` = 0..=100.

`PkgInfo` (v0.16) — `#[repr(C)]`, **48 byte**:
`name:[u8;24], category:[u8;16], installed:u64`. Nama/kategori null-padded ASCII.

`FsEntry` (v0.16) — `#[repr(C)]`, **32 byte**:
`name:[u8;24], is_dir:u64`. Nama null-padded ASCII; `is_dir=1` untuk mount/direktori.

`RtcTime` (pra-v1.0) — `#[repr(C)]`, **48 byte**: `year, month, day, hour, minute, second` (semua u64).

`NetDatagram` (pra-v1.0) — `#[repr(C)]`, **16 byte**: `addr:[u8;4], port:u32, length:u64`; payload menyusul persis setelahnya.

`NetInfo` (pra-v1.0) — `#[repr(C)]`, **48 byte**: `addr:[u8;8], up, tx_datagrams, rx_datagrams, icmp_replies, arp_replies`.

## Status implementasi

- **Kernel** (`bzkernel/src/syscall.rs`): dispatcher lengkap untuk tabel v1,
  dicapai dari ring 3 lewat entry SYSCALL/SYSRET (`usermode.rs`) dan, untuk
  self-test boot, langsung dari konteks kernel. Argumen pointer ring-3 divalidasi
  (lihat model keamanan di atas).
- **C#** (`BzSys`): facade seragam — `NativeSyscalls` (P/Invoke `bzsys`, dipakai
  ketika berjalan di Buitenzorg) atau `HostSyscalls` (simulasi host untuk dev/test).

## Menambah syscall baru

1. Tambah konstanta di `bz-abi` (`sysno`) **di akhir tabel**, naikkan `COUNT`.
2. Mirror di `SyscallNumbers.cs`.
3. Implementasi di `bzkernel/src/syscall.rs` + (bila perlu) `HostSyscalls`.
4. Update test kontrak **di kedua sisi**, test pembekuan, dan tabel di atas.

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*

## Terminal (`TTY_OP`, 86)

Terminal ada di kernel (`tty.rs`): layar, riwayat, shell di dalamnya, dan baris yang sedang
diketik. Terminal desktop, Konsol, dan aplikasi lain hanya menampilkannya. `a0` = operasi |
terminal << 8.

**Untuk program yang dijalankan di sebuah terminal** (terminal 0 = miliknya sendiri; `INVAL` bila
tidak punya):

| Op | Nama | Argumen | Hasil |
|---|---|---|---|
| 0 | `SIZE` | -- | kolom \| baris << 16 |
| 1 | `CURSOR` | -- | kolom \| baris << 16, mulai 0 |
| 2 | `MODE` | 0 baris utuh, 1 tombol satu per satu, 2 tombol termasuk Ctrl+C | 0; kembali ke baris saat program selesai |
| 3 | `READ` | buffer, panjang \| milidetik << 32 (0xFFFFFFFF = tanpa batas) | byte (UTF-8), 0 = tidak ada sampai waktu habis, `u64::MAX - 16` = habis |
| 4 | `CATCH` | 1 = program mengurus Ctrl+C sendiri | 0 |
| 5 | `SIGNAL` | milidetik menunggu | 0 tidak ada, 1 Ctrl+C, 2 Ctrl+Break, 3 jendela ditutup, 4 ukuran berubah |
| 6 | `STREAMS` | -- | bit: 1 masukan dari terminal, 2 keluaran ke terminal, 4 keluaran dibaca perintah lain |
| 7 | `ERROR` | byte, panjang | 0: ditulis ke berkas dari `2> BERKAS`; `INVAL` = program dijalankan tanpa itu, cetak galat dengan `DEBUG_WRITE` |

Keluaran lewat `DEBUG_WRITE`, dengan urutan escape yang dijelaskan di [terminal.id.md](terminal.id.md).

**Untuk aplikasi yang menampilkan terminal** (izin `system`): `OPEN` 16 (lebar \| tinggi << 16 dalam
piksel, ukuran fon), `CLOSE` 17, `RESIZE` 18, `KEY` 19 (karakter, 1 Shift \| 2 Alt \| 4 Ctrl),
`POINTER` 20, `WHEEL` 21, `PASTE` 22, `STATE` 23 (mengisi `TtyState`, 56 byte), `TEXT` 24 (judul,
pilihan, folder, semuanya, tautan), `EDIT` 25 (salin, pilih semua, batal pilih, gulir, bersihkan, fokus),
`RUN` 26 (satu baris perintah). Draw op 15 `DRAW_TERMINAL` dari `WIN_CMD` menggambarnya: `x`, `y`, `_pad` = nomornya.

**Untuk aplikasi yang menjalankan perintah tanpa layar** (izin `system`): `COMMAND` 27 (baris perintah
atau satu skrip utuh, panjangnya; di belakangnya, masing-masing setelah satu NUL, `$1`, `$2` ...)
menjalankannya di shell tersendiri, dengan folder, variabel, dan `$?` sendiri, lalu mengembalikan
nomornya. `OUTPUT` 28 (seperti `READ`) mengambil yang dicetaknya selama ia berjalan; `INPUT` 29 (byte,
panjang; 0, 0 = sudah semua) mengembalikan jumlah byte yang diterima. Setelah `OUTPUT` menjawab
"habis", `STATE` memuat kode keluarnya. `CLOSE` menghentikan yang masih berjalan dan membebaskannya.
Paling banyak 64 sekaligus; semuanya berakhir bersama aplikasinya.

**Bentuk penunjuk** (`WIN_CTL` 13 `CURSOR`, a1 = `bz_abi::cursor`): panah 0, tangan 1, teks 2, ubah ukuran 3-6
(kiri-kanan, atas-bawah, dua diagonal), geser 7, tunggu 8, silang 9, dilarang 10, tanpa penunjuk 11. Berlaku di
atas area isi jendela sampai diubah lagi.

**Judul jendela** (`WIN_CTL` 14 `TITLE`, a1 = teks UTF-8 diakhiri NUL, paling banyak 255 byte): judul baru, misalnya
nama dokumen atau halaman yang sedang tampil. `INVAL` untuk widget.

**Umur kejadian** (`WIN_CTL` 15 `EVENT_AGE`): berapa nanodetik yang lalu kejadian yang terakhir diambil dengan
`WIN_EVENT` itu terjadi. Hitung klik ganda dari sini, bukan dari saat program yang sedang sibuk sempat membacanya.
