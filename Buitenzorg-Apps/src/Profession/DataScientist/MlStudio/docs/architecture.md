# MlStudio — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Data Scientist di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs`).
- **Ringkasan**: Studio desain pipeline Machine Learning visual bergaya **Azure Machine Learning Studio** untuk Data Scientist di Buitenzorg OS: rangkai 6 node visual (`Dataset → Clean NA → Z-Scale → Split → Train ML → Evaluate`), latih model **Linear Regression, Logistic Regression, & K-Means Clustering** pure-C# secara nyata, pantau kurva penurunan *loss* & metrik (`R²`, `RMSE`, `Accuracy`, `F1`, `SSE`), simpan eksperimen di **SQLite 3 asli (`MLSTUDIO.DB`)**, ekspor `.JSON`, & AI Copilot.
