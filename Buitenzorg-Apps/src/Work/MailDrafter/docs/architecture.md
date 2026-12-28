# Arsitektur MailDrafter

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Program.cs merakit draf dari enam kolom dan templat dua bahasa. Pemilihan nada mengubah pembuka dan penutup. Pengaturan sesi memisahkan isian pengguna dari contoh. Mode GGUF hanya memakai penerima dan topik sebagai awalan. Mode awan menyertakan seluruh draf.
