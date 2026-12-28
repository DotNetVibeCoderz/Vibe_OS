# Verifikasi BoreholeLog

28 Desember 2026. PC .NET 10 Release dan QEMU x86-64 (2 CPU, RAM 1024 MiB) menghasilkan **12 checks, 0 failed**. RustCLR menampilkan MILESTONE: BOREHOLELOG OK dan keluar dengan kode 0.

Pengujian mencakup batas inklusif, pembobotan, volume, interval kosong, angka desimal, batas kadar, SQLite, CSV dan tiga tab. Di QEMU data contoh menghasilkan 17, 16 dan 15 m pada kadar batas 1%. Verifikasi SQL independen menemukan rata-rata 16 m dengan kadar 1,88125%. Volume model 192000 m³. PRAGMA integrity_check menghasilkan ok. Ekspor berisi kepala kolom dan 15 interval.

## Galeri QEMU

[01-penampang-id](screenshot/01-penampang-id.png) · [02-log-id](screenshot/02-log-id.png) · [03-section-en](screenshot/03-section-en.png) · [04-estimate-en](screenshot/04-estimate-en.png)
