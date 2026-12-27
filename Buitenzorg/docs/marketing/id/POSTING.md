# Teks posting untuk panen Desember (29-36)

Satu posting untuk tiap gambar, siap ditempel. Baris terakhirnya adalah teks alternatif untuk gambar.
Versi Inggris ada di [`../en/POSTS.md`](../en/POSTS.md).

## Panen akhir tahun

![](29-december-harvest.png)

Panen akhir tahun di kebun. Bulan ini ada tujuh hal baru di Buitenzorg OS: pasar aplikasi, wadah, C# yang 22 kali lebih cepat, NuGet di perangkat, disk Mac, pilihan perangkat suara, dan lebih banyak .NET.

Satu kode sumber untuk tiga jenis prosesor: x86-64, ARM64, dan RISC-V. Kami perkenalkan satu per satu.

github.com/DotNetVibeCoderz/Vibe_OS

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan kebun tropis saat matahari terbit dengan durian, kakao, dan keranjang buah; tujuh label tanaman hijau menyebut fitur baru.

## Pasar sudah buka

![](30-store.png)

Pasar sudah buka. Aplikasi, permainan, tema, wallpaper, dan model AI ada di satu tempat.

Sebelum memasang, Anda bisa melihat siapa pembuatnya dan apa yang boleh dilakukannya. Daftarnya bertanda tangan dan tiap berkas diperiksa, jadi unduhan yang diubah orang akan ditolak.

Di gambar: Congklak, permainan papan yang mungkin pernah Anda mainkan sewaktu kecil.

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan lapak pasar dengan layang-layang, lukisan, dan batik; di depannya jendela Pasar menampilkan permainan Congklak.

## Coba dulu di wadah

![](31-containers.png)

Ragu dengan sebuah program? Coba dulu di wadah.

Ia mendapat salinan sistemnya sendiri dan tidak bisa melihat berkas Anda. Anda yang menentukan batas memori dan CPU-nya, serta boleh tidaknya ia memakai jaringan. Sudah selesai? Buang wadahnya, tidak ada yang tertinggal.

Di gambar, satu folder dilihat dari dua sisi: 228 berkas di luar, 165 di dalam.

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan rumah kaca di atas alas batu; di dalamnya jendela pengelola berkas berisi 165 berkas, sedangkan label di luar menyebut 228.

## C# 22 kali lebih cepat

![](32-csharp-speed.png)

Tanggal 21 Desember, empat program C# selesai dalam 5.597 ms. Dua hari kemudian: 248 ms.

Dulu runtime kami, RustCLR, hanya mengompilasi sedikit metode dan menafsirkan sisanya. Kini hampir setiap metode menjadi kode mesin saat program berjalan, di x86-64, ARM64, dan RISC-V.

C, Rust, dan Zig masih lebih cepat, dan grafiknya menunjukkan seberapa jauh. Jalankan `langbench` untuk melihat angka di perangkat Anda.

(i7-8650U, di QEMU dengan WHPX)

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan burung raja udang menukik ke arah dua grafik batang: C# dari 5.597 menjadi 248 milidetik, dan C# di samping Zig, Rust, dan C.

## NuGet, tanpa PC

![](33-nuget.png)

Satu .csproj, satu paket NuGet, tanpa PC.

`csc` membaca proyeknya, mengunduh paketnya dari nuget.org, mengompilasi dengan Roslyn milik Microsoft, lalu menjalankan hasilnya. Semuanya di dalam Buitenzorg OS. Contoh di gambar memakai Newtonsoft.Json.

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan perahu penuh bungkusan di dermaga kebun; di atasnya terminal mengunduh Newtonsoft.Json, mengompilasi proyek, dan mencetak JSON.

## Disk Mac kini terbaca

![](34-mac-disks.png)

Colokkan disk dari Mac, lalu baca isinya. Buitenzorg OS kini membuka APFS dan HFS+, termasuk berkas yang dikompresi macOS.

