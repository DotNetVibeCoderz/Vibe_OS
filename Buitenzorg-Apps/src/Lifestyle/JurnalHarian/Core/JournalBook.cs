using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace JurnalHarian.Core;

public enum JournalMood { Joyful, Calm, Focused, Reflective, Tired }

public sealed class JournalEntry
{
    public string Date { get; set; } = "2026-12-28";
    public JournalMood Mood { get; set; } = JournalMood.Calm;
    public string TitleId { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string BodyId { get; set; } = "";
    public string BodyEn { get; set; } = "";
    public string GratitudeId { get; set; } = "";
    public string GratitudeEn { get; set; } = "";

    public string Title
    {
        get => I18n.IsEn && !string.IsNullOrEmpty(TitleEn) ? TitleEn : TitleId;
        set { TitleId = value; TitleEn = value; }
    }
    public string Body
    {
        get => I18n.IsEn && !string.IsNullOrEmpty(BodyEn) ? BodyEn : BodyId;
        set { BodyId = value; BodyEn = value; }
    }
    public string Gratitude
    {
        get => I18n.IsEn && !string.IsNullOrEmpty(GratitudeEn) ? GratitudeEn : GratitudeId;
        set { GratitudeId = value; GratitudeEn = value; }
    }

    public int WordCount()
    {
        var s = Body;
        if (string.IsNullOrWhiteSpace(s)) return 0;
        return s.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
    }
}

public sealed class JournalBook
{
    public List<JournalEntry> Entries { get; } = new();

    public static int MoodColor(JournalMood m) => m switch
    {
        JournalMood.Joyful     => 0xF59E0B,
        JournalMood.Calm       => 0x10B981,
        JournalMood.Focused    => 0x38BDF8,
        JournalMood.Reflective => 0xA78BFA,
        JournalMood.Tired      => 0xF43F5E,
        _                      => 0x94A3B8,
    };

    public JournalBook() => SeedDefaults();

    public void SeedDefaults()
    {
        Entries.Clear();
        Entries.Add(new JournalEntry
        {
            Date = "2026-12-28", Mood = JournalMood.Joyful,
            TitleId = "Pagi Sejuk di Bogor & Pencapaian Ekosistem",
            TitleEn = "Crisp Bogor Morning & Ecosystem Milestone",
            BodyId = "Hujan rintik semalam membuat udara Kebun Raya terasa luar biasa segar pagi ini. Berhasil menyelesaikan rangkaian aplikasi baru untuk Buitenzorg OS sambil menyeruput kopi tubruk hangat. Menulis refleksi singkat sebelum mulai bekerja sungguh menenangkan pikiran.",
            BodyEn = "Last night's rain left the Bogor Botanical Gardens air wonderfully crisp this morning. Wrapped up a fresh wave of native Buitenzorg OS apps over a warm cup of local coffee. Five quiet minutes of journaling before deep work clears the mind.",
            GratitudeId = "Bersyukur atas kesehatan, keluarga yang harmonis, dan semangat berkarya hari ini.",
            GratitudeEn = "Grateful for good health, peaceful morning focus, and joyful craft.",
        });
        Entries.Add(new JournalEntry
        {
            Date = "2026-12-27", Mood = JournalMood.Focused,
            TitleId = "Sesi Deep Work & Arsitektur Skia",
            TitleEn = "Deep Work Session & Skia Graphics Craft",
            BodyId = "Menghabiskan tiga sesi Pomodoro tanpa gangguan notifikasi. Merancang visualisasi peta kartografi dan diagram orbital atom langsung di atas framebuffer membuat pekerjaan terasa seperti karya seni.",
            BodyEn = "Completed three uninterrupted Pomodoro blocks without phone distractions. Crafting vector cartography and atomic orbital visuals directly on the native framebuffer felt deeply rewarding.",
            GratitudeId = "Alhamdulillah ide desain mengalir lancar tanpa hambatan besar.",
            GratitudeEn = "Thankful for calm concentration and clean technical breakthroughs.",
        });
        Entries.Add(new JournalEntry
        {
            Date = "2026-12-26", Mood = JournalMood.Calm,
            TitleId = "Jalan Sore & Membaca Buku Fisika",
            TitleEn = "Evening Walk & Physics Reading",
            BodyId = "Berjalan santai selama empat puluh menit sore ini sambil menikmati langit senja jingga. Melanjutkan bab mekanika gelombang sebelum tidur membantu istirahat lebih nyenyak.",
            BodyEn = "Took a quiet forty-minute twilight stroll beneath amber clouds. Read two chapters on wave mechanics before bed and felt completely recharged.",
            GratitudeId = "Waktu tenang bersama keluarga dan udara sore yang teduh.",
            GratitudeEn = "Unrushed evening time with family and cool tropical breeze.",
        });
        Entries.Add(new JournalEntry
        {
            Date = "2026-12-25", Mood = JournalMood.Reflective,
            TitleId = "Evaluasi Akhir Tahun & Rencana 2027",
            TitleEn = "Year-End Reflection & 2027 Goals",
            BodyId = "Melihat kembali perjalanan setahun terakhir: hal-hal kecil yang dilakukan konsisten setiap hari ternyata menghasilkan lompatan besar. Fokus tahun depan adalah kualitas, kesederhanaan, dan manfaat nyata bagi komunitas.",
            BodyEn = "Looking back over the year: small daily habits compounded into remarkable leaps. Next year's theme is craftsmanship, simplicity, and lasting usefulness for the community.",
            GratitudeId = "Setiap pelajaran berharga dan dukungan sahabat sepanjang tahun.",
            GratitudeEn = "Every meaningful lesson and supportive teammate along the way.",
        });
        Entries.Add(new JournalEntry
        {
            Date = "2026-12-24", Mood = JournalMood.Tired,
            TitleId = "Hari Panjang, Saatnya Istirahat Lebih Awal",
            TitleEn = "Long Sprint Day — Early Rest Needed",
            BodyId = "Jadwal rapat dan debugging hari ini cukup padat sehingga energi terasa terkuras menjelang malam. Memutuskan menutup layar lebih awal, minum teh melati hangat, dan tidur delapan jam penuh.",
            BodyEn = "Back-to-back reviews and debugging drained my battery by sunset. Decided to close the lid early, brew jasmine tea, and get a full eight hours of restorative sleep.",
            GratitudeId = "Mengingat pentingnya istirahat sebagai bagian dari produktivitas sejati.",
            GratitudeEn = "Remembering that deliberate rest is part of sustainable craft.",
        });
    }

