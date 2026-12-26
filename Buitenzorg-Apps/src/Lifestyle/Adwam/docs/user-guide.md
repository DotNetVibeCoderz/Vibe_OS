# User Guide — Adwam for Buitenzorg OS

Welcome to **Adwam**, your offline-first Islamic daily companion for **Buitenzorg OS**.

---

## Launching Adwam

- **Start Menu**: `Start → Terpasang → Adwam`
- **Terminal / Konsol**: `run adwam`
- **Start-up Options**:
  - `run adwam --tab today|salat|duas|memorize|settings`
  - `run adwam --sub jadwal|kiblat|masjid|puasa|hijriah|lokasi`
  - `run adwam --theme dark|light --palette Zamrud|EmasPasir|NilaMalam`
  - `run adwam --event morning` (jump directly to Morning Adhkar)
  - `run adwam --tasbih` (open the Digital Tasbih counter)
  - `run adwam --memorize-session wake_01` (launch a memorization session)
  - `run adwam --size 1040 660` (custom window size)
  - `run adwam --selftest` (run 34-check automated verification)

### Keyboard Shortcuts
- **`1` – `5`**: Switch between **Hari Ini**, **Shalat**, **Doa**, **Hafalan**, and **Pengaturan**
- **`T`**: Instant Dark / Light theme toggle
- **Mouse Wheel**: Smooth scrolling across all panels

---

## Feature Tour

### 1. Hari Ini (Today)
- **Hero Countdown Card**: Shows the Hijri and Gregorian date, next prayer time, live countdown, active location, calculation method, and Adwam's architectural Masjid Art crown.
- **Quick Chips**: Jump straight to **Kiblat**, **Masjid Terdekat**, **Jadwal Bulanan**, **Puasa Sunnah**, or toggle **Mode Safar** (automatically adjusts Rawatib prayers dropped during travel).
- **Daily Prayer & Rawatib Checklist**: Track your 5 daily Fard prayers (automatically switching Dzuhur to Jumat on Fridays) plus Qabliyah/Ba'diyah Sunnah Rawatib with a live progress bar. Saved privately on disk and automatically reset each new day.
- **Extra Times & Daily Adhkar**: Check Imsak, Syuruq, Dhuha, Midnight, Last Third of the Night, prohibited prayer alerts, today's fasting recommendation, and 1-click access to Dzikir Pagi, Dzikir Petang, Dzikir Setelah Shalat, and Doa Sebelum Tidur.

### 2. Shalat (Prayer Tools)
- **Jadwal Bulanan**: Full monthly timetable with Hijri dates, Friday highlights, and Imsak/Subuh/Syuruq/Dzuhur/Ashar/Maghrib/Isya columns. Use `◀` / `▶` to browse any month.
- **Arah Kiblat**: High-precision spherical Qibla compass with distance to the Kaaba in km and 3 selectable Adwam dial styles: **Tetesan**, **Cincin**, and **Bintang**.
- **Masjid Terdekat**: Offline database of **75,561 mosques** (OpenStreetMap). Filter by radius (`2 km`, `5 km`, `15 km`, `30 km`) or mosque name to see exact distance and compass bearing.
- **Puasa Sunnah**: Today's fasting ruling plus a 21-day lookahead covering Mondays/Thursdays, Ayyamul Bidh (13–15 Hijri), Arafah, Asyura, Syawal, Ramadan, and forbidden Eid/Tasyrik days.
- **Kalender Hijriah**: Full month grid displaying dual Gregorian + Hijri dates, Ayyamul Bidh highlights, ±2 day Hijri correction, and major Islamic dates.
- **Lokasi**: Search **34,210 world cities** offline (with coordinates, elevation for Kemenag RI dip correction, and timezone).

### 3. Doa & Dzikir (Hisnul Muslim & Tasbih)
- **Pustaka Doa**: Browse **406 authentic duas and hadiths** across **13 categories** and **75 events**.
- **Search**: Search instantly by Indonesian meaning, English meaning, Kemenag Latin transliteration, Hadith book (e.g. `Bukhari`, `Muslim`), or Arabic script (with or without harakat!).
- **Interactive Reading**: Track repeat counts (e.g. `0/3×`), listen to bundled Opus recitations via **Dengar**, add any dua to **Hafalan**, or copy Arabic + transliteration + translation to the clipboard.
- **Penghitung Tasbih**: Tactile circular dhikr counter with 5 classic dhikr presets and selectable targets (`33`, `99`, `100`, `∞`).

### 4. Hafalan (Leitner Spaced Repetition)
- Organize your memorized duas across **5 Leitner boxes** (review intervals: 1, 3, 7, 14, and 30 days).
- Practice each dua using Adwam's **4-Stage Flow**:
  1. **Dengar** — Listen and absorb the complete text
  2. **Bangun** — Focus phrase-by-phrase with A–B audio looping
  3. **Ingat** — Active recall with progressive word hiding (`25%`, `50%`, `75%`, `100%`) + peek button
  4. **Cek** — Honest self-grading that advances the card to the next Leitner box or resets it to Box 1

### 5. Pengaturan (Settings)
- **Appearance**: Dark / Light mode, 3 color palettes (**Zamrud**, **Emas Pasir**, **Nila Malam**), and 3 Masjid Art silhouettes (**Kubah**, **Lengkung Madinah**, **Bintang Segi Delapan**).
- **Arabic Typography**: Choose between **Scheherazade New**, **Amiri Quran**, and **Noto Naskh Arabic** (`20–44 px`), and toggle Latin transliteration, Indonesian, and English translations.
- **Prayer Calculation**: Choose from 7+ methods (**Kemenag RI**, **MWL**, **Umm al-Qura**, **Egyptian**, **Karachi**, **MUIS Singapura**, **ISNA**), Asr madhhab (**Syafi'i** vs **Hanafi**), Dhuhr Qabliyah (**4** vs **2** rakaat), and **Mode Safar**.
