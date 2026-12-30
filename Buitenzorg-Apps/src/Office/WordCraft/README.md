# WordCraft for Buitenzorg OS (`v0.22.0`)

**Flagship Port (Pure Rust Native ELF)** — Pengolah kata kelas profesional untuk **Buitenzorg OS** yang ditenagai langsung oleh mesin dokumen sumber terbuka **[storytold/wordcraft](https://github.com/storytold/wordcraft)** (`v0.22.0`, lisensi `MIT OR Apache-2.0`) dan rasterizer CPU SIMD **Vello CPU**.

---

## Asal & Atribusi (Port Resmi)

- **Proyek Upstream**: **[storytold/wordcraft](https://github.com/storytold/wordcraft)** (`v0.22.0`, commit `71d8cf949cfafdc7ddef513a8cefbf4899c43514`, lisensi ganda **Apache-2.0 / MIT**) + **[storytold/craft-libs](https://github.com/storytold/craft-libs)**.
- **Adaptasi Buitenzorg OS**: Port native Rust (`x86_64-unknown-linux-musl` static non-PIE linked terhadap `userland/posix` + `libbz.a`) yang menggantikan runner desktop X11/Wayland/wgpu (`eframe`) dengan antarmuka studio native langsung di atas **`bz_win` (`BZ_WIN_CREATE` / `BZ_DRAW_BLIT` / `BZ_WIN_PRESENT`)** dan rasterizer halaman **Vello CPU**.

---

## Fitur Utama

- **Kompatibilitas Multi-Format Asli**:
  - Baca & tulis **Microsoft Word `.DOCX`** (termasuk tabel, gaya paragraf, header/footer, penomoran, dan dukungan enkripsi kata sandi).
  - Baca **Microsoft Word lama `.DOC`** (OLE2 CFB biner).
  - Baca & ekspor **`.PDF`** (penulis native Rust `krilla` & pembaca `hayro`), **`.ODT`**, **`.RTF`**, **`.MD`**, **`.HTML`**, **`.TEX`**, dan **`.TXT`**.
- **Tata Letak & Rendering WYSIWYG Asli**:
  - Shaping teks OpenType via **`harfrust` + `skrifa`** (mendukung skrip Latin, Arab/RTL, dll.) dengan 4 keluarga font OFL bawaan (*Inter*, *Source Sans 3*, *Source Serif 4*, *JetBrains Mono*).
  - Rendering halaman presisi via **`vello_cpu`** lengkap dengan mode **Kertas Gelap (*Dark Page*)** dan **Zoom 65%–160%**.
- **Antarmuka Studio & CLI Terpadu**:
  - **Ribbon Format**: `Undo/Redo`, `Bold (B)`, `Italic (I)`, `Underline (U)`, `H1/H2/Normal`, `Align Left/Center`, `Bullet/Numbered List`, `Insert Table`, `Horizontal Line`, `Dark Paper`, `Zoom -/+`.
  - **Inspektor & Kerangka Dokumen**: penghitung halaman/kata/paragraf/tabel live, daftar *Outline* klik-untuk-gulir, dan tombol ekspor 1-klik 6 format ke `/disk/APPDATA/WORDCRAFT/`.
  - **Konverter CLI Headless**: `run wordcraft --convert /disk/A.DOCX /disk/A.PDF` (juga `.MD`, `.HTML`, `.RTF`, `.ODT`, `.PNG`).
  - **Dwibahasa & Tema**: **Bahasa Indonesia & English** (`--lang id|en`) serta **Gelap & Terang** (`--theme dark|light`).

---

## Cara Build & Jalankan

```powershell
# 1. Uji di Host PC (Windows/Linux/macOS)
cargo run --manifest-path src/Office/WordCraft/Cargo.toml --release -- --selftest

# 2. Cross-build static ELF untuk Buitenzorg OS (x86_64)
python src/Office/WordCraft/scripts/build-buitenzorg.py

# 3. Kemas menjadi installer .bzpkg
dotnet run --project ..\Buitenzorg\sdk\bz\bz.csproj -c Release -- pack src/Office/WordCraft -o packages/Office/WordCraft/wordcraft.bzpkg
```

### Menjalankan di Buitenzorg OS
```sh
bz install wordcraft
run wordcraft                     # Buka GUI (bahasa mengikuti OS)
run wordcraft --lang en --theme light
run wordcraft --open /disk/DOKUMEN.DOCX
run wordcraft --convert /disk/LAPORAN.DOCX /disk/LAPORAN.PDF
run wordcraft --selftest          # Uji otomatis -> MILESTONE: WORDCRAFT OK
```
