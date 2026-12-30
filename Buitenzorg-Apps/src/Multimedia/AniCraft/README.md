# AniCraft for Buitenzorg OS (`v0.4.0`)

**Studio animasi 2D: gambar, beri kunci, dan biarkan gerak di antaranya terisi sendiri, native di Buitenzorg OS.**
Port dari **[storytold/anicraft](https://github.com/storytold/anicraft)** (`v0.4.0`, `MIT OR Apache-2.0`). Model dokumen, penggerak animasi, penggambar, dan semua pengekspornya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![AniCraft](docs/screenshot/01-timeline-dark-id.png)

## Fitur Utama
- **Alat gambar vektor**: kotak, oval, bintang, garis, pensil, kuas, penghapus, dan teks.
- **Linimasa berlayer** yang bisa digeser: seret kepala putar, seret kunci, sembunyikan atau kunci layer dari barisnya.
- **Tiga gerak antar-kunci**: klasik, antar-bentuk, dan gerak, dengan **28 laju gerak** dan kurvanya yang langsung terlihat.
- **Pilih, geser, skala, dan putar** langsung di panggung dengan mouse, satu seretan satu langkah undo.
- **Simbol dan pustaka**, masker, kamera, layer berangkai, dan **bayangan frame** sebelum dan sesudah.
- **Suara di linimasa** dengan bentuk gelombang, terdengar saat diputar (WAV, OGG, MP3).
- **Contoh dan templat**: layang-layang, bola pantul, lengan berangkai, papan cerita, putaran tokoh, dan bentuk mulut.
- **Ekspor** GIF, WebP, APNG, Lottie, HTML, SVG, PNG, dan lembar sprite. Membuka `.anicraft`, Lottie, `.fla`, SVG, dan gambar.
- **Undo/Redo**, penjelajah berkas untuk `/disk/DOCS`, **Ribbon 5 tab** (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install anicraft
run anicraft
run anicraft --selftest
```
Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Multimedia/AniCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Multimedia/AniCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/anicraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`). Teks lisensi dan pemberitahuannya ada di `licenses/` (revisi `5e07c6a`).
- Adegan layang-layang dan melodinya dibuat oleh kode aplikasi ini (`src/movie.rs`). Bola pantul, lengan, dan templat berasal dari upstream.
- Suara dibaca oleh crate `symphonia` 0.6.1 (MPL-2.0), tanpa perubahan. Kode sumbernya: https://crates.io/crates/symphonia dan https://github.com/pdeljanov/Symphonia.
- Font antarmuka: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
