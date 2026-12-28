# KlinikEMR — Rekam Medis Klinik (EMR), Catatan SOAP, ICD-10 Luring & SQLite 3

**KlinikEMR** (`org.buitenzorg.klinikemr`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Healthcare** di **Buitenzorg OS** (`src/Profession/Healthcare/KlinikEMR`).

## Fitur Utama
- Rekam medis pasien dengan catatan SOAP lengkap (Subjective, Objective, Assessment, Plan) & kalkulasi BMI
- Detektor alergi obat otomatis (memblokir peresepan Penisilin/NSAID/Aspirin/Sulfa yang bertentangan)
- Kamus kode ICD-10 luring + grafik tren Tekanan Darah (garis batas HTN >=140) & Suhu Tubuh Skia
- Database SQLite 3 asli (`KLINIKEMR.DB`) + ekspor lembar Resep Digital (`RESEP_*.TXT`)
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Healthcare/KlinikEMR/KlinikEMR.csproj -- --selftest
bz install klinikemr
run klinikemr
```
