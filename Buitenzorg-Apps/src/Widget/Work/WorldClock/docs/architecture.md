# Arsitektur WorldClock

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:WorldClock, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

WIB, WITA, WIT dan Tokyo memakai selisih UTC tetap. London dan New York memakai aturan perubahan jam musiman modern yang tertanam. Model tidak mencakup hari libur atau perubahan aturan mendatang. Indikator siang memakai rentang 06.00–18.00.
