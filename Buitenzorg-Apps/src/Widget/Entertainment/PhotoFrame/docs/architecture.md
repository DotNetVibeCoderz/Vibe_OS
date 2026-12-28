# Arsitektur PhotoFrame

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:PhotoFrame, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

LocalMedia.cs memindai hingga 100 berkas BMP, PNG, JPEG atau GIF di satu folder. Picture merender frame pertama dengan rasio asli, hingga 8 MiB per berkas. PATH.TXT menyimpan folder pilihan. Gunakan folder pengguna yang diizinkan OS.
