using System.Collections.Generic;

namespace Surat.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]      = ("Surat — Klien Email & Kotak Surat", "Surat — Executive Email Client"),
        ["fld.inbox"]      = ("Kotak Masuk", "Inbox"),
        ["fld.starred"]    = ("Berbintang", "Starred"),
        ["fld.sent"]       = ("Terkirim", "Sent"),
        ["fld.drafts"]     = ("Draf", "Drafts"),
        ["fld.archive"]    = ("Arsip", "Archive"),
        ["btn.compose"]    = ("+ Tulis Surat", "+ Compose"),
        ["btn.send"]       = ("Kirim Surat", "Send Mail"),
        ["btn.draft"]      = ("Simpan Draf", "Save Draft"),
        ["btn.cancel"]     = ("Batal", "Cancel"),
        ["btn.reply"]      = ("Balas", "Reply"),
        ["btn.star"]       = ("Bintang", "Star"),
        ["btn.archive"]    = ("Arsipkan", "Archive"),
        ["btn.eml"]        = ("Ekspor .EML", "Export .EML"),
        ["btn.unread"]     = ("Belum Dibaca", "Mark Unread"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["theme.light"]    = ("Terang", "Light"),
        ["sec.folders"]    = ("FOLDER SURAT", "MAILBOXES"),
        ["sec.account"]    = ("AKUN SINKRON", "SYNC ACCOUNT"),
        ["sec.compose"]    = ("TULIS SURAT BARU (RFC 5322)", "COMPOSE NEW EMAIL (RFC 5322)"),
        ["lbl.from"]       = ("Dari:", "From:"),
        ["lbl.to"]         = ("Kepada:", "To:"),
        ["lbl.subject"]    = ("Subjek:", "Subject:"),
        ["lbl.body"]       = ("Isi pesan...", "Write your message..."),
        ["lbl.search"]     = ("Cari pengirim atau subjek...", "Search sender or subject..."),
        ["lbl.attach"]     = ("Lampiran:", "Attachments:"),
        ["lbl.empty"]      = ("Tidak ada pesan di folder ini.", "No messages in this folder."),
        ["toast.sent"]     = ("Surat dikirim & disimpan ke Terkirim!", "Email sent & saved to Sent!"),
        ["toast.draft"]    = ("Draf tersimpan!", "Draft saved!"),
        ["toast.eml"]      = ("RFC 5322 .EML diekspor:", "RFC 5322 .EML exported:"),
        ["toast.arch"]     = ("Pesan dipindahkan ke Arsip", "Message archived"),
        ["status.tail"]    = ("Penyimpanan Luring .MBX & RFC 5322 .EML · IMAP/SMTP Ready", "Offline .MBX & RFC 5322 .EML Store · IMAP/SMTP Ready"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
