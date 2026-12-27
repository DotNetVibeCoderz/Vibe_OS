# KetikCepat (`v1.0.0`)

**Pelatih Mengetik 10 Jari, Peta QWERTY Berkode Warna Jari & Tes Kecepatan WPM resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)** dan `Buitenzorg.UI`.

![KetikCepat Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.ketikcepat` |
| **Kategori** | `Education` (`EDUCATION`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (otomatis `Settings.LanguageKey` + toggle `ID`/`EN`) |
| **Tema** | Gelap (*Midnight Slate*) & Terang (*Paper Mint*) |
| **Paket Installer** | [`packages/Education/KetikCepat/ketikcepat.bzpkg`](../../../packages/Education/KetikCepat/ketikcepat.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **6 Kurikulum Latihan Bertahap**: *1. Baris Utama (`ASDF JKL;`)*, *2. Baris Atas*, *3. Prosa Bahasa Indonesia*, *4. English Fluency Prose*, *5. Kode C# & Rust*, dan *6. Angka & Simbol*.
- **Peta Papan Ketik QWERTY 10 Jari Interaktif**: Setiap tombol diwarnai sesuai zona jari (*Kelingking / Manis / Tengah / Telunjuk / Ibu Jari*), tombol berikutnya menyala emas terang, lengkap petunjuk nama jari aktif.
- **Telemetri WPM, Akurasi & Tombol Terlemah**: Menghitung **WPM**, persentase akurasi, progres latihan, melacak tombol paling sering salah ketik, dan menyimpan rekor WPM terbaik ke `/disk/APPDATA/KETIK/SCORES.KTC`.

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Latihan Prosa Indonesia + Peta 10 Jari (Gelap · ID) | Latihan Kode C# & Rust (Gelap · ID) |
|---|---|
| ![Prose ID Dark](docs/screenshot/01-prose-id-dark.png) | ![Code Drill Dark](docs/screenshot/02-code-drill-dark.png) |
| **English Fluency Drill (Dark · English)** | **Prosa Indonesia (Mode Terang · ID)** |
| ![Prose EN Dark](docs/screenshot/03-prose-en-dark.png) | ![Prose Light](docs/screenshot/04-prose-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis](docs/architecture.md)
- [Panduan Pengguna](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)
