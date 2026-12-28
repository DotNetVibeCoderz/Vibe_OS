# VoiceBoardAAC — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk aksesibilitas inklusif di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Papan komunikasi **Augmentatif & Alternatif (AAC)** berkode warna **Fitzgerald Key** untuk penyandang **disabilitas wicara & motorik**: grid simbol besar `3×3` lintas 4 profil (*Rumah*, *Medis*, *Sekolah*, *Darurat*), **Switch Scanning 1-Tombol**, basis data biner **SQLite 3 asli (`VOICEAAC.DB`)**, sinyal ucapan `.WAV`, & pelengkap kalimat AI Hibrida.
