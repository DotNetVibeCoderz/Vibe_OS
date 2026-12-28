# Arsitektur SmartHomeTile

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:SmartHomeTile, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

GET membaca CSV `0,25.0,1` untuk lampu mati, suhu Celsius dan pintu terbuka. POST text/plain mengirim 0 atau 1 dan mengharapkan status lengkap yang baru. URL hanya disimpan selama sesi. Batas 256 byte dan empat detik, tanpa pengalihan.
