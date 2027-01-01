# Program Blood untuk Buitenzorg OS

Tiga aplikasi di repositori ini berasal dari proyek yang ditulis dalam bahasa [Blood](https://github.com/anomalyco/blood): [Fcb](../../Internet/Fcb), [Ocb](../../Developer/Ocb), dan [Napkin Canvas](../../Graphics/NapkinCanvas). Kode upstream tidak disalin ke sini. Tiap aplikasi hanya menyimpan perbedaannya:

| Berkas | Isi |
|---|---|
| `port/port.json` | repositori dan commit upstream, versi Blood, titik masuk, nama ELF, sumber C, berkas lisensi |
| `port/*.patch` | perubahan pada sumber upstream |
| `port/overlay/` | berkas tambahan, disalin di atas sumber upstream |

## Membangun

Perlu: Python 3.11+, Git, serta Zig dan pustaka C Buitenzorg (`scripts/fetch-doom.sh` lalu `scripts/prepare-posix.sh` di repositori OS). Kompiler Blood diunduh sendiri dan diperiksa SHA-256-nya.

```sh
python src/Common/blood-port/build.py src/Internet/Fcb            # sumber -> IR LLVM -> ELF statis
python src/Common/blood-port/build.py src/Internet/Fcb --check    # hanya memeriksa tipe
python src/Common/blood-port/pack.py  src/Internet/Fcb            # -> packages/Internet/Fcb/fcb.bzpkg
```

Blood belum 1.0: tiap rilis punya bahasa sendiri, jadi tiap aplikasi memakai versi kompilernya sendiri. Blood menghasilkan IR LLVM untuk `x86_64-unknown-linux-musl`; clang dari Zig mengompilasinya dan menautkannya dengan `libbz.a`, pustaka C musl di atas panggilan sistem Buitenzorg. Lihat [`docs/blood.md`](../../../../Buitenzorg/docs/blood.md) dan [`docs/posix.md`](../../../../Buitenzorg/docs/posix.md) di repositori OS.

`lang.c` mengisi `LANG` dengan bahasa desktop sebelum program dimulai.
