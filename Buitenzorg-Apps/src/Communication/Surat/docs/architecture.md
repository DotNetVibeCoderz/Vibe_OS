# Arsitektur Teknis — Surat v1.0.0

## Struktur Modul

```text
src/Communication/Surat/
├── Surat.csproj          # net10.0, Buitenzorg.UI saja (0 dependensi eksternal)
├── app.manifest          # org.buitenzorg.surat (COMMUNICATION, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── MailStore.cs      # MailMessage, MailboxStore, filter, .MBX & RFC 5322 .EML
└── UI/
    ├── Theme.cs          # MailPalette (Dark/Light), Txt & word-wrap
    ├── MailView.cs       # MailWorkspace 3-panel + Compose editor
    └── MailApp.cs        # Siklus hidup window, toast, CLI args, SelfTest()
```

## Penyimpanan `.MBX` & Ekspor RFC 5322 `.EML`

- `SaveMbx()` menyerialisasi setiap pesan ke baris terstruktur dengan isi pesan di-encode Base64 UTF-8 sehingga baris baru dan karakter khusus tetap utuh 100% pada FAT12/FAT16.
- `ExportEml()` menghasilkan berkas MIME/RFC 5322 (`From`, `To`, `Date`, `Subject`, `MIME-Version: 1.0`, `Content-Type: text/plain; charset=utf-8`) yang dapat dibuka oleh Thunderbird, Outlook, maupun Apple Mail.
