# Arsitektur TeleprompterPro

Core/Script.cs memisahkan segmen dan membungkus teks mengikuti lebar tampilan. UI/Studio.cs menyimpan bitmap baris yang terlihat dan membalik sumbu horizontal dalam mode cermin. Timer 16 ms menggerakkan posisi berdasarkan waktu berlalu. Penghitung durasi aktif dibagi per segmen dan dijeda saat membuka tab lain. Tombol F menyembunyikan kontrol. Aplikasi mencatat jumlah frame dan milidetik di log saat pemutaran dijeda setelah minimal satu detik.
