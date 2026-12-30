# CadCraft for Buitenzorg OS (`v0.22.1`)

**Gambar teknik 2D: garis yang tepat, titik tangkap, layer, ukuran, dan berkas DXF/DWG, native di Buitenzorg OS.**
Port dari **[storytold/cadcraft](https://github.com/storytold/cadcraft)** (`v0.22.1`, `MIT OR Apache-2.0`). Mesin perintah, model gambar, penggambar, dan pembaca berkasnya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![CadCraft](docs/screenshot/01-house-dark-id.png)

## Fitur Utama
- **Baris perintah** seperti program CAD pada umumnya: ketik `LINE`, `C`, `TRIM`, koordinat `100,50`, relatif `@300,0`, atau polar `@200<45`. Pertanyaannya berbahasa Indonesia atau Inggris.
- **Menggambar**: garis, garis sambung, lingkaran, busur, kotak, segi-n, elips, kurva, cincin, arsiran, dan garis bantu.
- **Mengubah**: pindah, salin, putar, skala, cermin, sejajar, potong, perpanjang, lengkung, serong, tarik, larik baris dan putar, uraikan, gabung.
- **Titik tangkap**: ujung, tengah, pusat, potongan, kuadran, tegak lurus, singgung, dan perpanjangan, ditambah ortho, sudut polar, kisi, dan garis pelacakan.
- **Pegangan** pada objek terpilih: seret titiknya untuk mengubah bentuk, dengan titik tangkap yang sama.
- **Layer** dengan warna, jenis garis, tebal, tembus pandang, beku, dan kunci.
- **Ukuran** datar, miring, jari-jari, garis tengah, sudut, dan lanjutan; hitung jarak, luas, dan panjang.
- **Lembar cetak** dengan jendela pandang, serta lima contoh gambar: rumah tipe 36, roda gigi, braket, denah, dan apartemen.
- **Berkas**: buka dan simpan DXF dan DWG; ekspor PDF A4, SVG, dan PNG.
- **Undo/Redo**, penjelajah berkas untuk `/disk/DOCS`, **Ribbon 5 tab** (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install cadcraft
run cadcraft
run cadcraft --selftest
```
**Butuh Buitenzorg OS versi 2026-12-30 atau lebih baru.** Paket ini lebih besar dari 16 MiB (batas OS 64 MiB); sistem yang lebih lama menampung seluruh paket di heap kernel dan bisa berhenti karena kernel panic saat memasangnya. Perbarui sistem dulu.

Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Graphics/CadCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/CadCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/cadcraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`). Teks lisensi dan pemberitahuannya ada di `licenses/` (revisi `e0992d1`).
- Rumah tipe 36 dan roda gigi digambar oleh kode aplikasi ini (`src/sample.rs`) dengan perintah mesinnya. Braket, denah, dan `apartment.dxf` berasal dari upstream (MIT OR Apache-2.0).
- Berkas DWG dibaca dan ditulis oleh crate `acadrust` (MPL-2.0) lewat `craft-dwg`, tanpa perubahan. Kode sumbernya: https://github.com/storytold/acadrust/tree/468b9d8e317755209020d5d3f2f1c8a76210c47f (fork dari https://github.com/hakanaktt/acadrust).
- Font antarmuka: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
