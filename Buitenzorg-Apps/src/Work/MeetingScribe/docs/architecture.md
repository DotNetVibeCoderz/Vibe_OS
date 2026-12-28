# Arsitektur MeetingScribe

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Core/Minutes.cs mengubah audio ke WAV 16 kHz mono. Core/Speech.cs ditautkan dari SpeakEnglish untuk transkripsi Azure en-US. Pemrosesan keputusan dan tugas lokal menyalin kalimat berdasarkan penanda bahasa Indonesia dan Inggris, termasuk nama dan tenggat bila tertulis. GGUF melakukan eksperimen pelengkapan. Layanan awan teks menerima transkrip saat dipilih. Ringkasan AI bisa disalin dari layar ulasan. Ekspor Markdown memakai aturan lokal.
