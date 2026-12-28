# Arsitektur ScanBusinessCard

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs menyediakan pengaturan penyedia. Jalur visual memakai ScanImage.Remote untuk permintaan multimodal. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

src/Shared/Scan membaca gambar lewat Picture atau Camera dan membatasi sisi terpanjang menjadi 1024 piksel. OCR lokal memilah baris dan kolom piksel gelap lalu mencocokkan bentuk karakter dengan templat 5x7 yang diadaptasi dari PlateGate. Pemindaian lokal tidak memerlukan GGUF. Mode visual memakai MImage.ImageEncoder untuk membuat PNG dan mengirimkannya ke endpoint chat multimodal yang dipilih. Di mode Brankas OS, gunakan profil jenis openai. Balasan diperlakukan sebagai teks biasa untuk ditinjau.

Data prospek disimpan sebagai SQLite di /disk/APPDATA/SCANBUSINESSCARD/LEADS.DB menggunakan penulis SQLite GudangWMS. Maksimum 200 kontak dengan enam baris per tabel. Data lokal dan berkas ekspor berupa teks yang dapat dibaca, tanpa enkripsi aplikasi.
