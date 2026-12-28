# PodcastStudioAI — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Studio produksi podcast berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): susun naskah segmen siaran, hitung durasi & **Chapter Timestamps (`00:00`)** otomatis berdasarkan kecepatan bicara WPM, sintesis **Intro Jingle PCM 16-bit `.WAV`**, ekspor **Show-Notes Markdown `.MD`**, & draf naskah AI.