Disk Mac hanya dibaca, jadi isinya tidak berubah. Disk NTFS lewat USB bisa dibaca dan ditulis.

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan lemari herbarium dengan laci terbuka berisi daun dan kupu-kupu; di bawahnya terminal menampilkan disk APFS, HFS+, dan NTFS.

## Suara, ke mana Anda mau

![](35-sound-devices.png)

Speaker, headphone, atau audio USB? Pilih di Pengaturan, dan lagunya langsung pindah ke sana.

Mikrofon dipilih dengan cara yang sama. Meter level menunjukkan suara yang diputar dan yang didengar.

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan gong gamelan di pendopo dengan riak di kolam; di sampingnya halaman Suara di Pengaturan dengan meter level yang bergerak.

## Lebih banyak .NET di dalam

![](36-more-dotnet.png)

DataTable, LINQ to XML, dynamic, System.Text.Json: semuanya kini berjalan di aplikasi managed Buitenzorg OS.

Bagian data, XML, dan JSON memakai kode asli pustaka .NET, jadi perilakunya sama seperti yang Anda kenal. Program di gambar dikompilasi dan dijalankan di perangkatnya sendiri.

#BuitenzorgOS #dotnet #rustlang #osdev

**Teks alternatif:** Lukisan meja kerja berisi alat kebun; di bawahnya program C# pendek beserta XML dan JSON yang dicetaknya.

---

# Pembaruan Akhir Desember (37-40)

## Blood jalan native di sini

![](37-blood-benchmark.png)

Bahasa **Blood v0.0.24** kini berjalan native di Buitenzorg OS (x86-64 dan ARM64) di atas lapisan musl POSIX dan SDK native `bz` — lulus 24/24 uji runtime (thread, futex, epoll, JSON, berkas, dan syscall native).

Kami menambahkan Blood ke `langbench` bersama C, Zig, Rust, C#, JS, dan Python. Hasilnya: Blood mencatat **jejak memori terendah dari seluruh bahasa terkompilasi** (**2,6 MiB**, bahkan lebih hemat dari Rust `no_std` 3,6 MiB), menyamai C# JIT di `sieve` (17,6 ms), serta mengungguli C# JIT di `fib` (7,0 ms) dan `sort` (61,3 ms).

(QEMU WHPX, ukuran penuh `langbench`)

#BuitenzorgOS #BloodLang #rustlang #osdev

**Teks alternatif:** Lukisan burung raja udang merah-emas melesat di depan air terjun Bogor; kartu kaca gelap membandingkan puncak memori (Blood terendah 2,6 MiB) dan kecepatan komputasi enam bahasa.

## Aplikasi bawaan, siap untuk kerja

![](38-production-apps.png)

Kami mengaudit dan meningkatkan seluruh rangkaian aplikasi bawaan agar siap dipakai kerja sehari-hari:

- **Kalkulator**: mode Standar, Ilmiah, dan Pemrogram (`HEX`/`DEC`/`OCT`/`BIN` + bitwise)
- **Jam**: Analog observatorium, Digital, dan Jam Dunia 12 kota
- **Catatan**: Catatan 2-panel ala macOS dengan pratinjau Markdown langsung & Cari/Ganti
- **Gambar**: Studio 16 filter SIMD artistik, slider warna, dan Konversi Massal PNG/JPG/BMP
- **Musik & Video**: 4 visualizer PCM real-time + EQ 5-band, pemutar Video ber-daftar putar & takarir
- **Baca**: Pembaca PDF native (`FlateDecode`), EPUB, CBZ, dan Markdown

#BuitenzorgOS #dotnet #UIDesign #osdev

**Teks alternatif:** Lukisan meja pendopo Bogor berisi kronometer kuningan, buku sketsa, gramofon, dan lensa kamera; empat tangkapan layar asli menampilkan Jam Dunia, Catatan Markdown, Gambar Studio Filter, dan pembaca PDF Baca.

## Satu ISO. Boot lalu pasang.

![](39-bootable-installer.png)

