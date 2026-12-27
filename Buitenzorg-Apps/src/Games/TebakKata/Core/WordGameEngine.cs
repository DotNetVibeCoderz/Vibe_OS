using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TebakKata.Core;

public enum TileState { Empty = 0, Absent = 1, Present = 2, Correct = 3 }
public enum GameMode { Daily, Free }
public enum GameOutcome { Playing, Won, Lost }

public readonly record struct WordEntry(string Word, string Category);

public sealed class WordStats
{
    public int Played;
    public int Wins;
    public int Streak;
    public int BestStreak;
    public int LastWinRow = -1; // 0..5
    public readonly int[] Dist = new int[6];

    public int WinPercent => Played == 0 ? 0 : (int)Math.Round(Wins * 100.0 / Played);

    public void Record(bool won, int rowIndex)
    {
        Played++;
        if (won)
        {
            Wins++;
            Streak++;
            if (Streak > BestStreak) BestStreak = Streak;
            if (rowIndex >= 0 && rowIndex < 6) { Dist[rowIndex]++; LastWinRow = rowIndex; }
        }
        else
        {
            Streak = 0;
            LastWinRow = -1;
        }
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "TebakKata");
    }

    public string SaveTkt(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "TEBAK.TKT");
        string content = $"TEBAKKATA_V1\n{Played}|{Wins}|{Streak}|{BestStreak}|{LastWinRow}|{string.Join(",", Dist)}\n";
        File.WriteAllText(path, content, Encoding.UTF8);
        return path;
    }

    public static WordStats LoadTkt(string path)
    {
        var st = new WordStats();
        if (!File.Exists(path)) return st;
        var lines = File.ReadAllLines(path);
        if (lines.Length < 2) return st;
        var p = lines[1].Split('|');
        if (p.Length < 6) return st;
        int.TryParse(p[0], out st.Played);
        int.TryParse(p[1], out st.Wins);
        int.TryParse(p[2], out st.Streak);
        int.TryParse(p[3], out st.BestStreak);
        int.TryParse(p[4], out st.LastWinRow);
        var d = p[5].Split(',');
        for (int i = 0; i < 6 && i < d.Length; i++) int.TryParse(d[i], out st.Dist[i]);
        return st;
    }
}

public sealed class WordGameEngine
{
    public const int WordLen = 5;
    public const int MaxRows = 6;

    public static readonly WordEntry[] IdBank =
    {
        new("BOGOR", "Kota Nusantara"), new("HUJAN", "Cuaca & Alam"), new("BUKIT", "Alam"), new("SENJA", "Alam"),
        new("SURYA", "Alam"), new("OMBAK", "Laut"), new("BADAI", "Cuaca"), new("HUTAN", "Alam"),
        new("DANAU", "Alam"), new("TANAH", "Alam"), new("KABUT", "Cuaca"), new("ANGIN", "Cuaca"),
        new("EMBUN", "Cuaca"), new("SINAR", "Cahaya"), new("BULAN", "Langit"), new("KARYA", "Kreatif"),
        new("DUNIA", "Umum"), new("MIMPI", "Pikiran"), new("CINTA", "Perasaan"), new("DAMAI", "Perasaan"),
        new("RINDU", "Perasaan"), new("CERIA", "Perasaan"), new("TEGAS", "Sifat"), new("BIJAK", "Sifat"),
        new("RAMAH", "Sifat"), new("SABAR", "Sifat"), new("JUJUR", "Sifat"), new("CEPAT", "Sifat"),
        new("HEBAT", "Sifat"), new("LUWES", "Sifat"), new("RUMAH", "Tempat"), new("PASAR", "Tempat"),
        new("TAMAN", "Tempat"), new("KEBUN", "Tempat"), new("PINTU", "Benda"), new("LAMPU", "Benda"),
        new("KURSI", "Benda"), new("LAYAR", "Teknologi"), new("MESIN", "Teknologi"), new("KABEL", "Teknologi"),
        new("MODEM", "Teknologi"), new("ROBOT", "Teknologi"), new("LASER", "Teknologi"), new("RADIO", "Teknologi"),
        new("MUSIK", "Seni"), new("PUISI", "Sastra"), new("NOVEL", "Sastra"), new("DRAMA", "Seni"),
        new("LUKIS", "Seni"), new("WARNA", "Seni"), new("SUARA", "Bunyi"), new("IRAMA", "Musik"),
        new("BATIK", "Budaya"), new("TARIK", "Aksi"), new("GERAK", "Aksi"), new("TULIS", "Aksi"),
        new("LIHAT", "Aksi"), new("JALAN", "Aksi"), new("KERJA", "Aksi"), new("MAKAN", "Aksi"),
        new("MINUM", "Aksi"), new("BERAS", "Pangan"), new("GARAM", "Pangan"), new("MANIS", "Rasa"),
        new("PEDAS", "Rasa"), new("BAKSO", "Kuliner"), new("TEMPE", "Kuliner"), new("BUBUR", "Kuliner"),
        new("TELUR", "Pangan"), new("JERUK", "Buah"), new("SALAK", "Buah"), new("NANAS", "Buah"),
        new("JAMBU", "Buah"), new("MELON", "Buah"), new("ELANG", "Satwa"), new("GAJAH", "Satwa"),
        new("PENYU", "Satwa"), new("MERAK", "Satwa"), new("MACAN", "Satwa"), new("BADAK", "Satwa"),
    };

