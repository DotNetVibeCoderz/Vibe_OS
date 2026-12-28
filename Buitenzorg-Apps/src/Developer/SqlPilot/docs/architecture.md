# SqlPilot — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Studio kueri bahasa alami ke **SQLite 3** untuk pengembang berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): ubah pertanyaan manusia menjadi kueri `SELECT` aman dengan **Read-Only Guard** ketat (memblokir `DROP`/`DELETE`/`UPDATE`/`ALTER`), tampilkan tabel hasil & `EXPLAIN QUERY PLAN`, basis data **SQLite 3 asli (`SQLPILOT.DB`)**, & ekspor `.CSV`.
