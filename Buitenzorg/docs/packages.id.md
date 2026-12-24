# Paket (`.bzpkg`)

Sebuah app bisa dikirim sebagai satu berkas paket alih-alih dimasukkan ke image
disk. `bz pack` di PC membuatnya; `bz install` di perangkat memasangnya.

## Membuat paket (host)

```text
myapp/
  app.manifest          id, name, type, version (manifest SDK)
  package/              semua yang dikirim (nama panjang bisa: /disk FAT dengan nama VFAT)
    MYAPP.ELF           app C# native (bflat), atau MYAPP.DLL (managed), atau MYAPP.SH
    MYAPP.BMP           aset
    MYAPP/Data/Level 1.map  sub-folder juga bisa (sampai 4 tingkat, total 255 byte)
```

Berkas di sub-folder `package/` masuk ke folder yang sama di bawah `/disk`
(dibuat saat dipasang); entry boleh berada di dalamnya (`--entry
MYAPP/MYAPP.SH`). Menghapus atau memperbarui paket juga menghapus folder yang
ditinggalkannya kosong.

```powershell
dotnet run --project sdk/bz -- pack myapp -o MYAPP.BZP     # [--entry FILE] [--name NAMA]
dotnet run --project sdk/bz -- inspect MYAPP.BZP           # daftar + cek setiap SHA-256
```

Nama paket = bagian terakhir `id` di manifest (`local.my-app` -> `my-app`;
a-z 0-9 -, maks 23 karakter). **Entry** — yang dijalankan saat nama paket
diketik — adalah `--entry`, kalau tidak berkas `.ELF`, `.DLL` atau `.SH`
pertama.

## Pasang, jalankan, hapus (perangkat)

Salin berkas ke `/disk` dengan nama 8.3 (`MYAPP.BZP`), misalnya lewat layanan
deploy (`deploy on` + panel perangkat di Magic App Generator), lalu:

```sh
bz info /disk/MYAPP.BZP       # manifest + berkas, semua hash dicek
bz install /disk/MYAPP.BZP    # berkas ke /disk, pemasangan dicatat
my-app arg1 arg2              # atau: run my-app
bz list                       # registry bawaan + "terpasang dari berkas .bzpkg"
bz install /disk/MYAPP.BZP    # versi lebih baru: pembaruan (berkas lama dihapus)
bz remove my-app              # menghapus berkasnya (datanya tetap)
bz remove my-app --data hapus # ... beserta folder /disk/APPDATA-nya
bz apps                       # yang terpasang: ukuran, data, tanda
```

Setiap image membawa contoh, `/disk/HALOPKT.BZP` (`sdk/samples/halo-paket`).

### Menghapus aplikasi

**Pengaturan > Aplikasi** menampilkan aplikasi yang terpasang (nama,
kategori, versi, ukuran, data di `/disk/APPDATA`, izin). **Hapus** bertanya
dulu dan menawarkan untuk ikut menghapus datanya; `bz remove` melakukan hal
yang sama dari Terminal. Aturannya dijaga kernel (`pkg::uninstall`):

* **Aplikasi sistem** (Pengaturan, Berkas, Konsol, Task Manager, Studio, Toko
  Aplikasi, ... -- `pkg::SYSTEM` dan kategori SISTEM) tidak bisa dihapus.
* Aplikasi **bawaan** hanya ditandai dihapus: hilang dari menu Mulai,
  peluncur ponsel dan pencarian, dan Toko Aplikasi bisa memasangnya lagi.
  Paket dari berkas kehilangan berkasnya.
* **Program aplikasi yang sedang berjalan** dihentikan dulu.
* Folder datanya (`/disk/APPDATA/<nama>`, dan yang lama 8 huruf) **disimpan
  kecuali diminta** (`--data hapus` / kotak centang di dialog).

Aplikasi membaca daftarnya lewat `Buitenzorg.App.Packages` (`List`,
`Install`, `Remove(nama, hapusData)`; di bawahnya `bz apps --raw`).

**Aturan keamanan:** SHA-256 arsip dan setiap berkas dicek sebelum apa pun
ditulis; nama = nama panjang FAT apa pun tanpa `,` (path: paling banyak 4 nama,
tanpa `..`, 255 byte UTF-8), dibandingkan tanpa membedakan huruf besar/kecil
seperti FAT; berkas milik paket lain, berkas sistem (`USERS.CFG`,
`PKGS.CFG`, `CLRHOST.ELF`, ...) atau berkas yang sudah ada di `/disk` tapi bukan
dari paket ini ditolak; paket tidak boleh memakai nama app registry bawaan.

