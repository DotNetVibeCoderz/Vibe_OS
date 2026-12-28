# VisionCaption — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Pengelola galeri foto & generator **Alt-Text Aksesibilitas** berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): pratinjau palet warna dominan, tag semantik otomatis, **pencarian foto berbahasa alami dwibahasa ID/EN** (*'matahari terbenam'*, *'kebun'*, *'night'*), salin Alt-Text 1-klik, & ekspor katalog `.CSV`.