    public List<JournalEntry> Filter(JournalMood? mood)
    {
        if (!mood.HasValue) return new List<JournalEntry>(Entries);
        var list = new List<JournalEntry>();
        foreach (var e in Entries) if (e.Mood == mood.Value) list.Add(e);
        return list;
    }

    public int TotalWords()
    {
        int sum = 0;
        foreach (var e in Entries) sum += e.WordCount();
        return sum;
    }

    public JournalEntry AddNew(string date, JournalMood mood, string title, string body, string gratitude)
    {
        var e = new JournalEntry
        {
            Date = date, Mood = mood,
            TitleId = title, TitleEn = title,
            BodyId = body, BodyEn = body,
            GratitudeId = gratitude, GratitudeEn = gratitude,
        };
        Entries.Insert(0, e);
        return e;
    }

    public string SaveJrn(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "JURNAL.JRN");
        var sb = new StringBuilder();
        sb.AppendLine("JRN1");
        foreach (var e in Entries)
        {
            sb.Append(Esc(e.Date)).Append('|')
              .Append((int)e.Mood).Append('|')
              .Append(Esc(e.Title)).Append('|')
              .Append(Esc(e.Body)).Append('|')
              .AppendLine(Esc(e.Gratitude));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public static JournalBook LoadJrn(string path)
    {
        var b = new JournalBook();
        b.Entries.Clear();
        var lines = File.ReadAllLines(path);
        for (int i = 1; i < lines.Length; i++)
        {
            var p = lines[i].Split('|');
            if (p.Length >= 5 && int.TryParse(p[1], out int m))
            {
                b.Entries.Add(new JournalEntry
                {
                    Date = Unesc(p[0]), Mood = (JournalMood)m,
                    TitleId = Unesc(p[2]), TitleEn = Unesc(p[2]),
                    BodyId = Unesc(p[3]), BodyEn = Unesc(p[3]),
                    GratitudeId = Unesc(p[4]), GratitudeEn = Unesc(p[4]),
                });
            }
        }
        return b;
    }

    public string ExportMarkdown(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "JURNAL.MD");
        var sb = new StringBuilder();
        sb.AppendLine("# JurnalHarian — Buitenzorg OS");
        sb.AppendLine();
        foreach (var e in Entries)
        {
            sb.AppendLine($"## {e.Date} — {e.Title}");
            sb.AppendLine($"- **Mood**: {I18n.MoodName(e.Mood)}");
            sb.AppendLine($"- **Gratitude**: {e.Gratitude}");
            sb.AppendLine();
            sb.AppendLine(e.Body);
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    static string Esc(string s) => (s ?? "").Replace("|", "/").Replace("\r", "").Replace("\n", "\\n");
    static string Unesc(string s) => (s ?? "").Replace("\\n", "\n");
}
