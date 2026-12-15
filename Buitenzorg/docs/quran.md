# Al-Qur'an (`mquran`)

A Qur'an reader for Buitenzorg OS: the Uthmani text with its marks, English and
Indonesian translations, search, a surah / juz index, bookmarks, text settings
and recitation streamed per ayah from the internet.

Open it from **Start > Kantor > Al-Qur'an**, the **Managed Apps** folder, or the
terminal: `run mquran`.

![Ayat al-Kursi in the Isya theme](img/quran/quran-isya.png)

| | |
|---|---|
| ![Subuh theme, Ya-Sin](img/quran/quran-subuh.png) | ![Recitation playing](img/quran/quran-playing.png) |
| ![Search](img/quran/quran-search.png) | ![Reading settings](img/quran/quran-settings.png) |

## Reading

- **The index** (left) lists the 114 surahs with their Arabic names, the 30 juz
  with the range each covers, your bookmarks (**Tanda**), and search results
  (**Hasil**). A gold marker slides to the surah you are reading.
- **The reader** opens each surah with an illuminated header: the surah's name
  in a gold cartouche, its meaning, the number of ayahs and whether it is
  Makkiyah or Madaniyah. The basmala follows (except for At-Tawbah). Each ayah
  shows the Arabic, then the Indonesian and English translations.
