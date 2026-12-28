# FeatureVault — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Data Scientist di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs`).
- **Ringkasan**: Pusat **MLOps Feature Store & Data Drift Monitor** untuk Data Scientist di Buitenzorg OS: registri fitur produksi persisten di **SQLite 3 asli (`FEATVAULT.DB`)**, kalkulasi nyata **PSI (Population Stability Index)** & **KS-Statistic (Kolmogorov-Smirnov)** antara *Training Baseline* vs *Live Production*, histogram ganda 6-bin, & ekspor audit `.MD`.
