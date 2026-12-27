# Arsitektur Teknis — IramaBeat v1.0.0

## Struktur Modul

```text
src/Multimedia/IramaBeat/
├── IramaBeat.csproj      # net10.0, Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # org.buitenzorg.iramabeat (MULTIMEDIA, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── BeatEngine.cs     # 6 kanal, 4 groove, synthesizer PCM 16-bit 22.05 kHz, .IRM & .WAV
└── UI/
    ├── Theme.cs          # BeatPalette (Dark/Light), Txt, BeatWaveArt (Skia Scope)
    ├── BeatView.cs       # BeatWorkspace: 4 kartu KPI, osiloskop Skia, matriks 6x16 pad
    └── BeatApp.cs        # Siklus hidup window, DispatcherTimer BPM sinkron, SelfTest()
```

## Mesin Sintesis PCM 16-Bit (`BeatEngine.SynthesizePcm`)

Seluruh suara drum dan bass disintesis secara prosedural dalam C# murni (`22,050 Hz` mono 16-bit signed PCM, tanpa sampel eksternal) lalu dilewatkan pembatas saturasi lembut `Math.Tanh`:
- **Kick 808**: Sinus tersapu frekuensi $f(t) = 44 + 115\,e^{-28t}$ Hz dengan amplop peluruhan $e^{-11t}$.
- **Snare & Clap**: Kombinasi osilator bodi `190 Hz` + derau xorshift32 (tiga letupan terpisah untuk *Clap*).
- **Hi-Hat**: Derau tersaring *high-pass* orde-1 dengan peluruhan cepat $e^{-68t}$.
- **Kendang**: Resonator sinus bernada ganda (*dut* `128 Hz` dan *tak* `310 Hz` bergantian tiap langkah).
- **Bass Synth**: Campuran gelombang gergaji + sub-sinus mengikuti tangga nada pentatonik (`55 Hz`–`98 Hz`).

`ExportWav()` menulis header **RIFF/WAVE** standar 44-byte ditambah data PCM 2-bar ke `/ram/IramaBeat/BEAT.WAV`.
