# TripGenius — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `src/Shared/Assistant` (`Desk.cs` & `Models.cs` untuk `LocalChatClient` GGUF, `AiProviders` OS Vault, & `OpenAIChatClient` manual).
- **Ringkasan**: Perencana perjalanan & anggaran wisata berbasis AI Hibrida (`Local GGUF` + `Brankas OS` / `Manual Cloud`): susun rute harian terklaster per wilayah (*Bogor & Puncak*, *Yogyakarta*, *Bali Halal*, *Bandung*) selama 1–5 hari untuk 1–6 orang dalam 3 gaya anggaran (*Hemat*, *Seimbang*, *Nyaman*), rincian biaya Hotel/Kuliner/Transport/Tiket + 10% cadangan, daftar perlengkapan, ekspor `.MD`, & konsultasi AI.
