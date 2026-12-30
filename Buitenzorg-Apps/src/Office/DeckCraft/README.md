# DeckCraft v0.20.0 — Flagship Pure-Rust Presentation Studio for Buitenzorg OS

**DeckCraft** adalah studio presentasi & dek slide kelas profesional berbasis **Rust murni** untuk **Buitenzorg OS**, merupakan port resmi dari proyek sumber terbuka **[storytold/deckcraft](https://github.com/storytold/deckcraft)** (`Apache-2.0 OR MIT`) yang berjalan native di atas kernel Buitenzorg OS tanpa X11, Wayland, maupun GPU driver.

## Fitur Utama / Key Features
- **100% Mesin Presentasi Pure-Rust (`storytold/deckcraft` v0.20.0)**: `deckcraft-model`, `deckcraft-fonts`, `deckcraft-text`, `deckcraft-render` (Vello CPU SIMD), `deckcraft-pptx` (OOXML PresentationML/DrawingML), dan `deckcraft-pdf` (PDF searchable via `krilla`).
- **Kompatibilitas Penuh Microsoft PowerPoint (`.PPTX`)**: Baca & simpan penuh slide, tema, gradien, bentuk, grafik DrawingML (`Column`, `Pie`, dst.), tabel bergaya, transisi (`Fade`, `Push`, `Wipe`, `Morph`), serta catatan pembicara.
- **Ekspor `.PDF` Searchable & `.PNG` Retina**: Ekspor dek ke PDF ber-teks aktif maupun gambar slide resolusi tinggi langsung ke `/disk/DOCS/`.
- **Ribbon Multi-Tab ala PowerPoint & UI Responsif Multi-Layar (`craft-bz-ui`)**: 5 tab (`File | Beranda | Sisipkan | Desain | Tampilan`), mode **Tayang Penuh (`F5`)**, dan tata letak adaptif untuk **Ponsel**, **Tablet**, **Desktop PC**, hingga **TV 10-Kaki**.
- **Dwibahasa ID/EN & Tema Gelap/Terang**.

## Instalasi di Buitenzorg OS
```sh
bz install deckcraft
run deckcraft
```

## Build & Uji di Host PC
```sh
cargo run --manifest-path src/Office/DeckCraft/Cargo.toml -- --selftest
python src/Office/DeckCraft/scripts/build-buitenzorg.py
```

## Lisensi & Apresiasi
Dikembangkan dengan apresiasi penuh kepada proyek sumber terbuka **[storytold/deckcraft](https://github.com/storytold/deckcraft)** (`Apache-2.0 OR MIT`).
