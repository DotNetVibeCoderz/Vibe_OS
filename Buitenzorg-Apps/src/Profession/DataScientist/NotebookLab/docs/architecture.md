# NotebookLab — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Data Scientist di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs`).
- **Ringkasan**: Studio notebook komputasi data multi-sel bergaya **Jupyter** di Buitenzorg OS: gabungkan sel Markdown & sel kode vektor statistik (`x = [12, 15, ...]`, `mean`, `std`, `corr`, `linreg`, `zscore`) dengan eksekusi live pure-C#, visualisasi grafik batang mini, & ekspor asli format **Jupyter Notebook v4 (`.IPYNB`)**.
