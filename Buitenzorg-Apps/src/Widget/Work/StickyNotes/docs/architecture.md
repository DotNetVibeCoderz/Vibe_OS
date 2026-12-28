# Arsitektur StickyNotes

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:StickyNotes, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

NOTES.TXT menyimpan tema kertas dan hingga 60 baris, masing-masing diawali status centang. Lima tugas ditampilkan per halaman. Simpan data nonrahasia karena file berupa teks biasa.
