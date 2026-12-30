# Menguji perubahan 22-11-2026 di perangkat nyata

Semua di bawah ini baru diuji di QEMU. Ini daftar pendek yang butuh laptop dan
Raspberry Pi 4 sungguhan: jalankan, foto tiap langkah bertanda **foto**, lalu
kirim fotonya (plus `BOOTLOG.TXT` bila ada yang salah). Gerakkan mouse bila
idle cukup lama: screensaver mulai secara bawaan setelah 10 menit tanpa input.

## Laptop

**Menulis flash disk menghapus isinya, termasuk catatan yang tersimpan di
sana.** Di PowerShell sebagai Administrator, dari akar repositori (image di
`dist/` itulah yang diuji):

```powershell
.\scripts\flash-usb.ps1 -List
.\scripts\flash-usb.ps1 -DiskNumber N -Firmware uefi   # N dari daftar
```

Boot dari flash disk (UEFI), lalu buka Terminal.

| # | Lakukan | Yang diharapkan |
|---|---|---|
| 1 | Gerakkan touchpad / mouse begitu desktop tampil | Penunjuk ikut sejak gerakan pertama, tanpa lompat atau klik liar |
| 2 | Lihat desktop 10 detik tanpa menyentuh apa pun | Terminal, Welcome dan Tips padat, bukan bayangan tembus pandang (**foto**) |
| 3 | `gpu` | Ada baris `vsync: pipe A frame counter, N vblanks in 100 ms` dan baris terakhir `display: vsync from Intel pipe A frame counter at 60.000 Hz ...`. Bila tidak, baris `vsync:` menyebut sebabnya (**foto**) |
| 4 | Ketik dua baris di bawah tabel ini | `120 vsync: N ms`, N mendekati 2000 pada panel 60 Hz (**foto**) |
| 5 | `run crashme null`, tunggu selesai, lalu `crash last` | NullReferenceException tak tertangani, backtrace menyebut `Null3`, `Null2`, `Null1` (**foto**) |
| 6 | `run crashme throw`, lalu `crash last` | Backtrace menyebut `Throw2`, `Throw1` (**foto**) |
| 7 | `notify Tes halo`, lalu klik lonceng | Toast muncul, lalu action center memuatnya (**foto**) |
| 8 | Buka-tutup Kalkulator beberapa kali, klik ganda bilah judul | Buka / tutup mulus, tak ada sisa setengah gambar, jendela membesar dan tombolnya mengisi jendela; klik ganda lagi mengembalikannya (**foto** saat membesar) |
| 9 | Pengaturan > Tampilan > Ukuran teks 125 %, lihat keenam halaman | Tidak ada label terpotong, langsung di halaman Tampilan tanpa pindah halaman (**foto** halaman Tampilan) |
| 10 | Mulai > Permainan > DOOM | Ikonnya ada, game mulai, menerima tombol, dan berbunyi: efek + musik (Pi: jack dan HDMI; `dmesg pi-audio` menampilkan `DMA stream ok`) (**foto**) |
| 11 | `audio`, lalu Pengaturan > Suara: putar lagu di Musik, pindahkan **Keluaran** antara Speaker dan Headphone (dicolok), tekan **Coba mikrofon** dan bicara | Daftar menyebut speaker dan headphone; suara langsung pindah ke yang dipilih dan meter keluaran bergerak; meter masukan mengikuti suara Anda (**foto**) |
| 12 | Mulai > Matikan, tekan Esc; ulangi, tekan Enter | Esc membatalkan, Enter mematikan laptop |

```
echo 'let t = ticks(); let i = 0; while (i < 120) { vsync(); i = i + 1; } print("120 vsync: " + (ticks() - t) + " ms");' > /disk/V.JS
run /disk/V.JS
```

### Baru 24-12-2026: GPU, suara, bahasa

Tulis dulu image yang baru (dibangun 24-12-2026 atau sesudahnya): image
sebelumnya bisa membeku saat audio USB terpasang dan desktop sibuk.

| # | Lakukan | Yang diharapkan |
|---|---|---|
| 13 | `gfx3d` | Baris `backend native: ... (aktif)` dengan nama GPU Intel (**foto**). Bila `(mati)` atau barisnya tidak ada, ketik `dmesg gfx3d` untuk sebabnya |
| 14 | `run mtaman --ukur`, tunggu sampai selesai | 20 baris: waktu CPU, waktu GPU, dan `beda N.N%`. Baris terakhir `ukur gambar: 20 dari 20 sama dengan CPU` (**foto** semua baris). `GAMBAR SALAH` di satu baris berarti GPU menggambar adegan itu keliru; `tidak ada GPU` berarti jalur Intel tidak ditawarkan |
| 15 | Langkah 11 di atas, dengan lagu tetap berputar selama Anda berpindah halaman | Suara tidak putus, desktop tetap menjawab |
| 16 | `langbench`, tunggu notifikasinya, jalankan sekali lagi, lalu `langbench hasil` | Tabel waktu dan memori tiap bahasa. Putaran kedua yang dipakai: yang pertama ikut memuat runtime (**foto**; juga tersimpan di `/disk/LANGBENCH.TXT`) |

Hasil di laptop (26-12-2026): 13 dan 16 baik. Di 14 gambarnya benar, tetapi
waktu CPU dan GPU sama persis: Skia ternyata tetap digambar CPU. Penyebabnya
dicari dengan langkah 20 di bawah.

### Baru 26-12-2026: touchpad, terminal, GPU

