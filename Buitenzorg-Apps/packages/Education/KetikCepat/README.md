# Paket Installer — KetikCepat (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`ketikcepat.bzpkg`](ketikcepat.bzpkg) (`124.996` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `8936ff1ee29b9e6c7b096be646e85be102b2ea8826a07a54d80e1a17243d5612` |
| **App ID** | `org.buitenzorg.ketikcepat` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **13/13 checks lulus** (`MILESTONE: KETIKCEPAT OK`) |
| **Kode Sumber & Docs** | [`src/Education/KetikCepat/README.md`](../../../src/Education/KetikCepat/README.md) |

## Cara Pemasangan di Buitenzorg OS
```sh
bz repo http://10.0.2.2:8099
bz update
bz install ketikcepat
run ketikcepat
```
