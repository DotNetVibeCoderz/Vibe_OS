using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Naskah.Core;

public enum DocBlockKind { H1, H2, H3, Paragraph, Bullet, Numbered, Quote, Rule, Table, Code }

public sealed class DocBlock
{
    public DocBlockKind Kind;
    public string Text = "";
    public string Prefix = "";
    public List<string[]> TableRows;
}

public readonly struct DocStats
{
    public readonly int Words, Chars, Lines, ReadingMinutes;
    public DocStats(int words, int chars, int lines, int readMin)
    { Words = words; Chars = chars; Lines = lines; ReadingMinutes = readMin; }
}

/// <summary>
/// Structured Markdown/Document model, parser, templates (ID & EN), metrics, and HTML/MD exporters.
/// </summary>
public sealed class DocumentModel
{
    public string Title { get; set; } = "Naskah Baru";
    public string TemplateKey { get; set; } = "report";
    public string Body { get; set; } = "";

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/NASKAH";
        if (Directory.Exists("/ram")) return "/ram/NASKAH";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgNaskah");
    }

    public static DocumentModel FromTemplate(string key, bool en)
    {
        string k = (key ?? "report").ToLowerInvariant();
        return k switch
        {
            "letter" => new DocumentModel
            {
                TemplateKey = "letter",
                Title = en ? "Official Cooperation Letter" : "Surat Resmi Kerja Sama",
                Body = en ? LetterEn : LetterId
            },
            "cv" => new DocumentModel
            {
                TemplateKey = "cv",
                Title = en ? "Curriculum Vitae — Raka Pratama" : "Daftar Riwayat Hidup — Raka Pratama",
                Body = en ? CvEn : CvId
            },
            _ => new DocumentModel
            {
                TemplateKey = "report",
                Title = en ? "Q4 Quarterly System Report" : "Laporan Progres Triwulan IV",
                Body = en ? ReportEn : ReportId
            }
        };
    }

    public DocStats ComputeStats()
    {
        string text = Body ?? "";
        int chars = text.Length;
        int lines = string.IsNullOrEmpty(text) ? 0 : text.Replace("\r\n", "\n").Split('\n').Length;
        int words = 0;
        bool inWord = false;
        for (int i = 0; i < text.Length; i++)
        {
            bool isW = char.IsLetterOrDigit(text[i]);
            if (isW && !inWord) words++;
            inWord = isW;
        }
        int mins = Math.Max(1, (words + 179) / 180);
        return new DocStats(words, chars, lines, mins);
    }

    public List<DocBlock> ParseBlocks()
    {
        var list = new List<DocBlock>();
        var rawLines = (Body ?? "").Replace("\r\n", "\n").Split('\n');
        int i = 0;
        while (i < rawLines.Length)
        {
            string ln = rawLines[i].TrimEnd();
            string tr = ln.Trim();
            if (string.IsNullOrEmpty(tr)) { i++; continue; }

            if (tr.StartsWith("```"))
            {
                var sb = new StringBuilder();
                i++;
                while (i < rawLines.Length && !rawLines[i].Trim().StartsWith("```"))
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(rawLines[i]);
                    i++;
                }
                if (i < rawLines.Length) i++;
                list.Add(new DocBlock { Kind = DocBlockKind.Code, Text = sb.ToString() });
                continue;
            }

            if (tr == "---" || tr == "***" || tr == "___")
            {
                list.Add(new DocBlock { Kind = DocBlockKind.Rule });
                i++; continue;
            }

            if (tr.StartsWith("### ")) { list.Add(new DocBlock { Kind = DocBlockKind.H3, Text = CleanInline(tr.Substring(4)) }); i++; continue; }
            if (tr.StartsWith("## "))  { list.Add(new DocBlock { Kind = DocBlockKind.H2, Text = CleanInline(tr.Substring(3)) }); i++; continue; }
            if (tr.StartsWith("# "))   { list.Add(new DocBlock { Kind = DocBlockKind.H1, Text = CleanInline(tr.Substring(2)) }); i++; continue; }
            if (tr.StartsWith("> "))   { list.Add(new DocBlock { Kind = DocBlockKind.Quote, Text = CleanInline(tr.Substring(2)) }); i++; continue; }

            if (tr.StartsWith("- ") || tr.StartsWith("* "))
            {
                list.Add(new DocBlock { Kind = DocBlockKind.Bullet, Prefix = "•", Text = CleanInline(tr.Substring(2)) });
                i++; continue;
            }

            int dotIdx = tr.IndexOf(". ", StringComparison.Ordinal);
            if (dotIdx > 0 && dotIdx <= 3 && IsAllDigits(tr.Substring(0, dotIdx)))
            {
                list.Add(new DocBlock { Kind = DocBlockKind.Numbered, Prefix = tr.Substring(0, dotIdx + 1), Text = CleanInline(tr.Substring(dotIdx + 2)) });
                i++; continue;
            }

            if (tr.StartsWith("|") && tr.Contains('|'))
            {
                var rows = new List<string[]>();
                while (i < rawLines.Length && rawLines[i].Trim().StartsWith("|"))
                {
                    string rowStr = rawLines[i].Trim().Trim('|');
                    i++;
                    if (IsSeparatorRow(rowStr)) continue;
                    var cells = rowStr.Split('|');
                    for (int c = 0; c < cells.Length; c++) cells[c] = CleanInline(cells[c].Trim());
                    rows.Add(cells);
                }
                if (rows.Count > 0)
                    list.Add(new DocBlock { Kind = DocBlockKind.Table, TableRows = rows });
                continue;
            }

            // Regular paragraph
            var para = new StringBuilder(CleanInline(tr));
            i++;
            while (i < rawLines.Length)
            {
                string nxt = rawLines[i].Trim();
                if (string.IsNullOrEmpty(nxt) || nxt.StartsWith("#") || nxt.StartsWith(">") || nxt.StartsWith("-")
                    || nxt.StartsWith("*") || nxt.StartsWith("|") || nxt.StartsWith("```") || nxt == "---")
                    break;
                para.Append(' ').Append(CleanInline(nxt));
                i++;
            }
            list.Add(new DocBlock { Kind = DocBlockKind.Paragraph, Text = para.ToString() });
        }
        return list;
    }

    static bool IsAllDigits(string s)
    {
        for (int i = 0; i < s.Length; i++) if (!char.IsDigit(s[i])) return false;
        return s.Length > 0;
    }

    static bool IsSeparatorRow(string s)
    {
        foreach (char ch in s) if (ch != '-' && ch != ':' && ch != '|' && ch != ' ') return false;
        return s.Contains('-');
    }

    public static string CleanInline(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("**", "").Replace("__", "").Replace("`", "");
    }

    public string ExportHtml()
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang=\"id\"><head><meta charset=\"utf-8\">");
        sb.AppendLine($"<title>{HtmlEsc(Title)}</title>");
        sb.AppendLine("<style>body{font-family:'Plus Jakarta Sans',sans-serif;max-width:740px;margin:40px auto;line-height:1.65;color:#14241e;padding:0 24px;}h1{border-bottom:2px solid #157354;padding-bottom:8px;}blockquote{border-left:4px solid #157354;margin:16px 0;padding:8px 16px;background:#f2f7f4;}table{border-collapse:collapse;width:100%;margin:16px 0;}th,td{border:1px solid #cbd9d1;padding:8px 10px;text-align:left;}th{background:#eaf1ed;}pre{background:#101c18;color:#eaf4ef;padding:12px 16px;border-radius:8px;overflow:auto;}</style>");
        sb.AppendLine("</head><body>");
        foreach (var b in ParseBlocks())
        {
            switch (b.Kind)
            {
                case DocBlockKind.H1: sb.AppendLine($"<h1>{HtmlEsc(b.Text)}</h1>"); break;
                case DocBlockKind.H2: sb.AppendLine($"<h2>{HtmlEsc(b.Text)}</h2>"); break;
                case DocBlockKind.H3: sb.AppendLine($"<h3>{HtmlEsc(b.Text)}</h3>"); break;
                case DocBlockKind.Quote: sb.AppendLine($"<blockquote>{HtmlEsc(b.Text)}</blockquote>"); break;
                case DocBlockKind.Bullet: sb.AppendLine($"<p>&bull; {HtmlEsc(b.Text)}</p>"); break;
                case DocBlockKind.Numbered: sb.AppendLine($"<p><strong>{HtmlEsc(b.Prefix)}</strong> {HtmlEsc(b.Text)}</p>"); break;
                case DocBlockKind.Rule: sb.AppendLine("<hr>"); break;
                case DocBlockKind.Code: sb.AppendLine($"<pre>{HtmlEsc(b.Text)}</pre>"); break;
                case DocBlockKind.Table:
                    sb.AppendLine("<table>");
                    for (int r = 0; r < b.TableRows.Count; r++)
                    {
                        string tag = r == 0 ? "th" : "td";
                        sb.Append("<tr>");
                        foreach (var cell in b.TableRows[r]) sb.Append($"<{tag}>{HtmlEsc(cell)}</{tag}>");
                        sb.AppendLine("</tr>");
                    }
                    sb.AppendLine("</table>");
                    break;
                default: sb.AppendLine($"<p>{HtmlEsc(b.Text)}</p>"); break;
            }
        }
        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    static string HtmlEsc(string s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public string SaveMarkdown(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "NASKAH1.MD");
        File.WriteAllText(path, Body ?? "", Encoding.UTF8);
        return path;
    }

    public string SaveHtml(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "NASKAH1.HTML");
        File.WriteAllText(path, ExportHtml(), Encoding.UTF8);
        return path;
    }

    const string ReportId =
