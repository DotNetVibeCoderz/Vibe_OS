using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Surat.Core;

public enum MailFolder { Inbox, Starred, Sent, Drafts, Archive }

public sealed class MailMessage
{
    public int Id;
    public MailFolder Folder;
    public string FromName;
    public string FromEmail;
    public string ToEmail;
    public string Subject;
    public string DateStr;
    public string Tag;
    public int TagRgb;
    public string Body;
    public string Attachment;
    public bool Unread;
    public bool Starred;
}

public sealed class MailboxStore
{
    public readonly List<MailMessage> Messages = new();
    public string AccountName = "Kang Fadhil";
    public string AccountEmail = "fadhil@buitenzorg.os";
    public string ImapServer = "imap.buitenzorg.os:993 (TLS)";
    int _nextId = 1;

    public MailboxStore(bool english = false)
    {
        LoadDefault(english);
    }

    public void LoadDefault(bool en)
    {
        Messages.Clear();
        _nextId = 1;
        if (en)
        {
            Add(MailFolder.Inbox, "Buitenzorg Release Bot", "ci@buitenzorg.os", AccountEmail,
                "Cycle 5 QEMU Verification Passed (19/39 Apps)", "2026-12-28 08:15", "CI / Release", 0x10B981,
                "Hello Fadhil,\n\nAll 4 packages in Wave 2 Batch B (SketsaVektor, PetaPikir, PikselKarya, and IramaBeat) passed RustCLR JIT self-tests on QEMU x86-64 with 0 failures.\n\nPackage SHA-256 digests and 24 bilingual marketing banners have been archived to the repository.\n\nNext milestone: Wave 2 Batch C (Surat, ApiLab, TutorBelajar, KabarFeed).",
                "qemu-cycle5-report.log (18 KB)", unread: true, starred: true);

            Add(MailFolder.Inbox, "Nadia Kusuma", "nadia@gravicode.id", AccountEmail,
                "UI Design Review: Double-Bezel Theme Tokens", "2026-12-27 19:40", "Design", 0x38BDF8,
                "Hi team,\n\nThe new obsidian & ivory theme contrast ratios across all Buitenzorg.UI apps exceed WCAG AA readability standards.\n\nPlease make sure TextBox controls always keep Height >= 32 and Padding(9, 4) so text never clips on 96 DPI displays.\n\nBest regards,\nNadia",
                "theme-tokens-v2.json (4 KB)", unread: true, starred: false);

            Add(MailFolder.Inbox, "Dr. Hendra Wijaya", "hendra@stem-nusantara.edu", AccountEmail,
                "GrafikaMath & PetaPikir Adopted for Campus Lab", "2026-12-27 14:22", "Education", 0xF59E0B,
                "Dear Gravicode Studios,\n\nOur calculus workshop ran GrafikaMath and PetaPikir completely offline on 20 student machines.\n\nThe Simpson integral shading and CSV table export saved hours of lab preparation. Thank you for shipping bilingual ID/EN out of the box!",
                "lab-feedback.pdf (240 KB)", unread: false, starred: true);

            Add(MailFolder.Inbox, "Security Advisory", "sec@buitenzorg.os", AccountEmail,
                "KunciBrankas PBKDF2-HMAC Audit Summary", "2026-12-26 11:05", "Security", 0xF43F5E,
                "Audit result: PASS.\n\nPure-managed FIPS 180-4 SHA-256, RFC 2898 PBKDF2, and RFC 6238 TOTP vectors verified identically on .NET 10 host and RustCLR QEMU.\n\nZero external native dependencies detected.",
                "audit-kbr-v1.txt (6 KB)", unread: false, starred: false);

            Add(MailFolder.Sent, AccountName, AccountEmail, "team@gravicode.id",
                "Roadmap Update: Wave 2 Completion Sprint", "2026-12-27 21:00", "Roadmap", 0xA78BFA,
                "Hi all,\n\nWe are closing Wave 2 at 100% today with Surat, ApiLab, TutorBelajar, and KabarFeed, reaching 23 verified apps.\n\nPer user guidance, the flagship Servo browser port stays scheduled as our grand finale.",
                "", unread: false, starred: false);

            Add(MailFolder.Drafts, AccountName, AccountEmail, "community@buitenzorg.os",
                "Draft: Buitenzorg OS v1.1 Ecosystem Keynote", "2026-12-28 02:30", "Draft", 0x94A3B8,
                "Key highlights for the upcoming keynote deck in Slaid:\n- 333 ms kernel-to-desktop boot time\n- 23 offline bilingual apps across 10 categories\n- Universal .bzpkg bytecode packages averaging 130 KB",
                "keynote-v1.sld (12 KB)", unread: false, starred: false);

            Add(MailFolder.Archive, "Hosni Rachmani", "hosni@adwam.app", AccountEmail,
                "Re: Adwam Port Attribution on Buitenzorg OS", "2026-12-26 09:10", "Community", 0x10B981,
                "Thank you for crediting the original Adwam Android repository and preserving full offline Hisnul Muslim + prayer calculation accuracy on Buitenzorg OS!",
                "", unread: false, starred: false);
        }
        else
        {
            Add(MailFolder.Inbox, "Bot Rilis Buitenzorg", "ci@buitenzorg.os", AccountEmail,
                "Verifikasi QEMU Siklus 5 Lulus Penuh (19/39 Aplikasi)", "2026-12-28 08:15", "CI / Rilis", 0x10B981,
                "Halo Kang Fadhil,\n\nKeempat paket pada Wave 2 Batch B (SketsaVektor, PetaPikir, PikselKarya, dan IramaBeat) telah lulus seluruh uji mandiri RustCLR JIT pada QEMU x86-64 dengan 0 kegagalan.\n\nChecksum SHA-256 dan 24 aset pemasaran dwibahasa ID/EN sudah tersimpan rapi di repository.\n\nTarget berikutnya: menuntaskan Wave 2 Batch C (Surat, ApiLab, TutorBelajar, KabarFeed).",
                "laporan-qemu-siklus5.log (18 KB)", unread: true, starred: true);

            Add(MailFolder.Inbox, "Nadia Kusuma", "nadia@gravicode.id", AccountEmail,
                "Tinjauan Desain UI: Token Tema Obsidian & Gading", "2026-12-27 19:40", "Desain", 0x38BDF8,
                "Halo tim,\n\nRasio kontras tema Obsidian dan Terang di seluruh aplikasi Buitenzorg.UI sudah melampaui standar keterbacaan WCAG AA.\n\nPastikan setiap kontrol TextBox selalu menggunakan Height >= 32 dan Padding(9, 4) agar teks tidak pernah terpotong pada layar 96 DPI.\n\nSalam hangat,\nNadia",
                "token-tema-v2.json (4 KB)", unread: true, starred: false);

            Add(MailFolder.Inbox, "Dr. Hendra Wijaya", "hendra@stem-nusantara.edu", AccountEmail,
                "GrafikaMath & PetaPikir Dipakai di Lab Kampus", "2026-12-27 14:22", "Edukasi", 0xF59E0B,
                "Yth. Gravicode Studios,\n\nPraktikum kalkulus kami menjalankan GrafikaMath dan PetaPikir 100% luring di 20 komputer mahasiswa.\n\nArsiran integral Simpson dan ekspor tabel CSV sangat mempercepat sesi lab. Terima kasih atas dukungan dwibahasa ID/EN bawaan!",
                "masukan-lab.pdf (240 KB)", unread: false, starred: true);

            Add(MailFolder.Inbox, "Tim Keamanan OS", "sec@buitenzorg.os", AccountEmail,
                "Ringkasan Audit PBKDF2-HMAC KunciBrankas", "2026-12-26 11:05", "Keamanan", 0xF43F5E,
                "Hasil audit: LULUS.\n\nImplementasi murni FIPS 180-4 SHA-256, RFC 2898 PBKDF2, dan vektor uji RFC 6238 TOTP terbukti identik di host .NET 10 maupun RustCLR QEMU.\n\nTidak ditemukan ketergantungan native eksternal.",
                "audit-kbr-v1.txt (6 KB)", unread: false, starred: false);

            Add(MailFolder.Sent, AccountName, AccountEmail, "tim@gravicode.id",
                "Pembaruan Peta Jalan: Sprint Penuntasan Wave 2", "2026-12-27 21:00", "Roadmap", 0xA78BFA,
                "Halo semuanya,\n\nHari ini kita menuntaskan Wave 2 hingga 100% lewat Surat, ApiLab, TutorBelajar, dan KabarFeed sehingga total mencapai 23 aplikasi terverifikasi.\n\nSesuai arahan, port Peramban Servo dijadwalkan sebagai penutup pamungkas.",
                "", unread: false, starred: false);

            Add(MailFolder.Drafts, AccountName, AccountEmail, "komunitas@buitenzorg.os",
                "Draf: Keynote Ekosistem Buitenzorg OS v1.1", "2026-12-28 02:30", "Draf", 0x94A3B8,
                "Poin utama presentasi Slaid untuk rilis mendatang:\n- Waktu boot kernel-ke-desktop 333 ms\n- 23 aplikasi luring dwibahasa di 10 kategori\n- Paket universal .bzpkg rata-rata ~130 KB",
                "keynote-v1.sld (12 KB)", unread: false, starred: false);

            Add(MailFolder.Archive, "Hosni Rachmani", "hosni@adwam.app", AccountEmail,
                "Re: Apresiasi Porting Adwam di Buitenzorg OS", "2026-12-26 09:10", "Komunitas", 0x10B981,
                "Terima kasih telah mencantumkan kredit repositori asli Adwam Android dan menjaga akurasi penuh jadwal shalat serta Hisnul Muslim secara luring di Buitenzorg OS!",
                "", unread: false, starred: false);
        }
    }

