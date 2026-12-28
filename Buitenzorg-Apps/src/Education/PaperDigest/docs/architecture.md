# Arsitektur PaperDigest

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Core/Paper.cs memakai PdfReader dari aplikasi bawaan MBaca melalui tautan sumber di csproj. Parser menangani aliran teks biasa dan FlateDecode. PDF pindai tanpa teks memerlukan OCR terpisah. Ringkasan ekstraktif memakai label bagian. Pemeringkatan bukti menghitung kata kunci yang cocok dalam setiap penggalan dan melampirkan nomor halaman. Judul yang tidak dikenali dilaporkan kosong. Contoh bawaan fiktif.
