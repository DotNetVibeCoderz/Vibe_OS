# Pemasang dan paket (`.bzpkg`)

Sebuah aplikasi dikirim sebagai satu berkas: buka di perangkat Buitenzorg, dan
aplikasinya terpasang. Jenis berkas yang sama membawa semua macam aplikasi --
.NET, JavaScript, TypeScript, Python, C, Zig, Rust, Blood, halaman web, tema, wallpaper
-- dan satu berkas berlaku untuk ketiga prosesor (x86-64, ARM64, RISC-V).

```text
proyek Anda   ->  bz pack / VS Code / Magic App Generator / Studio  ->  NAMA.bzpkg
NAMA.bzpkg    ->  buka di Berkas  ->  Pasang  ->  Start > Terpasang
```

## Membuatnya

| Dari | Caranya |
|---|---|
| baris perintah | `bz pack my-app` |
| VS Code | klik kanan proyeknya > *Buitenzorg: Make Installer (.bzpkg)*; *Install Package on Device* sekalian memasangnya di perangkat |
| Magic App Generator | **Bangun > Buat paket pemasang** (Ctrl+Shift+B), atau minta Jack; `MagicAppGen --pack DIR [--install]` tanpa jendela |
| perangkat | Studio: **F8**; Terminal atau Konsol: `bz pack FOLDER` (skrip dan C#; C, Zig, dan Rust perlu PC) |

Semuanya memakai satu pembuat paket (`userland/clr-apps/Buitenzorg.App/Packing.cs`),
jadi hasilnya sama. Untuk memulai proyek:

```sh
bz new desktop-rust my-app      # atau console-/desktop- dengan csharp, c, zig, rust; js-app, ts-app, python-app, web-app, ...
bz pack my-app                  # -> my-app.bzpkg
```

Yang dikerjakan tergantung isi proyeknya:

| Proyek | Isi paket | Berjalan di |
|---|---|---|
| JavaScript, TypeScript, Python, `.csx` | skrip dan berkas datanya | semua prosesor |
| `.csproj` (`dotnet publish`) | program, pustakanya, berkas datanya | semua prosesor |
| C, Zig, Rust | satu program per prosesor, dibangun sekaligus ([C](c-programs.id.md), [Zig](zig.md), [Rust](rust.id.md)) | semua prosesor (`--arch x86_64` kalau mau sebagian) |
| Blood | satu program per prosesor yang didukung ([Blood](blood.id.md)) | x86-64, ARM64 |
| C# native (templat bflat) | satu program x86-64 | x86-64 |
| `web` (HTML) | halaman dan berkasnya | semua prosesor |
| folder `package/` | persis berkas itu, di tempat yang sama di `/disk` | sesuai isinya |

### `app.manifest`

```json
{
  "id": "com.example.my-app",
  "name": "Aplikasi Saya",
  "type": "desktop",
  "language": "rust",
  "version": "1.0.0",
  "author": "...", "license": "MIT", "description": "Satu dua kalimat.",
  "category": "GAME",
  "permissions": ["network", "audio"]
}
```

* **Nama paket** = bagian terakhir `id` (`com.example.my-app` -> `my-app`;
  a-z 0-9 -, paling panjang 23 karakter; `--name` menggantinya).
* `type`: `desktop`, `game`, `widget`, `web`; program `console` dibuka di Konsol.
* `language`: `csharp`, `js`, `ts`, `python`, `c`, `zig`, `rust`, `blood`.
* `entry`: berkas yang dijalankan, kalau tidak ingin dicarikan (`main.js`,
  `main.py`, `index.html`, ...).
* `icon.png` di samping manifest (persegi, paling besar 1024 px) menjadi gambar
  aplikasi di menu Start, taskbar, pencarian, dan toko.

Pilihan: `-o BERKAS`, `--entry BERKAS`, `--name NAMA`, `--arch A,B`,
`--depends a,b`, `--sign`. `bz inspect NAMA.bzpkg` menampilkan isi paket dan
memeriksa setiap SHA-256.

### Folder `package/`

Untuk mengatur semuanya sendiri, taruh berkasnya di `package/`; tidak ada yang
dibangun:

```text
myapp/
  app.manifest
  package/
    MYAPP.ELF               menjadi /disk/MYAPP.ELF
    MYAPP/Data/Level 1.map  sub-folder dan nama panjang bisa
    @aarch64/MYAPP.ELF      hanya untuk prosesor itu: menjadi /disk/MYAPP.ELF di sana
```

`@x86_64/`, `@aarch64/`, dan `@riscv64/` berisi yang berbeda antarprosesor.
Perangkat memasang foldernya sendiri dan melewatkan yang lain; paket yang tidak
punya apa-apa untuknya ditolak, dengan menyebut prosesor tujuannya.

## Pasang, jalankan, hapus

**Buka berkasnya.** Di **Berkas**, klik dua kali (dari stik USB atau hasil unduhan
juga bisa): **Pemasang** menampilkan gambar, versi, pembuat, penanda tangan, dan
apa saja yang boleh dilakukan aplikasinya dengan bahasa biasa. **Pasang**
memasangnya, **Buka** menjalankannya. Setelah itu aplikasinya ada di
**Start > Terpasang** dan di pencarian.

**Hapus** dari tempat yang paling dekat. Semuanya bertanya dulu, dan menawarkan
untuk ikut menghapus datanya:

* klik kanan di menu Start > **Hapus aplikasi**;
* Pemasang (buka lagi paketnya, atau daftar aplikasi terpasang);
* **Pengaturan > Aplikasi**, atau Pasar;
* VS Code: *Buitenzorg: Uninstall App from Device*.

Di Terminal:

```sh
bz info  /disk/my-app.bzpkg     # manifest + berkas, semua hash dicek
bz install /disk/my-app.bzpkg   # versi lebih baru = pembaruan: berkas yang tidak dipakai lagi dihapus
my-app arg1 "dua kata"          # atau: run my-app
bz apps                         # yang terpasang: ukuran, data, tanda
bz remove my-app                # berkas dan foldernya hilang, datanya tetap
bz remove my-app --data hapus   # ... folder /disk/APPDATA-nya juga
```

Dari PC, dengan `deploy on` di perangkat: `bz deploy my-app` membuat paket,
mengirim, dan memasangnya sekaligus. Setiap image membawa contoh,
`/disk/HALOPKT.BZP`.

### Aturan menghapus

Dijaga kernel (`pkg::uninstall`), dari mana pun diminta:

* **Aplikasi sistem** (Pengaturan, Berkas, Konsol, Pemasang, Studio, toko, ...
  -- `pkg::SYSTEM` dan kategori SISTEM) tidak bisa dihapus.
* Aplikasi **bawaan** hanya ditandai dihapus: hilang dari menu Start,
  peluncur ponsel, dan pencarian, dan toko bisa memasangnya lagi.
  Paket kehilangan berkasnya, juga folder yang menjadi kosong.
* **Program aplikasi yang sedang berjalan** dihentikan dulu.
* Folder datanya (`/disk/APPDATA/<nama>`, dan yang lama 8 huruf) **disimpan
  kecuali diminta** (`--data hapus` / kotak centang di dialog).

Aplikasi membaca daftarnya lewat `Buitenzorg.App.Packages` (`List`,
`Install`, `Remove(nama, hapusData)`; di bawahnya `bz apps --raw`);
`PackageFile.Read(path)` menerangkan sebuah berkas paket.

**Aturan keamanan:** SHA-256 arsip dan setiap berkas dicek sebelum apa pun
ditulis; nama = nama panjang FAT apa pun tanpa `,` (path: paling banyak 8 nama,
tanpa `..`, 255 byte UTF-8), dibandingkan tanpa membedakan huruf besar/kecil
seperti FAT; berkas milik paket lain, berkas sistem (`USERS.CFG`,
`PKGS.CFG`, `CLRHOST.ELF`, ...) atau berkas yang sudah ada di `/disk` tapi bukan
dari paket ini ditolak; paket tidak boleh memakai nama app registry bawaan.
Paling banyak 1.024 berkas dan 64 MiB.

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
bz repo add https://...             # tambah repo tambahan di samping repo utama
bz repo list                        # tampilkan semua repo yang terdaftar
bz repo remove https://...          # hapus satu repo
bz search                           # paket bawaan, terpasang, dan dari repo
bz install appku                    # "dependensi: libku", lalu keduanya terpasang
bz upgrade                          # semua paket terpasang yang versinya lebih baru di indeks
bz repo off                         # lepas semua repo
```

`INDEX.TXT` = `BZREPO 1`, lalu satu baris per paket:
`nama TAB versi TAB berkas TAB sha256 TAB depends (a,b atau -) TAB judul`
(`bz repo index DIR` memindai subfolder secara rekursif dan mendukung `--extra DIR URL_DASAR` untuk mengindeks repo eksternal seperti `Buitenzorg-Apps/packages/` memakai URL absolut `https://`, hingga 64 MiB per paket). Perangkat memeriksa setiap unduhan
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

Alamat repo berupa `http://` + alamat IPv4, atau `https://` + nama. Beberapa
repo dapat terdaftar sekaligus (`bz repo add` / Pasar > Gudang); katalognya
digabungkan dan disimpan lokal di `/disk/REPOIDX.TXT` agar tetap bisa dijelajahi
saat luring.

Batasan: rollback menyimpan satu versi ke belakang;
`bz remove` tidak menghapus dependensi. Pengujian: `MILESTONE: REPO
OK` (versi, indeks, URL absolut, multi-repo, urutan dependensi, siklus, indeks bertanda tangan) di setiap boot self-test;
`bz repo --selftest` (CI) dan `bz repo --check` (smoke `[bzlink]`: update,
install dengan dependensi, upgrade 1.0 -> 1.1, paket yang diubah ditolak).

## Pasar: tokonya, dan apa yang bisa ditawarkan sebuah repo

**Pasar** (`mpasar`, Start > Utilitas) menampilkan isi semua repo dan yang sudah
terpasang: aplikasi, permainan, tema, wallpaper, dan model bahasa, lengkap dengan
ikon, ukuran, pembuat, lisensi, dan izinnya dalam kalimat biasa. Saat dibuka,
Pasar otomatis menyinkronkan katalog di latar belakang (langsung tersambung ke
repo resmi saat pertama dijalankan bila daring, dan tetap menjaga cache katalog
saat luring), serta menyediakan tombol **Segarkan** di bilah atas dan pengelolaan
multi-repo di tab **Gudang**. Dari sana barang dipasang, diperbarui, dihapus
(ditanya dulu, dengan pilihan menghapus datanya), dan tema atau wallpaper
langsung dipakai. `mpasar NAMA` membuka satu barang. Ia bekerja lewat perintah
berikut, yang juga ada di Terminal:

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

Repo milik proyek adalah folder `marketplace/` di kode sumber, digabungkan
dengan seluruh aplikasi pihak ketiga di `Buitenzorg-Apps/packages/`.
`scripts/build-marketplace.sh` dan `.github/workflows/update-marketplace-index.yml`
membangun dan menandatangani `INDEX.TXT` & `INDEX.SIG` terpadu secara otomatis
setiap push; untuk mengusulkan aplikasi baru, kirim pull request ke
`Buitenzorg-Apps/packages/` atau `marketplace/src`.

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
          depends, entry, icon)
