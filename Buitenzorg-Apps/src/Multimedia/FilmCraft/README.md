# FilmCraft for Buitenzorg OS (`v0.21.1`)

**Studio penyuntingan film dengan linimasa, koreksi warna, dan scope, native di Buitenzorg OS.**
Port dari **[storytold/filmcraft](https://github.com/storytold/filmcraft)** (`v0.21.1`, `MIT OR Apache-2.0`). Model proyek, mesin sunting, render, scope, dan ekspornya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![FilmCraft](docs/screenshot/01-edit-dark-id.png)

## Fitur Utama
- **Film contoh 24 detik**, "Senja di Kota Hujan": empat adegan, transisi, judul, subtitel, dan suara.
- **Linimasa multi-trek**: belah, geser, trim, hapus, rapatkan celah, dan atur kecepatan klip. Suara ikut bergerak bersama gambarnya.
- **Transisi** larut, ke hitam, sapu radial, dan zoom; **judul** dan **subtitel**.
- **Koreksi warna**: eksposur, kontras, suhu, saturasi, vinyet, dan look siap pakai.
- **Scope**: waveform RGB, vectorscope, dan histogram dari gambar yang tampil.
- **Pemutaran** dengan suara lewat mixer audio OS (48 kHz stereo); gambar mengikuti suara.
- **Ekspor** `.MOV` (Motion-JPEG dengan suara), `.GIF`, `.PNG`, `.WAV`, dan proyek `.JSON` yang bisa dibuka lagi.
- **Undo/Redo** 40 langkah, **Ribbon 5 tab** `Berkas | Beranda | Sisipkan | Warna | Tampilan` (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install filmcraft
run filmcraft
run filmcraft --selftest
```
Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Multimedia/FilmCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Multimedia/FilmCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/filmcraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`).
- Adegan dan suara film contoh dibuat oleh generator bawaan `filmcraft-media`; tidak ada rekaman dari pihak lain.
- Suara dibaca oleh crate `symphonia` 0.5.5 dan 0.6.1 (MPL-2.0), tanpa perubahan. Kode sumbernya: https://crates.io/crates/symphonia dan https://github.com/pdeljanov/Symphonia.
- Font: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
