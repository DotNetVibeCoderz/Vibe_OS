# EyeSwitchControl — Kendali Saklar Tunggal, Kode Morse & Pelacak Kepala/Kedipan (Motorik)

**EyeSwitchControl** (`org.buitenzorg.eyeswitchcontrol`) adalah aplikasi **Original** aksesibilitas & dukungan disabilitas berbasis AI Hibrida di **Buitenzorg OS** (`src/Accessibility/EyeSwitchControl`).

![EyeSwitchControl](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Papan ketik pindai **Row-Column Single-Switch Scanning** 4×6 untuk pengoperasian hanya dengan 1 saklar
- Dekoder **Kode Morse-ke-Teks** penuh (`·` Dit / `—` Dah -> `A–Z`, `0–9`) + simulator pelacak kepala & kedipan CV
- Prediksi kata cepat dwibahasa ID/EN, makro darurat 1-klik, & ekspor teks `.TXT`
- Pelengkap kalimat cerdas berbasis AI Hibrida (GGUF lokal + Brankas OS/Cloud)
- Kontras tinggi ramah aksesibilitas, dwibahasa penuh **Bahasa Indonesia & English**, serta tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan (Azure Cognitive Services, Google, Hugging Face, atau OpenAI), buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Accessibility/EyeSwitchControl/EyeSwitchControl.csproj -c Release -- --selftest
bz install eyeswitchcontrol
run eyeswitchcontrol
```
