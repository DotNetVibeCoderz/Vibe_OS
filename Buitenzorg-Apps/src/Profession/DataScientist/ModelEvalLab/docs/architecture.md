# ModelEvalLab — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Data Scientist di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs`).
- **Ringkasan**: Laboratorium evaluasi performa & keadilan model Machine Learning: bandingkan 3 model kandidat (*Logistic Baseline*, *Random Forest v2*, *Gradient Boosted*), ubah **threshold klasifikasi (`0.25–0.80`)** real-time, hitung **Confusion Matrix `2×2`**, plot **kurva ROC & AUC Trapezoidal nyata**, *Feature Importance*, audit **Demographic Parity Fairness**, & ekspor Model Card `.MD`.