Tulis satu berkas ISO hibrida ke flashdisk USB (atau pasang di VM) untuk memasang Buitenzorg OS di PC BIOS maupun UEFI — lengkap dengan pengatur partisi interaktif, format, deteksi multi-boot Windows & Linux, pilihan tema desktop, serta tayangan 10 slide fitur beranimasi selama proses salin berlangsung.

Tidak ada satu byte pun diubah di disk sebelum Anda menekan Pasang pada langkah ke-4.

#BuitenzorgOS #osdev #installer #Limine

**Teks alternatif:** Lukisan kompas dan astrolab kuningan di tepi kolam teratai Bogor; tangkapan layar asli pemasang Pasang Buitenzorg menampilkan pengaturan partisi dengan deteksi multi-boot Windows serta tayangan fitur beranimasi.

## Delapan game, buatan sendiri

![](40-nes-arcade.png)

Emulator NES 6502/PPU/APU bawaan kini hadir dengan **8 kartrid homebrew orisinal** buatan sendiri (platformer, run-and-gun, pertahanan tank, panah balon, arena bom, labirin titik, beat 'em up jalanan, serta *Lebah Kebun*), mode garis pindai CRT, dan dukungan gamepad USB — ditemani Ular multi-level dan Ranjau multi-ukuran yang mulus.

Tanpa ROM komersial, 100% kode orisinal.

#BuitenzorgOS #NES #6502 #homebrew #osdev

**Teks alternatif:** Lukisan beranda senja Bogor dengan stik konsol klasik dan kartrid warna-warni di samping lentera kuningan; tangkapan layar asli menampilkan emulator NES dengan rak 8 kartrid menjalankan Lebah Kebun.

## Konsol modern, penuh warna

![](41-modern-console.png)

Kenalkan **Konsol** baru dan mesin terminal kernel di Buitenzorg OS — dirancang setara dengan Windows Terminal dan terminal modern:

- **Multi-tab** (`Ctrl+T`, `Ctrl+Tab`, `Ctrl+Shift+W`) dengan tata ulang teks otomatis saat jendela diubah ukurannya
- **Warna 24-bit TrueColor**, tebal/miring/garis bawah bergelombang, **dukungan gambar Sixel**, dan emoji warna Twemoji
- **16 skema warna bawaan** (*Kebun*, *Dracula*, *Gruvbox*, *Nord*, *Solarized*, *Campbell*, ...) plus **impor langsung skema JSON Windows Terminal** (`terminal impor`)
- `System.Console` + `termios` + `TIOCGWINSZ` penuh: **Spectre.Console**, **PrettyConsole**, dan **RazorConsole** berjalan tanpa ubahan

Coba langsung: `run mkonsol` (atau tanamkan `TerminalView` langsung di dalam aplikasi Buitenzorg.UI Anda).

#BuitenzorgOS #terminal #dotnet #SpectreConsole #osdev

**Teks alternatif:** Lukisan ruang konservatori senja Bogor dengan lentera kaca patri dan kunang-kunang; dua tangkapan layar QEMU asli menampilkan Konsol multi-tab beserta panel skema warna dan tabel grafik Spectre.Console penuh warna.

## Ekosistem aplikasi pihak ketiga (`Buitenzorg-Apps`)

![](42-third-party-ecosystem.png)

Sebuah sistem operasi hidup berkat ekosistem aplikasinya. Kini hadir repositori resmi aplikasi pihak ketiga & komunitas — **Buitenzorg-Apps** — siap menampung karya kreator, porter, dan komunitas untuk meramaikan Buitenzorg OS!

Rilis perdana unggulan: **Adwam v1.44** (pendamping ibadah Muslim 100% offline yang diport ke C# .NET 10 JIT — jadwal shalat Kemenag & global, kompas kiblat, 75.561 masjid OSM offline, 406 doa Arab RTL via `rustybuzz`, audio Opus, serta hafalan Leitner; 34/34 uji lulus di QEMU), ditemani **Buitenzorg App Browser** lintas OS (Windows, macOS, Linux).

Jelajahi atau kirimkan aplikasi buatan Anda di:
https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg-Apps

#BuitenzorgOS #OpenSource #dotnet #AvaloniaUI #osdev

**Teks alternatif:** Lukisan pelataran kebun raya Bogor yang cerah dengan pondok-pondok pengrajin mengelilingi paviliun kaca; tangkapan layar asli menampilkan Adwam berjalan native di Buitenzorg OS beserta Buitenzorg App Browser lintas platform.

## Satu paket. Semua bahasa.

![](43-polyglot-packages.png)

Tulis aplikasi Anda memakai **C# / .NET**, **Blood**, **Rust**, **Zig**, **C**, **JavaScript**, **TypeScript**, **Python**, atau **HTML Web** — lalu distribusikan ke seluruh pengguna Buitenzorg OS dalam **satu berkas `.bzpkg` universal**.

- Kemas langsung dari CLI (`bz pack my-app`), **Buitenzorg Studio (`F8`)**, **VS Code**, atau **Magic App Generator**
- Satu berkas `.bzpkg` mampu memuat biner **x86-64, ARM64, dan RISC-V** sekaligus (`@x86_64/`, `@aarch64/`, `@riscv64/`)
- **Verifikasi SHA-256 + tanda tangan Ed25519** serta rincian izin berbahasa lugas di **Pemasang** sebelum satu byte pun dipasang
- Pasang dari **Berkas** (klik ganda), **Pasar**, flashdisk USB, atau `bz install` / `bz deploy`

#BuitenzorgOS #Polyglot #BloodLang #rustlang #dotnet #osdev

**Teks alternatif:** Lukisan dermaga kayu Bogor bermandikan cahaya pagi dengan peti bambu berpita zamrud dan segel lilin serta anggrek emas; tangkapan layar asli Pemasang membuka berkas .bzpkg berdampingan dengan daftar bahasa C#, Blood, Rust, Zig, C, JS/TS/Python, dan Web Apps.

## BloodHeroUI, native & tajam.

![](44-blood-heroui.png)

Aplikasi berbahasa **Blood** di Buitenzorg OS kini memiliki pustaka UI native yang lengkap dan bertipe kuat: **[BloodHeroUI](https://github.com/Porabuild/BloodHeroUI)** (lisensi Apache-2.0, karya Porabuild), dimigrasikan ke Blood v0.0.24 dan terhubung langsung ke kompositor Buitenzorg melalui `libbz.a` — tanpa driver GPU khusus maupun X11/Wayland.

- **74 kontrol UI bertipe kuat** — tombol, tab, lencana, kartu, cincin progres, spinner, sakelar, input, dialog modal, popover, tabel, hingga notifikasi
- **245 ikon vektor Lucide** digambar langsung oleh rasterizer SDF kurva Bézier kuadratik + busur lingkaran
- **7 tema warna OKLCH** dengan perpindahan mode Gelap & Terang seketika (`theme_dark` / `theme_light`)
- **Teks TrueType tajam** dirender langsung oleh mesin `FONT_OP` kernel (`Plus Jakarta Sans` & `JetBrains Mono`)
- **Mulai dalam satu perintah**: `bz new hero-blood app-saya` menyiapkan proyek siap kompilasi; coba galeri interaktif bawaannya langsung di OS lewat `run heroui` (atau *Mulai → Multimedia → BloodHeroUI*)

#BuitenzorgOS #BloodLang #BloodHeroUI #UIDesign #osdev

**Teks alternatif:** Lukisan rumah kaca konservatori Bogor bermandikan cahaya matahari dengan bunga kembang sepatu merah tua dan dedaunan zamrud di atas meja jati ukir; dua tangkapan layar asli QEMU menampilkan BloodHeroUI berjalan native di Buitenzorg OS dalam tampilan Dark Mode serta grid ikon vektor Lucide dalam Light Mode, berdampingan dengan lencana 74 Kontrol, 245 Lucide, 7 Tema OKLCH, dan teks TrueType FONT_OP.
