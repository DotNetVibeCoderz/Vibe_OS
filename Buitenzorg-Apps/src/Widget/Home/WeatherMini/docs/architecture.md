# Arsitektur WeatherMini

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:WeatherMini, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

HTTP GET dibatasi 2 KiB dan lima detik. SKY.TXT menyimpan respons valid terakhir, waktu UTC dan URL dalam teks biasa. Tanpa cache, widget menandai contoh.
