# FeatureVault — MLOps Feature Store (SQLite 3) & Monitor Data Drift Statistik (PSI & KS)

**FeatureVault** (`org.buitenzorg.featurevault`) adalah aplikasi **Original** profesi **Data Scientist** berbasis AI Hibrida di **Buitenzorg OS** (`src/Profession/DataScientist/FeatureVault`).

![FeatureVault](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Registri fitur MLOps berversi dengan *model lineage* tersimpan di **SQLite 3 asli (`FEATVAULT.DB`)**
- Kalkulasi statistik nyata **PSI (`<0.10` Stabil, `0.10–0.25` Waspada, `>0.25` Drift Kritis)** & **KS-Statistic**
- Visualisasi histogram ganda 6-bin (*Training Baseline* vs *Live Production*) & ekspor laporan audit `.MD`
- Rekomendasi rencana *retraining* AI Hibrida (`Local GGUF` + `Brankas OS` + `Manual Cloud`) & dwibahasa ID/EN

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/DataScientist/FeatureVault/FeatureVault.csproj -c Release -- --selftest
bz install featurevault
run featurevault
```