    public MailMessage Add(MailFolder folder, string fromName, string fromEmail, string toEmail,
        string subject, string date, string tag, int tagRgb, string body, string attach, bool unread, bool starred)
    {
        var m = new MailMessage
        {
            Id = _nextId++, Folder = folder, FromName = fromName, FromEmail = fromEmail, ToEmail = toEmail,
            Subject = subject, DateStr = date, Tag = tag, TagRgb = tagRgb, Body = body, Attachment = attach,
            Unread = unread, Starred = starred
        };
        Messages.Insert(0, m);
        return m;
    }

    public List<MailMessage> Filter(MailFolder folder, string query)
    {
        string q = (query ?? "").Trim();
        var list = new List<MailMessage>();
        foreach (var m in Messages)
        {
            bool inFld = folder == MailFolder.Starred ? m.Starred : m.Folder == folder;
            if (!inFld) continue;
            if (q.Length > 0 &&
                !m.Subject.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !m.FromName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !m.Body.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(m);
        }
        return list;
    }

    public int CountFolder(MailFolder folder, bool unreadOnly = false)
    {
        int n = 0;
        foreach (var m in Messages)
        {
            bool match = folder == MailFolder.Starred ? m.Starred : m.Folder == folder;
            if (match && (!unreadOnly || m.Unread)) n++;
        }
        return n;
    }

    public MailMessage SendNew(string to, string subject, string body, bool asDraft = false)
    {
        string now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return Add(asDraft ? MailFolder.Drafts : MailFolder.Sent, AccountName, AccountEmail,
            string.IsNullOrWhiteSpace(to) ? "rekan@buitenzorg.os" : to.Trim(),
            string.IsNullOrWhiteSpace(subject) ? "(Tanpa Subjek)" : subject.Trim(),
            now, asDraft ? "Draft" : "Sent", asDraft ? 0x94A3B8 : 0x10B981,
            string.IsNullOrWhiteSpace(body) ? "..." : body.Trim(), "", unread: false, starred: false);
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "Surat");
    }

