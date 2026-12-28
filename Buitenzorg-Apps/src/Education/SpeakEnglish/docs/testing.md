# Pengujian SpeakEnglish

29 Desember 2026. PC .NET 10 dan QEMU Buitenzorg OS x86-64 (2 CPU, 1024 MiB) menghasilkan 18 checks, 0 failed. Log mencatat MILESTONE: SPEAKENGLISH OK.

Uji koreksi, batas kata, pergantian giliran, konversi PCM, SSML, respons skor, masukan rusak, tampilan ulasan dan model lokal. QEMU menjalankan model dari disk. Di PC pengujian lokal memakai simulasi OS.

Di luar self-test, PC memanggil Azure Speech dengan kalimat contoh sintetis. TTS menghasilkan PCM 16 kHz, STT mengembalikan teks dan skor pelafalan. Uji penyedia melalui simulasi brankas PC dan DeepSeek berhasil mengoreksi satu kalimat sintetis. Percobaan Anthropic menghasilkan HTTP 400. Tidak ada kunci di paket.

Belum diuji dengan mikrofon atau speaker fisik, percakapan streaming, maupun penyedia awan dari QEMU. Hasil CEFR dari model belum divalidasi secara pedagogis.

[01-main-id](screenshot/01-main-id.png) · [02-action-id](screenshot/02-action-id.png) · [03-main-en](screenshot/03-main-en.png) · [04-action-en](screenshot/04-action-en.png)