Paket terpasang, dan app registry yang dipasang dengan `bz install NAMA`,
disimpan di `/disk/PKGS.CFG` dan dipulihkan saat boot. Paket dari berkas juga
muncul di daftar App Store (`PKG_LIST`).

## Izin

Paket menyebut kebutuhan programnya di `app.manifest`:
`"permissions": ["network", "audio"]`. Id yang dikenal: `network` (socket,
TCP, DNS), `audio` (memutar suara, volume), `devices` (GPIO/I2C/SPI/UART/LED
Raspberry Pi), `system` (`Shell.Run`, pengaturan, akun, paket, menghentikan
program lain), `filesystem.write` (menulis di mana saja; tanpanya hanya di
`/ram` dan foldernya sendiri `/disk/APPDATA/<nama paket>`, serta folder lama
8 huruf `/disk/APPDATA/<NAMA8>`), `filesystem.read` (membaca berkas
pengguna: folder lain, disk lain), `gallery` (membaca gambar, musik dan video
di mana saja), `ai.*` (membaca berkas model `.GGU`/`.GGUF`), `microphone`
(merekam); `camera` dicatat dan ditampilkan (belum ada yang dijaga).

`bz install` memberi izin yang diminta manifest dan menampilkannya. Ubah di
perangkat dengan `bz perm` (daftar), `bz perm NAMA -network` (cabut),
`bz perm NAMA +devices` (beri). Broker bekerja di batas syscall: program paket
itu (dan apa pun yang dimulainya -- anak tak pernah mendapat lebih dari
induknya) yang memanggil sesuatu tanpa izin mendapat galat `DENIED`, dan
penolakan pertama dicatat beserta perintah yang mengizinkannya. Program
sistem tidak dibatasi; menggambar, input dan jam terbuka untuk semua. Entry
`.SH` berjalan di shell dengan hak Anda. Perubahan berlaku untuk program yang
dijalankan setelahnya.

### Sandbox berkas

Program setiap paket berjalan dalam sandbox berkas (2026-12-20):

- **selalu bisa dibaca**: `/ram`, folder data paket itu, berkas paket itu
  sendiri, dan runtime yang dibutuhkan semua program (`.DLL`, `.PDB`, `.ELF`,
  `.TTF`, `.OTF`, folder `FONTS`, `ROSLYN`, `DOTNET`, `AVALONIA`, `ICONS`, `THEMES`,
  `SHELLS`); daftar isi `/disk` (nama saja) dan daftar mount;
- **dengan izin**: gambar / musik / video (`gallery`), berkas model (`ai.*`),
  berkas pengguna lainnya (`filesystem.read`);
- **tidak pernah, apa pun izinnya**: folder data paket lain, rahasia sistem
  (`USERS.CFG`, `SSHHOST.KEY`, `WIFI.CFG`, `TRUST.CFG`, `RANDOM.SEE`,
  `DEPLOY.CFG`, `SHELL.CFG`, `SSHD.CFG`, riwayat dan log, `JOURNAL.SYS`,
  `CRASH/`), dan menulis berkas runtime -- paket dengan `filesystem.write`
  tetap tidak bisa mengganti DLL sistem.

Jalur dinormalkan sebelum aturan dipakai (`..`, `.`, `//`, titik dan spasi di
ujung), dan alias nama pendek FAT (`~1`) di dalam `/disk/APPDATA` ditolak,
jadi paket tidak bisa mengakalinya. Bacaan yang ditolak = `DENIED` dan dicatat
seperti penolakan lain. Diperiksa di setiap boot self-test dari ring 3:
`CLRHOST.ELF --sandboxtest` berjalan dengan izin sebuah paket dan 14 operasi
berkas sungguhan harus mendapat jawaban kebijakan -> `MILESTONE: APP SANDBOX OK`.

## Repo remote (`bz update`, `bz upgrade`)

Paket bisa datang dari repo: folder berisi berkas `.bzpkg` dan `INDEX.TXT`,
disajikan lewat HTTP -- oleh `bz` di PC:

```powershell
bz pack appku --depends libku -o repo\APPKU.BZP   # --depends: paket yang dibutuhkan
bz pack libku -o repo\LIBKU.BZP
bz repo serve repo --port 8080                    # menulis repo\INDEX.TXT, lalu menyajikan
```

Di perangkat:

```text
bz repo http://192.168.1.20:8080    # PC-nya (QEMU user networking: http://10.0.2.2:8080)
bz update                           # unduh indeks: "2 paket ...", yang bisa diperbarui
bz search                           # paket bawaan, terpasang, dan dari repo
bz install appku                    # "dependensi: libku", lalu keduanya terpasang
bz upgrade                          # semua paket terpasang yang versinya lebih baru di indeks
bz repo off                         # lepas repo
```

`INDEX.TXT` = `BZREPO 1`, lalu satu baris per paket:
`nama TAB versi TAB berkas TAB sha256 TAB depends (a,b atau -) TAB judul`
(`bz repo index DIR` menulisnya ulang). Perangkat memeriksa setiap unduhan
terhadap SHA-256 di indeks *dan* hash arsipnya sendiri sebelum memasangnya.
Dependensi dipasang lebih dulu, depth first; dependensi melingkar ditolak.
Versi dibandingkan per bagian, secara angka bila keduanya angka (`1.10` lebih
baru dari `1.9`).

**Publikasi** (PC): `bz publish APPKU.BZP --repo repo` menyalinnya ke folder
repo sebagai `appku-1.2.bzpkg` dan menulis ulang indeksnya (`bz repo serve
repo` yang sedang berjalan langsung menyajikannya). Nama + versi yang sama
ditolak (`--force` menggantinya); versi lama tetap ada, dan indeks
menawarkan yang terbaru.

**Rollback** (perangkat): setiap pemasangan menyimpan arsipnya di
`/disk/PKGHIST/<NAMA>.BZP` dan yang sebelumnya sebagai `.OLD`. `bz rollback
appku` memasang lagi versi sebelumnya; rollback kedua maju kembali.
`bz remove` ikut menghapus riwayatnya.

Alamat repo berupa `http://` + alamat IPv4, atau `https://` + nama.

Batasan: satu repo pada satu waktu; rollback menyimpan satu versi ke belakang;
`bz remove` tidak menghapus dependensi. Pengujian: `MILESTONE: REPO
OK` (versi, indeks, urutan dependensi, siklus, indeks bertanda tangan) di setiap boot self-test;
`bz repo --selftest` (CI) dan `bz repo --check` (smoke `[bzlink]`: update,
install dengan dependensi, upgrade 1.0 -> 1.1, paket yang diubah ditolak).

## Pasar: tokonya, dan apa yang bisa ditawarkan sebuah repo

**Pasar** (`mpasar`, Start > Utilitas) menampilkan isi repo dan yang sudah
terpasang: aplikasi, permainan, tema, wallpaper, dan model bahasa, lengkap dengan
ikon, ukuran, pembuat, lisensi, dan izinnya dalam kalimat biasa. Dari sana barang
dipasang, diperbarui, dihapus (ditanya dulu, dengan pilihan menghapus datanya), dan
tema atau wallpaper langsung dipakai. `mpasar NAMA` membuka satu barang. Ia bekerja
lewat perintah berikut, yang juga ada di Terminal:

```text
bz repo resmi               # repo milik proyek ini, di GitHub, beserta kuncinya
bz update                   # indeks dan ikonnya
bz market [app|theme|wallpaper|model]
bz install kertas-sawah
bz pakai kertas-sawah       # pakai tema atau wallpaper yang sudah terpasang
bz install stories42m-q8    # model: diunduh di latar belakang, lalu bisa dipakai `ask`
```

| jenis | isi paket | `type` di app.manifest |
|---|---|---|
| aplikasi, permainan | sebuah program | `desktop`, `game`, `console`, ... |
| tema | `package/THEMES/X.THM` ([tema](../assets/themes/README.md)) | `theme` |
| wallpaper | `package/WALLS/X.BMP`, 24-bit | `wallpaper` |
| model | tidak ada: hanya entri yang menunjuk ke berkas GGUF | (`bz publish --model`) |

`category`, `author`, `license`, dan `description` di manifest tampil di toko;
`icon.png` di sebelah manifest (persegi, 128 px cukup) menjadi gambarnya.