    public string SaveMbx(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "MAILBOX.MBX");
        var sb = new StringBuilder();
        sb.AppendLine("SURAT_MBX_V1");
        foreach (var m in Messages)
        {
            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(m.Body ?? ""));
            sb.AppendLine($"M|{m.Id}|{(int)m.Folder}|{m.FromName}|{m.FromEmail}|{m.ToEmail}|{m.Subject}|{m.DateStr}|{m.Tag}|{m.TagRgb:X6}|{m.Attachment}|{(m.Unread ? 1 : 0)}|{(m.Starred ? 1 : 0)}|{b64}");
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static MailboxStore LoadMbx(string path)
    {
        var st = new MailboxStore();
        if (!File.Exists(path)) return st;
        st.Messages.Clear();
        int maxId = 0;
        foreach (string line in File.ReadAllLines(path))
        {
            var p = line.Split('|');
            if (p[0] == "M" && p.Length >= 14)
            {
                int id = int.Parse(p[1], CultureInfo.InvariantCulture);
                maxId = Math.Max(maxId, id);
                st.Messages.Add(new MailMessage
                {
                    Id = id,
                    Folder = (MailFolder)int.Parse(p[2], CultureInfo.InvariantCulture),
                    FromName = p[3], FromEmail = p[4], ToEmail = p[5], Subject = p[6], DateStr = p[7],
                    Tag = p[8], TagRgb = int.Parse(p[9], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                    Attachment = p[10], Unread = p[11] == "1", Starred = p[12] == "1",
                    Body = Encoding.UTF8.GetString(Convert.FromBase64String(p[13]))
                });
            }
        }
        st._nextId = maxId + 1;
        return st;
    }

    public string ExportEml(MailMessage m, string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"MSG_{m.Id}.EML");
        var sb = new StringBuilder();
        sb.AppendLine($"From: {m.FromName} <{m.FromEmail}>");
        sb.AppendLine($"To: <{m.ToEmail}>");
        sb.AppendLine($"Date: {m.DateStr} +0700");
        sb.AppendLine($"Subject: {m.Subject}");
        sb.AppendLine("MIME-Version: 1.0");
        sb.AppendLine("Content-Type: text/plain; charset=utf-8");
        sb.AppendLine();
        sb.AppendLine(m.Body);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
