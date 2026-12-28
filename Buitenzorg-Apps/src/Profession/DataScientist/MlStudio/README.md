# MlStudio — Visual ML Pipeline Designer (ala Azure ML Studio), Training Nyata & SQLite 3

**MlStudio** (`org.buitenzorg.mlstudio`) adalah aplikasi **Original** profesi **Data Scientist** berbasis AI Hibrida di **Buitenzorg OS** (`src/Profession/DataScientist/MlStudio`).

![MlStudio](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Kanvas graf node visual 6-tahap interaktif (`Dataset → Clean → Z-Scale → Split → Train → Evaluate`)
- Pelatihan model ML pure-C# nyata: **Linear Regression ($R^2$/RMSE)**, **Logistic Classification (Accuracy/F1/Confusion Matrix)**, & **K-Means Clustering (K=3 SSE)**
- Kurva penurunan *loss* real-time, penyimpanan eksperimen **SQLite 3 (`MLSTUDIO.DB`)**, & ekspor spesifikasi `.JSON`
- AI Copilot Hibrida (`Local GGUF` + `Brankas OS` + `Manual Cloud`) & dwibahasa penuh ID/EN

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/DataScientist/MlStudio/MlStudio.csproj -c Release -- --selftest
bz install mlstudio
run mlstudio
```
