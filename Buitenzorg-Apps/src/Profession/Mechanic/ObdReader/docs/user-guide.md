# ObdReader — Panduan Pengguna

1. **Tab Telemetri Live**: Pilih profil uji (*Idle*, *Kota*, *Tol*, *Uji Kerusakan*) atau hubungkan adapter ELM327 UART, klik **Sample ECU (`Space`)** untuk memperbarui grafik, dan pantau 8 bacaan PID live di panel kanan.
2. **Tab Kode DTC**: Klik salah satu kode aktif (mis. `P0301`, `P0171`, `P0420`) untuk membaca penyebab umum, langkah perbaikan mekanik, dan data *Freeze-Frame*. Gunakan **Hapus Kode DTC (Mode 04)** setelah perbaikan selesai untuk mematikan lampu MIL.
3. **Tab Riwayat SQLite**: Tinjau seluruh log diagnosis VIN dari `OBDLOG.DB`, simpan snapshot baru, atau ekspor laporan `.CSV`.
