# Paket Installer — Kalender (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`kalender.bzpkg`](kalender.bzpkg) (`129.496` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `acfe9a5bb3726a2d08a94dd63769265a5039043d4f607e992a55514e154f7987` |
| **App ID** | `org.buitenzorg.kalender` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **20/20 checks lulus** (`MILESTONE: KALENDER OK`) |
| **Kode Sumber & Docs** | [`src/Productivity/Kalender/README.md`](../../../src/Productivity/Kalender/README.md) |

---

## Cara Pemasangan di Buitenzorg OS

```sh
# Melalui bz repo (HTTP lokal / QEMU):
bz repo http://10.0.2.2:8098
bz update
bz install kalender
run kalender

# Atau langsung dari disk/USB:
bz install /disk/KALEND.BZP
run kalender
```
