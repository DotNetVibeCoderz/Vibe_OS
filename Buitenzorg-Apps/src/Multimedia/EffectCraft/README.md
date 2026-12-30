# EffectCraft for Buitenzorg OS (`v0.27.1`)

**Studio motion graphics: susun layer, pasang efek, animasikan dengan kunci, lalu ekspor MP4, native di Buitenzorg OS.**
Port dari **[storytold/effectcraft](https://github.com/storytold/effectcraft)** (`v0.27.1`, `MIT OR Apache-2.0`). Model proyek, penggambar, efek, ekspresi, dan pengekspor videonya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![EffectCraft](docs/screenshot/01-kota-hujan-dark-id.png)

## Fitur Utama
- **Komposisi berlayer**: teks, bentuk, bidang warna, gambar, video, suara, penyesuai, null, kamera, dan lampu.
- **Pilih, geser, skala, dan putar** langsung di gambar; satu seretan satu langkah undo.
- **Linimasa** dengan balok yang bisa digeser dan dipotong ujungnya, serta kunci yang bisa diseret.
- **308 efek** dalam 21 kelompok, 40 di antaranya di rak Populer: blur, pendar, gradasi, hujan, salju, petir, riak, layar hijau, dan lain-lain. Setiap setelannya bisa diberi kunci.
- **Animasi siap pakai**: 9 animasi huruf, 16 gerak, 18 transisi, dan 18 latar bergerak.
- **14 mode campuran**, masker, matte alfa, induk layer, blur gerak, dan pra-komposisi.
- **Pratinjau di thread sendiri**: jendela tetap tanggap, bingkai yang sudah jadi ditandai hijau di linimasa dan diputar mengikuti jam.
- **Ekspor di latar** ke MP4, WebM, MOV (ProRes), GIF, dan WAV dengan kemajuan dan tombol batal; juga PNG, Lottie, dan `.ecproj`.
- **11 titik mulai**, termasuk Kota Hujan (Bogor saat gerimis), kartu judul, logo, cerita 9:16, dan teks 3D.
- **Undo/Redo**, penjelajah berkas untuk `/disk/DOCS`, **Ribbon 5 tab** (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install effectcraft
run effectcraft
run effectcraft --selftest
```
**Butuh Buitenzorg OS versi 2026-12-30 atau lebih baru.** Paket ini lebih besar dari 16 MiB (batas OS 64 MiB); sistem yang lebih lama menampung seluruh paket di heap kernel dan bisa berhenti karena kernel panic saat memasangnya. Perbarui sistem dulu.

Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Multimedia/EffectCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Multimedia/EffectCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/effectcraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`). Teks lisensi dan pemberitahuannya ada di `licenses/` (revisi `7944698`).
- Adegan Kota Hujan dibuat oleh kode aplikasi ini (`src/studio.rs`) dengan perintah yang sama seperti yang dipakai antarmukanya. Demo dan templat lain berasal dari upstream.
- Suara dibaca oleh crate `symphonia` 0.5.5 dan 0.6.1 (MPL-2.0), tanpa perubahan. Kode sumbernya: https://crates.io/crates/symphonia dan https://github.com/pdeljanov/Symphonia.
- Font antarmuka: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
