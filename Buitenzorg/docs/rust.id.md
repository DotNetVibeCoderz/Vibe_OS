# Program Rust di Buitenzorg

Program Rust untuk Buitenzorg adalah proyek Cargo biasa: `no_std` dengan `alloc`,
ditambah crate **`bz`** untuk layanan sistemnya. `bz pack` membangunnya untuk
x86-64, ARM64, dan RISC-V, lalu menjadikan ketiganya [satu pemasang](packages.id.md).

```sh
bz new desktop-rust my-app      # berjendela; console-rust = program terminal
cd my-app
bz pack .                       # -> my-app.bzpkg, ketiga prosesor
bz deploy .                     # ... atau langsung ke perangkat (`deploy on` di sana)
```

Yang diperlukan di PC: Rust dari [rustup](https://rustup.rs). Berkas
`rust-toolchain.toml` di proyek menyebut toolchain dan ketiga targetnya
(`x86_64-unknown-none`, `aarch64-unknown-none-softfloat`,
`riscv64imac-unknown-none-elf`), jadi rustup mengunduhnya saat pertama membangun.

## Sebuah program

```rust
#![no_std]
#![no_main]
extern crate alloc;

use bz::println;

bz::main!(run);

fn run() -> i32 {
    println!("Halo dari Rust, {} argumen", bz::args().len());
    0
}
```

`bz::main!` membuat titik masuknya: membaca argumen, memanggil fungsinya, dan
mengakhiri program dengan hasilnya sebagai kode keluar. Panic mencetak pesannya
dan mengakhiri program dengan 101.

## Crate `bz`

`sdk/native/rust/bz` satu berkas tanpa ketergantungan:

| Nama | Gunanya |
|------|---------|
| `print!`, `println!` | Konsol (Terminal, Konsol, log). |
| `args()` | Argumen; `"kata berkutip"` tetap utuh. |
| `nanos()`, `sleep_ms(ms)` | Jam, dan jeda. |
| `exit(code)` | Mengakhiri program. |
| `fs::read(nama)`, `fs::write(nama, data)` | Berkas utuh, di `/disk`, `/ram`, `/usb0`, ... |
| `Window::open(judul, w, h)` | Jendela; `None` kalau tidak ada desktop. |
| `window.next()` | `Event` berikutnya: `Move`, `Leave`, `Down`, `Up`, `Wheel`, `Key`. |
| `clear`, `rect`, `line`, `ellipse`, `text`, `pixels`, `present` | Menggambar; `present` menampilkannya. |
| `syscall(nr, a0, a1, a2)` | Yang lain di [ABI](abi.id.md). |

Heap (`Vec`, `String`, `Box`, ...) langsung tersedia. Crate dari crates.io yang
jalan dengan `no_std` + `alloc` jalan juga di sini.

Contoh di `sdk/templates/desktop-rust` adalah jendela dengan tombol penghitung; ia
hanya menggambar kalau ada yang berubah, dan itu yang membuat desktop tetap lancar.

## Batasnya

- Tanpa `std`: tidak ada `std::fs`, `std::net`, `std::thread`. Berkas ada di
  `bz::fs`; sisanya lewat `syscall`.
- Satu thread.
- Programnya dibangun tanpa unit floating point, jadi `f64` lambat di ketiga
  prosesor.
- `lto = true` tidak bisa di RISC-V: `core` yang sudah jadi memakai code model lain,
  dan linker menolak mencampurnya.

Lihat juga [program C](c-programs.id.md) dan [program Zig](zig.md).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
