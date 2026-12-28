# FitCoachAI — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Pelatih kebugaran & nutrisi pribadi berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): hitung **BMI**, **BMR**, **TDEE**, dan pembagian makro (*Protein/Karbo/Lemak*) sesuai tujuan (*Turun Berat*, *Bangun Otot*, *Bugar*), susun program latihan 4 hari adaptif (*Tanpa Alat*, *Dumbbell*, *Full Gym*), catat progres mingguan, ekspor `.MD`, & konsultasi AI FitCoach.
