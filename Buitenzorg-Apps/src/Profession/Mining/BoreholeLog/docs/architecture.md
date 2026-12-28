# Arsitektur BoreholeLog

Core/Section.cs menyimpan tabel settings dan layers pada /disk/APPDATA/BOREHOLELOG/BORE.DB. UI/SectionView.cs memberi warna berdasarkan nama litologi dengan enam warna berulang. Lapisan lolos bila kadar sama dengan atau melebihi batas. Kadar gabungan menggunakan jumlah hasil kali tebal dan kadar dibagi total tebal lolos. Volume simulasi menggunakan luas dikali rata-rata tebal lolos tiga lubang, termasuk lubang bernilai nol. Model mengabaikan kemiringan, elevasi, jarak, densitas dan faktor ekonomi.
