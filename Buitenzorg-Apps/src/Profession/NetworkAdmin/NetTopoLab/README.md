# NetTopoLab 1.0.0

Laboratorium jaringan orisinal dengan kerangka UI dari KitchenCosting. Model tiga zona berjalan sepenuhnya luring dan kembali ke data contoh setiap kali dibuka.

![Tangkapan layar](docs/screenshot/01-topologi-id.png)

## Cara menggunakan

1. Pilih IPv4 atau IPv6 untuk memuat contoh. Klik CIDR dan ketik alamat beserta panjang prefiks. Tekan Enter. Kolom Awal dan Akhir menunjukkan batas blok.
2. Isi permintaan tiap zona dengan 1–1000000 alamat. Jika ruang kurang, ubah jumlah atau ukuran blok.
3. Pada tab Topologi, beri ID VLAN berbeda dalam rentang 1–4094. Klik tombol untuk mengubah keadaan tautan, router atau isolasi tamu.
4. Pilih zona sumber dan tujuan di tab Rute untuk meninjau hasil simulasi. Tidak ada pengukuran ping, DNS, atau TCP langsung.

## Pengembangan

Jalankan dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya.

    dotnet run --project src/Profession/NetworkAdmin/NetTopoLab -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Profession/NetworkAdmin/NetTopoLab/README.md)