    public static readonly WordEntry[] EnBank =
    {
        new("SPARK", "Energy"), new("CLOUD", "Nature"), new("OCEAN", "Nature"), new("FLAME", "Nature"),
        new("STORM", "Weather"), new("RIVER", "Nature"), new("WOODS", "Nature"), new("EARTH", "Planet"),
        new("SOLAR", "Space"), new("ORBIT", "Space"), new("COMET", "Space"), new("LUNAR", "Space"),
        new("PRISM", "Optics"), new("LASER", "Tech"), new("LOGIC", "Tech"), new("PIXEL", "Tech"),
        new("AUDIO", "Tech"), new("FRAME", "Tech"), new("STACK", "Tech"), new("DEBUG", "Tech"),
        new("QUERY", "Tech"), new("ARRAY", "Tech"), new("BYTES", "Tech"), new("CACHE", "Tech"),
        new("LIGHT", "Physics"), new("SOUND", "Physics"), new("FORCE", "Physics"), new("PULSE", "Physics"),
        new("STONE", "Geology"), new("CORAL", "Marine"), new("PEARL", "Marine"), new("SHELL", "Marine"),
        new("TIGER", "Animal"), new("EAGLE", "Animal"), new("WHALE", "Animal"), new("PANDA", "Animal"),
        new("ZEBRA", "Animal"), new("SHARK", "Animal"), new("CRANE", "Animal"), new("OTTER", "Animal"),
        new("MUSIC", "Art"), new("CHORD", "Music"), new("TEMPO", "Music"), new("PAINT", "Art"),
        new("STAGE", "Theater"), new("DRAMA", "Theater"), new("NOVEL", "Books"), new("STORY", "Books"),
        new("VERSE", "Poetry"), new("QUEST", "Games"), new("CHESS", "Games"), new("CROWN", "Royal"),
        new("SWORD", "Games"), new("MAGIC", "Fantasy"), new("BRAVE", "Trait"), new("SMART", "Trait"),
        new("NOBLE", "Trait"), new("SWIFT", "Trait"), new("LUCKY", "Trait"), new("VIVID", "Trait"),
        new("PEACE", "Value"), new("TRUST", "Value"), new("TRUTH", "Value"), new("DREAM", "Mind"),
        new("FOCUS", "Mind"), new("BRAIN", "Mind"), new("APPLE", "Fruit"), new("MANGO", "Fruit"),
        new("LEMON", "Fruit"), new("BERRY", "Fruit"), new("PEACH", "Fruit"), new("MELON", "Fruit"),
        new("BREAD", "Food"), new("SPICE", "Food"), new("HONEY", "Food"), new("TRAIN", "Travel"),
        new("PLANE", "Travel"), new("TRAIL", "Travel"), new("TOWER", "Place"), new("PLAZA", "Place"),
    };

