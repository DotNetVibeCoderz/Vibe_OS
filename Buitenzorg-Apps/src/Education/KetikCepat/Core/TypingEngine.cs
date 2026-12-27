using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KetikCepat.Core;

public sealed class TypingLesson
{
    public string Id, TitleId, TitleEn, Prompt;
    public string Title => I18n.IsEn ? TitleEn : TitleId;
}

/// <summary>
/// 10-finger typing engine: 6 curated lessons (Home Row, Indonesian, English, C#/Rust Code, Symbols),
/// live WPM & accuracy metrics, per-key mistake tracking (weakest keys), finger zone mapping, & score log.
/// </summary>
public sealed class TypingEngine
{
    public static readonly TypingLesson[] Lessons =
    {
        new() { Id = "home",  TitleId = "1. Baris Utama",   TitleEn = "1. Home Row",
                Prompt = "asdf jkl; fjdk slaj asdf jkl; dad ask fall flask salad lad sad glad ask all flask" },
        new() { Id = "top",   TitleId = "2. Baris Atas",    TitleEn = "2. Top Row",
                Prompt = "quiet power write quote type your rapid work pure true trip wire rope pier port" },
        new() { Id = "id",    TitleId = "3. Prosa ID",      TitleEn = "3. Indonesian",
                Prompt = "Kebun Raya Bogor menyejukkan kota hujan sementara Buitenzorg OS menjalankan aplikasi modern secara luring dengan cepat dan bersih." },
        new() { Id = "en",    TitleId = "4. Prosa EN",      TitleEn = "4. English",
                Prompt = "Clean engineering blends speed, clarity, and craft. Practicing ten minutes each day builds effortless touch typing fluency across every project." },
        new() { Id = "code",  TitleId = "5. Kode C#/Rust",  TitleEn = "5. C# & Rust",
                Prompt = "public sealed class Kernel { int run(int x) => x * 2; } fn main() { println!(\"Buitenzorg OS\"); }" },
        new() { Id = "num",   TitleId = "6. Angka & Simbol",TitleEn = "6. Numbers",
                Prompt = "2026 + 48% = 95.5; (1280 x 720) @ 60Hz -> #100 / $25.00 [v1.0.0] & 30/30 OK!" },
    };

    public int LessonIndex { get; private set; } = 2; // Start on Indonesian Prose
    public string Target => Lessons[LessonIndex].Prompt;
    public int Cursor { get; private set; }
    public int TotalTyped { get; private set; }
    public int TotalErrors { get; private set; }
    public double ElapsedSeconds { get; set; }
    public bool Started { get; private set; }
    public bool Finished => Cursor >= Target.Length;
    public int BestWpm { get; set; } = 64;
    public int SessionsCompleted { get; set; } = 5;

