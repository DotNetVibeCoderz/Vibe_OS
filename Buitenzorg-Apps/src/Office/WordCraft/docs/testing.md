# Laporan Pengujian & Verifikasi — WordCraft v0.22.0 (Buitenzorg OS)

Laporan verifikasi end-to-end untuk **WordCraft for Buitenzorg OS** (`org.buitenzorg.wordcraft`, port flagship resmi dari [`storytold/wordcraft`](https://github.com/storytold/wordcraft) v0.22.0 berlisensi `Apache-2.0 OR MIT`) di Host PC Windows x86-64 dan live emulator **QEMU Buitenzorg OS v1.0 x86-64**.

---

## 1. Ringkasan Artefak Biner & Paket

| Artefak | Lokasi | Ukuran | Keterangan |
|---|---|---:|---|
| Static Native ELF | `src/Office/WordCraft/WORDCRAFT.ELF` *(built via `scripts/build-buitenzorg.py`)* | `15,532,432 B` (`14.81 MiB`) | `x86_64-unknown-linux-musl` static non-PIE `ET_EXEC` (`e_machine=62`), linked `libbz.a`, `PT_LOAD` page-aligned 4 KiB, tanpa `.eh_frame` |
| Installer `.bzpkg` | [`packages/Office/WordCraft/wordcraft.bzpkg`](../../../../packages/Office/WordCraft/wordcraft.bzpkg) | `15,619,067 B` (`14.90 MiB`) | Format `BZPK v1`, 2 berkas (`@x86_64/APPS/WORDCRAFT/WORDCRAFT.ELF`, `APPS/WORDCRAFT/ICON.PNG`), lolos batas aman heap kernel `16 MiB` saat `bz install` |
| SHA-256 Checksum | [`packages/Office/WordCraft/wordcraft.bzpkg.sha256`](../../../../packages/Office/WordCraft/wordcraft.bzpkg.sha256) | `80 B` | `32a3c891f208f951ca0f377647ce93340ff07d98f7ce5ca88f4fdfd56b2c750b` |

### Optimasi Ukuran ELF untuk Heap Kernel Buitenzorg OS (`72 MiB`)
- Build awal dengan `wordcraft-engine` + `craft-font-store` + `craft-image-codecs` (EXR/JP2/CMYK ICC) + 16 font OFL + `.eh_frame` berukuran `39.00 MiB` (`39.08 MiB` `.bzpkg`), memicu OOM saat `bz install` menggandakan buffer unduh HTTP ke `32.05 MiB`.
- Setelah linking langsung ke crate inti upstream (`wordcraft-doc`, `wordcraft-fonts` 6-face OFL, `wordcraft-layout`, `wordcraft-render` Vello CPU, `wordcraft-docx`, `wordcraft-pdf` Krilla, `wordcraft-formats`), patch ramping `craft-image-codecs` (PNG/JPEG/GIF/BMP/WebP via `image`), `opt-level = "z"`, `lto = "fat"`, `codegen-units = 1`, `-C force-unwind-tables=no`, `-Wl,--gc-sections`, serta skrip linker `bz_static_lean.ld` sejajar halaman 4 KiB tanpa `.eh_frame`, ukuran menyusut **62%** menjadi **`14.81 MiB` ELF / `14.90 MiB` `.bzpkg`**.

---

## 2. Hasil Verifikasi Live QEMU Buitenzorg OS x86-64

**Lingkungan Uji:** QEMU `qemu-system-x86_64` (`-smp 2 -m 1024M`), image Buitenzorg OS v1.0 (`FAT16 /disk`, `1280x720x32`), instalasi jaringan via `bz repo` -> `bz update` -> `bz install wordcraft`.

### 2.1. Instalasi Paket via `bz install`
```text
bz repo http://10.0.2.2:8156
bz update
bz install wordcraft
-> INSTALL: 0 terpasang: wordcraft v0.22.0 (dari repo)
```

### 2.2. Automated Self-Test (`run wordcraft --selftest`) — **12 / 12 Lulus (0 Gagal)**
```text
[deploy] exec: run wordcraft --selftest
  [OK] Indonesian flagship WordCraft AST document built
  [OK] wordcraft-engine commands (text.insert, format.bold, undo, redo)
  [OK] DOCX PKZIP save & lossless round-trip open
  [OK] Native pure-Rust PDF export via krilla
  [OK] Multi-format exports (.ODT, .RTF, .MD, .HTML)
  [OK] Markdown import into WordCraft Document AST
  [OK] Vello CPU WYSIWYG page rasterizer (Light vs Dark page contrast)
  [OK] Native WordCraft GUI frame rendered (Dark ID)
  [OK] Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)
  [OK] Template switch & insert.table command
  [OK] Filesystem export .DOCX & .PDF succeeded
  [OK] Dark Paper reading mode toggle works cleanly
WordCraft: 12 checks, 0 failed
MILESTONE: WORDCRAFT OK
[app] process 1000 exited with code 0x0
```

---

## 3. Verifikasi Visual & Tangkapan Layar Live QEMU

Seluruh 4 mode visual (`Gelap/Terang` × `ID/EN` + `Kertas Gelap`) ditangkap langsung dari framebuffer VGA 1280×720 QEMU dan telah melalui inspeksi visual (tipografi Vello CPU tajam, kontras tinggi, tombol ribbon & sidebar bebas terpotong):

| No | Berkas Screenshot | Perintah Uji QEMU | Rata-rata Luminansi | Hasil QA |
|---:|---|---|---:|---|
| 1 | [`01-report-dark-id.png`](screenshot/01-report-dark-id.png) | `run wordcraft --lang id --theme dark` | `126.7` | ✅ Lulus — Tema Gelap ID, header halaman, bullet list, inspektor & outline tajam |
| 2 | [`02-report-light-id.png`](screenshot/02-report-light-id.png) | `run wordcraft --lang id --theme light` | `195.6` | ✅ Lulus — Tema Terang ID, kontras bersih & bayangan kertas rapi |
| 3 | [`03-handbook-dark-en.png`](screenshot/03-handbook-dark-en.png) | `run wordcraft --lang en --theme dark` | `127.1` | ✅ Lulus — Antarmuka & laporan Bahasa Inggris penuh (`Handbook`, `Save DOCX`, `Export PDF`) |
| 4 | [`04-letter-darkpaper-id.png`](screenshot/04-letter-darkpaper-id.png) | `run wordcraft --template 1 --lang id --theme dark --paper-dark` | `51.7` | ✅ Lulus — Mode Kertas Gelap (`RenderOptions::dark = true`) pada templat Surat Resmi |

---

## 4. Hasil Verifikasi Host PC (`cargo run --release -- --selftest`)

- **Toolchain:** Rust `stable` (`edition = 2024`, `opt-level = "z"`, `lto = "fat"`, `codegen-units = 1`, `panic = "abort"`).
- **Hasil:** **12 checks, 0 failed** (`MILESTONE: WORDCRAFT OK`), 0 error & 0 warning kompilator.
