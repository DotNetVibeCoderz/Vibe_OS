# Al-Qur'an (`mquran`)

Pembaca Al-Qur'an untuk Buitenzorg OS. Isinya teks Uthmani lengkap dengan
harakat, terjemahan Indonesia dan Inggris, pencarian, indeks surah dan juz,
tanda (bookmark), pengaturan huruf, serta murattal per ayat yang diputar
langsung dari internet.

Buka dari **Mulai > Kantor > Al-Qur'an**, folder **Managed Apps**, atau
terminal: `run mquran`.

![Ayat Kursi dengan tema Isya](img/quran/quran-isya.png)

| | |
|---|---|
| ![Tema Subuh, Ya-Sin](img/quran/quran-subuh.png) | ![Murattal sedang diputar](img/quran/quran-playing.png) |
| ![Pencarian](img/quran/quran-search.png) | ![Pengaturan bacaan](img/quran/quran-settings.png) |

## Membaca

- **Indeks** (kiri) punya empat tab:
  - **Surah:** 114 surah beserta nama Arabnya.
  - **Juz:** 30 juz, masing-masing dengan rentang ayatnya.
  - **Tanda:** ayat-ayat yang Anda tandai.
  - **Hasil:** hasil pencarian.

  Penanda emas meluncur ke surah yang sedang dibaca.
- **Halaman baca:**
  - Setiap surah dibuka dengan kepala surah beriluminasi: nama surah dalam
    kartus emas, artinya, jumlah ayat, dan Makkiyah/Madaniyah.
  - Basmala menyusul di bawahnya (kecuali At-Taubah).
  - Setiap ayat menampilkan teks Arab, lalu terjemahan Indonesia dan Inggris.
- Hanya baris yang tampil yang diukur dan digambar, jadi surah panjang terbuka
  secepat surah pendek. Roda tetikus menggulir dengan halus.
