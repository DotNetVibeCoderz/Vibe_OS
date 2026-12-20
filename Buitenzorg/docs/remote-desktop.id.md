# Remote desktop, layanan, dan aplikasi saat mulai

Layar Buitenzorg bisa dibuka dari komputer lain lewat **VNC** atau **RDP**
(Remote Desktop). Setiap layanan jaringan dan setiap antarmuka I/O bisa
dinyalakan atau dimatikan, dari **Pengaturan > Layanan** atau dari terminal.
Anda juga bisa memilih **aplikasi yang berjalan setelah masuk desktop**.
Semua ini tidak memperlambat boot: server dan aplikasi saat mulai baru
berjalan setelah frame desktop pertama tampil.

## Remote desktop

Kedua server berjalan dalam satu proses sistem ring 3, `remote`
(`CLRHOST.ELF --remote vnc=PORT rdp=PORT`). Kernel memulainya 2,5 detik
setelah frame desktop pertama, dan hanya jika salah satu server dinyalakan.
Proses ini membaca layar dan mengirim masukan lewat syscall khusus sistem
`SCREEN_OP` (83). Compositor hanya menyalin frame untuknya selama ada server
yang meminta dalam 5 detik terakhir, jadi desktop yang tidak ditonton tidak
menambah beban. Notifikasi muncul saat ada yang tersambung.

### VNC

```
vnc password "sandi-rahasia"   # disimpan di brankas rahasia (remote/vnc)
vnc on                         # port 5900 (ubah dengan: vnc port N)
```

- RFB 3.8, juga 3.3 dan 3.7. Hanya autentikasi VNC: protokolnya memakai 8
  karakter pertama sandi. VNC tidak mau menyala sebelum sandi diatur.
- Encoding raw dalam format piksel 32, 16, atau 8 bit, sesuai pilihan viewer.
  Pseudo-encoding DesktopSize dan Cursor didukung.
- Sandi yang salah menunggu 500 ms, lalu server menutup sambungan.
- **VNC tidak terenkripsi.** Pakai di jaringan yang Anda percaya. Server SSH
  Buitenzorg belum punya port forwarding, jadi untuk sekarang terowongan SSH
  belum bisa dipakai.

### RDP

```
rdp on                         # port 3389
```

- Hanya TLS (PROTOCOL_SSL). Sertifikatnya self-signed P-256 (CN=Buitenzorg
  OS), dibuat saat RDP pertama kali dinyalakan dan disimpan di brankas
  (`remote/rdp-tls`). Awalan SHA-256-nya tercatat di log
  (`[remote] RDP certificate SHA-256 starts ...`), jadi Anda bisa
  mencocokkannya dengan yang ditampilkan klien.
- **Tanpa NLA (CredSSP).** Anda masuk dengan akun Buitenzorg. Klien
  mengirim nama dan sandi di dalam sesi TLS, dan server memeriksanya seperti
  layar login. Klien yang mewajibkan NLA harus diatur agar tidak memakainya:
  - FreeRDP: `xfreerdp /v:PERANGKAT /u:administrator /p:SANDI /sec:tls /cert:ignore`
  - `mstsc` Windows: simpan kredensial di berkas `.rdp` atau di Credential
    Manager (`cmdkey /generic:TERMSRV/PERANGKAT /user:administrator /pass:...`),
    lalu tambahkan `enablecredsspsupport:i:0` ke berkas `.rdp`.
- Pembaruan layar dikirim sebagai bitmap fast-path tanpa kompresi, dalam
  ubin 64x32, dan hanya ubin yang berubah. Masukan berupa kode scan
  keyboard, event Unicode, atau event mouse (termasuk roda).
- Belum ada: clipboard, audio, pengalihan drive atau printer, mengubah ukuran
  sesi, kompresi bitmap.

![Desktop Buitenzorg di klien RDP luar aardwolf, dengan notifikasi "ada yang tersambung"](img/remote-rdp-client.png)

### Terminal

```
remote                  # status kedua server
vnc on|off|status|port N|password "..."
rdp on|off|status|port N
```

Pengaturan disimpan di `/disk/REMOTE.CFG`. Sandi dan kunci tidak pernah
disimpan di sana; keduanya ada di brankas terenkripsi.

