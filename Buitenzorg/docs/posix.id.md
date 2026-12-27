# Program POSIX: pustaka C musl

Program yang ditulis untuk Linux dan Unix lain mengharapkan pustaka C lengkap:
thread, soket, `poll`, `mmap`, karakter lebar, `strftime`. Buitenzorg punya dua
runtime C:

| | Untuk | Ukuran |
|---|---|---|
| [`userland/c`](c-programs.id.md) | program kecil dan game yang dibuat untuk sistem ini, dengan subset SDL2-nya | beberapa KB |
| **`userland/posix`** | program port yang mengharapkan Linux | mulai 60 KB |

`userland/posix` adalah **musl**, pustaka C milik Alpine Linux, diambil apa
adanya dari zig 0.13. musl berbicara ke kernel lewat system call Linux; lapisan
di sini menjawabnya dengan milik Buitenzorg. [Peramban](browser.id.md), curl,
Mbed TLS, FreeType, dan QuickJS berjalan di atasnya.

## Membangun program

```bash
scripts/fetch-doom.sh                 # membawa zig 0.13
scripts/prepare-posix.sh              # membuat pustaka dan kompilatornya
export BZ_ARCH=x86_64                 # atau aarch64, riscv64
kernel/target/posix/cc -O2 -o HALO.ELF halo.c
```

`cc` dan `c++` adalah kompilator biasa (`-c`, `-I`, `-l...`), jadi `Makefile`
atau `configure` bisa memakainya sebagai `CC` / `CXX`; `ar` dan `ranlib` ada di
sebelahnya. Hasilnya satu ELF statis: salin ke `/disk` (atau
`bz deploy HALO.ELF`) lalu `run halo`.

```c
#include <pthread.h>
#include <stdio.h>
#include <time.h>

static void *worker(void *name)
{
    printf("halo dari thread %s\n", (char *)name);
    return NULL;
}

int main(void)
{
    pthread_t t;
    char now[64];
    time_t at = time(NULL);
    pthread_create(&t, NULL, worker, "pertama");
    pthread_join(t, NULL);
    strftime(now, sizeof now, "%d/%m/%Y %H:%M", localtime(&at));
    printf("sekarang %s\n", now);
    return 0;
}
```

## Yang berjalan

- **Berkas:** `open`, `pread`, `lseek` melewati akhir berkas, `ftruncate`,
  `rename`, `mkdir`, `readdir`, `stat`, `mmap` berkas (salinan pribadi),
  `tmpfile`; folder kerja program (`chdir`). `/tmp` adalah `/ram`; ada
  `/dev/null`, `/dev/zero`, dan `/dev/urandom`.
- **Thread:** pthread dengan mutex, condition variable, key, dan
  penyimpanan per thread (syscall `THREAD_TLS`), sebanyak memori mengizinkan.
- **Jaringan:** soket TCP dan UDP, `connect` tanpa menunggu, `poll`, `select`,
  dan `epoll` (`epoll_create1`, `epoll_ctl`, `epoll_wait`, `epoll_pwait`,
  `epoll_pwait2` dengan `EPOLLET` dan `EPOLLONESHOT`); nama lewat resolver
  sistem. IPv4, dan IPv6 untuk TCP.
- **Memori:** `mmap`, `mprotect`, `malloc`; memori diberikan saat disentuh.
  Tumpukan 8 MiB tumbuh dengan cara yang sama.
- **Waktu:** jam, tidur, zona waktu pilihan di Pengaturan (`TZ`).
- **Lainnya:** pipe, `eventfd`, `setjmp`, angka acak, `raise` untuk program itu
  sendiri, argumen (`"dua kata"` tetap satu), dan environment.

Izin paket ([paket](packages.id.md)) dan wadah berlaku seperti pada program
lain: panggilan yang ditolak menghasilkan `EACCES`.

## Yang tidak

- **Tidak ada `fork`, `exec`, `wait`:** program dijalankan dengan `PROC_SPAWN`
  milik Buitenzorg (`bz_syscall` di `bzposix.h`).
- Sinyal hanya sampai ke program yang membangkitkannya; tidak ada timer yang
  menyela program.
- Tidak ada pustaka bersama (`dlopen`), `inotify`, soket Unix, kunci
  berkas antarprogram, pemilik dan mode berkas.
- Nama berkas mengikuti aturan sistem: nama berbentuk 8.3 kembali dengan huruf
  besar, pencarian tidak membedakan huruf besar dan kecil.

## Cara dibuat

- `musl/`: selusin berkas kecil di atas musl milik zig: cara memanggil system
  call (pemanggilan fungsi, bukan instruksi CPU), awal program, `clone`.
- `src/`: lapisannya sendiri: `files.c`, `net.c`, `sys.c`, `threads.c`,
  `start.c`, 2.000 baris C.
- `tests/musl.c` adalah `MUSL.ELF`, dibangun `scripts/build-posix-tests.sh`;
  boot uji menjalankannya di ketiga prosesor: `MILESTONE: MUSL OK (73 checks)`.

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
