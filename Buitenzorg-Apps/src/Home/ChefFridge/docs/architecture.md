# ChefFridge — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Asisten dapur berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): cocokkan bahan isi kulkas (alias ID & EN) terhadap 8 resep Nusantara & sehat dengan filter diet (*Halal*, *Vegetarian*, *Rendah Gula*, *Bebas Kacang*), kalkulasi kalori/protein/karbo/lemak per porsi, rencana menu 7 hari, ekspor daftar belanja `.TXT`, serta rekomendasi resep kustom dari AI Chef.
