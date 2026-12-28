# Arsitektur SpeakEnglish

Program.cs menggunakan Buitenzorg.UI dan komponen di src/Shared/Assistant. Desk.cs menangani bahasa, tema, input, pratinjau dan navigasi halaman. Models.cs memilih LocalChatClient, AiProviders dengan Brankas OS atau OpenAIChatClient manual. Tidak ada pengalihan otomatis dari lokal ke awan. Kunci manual hanya berada di memori proses.

Core/Coach.cs memuat empat skenario, pertanyaan lanjutan, koreksi pola dan prompt awan. Core/Speech.cs mengubah PCM stereo 48 kHz ke WAV mono 16 kHz. Permintaan Azure memakai HTTPS tanpa pengalihan. Transkripsi dan evaluasi berjalan setelah satu rekaman selesai.

Dokumentasi Microsoft untuk [transkripsi dan evaluasi](https://learn.microsoft.com/en-us/azure/ai-services/speech-service/rest-speech-to-text-short) dan [sintesis suara](https://learn.microsoft.com/en-us/azure/ai-services/speech-service/rest-text-to-speech).
