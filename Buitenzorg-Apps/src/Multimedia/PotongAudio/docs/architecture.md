# PotongAudio — Architecture

**PotongAudio** (`org.buitenzorg.potongaudio`, v1.0.0) is an **Original** waveform audio trimmer & 32-bit float DSP studio for Buitenzorg OS built in **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, and **`System.Drawing.Common` (`RustBCL Skia`)**.

## Module Overview

```text
src/Multimedia/PotongAudio/
├── PotongAudio.csproj      # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", MULTIMEDIA)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) audio engineering terms
│   └── AudioClip.cs        # 32-bit float PCM synth clips, Trim, Normalize (-1 dBFS), Fade, Reverse, WAV writer
└── UI/
    ├── Theme.cs            # Dark obsidian-cyan & Light studio palettes + Txt cache
    ├── WaveformArt.cs      # Skia anti-aliased Peak & RMS waveform envelope renderer + IN/OUT markers
    ├── PotongView.cs       # Interactive drag-to-trim canvas, nudge buttons & acoustic telemetry strip
    └── PotongApp.cs        # Window host, WAV export, CLI router
```

## DSP Signal Pipeline

- **32-Bit Floating-Point Internal Buffer**: All trimming, gain scaling, raised-cosine fades, and reversals run in `float[]` at `22,050 Hz`, eliminating cumulative quantization noise across chained edits.
- **Peak & RMS Acoustic Metering**: Computes exact Peak (`20 * log10(peak)`) and RMS loudness (`20 * log10(sqrt(mean(x^2)))`) across the active trim span `[TrimStart..TrimEnd]`.
- **Peak Normalization (`-1.0 dBFS`)**: Scales linear gain to `0.89125` (`-1.0 dBFS`) with sample clamping for distortion-free mastering, then writes standard 16-bit PCM RIFF `.WAV` (`/data/POTONG_OUT.WAV`).
