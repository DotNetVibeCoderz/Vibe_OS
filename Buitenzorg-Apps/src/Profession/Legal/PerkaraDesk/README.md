# PerkaraDesk 1.0.0

Aplikasi orisinal untuk mencatat agenda perkara. Komponen antarmuka berasal dari KitchenCosting dan penulis SQLite dari GudangWMS. Gunakan data latihan. Salinan dokumen dan database disimpan tanpa enkripsi aplikasi.

![Tangkapan layar](docs/screenshot/01-perkara-id.png)

## Cara menggunakan

1. Pilih **+ Perkara**, ganti nomor dan keterangan, lalu masukkan tanggal sidang, banding atau kasasi dalam format YYYY-MM-DD. Tanda - berarti belum dijadwalkan. Tekan Enter lalu **Simpan** sebelum berpindah perkara.
2. Lihat hitung mundur pada perkara aktif. Verifikasi tanggal sendiri. Aplikasi tidak menghitung tenggat menurut aturan pengadilan dan tidak memberi notifikasi saat ditutup.
3. Pada tab **Bukti**, isi label dan jalur file PDF, JPG, PNG atau TXT hingga 4 MiB, lalu pilih **Salin bukti**. Akses salinan dari folder aplikasi melalui pengelola berkas OS.
4. Buka **Draf**, masukkan dua nama pihak, hasil pekerjaan dan target penyerahan. Ekspor TXT untuk ditinjau. Templat singkat berbahasa Indonesia memerlukan peninjauan sebelum digunakan.

## Pengembangan

Jalankan dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya.

    dotnet run --project src/Profession/Legal/PerkaraDesk -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Profession/Legal/PerkaraDesk/README.md)
