# ModelEvalLab — Laboratorium Evaluasi Model ML: Kurva ROC-AUC, Threshold & Audit Fairness

**ModelEvalLab** (`org.buitenzorg.modelevallab`) adalah aplikasi **Original** profesi **Data Scientist** berbasis AI Hibrida di **Buitenzorg OS** (`src/Profession/DataScientist/ModelEvalLab`).

![ModelEvalLab](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Perbandingan 3 model kandidat dengan **slider threshold interaktif (`0.25–0.80`)**
- Plot **Kurva ROC** + kalkulasi **AUC-ROC Trapezoidal nyata** & **Confusion Matrix `2×2`** berwarna
- Grafik *Feature Importance*, audit bias **Demographic Parity (Group A vs B)**, & ekspor Model Card `.MD`
- Konsultan audit model AI Hibrida (`Local GGUF` + `Brankas OS` + `Manual Cloud`) & dwibahasa ID/EN

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/DataScientist/ModelEvalLab/ModelEvalLab.csproj -c Release -- --selftest
bz install modelevallab
run modelevallab
```
