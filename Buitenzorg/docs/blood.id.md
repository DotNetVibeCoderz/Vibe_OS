# Program Blood di Buitenzorg

Program **Blood** untuk Buitenzorg adalah proyek workspace Blood biasa
(`package.blood` + `workspace.blood`) dengan pustaka standar `std` lengkap (di
atas lapisan [POSIX / musl](posix.id.md) milik Buitenzorg) serta paket SDK
native **`bz`** untuk jendela desktop, gambar 2D, audio, berkas, dan syscall
ABI v1. `bz pack` mengompilasi silang menjadi ELF statis non-PIE untuk
**x86-64** dan **ARM64**, lalu mengemasnya menjadi [satu pemasang](packages.id.md).

```sh
bz new desktop-blood my-app     # berjendela; console-blood = program terminal
cd my-app
bz pack .                       # -> my-app.bzpkg (x86_64 + aarch64)
bz deploy .                     # ... atau langsung ke perangkat yang berjalan
```

## Persiapan toolchain (sekali di PC)

Kompilasi silang aplikasi Blood berjalan langsung di Windows, Linux, maupun
macOS tanpa WSL atau sysroot Linux terpisah. Blood menghasilkan LLVM IR murni
(`--emit ir` dengan `BLOOD_CPU=generic`), yang kemudian dikompilasi dan di-link
terhadap `userland/posix` (musl + `libbz.a`) memakai Zig 0.13:

```sh
scripts/fetch-doom.sh           # sekali: zig 0.13 (Windows: .\scripts\fetch-doom.ps1)
scripts/prepare-posix.sh        # sekali: musl + libbz.a (Windows: .\scripts\prepare-posix.ps1)
scripts/fetch-blood.sh          # sekali: Blood v0.0.24 (Windows: .\scripts\fetch-blood.ps1)
```

Versi Blood dipin ke v0.0.24 agar build tetap stabil selama Blood masih pra-1.0.
Lokasi compiler dapat diarahkan dengan `$BZ_BLOOD` (atau lewat `PATH`).

## Program konsol

```blood
namespace halo

pub fn main() -> u8 {
    provide { bz.Sys } {
        let argv = bz.args()
        bz.println("Halo dari Blood, ${argv.len()} argumen")
        0
    }
}
```

Layanan standar Blood (`std.sys.Stdio`, `std.sys.Fs`, `std.sys.Clock`,
`std.sys.Poll`, `std.sys.Net`, `std.tasks.PoolTasks`, `std.sync.{Atomic, Mutex,
Shared, Channel}`, `std.json`) berjalan native di atas `userland/posix` —
termasuk multithreading, sinkronisasi futex, serta `epoll` + `eventfd`.

## Program jendela desktop

```blood
namespace jendela

pub fn main() -> u8 {
    provide { bz.Sys } {
        let .Some(win) = bz.Window.open("Halo Blood", 360, 220) else {
            bz.println("butuh desktop")
            return 0
        }
        while !win.is_closed() {
            while win.next() is .Some(event) {
                match event {
                    .Key { code } => if code == bz.key.ESC { return 0 },
                    .Close => return 0,
                    _ => {},
                }
            }
            win.clear(0x14201A)
            win.text(24, 24, "Halo dari Blood!", 0xE6F0E8, .Heading)
            win.present()
            bz.sleep_ms(16)
        }
        0
    }
}
```

Lihat `sdk/templates/desktop-blood` untuk contoh lengkap dengan tombol penghitung
yang hanya menggambar ulang saat ada perubahan.

## Paket `bz` (`sdk/native/blood/bz`)

Setiap proyek hasil `bz new *-blood` menyertakan salinan lokal `bz/`
(`workspace.blood` mendaftarkan `[".", "bz"]`), sehingga `blood check`,
`blood lint`, `blood test`, dan `bz pack .` berjalan mandiri dari folder mana pun.

