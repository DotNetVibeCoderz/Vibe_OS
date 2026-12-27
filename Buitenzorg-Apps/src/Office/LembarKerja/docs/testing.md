# Laporan Pengujian & Verifikasi — LembarKerja (`v1.0.0`)

**LembarKerja** dilengkapi rangkaian pengujian otomatis terintegrasi (**30 cek `--selftest`**) yang memvalidasi mesin formula *recursive-descent*, pengurutan kolom & *Undo*, persistensi `.BZS` & `.CSV`, peralihan bahasa **ID ↔ EN**, serta rendering antarmuka tema Gelap & Terang lengkap dengan 3 jenis grafik `System.Drawing` (`RustBCL Skia`).

---

## Cara Menjalankan Pengujian

### 1. Pada PC Pengembangan (.NET 10)
```powershell
dotnet build src/Office/LembarKerja/LembarKerja.csproj -c Release
dotnet run --project src/Office/LembarKerja/LembarKerja.csproj -- --selftest
```

### 2. Langsung di Emulator Buitenzorg OS (QEMU x86-64 · RustCLR JIT)
```sh
bz repo http://10.0.2.2:8097
bz update
bz install lembarkerja
run lembarkerja --selftest
```

---

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install lembarkerja
[deploy] exec: run lembarkerja --selftest
[clr] RustCLR managed runtime: LembarKerja loaded (999 types, 5213 methods, 4005 native bindings)
LembarKerja: 30 checks, 0 failed
MILESTONE: LEMBARKERJA OK
[clr] LembarKerja exited with 0: 3353996 IL instructions, 2259244 calls, 314845 managed allocations,
      5 collections (276326 objects freed), peak 4691 KiB live;
      Rust heap 43556 KiB in use of 48 MiB opened; 29304 ms; JIT: 246534 calls ran compiled
[app] process 1000 exited with code 0x0
```

---

## Cakupan 30 Cek Self-Test

| Kategori | Cakupan Pengujian | Hasil |
|---|---|:-:|
| **Templat Anggaran Bulanan** | `=SUM(B2:B8)` (`11.400.000`), `=SUM(C2:C8)` (`11.450.000`), selisih (`-50.000`), `=IF(...)` (`Defisit`), serta total porsi (`100.0%`) | ✅ |
| **Mesin Formula Lanjutan** | `=SUM(B1:B3)+SQRT(16)*POW(2,3)` (`107`), `AVERAGE` (`25`), `MEDIAN` (`25`), `VLOOKUP("Beta",A1:B3,2)` (`25`), `IF` + `UPPER` (`OK`), proteksi `#DIV/0!`, dan deteksi referensi melingkar `#CIRC!` | ✅ |
| **Edit, Undo & Sortir** | Sunting sel + `Undo()` mengembalikan nilai semula; `SortRows(col, ascending)` mengurutkan baris data tanpa merusak baris `Total` | ✅ |
| **Persistensi `.BZS` & `.CSV`** | Simpan & muat ulang buku kerja multi-lembar `.BZS` (mempertahankan formula & nilai); ekspor & impor `.CSV` (`>20` sel) | ✅ |
| **Dwibahasa ID ↔ EN** | Peralihan langsung antara Bahasa Indonesia (`Simpan`, `Kategori`) dan English (`Save`, `Category`) | ✅ |
| **Rendering 3 Templat × 3 Grafik + Tema** | Render headless seluruh kombinasi `budget`/`sales`/`grades` × grafik `Bar`/`Line`/`Donut` + **Tema Terang** dengan `LastFrameOps > 25` | ✅ |

---

## Verifikasi Paket `.bzpkg` & Tangkapan Layar QEMU

| Artefak | Detail Verifikasi |
|---|---|
| **Installer** | `packages/Office/LembarKerja/lembarkerja.bzpkg` (`166.020` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `f144d9c364d7f1baa0d15bf9eb4084eadfe494fc016a53703fa51774bcfd28a3` |
| **Screenshot 1** | `docs/screenshot/01-budget-bar-dark.png` (1280×720, `avg_luma=42.8`, bilah formula `=SUM(C2:C8)` & grafik batang 7 kategori rapi) |
| **Screenshot 2** | `docs/screenshot/02-sales-donut-dark.png` (1280×720, `avg_luma=42.7`, bilah formula `=B2*C2` & grafik donat Omzet `53.1M` 6 produk) |
| **Screenshot 3** | `docs/screenshot/03-grades-line-en.png` (1280×720, `avg_luma=41.9`, bilah formula `=ROUND(...)`, antarmuka English & grafik garis) |
| **Screenshot 4** | `docs/screenshot/04-budget-light.png` (1280×720, `avg_luma=183.0`, tema terang *Paper Ivory*) |
