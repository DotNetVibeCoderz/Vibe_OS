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
