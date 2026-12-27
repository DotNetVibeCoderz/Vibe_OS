# Konversi — User Guide / Panduan Pengguna

## Bahasa Indonesia

### Instalasi & Menjalankan
```sh
bz install konversi
run konversi
```

### Fitur Utama
1. **6 Kategori Satuan (Panel Kiri)**:
   - **Panjang**: `m`, `km`, `cm`, `mm`, `in`, `ft`, `yd`, `mi`
   - **Massa**: `kg`, `g`, `mg`, `t`, `lb`, `oz`
   - **Suhu**: `°C`, `°F`, `K`, `°Ré` (Réaumur)
   - **Data Digital**: `B`, `bit`, `KB`/`KiB`, `MB`/`MiB`, `GB`/`GiB`, `TB`/`TiB` (SI & IEC 80000)
   - **Kecepatan**: `m/s`, `km/h`, `mph`, `kn`, `Mach`
   - **Mata Uang (Kurs Referensi Luring)**: `IDR`, `USD`, `EUR`, `JPY`, `SGD`, `MYR`, `GBP`, `SAR`
2. **Input Nilai & Preset Cepat**: Ketik angka pada kolom **Nilai** di bilah atas atau klik tombol nilai cepat (`1`, `10`, `42.195`, `1024`, dll.).
3. **Tukar Instan (`Tukar ⇄`)**: Membalik satuan asal dan target dengan satu klik.
4. **Matriks Konversi Serentak**: Menampilkan hasil konversi ke *semua* satuan di kategori aktif secara bersamaan; klik kartu mana saja untuk menjadikannya satuan target.
5. **Catat Riwayat & Ekspor CSV**: Klik **Catat** untuk menyimpan ke daftar riwayat (klik entri riwayat untuk memuat ulang), lalu klik **Ekspor CSV** untuk menyimpan ke `/data/konversi-history.csv`.

### Opsi CLI
`--cat length|mass|temp|data|speed|currency`, `--value <angka>`, `--from <kode>`, `--to <kode>`, `--lang id|en`, `--theme dark|light`, `--size W H`, `--selftest`.

---

## English

### Install & Launch
```sh
bz install konversi
run konversi
```

### Core Features
1. **6 Unit Categories**: Length, Mass, Temperature (`°C/°F/K/°Ré`), Digital Data (both SI decimal & IEC binary `KiB/MiB/GiB/TiB`), Speed (`m/s`, `km/h`, `mph`, `kn`, `Mach`), and Offline Reference Currency (`IDR`, `USD`, `EUR`, `JPY`, `SGD`, `MYR`, `GBP`, `SAR`).
2. **Live Numeric Input & Quick Presets**: Type any decimal number or click quick-value chips tailored to each category.
3. **Simultaneous Conversion Matrix**: Inspect conversions across every unit in the category simultaneously; click any card to promote it as the primary target unit.
4. **History & CSV Export**: Click **Save** to record conversions and **Export CSV** to write `/data/konversi-history.csv`.
