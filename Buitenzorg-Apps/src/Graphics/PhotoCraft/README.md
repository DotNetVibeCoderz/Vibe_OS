# PhotoCraft for Buitenzorg OS (`v0.26.0`)

**Studio Editing Foto, Kompositor Lapisan Non-Destruktif & Ekspor `.PSD` Pure-Rust untuk Buitenzorg OS**  
Port resmi dari **[storytold/photocraft](https://github.com/storytold/photocraft)** (`v0.26.0`, `Apache-2.0 OR MIT`) yang menjalankan kompositor lapisan bergaya Photoshop, histogram RGB 256-bin live, filter CPU, mesin kuas, dan ekspor multi-lapisan `.PSD` secara 100% native di Buitenzorg OS.

## Fitur Utama
- **Mesin Fotografi Asli `storytold/photocraft`**: `photocraft-geom`, `photocraft-color`, `photocraft-raster` (sparse 256×256 CoW tiles), `photocraft-doc`, `photocraft-compose`, `photocraft-algo`, `photocraft-paint`, dan `craft-psd`.
- **Proyek 6-Lapisan Non-Destruktif**: Foto HD Gunung Salak & Kebun Raya Bogor (800×533), Gradasi Fajar Emas (`SoftLight`), Cahaya & Eksposur (`Adjustment::Light`), Vibrance & Suhu (`Adjustment::Vibrance`), Gaya Warna (`PhotoFilter`/`BlackWhite`), dan Lapisan Sapuan Kuas.
- **Histogram RGB 256-Bin Live & Banding Sebelum/Sesudah**: Panel kanan menampilkan histogram RGB real-time dari `photocraft_algo::histogram::RgbHistogram` plus tombol Split Compare.
- **Filter CPU & Mesin Kuas**: Gaussian Blur, Unsharp Mask (Tajamkan), Mosaic, Emboss Relief, Find Edges, Solarize, serta sapuan kuas lembut `photocraft-paint` langsung di kanvas.
- **Ekspor Adobe Photoshop `.PSD` (`8BPS`), `.PNG` & `.JPG`**: Menulis file `.PSD` multi-lapisan terkompresi RLE menggunakan `craft-psd`.
- **Ribbon 5-Tab & UI Responsif Multi-Layar (`craft-bz-ui`)**: `Berkas | Beranda | Penyesuaian | Filter | Tampilan`, adaptif Ponsel/Tablet/Desktop/TV, dwibahasa **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install photocraft
run photocraft
run photocraft --selftest
```

## Build dari Kode Sumber
```sh
# Uji Host PC
cargo run --release --manifest-path src/Graphics/PhotoCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/PhotoCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/photocraft` & `storytold/craft-libs` (`Apache-2.0 OR MIT`).
- Crate `option-ext` 0.2.0 (MPL-2.0) dipakai tanpa perubahan. Kode sumbernya: https://crates.io/crates/option-ext.
- Font UI: `Inter` & `JetBrains Mono` (`SIL OFL 1.1`).
