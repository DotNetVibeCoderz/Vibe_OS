# Arsitektur DocTranslate

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Core/Segments.cs memisahkan teks dan bagian tetap. Penanda waktu SRT dan VTT, awalan Markdown sederhana, baris kosong, tag HTML dan blok kode berpagar tiga backtick dipertahankan. Batas awal segmen 900 karakter. Gunakan HTML tepercaya tanpa skrip atau style. Pengurai ini bukan parser HTML atau Markdown lengkap. Periksa tautan, karakter khusus dan format campuran.
