# Program Blood di Buitenzorg

Program **Blood** untuk Buitenzorg adalah proyek workspace Blood biasa
(`package.blood` + `workspace.blood`) dengan pustaka standar `std` lengkap (di
atas lapisan [POSIX / musl](posix.id.md) milik Buitenzorg) serta paket SDK
native **`bz`** untuk jendela desktop, gambar 2D, audio, berkas, dan syscall
ABI v1. `bz pack` mengompilasi silang menjadi ELF statis non-PIE untuk
**x86-64** dan **ARM64**, lalu mengemasnya menjadi [satu pemasang](packages.id.md).

```sh
bz new hero-blood my-app        # aplikasi BloodHeroUI (74 kontrol + 245 ikon Lucide)
bz new desktop-blood my-app     # jendela bz.Window langsung; console-blood = terminal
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

## BloodHeroUI (`sdk/native/blood/hero`)

Buitenzorg OS menyertakan port native
[BloodHeroUI](https://github.com/Porabuild/BloodHeroUI) (v0.1.4, Apache-2.0)
yang telah dimigrasi ke Blood v0.0.24, berjalan di atas implementasi `blood_ui_*`
`WindowHost` dan software renderer bawaan di `libbz.a`
(`userland/posix/src/bz_blood_ui.c`).

Fitur yang berjalan langsung di **x86-64** dan **ARM64** tanpa driver GPU khusus:

- **74 kontrol UI bertipe kuat** (`hero.button`, `hero.card`, `hero.tabs`,
  `hero.input`, `hero.switch`, `hero.checkbox`, `hero.radio_group`,
  `hero.slider`, `hero.progress_bar`, `hero.progress_circle`, `hero.alert`,
  `hero.modal`, `hero.drawer`, `hero.table`, `hero.select`, `hero.calendar`,
  `hero.color_picker`, `hero.toast_region`, …).
- **245 ikon vektor Lucide** (`hero.hero_icon`) yang dirender langsung sebagai
  stroke Bézier kuadratik & busur SDF anti-aliased (`StrokeInst`).
- **7 preset tema OKLCH** (mode Terang & Gelap: `BloodRed`, `Default`, `Emerald`,
  `Rose`, `Amber`, `Violet`, `Cyan`) lengkap dengan radius sudut & palet vibrant
  yang berubah seketika.
- **Tipografi TrueType** melalui syscall `FONT_OP` kernel Buitenzorg (Plus
  Jakarta Sans & JetBrains Mono) lengkap dengan kerning, perataan optik
  cap-height, serta pembungkusan baris otomatis.
- **Integrasi desktop penuh:** hover/klik/klik-kanan/roda mouse, navigasi &
  pengetikan papan ketik, clipboard sistem (`CLIPBOARD`), ubah ukuran jendela,
  bentuk kursor, serta tangkapan layar PNG (`Window.screenshot`).

![Showcase BloodHeroUI berjalan native di Buitenzorg OS](img/blood-heroui.png)

Coba aplikasi showcase bawaan di Buitenzorg OS lewat Start → *Multimedia* →
**BloodHeroUI** atau dari terminal:

```sh
run heroui              # jendela showcase interaktif
run heroui --selftest   # uji otomatis harness + render piksel native
```

Buat proyek BloodHeroUI baru dengan:

```sh
bz new hero-blood app-saya
cd app-saya
bz pack .
```

## Uji otomatis di QEMU

`userland/blood` dan `userland/blood-heroui` dikompilasi ke
`kernel/target/blood/elf/<arch>/{BLOOD,LBBLOOD,HEROUI}.ELF` oleh
`scripts/build-blood-tests.sh` (atau `scripts/build-blood-tests.ps1`), disematkan
ke `/disk` oleh `bzimage`, dan dijalankan otomatis saat boot uji pada x86-64
serta ARM64:

```sh
scripts/build-blood-tests.sh        # membangun BLOOD.ELF, LBBLOOD.ELF, HEROUI.ELF
```

`BLOOD.ELF` menguji I/O konsol, memori zero-RC (`str`/`Vec`/`Map`/`Box`/`Bytes`/JSON),
jam & timer, `PoolTasks` multithread + futex (`Atomic`/`Mutex`/`Channel`), berkas
POSIX di `/ram` dan `/disk`, `std.sys.Poll` (`epoll` + `eventfd` `Waker`), serta
SDK native `bz` (`MILESTONE: BLOOD OK`). `HEROUI.ELF` menjalankan uji interaksi
`hero.scene.Harness` dan render frame native `blood_ui_*` + verifikasi piksel
(`MILESTONE: BLOODHEROUI OK`).

## Batasan

- **Arsitektur:** Blood v0.0.24 mendukung `x86_64` dan `aarch64` (serta `wasm32`),
  belum mendukung `riscv64`. Paket `.bzpkg` memuat `@x86_64/` dan `@aarch64/`.
- **Cross-compile dari PC:** compiler `blood` berjalan di PC host (belum
  self-hosted di dalam Buitenzorg OS).
- **Program lain:** `std.sys.command`, `run`, dan `spawn_io` berjalan lewat
  `posix_spawn` ([program POSIX](posix.id.md)) untuk paket dengan izin `system`:
  standard error datang bersama standard output, dan variabel hanya sampai ke
  shell. `std.sys.signals` juga berjalan.
- **Backend `pkg/ui` Blood:** Buitenzorg mengimplementasikan `ui.WindowHost`
  (`blood_ui_*`) dengan software SDF + TrueType kernel di `libbz.a`; ekstensi
  khusus macOS (vibrancy glass, SF Symbols `IconRun`, VoiceOver a11y, haptics)
  dinonaktifkan secara bersih lewat flag kapabilitas.
- **Status pra-alfa:** Blood masih pra-1.0; `scripts/fetch-blood.*` memin v0.0.24.

Lihat juga [program POSIX](posix.id.md), [program Rust](rust.id.md), [program Zig](zig.md), dan [program C](c-programs.id.md).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
