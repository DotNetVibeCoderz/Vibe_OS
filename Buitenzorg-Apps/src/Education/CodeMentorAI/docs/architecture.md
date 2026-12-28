# Arsitektur CodeMentorAI

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Core/Review.cs mengelompokkan baris dan memperkirakan orde waktu menggunakan kedalaman kurung atau indentasi. Perulangan terpisah tidak dihitung sebagai perulangan bersarang. Analisis mengasumsikan iterasi linear dengan operasi konstan kecuali pola pembagian atau penggandaan tertentu. Ini heuristik untuk latihan sederhana. Fungsi, rekursi, komentar multibaris, literal dan loop dalam satu baris dapat menghasilkan estimasi keliru. Kode tidak dieksekusi.

Pemeriksaan lokal menyorot contoh batas indeks, pembagian nol, unwrap dan kurung tidak seimbang. Model lokal menerima hingga 90 karakter pertama, sedangkan permintaan awan menyertakan seluruh potongan.
