# Verifikasi PerkaraDesk

28 Desember 2026. PC .NET 10 Release dan QEMU x86-64 (2 CPU, RAM 1024 MiB) menghasilkan **11 checks, 0 failed**. RustCLR menampilkan MILESTONE: PERKARADESK OK dan keluar dengan kode 0.

Uji otomatis mencakup tanggal kabisat, tanggal lampau, hari ini, nomor ganda, tanggal tidak valid, salinan terpisah, pemuatan ulang, ekspor berurutan dan tiga tab. Di QEMU, DEMO-1 menampilkan 3 dan 15 hari tersisa. Setelah buka ulang, D001.TXT disalin sebagai E0001.TXT. Kedua berkas berukuran 272 byte dengan SHA-256 identik. SQLite di PC menghasilkan ok pada PRAGMA integrity_check.

## Galeri QEMU

[01-perkara-id](screenshot/01-perkara-id.png) · [02-draf-id](screenshot/02-draf-id.png) · [03-cases-en](screenshot/03-cases-en.png) · [04-evidence-en](screenshot/04-evidence-en.png)