@"# Laporan Progres Ekosistem Buitenzorg OS

**Disusun oleh:** Divisi Rekayasa Produk · **Tanggal:** 27 Desember 2026

> Buitenzorg OS menghadirkan fondasi kernel Rust (ring 0) dan ekosistem aplikasi terkelola C# .NET 10 JIT yang cepat, bersih, dan 100% offline.

## 1. Ringkasan Pencapaian Kuartal IV

Pada kuartal ini seluruh aplikasi produktivitas utama telah terverifikasi langsung di emulator QEMU x86-64 dengan waktu muat sub-detik serta dukungan penuh dwibahasa Indonesia dan Inggris.

- Modul **LembarKerja** mendukung 28+ formula Excel & Live Chart Studio.
- Modul **Naskah** menyediakan pratinjau halaman A4 cetak langsung & ekspor HTML.
- Modul **IngatKartu** menjalankan algoritma SM-2 dengan 4 dek belajar bawaan.

## 2. Metrik Kinerja Runtime

| Aplikasi | Paket .bzpkg | Uji Otomatis | Status |
|---|---:|---:|---|
| LembarKerja | 162 KiB | 30 / 30 OK | Rilis |
| IngatKartu | 175 KiB | 20 / 20 OK | Rilis |
| Catur Nusantara | 191 KiB | 20 / 20 OK | Rilis |
| Naskah Studio | 158 KiB | 20 / 20 OK | Aktif |

