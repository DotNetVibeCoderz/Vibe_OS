# EyeSwitchControl — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk aksesibilitas inklusif di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Studio kendali aksesibilitas **disabilitas motorik** di Buitenzorg OS: papan ketik on-screen **Row-Column Single-Switch Scanning**, **dekoder kode Morse-ke-Teks penuh** (`A–Z` & `0–9`), simulator pelacak arah kepala & kedipan mata webcam CV, prediksi kata dwibahasa ID/EN, makro darurat cepat, & pelengkap kalimat AI Hibrida.
