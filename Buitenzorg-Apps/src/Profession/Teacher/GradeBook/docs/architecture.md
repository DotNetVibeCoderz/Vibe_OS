# GradeBook — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Buku nilai kelas, presensi harian & analisis ketuntasan KKM untuk profesi Guru (*Teacher*): pembobotan otomatis *Tugas 25% / UTS 35% / UAS 40%*, ambang KKM interaktif, pelacak absensi *Hadir/Izin/Sakit/Alfa*, grafik histogram distribusi nilai & donat ketuntasan Skia, ekspor rapor `.CSV`, serta database **SQLite 3 asli (`GRADEBOOK.DB`)**.
