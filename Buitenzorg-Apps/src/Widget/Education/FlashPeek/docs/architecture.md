# Arsitektur FlashPeek

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:FlashPeek, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

Dek dwibahasa bawaan memuat dua belas pertanyaan. Nilai dan posisi hanya berlaku untuk sesi aktif. Perpindahan bahasa tidak mengubah indeks.
