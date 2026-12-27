# GrafikaMath v1.0.0 — Kalkulator Grafik 2D & Studio Eksplorasi Kalkulus

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Education` (`EDUCATION`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + RustBCL Skia)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![GrafikaMath Trigonometry Dark](docs/screenshot/01-graph-trig-dark.png)

## Ringkasan

**GrafikaMath** adalah kalkulator grafik fungsi 2D dan studio eksplorasi kalkulus untuk pelajar, mahasiswa, pendidik, serta insinyur di Buitenzorg OS. Dilengkapi parser ekspresi matematika *recursive-descent* murni, GrafikaMath memplot hingga **3 fungsi $f_1(x), f_2(x), f_3(x)$ serentak** pada bidang Kartesius anti-aliased (**Skia**), menghitung **turunan numerik $f_1'(x_0)$** beserta garis singgung interaktif, **integral tentu Aturan Simpson $\int_a^b f_1(x)\,dx$** dengan arsiran luas kurva, **pencari akar real $f_1(x)=0$**, **Tabel Evaluasi Numerik**, persistensi `.GRF`, dan ekspor `.CSV`.

## Fitur Utama

- **Parser Matematika Lengkap**: Mendukung `+`, `-`, `*`, `/`, pangkat `^` (*right-associative*), perkalian implisit (`2x^2`, `3sin(x)`), konstanta `pi` & `e`, serta 17 fungsi (`sin`, `cos`, `tan`, `asin`, `acos`, `atan`, `sinh`, `cosh`, `tanh`, `sqrt`, `abs`, `ln`, `log`, `exp`, `floor`, `ceil`, `sign`).
- **Plot 3 Kurva Anti-Aliased (Skia)**: Bidang Kartesius adaptif dengan kisi minor/mayor, label sumbu, deteksi diskontinuitas asimtot, dan kontrol Zoom (`-`, `Reset`, `+`).
- **Analisis Kalkulus Real-Time**: Klik langsung pada kanvas untuk menggeser titik uji $x_0$, melihat garis singgung $f_1'(x_0)$, arsiran luas integral Simpson, serta penanda cincin emas pada akar-akar real.
- **4 Preset STEM Terkurasi**: *Trigonometri*, *Polinomial*, *Gelombang Redam (Damped Wave)*, dan *Eksponensial & Logaritma*.
- **Tabel Evaluasi Numerik & Ekspor `.CSV`/`.GRF`**: Tampilkan tabel nilai serentak $x, f_1(x), f_1'(x), f_2(x), f_3(x)$ dan ekspor ke `TABEL_FUNGSI.CSV` atau simpan ruang kerja `GRAFIKA.GRF`.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Grafik Trigonometri Gelap (ID) | Tabel Evaluasi Numerik Polinomial (ID) |
| --- | --- |
| ![Graph Trig Dark](docs/screenshot/01-graph-trig-dark.png) | ![Table Poly Dark](docs/screenshot/02-table-dark.png) |

| Damped Wave English (EN) | Eksponensial & Log Terang (ID) |
| --- | --- |
| ![Damped Wave EN](docs/screenshot/03-damped-en.png) | ![Exp Light](docs/screenshot/04-graph-light.png) |

## Instalasi & Menjalankan

```bash
# Pasang paket universal .bzpkg di Buitenzorg OS
bz install grafikamath
run grafikamath

# Uji mandiri (PC .NET 10 atau terminal Buitenzorg OS)
dotnet run --project src/Education/GrafikaMath/GrafikaMath.csproj -c Release -- --selftest
run grafikamath --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Education/GrafikaMath/README.md](../../../packages/Education/GrafikaMath/README.md) (`138,743 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md)
- Panduan pengguna: [docs/user-guide.md](docs/user-guide.md)
- Laporan uji QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
