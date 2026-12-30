# DesignCraft for Buitenzorg OS (`v0.23.0`)

**Studio Penerbitan Desktop (DTP), Majalah, Brosur & Tata Letak Cetak Pure-Rust untuk Buitenzorg OS**  
Port resmi dari **[storytold/designcraft](https://github.com/storytold/designcraft)** (`v0.23.0`, `Apache-2.0 OR MIT`) yang menjalankan mesin komposisi tipografi OpenType (`HarfRust` + `Skrifa`), rasterizer **Vello CPU**, dan generator **PDF Cetak (Krilla)** secara 100% native sebagai ELF statis Buitenzorg OS.

## Fitur Utama
- **Mesin DTP Asli `storytold/designcraft`**: `designcraft-doc`, `designcraft-fonts`, `designcraft-compose`, `designcraft-render` (Vello CPU), dan `designcraft-pdf` (Krilla).
- **Publikasi Bawaan Siap Pakai**: Majalah 3-halaman *Nusantara Heritage* (sampul berfoto Gunung Salak & Kebun Raya Bogor, artikel editorial 2-kolom dengan column rule, dan lembar spesifikasi pra-cetak), Brosur 2-halaman, dan Poster Pameran.
- **Alat Pra-Cetak & Tata Letak**: Garis panduan margin & kolom, kotak bleed cetak 3mm, palet swatch CMYK/RGB, tambah bingkai teks/bentuk/kutipan/halaman, ubah opasitas & rotasi, serta mode Pratinjau & Overprint.
- **Ekspor PDF Cetak & PNG**: Menghasilkan `.PDF` valid ber-teks searchable dengan subset font tertanam, TrimBox/BleedBox, dan tanda potong (crop marks), serta ekspor `.PNG` Vello CPU.
- **Ribbon 5-Tab & UI Responsif Multi-Layar (`craft-bz-ui`)**: `Berkas | Beranda | Sisipkan | Tata Letak | Tampilan`, adaptif otomatis untuk Ponsel (`<640px`), Tablet, Desktop PC, dan TV 10-Kaki (`>=1440px`), dwibahasa **ID/EN** serta tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install designcraft
run designcraft
run designcraft --selftest
```

## Build dari Kode Sumber
```sh
# Uji Host PC
cargo run --release --manifest-path src/Graphics/DesignCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/DesignCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/designcraft` & `storytold/craft-libs` (`Apache-2.0 OR MIT`).
- Font bundel: `Inter` & `Source Serif 4` (`SIL OFL 1.1`).
