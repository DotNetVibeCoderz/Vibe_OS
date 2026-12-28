# Arsitektur FocusTimer

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:FocusTimer, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

Timer menghitung selisih Environment.TickCount64 dan menampilkan sisa detik dengan pembulatan ke atas. COUNT.TXT menyimpan jumlah sesi selesai dan tanggal perangkat. Waktu tersisa hanya berlaku selama widget hidup.