- Only the rows on screen are measured and drawn, so a long surah opens as fast
  as a short one. The wheel scrolls smoothly. **Up/Down** and **PgUp/PgDn**
  scroll, **Left/Right** go to the previous / next surah, **Space** plays or
  pauses, **B** bookmarks the ayah at the top, **/** jumps to the search box,
  and **Esc** closes the settings.
- Hovering over an ayah shows its actions: **play from here**, **bookmark**
  (the ribbon pops) and **copy**. Copy puts the Arabic, both translations and
  the address "(QS Al-Baqarah 2:255)" on the clipboard.
- **A narrow window** (under 640 px) shows only the reader, with a menu button
  that brings back the index.

![A narrow window](img/quran/quran-compact.png)

## Search

Type in the box at the top of the index. Results appear after a short pause.

- **An address** such as `2:255`, `2 255` or `36` opens it. **Enter** opens the
  first result.
- **A surah name**, with or without "al-" (`baqarah`, `Yasin`), or its meaning
  (`sapi`, `the cow`).
- **Arabic**, with or without harakat: the search runs over Tanzil's
  *simple-clean* text, and both the query and the text use one form for alif,
  ya, ta marbuta and hamza seats. So `الحي القيوم` finds 2:255 and 3:2.
- **Words in the translations** (three letters or more), in Indonesian and
  English, once the translations are downloaded.

## Settings (Aa)

- **Theme**: *Isya* (dark: malachite and gold leaf) or *Subuh* (light: celadon).
  The sun / moon button in the top bar switches between them too.
- **Arabic face**: **Scheherazade New** (the default; designed by SIL for
  legibility, with generous room for the marks), **Amiri Quran** (classic Naskh)
  or **Noto Naskh Arabic** (compact). Each has a live sample. **Arabic size**
  ranges from 20 to 64 px.
- **Tajwid berwarna** (colored tajwid): colours the letters each tajwid rule
  applies to -- the madd lengths, ghunnah, ikhfa', idgham, iqlab, qalqalah,
  silent letters and wasl -- with a legend under the switch. The rule markup
  is the `quran-tajweed` edition of api.alquran.cloud, downloaded one surah at
  a time like the tafsir (it is not shipped) and kept for offline reading.
- **Translations**: turn Indonesian (Kemenag RI) or English (Saheeh
  International) on or off, and set their size (12-24 px). If they are missing,
  a button downloads them (about 2 MB, once).
- **Reciter**: one of 15 reciters (Alafasy, As-Sudais, Ash-Shuraim, Al-Muaiqly,
  Al-Husary, Al-Minshawi, Abdul Basit, ...).
- **Playback**: continue to the next ayah, and repeat each ayah 1-4 times.

## Recitation

Press **Putar surah** (top right), the play button on an ayah, or the big play
button in the player bar ("Lanjutkan" resumes where you stopped reading). The
playing ayah is washed in gold with a progress line, and the page follows it.
The next ayah is downloaded while the current one plays.

Audio comes from the **Islamic Network CDN** (`cdn.islamic.network`, the audio
behind alquran.cloud): one MP3 per ayah, addressed by its number in the whole
Qur'an, typically about 0.1 s per request. The device needs a network
connection (Ethernet or Wi-Fi). Every ayah you have heard is kept in
`/disk/APPDATA/MQURAN/AUDIO/<reciter>/`, so it plays again offline.

**A whole surah for offline listening:** the Aa sheet's Qari section has
**Unduh murattal &lt;surah&gt;**. It fetches every ayah of the surah in view for
the chosen reciter on a background thread. A gold line shows the progress;
tap the button again to cancel. Ayahs already heard are skipped. When the
download is complete, the index shows "offline" under that surah.
**Hapus rekaman** removes those files again.

## Tafsir

The fourth button on each ayah (the book), or the **T** key for the ayah at
the top of the page, opens the commentary in the sheet. The sheet shows the
ayah, its translation, the edition and the text, with buttons for the ayah
before and after; those buttons cross into the next or previous surah.
Three editions are offered:

| Edition | Author | Language |
|---|---|---|
| Tafsir Jalalayn | Jalaluddin al-Mahalli and Jalaluddin as-Suyuti | Indonesian |
| Tafsir al-Muntakhab | Quraish Shihab and team | Indonesian |
| Tafsir al-Muyassar | King Fahd Complex | Arabic |

Like the translations, the commentary is not shipped. It comes from
`api.alquran.cloud`, one surah per request, and is kept in
`/disk/APPDATA/MQURAN/TAFSIR/<edition>/NNN.TXT`. A surah you have opened once
reads offline afterwards. With no network and no copy, the sheet says so and
offers **Coba lagi**. The chosen edition is saved in `QURAN.CFG`.

## Storage

The book is read-only, so plain files indexed in memory beat a database here.
One file read and one split, and every ayah is an array index (O(1)). Search is
6,236 native `IndexOf` calls over strings already in memory. SQLite would add a
SQL engine to an interpreted runtime for no gain.

| Path | What |
|---|---|
| `/disk/QURAN/UTHMANI.TXT` | Tanzil Uthmani text (bundled, verbatim) |
| `/disk/QURAN/SEARCH.TXT` | Tanzil simple-clean text, for search |
| `/disk/QURAN/META.TXT` | surah and juz metadata |
| `/disk/QURAN/*.TTF` | Scheherazade New, Amiri Quran, Noto Naskh Arabic (OFL) |
| `/disk/APPDATA/MQURAN/ID.TXT`, `EN.TXT` | translations, downloaded from tanzil.net |
| `/disk/APPDATA/MQURAN/QURAN.CFG` | settings, last ayah read, bookmarks |
| `/disk/APPDATA/MQURAN/AUDIO/` | recitations already heard or downloaded (`S###.OK` marks a whole surah) |
| `/disk/APPDATA/MQURAN/TAFSIR/` | commentary already opened, one file per surah and edition; `TAJWID/` holds the tajwid markup |

Sources and terms are listed in [assets/quran/README.md](../assets/quran/README.md).
The translations are not shipped with the OS: Tanzil offers them for
non-commercial use, so the app fetches them on the user's request (or at
first start).

## How it is built

- **Buitenzorg.UI** draws the window: the index, the reader, the player bar
  and the settings sheet are custom controls. Animations (the sliding marker,
  the growing hover rail, the bookmark pop, smooth scrolling, the sheet, the
  toast) run on one 30 fps timer that stops when nothing moves.
- **System.Drawing** draws what the kernel's text cannot: the Arabic script.
  On the device that is RustBCL's System.Drawing, which shapes right-to-left
  paragraphs with **rustybuzz** (HarfBuzz's algorithm in Rust: joining forms,
  lam-alef and other ligatures, GPOS mark placement; numbers stay left to
  right). It also draws the illuminated headers, the number medallions and
  the anti-aliased icons. Each picture is cached.
  `DrawingContext.DrawImage` now cuts a picture to the clip, so an ayah
  scrolled half out of view still shows its visible part (new host native
  `WinBlitRgbaAt`).
- **The end of each ayah** is marked ﴿n﴾ (ornate parentheses) in Scheherazade
  and Amiri, and with the U+06DD medallion that encloses the number in Noto
  Naskh.

Start-up options (handy for links and screenshots): `--open 2:255`,
`--theme light|dark`, `--search TEXT`, `--sheet`, `--reciters`, `--tafsir 2:255`, `--play`,
`--size W H`.

**Self-test**: `run mquran --selftest`, also part of
`managed --selftest all`. It runs 40 checks: data, search (address, name,
Arabic with and without marks, translation), translations and recitation from
a local test server, the reader, the index, bookmarks, copy, settings, a
restart, the pictures, a recitation that moves to the next ayah on its own,
a whole-surah download (complete, cancelled, deleted, remembered after a
restart), the three tafsir editions (JSON escapes, Arabic, the next ayah
from the cache, offline, the error shown with no network), and the narrow
layout. It passes on .NET (`dotnet MQuran.dll --selftest`), on RustCLR
(`rustnet run MQuran.dll -- --selftest`, about 8 s) and on the device.

*Buitenzorg OS is made by Gravicode Studios, led by Kang Fadhil.*
