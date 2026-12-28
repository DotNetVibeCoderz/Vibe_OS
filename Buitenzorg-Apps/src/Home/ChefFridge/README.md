# ChefFridge — Asisten Kulkas-ke-Resep AI, Filter Diet, Nutrisi & Rencana Menu 7 Hari

**ChefFridge** (`org.buitenzorg.cheffridge`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Home/ChefFridge`).

![ChefFridge](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Pencocokan bahan isi kulkas dwibahasa (ID/EN) berperingkat % ketersediaan bahan & daftar bahan kurang
- Filter diet & alergi (*Halal/Semua*, *Vegetarian*, *Rendah Gula*, *Bebas Kacang*) + pengali porsi (1–8)
- Estimasi kalori (kcal) & makro (Protein/Karbo/Lemak) + pratinjau & ekspor Rencana Menu 7 Hari & Daftar Belanja `.TXT`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Home/ChefFridge/ChefFridge.csproj -c Release -- --selftest
bz install cheffridge
run cheffridge
```
