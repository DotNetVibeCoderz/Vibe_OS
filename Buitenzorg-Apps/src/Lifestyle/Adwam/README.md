# Adwam for Buitenzorg OS (`v1.44.0`)

> **Asal Aplikasi / Origin**: **Port / Clone Resmi** dari aplikasi Android **`adwam-1.44.0.apk`** (`id.haho.adwam` / sebelumnya `id.haho.muslimdaily`) karya **[Hosni Rachmani (`@hystericmoon`)](https://github.com/hystericmoon)** — repository original: **[github.com/hystericmoon/muslimdaily](https://github.com/hystericmoon/muslimdaily)**. Dianalisis melalui static reverse engineering berbantuan **REA (`rea-agents@6.7.0`)** dan dibangun ulang sepenuhnya secara native dalam **C# .NET 10 Managed JIT (RustCLR)** untuk **Buitenzorg OS**.

![Adwam Today Dashboard on Buitenzorg OS](docs/screenshot/01-today-dark.png)

---

## Ringkasan Fitur

**Adwam** adalah pendamping ibadah harian Muslim yang **100% offline, tanpa iklan, dan tanpa pelacakan**, dirancang dengan tampilan arsitektural khas Adwam dan dijalankan secara native di atas **Buitenzorg.UI** + **System.Drawing (RustBCL `rustybuzz` Arabic RTL)** + **Buitenzorg.Media (Opus decoder)**:

- **Hari Ini (`Today`)**: Kartu hitung mundur shalat berikutnya dengan siluet arsitektural **Masjid Art** (*Kubah*, *Lengkung Madinah*, *Bintang Segi Delapan*), tanggal Hijriah & Masehi, ceklis harian **Fardhu & Sunnah Rawatib** (dengan **Mode Safar** dan opsi Qabliyah Dzuhur 4/2 rakaat), waktu tambahan (*Imsak, Syuruq, Dhuha, Tengah Malam, Sepertiga Malam*), peringatan waktu terlarang, status puasa hari ini, dan pintasan cepat **Dzikir Pagi/Petang**.
- **Shalat & Alat Ibadah (`Salat`)**:
  - **Jadwal Bulanan**: Tabel jadwal shalat & imsakiyah satu bulan penuh untuk bulan apa pun.
  - **Arah Kiblat**: Kompas trigonometri sferis presisi ke Ka'bah dengan jarak (km) dan **3 gaya dial** (*Tetesan*, *Cincin*, *Bintang*).
  - **Masjid Terdekat**: Pembaca biner `MSQ1` offline untuk **75.561 masjid** (OpenStreetMap) dengan penyaringan radius (`2–30 km`), nama, jarak, dan arah mata angin.
  - **Puasa Sunnah**: Panduan status puasa hari ini dan kalender 21 hari ke depan (*Senin–Kamis, Ayyamul Bidh, Arafah, Asyura, Syawal, Ramadan, hari terlarang*).
  - **Kalender Hijriah**: Grid kalender ganda Masehi–Hijriah, penyesuaian `±2 hari`, dan daftar hari besar Islam.
  - **Lokasi**: Pencarian instan **34.210 kota dunia** (`cities.tsv`) lengkap dengan koordinat, zona waktu, dan elevasi (untuk koreksi ufuk Kemenag RI).
- **Doa & Dzikir (`Duas`)**:
  - **406 doa & hadis** (*Hisnul Muslim*, Al-Qur'an, As-Sunnah) dalam **13 kategori** dan **75 momen**.
  - **Teks Arab RTL** tajam (`Scheherazade New`, `Amiri Quran`, `Noto Naskh Arabic`), transliterasi Latin standar Kemenag–Kemendikbud, terjemah Bahasa Indonesia & Inggris, sumber hadis, derajat hadis, dan keutamaan.
  - **Pencarian teks penuh** (mendukung Arab tanpa harakat, terjemah, transliterasi, dan nama kitab sumber seperti *Bukhari*).
  - **Audio Opus offline** (25 rekaman inti terbundel; letakkan seluruh `assets/audio/*.opus` dari APK ke `/disk/APPS/adwam/assets/audio/` untuk 302 rekaman penuh) serta **Penghitung Tasbih Digital** (`33 / 99 / 100 / ∞`).
- **Hafalan (`Memorize`)**: Sistem pengulangan berjarak **Leitner 5 Kotak** (`1 / 3 / 7 / 14 / 30 hari`) dengan alur 4 tahap khas Adwam: **1. Dengar → 2. Bangun (per frasa + ulang A–B) → 3. Ingat (penutupan kata bertahap 25–100%) → 4. Cek**.
- **Pengaturan (`Settings`)**: 7+ metode hisab (**Kemenag RI**, **MWL**, **Umm al-Qura**, **Mesir**, **Karachi**, **MUIS Singapura**, **ISNA**), mazhab Ashar (*Syafi'i* / *Hanafi*), **6 tema** (*Zamrud*, *Emas Pasir*, *Nila Malam* dalam mode Gelap & Terang), dan tipografi Arab.

---

## Tangkapan Layar (Buitenzorg OS QEMU x86-64)

| Hari Ini (Gelap · Zamrud) | Kompas Kiblat (3 Gaya Dial) |
|---|---|
| ![Hari Ini](docs/screenshot/01-today-dark.png) | ![Kiblat](docs/screenshot/02-salat-qibla.png) |
| **Masjid Terdekat (75.561 Masjid OSM)** | **Doa & Dzikir Hisnul Muslim (Arabic RTL)** |
| ![Masjid Terdekat](docs/screenshot/03-salat-mosques.png) | ![Doa Hisnul Muslim](docs/screenshot/04-duas-hisnul.png) |
| **Penghitung Tasbih Digital** | **Sesi Hafalan Leitner 4 Tahap** |
| ![Tasbih Digital](docs/screenshot/05-duas-tasbih.png) | ![Sesi Hafalan](docs/screenshot/06-memorize-session.png) |

![Pengaturan — Tema Terang Emas Pasir](docs/screenshot/07-settings-light.png)

---

## Dokumentasi Lengkap

- **[Arsitektur Aplikasi](docs/architecture.md)** — Lapisan RustCLR JIT, optimasi performa, sandbox & izin
- **[Laporan Reverse Engineering (REA)](docs/reverse-engineering.md)** — Bukti REA Evidence IDs, skema Room, spesifikasi biner `MSQ1`
- **[Panduan Pengguna](docs/user-guide.md)** — Pintasan papan ketik, opsi CLI, tur seluruh fitur
- **[Pengujian & Verifikasi](docs/testing.md)** — Hasil 34/34 self-test di host .NET & Buitenzorg OS QEMU (`MILESTONE: ADWAM OK`)
- **[Marketing Kit (ID)](docs/marketing/id/marketing-copy.md)** · **[Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)** — Visual promosi media sosial & caption dwibahasa siap posting

---

## Membangun, Memaketkan, dan Menjalankan

### Prasyarat
- **.NET 10 SDK**
- Repository **Buitenzorg OS** (`C:\experiment\VibeCoding\Vibe_OS\Buitenzorg`, atau setel `BZ_ROOT`)

### Build & Uji di PC
```powershell
dotnet build src/Lifestyle/Adwam/Adwam.csproj -c Release
dotnet src/Lifestyle/Adwam/bin/Release/net10.0/Adwam.dll --selftest
```

### Buat Paket Installer `.bzpkg`
```powershell
$env:BZ_ROOT = "C:\experiment\VibeCoding\Vibe_OS\Buitenzorg"
dotnet run --project "$env:BZ_ROOT\sdk\bz" -- pack src/Lifestyle/Adwam -o packages/Lifestyle/Adwam/adwam.bzpkg
dotnet run --project "$env:BZ_ROOT\sdk\bz" -- inspect packages/Lifestyle/Adwam/adwam.bzpkg
```

### Pasang & Jalankan di Buitenzorg OS
```sh
bz install /disk/ADWAM.BZP
run adwam --selftest
run adwam
```

---

## Lisensi & Atribusi

- **Kode Port Buitenzorg OS**: MIT License (`Buitenzorg-Apps`)
- **Aplikasi & Pembuat Asli**: Adwam (`id.haho.adwam`, v1.44.0) oleh **[Hosni Rachmani (`@hystericmoon`)](https://github.com/hystericmoon)** — Repo Original: [https://github.com/hystericmoon/muslimdaily](https://github.com/hystericmoon/muslimdaily) · Web: [https://adwam-haho.vercel.app](https://adwam-haho.vercel.app)
- **Data Doa & Hadis**: Hisnul Muslim (`hisnmuslim.com`, `IslamHouse.com`), `HadeethEnc.com`
- **Data Masjid**: © kontributor OpenStreetMap (ODbL 1.0)
- **Data Kota**: GeoNames
- **Tipografi Arab**: Scheherazade New, Amiri Quran, Noto Naskh Arabic (SIL Open Font License 1.1; berkas lisensi tersedia di `assets/licenses/`)
