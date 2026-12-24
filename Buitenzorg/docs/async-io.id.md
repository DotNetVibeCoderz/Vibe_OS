# I/O asinkron

Program yang membaca berkas lewat syscall berhenti sampai datanya ada. Dengan
**`AIO_OP`** ia mengantrekan panggilan itu, tetap bekerja, dan mengambil
hasilnya nanti, seperti io_uring di Linux: permintaan dan hasil lewat dua ring
di memori program sendiri, dan satu syscall bisa memulai banyak permintaan.

## Cara kerjanya

1. Program menyiapkan memori untuk ring dan menyerahkannya (`SETUP`).
2. Program mengisi permintaan. Sebuah permintaan **adalah sebuah syscall**:
   nomornya, ketiga argumennya, dan angka milik program (`user_data`) yang
   kembali bersama hasilnya.
3. `ENTER` memulainya, dan menunggu hasil sebanyak yang diminta: tidak
   menunggu, beberapa, atau semua, dengan batas waktu bila perlu.
4. Hasil dibaca langsung dari memori, tanpa syscall.

Permintaan dijalankan task kernel di dalam ruang alamat program (`aio` di
`ps`). Permintaan melewati gerbang yang sama dengan panggilan langsung, jadi
izin, sandbox berkas dan pemeriksaan pointer tetap sama.

| Aturan | |
|---|---|
| **Yang bisa diantrekan** | tidak ada (`0`), `FS_LIST`, `FS_LIST_LONG`, `FS_READ`, `FS_READ_AT`, `FS_WRITE`, `FS_APPEND`, `FS_OP`, `SLEEP_UNTIL`, `PROC_WAIT`, `TCP_OP`, `DNS_RESOLVE`, `DNS_RESOLVE6`, `COMPUTE_OP`. Selain itu hasilnya `INVAL` |
| **Urutan** | permintaan berkas dalam satu ring dijalankan satu per satu sesuai urutan antre; yang lain berjalan di sampingnya, paling banyak empat sekaligus, dan bisa selesai dalam urutan apa pun |
| **`DRAIN`** | permintaan dengan tanda ini mulai setelah semua yang sebelumnya selesai, dan yang sesudahnya menunggunya |
| **Buffer** | path dan buffer tidak boleh berubah sampai hasilnya ada |
| **Penuh** | ring menampung permintaan sebanyak saat dibuat, dan hasil dua kali lipatnya; bila hasil tidak dibaca, permintaan berikutnya menunggu, tidak ada yang hilang |
| **Batas** | 8 ring per program, masing-masing 2 sampai 1024 permintaan (pangkat dua); satu ring dipakai satu thread pada satu waktu |

Saat program berakhir, ring-nya ikut hilang, apa pun yang masih berjalan.

## C

`#include <bz_aio.h>` (cukup header):

```c
struct bz_aio io;
bz_aio_open(&io, 64);

static char a[65536], b[65536];
bz_aio_add(&io, BZ_FS_READ_AT, (uint64_t)"/disk/DATA.BIN", (uint64_t)a, 0ull     << 24 | sizeof a, 1);
bz_aio_add(&io, BZ_FS_READ_AT, (uint64_t)"/disk/DATA.BIN", (uint64_t)b, 65536ull << 24 | sizeof b, 2);
bz_aio_submit(&io, 0, 0);                 /* mulai keduanya, jangan menunggu */

gambar_bingkai_berikutnya();

struct bz_aio_cqe r;
bz_aio_submit(&io, 2, 0);                 /* sekarang tunggu keduanya */
while (bz_aio_next(&io, &r))
    printf("permintaan %llu: %llu byte\n", r.user_data, r.result);
bz_aio_close(&io);
```

`userland/c/tests/aio.c` memakai semua bagiannya.

## C# (native)

Program yang dibangun dengan `bzasync.cs` memakai `await` untuk berkas; event
loop-nya tidur di kernel selama tidak ada pekerjaan lain:

```csharp
var simpan = BzFileAsync.Append(path, baris, panjang);
var muat = BzFileAsync.Read(path, buffer, 256);
await Task.WhenAll(simpan, muat, Task.Delay(20));
```

Program managed (RustCLR) memakai `File.ReadAllBytesAsync`,
`WriteAllTextAsync`, `ReadLinesAsync`, dan sejenisnya dari .NET, yang berjalan
di thread task pool, bukan lewat ring.

## Syscall-nya

`AIO_OP` bernomor 84; `a0 = op | ring << 8`.

| Op | Argumen | Hasil |
|---|---|---|
| `SETUP` 0 | `a1` = memori rata 64 byte, `a2` = jumlah permintaan | id ring |
| `ENTER` 1 | `a1` = jumlah hasil yang ditunggu, `a2` = paling lama sekian nanodetik (0 = tanpa batas) | jumlah hasil yang bisa dibaca. Juga kembali bila tidak ada permintaan tersisa |
| `CLOSE` 2 | | 0, setelah permintaan yang berjalan selesai; yang masih antre dibuang |

Isi memorinya, berurutan:

- **`AioRing`**, 64 byte: `u32` `sq_head`, `sq_tail`, `cq_head`, `cq_tail`,
  `entries`, lalu nol. Indeks hanya bertambah; slotnya `index & (ukuran - 1)`.
  Program menulis `sq_tail` (setelah mengisi permintaan) dan `cq_head` (setelah
  membaca hasil), kernel menulis dua lainnya.
- `entries` × **`AioSqe`**, 64 byte: `u32 op`, `u32 flags` (`DRAIN` = 1),
  `u64 user_data`, `a0`, `a1`, `a2`, lalu nol.
- 2 × `entries` × **`AioCqe`**, 16 byte: `u64 user_data`, `u64 result`.

`cq_tail` adalah kata futex: thread juga boleh tidur padanya dengan
`FUTEX_WAIT`.

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
