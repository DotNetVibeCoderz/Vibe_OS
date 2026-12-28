# Model dan batasan

Core/Planner.cs membandingkan tiga urutan kelompok, dua prioritas rotasi horizontal, dan dua cara membagi ruang kosong. Boks pertama ditempatkan di ruang terdepan yang cukup besar. Jika beberapa ruang sama dekatnya, algoritma memilih volume ruang terkecil. Ruang di atas boks dibatasi oleh luas alas penyangganya.

Pemilihan rencana memaksimalkan volume terisi, kemudian jumlah boks. Heuristik ini tidak menjamin optimum global. Rencana digeser ke tengah sepanjang X dan diurutkan menurut X, Z, lalu Y. UI/Scene.cs memproyeksikan tiga sisi setiap boks ke bidang gambar. UI/LoadView.cs menggambar ulang saat data, ukuran, tema, atau langkah berubah.

| Profil simulasi | Ruang cm | Muatan kg | Posisi F/R cm |
|---|---|---:|---|
| 20 ft | 590 × 235 × 239 | 22000 | 45 / 545 |
| 40 ft | 1203 × 235 × 239 | 25000 | 100 / 1103 |
| Truk | 420 × 200 × 205 | 3500 | 40 / 355 |

Reaksi belakang dalam kg ekuivalen dihitung dengan menjumlahkan hasil kali massa setiap boks dan jarak pusatnya dari tumpuan depan, lalu membagi jumlah tersebut dengan jarak antartumpuan. Reaksi depan adalah selisih massa total dan reaksi belakang. Angka negatif menandakan pusat massa berada di luar bentang model.
