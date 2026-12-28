# Arsitektur PrayerTimes

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:PrayerTimes, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

PrayerEngine dari Adwam menghitung lima waktu dan tanggal Hijriah secara lokal. Offset kota diterapkan ke UTC. CITY.TXT menyimpan indeks kota.
