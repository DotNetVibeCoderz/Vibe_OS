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
  `tmpfile`; folder kerja program (`chdir`; mulai dari tempat ia dijalankan). `/tmp` adalah `/ram`; ada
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
- **Program lain:** `posix_spawn` (dengan file actions, folder lain, dan
  variabel), `popen`, `system`, `waitpid`, `waitid`, `kill`. Perintahnya
  berjalan di shell tersendiri (`TTY_OP` `COMMAND`, izin `system`): `sh -c`,
  perintah shell (`/usr/bin/sort` adalah `sort`), dan program. Masukan dan
  keluaran mengalir selama ia berjalan, dan menghentikannya juga menghentikan
  semua yang dijalankannya. `PATH` berisi `/bin:/disk`, dan `/bin/NAMA` ada untuk
  setiap perintah dan program itu, bagi yang mencarinya sebelum menjalankannya.
- **Sinyal:** `kill` dan `raise` untuk program itu sendiri, `sigprocmask`,
  `sigpending`, `sigtimedwait`, dan `signalfd`. `signalfd` untuk `SIGINT`,
  `SIGHUP`, atau `SIGWINCH` juga mengabarkan Ctrl+C, terminal yang ditutup, dan
  ukuran barunya; `SIGCHLD` datang saat program anak selesai.
- **Sertifikat:** `/etc/ssl/certs/ca-certificates.crt` dan `/etc/ssl/cert.pem`
  adalah sertifikat akar Mozilla yang dibawa Peramban.
- **Huruf:** `/usr/share/fonts` adalah `/disk/FONTS` dan
  `/usr/local/share/fonts` adalah folder Peramban, yang hurufnya selebar Arial
  dan Times.
- **Lainnya:** pipe, `eventfd`, `setjmp`, angka acak, argumen (`"dua kata"` tetap satu), dan environment.

Izin paket ([paket](packages.id.md)) dan wadah berlaku seperti pada program
lain: panggilan yang ditolak menghasilkan `EACCES`.

## Yang tidak

- **Tidak ada `fork` dan `exec`:** pakai `posix_spawn`. Sistem punya satu aliran
  untuk yang dicetak program, jadi standard error program anak datang bersama
  standard output-nya. Variabel sampai ke shell, bukan ke program yang
  dijalankannya, dan program anak tidak hidup lebih lama dari induknya.
- Sinyal tidak menyela program: penangannya berjalan saat program itu sendiri
  membangkitkan sinyal atau membukanya lagi (`sigprocmask`). Tidak ada timer yang
  menyela program.
- Tidak ada pustaka bersama (`dlopen`), `inotify`, soket Unix, kunci
  berkas antarprogram, pemilik dan mode berkas.
- Nama berkas mengikuti aturan sistem: nama berbentuk 8.3 kembali dengan huruf
  besar, pencarian tidak membedakan huruf besar dan kecil.

## Cara dibuat

- `musl/`: selusin berkas kecil di atas musl milik zig: cara memanggil system
  call (pemanggilan fungsi, bukan instruksi CPU), awal program, `clone`.
- `src/`: lapisannya sendiri: `files.c`, `net.c`, `sys.c`, `threads.c`,
  `spawn.c`, `start.c`.
- `tests/musl.c` adalah `MUSL.ELF`, dibangun `scripts/build-posix-tests.sh`;
  boot uji menjalankannya di ketiga prosesor: `MILESTONE: MUSL OK (104 checks)`.

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
