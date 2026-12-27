# Arsitektur Teknis — KabarFeed v1.0.0

## Struktur Modul

```text
src/Internet/KabarFeed/
├── KabarFeed.csproj      # net10.0, Buitenzorg.UI saja
├── app.manifest          # org.buitenzorg.kabarfeed (INTERNET, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── FeedEngine.cs     # FeedParser (RSS 2.0 & Atom 1.0 XML), FeedStore, .KBF & OPML 2.0
└── UI/
    ├── Theme.cs          # FeedPalette (Dark/Light), Txt & editorial wrap
    ├── FeedView.cs       # FeedWorkspace 3-panel (Kanal, Stream, Editorial Reader)
    └── FeedApp.cs        # Siklus hidup window, toast, CLI args, SelfTest()
```

## Parser XML RSS 2.0 & Atom 1.0 (`FeedParser`)

- Mendeteksi format Atom (`<entry>`) vs RSS 2.0 (`<item>`) secara otomatis, mengekstrak `<title>`, `<link>` (elemen maupun atribut `href="..."`), `<description>`/`<summary>`/`<content>`, dan tanggal publikasi.
- Mengupas bungkus `<![CDATA[...]]>`, menghapus tag HTML mentah, dan mendekode entitas XML (`&amp;`, `&lt;`, `&gt;`, `&quot;`, `&#39;`, `&nbsp;`).
- `ExportOpml()` menulis berkas standar **OPML 2.0** valid berisi seluruh `<outline type="rss" xmlUrl="..."/>`.
