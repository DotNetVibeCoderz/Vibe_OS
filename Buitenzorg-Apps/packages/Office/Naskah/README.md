# Paket Installer — Naskah (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`naskah.bzpkg`](naskah.bzpkg) (`141.067` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `da4e3ee61378b85c2c585a1a5fd4658c016826ce4a5da6a3ffa410ba6d2511f0` |
| **App ID** | `org.buitenzorg.naskah` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **19/19 checks lulus** (`MILESTONE: NASKAH OK`) |
| **Kode Sumber & Docs** | [`src/Office/Naskah/README.md`](../../../src/Office/Naskah/README.md) |

---

## Cara Pemasangan di Buitenzorg OS

```sh
# Melalui bz repo (HTTP lokal / QEMU):
bz repo http://10.0.2.2:8098
bz update
bz install naskah
run naskah

# Atau langsung dari disk/USB:
bz install /disk/NASKAH.BZP
run naskah
```