    public readonly bool[] HadErrorAt = new bool[256];
    public readonly Dictionary<char, int> KeyErrors = new();

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/KETIK";
        if (Directory.Exists("/ram")) return "/ram/KETIK";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgKetik");
    }

    public void SelectLesson(int idx)
    {
        LessonIndex = ((idx % Lessons.Length) + Lessons.Length) % Lessons.Length;
        Reset();
    }

    public void Reset()
    {
        Cursor = 0;
        TotalTyped = 0;
        TotalErrors = 0;
        ElapsedSeconds = 0;
        Started = false;
        Array.Clear(HadErrorAt);
        KeyErrors.Clear();
    }

    public bool TypeChar(char ch)
    {
        if (Finished) return false;
        if (!Started) Started = true;
        TotalTyped++;
        char expected = Target[Cursor];
        if (ch == expected)
        {
            Cursor++;
            if (Finished)
            {
                SessionsCompleted++;
                int w = CurrentWpm;
                if (w > BestWpm) BestWpm = w;
            }
            return true;
        }
        TotalErrors++;
        if (Cursor < HadErrorAt.Length) HadErrorAt[Cursor] = true;
        char k = char.ToLowerInvariant(expected);
        KeyErrors[k] = KeyErrors.TryGetValue(k, out int cur) ? cur + 1 : 1;
        return false;
    }

    public void Backspace()
    {
        if (Cursor > 0) Cursor--;
    }

    public int CurrentWpm
    {
        get
        {
            double mins = Math.Max(ElapsedSeconds, 1.0) / 60.0;
            return Cursor == 0 ? 0 : (int)Math.Round((Cursor / 5.0) / mins);
        }
    }

    public int AccuracyPercent => TotalTyped == 0 ? 100 : (int)Math.Clamp(Math.Round((TotalTyped - TotalErrors) * 100.0 / TotalTyped), 0, 100);
    public int ProgressPercent => Target.Length == 0 ? 0 : (int)Math.Round(Cursor * 100.0 / Target.Length);
    public char NextExpected => Finished ? ' ' : Target[Cursor];

    public string WeakestKeysSummary()
    {
        if (KeyErrors.Count == 0) return "—";
        var list = new List<(char Ch, int Cnt)>();
        foreach (var kv in KeyErrors) list.Add((kv.Key, kv.Value));
        list.Sort((a, b) => b.Cnt.CompareTo(a.Cnt));
        var sb = new StringBuilder();
        for (int i = 0; i < Math.Min(4, list.Count); i++)
        {
            if (i > 0) sb.Append("  ·  ");
            sb.Append(list[i].Ch == ' ' ? "SPACE" : char.ToUpperInvariant(list[i].Ch).ToString()).Append(" (").Append(list[i].Cnt).Append(')');
        }
        return sb.ToString();
    }

    /// <summary>Simulates realistic mid-lesson progress for showcase screenshots.</summary>
    public void SimulateDemoProgress(double fraction = 0.44)
    {
        Reset();
        int count = Math.Clamp((int)(Target.Length * fraction), 8, Target.Length - 6);
        for (int i = 0; i < count; i++)
        {
            if (i == 12 || i == 29) TypeChar('!'); // realistic 2 minor slips
            TypeChar(Target[i]);
        }
        ElapsedSeconds = Math.Max(6.0, (count / 5.0) / 68.0 * 60.0); // ~68 WPM
    }

    /// <summary>Returns finger zone (0..7 = LP,LR,LM,LI,RI,RM,RR,RP; 8 = Thumb).</summary>
    public static int FingerZone(char ch)
    {
        char c = char.ToLowerInvariant(ch);
        if (c == ' ') return 8;
        if ("1qaz!".Contains(c)) return 0;
        if ("2wsx@".Contains(c)) return 1;
        if ("3edc#".Contains(c)) return 2;
        if ("45rtfgvb$%".Contains(c)) return 3;
        if ("67yuhjnm^&".Contains(c)) return 4;
        if ("8ik,*".Contains(c)) return 5;
        if ("9ol.(".Contains(c)) return 6;
        return 7;
    }

    public static string FingerLabel(int zone) => zone switch
    {
        0 => I18n.T("f.lp"),
        1 => I18n.T("f.lr"),
        2 => I18n.T("f.lm"),
        3 => I18n.T("f.li"),
        4 => I18n.T("f.ri"),
        5 => I18n.T("f.rm"),
        6 => I18n.T("f.rr"),
        7 => I18n.T("f.rp"),
        _ => I18n.T("f.th"),
    };

    public string SaveScores(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "SCORES.KTC");
        File.WriteAllText(path, $"KTC1|{BestWpm}|{SessionsCompleted}", Encoding.UTF8);
        return path;
    }

    public void LoadScores(string dir)
    {
        string path = Path.Combine(dir, "SCORES.KTC");
        if (!File.Exists(path)) return;
        var p = File.ReadAllText(path, Encoding.UTF8).Trim().Split('|');
        if (p.Length == 3 && p[0] == "KTC1")
        {
            if (int.TryParse(p[1], out int w)) BestWpm = w;
            if (int.TryParse(p[2], out int s)) SessionsCompleted = s;
        }
    }
}
