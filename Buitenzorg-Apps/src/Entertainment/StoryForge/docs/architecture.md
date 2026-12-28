# StoryForge — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Permainan fiksi interaktif & **Dungeon Master** berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): jelajahi 3 dunia (*Rimba Pusaka Nusantara*, *Misteri Kota Hujan 1928*, *Stasiun Orbit Garuda*) dengan status karakter (`HP`/`Energi`/`Koin`), tas inventaris, pilihan bercabang ber-dadu **D20**, simpan kronik `.MD`, & narasi lanjutan AI DM.
