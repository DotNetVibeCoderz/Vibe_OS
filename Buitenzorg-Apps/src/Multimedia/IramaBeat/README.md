# IramaBeat v1.0.0 — Studio Mesin Drum 16-Langkah & Synthesizer WAV

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Multimedia` (`MULTIMEDIA`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + RustBCL Skia)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![IramaBeat Lo-Fi Dark](docs/screenshot/01-lofi-dark.png)

## Ringkasan

**IramaBeat** adalah studio *drum machine* 16-langkah dan *synthesizer* audio PCM 16-bit untuk Buitenzorg OS. Dilengkapi **6 kanal instrumen tersintesis murni** (*Kick 808*, *Snare*, *Hi-Hat*, *Clap*, **Kendang Nusantara**, *Bass Synth*), matriks **96 pad ketukan** (6×16) dengan tombol *Mute* per kanal, 4 pola *groove* terkurasi (*Lo-Fi 92*, *House 124*, *Nusantara 132*, *Synthwave 110*), **osiloskop gelombang & spektrum 16-pita anti-aliased (Skia)** yang dihitung langsung dari sampel PCM, persistensi pola `.IRM`, serta ekspor loop audio standar **RIFF/WAVE 16-bit PCM (`.WAV`)**.

## Fitur Utama

- **Sequencer Matriks 6 × 16 Pad**: Klik pad mana saja untuk menyalakan/mematikan ketukan, lengkap dengan pengelompokan 4 ketukan, lampu LED indikator, tombol *Mute (`M`)*, dan sorotan *playhead* emas.
- **6 Kanal Synthesizer Murni + Kendang Nusantara**: *Kick 808* (sapuan pitch sub-bass), *Snare*, *Hi-Hat*, *Clap* tiga letupan, *Kendang* resonan bernada (*dut-tak*), dan *Bass Synth* pentatonik.
- **Osiloskop Gelombang & Spektrum (Skia)**: Visualisasi amplop gelombang PCM simetris dan 16 batang energi spektrum secara real-time.
- **4 Groove Preset & Kontrol Tempo (70–180 BPM)**: *Lo-Fi*, *House*, *Nusantara*, dan *Synthwave*.
- **Persistensi `.IRM` & Ekspor Audio `.WAV`**: Simpan pola ke `/ram/IramaBeat/PATTERN.IRM` dan ekspor loop 2-bar `BEAT.WAV` siap putar di pemutar media mana pun.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Pola Lo-Fi 92 BPM (Gelap · ID) | Pola Kendang Nusantara 132 BPM (Gelap · ID) |
| --- | --- |
| ![LoFi Dark](docs/screenshot/01-lofi-dark.png) | ![Nusantara Dark](docs/screenshot/02-nusantara-dark.png) |

| Synthwave 110 BPM (Dark · EN) | House 124 BPM (Terang · ID) |
| --- | --- |
| ![Synthwave EN](docs/screenshot/03-synthwave-en.png) | ![House Light](docs/screenshot/04-house-light.png) |

## Instalasi & Menjalankan

```bash
bz install iramabeat
run iramabeat

# Uji mandiri
dotnet run --project src/Multimedia/IramaBeat/IramaBeat.csproj -c Release -- --selftest
run iramabeat --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Multimedia/IramaBeat/README.md](../../../packages/Multimedia/IramaBeat/README.md) (`129,998 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
