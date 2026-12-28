# SignBridge — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk aksesibilitas inklusif di Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Aplikasi aksesibilitas untuk penyandang **tuna rungu dan tuna wicara** berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): pencocokan pola gestur 5 jari **BISINDO & ASL**, papan **Live Caption** huruf besar kontras tinggi, frasa cepat 1-ketuk, sinyal audio **TTS Cue PCM `.WAV`**, ekspor transkrip `.TXT`, & perapih kalimat AI.
