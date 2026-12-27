# NadaLatih — Architecture

**NadaLatih** (`org.buitenzorg.nadalatih`, v1.0.0) is an **Original** music theory, interactive 2-octave piano, scale/chord explorer, ear-training quiz, and PCM audio synthesis studio built in **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, and **`System.Drawing.Common` (`RustBCL Skia`)**.

## Module Overview

```text
src/Education/NadaLatih/
├── NadaLatih.csproj        # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", EDUCATION)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) music theory labels
│   └── MusicTheory.cs      # 12-TET A4=440Hz engine, 6 chords, 6 scales (incl. Pelog), Ear Quiz, PCM WAV writer
└── UI/
    ├── Theme.cs            # Dark royal-indigo & Light parchment palettes + Txt cache
    ├── WaveArt.cs          # Skia anti-aliased multi-voice & composite harmonic waveform renderer
    ├── NadaView.cs         # Interactive 2-octave piano keyboard (C4–B5), selectors & Ear Quiz view
    └── NadaApp.cs          # Window host, tempo control, WAV exporter, CLI router
```

## Audio & Acoustic Engine

- **12-TET Equal Temperament**: Exact MIDI-to-Hertz mapping $f(m) = 440 \cdot 2^{(m-69)/12}$ across `C4 (261.63 Hz)` through `B5 (987.77 Hz)`.
- **Nusantara & Global Scales**: Includes *Major*, *Natural Minor*, *Major Pentatonic*, **Nusantara Pelog (`[0, 1, 3, 7, 8]`)**, *Blues*, and *Dorian*, paired with 6 chord voicings (`Maj`, `min`, `Maj7`, `Dom7`, `dim`, `sus4`).
- **Pure-Managed 16-bit PCM WAV Synthesizer**: Generates additive harmonic arpeggios (fundamental + 2nd/3rd overtones with exponential ADSR envelope) at **44.1 kHz, 16-bit Mono PCM** into `/data/nadalatih-chord.wav` with zero native audio library dependencies.