per berkas: u8 panjang nama, nama UTF-8 atau path DIR/.../NAMA (<= 8 bagian, setelah
          @x86_64/, @aarch64/, atau @riscv64/ kalau ada), u32 ukuran, SHA-256 32 byte, data
penutup:  SHA-256 32 byte dari semua byte sebelumnya
```

Paket boleh sampai **64 MiB**. Paket diunduh, diperiksa, dan dipasang sepotong
demi sepotong (1 MiB), dan program di atas 4 MiB dijalankan dengan cara yang
sama, jadi keduanya tidak harus muat di heap kernel yang 72 MiB. Di `/disk`
perlu kira-kira dua kali ukurannya: arsipnya, yang disimpan untuk `bz rollback`,
dan isinya. **Sistem dari
sebelum 2026-12-30** menampung seluruh paket di heap itu, dua kali saat
mengunduh: paket di atas kira-kira 16 MiB bisa menghentikannya dengan kernel
panic. Perbarui dulu sistem seperti itu sebelum memasang paket yang lebih besar.
`bz deploy` mengirim berkas sampai 8 MiB; taruh paket yang lebih besar di sebuah
gudang.

`entry` dan `icon` menyebut berkas tanpa `@prosesor/`. Sistem yang lebih lama
mengabaikan kunci yang tidak dikenalnya; paket dengan folder `@prosesor/` ditolaknya.

Implementasi: `kernel/bzkernel/src/bzpkg.rs` (pemasangan, aturannya),
`userland/clr-apps/Buitenzorg.App/Packing.cs` (pembuat paket), `sdk/bz/ProjectPacker.cs`
dan `NativeBuild.cs` (yang dibangun PC), `userland/clr-apps/MPasang` (Pemasang, dan
`bz pack` di perangkat).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
