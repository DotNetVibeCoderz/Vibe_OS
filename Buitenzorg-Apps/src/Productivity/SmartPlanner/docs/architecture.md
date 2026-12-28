# SmartPlanner — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Asisten perencana blok waktu harian berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): memecah daftar tujuan (`task:minutes`) menjadi blok fokus & jeda otomatis, mendeteksi kelebihan beban jadwal (*overload*), ekspor kalender **RFC 5545 `.ICS`** ke `/disk/DOCS/`, dan konsultasi rincian tugas dengan AI.
