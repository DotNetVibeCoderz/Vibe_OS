# Arsitektur Stocks

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:Stocks, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

Format CSV tanpa judul berupa simbol, penutupan sebelumnya, lalu 2–64 harga berurutan. Contoh simulasi IHSG,100,99,101,105. Gunakan titik desimal. Batas respons 64 KiB. WATCH.TXT dan QUOTES.TXT menyimpan pilihan dan respons lokal. Persentase mengacu pada harga terakhir dibandingkan penutupan sebelumnya.
