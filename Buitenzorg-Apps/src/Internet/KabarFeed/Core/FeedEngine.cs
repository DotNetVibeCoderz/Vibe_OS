using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace KabarFeed.Core;

public enum FeedCategory { All, Tech, Science, Business, Saved }

public sealed class FeedSource
{
    public string Name;
    public string XmlUrl;
    public FeedCategory Category;
    public int AccentRgb;
}

public sealed class FeedArticle
{
    public int Id;
    public FeedCategory Category;
    public string SourceName;
    public int AccentRgb;
    public string Author;
    public string DateStr;
    public int ReadMinutes;
    public string Title;
    public string Link;
    public string Summary;
    public bool Unread;
    public bool Bookmarked;
}

/// <summary>
/// Pure-managed lightweight RSS 2.0 and Atom 1.0 XML parser without external XML dependencies.
/// </summary>
public static class FeedParser
{
    static string Unescape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = Regex.Replace(s, @"<!\[CDATA\[(.*?)\]\]>", "$1", RegexOptions.Singleline);
        s = Regex.Replace(s, "<[^>]+>", " ");
        s = s.Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">")
             .Replace("&quot;", "\"").Replace("&#39;", "'").Replace("&nbsp;", " ");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    static string Tag(string block, string name)
    {
        var m = Regex.Match(block, $"<{name}[^>]*>(.*?)</{name}>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return m.Success ? Unescape(m.Groups[1].Value) : "";
    }

    public static List<FeedArticle> ParseXml(string xml, string sourceName, FeedCategory cat, int rgb)
    {
        var items = new List<FeedArticle>();
        if (string.IsNullOrWhiteSpace(xml)) return items;

        bool isAtom = xml.Contains("<entry", StringComparison.OrdinalIgnoreCase);
        var matches = Regex.Matches(xml, isAtom ? @"<entry\b[^>]*>(.*?)</entry>" : @"<item\b[^>]*>(.*?)</item>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        int id = 100;
        foreach (Match m in matches)
        {
            string b = m.Groups[1].Value;
            string title = Tag(b, "title");
            if (string.IsNullOrWhiteSpace(title)) continue;
            string desc = isAtom ? (Tag(b, "content") is { Length: > 0 } ct ? ct : Tag(b, "summary")) : Tag(b, "description");
            string date = isAtom ? Tag(b, "updated") : Tag(b, "pubDate");
            string link = Tag(b, "link");
            if (string.IsNullOrEmpty(link) && isAtom)
            {
                var lm = Regex.Match(b, "<link[^>]+href=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
                if (lm.Success) link = lm.Groups[1].Value;
            }
            items.Add(new FeedArticle
            {
                Id = id++, Category = cat, SourceName = sourceName, AccentRgb = rgb,
                Author = sourceName, DateStr = string.IsNullOrEmpty(date) ? "2026-12-28" : date,
                ReadMinutes = Math.Max(1, desc.Length / 260),
                Title = title, Link = link, Summary = desc, Unread = true
            });
        }
        return items;
    }
}

public sealed class FeedStore
{
    public readonly List<FeedSource> Sources = new();
    public readonly List<FeedArticle> Articles = new();

    public FeedStore(bool english = false)
    {
        SeedSources();
        LoadEdition(english);
    }

    void SeedSources()
    {
        Sources.Clear();
        Sources.Add(new FeedSource { Name = "Buitenzorg Dev Blog", XmlUrl = "https://buitenzorg.os/rss.xml", Category = FeedCategory.Tech, AccentRgb = 0x10B981 });
        Sources.Add(new FeedSource { Name = "Rust & Systems Weekly", XmlUrl = "https://systems.example.org/atom.xml", Category = FeedCategory.Tech, AccentRgb = 0x38BDF8 });
        Sources.Add(new FeedSource { Name = "Sains Nusantara", XmlUrl = "https://sains.nusantara.edu/feed.xml", Category = FeedCategory.Science, AccentRgb = 0xA78BFA });
        Sources.Add(new FeedSource { Name = "Ekonomi Digital ID", XmlUrl = "https://bisnis.nusantara.id/rss.xml", Category = FeedCategory.Business, AccentRgb = 0xF59E0B });
    }

    public void LoadEdition(bool en)
    {
        Articles.Clear();
        int id = 1;
        if (en)
        {
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Tech, SourceName = "Buitenzorg Dev Blog", AccentRgb = 0x10B981,
                Author = "Gravicode Engineering", DateStr = "2026-12-28 · 08:30", ReadMinutes = 4,
                Title = "Wave 2 Complete: 23 Offline Bilingual Apps Verified on Buitenzorg OS",
                Link = "https://buitenzorg.os/blog/wave2-complete",
                Summary = "Buitenzorg OS has crossed 23 fully verified native desktop apps spanning Office, Finance, Graphics, Education, Security, Communication, Developer, Multimedia, Internet, and Games.\n\nEvery universal .bzpkg package averages roughly 130 KB of managed C# .NET 10 bytecode compiled live by RustCLR JIT — booting straight from a Rust microkernel in 333 milliseconds without external cloud dependencies.\n\nEach release ships with instant Indonesian and English localization, Dark & Light themes, live QEMU screenshots, and SHA-256 package digests.",
                Unread = true, Bookmarked = true
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Tech, SourceName = "Rust & Systems Weekly", AccentRgb = 0x38BDF8,
                Author = "R. Prasetyo", DateStr = "2026-12-27 · 19:15", ReadMinutes = 5,
                Title = "Why Hybrid Ring-0 Rust + Ring-3 Managed JIT Is Winning Desktop Efficiency",
                Link = "https://systems.example.org/hybrid-rust-clr",
                Summary = "Combining memory-safe Rust in the kernel and device drivers with a compact .NET managed JIT in userland gives application authors garbage-collected ergonomics while keeping total RAM footprints under a few megabytes per app.\n\nBenchmarks from QEMU x86-64 show pure-managed apps like TebakKata and PikselKarya running interactively in under 1.2 MiB of live managed heap.",
                Unread = true, Bookmarked = false
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Science, SourceName = "Sains Nusantara", AccentRgb = 0xA78BFA,
                Author = "Dr. Ratna Sari", DateStr = "2026-12-27 · 13:40", ReadMinutes = 3,
                Title = "Interactive Calculus Labs Go 100% Offline in Tropical Research Campuses",
                Link = "https://sains.nusantara.edu/offline-calculus",
                Summary = "Field campuses and remote STEM labs often lack reliable broadband connectivity. Offline graphing tools like GrafikaMath and visual concept mappers like PetaPikir allow students to explore Simpson's Rule integration, tangent derivatives, and root finding without waiting for cloud notebooks.",
                Unread = true, Bookmarked = true
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Business, SourceName = "Ekonomi Digital ID", AccentRgb = 0xF59E0B,
                Author = "A. Nugroho", DateStr = "2026-12-26 · 16:00", ReadMinutes = 3,
                Title = "Local-First Ledger Tools Empower Indonesian SMEs with Zero Subscription Lock-In",
                Link = "https://bisnis.nusantara.id/local-first-sme",
                Summary = "Small businesses across Bogor, Bandung, and Yogyakarta increasingly prefer local-first bookkeeping tools that store cashflow data in open CSV and lightweight ledger files rather than recurring SaaS subscriptions.\n\nBuilt-in 11% VAT invoice generation and multi-wallet tracking make daily reconciliation effortless.",
                Unread = false, Bookmarked = false
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Tech, SourceName = "Buitenzorg Dev Blog", AccentRgb = 0x10B981,
                Author = "Audio Systems Team", DateStr = "2026-12-26 · 10:12", ReadMinutes = 4,
                Title = "Procedural 16-Bit PCM Synthesis: Building Kendang & 808 Drums in Pure C#",
                Link = "https://buitenzorg.os/blog/iramabeat-pcm",
                Summary = "Instead of bundling megabytes of WAV audio samples, IramaBeat synthesizes Kick 808 pitch sweeps, xorshift noise snares, resonant Nusantara Kendang drums, and pentatonic synth basslines directly into 16-bit RIFF/WAVE buffers at runtime.",
                Unread = false, Bookmarked = false
            });
        }
        else
        {
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Tech, SourceName = "Buitenzorg Dev Blog", AccentRgb = 0x10B981,
                Author = "Tim Rekayasa Gravicode", DateStr = "2026-12-28 · 08:30", ReadMinutes = 4,
                Title = "Wave 2 Tuntas: 23 Aplikasi Dwibahasa Luring Terverifikasi di Buitenzorg OS",
                Link = "https://buitenzorg.os/blog/wave2-complete",
                Summary = "Ekosistem Buitenzorg OS kini melampaui 23 aplikasi desktop terverifikasi lintas kategori Kantor, Keuangan, Grafis, Edukasi, Keamanan, Komunikasi, Pengembang, Multimedia, Internet, dan Gim.\n\nSetiap paket universal .bzpkg berukuran rata-rata ~130 KB bytecode C# .NET 10 yang dikompilasi langsung oleh RustCLR JIT — berjalan di atas kernel Rust dengan waktu boot 333 milidetik tanpa ketergantungan cloud.\n\nSeluruh aplikasi dilengkapi antarmuka dwibahasa Indonesia & Inggris, tema Gelap/Terang, tangkapan layar QEMU asli, serta verifikasi checksum SHA-256.",
                Unread = true, Bookmarked = true
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Tech, SourceName = "Rust & Systems Weekly", AccentRgb = 0x38BDF8,
                Author = "R. Prasetyo", DateStr = "2026-12-27 · 19:15", ReadMinutes = 5,
                Title = "Mengapa Arsitektur Hibrida Kernel Rust + JIT Terkelola Sangat Efisien",
                Link = "https://systems.example.org/hybrid-rust-clr",
                Summary = "Memadukan keamanan memori Rust di ring-0 bersama runtime JIT .NET ringkas di ring-3 memberikan produktivitas tinggi bagi pengembang aplikasi sekaligus menjaga pemakaian RAM tetap sangat hemat.\n\nTolok ukur QEMU x86-64 mencatat aplikasi seperti TebakKata dan PikselKarya berjalan responsif dengan memori aktif di bawah 1,2 MiB.",
                Unread = true, Bookmarked = false
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Science, SourceName = "Sains Nusantara", AccentRgb = 0xA78BFA,
                Author = "Dr. Ratna Sari", DateStr = "2026-12-27 · 13:40", ReadMinutes = 3,
                Title = "Laboratorium Kalkulus Interaktif 100% Luring di Kampus Nusantara",
                Link = "https://sains.nusantara.edu/offline-calculus",
                Summary = "Kampus daerah dan laboratorium praktikum STEM kerap terkendala koneksi internet. Perangkat grafik luring seperti GrafikaMath dan pemeta konsep PetaPikir memungkinkan mahasiswa mengeksplorasi integral Simpson, garis singgung turunan, dan pencarian akar real tanpa bergantung pada server cloud.",
                Unread = true, Bookmarked = true
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Business, SourceName = "Ekonomi Digital ID", AccentRgb = 0xF59E0B,
                Author = "A. Nugroho", DateStr = "2026-12-26 · 16:00", ReadMinutes = 3,
                Title = "Pembukuan Local-First Bantu UMKM Kelola Arus Kas Tanpa Biaya Langganan",
                Link = "https://bisnis.nusantara.id/local-first-sme",
                Summary = "Pelaku UMKM di Bogor, Bandung, hingga Yogyakarta semakin menggemari aplikasi keuangan luring yang menyimpan data dalam format terbuka CSV dan buku kas ringan tanpa ketergantungan langganan bulanan.\n\nFaktur PPN 11% otomatis dan pelacakan multi-dompet mempermudah rekonsiliasi harian.",
                Unread = false, Bookmarked = false
            });
            Articles.Add(new FeedArticle
            {
                Id = id++, Category = FeedCategory.Tech, SourceName = "Buitenzorg Dev Blog", AccentRgb = 0x10B981,
                Author = "Tim Audio Sistem", DateStr = "2026-12-26 · 10:12", ReadMinutes = 4,
                Title = "Sintesis PCM 16-Bit Prosedural: Membangun Kendang & 808 dalam C# Murni",
                Link = "https://buitenzorg.os/blog/iramabeat-pcm",
                Summary = "Alih-alih menyertakan sampel WAV berukuran puluhan megabita, IramaBeat menyintesis sapuan pitch Kick 808, snare, gendang Kendang bernada ganda, dan bass pentatonik langsung ke buffer RIFF/WAVE 16-bit secara real-time.",
                Unread = false, Bookmarked = false
            });
        }
    }

    public List<FeedArticle> Filter(FeedCategory cat, string query)
    {
        string q = (query ?? "").Trim();
        var list = new List<FeedArticle>();
        foreach (var a in Articles)
        {
            bool matchCat = cat == FeedCategory.All || (cat == FeedCategory.Saved ? a.Bookmarked : a.Category == cat);
            if (!matchCat) continue;
            if (q.Length > 0 &&
                !a.Title.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !a.SourceName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !a.Summary.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(a);
        }
        return list;
    }

    public int CountCat(FeedCategory cat)
    {
        int n = 0;
        foreach (var a in Articles)
        {
            if (cat == FeedCategory.All && a.Unread) n++;
            else if (cat == FeedCategory.Saved && a.Bookmarked) n++;
            else if (a.Category == cat && a.Unread) n++;
        }
        return n;
    }

    public void MarkAllRead() { foreach (var a in Articles) a.Unread = false; }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "KabarFeed");
    }

    public string SaveState(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "READSTATE.KBF");
        var sb = new StringBuilder();
        sb.AppendLine("KABARFEED_V1");
        foreach (var a in Articles) sb.AppendLine($"A|{a.Id}|{(a.Unread ? 1 : 0)}|{(a.Bookmarked ? 1 : 0)}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public string ExportOpml(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "FEEDS.OPML");
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<opml version=\"2.0\">");
        sb.AppendLine("  <head><title>KabarFeed Subscriptions — Buitenzorg OS</title></head>");
        sb.AppendLine("  <body>");
        foreach (var s in Sources)
            sb.AppendLine($"    <outline type=\"rss\" text=\"{s.Name}\" title=\"{s.Name}\" xmlUrl=\"{s.XmlUrl}\" />");
        sb.AppendLine("  </body>");
        sb.AppendLine("</opml>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