    public GameMode Mode { get; private set; } = GameMode.Daily;
    public Lang Lexicon { get; private set; } = Lang.Id;
    public WordEntry Target { get; private set; }
    public GameOutcome Outcome { get; private set; } = GameOutcome.Playing;

    public readonly char[,] Grid = new char[MaxRows, WordLen];
    public readonly TileState[,] States = new TileState[MaxRows, WordLen];
    public readonly Dictionary<char, TileState> KeyStates = new();

    public int CurrentRow { get; private set; }
    public int CurrentCol { get; private set; }
    public int HintLevel { get; private set; } // 0 = none, 1 = category, 2 = category + 1 letter
    public int HintLetterIndex { get; private set; } = -1;
    public int DailyNumber { get; private set; } = 1;

    int _freeCounter = 0;

    public WordGameEngine(Lang lang)
    {
        StartNew(GameMode.Daily, lang);
    }

    public static WordEntry[] BankOf(Lang lang) => lang == Lang.En ? EnBank : IdBank;

    public void StartNew(GameMode mode, Lang lang, WordEntry? forced = null)
    {
        Mode = mode;
        Lexicon = lang;
        Outcome = GameOutcome.Playing;
        CurrentRow = 0;
        CurrentCol = 0;
        HintLevel = 0;
        HintLetterIndex = -1;
        Array.Clear(Grid, 0, Grid.Length);
        Array.Clear(States, 0, States.Length);
        KeyStates.Clear();

        var bank = BankOf(lang);
        if (forced.HasValue)
        {
            Target = forced.Value;
        }
        else if (mode == GameMode.Daily)
        {
            int days = Math.Max(1, (int)(DateTime.UtcNow.Date - new DateTime(2026, 1, 1)).TotalDays);
            DailyNumber = days;
            int idx = (days * (lang == Lang.En ? 13 : 7) + (lang == Lang.En ? 5 : 1)) % bank.Length;
            Target = bank[Math.Abs(idx)];
        }
        else
        {
            _freeCounter++;
            int idx = (_freeCounter * 17 + (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF) % bank.Length) % bank.Length;
            Target = bank[Math.Abs(idx)];
        }
    }

    /// <summary>
    /// Exact 2-pass Wordle/Katla evaluation handling duplicate letters faithfully.
    /// </summary>
    public static TileState[] EvaluateGuess(string guess, string secret)
    {
        var res = new TileState[WordLen];
        var counts = new int[26];
        for (int i = 0; i < WordLen; i++)
        {
            char s = char.ToUpperInvariant(secret[i]);
            char g = char.ToUpperInvariant(guess[i]);
            if (g == s) res[i] = TileState.Correct;
            else counts[s - 'A']++;
        }
        for (int i = 0; i < WordLen; i++)
        {
            if (res[i] == TileState.Correct) continue;
            char g = char.ToUpperInvariant(guess[i]);
            int ci = g - 'A';
            if (ci >= 0 && ci < 26 && counts[ci] > 0)
            {
                res[i] = TileState.Present;
                counts[ci]--;
            }
            else res[i] = TileState.Absent;
        }
        return res;
    }

    public bool TypeLetter(char c)
    {
        if (Outcome != GameOutcome.Playing || CurrentCol >= WordLen) return false;
        c = char.ToUpperInvariant(c);
        if (c < 'A' || c > 'Z') return false;
        Grid[CurrentRow, CurrentCol] = c;
        CurrentCol++;
        return true;
    }

    public bool Backspace()
    {
        if (Outcome != GameOutcome.Playing || CurrentCol <= 0) return false;
        CurrentCol--;
        Grid[CurrentRow, CurrentCol] = '\0';
        return true;
    }

