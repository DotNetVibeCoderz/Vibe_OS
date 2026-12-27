# Paket Installer — IngatKartu (`v1.0.0`)

Paket universal `.bzpkg` siap pasang untuk **Buitenzorg OS** (`x86_64`, `aarch64`, `riscv64` — dikompilasi JIT oleh `RustCLR`).

| Properti | Nilai |
|---|---|
| **Berkas Paket** | [`ingatkartu.bzpkg`](ingatkartu.bzpkg) (`179.641` byte · 4 berkas · format `BZPK v1`) |
| **Checksum SHA-256** | `e1f236d50be45ed0842fa1e08c60d3154cc1fe16f44d9c3f98b5933bed0ac57e` |
| **App ID** | `org.buitenzorg.ingatkartu` |
| **Asal (Origin)** | **Original** — Dibangun dari nol untuk Buitenzorg OS |
| **Bahasa Antarmuka** | Dwibahasa (**Bahasa Indonesia & English**) |
| **Status Uji QEMU** | ✅ **20/20 checks lulus** (`MILESTONE: INGATKARTU OK`) |
| **Kode Sumber & Docs** | [`src/Education/IngatKartu/README.md`](../../../src/Education/IngatKartu/README.md) |

---

## Cara Pemasangan di Buitenzorg OS

### 1. Melalui `bz repo` (Jaringan / QEMU)
```powershell
# Jalankan di PC host:
bz repo serve packages/Education/IngatKartu --port 8096
```
```sh
# Jalankan di terminal Buitenzorg OS:
bz repo http://10.0.2.2:8096
bz update
bz install ingatkartu
run ingatkartu
```

### 2. Pemasangan Langsung dari Disk / USB
Salin `ingatkartu.bzpkg` ke `/disk` atau USB, klik ganda di **Berkas**, atau jalankan:
```sh
bz install /disk/INGAT.BZP
run ingatkartu
```