## Layanan

```
layanan                 # semua layanan dan statusnya (juga: services)
layanan on ssh          # ssh, vnc, rdp, deploy, firewall
layanan off rdp
```

Pengaturan > Layanan menampilkan lima sakelar yang sama. Setiap sakelar
berlaku saat itu juga dan diingat untuk boot berikutnya.

![Pengaturan > Layanan](img/settings-services.png)

## Antarmuka I/O

```
antarmuka               # daftar (juga: iface)
antarmuka off mikrofon
antarmuka on usb-disk
```

| Antarmuka | Jika mati |
|---|---|
| `jaringan` | semua frame dari dan ke kartu jaringan dibuang (loopback ke mesin ini tetap jalan) |
| `wifi` | adaptor Wi-Fi tidak menyambung ke jaringan saat mulai, dan frame-nya dibuang |
| `speaker` | aplikasi mendapat "ditolak" saat memutar suara |
| `mikrofon` | rekaman ditolak |
| `usb-disk` | disk USB tidak dipasang; yang sudah terpasang dilepas |
| `serial` | masukan dari konsol serial diabaikan |

Statusnya disimpan di `/disk/IO.CFG`. Antarmuka yang mati ditolak di titik
masuknya ke sistem, jadi aplikasi tidak bisa mengakalinya.

## Aplikasi saat mulai

```
startup                 # daftar (juga: mulai)
startup add mcalc
startup remove mcalc
```

Atau centang **Jalankan setelah masuk desktop** pada sebuah aplikasi di
Pengaturan > Aplikasi. Halaman itu berisi paket yang terpasang; aplikasi sistem
seperti Kalkulator (`mcalc`) ditambahkan dengan `startup add`. Aplikasi dijalankan berurutan dengan jeda 800 ms,
mulai 2,5 detik setelah frame desktop pertama (paling banyak 12). Daftarnya
disimpan di `/disk/STARTUP.CFG`. Pada boot self-test tidak ada yang
dijalankan.

![Halaman Aplikasi dengan kotak saat mulai](img/settings-startup.png)

## Mengapa boot tetap cepat

Boot normal hanya mengerjakan yang dibutuhkan frame pertama. Sisanya
menunggu sampai frame pertama tampil:

- `boot_background` mengurus USB, jaringan, suara, dan wallpaper;
- `startup::tick` di loop desktop mengurus server remote dan aplikasi saat
  mulai.

Membaca tiga berkas konfigurasi kecil itu masing-masing hanya butuh satu
pencarian FAT. Periksa dengan langkah smoke `[fastboot]` (frame pertama harus
tampil dalam 8000 ms sejak kernel mulai) atau baris log
`[boot] first desktop frame`.

## Pengujian

Boot self-test menjalankan tiga uji:

- **`IO SWITCHES OK`:** mematikan lalu menyalakan lagi setiap antarmuka.
- **`STARTUP APPS OK`:** menambah, menyimpan, membaca ulang, dan menghapus
  sebuah entri.
- **`REMOTE DESKTOP OK`:** memeriksa tangkapan layar dan masukan, lalu
  menjalankan server di port uji dengan akun sementara. Uji ini menyambung
  lewat klien VNC bawaan (sandi salah dulu, lalu yang benar, dalam warna 16
  bit) dan klien RDP bawaan (TLS, sandi salah dulu, lalu yang benar). Kedua
  klien harus menerima seluruh layar dan mengirim masukan.

Sandi VNC pengguna dikembalikan setelahnya.

Dua klien luar sudah dicoba pada boot normal di QEMU, dengan port diteruskan
ke PC:

- `vncdotool` (VNC);
- `aardwolf` (RDP, TLS tanpa NLA, masuk dengan akun Buitenzorg).

Keduanya menampilkan desktop, sandi yang salah ditolak, dan teks yang
diketik di klien sampai ke Terminal. Uji ini menemukan dua detail RDP yang
tidak dibutuhkan klien bawaan:

- urutan blok data server;
- notifikasi logon.

Keduanya sudah diperbaiki. TigerVNC, RealVNC, FreeRDP, `mstsc` Windows, dan
perangkat fisik belum dicoba.
