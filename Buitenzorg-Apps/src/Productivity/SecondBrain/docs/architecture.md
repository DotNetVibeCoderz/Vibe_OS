# Arsitektur SecondBrain

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Core/Library.cs membuat indeks sementara TXT dan MD. Batas sesi 100 berkas, 64 KB per berkas, total 512 KB, 128 folder dan enam tingkat subfolder. Folder tersembunyi, aplikasi dan sistem dilewati. Peringkat memakai irisan istilah ternormalisasi dan padanan terkurasi, tanpa embedding. Hanya kueri, nama berkas dan kutipan terpilih yang diteruskan saat pengguna meminta jawaban awan.