    public static bool IsPlausibleWord(string word, Lang lang)
    {
        if (string.IsNullOrEmpty(word) || word.Length != WordLen) return false;
        bool hasVowel = false;
        for (int i = 0; i < WordLen; i++)
        {
            char ch = word[i];
            if (ch < 'A' || ch > 'Z') return false;
            if (ch == 'A' || ch == 'E' || ch == 'I' || ch == 'O' || ch == 'U' || ch == 'Y') hasVowel = true;
        }
        return hasVowel;
    }

    public (bool Accepted, string MessageKey, bool Finished) SubmitGuess(WordStats stats)
    {
        if (Outcome != GameOutcome.Playing) return (false, "", false);
        if (CurrentCol < WordLen) return (false, "msg.short", false);

        var chars = new char[WordLen];
        for (int i = 0; i < WordLen; i++) chars[i] = Grid[CurrentRow, i];
        string guess = new string(chars);

        if (!IsPlausibleWord(guess, Lexicon)) return (false, "msg.invalid", false);

        var eval = EvaluateGuess(guess, Target.Word);
        bool allExact = true;
        for (int i = 0; i < WordLen; i++)
        {
            States[CurrentRow, i] = eval[i];
            if (eval[i] != TileState.Correct) allExact = false;
            char ch = guess[i];
            if (!KeyStates.TryGetValue(ch, out var prev) || eval[i] > prev)
                KeyStates[ch] = eval[i];
        }

        int finishedRow = CurrentRow;
        CurrentRow++;
        CurrentCol = 0;

        if (allExact)
        {
            Outcome = GameOutcome.Won;
            stats?.Record(true, finishedRow);
            return (true, "msg.won", true);
        }
        if (CurrentRow >= MaxRows)
        {
            Outcome = GameOutcome.Lost;
            stats?.Record(false, -1);
            return (true, "msg.lost", true);
        }
        return (true, "", false);
    }

    public string RevealHint()
    {
        if (HintLevel == 0)
        {
            HintLevel = 1;
            return "msg.hint_cat";
        }
        if (HintLevel == 1)
        {
            HintLevel = 2;
            // Pick first position not yet solved as Correct in any row
            int pick = 0;
            for (int c = 0; c < WordLen; c++)
            {
                bool solved = false;
                for (int r = 0; r < CurrentRow; r++)
                    if (States[r, c] == TileState.Correct) solved = true;
                if (!solved) { pick = c; break; }
            }
            HintLetterIndex = pick;
            return "msg.hint_pos";
        }
        return "msg.hint_pos";
    }

    /// <summary>
    /// Seeds a vivid mid-game board showcasing Green/Gold/Slate tiles, active typing row,
    /// hint reveal, and realistic statistics for live demos & screenshots.
    /// </summary>
    public void LoadDemoBoard(WordStats stats)
    {
        if (stats.Played == 0)
        {
            stats.Played = 14; stats.Wins = 13; stats.Streak = 5; stats.BestStreak = 8; stats.LastWinRow = 2;
            stats.Dist[0] = 0; stats.Dist[1] = 2; stats.Dist[2] = 5; stats.Dist[3] = 4; stats.Dist[4] = 2; stats.Dist[5] = 0;
        }
        if (Lexicon == Lang.En)
        {
            StartNew(GameMode.Daily, Lang.En, new WordEntry("SPARK", "Energy"));
            PlayWord("CLOUD");
            PlayWord("TRAIN");
            PlayWord("SHARP");
            TypeLetter('S'); TypeLetter('P'); TypeLetter('A');
        }
        else
        {
            StartNew(GameMode.Daily, Lang.Id, new WordEntry("HUJAN", "Cuaca & Alam"));
            PlayWord("KARYA");
            PlayWord("DUNIA");
            PlayWord("HUTAN");
            TypeLetter('H'); TypeLetter('U'); TypeLetter('J');
        }
        RevealHint();
    }

    void PlayWord(string w)
    {
        foreach (char c in w) TypeLetter(c);
        SubmitGuess(null);
    }
}
