# Program .NET untuk Buitenzorg OS

Alat untuk membawa program .NET dari repositori lain, dipakai oleh [DotCode](../../Developer/DotCode) dan [Marbots](../../Productivity/Marbots). Kode upstream tidak disalin ke sini. Tiap aplikasi hanya menyimpan perbedaannya:

| Berkas | Isi |
|---|---|
| `port/port.json` | repositori, commit, folder dan proyeknya, nama paket, berkas lisensi, berkas tambahan (`assets`), dan versi ASP.NET Core (`aspnet`) |
| `port/*.patch` | perubahan pada sumber upstream |
| `port/overlay/` | berkas tambahan, disalin di atas sumber upstream |

## Membangun

Perlu: Python 3.11+, Git, .NET 10 SDK, dan `bz` dari repositori OS (`dotnet build sdk/bz -c Release` di folder `Buitenzorg`).

```sh
python src/Common/dotnet-port/build.py src/Developer/DotCode          # -> packages/Developer/DotCode/dotcode.bzpkg
python src/Common/dotnet-port/build.py src/Developer/DotCode --keep   # pakai sumber di target/upstream apa adanya
```

Program dijalankan RustCLR sebagai assembly .NET biasa, bukan Native AOT, jadi satu paket berlaku untuk x86-64, ARM64, dan RISC-V. Lihat [`docs/managed-apps.md`](../../../../Buitenzorg/docs/managed-apps.md) di repositori OS.

Situs ASP.NET Core membutuhkan `aspnet` di `port.json`, misalnya `"aspnet": "10.0.15"`. Alat ini mengunduh runtime itu dari NuGet, lalu hanya memasukkan assembly yang benar-benar dipakai program, dan membuang `.deps.json`-nya.

Lisensi program dan setiap paket NuGet yang ikut di dalamnya dikumpulkan ke `LICENSE.TXT` di dalam paket. Teks lisensi yang hanya disebut namanya oleh paket NuGet diambil dari `licences/`.

## Panduan untuk agen koding

[`src/Common/agent-guide/BUITENZORG.MD`](../agent-guide/BUITENZORG.MD) menjelaskan cara menulis program konsol, desktop, dan web di Buitenzorg OS. DotCode, [Ocb](../../Developer/Ocb), dan Marbots membawanya di dalam paket dan menyuruh model membacanya sebelum menulis program. Contoh di dalamnya dicoba di perangkat; ubah contohnya hanya bersama uji ulangnya.
