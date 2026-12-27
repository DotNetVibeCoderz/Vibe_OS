# Tuntas (`v1.0.0`)

**Papan Kanban & Studio Timer Fokus Pomodoro resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, dan `System.Drawing` (`RustBCL Skia`).

![Tuntas Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.tuntas` |
| **Kategori** | `Productivity` (`PRODUKTIVITAS`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `System.Drawing` Skia) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (otomatis `Settings.LanguageKey` + toggle `ID`/`EN`) |
| **Tema** | Gelap (*Botanical Charcoal Teal*) & Terang (*Crisp Mint Slate*) |
| **Paket Installer** | [`packages/Productivity/Tuntas/tuntas.bzpkg`](../../../packages/Productivity/Tuntas/tuntas.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Papan Kanban 3 Kolom Interaktif**: *Akan Dikerjakan (To Do)*, *Sedang Berjalan (In Progress)*, dan *Selesai (Done)* lengkap tombol pindah cepat `←` / `→`, lencana prioritas (*Tinggi / Sedang / Rendah*), tag, tenggat waktu, filter prioritas, dan bilah progres penyelesaian.
- **Studio Fokus Pomodoro Terintegrasi**: Cincin hitung mundur melingkar anti-aliased (`RustBCL Skia`) untuk siklus **25 menit Fokus / 5 menit Istirahat Singkat / 15 menit Istirahat Panjang**, tertaut langsung dengan tugas fokus aktif di Kanban, plus penampil mini-timer di bilah atas.
- **Simpan Otomatis & Ekspor Markdown**: Persistensi otomatis ke `/disk/APPDATA/TUNTAS/BOARD.TNT` dan ekspor satu klik ke daftar centang Markdown (`TUNTAS.MD`).

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Papan Kanban 3 Kolom (Gelap · ID) | Studio Fokus Pomodoro — Cincin Skia (Gelap · ID) |
|---|---|
| ![Kanban Dark](docs/screenshot/01-kanban-dark.png) | ![Focus Dark](docs/screenshot/02-focus-dark.png) |
| **Kanban Board (Dark · English)** | **Papan Kanban (Mode Terang · ID)** |
| ![Kanban EN](docs/screenshot/03-kanban-en.png) | ![Kanban Light](docs/screenshot/04-kanban-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis](docs/architecture.md)
- [Panduan Pengguna](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)
