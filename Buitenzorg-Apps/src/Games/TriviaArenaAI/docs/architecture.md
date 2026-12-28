# TriviaArenaAI — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Arena kuis & trivia pesta dinamis berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): dukung **1–4 pemain lokal** bergantian, 8 soal kurasi 4 topik dwibahasa (*Sains*, *Nusantara*, *Teknologi*, *Seni*) berlevel kesulitan adaptif + bonus *streak* & penjelasan fakta instan, ekspor rekap `.TXT`, serta generator soal topik kustom via AI.
