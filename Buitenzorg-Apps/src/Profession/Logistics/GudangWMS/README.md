# GudangWMS 1.0.0

Aplikasi logistik orisinal untuk Buitenzorg OS, dengan komponen tema, bahasa dan SQLite yang diadaptasi dari ApotekDesk. Versi ini memakai katalog contoh tetap berisi 12 barang. Gunakan satu jendela pada satu waktu.

![Peta rak](docs/screenshot/01-rak-id.png)

## Penggunaan

1. Pilih rak atau masukkan barcode 88001–88012 diikuti Enter. Pemindai USB harus mengirim angka seperti papan ketik.
2. Untuk kamera USB UVC, posisikan label Code 39 mendatar, tegak, dengan margin putih. Tekan **Kamera** dan periksa rak terpilih. Gambar diproses lokal tanpa disimpan.
3. Atur jumlah dengan tombol ±1 atau ±10. **Barang masuk** menambah stok dan **Barang keluar** mengurangi stok. **Opname** langsung mengganti saldo dengan jumlah fisik, termasuk nol.
4. Rak jingga mencapai atau melewati batas minimum ke bawah. Buka **Mutasi** untuk melihat perubahan dan saldo terbaru. Gunakan tombol ID/EN untuk mengganti bahasa.

## Pengembangan

Dari folder Buitenzorg-Apps dengan SDK .NET 10 dan checkout Buitenzorg di sebelahnya, jalankan:

```powershell
dotnet run --project src/Profession/Logistics/GudangWMS -c Release -- --selftest
```

Lihat [arsitektur](docs/architecture.md), [hasil uji](docs/testing.md) dan [paket](../../../../packages/Profession/Logistics/GudangWMS/README.md).
