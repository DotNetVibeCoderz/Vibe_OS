# Arsitektur SystemPulse

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:SystemPulse, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

Izin system memungkinkan pemanggilan shell. Widget hanya memanggil perintah tetap df dan ipconfig untuk mengambil ruang kosong serta jumlah frame, tanpa menyimpan keluaran. CPU diestimasi dari selisih tick proses aktif terhadap semua proses termasuk idle. Jika statistik tidak tersedia, kolom perangkat menampilkan --.