---

1. Lanjutkan pengujian kompatibilitas ARM64 & RISC-V pada rilis berikutnya.
2. Perluas templat surat dinas, laporan keuangan, dan proposal riset.";

    const string ReportEn =
@"# Buitenzorg OS Ecosystem Quarterly Report

**Prepared by:** Product Engineering · **Date:** December 27, 2026

> Buitenzorg OS unites a Rust microkernel (ring 0) with a fast, 100% offline C# .NET 10 Managed JIT application ecosystem.

## 1. Q4 Executive Highlights

All flagship daily productivity suites have passed live verification inside Buitenzorg OS QEMU x86-64 with sub-second startup and built-in bilingual Indonesian & English support.

- **LembarKerja** delivers 28+ Excel-compatible formulas & Live Chart Studio.
- **Naskah** adds real-time A4 print page preview and clean HTML export.
- **IngatKartu** runs SM-2 spaced repetition across 4 curated starter decks.

## 2. Runtime Performance Metrics

| Application | .bzpkg Size | Self-Tests | Release |
|---|---:|---:|---|
| LembarKerja | 162 KiB | 30 / 30 OK | Shipped |
| IngatKartu | 175 KiB | 20 / 20 OK | Shipped |
| Catur Nusantara | 191 KiB | 20 / 20 OK | Shipped |
| Naskah Studio | 158 KiB | 20 / 20 OK | Active |

---

1. Expand ARM64 & RISC-V verification benchmarks in the upcoming sprint.
2. Add formal letter, financial brief, and academic thesis templates.";

    const string LetterId =
@"# SURAT PERMOHONAN KERJA SAMA RISET