- **Pintasan papan ketik:**

  | Tombol | Fungsi |
  |---|---|
  | **Atas/Bawah**, **PgUp/PgDn** | menggulir |
  | **Kiri/Kanan** | surah sebelumnya / berikutnya |
  | **Spasi** | putar / jeda |
  | **B** | menandai ayat teratas |
  | **/** | ke kotak pencarian |
  | **Esc** | menutup pengaturan |
- Arahkan tetikus ke sebuah ayat untuk memunculkan aksinya:
  - **putar dari sini**;
  - **tandai** (ikon pita "meletup");
  - **salin**: teks Arab, kedua terjemahan, dan alamatnya, misalnya
    "(QS Al-Baqarah 2:255)".
- **Jendela sempit** (di bawah 640 px) hanya menampilkan halaman baca. Tombol
  menu di kiri atas memunculkan indeks lagi.

![Jendela sempit](img/quran/quran-compact.png)

## Pencarian

Ketik di kotak bagian atas indeks; hasil muncul setelah jeda singkat. Yang bisa
dicari:

- **Alamat**, misalnya `2:255`, `2 255`, atau `36`, langsung membuka ayat atau
  surah itu. **Enter** membuka hasil pertama.
- **Nama surah**, dengan atau tanpa "al-" (`baqarah`, `Yasin`), atau artinya
  (`sapi`, `the cow`).
- **Teks Arab**, dengan atau tanpa harakat. Pencarian memakai teks
  *simple-clean* Tanzil, dan variasi alif, ya, ta marbutah, serta hamzah
  disamakan. Jadi `الحي القيوم` menemukan 2:255 dan 3:2.
- **Kata dalam terjemahan** (minimal tiga huruf), dalam bahasa Indonesia dan
  Inggris, setelah terjemahan diunduh.

## Pengaturan (Aa)

- **Tema:**
  - *Isya*: gelap, perpaduan malakit dan emas iluminasi.
  - *Subuh*: terang, nuansa seladon.

  Tombol matahari/bulan di bilah atas juga mengganti tema.
- **Huruf Arab** (setiap pilihan punya contoh langsung):
  - **Scheherazade New** (bawaan): dirancang SIL agar mudah dibaca, dengan
    ruang harakat yang lega.
  - **Amiri Quran**: Naskh klasik.
  - **Noto Naskh Arabic**: lebih ringkas.

  **Ukuran huruf Arab** dapat diatur dari 20 sampai 64 px.
- **Terjemahan:** Indonesia (Kemenag RI) dan Inggris (Saheeh International)
  bisa dinyalakan atau dimatikan masing-masing, dan ukurannya diatur 12–24 px.
  Bila belum ada, tersedia tombol untuk mengunduhnya (±2 MB, sekali saja).
- **Qari:** pilih salah satu dari 15 qari, antara lain Alafasy, As-Sudais,
  Asy-Syuraim, Al-Muaiqly, Al-Husary, Al-Minsyawi, dan Abdul Basit.
- **Pemutaran:** lanjut otomatis ke ayat berikutnya, dan ulangi tiap ayat
  1–4 kali.

## Murattal

Ada tiga cara memutar:

- tombol **Putar surah** di kanan atas;
- tombol putar pada sebuah ayat;
- tombol putar besar di bilah pemutar ("Lanjutkan" memutar dari tempat terakhir
  Anda membaca).

Ayat yang sedang diputar diberi latar emas lembut dan garis progres, dan
halaman ikut bergulir mengikutinya. Ayat berikutnya diunduh selagi ayat ini
diputar.

Audio berasal dari **CDN Islamic Network** (`cdn.islamic.network`, sumber audio
alquran.cloud): satu MP3 per ayat, diakses lewat nomor ayatnya dalam seluruh
mushaf. Waktu muatnya biasanya ±0,1 detik per ayat. Perangkat perlu terhubung ke
jaringan (Ethernet atau Wi-Fi). Setiap ayat yang sudah pernah didengar disimpan
di `/disk/APPDATA/MQURAN/AUDIO/<qari>/`, sehingga bisa diputar lagi tanpa
internet.

**Satu surah penuh untuk didengar offline:** bagian Qari di lembar Aa punya
tombol **Unduh murattal &lt;surah&gt;**. Tombol ini mengambil semua ayat surah
yang sedang dibuka, dengan qari pilihan, di thread latar. Garis emas
menunjukkan progresnya; ketuk lagi untuk membatalkan. Ayat yang sudah pernah
didengar dilewati. Setelah unduhan selesai, indeks menampilkan "offline" di
bawah surah itu. **Hapus rekaman** menghapus berkasnya lagi.

## Tafsir

Tombol keempat di setiap ayat (ikon buku), atau tombol **T** untuk ayat di
bagian atas halaman, membuka tafsir di lembar samping. Lembar itu menampilkan
ayatnya, terjemahannya, edisi tafsir, dan teks tafsirnya, dengan tombol ke
ayat sebelum dan sesudahnya; tombol itu juga menyeberang ke surah sebelum
atau sesudahnya. Ada tiga edisi:

| Edisi | Penulis | Bahasa |
|---|---|---|
| Tafsir Jalalayn | Jalaluddin al-Mahalli dan Jalaluddin as-Suyuti | Indonesia |
| Tafsir al-Muntakhab | Quraish Shihab dan tim | Indonesia |
| Tafsir al-Muyassar | Kompleks Raja Fahd | Arab |

Seperti terjemahan, tafsir tidak ikut dibundel. Tafsir diambil dari
`api.alquran.cloud`, satu surah per permintaan, lalu disimpan di
`/disk/APPDATA/MQURAN/TAFSIR/<edisi>/NNN.TXT`. Surah yang pernah dibuka sekali
bisa dibaca tanpa internet setelahnya. Jika tidak ada jaringan dan belum ada
salinan, lembar itu menjelaskannya dan menawarkan **Coba lagi**. Edisi yang
dipilih disimpan di `QURAN.CFG`.

## Penyimpanan

Teks mushaf hanya dibaca, tidak pernah diubah. Karena itu berkas biasa yang
diindeks di memori lebih cepat daripada database:

- Cukup satu kali baca berkas dan satu kali split; setelah itu setiap ayat
  diambil lewat indeks array, O(1).
- Pencarian hanya 6.236 panggilan `IndexOf` native atas string yang sudah ada
  di memori.
- SQLite justru akan menambah mesin SQL di runtime yang diinterpretasi, tanpa
  keuntungan.

Berkas yang dipakai:

| Lokasi | Isi |
|---|---|
| `/disk/QURAN/UTHMANI.TXT` | teks Uthmani Tanzil (dibundel, apa adanya) |
| `/disk/QURAN/SEARCH.TXT` | teks simple-clean Tanzil, untuk pencarian |
| `/disk/QURAN/META.TXT` | metadata surah dan juz |
| `/disk/QURAN/*.TTF` | Scheherazade New, Amiri Quran, Noto Naskh Arabic (OFL) |
| `/disk/APPDATA/MQURAN/ID.TXT`, `EN.TXT` | terjemahan, diunduh dari tanzil.net |
| `/disk/APPDATA/MQURAN/QURAN.CFG` | pengaturan, ayat terakhir dibaca, tanda |
| `/disk/APPDATA/MQURAN/AUDIO/` | murattal yang sudah pernah didengar atau diunduh (`S###.OK` menandai satu surah penuh) |
| `/disk/APPDATA/MQURAN/TAFSIR/` | tafsir yang pernah dibuka, satu berkas per surah dan edisi |

Sumber dan ketentuan lisensinya tercantum di
[assets/quran/README.md](../assets/quran/README.md). Terjemahan tidak ikut
dibundel dengan OS, karena Tanzil menyediakannya untuk penggunaan
non-komersial. Aplikasi mengunduhnya atas permintaan pengguna, atau saat
pertama kali dibuka.

## Cara dibuat

- **Buitenzorg.UI** menggambar jendelanya. Indeks, halaman baca, bilah pemutar,
  dan lembar pengaturan semuanya kontrol kustom. Semua animasi berjalan dengan
  satu timer 30 fps yang berhenti saat tidak ada yang bergerak:
  - penanda yang meluncur;
  - garis hover yang tumbuh;
  - ikon tanda yang meletup;
  - gulir halus;
  - lembar pengaturan dan toast.
- **System.Drawing** menggambar hal yang tidak bisa dilakukan teks kernel:
  - **Huruf Arab.** Di perangkat, System.Drawing milik RustBCL melakukan shaping
    paragraf kanan-ke-kiri dengan **rustybuzz** (algoritma HarfBuzz dalam Rust):
    bentuk sambung, ligatur seperti lam-alif, dan penempatan harakat lewat GPOS,
    sementara angka tetap kiri-ke-kanan.
  - Kepala surah beriluminasi, medali nomor, dan ikon anti-alias.

  Setiap gambar disimpan dalam cache. `DrawingContext.DrawImage` kini memotong
  gambar sesuai area clip, sehingga ayat yang setengah tergulir keluar layar
  tetap menampilkan bagian yang terlihat (memakai native host baru
  `WinBlitRgbaAt`).
- **Akhir ayat** ditandai ﴿n﴾ (kurung hias) pada Scheherazade dan Amiri, dan
  dengan medali U+06DD yang membungkus angka pada Noto Naskh.

Opsi saat membuka aplikasi (berguna untuk tautan dan tangkapan layar):
`--open 2:255`, `--theme light|dark`, `--search TEKS`, `--sheet`,
`--reciters`, `--tafsir 2:255`, `--play`, `--size L T`.

**Self-test:** `run mquran --selftest`, juga bagian dari
`managed --selftest all`. Self-test menjalankan 40 cek:

- data dan pencarian (alamat, nama, Arab dengan/tanpa harakat, terjemahan);
- terjemahan dan murattal dari server uji lokal;
- halaman baca, indeks, tanda, salin, dan pengaturan;
- mulai ulang aplikasi, gambar, dan murattal yang lanjut sendiri ke ayat
  berikutnya;
- unduhan satu surah (selesai, dibatalkan, dihapus, diingat setelah mulai
  ulang);
- tiga edisi tafsir (escape JSON, teks Arab, ayat berikutnya dari cache,
  baca offline, pesan galat tanpa jaringan);
- tata letak sempit.

Self-test lulus di .NET (`dotnet MQuran.dll --selftest`), di RustCLR
(`rustnet run MQuran.dll -- --selftest`, ±8 detik), dan di perangkat.

*Buitenzorg OS dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*
