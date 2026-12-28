# DyslexiaReader — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk aksesibilitas inklusif di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Pembaca dokumen ramah **disleksia & ADHD** di Buitenzorg OS: mode **Bionic Reading** (jangkar awal kata), **Reading Ruler** penggaris fokus anti-loncat baris, **4 palet kertas rendah-silau** (*Krem Hangat*, *Mint Lembut*, *Biru Tenang*, *Gelap Fokus*), pemecah suku kata ID/EN, spasi baris lebar `+45%`, tempo baca `.WAV`, & penyederhana *Easy-Read* AI.
