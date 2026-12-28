# Arsitektur

Core/Farm.cs menghitung alokasi dalam kg dengan mengalikan luas dalam hektare, dosis masukan, dan proporsi fase. Biaya per kg adalah biaya total dibagi berat panen. Jika berat nol, biaya per kg belum tersedia. Jadwal dihitung dari tanggal tanam dengan interval tetap dan menyertakan hari ini apabila jatuh tempo.

Journal menyimpan hingga 64 entri pada tabel plots di /disk/APPDATA/TANISMART/TANI.DB. Berkas sementara menggantikan basis data setelah penulisan selesai. Satu entri merepresentasikan satu catatan petak dan fase. Penyimpanan ulang mengganti entri terpilih.

UI/FarmView.cs memuat foto melalui Buitenzorg.Media.Picture. Leaf.Analyze memeriksa dominasi kanal RGB pada pratinjau 240 × 150. Persentase dibulatkan ke bawah terhadap piksel terklasifikasi sehingga total bisa kurang dari 100. Jika kurang dari sepersepuluh bingkai terklasifikasi, gambar ditolak.

Leaf.Summary menggunakan AiProviders.CreateChatClient untuk konfigurasi OS atau OpenAIChatClient untuk isian manual. Kunci manual tetap di memori sesi. Penyedia hanya dipanggil setelah tombol kirim ditekan.