| # | Lakukan | Yang diharapkan |
|---|---|---|
| 17 | `touchpad` di Terminal | Baris pertama menyebut touchpad-nya (HID lewat I2C). Bila tertulis `tidak ada touchpad presisi`, ketik `dmesg i2c` (**foto** keduanya). Bila penunjuk kacau atau diam: `touchpad off`, lalu `restart` -- kembali menjadi mouse biasa |
| 18 | Dengan dua jari: geser naik-turun di Peramban dan Terminal, cubit di Gambar dan Terminal, ketuk untuk menu klik kanan; tiga jari ke kiri / kanan | Isi bergulir mengikuti jari, gambar dan huruf membesar / mengecil, menu terbuka, ruang kerja berpindah. Arah gulir dan laju diatur di Pengaturan > Perangkat |
| 19 | Ubah ukuran jendela Terminal dengan menyeret tepinya, juga saat sebuah program berjalan; pasang **Etalase Spectre** dari Pasar lalu jalankan; `terminal tema Dracula` | Teks menata diri dan mengisi jendela; tabel, grafik, menu dan emoji tergambar utuh (**foto**) |
| 20 | `run mtaman --ukur`, tunggu sampai selesai | Di bawah tabel kini ada baris `ukur GPU: ...`: berapa kali GPU menggambar, dan bila ada, panggilan yang ditolak beserta sebabnya (**foto** baris-baris terakhir) |

### Baru 28-12-2026: Printer USB (Canon PIXMA E410) & Upgrade Pasar

| # | Lakukan | Yang diharapkan |
|---|---|---|
| 21 | Colokkan **Canon PIXMA E410** (atau printer USB Printer Class lainnya) ke port USB, lalu jalankan `lsusb` dan `printer` | Muncul notifikasi "Printer USB terhubung"; `printer` menampilkan `Canon PIXMA E410 (04A9:181E)`, driver `Canon PIXMA (IVEC/BJRaster3)`, IEEE 1284 Device ID, dan status `Siap mencetak` (**foto**) |
| 22 | Isi kertas HVS A4, buka **Pengaturan > Printer** (atau jalankan `print test` / `print test --mono`), lalu klik **Cetak halaman uji** | Printer menarik kertas A4 dan mencetak halaman uji 300 DPI Buitenzorg OS lengkap dengan teks, tanda sudut A4, kotak warna CMYK/RGB, dan gradasi abu-abu (**foto** hasil cetakan) |
| 23 | Jalankan `print /disk/README.TXT` atau cetak `.png`/`.bmp` lewat Pengaturan > Printer > **Cetak berkas** | Hasil cetakan A4 300 DPI rapi; mencabut kabel USB memunculkan notifikasi "Printer USB dilepas" tanpa membuat desktop macet |
| 24 | Sambungkan Wi-Fi, buka **Pasar**, lalu cek katalog, tombol **Segarkan**, dan tab **Gudang** | Pasar otomatis tersambung ke repo resmi di latar belakang dan memuat 48 paket (resmi + `Buitenzorg-Apps`); tambah/hapus repo tambahan bekerja di tab **Gudang** (**foto**) |
| 25 | Di laptop dengan webcam internal USB atau webcam USB UVC eksternal, jalankan `camera` dan `camera modes` | Menampilkan nama webcam, `VID:PID`, versi UVC, serta daftar resolusi MJPEG/YUY2; colok hot-plug memunculkan notifikasi "Kamera USB terhubung" (**foto**) |
| 26 | Buka **Mulai > Multimedia > Kamera** (`run mkamera`) atau jalankan `camera snap`; klik **Ambil Foto**, lalu tutup jendela | Pratinjau video tampil mulus, **Ambil Foto** menyimpan `/disk/FOTO/FOTO001.JPG` atau `.BMP`, dan menutup jendela langsung mematikan LED kamera (**foto**) |

Bila alatnya ada: gamepad USB di salah satu permainan Managed Apps; headset
USB (langkah 11 dengan keluaran **Audio USB**); disk NTFS, HFS+ atau APFS lewat
USB lalu `mount` dan `ls /usb0`. Disk APFS dan HFS+ hanya dibaca. NTFS lewat USB
bisa ditulis, jadi pakai disk yang isinya punya cadangan.

Setelan resolusi tidak ada di daftar: ia hanya bekerja di std VGA QEMU /
Bochs. Laptop memakai resolusi pilihan firmware-nya.

## Raspberry Pi 4

`bz pi update` hanya mengganti kernel, sedangkan langkah 5, 6 dan 9 juga butuh
berkas baru di kartu. Pilih salah satu:

**A. Tulis seluruh kartu (paling mudah; menghapus akun, setelan dan berkas di sana):**

```powershell
.\scripts\flash-usb.ps1 -List
.\scripts\flash-usb.ps1 -Image dist\buitenzorg-rpi4.img
```

**B. Lewat jaringan, isi kartu tetap** (hanya bila kartu sudah berisi image
22-11-2026). Di Pi ketik `deploy on 1234`, lalu di PC:

```powershell
dotnet run --project sdk\bz -- device connect ALAMAT_PI 1234
dotnet run --project sdk\bz -- push userland\hello-csharp\arm64\crashme.elf /disk/CRASHME.ELF
dotnet run --project sdk\bz -- push userland\clr-apps\dist\MSETTING.DLL /disk/MSETTING.DLL
dotnet run --project sdk\bz -- pi update dist\kernel8.img --expect "first desktop frame on screen"
```

Kemudian ulangi langkah 1, 2, 5, 6, 7, 8, 9 dan 11 dari tabel laptop. Bedanya:

- `gpu` melaporkan `virtual 60 Hz clock`: Pi tidak punya sumber vblank.
- Image Pi yang dibangun sebelum 24-11-2026 tidak membawa DOOM, jadi kartunya
  menjawab dengan notifikasi bahwa game itu tidak ada di media ini. Image yang
  lebih baru membawanya (lihat docs/c-programs.id.md).
- Matikan menghentikan papan; LED merah tetap menyala.
