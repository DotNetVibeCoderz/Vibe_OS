using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Slaid.Core;

public enum SlideLayout { Hero = 0, Bullets = 1, Metrics = 2, Quote = 3 }
public enum DeckTheme { Obsidian = 0, Sapphire = 1, Ivory = 2 }

public sealed class Slide
{
    public string Eyebrow = "";
    public string Title = "";
    public string Subtitle = "";
    public string Body = ""; // newline separated items; for Metrics: "Label|Value|Sub"
    public string SpeakerNotes = "";
    public SlideLayout Layout = SlideLayout.Bullets;
}

public sealed class PresentationDeck
{
    public readonly List<Slide> Slides = new();
    public int ActiveIndex { get; set; }
    public DeckTheme Style { get; set; } = DeckTheme.Obsidian;

    public Slide Active => Slides[Math.Clamp(ActiveIndex, 0, Slides.Count - 1)];

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/SLAID";
        if (Directory.Exists("/ram")) return "/ram/SLAID";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgSlaid");
    }

    public static PresentationDeck CreateDefault(bool en)
    {
        var d = new PresentationDeck();
        if (en)
        {
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Hero,
                Eyebrow = "KEYNOTE 2026 · BUITENZORG OS",
                Title = "Modern Offline Computing",
                Subtitle = "Rust Microkernel (Ring 0) + C# .NET 10 Managed JIT Ecosystem",
                Body = "Gravicode Studios · Universal .bzpkg across x86-64, ARM64 & RISC-V",
                SpeakerNotes = "Welcome audience; emphasize 222ms kernel boot and zero cloud lock-in."
            });
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Bullets,
                Eyebrow = "ECOSYSTEM PILLARS",
                Title = "Built for Work, Study & Play",
                Subtitle = "100% bilingual Indonesian & English applications",
                Body = "Office Suite: LembarKerja spreadsheets, Naskah A4 docs & Slaid decks\nProductivity: Kalender dual Gregorian/Hijri, Tuntas Kanban + Pomodoro\nSecurity & Study: KunciBrankas 2FA, IngatKartu SM-2, KamusNusantara\nGames: Catur Nusantara Alpha-Beta AI, Sudoku MRV & TebakKata",
                SpeakerNotes = "Highlight that every single app passes automated QEMU self-tests."
            });
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Metrics,
                Eyebrow = "RUNTIME TELEMETRY",
                Title = "QEMU x86-64 Benchmarks",
                Subtitle = "Measured live on RustCLR Managed JIT",
                Body = "Desktop Boot|222 ms|Kernel to Compositor\nUniversal Pkg|140 KiB|Average .bzpkg Size\nBilingual UI|ID + EN|Live Instant Toggle\nSelf-Test Pass|100%|Zero Failed Checks",
                SpeakerNotes = "Point out the tiny footprint of managed IL packages vs Electron."
            });
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Quote,
                Eyebrow = "DESIGN PHILOSOPHY",
                Title = "Zonder Zorg — Without Worry",
                Subtitle = "— Buitenzorg OS Engineering Manifesto",
                Body = "Software should start in milliseconds, respect your privacy 100% offline, and feel crafted like a precision instrument.",
                SpeakerNotes = "Pause 3 seconds on the manifesto quote before closing."
            });
        }
        else
        {
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Hero,
                Eyebrow = "KEYNOTE 2026 · BUITENZORG OS",
                Title = "Komputasi Luring Modern",
                Subtitle = "Kernel Rust (Ring 0) + Ekosistem Aplikasi C# .NET 10 Managed JIT",
                Body = "Gravicode Studios · Paket Universal .bzpkg untuk x86-64, ARM64 & RISC-V",
                SpeakerNotes = "Sapa audiens; tekankan waktu boot kernel 222 ms dan kemandirian 100% offline."
            });
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Bullets,
                Eyebrow = "PILAR EKOSISTEM",
                Title = "Siap untuk Kerja, Belajar & Bermain",
                Subtitle = "Seluruh aplikasi mendukung dwibahasa Indonesia & Inggris",
                Body = "Perkantoran: LembarKerja (28+ formula), Naskah A4 & Slaid 16:9\nProduktivitas: Kalender Masehi/Hijriah, Tuntas Kanban + Pomodoro\nKeamanan & Belajar: KunciBrankas 2FA, IngatKartu SM-2, KamusNusantara\nPermainan: Catur Nusantara AI Alpha-Beta, Sudoku MRV & TebakKata",
                SpeakerNotes = "Jelaskan setiap aplikasi teruji otomatis langsung di emulator QEMU."
            });
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Metrics,
                Eyebrow = "TELEMETRI RUNTIME",
                Title = "Tolok Ukur Live QEMU x86-64",
                Subtitle = "Diukur langsung pada RustCLR Managed JIT",
                Body = "Boot Desktop|222 ms|Kernel ke Compositor\nUkuran Paket|140 KiB|Rata-rata .bzpkg\nAntarmuka|ID + EN|Peralihan Instan\nUji Otomatis|100%|0 Gagal di QEMU",
                SpeakerNotes = "Bandingkan efisiensi paket bytecode .bzpkg ratusan kilobyte vs aplikasi desktop modern."
            });
            d.Slides.Add(new Slide
            {
                Layout = SlideLayout.Quote,
                Eyebrow = "FILOSOFI DESAIN",
                Title = "Zonder Zorg — Tanpa Kekhawatiran",
                Subtitle = "— Manifesto Rekayasa Buitenzorg OS",
                Body = "Perangkat lunak semestinya menyala dalam milidetik, menjaga privasi 100% luring, dan terasa rapi layaknya instrumen presisi.",
                SpeakerNotes = "Berikan jeda singkat sebelum sesi tanya jawab."
            });
        }
        return d;
    }

    public Slide AddSlide(bool en)
    {
        var s = new Slide
        {
            Layout = SlideLayout.Bullets,
            Eyebrow = en ? "NEW SECTION" : "BAGIAN BARU",
            Title = en ? $"Slide {Slides.Count + 1}" : $"Slide {Slides.Count + 1}",
            Subtitle = en ? "Click title or body below to customize" : "Sunting judul atau isi pada panel bawah",
            Body = en ? "Key highlight number one\nKey highlight number two\nNext actionable milestone" : "Poin utama pertama\nPoin utama kedua\nLangkah tindak lanjut berikutnya",
            SpeakerNotes = ""
        };
        Slides.Add(s);
        ActiveIndex = Slides.Count - 1;
        return s;
    }

    public bool DeleteActive()
    {
        if (Slides.Count <= 1) return false;
        Slides.RemoveAt(ActiveIndex);
        ActiveIndex = Math.Clamp(ActiveIndex, 0, Slides.Count - 1);
        return true;
    }

    public string SaveSld(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "DECK1.SLD");
        var sb = new StringBuilder();
        sb.AppendLine($"SLD1|{(int)Style}");
        foreach (var s in Slides)
            sb.AppendLine($"{(int)s.Layout}|{Esc(s.Eyebrow)}|{Esc(s.Title)}|{Esc(s.Subtitle)}|{Esc(s.Body)}|{Esc(s.SpeakerNotes)}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static PresentationDeck LoadSld(string path)
    {
        var d = new PresentationDeck();
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line.StartsWith("SLD1|"))
            {
                if (int.TryParse(line.Substring(5), out int st)) d.Style = (DeckTheme)Math.Clamp(st, 0, 2);
            }
            else if (!string.IsNullOrWhiteSpace(line))
            {
                var p = line.Split('|', 6);
                if (p.Length == 6 && int.TryParse(p[0], out int lay))
                {
                    d.Slides.Add(new Slide
                    {
                        Layout = (SlideLayout)Math.Clamp(lay, 0, 3),
                        Eyebrow = Unesc(p[1]), Title = Unesc(p[2]), Subtitle = Unesc(p[3]),
                        Body = Unesc(p[4]), SpeakerNotes = Unesc(p[5])
                    });
                }
            }
        }
        return d.Slides.Count == 0 ? CreateDefault(false) : d;
    }

    public string ExportHtml(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "DECK1.HTML");
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Slaid Presentation</title>");
        sb.AppendLine("<style>body{margin:0;background:#0a1210;color:#eef5f2;font-family:'Plus Jakarta Sans',sans-serif;}.slide{max-width:960px;min-height:540px;margin:32px auto;padding:56px;border-radius:18px;background:#111d1a;border:1px solid #243b34;box-sizing:border-box;}h1{font-size:44px;margin:12px 0;}p.eyebrow{color:#56c79a;font-weight:700;letter-spacing:1.4px;font-size:13px;}li{margin:10px 0;font-size:20px;}</style></head><body>");
        for (int i = 0; i < Slides.Count; i++)
        {
            var s = Slides[i];
            sb.AppendLine($"<section class=\"slide\"><p class=\"eyebrow\">{HtmlEsc(s.Eyebrow)} · {i + 1}/{Slides.Count}</p><h1>{HtmlEsc(s.Title)}</h1><p>{HtmlEsc(s.Subtitle)}</p><ul>");
            foreach (var ln in (s.Body ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
                sb.AppendLine($"<li>{HtmlEsc(ln.Replace("|", " — "))}</li>");
            sb.AppendLine("</ul></section>");
        }
        sb.AppendLine("</body></html>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "").Replace("|", "/");
    static string Unesc(string s) => (s ?? "").Replace("\\n", "\n").Replace("\\\\", "\\");
    static string HtmlEsc(string s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
