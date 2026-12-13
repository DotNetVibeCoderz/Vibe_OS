# Qur'an data for the Al-Qur'an app (`mquran`)

bzimage copies every file here except this README to `/disk/QURAN`.

| File | What | Source and terms |
|---|---|---|
| `UTHMANI.TXT` | The Qur'an text, Uthmani script, one ayah per line (`surah\|ayah\|text`), with pause, sajdah and rub-el-hizb marks | [Tanzil Project](https://tanzil.net), Tanzil Quran Text v1.1, downloaded 2026-12-13. Verbatim copies may be distributed with the notice at the end of the file; **the text must not be changed**. The app shows it as it is (the basmala that opens surahs 2-114 is shown once above the surah, not removed from the file). |
| `SEARCH.TXT` | The same text in Tanzil's *simple-clean* form (no marks), used only to search | Tanzil Project, same terms |
| `META.TXT` | Surah and juz metadata: Arabic names, ayah counts, Makkiyah/Madaniyah, revelation order, juz boundaries; Indonesian and English surah names and meanings | Tanzil `quran-data.xml` (CC BY 3.0) and the quran.com API v4 `/chapters` (names and meanings), assembled by a script |
| `SCHEHER.TTF` | Scheherazade New Regular -- the default Arabic face | SIL International, SIL Open Font License 1.1 (`OFL-SCHE.TXT`); google/fonts at commit cc5661d |
| `AMIRIQ.TTF` | Amiri Quran | Khaled Hosny, OFL 1.1 (`OFL-AMIR.TXT`) |
| `NASKH.TTF` | Noto Naskh Arabic (variable weight) | Google, OFL 1.1 (`OFL-NASK.TXT`) |

Not here, on purpose:

- **Translations.** Saheeh International (English) and the Indonesian Ministry
  of Religious Affairs translation (Indonesian) are offered by Tanzil for
  non-commercial use. The app downloads them from tanzil.net once, on the
  user's request or first start, into `/disk/APPDATA/MQURAN`.
- **Recitations.** Per-ayah MP3s are streamed from the Islamic Network CDN
  (`cdn.islamic.network`, the audio behind alquran.cloud) and kept in
  `/disk/APPDATA/MQURAN/AUDIO` once heard.
