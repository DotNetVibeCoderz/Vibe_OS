# Arsitektur CurrencyRate

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:CurrencyRate, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

Kurs manual tersimpan di RATES.TXT. Perhitungan memakai decimal. Konversi ke rupiah memakai perkalian dan arah balik memakai pembagian. Widget tidak mengambil data pasar.
