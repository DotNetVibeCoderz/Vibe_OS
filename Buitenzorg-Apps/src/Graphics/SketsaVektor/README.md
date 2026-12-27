# SketsaVektor v1.0.0 — Studio Diagram, Flowchart & Vektor 2D

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Graphics` (`GRAPHICS`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + RustBCL Skia)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![SketsaVektor Architecture Dark](docs/screenshot/01-arch-dark.png)

## Ringkasan

**SketsaVektor** adalah studio diagram arsitektur, *flowchart*, dan ilustrasi vektor 2D untuk Buitenzorg OS. Didukung perender vektor anti-aliased **Skia** (`System.Drawing` pada RustBCL), SketsaVektor menyediakan 4 primitif bentuk (*Kotak*, *Kapsul*, *Keputusan/Belah Ketupat*, *Lingkaran*), konektor panah pintar berlabel, seret-lepas dengan *snap* kisi 10 px, inspektor objek & daftar lapisan, 3 templat siap pakai (*Arsitektur Sistem*, *Flowchart*, *Topologi Jaringan*), persistensi `.VKTR`, dan ekspor standar **SVG 1.1**.

## Fitur Utama

- **Kanvas Vektor Anti-Aliased (Skia)**: Render bentuk vektor presisi tinggi, konektor panah padat/putus-putus, pegangan seleksi 4 sudut, dan kisi bantu yang dapat dimatikan/nyalakan.
- **3 Templat Profesional**: *Arsitektur Sistem*, *Flowchart Pengujian*, dan *Topologi Jaringan* — siap langsung disunting dalam Bahasa Indonesia maupun Inggris.
- **Inspektor Objek & Daftar Lapisan**: Ubah teks label, pilih 6 palet warna aksen, hubungkan simpul antar-objek, atau seret objek langsung di kanvas dengan *snap* 10 px.
- **Persistensi `.VKTR` & Ekspor `.SVG` 1.1**: Simpan ke `/ram/SketsaVektor/DIAGRAM.VKTR` atau ekspor vektor bersih `DIAGRAM.SVG` berstandar W3C lengkap dengan `<marker>` panah.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Diagram Arsitektur Gelap (ID) | Flowchart Pengujian Gelap (ID) |
| --- | --- |
| ![Arch Dark](docs/screenshot/01-arch-dark.png) | ![Flowchart Dark](docs/screenshot/02-flowchart-dark.png) |

| Topologi Jaringan English (EN) | Diagram Arsitektur Terang (ID) |
| --- | --- |
| ![Network EN](docs/screenshot/03-arch-en.png) | ![Arch Light](docs/screenshot/04-arch-light.png) |

## Instalasi & Menjalankan

```bash
bz install sketsavektor
run sketsavektor

# Uji mandiri
dotnet run --project src/Graphics/SketsaVektor/SketsaVektor.csproj -c Release -- --selftest
run sketsavektor --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Graphics/SketsaVektor/README.md](../../../packages/Graphics/SketsaVektor/README.md) (`119,679 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