**Nomor:** 042/GS-BZ/XII/2026 · **Lampiran:** 1 Berkas
**Bogor, 27 Desember 2026**

Kepada Yth.
Kepala Laboratorium Sistem Operasi & Jaringan
Di Tempat

Dengan hormat,

Melalui surat ini kami mengajukan kerja sama pengembangan dan uji coba **Ekosistem Aplikasi Buitenzorg OS** untuk mendukung praktikum pemrograman sistem, aplikasi desktop terkelola .NET 10, dan komputasi mandiri 100% offline.

> Kami berkomitmen menyediakan perangkat ajar, dokumentasi terbuka, serta dukungan teknis penuh selama periode kolaborasi.

## Ruang Lingkup Kolaborasi

- Penyediaan image praktikum Buitenzorg OS dan paket aplikasi produktivitas.
- Workshop penulisan aplikasi C#, Blood, dan Rust untuk mahasiswa.
- Publikasi bersama studi performa JIT pada perangkat berdaya rendah.

Demikian surat ini kami sampaikan. Atas perhatian dan kerja sama Bapak/Ibu, kami ucapkan terima kasih.

Hormat kami,
**Tim Pengembang Buitenzorg-Apps**";

    const string LetterEn =
@"# RESEARCH COLLABORATION PROPOSAL

**Ref:** 042/GS-BZ/XII/2026 · **Enclosure:** 1 Document
**Bogor, December 27, 2026**

Dear Director,
Operating Systems & Distributed Labs

We respectfully propose an academic collaboration to evaluate and expand the **Buitenzorg OS Application Ecosystem** for systems programming courses, managed .NET 10 desktop tooling, and offline-first computing research.

> Our team is committed to supplying open documentation, curated teaching kits, and engineering mentorship throughout the semester.

## Proposed Scope

- Turnkey Buitenzorg OS lab images with full productivity & study suites.
- Hands-on workshops covering C#, Blood, and Rust application development.
- Joint benchmarking publication on RustCLR JIT efficiency.

Thank you for your time and consideration. We look forward to discussing next steps.

Sincerely,
**Buitenzorg-Apps Engineering Team**";

    const string CvId =
@"# RAKA PRATAMA, S.KOM.

**Insinyur Sistem & Aplikasi Desktop** · Bogor, Indonesia · raka@buitenzorg.dev

> Berpengalaman 6+ tahun membangun antarmuka desktop responsif, mesin grafik 2D, dan perangkat produktivitas lintas platform berbasis .NET dan Rust.

## Pengalaman Utama

### Lead Application Engineer — Gravicode Studios (2023–Sekarang)
- Merancang suite aplikasi produktivitas Buitenzorg OS (LembarKerja, Naskah, Tuntas).
- Mengoptimalkan waktu render UI hingga 60 FPS pada framebuffer software.

### Software Engineer — Nusantara Tech (2020–2023)
- Mengembangkan mesin pelaporan PDF & analisis data offline untuk 400+ UMKM.

## Keahlian Inti

| Bidang | Teknologi |
|---|---|
| Bahasa | C# (.NET 10), Rust, Blood, TypeScript, SQL |
| Grafis & UI | Buitenzorg.UI, Avalonia, SkiaSharp, SVG |
| Sistem | QEMU, Kernel ABI, Format Paket .bzpkg |";

    const string CvEn =
@"# RAKA PRATAMA, B.SC.

**Systems & Desktop Application Engineer** · Bogor, Indonesia · raka@buitenzorg.dev

> 6+ years crafting responsive desktop interfaces, 2D graphics pipelines, and offline-first productivity software in .NET and Rust.

## Core Experience

### Lead Application Engineer — Gravicode Studios (2023–Present)
- Architected the Buitenzorg OS productivity suite (LembarKerja, Naskah, Tuntas).
- Optimized software-framebuffer UI rendering pipelines to sustain 60 FPS.

### Software Engineer — Nusantara Tech (2020–2023)
- Built offline analytics and document reporting tools serving 400+ SMBs.

## Technical Skills

| Area | Stack |
|---|---|
| Languages | C# (.NET 10), Rust, Blood, TypeScript, SQL |
| Graphics & UI | Buitenzorg.UI, Avalonia, SkiaSharp, SVG |
| Systems | QEMU, Kernel ABI, Universal .bzpkg Packaging |";
}
