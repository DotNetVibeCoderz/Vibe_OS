# Pengujian NowPlaying

29 Desember 2026. PC .NET 10 dan QEMU Buitenzorg OS x86-64 (2 CPU, 1024 MiB) menghasilkan 10 checks, 0 failed. Log mencatat MILESTONE: NOWPLAYING OK.

Uji filter, muat WAV hening, durasi, putar, jeda, spektrum hening dan impuls. Render ulang dengan bitmap sampul. Di QEMU, mode simulasi memutar WAV derau uji 14 detik dan menampilkan ikon PNG. Periksa indikator posisi, jeda serta spektrum. Keluaran speaker fisik dan codec terkompresi belum diuji.

[01-main-id](screenshot/01-main-id.png) · [02-action-id](screenshot/02-action-id.png) · [03-main-en](screenshot/03-main-en.png) · [04-action-en](screenshot/04-action-en.png)
