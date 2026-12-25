# Buitenzorg Studio

**Studio** adalah IDE di dalam Buitenzorg OS: tulis program, jalankan dengan
F5, baca keluaran dan galatnya — tanpa meninggalkan desktop. Buka dari ikon
desktop **Studio**, menu Mulai → Kantor → Studio, atau `run mstudio`.

![Buitenzorg Studio](img/studio.png)

## Jendela

| Bagian | Fungsi |
|---|---|
| Panel **Proyek** (kiri, Ctrl+B) | Berkas folder proyek; klik folder untuk masuk, `../` untuk naik, berkas untuk membuka. **+ Proyek baru** / **+ Berkas baru**. |
| Tab + editor | Satu tab per berkas (`*` = belum disimpan). Nomor baris, pewarnaan sintaks (C#, C# script, JavaScript, TypeScript, Python, shell, JSON), baris aktif, tanda merah di baris yang bergalat. |
| **Jalankan (F5)** | Menyimpan semua berkas lalu menjalankan berkas aktif: `.CSX` lewat engine bytecode [C# script](csharp-script.id.md), `.JS`/`.TS`/`.PY` lewat interpreter skrip kernel, `.SH` lewat shell; skrip yang memanggil `window(...)` terbuka sebagai aplikasi berjendela sendiri ([aplikasi UI](script-ui.id.md)). |
| **Debug (F6)** | Menjalankan skrip di bawah debugger (lihat di bawah). |
| **Keluaran** | Keluaran program dan lama eksekusinya. |
| **Masalah** | Galat beserta berkas dan barisnya (`parse: baris 2: ...`); klik untuk melompat. |
| **Terminal** | Shell yang sama dengan Terminal desktop (pipe, skrip, `bz`, ...). |
| **Debug** | Henti debugger, tumpukan panggilan, variabel dan keluaran sejauh itu. |
| Bar status | Berkas, bahasa, baris dan kolom, status simpan, path. |

## Tombol

| Tombol | Fungsi |
|---|---|
| F5 | jalankan berkas aktif |
| F6 | debug berkas aktif |
| F8 | buat pemasang (`.bzpkg`) dari proyek ini, lalu tawarkan membukanya ([paket](packages.id.md)) |
| F9 | breakpoint hidup / mati di baris kursor (atau klik nomor baris) |
| F10 / F11 | henti debugger berikutnya / sebelumnya |
| Ctrl+S / Ctrl+W | simpan / tutup tab |
| Ctrl+N | proyek baru (pilih template) |
| Ctrl+Z / Ctrl+Y | urungkan / ulangi (ketikan dikelompokkan per kata) |
| Shift + panah / Home / End / PgUp / PgDn, seret mouse, Ctrl+A | memilih teks |
| Ctrl+C / Ctrl+X / Ctrl+V | salin / potong / tempel lewat papan klip sistem (dipakai bersama semua app dan Terminal); tanpa pilihan, Ctrl+C / X mengambil seluruh baris |
| Ctrl+D / Ctrl+K | duplikat / hapus baris |
| Ctrl+F / Ctrl+R | cari / ganti (bar di atas editor; Enter = berikutnya) |
| Ctrl+G | ke baris |
| Tab, Enter | indentasi; baris baru mengikuti indentasi (satu tingkat lebih setelah `{`, `(`, `[`, `:` Python, atau `then`/`do` shell); `}` sendirian mundur satu tingkat |
| Home | karakter pertama yang bukan spasi, lalu kolom 0 |
| Ctrl+B / Ctrl+T | panel proyek / tema terang-gelap |

![Proyek baru](img/studio-new-project.png)

## Template proyek (60)

**Ctrl+N** membuka pemilih template; tiap template adalah proyek kecil yang
langsung bisa dijalankan (template C# membawa `BUILD.TXT`: dibangun di PC, atau di perangkat oleh `csc`).

| Bahasa | Kasus penggunaan |
|---|---|
| C# script | halo · List & Dictionary · analisis teks · algoritma pengurutan · exception · statistik & matematika |
| C# script UI | penghitung · game Ular · grafik fungsi · buku kontak · daftar tugas |
| JavaScript | Halo dunia · rekursi (Fibonacci, faktorial) · prima, FPB, KPK · FizzBuzz · tabel konversi satuan · simulasi tabungan |
| JavaScript UI | penghitung · papan gambar · game tangkap bola · form pendaftaran · timer Pomodoro |
| TypeScript | Halo bertipe/interface · statistik nilai siswa · permainan dadu dua pemain (acak LCG) · struk kasir |
| TypeScript UI | kalkulator · animasi bola memantul · konversi mata uang · Pong · spirograf |
| Python | Halo · tabel perkalian · tebak angka (pencarian biner) · kalender (kabisat, Zeller) · barisan Collatz |
| Python UI | stopwatch · kuis pilihan ganda · pencampur warna RGB · kalkulator BMI · tebak angka · mandala |
| Skrip shell | argumen/perulangan/kondisi · cadangan berkas teks · laporan sistem · pembersih berkas sementara · profil Terminal dengan alias |
| C# | konsol native (bflat) · desktop native (Buitenzorg.UI) · app managed (RustCLR) · System.Drawing · SkiaSharp · Avalonia |
| Paket | proyek `.bzpkg` (manifest + skrip) |
| JSON | berkas data |

Proyek disimpan di `/disk/PROYEK/<NAMA>` (nama folder maks 8 huruf;
`/ram/PROYEK` bila tidak ada `/disk`). Saat pertama dibuka, Studio membuat
`HALO` dari template "Halo Dunia".

`run mstudio --list` menampilkan katalognya; `run mstudio --export /ram/T`
menulis berkas utama setiap template sebagai `/ram/T/T01.CSX` ... `T60.JSON`,
sehingga satu template bisa langsung dicoba dari Terminal (`run /ram/T/T21.JS`).

![Template UI berjalan berdampingan](img/studio-ui-templates.png)

## Kemampuan bahasa skrip

Interpreter kernel (`script.rs`) adalah subset kecil: bilangan bulat dan
string, `+ - * / %`, perbandingan, `&& || !`, fungsi dan rekursi, `if/else`
(`elif` di Python), `while`, `for` (gaya C di JS/TS, `range()` di Python),
`print` / `console.log`, `str`, `len`, `abs`. Belum ada array, objek, pecahan
atau import; setiap run punya batas langkah. Galat parse membawa nomor baris
yang tampil di **Masalah**.

## Debugger (F6)

Skrip **JavaScript, TypeScript, Python dan C# script** bisa di-debug:

1. Pasang breakpoint: **F9** di baris kursor, atau klik nomor baris (titik
   merah). Tanpa breakpoint = berhenti di setiap baris.
2. **F6** (atau **Debug (F6)**): berkas dijalankan sekali di interpreter kernel
   dengan debugger aktif, yang merekam keadaan program di setiap henti.
3. Tab **Debug** mendaftar henti-hentinya (`#3  baris 7  fib  (n=2)`); **F10**
   / **F11** maju / mundur. Editor menandai barisnya, panel menampilkan
   **tumpukan panggilan**, **variabel lokal**, **global** (list dan dictionary
   beserta isinya) dan keluaran yang tercetak sampai titik itu.

![Debugger di Studio: breakpoint di baris 3, hentinya, variabel global](img/studio-debugger.png)

Ini debugger *rekam, lalu putar ulang*: bisa mundur dalam waktu, tetapi tidak
bisa mengubah nilai lalu melanjutkan. Paling banyak 400 henti direkam per
eksekusi. Program native di-debug dengan `dbg` di Terminal
([Debugging](debugging.id.md)). Rekaman yang sama tersedia dari shell:
`script debug js MAIN.JS 4,9` (atau `all`).

**Skrip UI** (yang membuka jendela) juga bisa di-debug: F6 menjalankan
aplikasinya di jendelanya sendiri *sambil merekam* -- klik tombolnya, ketik
di dalamnya -- dan saat jendelanya ditutup, henti-hentinya muncul di tab
Debug. Pasang breakpoint di tempat penanganan event (baris yang bereaksi pada
klik), jangan hanya mengandalkan "setiap baris": tanpa breakpoint, 400 henti
habis di beberapa frame pertama. Di baliknya: `script debug` menjawab
`@dbgui PID FILE` dan menjalankan `CLRHOST.ELF FILE --bzdebug BARIS LAPORAN`;
Studio menanyakan `script debug status PID FILE` tiap setengah detik sampai
laporannya ada.

### Proyek C# managed: debugger langsung

**Proyek C# managed** (template `cs-managed`, `cs-drawing`, `cs-skia`, dan `cs-avalonia`:
folder yang `BUILD.TXT`-nya menyebut `bz build`) di-debug *langsung*, bukan
direkam. F6 meminta build debug ke build server (`bz build DIR --debug`: DLL dan
`.PDB`-nya kembali ke folder) lalu menjalankan app yang menunggu debugger;
Studio menyambung lewat Debug Adapter Protocol. Pasang breakpoint dengan **F9**
di berkas `.CS` mana pun dalam proyek. Saat app berhenti, editor menandai
barisnya dan tab Debug menampilkan **call stack** (termasuk frame dan baris
toolkit) serta **argumen dan variabel lokal** frame itu. Lalu **F5**
melanjutkan, **F10** ke baris berikutnya, **F11** masuk ke panggilan, dan selama
app berjalan **F6** menjedanya. Tombol tab Debug juga step out dan berhenti.
Berhenti di thread lain disebut di ringkasan. Objek ditampilkan terbuka satu
tingkat. `EvaluateLive` membaca ekspresi watch (`a.b`, `a[i]`); tidak ada kode
yang dijalankan saat berhenti ([Debugging](debugging.id.md)).

## Pelengkapan kode

Daftar saran muncul saat mengetik nama (dan setelah `.`), atau dengan
Ctrl+Space. Di dalam panggilan, sebuah baris di atas kursor menampilkan
parameter fungsi dengan parameter saat ini digarisbawahi. Fungsi yang punya
overload menampilkan `1/3`: overload pertama yang menerima argumen sebanyak yang
sudah diketik, dan ↑/↓ menampilkan yang lain.

Sarannya berasal dari API nyata tiap bahasa, simbol dokumen (fungsi dengan
parameternya, kelas, variabel yang terlihat di baris itu), kata kunci, lalu
kata lain di berkas. Di C#, anggota setelah **ekspresi** apa pun ikut dikenali:
`s.Trim().Split(',')[0].`, `"abc".ToUpper().`, `d["kunci"].` untuk
`var d = new Dictionary<string, List<int>>()`, serta `var x = ...` dan
`foreach (var x in ...)` yang tipenya diambil dari ekspresinya.

Pelengkapan membaca teks, bukan compiler: parameter lambda tidak bertipe,
`using` tidak diselesaikan, dan metode ekstensi hanya himpunan LINQ yang
didaftar. Roslyn memang jalan di perangkat (`csc`), tetapi butuh menit per
panggilan, terlalu lambat untuk tiap ketukan.

## Batasan (jujur)

- Proyek C# dikompilasi di perangkat oleh `csc` (template `cs-csc` dan
  `cs-nuget`, yang kedua berupa `.csproj` dengan paket NuGet) atau di PC
  (`bz build`, template lain); hanya yang kedua bisa di-debug langsung. C#
  native (bflat) selalu dibangun di PC.
- Debugger memutar ulang eksekusi yang direkam (tidak bisa mengubah nilai di
  tengah jalan); henti skrip UI baru tampil setelah jendelanya ditutup.
- Berkas besar: editor hanya menggambar baris yang terlihat, tetapi berjalan di
  interpreter RustCLR — berkas beberapa ribu baris masih nyaman.

Implementasi: `userland/clr-apps/MStudio` (`Studio.cs`, `CodeEditor.cs`,
`Syntax.cs`, `Templates.cs`, `Debugger.cs`); menjalankan lewat syscall **`SHELL_RUN` (58)** —
`Buitenzorg.App.Shell.Run(line)`. Self-test: 35 pemeriksaan di perangkat (menjalankan setiap template yang bisa dijalankan, yang ber-UI sebagai proses headless, dan men-debug satu skrip UI), bagian dari
`Managed --selftest` saat boot.

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
