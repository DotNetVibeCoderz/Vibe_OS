# Paket Installer — Catur Nusantara (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | `catur.bzpkg` (`195.563` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `14262427d5a7010abf351d51b0bf12e72ac37b6ef3301ed50f2d79ffd6996fb2` |
| **App ID** | `org.buitenzorg.catur` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **20/20 checks lulus** (`MILESTONE: CATUR OK`) |
| **Kode Sumber & Docs** | [`src/Games/Catur/README.md`](../../../src/Games/Catur/README.md) |

---

## Cara Pemasangan di Buitenzorg OS

### 1. Melalui `bz repo` (Jaringan / QEMU)
```powershell
# Jalankan di PC host:
bz repo serve packages/Games/Catur --port 8096
```
```sh
# Jalankan di terminal Buitenzorg OS:
bz repo http://10.0.2.2:8096
bz update
bz install catur
run catur
```

### 2. Pemasangan Langsung dari Disk / USB
Salin `catur.bzpkg` ke `/disk` atau USB, klik ganda di **Berkas**, atau jalankan:
```sh
bz install /disk/CATUR.BZP
run catur
```
