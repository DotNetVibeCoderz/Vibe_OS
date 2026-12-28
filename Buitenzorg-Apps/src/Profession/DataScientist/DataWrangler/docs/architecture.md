# DataWrangler — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Data Scientist di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs`).
- **Ringkasan**: Studio Exploratory Data Analysis (**EDA**) & pembersihan dataset tabular untuk Data Scientist: profil statistik lengkap tiap kolom (`Missing`, `Mean`, `Median`, `StdDev`, `IQR Outlier 1.5×`), **Heatmap Korelasi Pearson $r$ `4×4`**, operasi cleaning 1-klik (**Imputasi Median**, **Hapus Duplikat**, **Winsorize Outlier**), & ekspor `.CSV` bersih + laporan `.MD`.
