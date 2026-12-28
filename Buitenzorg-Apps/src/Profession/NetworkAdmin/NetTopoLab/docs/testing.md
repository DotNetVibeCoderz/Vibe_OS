# Verifikasi NetTopoLab

28 Desember 2026. PC .NET 10 Release dan QEMU x86-64 (2 CPU, RAM 1024 MiB) menghasilkan **13 checks, 0 failed**. RustCLR menampilkan MILESTONE: NETTOPOLAB OK dan keluar dengan kode 0.

Pemeriksaan mencakup batas blok IPv4, alamat tunggal, IPv6, alokasi terurut, kapasitas kurang, isolasi, tautan, router dan tiga tab. Tampilan QEMU menunjukkan contoh 192.0.2.0/24 terbagi menjadi /26, /27 dan /28 untuk tiga permintaan. Contoh IPv6 menampilkan blok /122, /123 dan /124.

## Galeri QEMU

[01-topologi-id](screenshot/01-topologi-id.png) · [02-cidr-id](screenshot/02-cidr-id.png) · [03-routes-en](screenshot/03-routes-en.png) · [04-ipv6-en](screenshot/04-ipv6-en.png)
