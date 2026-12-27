# Paket Installer — Tuntas (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`tuntas.bzpkg`](tuntas.bzpkg) (`143.473` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `0cae53a9a5da2b13f6669f6bfad1fd0abae570691d7726905e2acbcc42775cb8` |
| **App ID** | `org.buitenzorg.tuntas` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **21/21 checks lulus** (`MILESTONE: TUNTAS OK`) |
| **Kode Sumber & Docs** | [`src/Productivity/Tuntas/README.md`](../../../src/Productivity/Tuntas/README.md) |

---

## Cara Pemasangan di Buitenzorg OS

```sh
# Melalui bz repo (HTTP lokal / QEMU):
bz repo http://10.0.2.2:8098
bz update
bz install tuntas
run tuntas

# Atau langsung dari disk/USB:
bz install /disk/TUNTAS.BZP
run tuntas
```
