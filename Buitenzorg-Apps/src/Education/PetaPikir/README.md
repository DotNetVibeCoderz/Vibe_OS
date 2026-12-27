# PetaPikir v1.0.0 — Studio Peta Pikiran (Mind Map) & Kerangka Konsep

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Education` (`EDUCATION`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + RustBCL Skia)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![PetaPikir Mind Map Dark](docs/screenshot/01-osmap-dark.png)

## Ringkasan

**PetaPikir** adalah studio *Mind Map* visual dan kerangka konsep terstruktur untuk belajar, riset, dan perencanaan di Buitenzorg OS. Menggunakan tata letak radial seimbang dengan kurva **Bezier kubik anti-aliased (Skia)**, PetaPikir menyediakan dua tampilan tersinkronisasi (**Peta Visual** dan **Kerangka Teks**), 3 templat bawaan (*Buitenzorg OS*, *Belajar STEM*, *Peluncuran Produk*), penyuntingan & penambahan cabang interaktif, penyimpanan `.PMAP`, dan ekspor otomatis ke berkas **Markdown (`.MD`)**.

## Fitur Utama

- **Cabang Organik Kurva Bezier (Skia)**: Tata letak radial otomatis anti-tumpang-tindih dengan pewarnaan cabang per topik utama.
- **Tampilan Ganda (Peta Visual + Kerangka Teks)**: Beralih seketika antara peta pikiran grafis dan kartu kerangka terstruktur siap ekspor Markdown.
- **3 Templat Terkurasi**: *Buitenzorg OS*, *Belajar STEM*, dan *Peluncuran Produk* (tersedia penuh dalam Bahasa Indonesia & Inggris).
- **Persistensi `.PMAP` & Ekspor `.MD`**: Simpan peta ke `/ram/PetaPikir/PETA.PMAP` dan ekspor hierarki `# / ## / -` ke `/ram/PetaPikir/OUTLINE.MD`.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Peta Pikiran Buitenzorg OS (Gelap · ID) | Tampilan Kerangka Teks Markdown (Gelap · ID) |
| --- | --- |
| ![OS Map Dark](docs/screenshot/01-osmap-dark.png) | ![Outline Dark](docs/screenshot/02-outline-dark.png) |

| STEM Study Mind Map (Dark · EN) | Peluncuran Produk (Terang · ID) |
| --- | --- |
| ![STEM EN](docs/screenshot/03-stem-en.png) | ![Light ID](docs/screenshot/04-map-light.png) |

## Instalasi & Menjalankan

```bash
bz install petapikir
run petapikir

# Uji mandiri
dotnet run --project src/Education/PetaPikir/PetaPikir.csproj -c Release -- --selftest
run petapikir --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Education/PetaPikir/README.md](../../../packages/Education/PetaPikir/README.md) (`135,172 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
