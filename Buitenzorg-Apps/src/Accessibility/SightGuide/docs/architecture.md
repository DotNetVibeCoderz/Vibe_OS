# SightGuide — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk aksesibilitas inklusif di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Asisten aksesibilitas **tuna netra & low vision** berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): narasi adegan kamera arah jam (*clock-face*), **detektor nominal uang Rupiah & USD** berbasis warna, **kaca pembesar OCR kontras tinggi `2×/4×/8×`**, nada panduan audio **`.WAV`**, & laporan `.TXT`.
