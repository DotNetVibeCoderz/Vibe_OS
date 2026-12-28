# DataWrangler — Studio EDA Interaktif, Detektor Outlier IQR, Heatmap Pearson & Pembersih CSV

**DataWrangler** (`org.buitenzorg.datawrangler`) adalah aplikasi **Original** profesi **Data Scientist** berbasis AI Hibrida di **Buitenzorg OS** (`src/Profession/DataScientist/DataWrangler`).

![DataWrangler](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Profil statistik real-time tiap kolom (*Missing*, *Mean*, *Median*, *StdDev*, & jumlah *Outlier IQR 1.5×*)
- Matriks **Heatmap Korelasi Pearson $r$ `4×4`** berkode warna hijau/merah langsung di kanvas
- Operasi pembersihan dataset 1-klik (Imputasi Median, Hapus Duplikat, Winsorize Outlier) & ekspor `.CSV` bersih
- Asisten EDA AI Hibrida (`Local GGUF` + `Brankas OS` + `Manual Cloud`) & dwibahasa penuh ID/EN

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/DataScientist/DataWrangler/DataWrangler.csproj -c Release -- --selftest
bz install datawrangler
run datawrangler
```
