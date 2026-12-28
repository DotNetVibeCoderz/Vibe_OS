# HomeFixAI — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Asisten diagnosis perbaikan rumah berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): panduan terstruktur untuk **AC (E1/menetes)**, **Listrik/MCB**, **Pipa & Keran**, **Mesin Cuci (OE/UE)**, & **Kulkas** — lengkap banner peringatan keselamatan wajib, dugaan penyebab, daftar perkakas, estimasi biaya DIY vs teknisi, ekspor ceklis `.TXT`, serta konsultasi AI.
