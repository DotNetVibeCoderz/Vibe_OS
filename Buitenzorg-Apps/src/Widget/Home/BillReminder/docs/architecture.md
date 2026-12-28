# Arsitektur BillReminder

Program.cs memuat logika widget. src/Widget/Shared/Tile.cs membuat jendela widget:BillReminder, menangani input dan memeriksa perubahan setiap detik. Theme.cs mengadaptasi tema GudangWMS.

BILLS.TXT menyimpan nama, tanggal bulanan dan tahun-bulan pelunasan. Tanggal 31 bergeser ke akhir bulan pendek. Warna emas muncul dalam tiga hari terakhir, merah untuk keterlambatan.
