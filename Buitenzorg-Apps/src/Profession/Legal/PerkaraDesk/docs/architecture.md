# Arsitektur PerkaraDesk

Core/Registry.cs menyimpan hingga 64 nomor unik dan 100 referensi dokumen di tabel matters dan exhibits pada /disk/APPDATA/PERKARADESK/CASES.DB. Salinan mendapat nama E0001 sampai E0100 dengan ekstensi asli. UI/CaseView.cs menampilkan selisih hari kalender terhadap tanggal perangkat dan mengekspor draf terpisah D001.TXT sampai D999.TXT. Draf tidak otomatis menjadi lampiran.
