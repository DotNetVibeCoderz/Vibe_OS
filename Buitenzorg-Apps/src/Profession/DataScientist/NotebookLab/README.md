# NotebookLab — Notebook Data Science Multi-Sel Interaktif & Ekspor Jupyter .IPYNB v4

**NotebookLab** (`org.buitenzorg.notebooklab`) adalah aplikasi **Original** profesi **Data Scientist** berbasis AI Hibrida di **Buitenzorg OS** (`src/Profession/DataScientist/NotebookLab`).

![NotebookLab](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Notebook multi-sel Markdown + Kode dengan interpreter vektor statistik live (`mean`, `std`, `corr`, `linreg`, `zscore`)
- Eksekusi *Run All Cells*, editor kode sel interaktif, & visualisasi grafik batang vektor hasil
- Ekspor berkas JSON standar **Jupyter Notebook v4 (`.IPYNB`)** kompatibel dengan JupyterLab/VS Code
- Asisten kode Data Science AI Hibrida (`Local GGUF` + `Brankas OS` + `Manual Cloud`) & dwibahasa ID/EN

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/DataScientist/NotebookLab/NotebookLab.csproj -c Release -- --selftest
bz install notebooklab
run notebooklab
```
