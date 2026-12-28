# Arsitektur ResumeCraft

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Analisis lokal mengabaikan kapitalisasi, tanda baca umum dan beberapa kata sambung. Skor dihitung dari jumlah istilah persyaratan yang juga muncul dalam CV. Petunjuk lokal memeriksa keberadaan angka. Surat lokal memakai seluruh teks profil sehingga sebaiknya diisi ringkasan singkat. Mode awan menerima posisi, lowongan dan CV untuk menyusun saran dan surat.