| Simbol | Gunanya |
|---|---|
| `bz.print`, `bz.println`, `bz.write_bytes` | Keluaran konsol (`DEBUG_WRITE`). |
| `bz.read_line()`, `bz.terminal_size()` | Masukan baris dan ukuran terminal (`TTY_OP`). |
| `bz.args()` | Argumen CLI (`"kata berkutip"` tetap utuh). |
| `bz.nanos()`, `bz.sleep_ms(ms)`, `bz.yield_now()` | Jam monotonik, jeda, dan yield. |
| `bz.cpu_count()`, `bz.is_interactive()`, `bz.exit(code)` | Info sistem dan keluar segera. |
| `bz.fs.{stat, read, read_text, write, write_text, mkdir, remove, rename}` | Akses VFS native (`/disk`, `/ram`, `/usb0`, ...). |
| `bz.Window.open(judul, w, h)` | Membuka jendela desktop (`.None` tanpa desktop). |
| `win.next()` | `bz.Event` berikutnya: `Move`, `Down`, `Up`, `Leave`, `Wheel`, `Resize`, `Close`, `Key`. |
| `win.{clear, rect, stroke_rect, line, ellipse, gradient_v, text, pixels, present, ctl}` | Menggambar 2D, blit piksel ARGB, kontrol jendela. |
| `bz.audio.{tone, set_volume, write_stream, queued_ms, play_pcm, format}` | Pemutaran audio lewat mixer kernel (`AUDIO_*`). |
| `bz.syscall(nr, a0, a1, a2)` + `bz.nr.*` | Akses langsung ke seluruh syscall [ABI v1](abi.id.md). |

Seluruh panggilan `bz` berjalan melalui `bz.Sys` (`shareable extern service` di
atas `userland/posix/src/bz_bridge.c` dalam `libbz.a`) tanpa memerlukan
`std.Unsafe` di kode aplikasi.

## Uji otomatis di QEMU

`userland/blood` dikompilasi ke `kernel/target/blood/elf/<arch>/BLOOD.ELF` oleh
`scripts/build-blood-tests.sh` (atau `scripts/build-blood-tests.ps1`), disematkan
ke `/disk` oleh `bzimage`, dan dijalankan otomatis saat boot uji pada x86-64
serta ARM64:

```sh
scripts/build-blood-tests.sh        # membangun BLOOD.ELF untuk x86_64 dan aarch64
```

Pengujian mencakup I/O konsol, memori zero-RC (`str`/`Vec`/`Map`/`Box`/`Bytes`/JSON),
jam & timer, `PoolTasks` multithread + futex (`Atomic`/`Mutex`/`Channel`), berkas
POSIX di `/ram` dan `/disk`, `std.sys.Poll` (`epoll` + `eventfd` `Waker`), serta
SDK native `bz`, dengan penanda `MILESTONE: BLOOD OK`.

## Batasan

- **Arsitektur:** Blood v0.0.24 mendukung `x86_64` dan `aarch64` (serta `wasm32`),
  belum mendukung `riscv64`. Paket `.bzpkg` memuat `@x86_64/` dan `@aarch64/`.
- **Cross-compile dari PC:** compiler `blood` berjalan di PC host (belum
  self-hosted di dalam Buitenzorg OS).
- **Tanpa `fork`/`exec`/`wait`:** `std.sys.Process` tidak tersedia di
  `userland/posix`; gunakan `bz.syscall(bz.nr.PROC_SPAWN, ...)` untuk menjalankan
  proses anak.
- **`pkg/ui` bawaan Blood:** bergantung pada backend host (Cocoa/Wayland/Win32);
  gunakan `bz.Window` untuk aplikasi desktop Buitenzorg OS.
- **Status pra-alfa:** Blood masih pra-1.0; `scripts/fetch-blood.*` memin v0.0.24.

Lihat juga [program POSIX](posix.id.md), [program Rust](rust.id.md), [program Zig](zig.md), dan [program C](c-programs.id.md).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
