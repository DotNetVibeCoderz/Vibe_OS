# Paket Installer — LembarKerja (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`lembarkerja.bzpkg`](lembarkerja.bzpkg) (`166.020` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `f144d9c364d7f1baa0d15bf9eb4084eadfe494fc016a53703fa51774bcfd28a3` |
| **App ID** | `org.buitenzorg.lembarkerja` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **30/30 checks lulus** (`MILESTONE: LEMBARKERJA OK`) |
| **Kode Sumber & Docs** | [`src/Office/LembarKerja/README.md`](../../../src/Office/LembarKerja/README.md) |

---

## Cara Pemasangan di Buitenzorg OS

### 1. Melalui `bz repo` (Jaringan / QEMU)
```powershell
# Jalankan di PC host:
bz repo serve packages/Office/LembarKerja --port 8096
```
```sh
# Jalankan di terminal Buitenzorg OS:
bz repo http://10.0.2.2:8096
bz update
bz install lembarkerja
run lembarkerja
```

### 2. Pemasangan Langsung dari Disk / USB
Salin `lembarkerja.bzpkg` ke `/disk` atau USB, klik ganda di **Berkas**, atau jalankan:
```sh
bz install /disk/LEMBAR.BZP
run lembarkerja
```
