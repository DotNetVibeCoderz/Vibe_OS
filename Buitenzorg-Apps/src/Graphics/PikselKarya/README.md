# PikselKarya v1.0.0 — Studio Pixel Art 16×16 & Animator Sprite 4-Frame

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Graphics` (`GRAPHICS`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + RustBCL Skia)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![PikselKarya Robot Dark](docs/screenshot/01-robot-dark.png)

## Ringkasan

**PikselKarya** adalah studio seni piksel 16×16 dan animator *sprite* 4-frame untuk kreator gim indie dan desainer ikon di Buitenzorg OS. Dilengkapi 4 alat lukis (*Pena*, *Penghapus*, *Isi Ember BFS*, *Pipet*), mode **Simetri-X**, **Kisi**, dan **Onion Skin** (*kulit bawang*), palet 16 warna Nusantara, pratinjau animasi 7× interaktif, 3 *sprite* animasi 4-frame siap pakai (*Robot Buitenzorg*, *Kujang Emas*, *Garuda/Phoenix*), *Undo* multi-langkah, persistensi `.PXL`, dan ekspor *sprite sheet* **PNG** resolusi 8× (`512×128`).

## Fitur Utama

- **Kanvas Piksel 16×16 Interaktif**: Klik atau seret untuk melukis piksel di atas latar catur transparansi dengan garis bantu Simetri-X dan kisi opsional.
- **Alat Lengkap**: *Pena*, *Penghapus*, *Isi Ember* (*BFS Flood-Fill*), *Pipet Warna*, *Onion Skin*, dan *Undo* bertumpuk.
- **Lini Masa 4-Frame & Pratinjau Animasi 7×**: Sunting 4 frame independen (`F1`–`F4`) dan putar animasi langsung di panel kanan.
- **3 Sprite Animasi Bawaan**: *Robot Buitenzorg* (mata berkedip & pendorong menyala), *Kujang Emas* (kilau bergerak), dan *Garuda/Phoenix* (sayap mengepak).
- **Persistensi `.PXL` & Ekspor `.PNG`**: Simpan ke `/ram/PikselKarya/SPRITE.PXL` dan ekspor *sprite sheet* 4-frame ke `SPRITESHEET.PNG` (`512×128`).

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Robot Buitenzorg 4-Frame (Gelap · ID) | Kujang Emas Berkilau (Gelap · ID) |
| --- | --- |
| ![Robot Dark](docs/screenshot/01-robot-dark.png) | ![Kujang Dark](docs/screenshot/02-kujang-dark.png) |

| Phoenix + Mirror-X (Dark · EN) | Robot Buitenzorg (Terang · ID) |
| --- | --- |
| ![Phoenix EN](docs/screenshot/03-phoenix-en.png) | ![Robot Light](docs/screenshot/04-robot-light.png) |

## Instalasi & Menjalankan

```bash
bz install pikselkarya
run pikselkarya

# Uji mandiri
dotnet run --project src/Graphics/PikselKarya/PikselKarya.csproj -c Release -- --selftest
run pikselkarya --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Graphics/PikselKarya/README.md](../../../packages/Graphics/PikselKarya/README.md) (`134,367 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
