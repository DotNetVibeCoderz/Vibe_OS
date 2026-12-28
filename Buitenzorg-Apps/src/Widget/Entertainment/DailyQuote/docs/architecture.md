# Arsitektur DailyQuote

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:DailyQuote, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

Sembilan kartu lokal berisi renungan orisinal, peribahasa dan fakta. Selisih tanggal dari awal tahun 2000 menentukan posisi dalam siklus. Pergantian tanggal memuat kartu baru.
