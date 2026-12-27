# Laporan Pengujian & Verifikasi — IngatKartu (`v1.0.0`)

**IngatKartu** dilengkapi rangkaian pengujian otomatis terintegrasi (**20 cek `--selftest`**) yang memverifikasi mesin *Spaced Repetition* SM-2, seluruh 4 dek bawaan (80 kartu), manajemen kartu kustom, persistensi berkas `INGAT.DB`, ekspor CSV, peralihan bahasa **ID ↔ EN**, serta rendering antarmuka tema Gelap & Terang lengkap dengan grafik heatmap & donat `System.Drawing` (`RustBCL Skia`).

---

## Cara Menjalankan Pengujian

### 1. Pada PC Pengembangan (.NET 10)
```powershell
dotnet build src/Education/IngatKartu/IngatKartu.csproj -c Release
dotnet run --project src/Education/IngatKartu/IngatKartu.csproj -- --selftest
```

### 2. Langsung di Emulator Buitenzorg OS (QEMU x86-64 · RustCLR JIT)
```sh
bz repo http://10.0.2.2:8096
bz update
bz install ingatkartu
run ingatkartu --selftest
```

---

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install ingatkartu
[deploy] exec: run ingatkartu --selftest
[clr] RustCLR managed runtime: IngatKartu loaded (990 types, 5109 methods, 4005 native bindings)
IngatKartu: 20 checks, 0 failed
MILESTONE: INGATKARTU OK
[clr] IngatKartu exited with 0: 153770 IL instructions, 54352 calls, 22289 managed allocations,
      0 collections (0 objects freed), peak 3129 KiB live;
      Rust heap 37200 KiB in use of 40 MiB opened; 2959 ms; JIT: 6224 calls ran compiled
[app] process 1001 exited with code 0x0
```

---

## Cakupan 20 Cek Self-Test

| Kategori | Cakupan Pengujian | Hasil |
|---|---|:-:|
| **Dek Bawaan** | 4 dek kurasi memuat total tepat 80 kartu (Inggris 22, Jepang 20, Ilmu Komputer & Buitenzorg OS 20, Sains 18) | ✅ |
| **Algoritma SM-2** | Penilaian *Again (1)* mereset repetisi ke `0` & menurunkan Ease Factor (`≥ 1.3`); penilaian *Good (3)* berturut-turut menghasilkan jadwal interval `1h → 6h → round(6 × EF)`; *Easy (4)* meningkatkan EF & interval bonus | ✅ |
| **Mode Ketik (*Type Quiz*)** | Pencocokan toleran huruf besar/kecil, tanda baca, serta pemisah alternatif (`/`) | ✅ |
| **CRUD & Persistensi** | Tambah kartu kustom, simpan ke `INGAT.DB`, muat ulang dari disk, dan pastikan kartu & progres tetap utuh | ✅ |
| **Ekspor CSV** | Ekspor dek ke berkas `.CSV` dengan format UTF-8 valid dan seluruh kartu terbaca | ✅ |
| **Analitik & Streak** | Penghitungan statistik retensi, breakdown penguasaan (*Baru / Belajar / Muda / Matang*), dan aktivitas heatmap 10 minggu | ✅ |
| **Dwibahasa ID ↔ EN** | Peralihan langsung antara Bahasa Indonesia dan English memperbarui seluruh label UI & judul dek bawaan | ✅ |
| **Rendering UI & Tema** | Render headless keempat tab (`Dek Kartu`, `Belajar` tertutup & terbuka, `Kelola`, `Statistik` + Heatmap & Donut Skia) pada tema **Gelap** & **Terang** dengan `LastFrameOps > 25` | ✅ |

---

## Verifikasi Paket `.bzpkg` & Tangkapan Layar QEMU

| Artefak | Detail Verifikasi |
|---|---|
| **Installer** | `packages/Education/IngatKartu/ingatkartu.bzpkg` (`179.641` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `e1f236d50be45ed0842fa1e08c60d3154cc1fe16f44d9c3f98b5933bed0ac57e` |
| **Screenshot 1** | `docs/screenshot/01-decks-dark.png` (1280×720, `avg_luma=46.5`, lolos QA visual) |
| **Screenshot 2** | `docs/screenshot/02-study-revealed-dark.png` (1280×720, `avg_luma=42.1`, lolos QA visual) |
| **Screenshot 3** | `docs/screenshot/03-stats-heatmap-en.png` (1280×720, `avg_luma=42.0`, lolos QA visual) |
| **Screenshot 4** | `docs/screenshot/04-decks-light.png` (1280×720, `avg_luma=157.4`, lolos QA visual) |
