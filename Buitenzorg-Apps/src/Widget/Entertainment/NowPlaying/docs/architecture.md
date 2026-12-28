# Arsitektur NowPlaying

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:NowPlaying, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

LocalMedia.cs membaca hingga 100 judul dalam urutan nama. Batas per berkas 16 MiB audio dan 8 MiB sampul. MediaPlayer menerima panggilan Pump setiap 100 ms. Dua belas pita Goertzel memakai sampel PCM mono terbaru. Mode simulasi ditandai bila audio streaming tidak tersedia.
