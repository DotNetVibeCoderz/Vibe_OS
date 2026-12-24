# Wadah (kontainer)

Wadah menjalankan program di salinan sistemnya sendiri. Program di dalamnya melihat
program, pustaka, dan font milik sistem, tetapi tidak melihat milik Anda: berkas,
akun, kunci, data aplikasi lain, disk lain, maupun program yang sedang berjalan.
Apa pun yang ditulis, diubah, atau dihapusnya tetap tinggal di wadah itu. Pakailah
untuk mencoba program yang belum Anda percaya, menjalankan program yang sama dua kali
dengan pengaturan terpisah, atau membatasi program yang rakus memori atau CPU.

```text
wadah coba mnotes                         # sekali pakai: hilang begitu programnya selesai
wadah buat kerja                          # wadah yang menetap
wadah jalan kerja mnotes                  # jalankan program di dalamnya
wadah isi kerja                           # apa saja yang berubah di dalamnya
wadah hapus kerja                         # hapus beserta seluruh isinya
```

Jendela milik wadah diawali namanya: `[kerja] Catatan`.

## Apa yang boleh dilakukannya

Bawaannya ketat: tanpa jaringan, memori 512 MiB, 32 program, cakram 256 MiB, suara
boleh. Pilihan berikut dipakai bersama `buat`, `coba`, dan `atur` (mengubah
belakangan):

| pilihan | arti |
|---|---|
| `--net=on`, `--net=off` | jaringan nyala, atau mati |
| `--net=api.github.com,quran.com` | hanya host ini beserta subdomainnya |
| `--mem=MIB` | memori semua programnya bersama-sama |
| `--cpu=PERSEN` | jatah dari satu CPU; `50` setengah CPU, `200` dua CPU |
| `--proses=N` | jumlah program sekaligus |
| `--cakram=MIB` | sebanyak apa ia boleh menulis |
| `--izin=audio,microphone,devices,ai.llm,ai.cloud` | izin; daftar ini menggantikan yang lama |
| `--lihat=/disk/MUSIK` | perlihatkan sebuah folder atau berkas, baca saja |
| `--bagi=/disk/PROYEK` | berbagi folder, baca dan tulis |
| `--berkas` | perlihatkan semua berkas Anda di `/disk`, baca saja |
| `--klip` | berbagi papan klip |

`0` berarti tanpa batas. Mengubah pengaturan, akun, paket, dan program lain tidak
pernah diizinkan dari dalam, dan rahasia sistem (akun, kunci Wi-Fi dan SSH, brankas,
log) tidak bisa dibagikan.

```text
wadah buat uji --net=quran.com --mem=256 --cpu=50
wadah atur uji --lihat=/disk/MUSIK
wadah info uji                            # batas, pemakaian sejauh ini, programnya
wadah jeda uji ; wadah lanjut uji         # bekukan, lalu jalankan lagi
wadah stop uji                            # akhiri programnya, berkasnya tetap ada
```

## Berkas

```text
wadah masuk kerja DATA.CSV /disk/DATA.CSV     # salin berkas ke dalam
wadah ambil kerja /disk/HASIL.TXT .           # salin berkas keluar
wadah salin kerja cadangan                    # gandakan, juga sebagai cadangan
wadah reset kerja                             # kosong lagi, pengaturannya tetap
```

`wadah isi` menandai tiap berkas: `+` baru, `~` menggantikan berkas sistem, `-` dihapus.

Programnya melihat `/disk` sebagai dua lapis: milik wadah sendiri
(`/disk/WADAH/NAMA/DISK`) di atas milik sistem. Membaca bisa tembus ke sistem; menulis
masuk ke lapisan wadah, dan berkas sistem yang ditambahi disalin dulu ke sana.
Menghapus berkas sistem hanya menyembunyikannya. `/ram` adalah folder milik wadah
itu sendiri.

## Batasan

- Yang dipisahkan adalah program, bukan kernel: semua wadah memakai kernel, layar, dan
  suara yang sama, serta pengaturan yang boleh dibacanya. Untuk kernel terpisah ada
  [mesin virtual](ai-power.id.md).
- Ini bukan image Docker atau OCI: Buitenzorg tidak menjalankan program Linux.
- Memori yang dihitung adalah kode dan yang dialokasikan program, bukan jendela atau
  penyangga di kernel.
- `--net=HOST` bekerja lewat layanan nama. Program yang menyambung ke sebuah alamat
  tanpa mencari namanya lebih dulu ditolak; host yang alamatnya dipakai bersama (CDN)
  ikut meloloskan host lain di alamat itu. Menerima sambungan dan UDP butuh `--net=on`.
- Folder bawaan sistem tidak bisa diganti namanya dari dalam.
- Paket (`bz install`) terpasang di sistem, bukan di satu wadah; jalankan di dalam wadah
  dengan `wadah jalan`. Izin paketnya sendiri tetap berlaku.

Kodenya: `kernel/bzkernel/src/container.rs`. `MILESTONE: WADAH OK` di setiap boot
self-test: sebuah program ring 3 (`userland/rust/cage.rs`) mencoba 46 operasi dari
dalam, lalu batas CPU dan jedanya diukur.
