# Nama berkas panjang (VFAT)

*English: [long-file-names.md](long-file-names.md)*

Sejak 2026-12-15, setiap volume FAT yang dipasang Buitenzorg (`/disk`, `/ram`,
flashdisk USB, kartu SD Pi) menerima **nama berkas panjang**: sampai 255
karakter per nama, boleh berisi spasi, beberapa titik, huruf besar-kecil
campuran, dan huruf Unicode apa pun. Folder boleh bersarang sedalam yang
dimuat sebuah path (1024 byte).

```sh
mkdir "/disk/Proyek Saya"
echo halo > "/disk/Proyek Saya/Catatan Harian Pertama.txt"
ls "/disk/Proyek Saya"
cat "/disk/proyek saya/catatan harian pertama.TXT"   # huruf besar-kecil tidak berpengaruh
```

![Nama panjang di Terminal, pada disk yang juga ditulisi alat bergaya Windows](img/long-names-terminal.png)

## Cara penyimpanannya

Formatnya sama dengan yang dipakai Windows, Linux, macOS, dan kamera (VFAT),
jadi flashdisk atau kartu SD bisa berpindah antara Buitenzorg dan sistem lain
tanpa namanya berubah.

- **Slot nama panjang.** Nama yang tidak muat format 8.3 mendapat
  deretan slot nama panjang di depan entrinya: 13 karakter UTF-16 per slot,
  masing-masing membawa checksum nama pendeknya.
- **Nama pendek.** Entrinya sendiri mendapat nama pendek buatan, seperti yang
  dibuat Windows: `Catatan Harian Pertama.txt` menjadi `CATATA~1.TXT`, dan
  berikutnya `CATATA~2.TXT`. Program lama yang hanya mengenal 8.3 masih bisa
  membuka berkas lewat nama itu.
- **Nama 8.3 tetap seperti dulu.** Nama yang muat format 8.3 (`batang.txt`,
  `BATANG.TXT`) disimpan sebagai satu entri pendek dan didaftar dalam huruf
  besar. Ini berlaku juga jika alat lain menandainya huruf kecil, lewat bit NT
  atau lewat nama panjang yang hanya beda huruf besar-kecil; berkas bawaan
  image boot membawa nama panjang seperti itu. Ini perilaku `shortname=win95`
  di Linux, dan membuat program yang menyaring daftar berkas dengan `.ELF`,
  `.TTF`, atau `.BMP` tetap jalan.
- **Pencocokan tidak peka huruf besar-kecil.** Nama dibandingkan setelah
  diubah ke huruf kecil Unicode, dan path boleh memakai nama panjang maupun
  nama pendek.
- **Tidak boleh ada dalam nama:** karakter kontrol, `" * / : < > ? \ |`, serta
  titik atau spasi di akhir nama. Aturannya sama dengan Windows.

Membuat, mengganti nama, memindah, dan menghapus tetap satu transaksi jurnal
(`JOURNAL.SYS`), termasuk slot nama panjangnya. Ganti nama yang hanya mengubah
huruf besar-kecil (`MiXeD CaSe.TxT` menjadi `mixed case.txt`) ditulis ulang.

## Untuk program

| Bagian | Perubahan |
|---|---|
| Setiap syscall path | Path berupa **UTF-8**, paling panjang `PATH_MAX` = 1024 byte. Sebelumnya batasnya 255 byte, dibaca sebagai Latin-1. |
| **`FS_LIST_LONG` (81)** | Mendaftar isi folder dengan nama utuh (lihat [abi.id.md](abi.id.md)). `FS_LIST` tetap memakai nama 23 byte untuk program lama. |
| App managed (RustCLR) | `System.IO.Directory/File` dan `Buitenzorg.App.Files` melihat nama panjang. clrhost memakai `FS_LIST_LONG` dan kembali ke `FS_LIST` pada kernel lama. `Files.IsValidName` mengikuti aturan di atas. |
| Shell | Kata dalam tanda kutip tetap utuh dengan spasinya di setiap perintah, termasuk perintah satu baris lama (`ls`, `cat`, `rm`, ...). |
| App Berkas, Studio | Berkas dan folder baru boleh bernama panjang. |

Sejak 2026-12-16 aturan 8.3 yang tersisa juga sudah hilang:

- **Arsip paket** (`.bzpkg`) boleh berisi nama panjang.
- **Skrip `$PATH`** boleh bernama panjang (`backup-harian.sh`, dipanggil
  `backup-harian`).
- **Folder data paket** sekarang `/disk/APPDATA/<nama paket>`. Folder lama
  8 huruf tetap boleh ditulis, jadi data yang sudah disimpan di sana tetap
  milik paket itu.
- **clrhost** memuat assembly rujukan dari `<dir>/<Nama.Assembly>.dll` lebih
  dulu, lalu pemetaan `ASMMAP.TXT`, lalu nama 8.3 bawaan image.

## Pengujian

- **`MILESTONE: LONG NAMES OK`** berjalan di boot self-test setiap kernel (x86
  di `/ram`, ARM64 dan RISC-V di `/disk`). Cakupannya:
  - nama dengan spasi, titik, huruf campuran, Latin-1, dan Arab;
  - nama 8.3 berhuruf kecil, disimpan dan didaftar sebagai `README.TXT`;
  - nama 255 karakter; nama 256 karakter dan nama tidak sah ditolak;
  - nama pendek `~1`/`~2`, serta pencarian dengan huruf berbeda atau lewat
    nama pendek;
  - menimpa berkas, ganti nama hanya huruf besar-kecil, memindah, mengganti
    nama folder, dan path yang dalam;
  - menghapus semuanya, lalu memakai ulang slot yang sudah kosong.
- **Interoperabilitas** diperiksa dua arah dengan crate `fatfs` yang
  independen. Berkas bernama panjang di folder bernama panjang yang ditulis
  `fatfs` didaftar dan dibaca kernel. Folder dan berkas tulisan kernel dibaca
  balik oleh `fatfs` lengkap dengan nama panjangnya dan `CATATA~1.TXT`.

*Buitenzorg OS dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*
