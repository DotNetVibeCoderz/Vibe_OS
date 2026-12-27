# Paket Installer — Sudoku (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`sudoku.bzpkg`](sudoku.bzpkg) (`143.286` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `2f4401d12104fd2ae862f8c2cebda0fa254b4fb974f132e0f575f83e291b8dc7` |
| **App ID** | `org.buitenzorg.sudoku` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **19/19 checks lulus** (`MILESTONE: SUDOKU OK`) |
| **Kode Sumber & Docs** | [`src/Games/Sudoku/README.md`](../../../src/Games/Sudoku/README.md) |

---

## Cara Pemasangan di Buitenzorg OS

```sh
# Melalui bz repo (HTTP lokal / QEMU):
bz repo http://10.0.2.2:8098
bz update
bz install sudoku
run sudoku

# Atau langsung dari disk/USB:
bz install /disk/SUDOKU.BZP
run sudoku
```
