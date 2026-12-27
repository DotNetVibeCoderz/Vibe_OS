# PotongAudio — User Guide / Panduan Pengguna

## Bahasa Indonesia

### Instalasi & Menjalankan
```sh
bz install potongaudio
run potongaudio
```

### Fitur Utama
1. **3 Klip Studio Siap Uji**: Pilih *Jingle Buitenzorg (2.4s)*, *Demo Podcast Vokal (3.0s)*, atau *Ketukan Perkusi (2.2s)* di panel kiri.
2. **Atur Batas Potong (IN / OUT)**: Klik atau seret langsung di atas gelombang Peak/RMS Skia untuk menggeser penanda **IN (Cyan)** dan **OUT (Emas)**, atau gunakan tombol presisi `-0.1s` / `+0.1s`.
3. **Efek DSP Satu Klik**:
   - **Potong Pilihan**: Memangkas buffer audio tepat pada rentang pilihan.
   - **Normalisasi -1dB**: Menyetarakan puncak audio ke `-1.0 dBFS` tanpa distorsi.
   - **Fade In/Out**: Menambahkan transisi halus kosinus `160 ms` di awal & akhir.
   - **Balik Audio**: Membalik arah sampel pada rentang terpilih.
4. **Ekspor `.WAV`**: Klik **Ekspor .WAV** untuk menyimpan audio 16-bit PCM ke `/data/POTONG_OUT.WAV`.

---

## English

### Install & Launch
```sh
bz install potongaudio
run potongaudio
```

### Core Features
1. **Visual Skia Peak & RMS Waveform**: Drag directly on the waveform canvas or use `-0.1s / +0.1s` controls to set Cyan **IN** and Amber **OUT** markers.
2. **32-Bit Float DSP Chain**: Apply **Trim Selection**, **Normalize -1dB**, **Fade In/Out** (160 ms raised-cosine), and **Reverse** while monitoring live Peak & RMS `dBFS` telemetry.
3. **16-Bit PCM `.WAV` Export**: Click **Export .WAV** to save the trimmed audio to `/data/POTONG_OUT.WAV`.
