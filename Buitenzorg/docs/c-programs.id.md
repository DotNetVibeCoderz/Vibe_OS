# Program C, SDL2 dan DOOM

Buitenzorg menjalankan program C sebagai proses ring-3 biasa, di ketiga
arsitektur (x86-64, ARM64, RISC-V). `userland/c` adalah runtime C kecil untuk
mem-port kode yang sudah ada:

| Bagian | Isinya |
|---|---|
| `include/` | header libc yang dipakai program port (`stdio.h`, `stdlib.h`, `string.h`, `ctype.h`, `math.h`, `unistd.h`, `sys/stat.h`, `time.h`, ...) dan `SDL.h` |
| `include/bz_aio.h` | I/O asinkron: antrekan panggilan berkas, jaringan, dan menunggu di sebuah ring, lalu ambil hasilnya nanti ([async-io.id.md](async-io.id.md)) |
| `src/crt0.c` | `_start`: stack 1 MiB, `argv` dari string argumen program (`PROC_ARGS`; tanda kutip ganda mengelompokkan kata), `main`, `exit` |
| `src/libc.c` | string, ctype, `malloc` (potongan 4 MiB dari `MMAP`, daftar bebas per kelas ukuran), berkas (`fopen` membaca berkas ke memori -- berkas besar per 1 MiB lewat `FS_READ_AT`; berkas yang ditulis disimpan dengan `FS_WRITE` saat `fflush` / `fclose`; path relatif ada di `/disk`), keluarga `printf` / `scanf`, `strto*`, `qsort`, waktu (`CLOCK_NANOS`, `CLOCK_RTC`), `math.h` dasar |
| `src/sdl.c` | subset SDL2: satu jendela, tekstur streaming yang ditampilkan dengan satu draw op `BLIT`, event keyboard (dan tombol gamepad USB, dipetakan ke tombol), `SDL_GetTicks`, `SDL_Delay` |
| `user.ld` | tata letak program (image di 0x400000) yang diharapkan loader ELF kernel |

**Bertanya di terminal:** `scanf`, `fgets(.., stdin)`, `getchar`, dan `read(0, ..)`
menunggu satu baris; `termios.h` (`tcgetattr` / `tcsetattr`, tanpa `ICANON` dan
`ECHO`) memberi tombol satu per satu, `ioctl(TIOCGWINSZ)` ukurannya. Pipa dan `<`
juga masuk ke `stdin`; `isatty(0)` memberi tahu ([terminal](terminal.id.md#program)).

**Proyek sendiri:** `bz new desktop-c my-app` (berjendela, `bz_window.h`) atau
`console-c` (program terminal), lalu `bz pack my-app`: semua `.c` di proyek
dikompilasi untuk ketiga prosesor dan menjadi [satu pemasang](packages.id.md).

Program dikompilasi dengan **zig 0.13** (`zig cc`, target freestanding per
arsitektur). Hanya C standar yang diasumsikan; belum ada `fork`, signal,
socket atau thread POSIX di runtime ini.

## DOOM

Engine id Software (lewat [doomgeneric](https://github.com/ozkl/doomgeneric),
GPL-2.0) berjalan tanpa diubah -- backend SDL2-nya sendiri dikompilasi terhadap
subset di atas -- dengan IWAD [Freedoom](https://freedoom.github.io) (lisensi
BSD). Keduanya tidak ada di repositori ini: sebuah skrip mengunduhnya, tiap
unduhan dicek terhadap SHA-256 yang dipatok.

```
scripts/fetch-doom.sh        # zig, doomgeneric pada commit tetap, Freedoom 0.13.0 (Windows: .\scripts\fetch-doom.ps1)
scripts/build-doom.sh        # kernel/target/doom/<arch>/DOOM.ELF untuk x86_64, aarch64, riscv64
cd kernel && cargo run --release -p bzimage -- --out ../dist   # DOOM.ELF + DOOM.WAD di /disk
```

Buka dari **Start > Permainan > DOOM**, atau ketik `doom` (atau `run doom`) di
Terminal. Pada image yang dibangun tanpa DOOM, pintasannya menjawab dengan
notifikasi bahwa DOOM tidak ada di `/disk`. Tombol: panah untuk
bergerak, Ctrl menembak, Spasi membuka pintu, Shift berlari, Esc menu, 1-7
senjata. Gamepad USB juga bisa: d-pad bergerak, A menembak, B membuka pintu,
X / Y bergeser ke samping, Start = Enter, Select = Esc.

**Suara** (sejak 24-11-2026): modul SDL_mixer DOOM diganti
`userland/c/doom/bzsound.c` (kode kita; dibangun dengan `FEATURE_SOUND`). Ia
mencampur efek suara dari WAD (16 kanal, volume dan pemisahan stereo ala DOOM)
dan memainkan musik -- lump MUS, atau lagu MIDI yang dibawa Freedoom -- dengan
synthesizer kecil (satu timbre per keluarga General MIDI, envelope, drum dari
noise; bukan emulasi OPL, jadi lagunya terdengar seperti instrumen lain).
Keduanya dikirim sebagai satu stream stereo 22050 Hz ke mixer kernel lewat
`AUDIO_WRITE`, dijaga ~120 ms di depan tiap frame. Bila AUDIO_WRITE tidak punya
perangkat, DOOM tetap senyap dan mencatat `bzsound: no sound device`. Di
Raspberry Pi 4 stream itu sampai ke jack headphone dan HDMI lewat mesin DMA
SoC (`pi_stream.rs`; log boot menulis `[pi-audio] ... DMA stream ok` per
keluaran).

Image kartu Raspberry Pi 4 juga membawa DOOM (sejak 24-11-2026; dari partisi
127 MiB masih tersisa ~58 MiB). Untuk menambahkannya ke kartu lama tanpa
flash ulang, salin `kernel/target/doom/aarch64/DOOM.ELF` sebagai `DOOM.ELF`
dan `kernel/target/doom/FREEDOOM.WAD` sebagai `DOOM.WAD` ke partisi FAT kartu
(di samping `kernel8.img`).

Boot self-test memainkan demo pertama IWAD selama 40 frame dan memeriksa
gambarnya (`MILESTONE: DOOM OK`, diwajibkan smoke test bila DOOM di-build).

![DOOM di Buitenzorg](img/doom-freedoom.png)

Lisensi: DOOM.ELF berlisensi GPL-2.0 (source doomgeneric pada commit yang
dipatok adalah source-nya); runtime C dan subset SDL adalah bagian Buitenzorg
(MIT); Freedoom berlisensi BSD (`kernel/target/doom/FREEDOOM-COPYING.txt`).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*
