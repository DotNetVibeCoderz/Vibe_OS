# Arsitektur SportsScore

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:SportsScore, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

HTTP GET dibatasi lima detik dan 4096 byte. SPORT.TXT menyimpan hingga 40 baris valid beserta waktu unduh UTC. Jam pertandingan mengikuti sumber. URL hanya berlaku selama sesi.