**Untuk menawarkan sesuatu**, siapkan kunci (`bz keygen`) dan sebuah repo:

```powershell
bz pack temaku --sign -o TEMAKU.BZP
bz publish TEMAKU.BZP --repo repo               # ke folder milik sendiri
bz publish TEMAKU.BZP --to http://192.168.1.20:8080    # ke repo orang lain
bz publish --model https://.../model.gguf --name mungil-id --title "..." --license MIT --repo repo
bz repo serve repo --sign --open                # repo Anda: menerima paket dari siapa pun yang menandatanganinya
bz repo serve repo --sign --accept KUNCI.TXT    # ... atau hanya dari kunci yang terdaftar (HEX NAMA)
```

Sebuah nama menjadi milik kunci yang pertama menerbitkannya (`OWNERS.TXT` di repo),
jadi orang lain tidak bisa mengeluarkan "versi baru" dari paket Anda.

**Indeksnya ditandatangani.** `--sign` menulis `INDEX.SIG` di sebelah `INDEX.TXT`.
Perangkat mengingat kunci dari indeks bertanda tangan pertama yang diterimanya --
atau kunci yang diberikan lewat `bz repo URL KUNCI`; `bz repo resmi` sudah
membawanya -- dan sejak itu menolak indeks tanpa tanda tangan atau dengan kunci
lain. Indeks memuat SHA-256 setiap paket, ikon, dan model, jadi semuanya ikut
terlindungi, termasuk lewat HTTP biasa.

Repo milik proyek adalah folder `marketplace/` di kode sumber.
`scripts/build-marketplace.sh` membangun dan menandatanganinya; untuk mengusulkan
isi baru, kirim pull request berisi folder di `marketplace/src`.

Baris `INDEX.TXT` berlanjut setelah judul, untuk toko (perangkat lama
mengabaikannya): `jenis TAB kategori TAB ukuran TAB pembuat TAB ikon TAB izin TAB
lisensi TAB deskripsi`; ikon ditulis `ICONS/X.PNG:sha256`, dan `-` berarti "tidak
disebutkan".

Batasan: belum ada penilaian, ulasan, atau pembayaran; wallpaper berupa BMP tanpa
kompresi; model harus GGUF bergaya llama (F32, F16, Q8_0, atau Q4_0).

## Paket bertanda tangan

```
bz keygen                                   # sekali, di PC: ~/.bz/signing.key + kunci publik
bz pack sdk/samples/halo-paket --sign       # arsip + tanda tangan Ed25519
bz inspect halo-paket.bzpkg                 # "signed by <kunci>: signature valid"
```

Di perangkat:

```
bz trust add 8ba331ac...94ae budi           # percayai sebuah kunci publik dengan nama
bz trust                                    # kunci terpercaya dan kebijakannya
bz trust require on                         # tolak paket tanpa tanda tangan / tak terpercaya
bz install /disk/HALO.BZP                   # "ditandatangani 'budi' (terpercaya)"
```

Tanda tangan meliputi setiap byte arsip, jadi berkas, manifest atau tanda
tangan yang diubah selalu ditolak, apa pun kebijakannya. Tanpa `require on`,
paket tanpa tanda tangan dan paket dengan kunci tak dikenal tetap terpasang
(`bz install` menyebutkan statusnya); dengan `require on` hanya kunci di
`/disk/TRUST.CFG` yang diterima, juga untuk `bz install NAMA` dari repo dan
`bz rollback`. `bz info BERKAS` menampilkan penanda tangannya. Simpan
`signing.key` baik-baik (`BZ_SIGNING_KEY` mengarahkan `bz` ke berkas lain).

## Format, versi 1

```text
"BZPK"  u16 versi (1)  u16 jumlah berkas  u32 panjang manifest
manifest: baris key=value UTF-8 (name, version, title, kind, category,
          author, license, description, permissions, formFactors, input,
          depends, entry)
per berkas: u8 panjang nama, nama UTF-8 atau path DIR/.../NAMA (<= 4 bagian; hanya 8.3 sebelum 2026-12-16), u32 ukuran, SHA-256 32 byte, data
penutup:  SHA-256 32 byte dari semua byte sebelumnya
```

Implementasi: `kernel/bzkernel/src/bzpkg.rs` (perangkat), `sdk/bz/Program.cs`
(`Pack`, `Inspect`).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
