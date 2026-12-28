# BrailleStudio — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk aksesibilitas inklusif di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Studio literasi **Braille 6-titik (ID & English UEB Grade 1)** di Buitenzorg OS: transliterasi dua arah Latin ↔ sel Braille Unicode (`U+2800–U+283F`), visualisasi matriks titik taktil `2×3` besar langsung di layar, **papan ketik Perkins 6-tombol (`F/D/S` + `J/K/L`)**, ekspor embosser standar **`.BRF`**, & tutor AI Hibrida.
