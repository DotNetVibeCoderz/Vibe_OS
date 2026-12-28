# Pengujian PaperDigest

29 Desember 2026. PC .NET 10 dan QEMU Buitenzorg OS x86-64 (2 CPU, 1024 MiB) menghasilkan 18 checks, 0 failed. Log mencatat MILESTONE: PAPERDIGEST OK.

Uji PDF biasa dan terkompresi dua halaman, metadata, Markdown, empat bagian ringkasan, pencarian tanpa hasil, format BibTeX/APA, tahun kosong serta generasi lokal. Uji interaktif memakai naskah contoh di QEMU dan ekspor BibTeX. Belum diuji pada PDF hasil pindai, tata letak rumit atau sesi awan di QEMU.

[01-main-id](screenshot/01-main-id.png) · [02-action-id](screenshot/02-action-id.png) · [03-main-en](screenshot/03-main-en.png) · [04-action-en](screenshot/04-action-en.png)
