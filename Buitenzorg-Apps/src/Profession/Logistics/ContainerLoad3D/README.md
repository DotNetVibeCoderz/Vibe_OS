# ContainerLoad3D 1.0.0

Simulator logistik orisinal untuk Buitenzorg OS. Menggunakan tema dan pilihan bahasa dari GudangWMS. Seluruh data berada di memori dan kembali ke contoh awal setelah ditutup.

![Kontainer 20 kaki](docs/screenshot/01-kontainer-id.png)

## Panduan

1. Pilih kontainer 20 kaki, 40 kaki, atau truk. Pilih kelompok A, B, atau C di daftar boks.
2. Klik nilai untuk memasukkan panjang, lebar, tinggi (1–1500 cm), berat per boks (1–25000 kg), atau jumlah (0–60). Tekan Enter atau OK. Esc membatalkan perubahan. Gunakan jumlah nol untuk menonaktifkan kelompok.
3. Bandingkan jumlah termuat dengan permintaan. Persentase menunjukkan volume terisi pada langkah aktif. Nilai tidak termuat mengacu pada hasil akhir.
4. Tekan tombol panah kiri dan kanan untuk berpindah langkah. Koordinat X, Y, Z dalam cm diukur dari sudut lantai depan pada sumbu panjang, lebar, dan tinggi. Lihat ukuran aktual untuk mengetahui orientasi.

**Untuk simulasi edukasi saja.** Nilai F/R hanya menunjukkan reaksi statis muatan pada dua tumpuan contoh. Model mengabaikan bobot kendaraan, kekuatan kemasan, pengikatan, dinamika dan batas sumbu aktual. Hasil tidak menentukan kelayakan angkut.

## Pengembangan

Jalankan dari Buitenzorg-Apps dengan SDK .NET 10 dan proyek Buitenzorg di direktori sebelah.

```powershell
dotnet run --project src/Profession/Logistics/ContainerLoad3D -c Release -- --selftest
```

[Algoritma](docs/architecture.md) · [Verifikasi dan galeri](docs/testing.md) · [Paket](../../../../packages/Profession/Logistics/ContainerLoad3D/README.md)
