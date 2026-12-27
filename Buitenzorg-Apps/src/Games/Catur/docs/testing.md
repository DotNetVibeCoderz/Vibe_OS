# Laporan Pengujian & Verifikasi — Catur Nusantara (`v1.0.0`)

**Catur** dilengkapi rangkaian pengujian otomatis terintegrasi (**20 cek `--selftest`**) yang memvalidasi aturan FIDE lengkap, mesin AI Negamax Alpha-Beta, seluruh 12 teka-teki skakmat, ekspor PGN, dwibahasa **ID ↔ EN**, serta rendering papan dan bidak Staunton di **Buitenzorg OS QEMU**.

---

## Cara Menjalankan Pengujian

### 1. Pada PC Pengembangan (.NET 10)
```powershell
dotnet build src/Games/Catur/Catur.csproj -c Release
dotnet run --project src/Games/Catur/Catur.csproj -- --selftest
```

### 2. Langsung di Emulator Buitenzorg OS (QEMU x86-64 · RustCLR JIT)
```sh
bz repo http://10.0.2.2:8096
bz update
bz install catur
run catur --selftest
```

---

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install catur
[deploy] exec: run catur --selftest
[clr] RustCLR managed runtime: Catur loaded (992 types, 5114 methods, 4005 native bindings)
Catur: 20 checks, 0 failed
MILESTONE: CATUR OK
[clr] Catur exited with 0: 997226 IL instructions, 517129 calls, 101629 managed allocations,
      3 collections (98545 objects freed), peak 4999 KiB live;
      Rust heap 24726 KiB in use of 32 MiB opened; 6742 ms; JIT: 7006 calls ran compiled
[app] process 1002 exited with code 0x0
```

---

## Cakupan 20 Cek Self-Test

| Kategori | Cakupan Pengujian | Hasil |
|---|---|:-:|
| **Posisi Awal & FEN** | Posisi awal membangkitkan tepat `20` langkah legal & `ToFen()` cocok 100% dengan `StartFen` | ✅ |
| **Skakmat & SAN** | *Fool's Mate* (`f3 e5 g4 Qh4#`) terdeteksi `BlackWinsMate` dan notasi SAN diakhiri `#` | ✅ |
| **Undo Presisi** | `UndoMove()` keluar dari status skakmat dan mengembalikan papan secara identik | ✅ |
| **Aturan Khusus FIDE** | Rokade sisi raja (`O-O`) & menteri (`O-O-O`), tangkapan *en passant* (`e5d6`), deteksi pat (*stalemate*), dan promosi pion menghasilkan 4 pilihan bidak (`Q/R/B/N`) | ✅ |
| **Kecerdasan Buatan** | Mesin AI Alpha-Beta (kedalaman 3) menemukan langkah skakmat 1 langkah (`d1d8` / `Rd8#`) pada teka-teki #1 | ✅ |
| **12 Teka-Teki Kurasi** | Seluruh 12 posisi FEN teka-teki termuat bersih dan memiliki langkah legal valid | ✅ |
| **Pembukaan & Ekspor PGN** | Urutan *Italian Game* (15 ply hingga `8. O-O`) terekspor bersih ke `GAME.PGN` | ✅ |
| **Dwibahasa ID ↔ EN** | Peralihan `ID` ↔ `EN` memperbarui seluruh label UI tanpa restart | ✅ |
| **Rendering Papan & Tema** | Render headless papan **Jati (*Wood*)**, **Zamrud (*Emerald*)**, **Sabak (*Slate*)**, mode **Teka-Teki + Petunjuk**, dan **Tema Terang** dengan `LastFrameOps > 30` | ✅ |

---

## Verifikasi Paket `.bzpkg` & Tangkapan Layar QEMU

| Artefak | Detail Verifikasi |
|---|---|
| **Installer** | `packages/Games/Catur/catur.bzpkg` (`195.563` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `14262427d5a7010abf351d51b0bf12e72ac37b6ef3301ed50f2d79ffd6996fb2` |
| **Screenshot 1** | `docs/screenshot/01-opening-wood-dark.png` (1280×720, `avg_luma=80.7`, lolos QA visual) |
| **Screenshot 2** | `docs/screenshot/02-puzzle-emerald-dark.png` (1280×720, `avg_luma=78.9`, lolos QA visual) |
| **Screenshot 3** | `docs/screenshot/03-opening-slate-en.png` (1280×720, `avg_luma=79.1`, lolos QA visual) |
| **Screenshot 4** | `docs/screenshot/04-opening-light.png` (1280×720, `avg_luma=162.1`, lolos QA visual) |
