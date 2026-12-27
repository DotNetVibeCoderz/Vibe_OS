# Paket Installer — KunciBrankas (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`kuncibrankas.bzpkg`](kuncibrankas.bzpkg) (`155.071` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `e0bc7b46ac991a55bfb4951a7792c43c202cdd72a10be4c54ae23d0453bad11c` |
| **App ID** | `org.buitenzorg.kuncibrankas` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **21/21 checks lulus** (`MILESTONE: KUNCIBRANKAS OK`) |
| **Kode Sumber & Docs** | [`src/Security/KunciBrankas/README.md`](../../../src/Security/KunciBrankas/README.md) |

## Cara Pemasangan di Buitenzorg OS
```sh
bz repo http://10.0.2.2:8099
bz update
bz install kuncibrankas
run kuncibrankas
```
