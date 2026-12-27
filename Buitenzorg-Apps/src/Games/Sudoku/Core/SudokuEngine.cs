using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Sudoku.Core;

public enum Difficulty { Easy = 0, Medium = 1, Hard = 2, Expert = 3, Daily = 4 }

public readonly struct UndoEntry
{
    public readonly int Index;
    public readonly byte PrevVal;
    public readonly ushort PrevNotes;
    public UndoEntry(int idx, byte val, ushort notes) { Index = idx; PrevVal = val; PrevNotes = notes; }
}

/// <summary>
/// Classic 9x9 Sudoku engine: seeded full-grid generator, unique-solution carver (MRV backtracking),
/// 9-bit pencil marks, live conflict detector, smart logical hint, multi-step undo, and stats store.
/// </summary>
public sealed class SudokuBoard
{
    public readonly byte[] Solution = new byte[81];
    public readonly byte[] Grid = new byte[81];
    public readonly bool[] Fixed = new bool[81];
    public readonly ushort[] Notes = new ushort[81];

    public Difficulty CurrentDifficulty { get; private set; } = Difficulty.Medium;
    public int Seed { get; private set; }
    public int Mistakes { get; private set; }
    public int HintsUsed { get; private set; }
    public int ElapsedSeconds { get; set; }
    public bool IsSolved { get; private set; }
    public int GamesWon { get; set; } = 4;
    public int BestSeconds { get; set; } = 248;

    readonly Stack<UndoEntry> _undo = new();

    public SudokuBoard() { Generate(Difficulty.Medium, 20261227); }

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/SUDOKU";
        if (Directory.Exists("/ram")) return "/ram/SUDOKU";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgSudoku");
    }

    public int FilledCount
    {
        get { int n = 0; for (int i = 0; i < 81; i++) if (Grid[i] != 0) n++; return n; }
    }

    public int RemainingOf(int digit)
    {
        int cnt = 0;
        for (int i = 0; i < 81; i++) if (Grid[i] == digit) cnt++;
        return Math.Max(0, 9 - cnt);
    }

    public void Generate(Difficulty diff, int? customSeed = null)
    {
        CurrentDifficulty = diff;
        Seed = customSeed ?? (diff == Difficulty.Daily ? 20261227 : Environment.TickCount ^ (int)diff * 7919);
        var rng = new Random(Seed);

        Array.Clear(Solution);
        FillSolved(Solution, rng);
        Array.Copy(Solution, Grid, 81);
        Array.Clear(Notes);
        _undo.Clear();
        Mistakes = 0;
        HintsUsed = 0;
        ElapsedSeconds = 0;
        IsSolved = false;

        int targetClues = diff switch
        {
            Difficulty.Easy   => 42,
            Difficulty.Medium => 35,
            Difficulty.Hard   => 29,
            Difficulty.Expert => 26,
            _                 => 33, // Daily
        };

        var order = new int[81];
        for (int i = 0; i < 81; i++) order[i] = i;
        Shuffle(order, rng);

        int clues = 81;
        var scratch = new byte[81];
        for (int k = 0; k < 81 && clues > targetClues; k++)
        {
            int idx = order[k];
            if (Grid[idx] == 0) continue;
            byte saved = Grid[idx];
            Grid[idx] = 0;

            Array.Copy(Grid, scratch, 81);
            if (CountSolutions(scratch, 2) == 1)
                clues--;
            else
                Grid[idx] = saved;
        }

        for (int i = 0; i < 81; i++) Fixed[i] = Grid[i] != 0;
    }

    public bool PlaceDigit(int idx, byte digit, bool notesMode)
    {
        if (idx < 0 || idx >= 81 || Fixed[idx] || IsSolved) return false;

        if (notesMode && digit >= 1 && digit <= 9)
        {
            if (Grid[idx] != 0) return false;
            _undo.Push(new UndoEntry(idx, Grid[idx], Notes[idx]));
            Notes[idx] ^= (ushort)(1 << digit);
            return true;
        }

        if (Grid[idx] == digit && Notes[idx] == 0) return false;
        _undo.Push(new UndoEntry(idx, Grid[idx], Notes[idx]));
        Grid[idx] = digit;
        Notes[idx] = 0;

        if (digit != 0)
        {
            // Clear matching pencil marks in peer row, col, box
            int r = idx / 9, c = idx % 9, br = (r / 3) * 3, bc = (c / 3) * 3;
            ushort mask = (ushort)~(1 << digit);
            for (int i = 0; i < 9; i++)
            {
                Notes[r * 9 + i] &= mask;
                Notes[i * 9 + c] &= mask;
                Notes[(br + i / 3) * 9 + (bc + i % 3)] &= mask;
            }
            if (digit != Solution[idx]) Mistakes++;
            CheckSolved();
        }
        return true;
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        var u = _undo.Pop();
        Grid[u.Index] = u.PrevVal;
        Notes[u.Index] = u.PrevNotes;
        IsSolved = false;
        return true;
    }

    /// <summary>Finds the most constrained empty cell (MRV) and fills its verified solution digit.</summary>
    public int ApplySmartHint()
    {
        int bestIdx = -1, bestCand = 10;
        for (int i = 0; i < 81; i++)
        {
            if (Grid[i] != 0 && Grid[i] == Solution[i]) continue;
            int cnt = CountCandidates(Grid, i);
            if (cnt < bestCand) { bestCand = cnt; bestIdx = i; }
        }
        if (bestIdx < 0) return -1;
        _undo.Push(new UndoEntry(bestIdx, Grid[bestIdx], Notes[bestIdx]));
        Grid[bestIdx] = Solution[bestIdx];
        Notes[bestIdx] = 0;
        HintsUsed++;
        CheckSolved();
        return bestIdx;
    }

    public bool HasConflict(int idx)
    {
        byte v = Grid[idx];
        if (v == 0) return false;
        int r = idx / 9, c = idx % 9, br = (r / 3) * 3, bc = (c / 3) * 3;
        for (int i = 0; i < 9; i++)
        {
            int ri = r * 9 + i; if (ri != idx && Grid[ri] == v) return true;
            int ci = i * 9 + c; if (ci != idx && Grid[ci] == v) return true;
            int bi = (br + i / 3) * 9 + (bc + i % 3); if (bi != idx && Grid[bi] == v) return true;
        }
        return false;
    }

    public int ConflictCount()
    {
        int n = 0;
        for (int i = 0; i < 81; i++) if (HasConflict(i)) n++;
        return n;
    }

    public void PopulateDemoNotes()
    {
        // Adds realistic candidate pencil marks on 4 empty cells & 6 solved player moves for showcase
        int placed = 0;
        for (int i = 0; i < 81 && placed < 6; i++)
            if (!Fixed[i] && Grid[i] == 0) { Grid[i] = Solution[i]; placed++; }

        int noted = 0;
        for (int i = 0; i < 81 && noted < 4; i++)
        {
            if (Grid[i] != 0) continue;
            ushort m = CandidateMask(Grid, i);
            if (m != 0) { Notes[i] = m; noted++; }
        }
        ElapsedSeconds = 194;
    }

    void CheckSolved()
    {
        for (int i = 0; i < 81; i++) if (Grid[i] != Solution[i]) return;
        IsSolved = true;
        GamesWon++;
        if (ElapsedSeconds > 0 && (BestSeconds == 0 || ElapsedSeconds < BestSeconds)) BestSeconds = ElapsedSeconds;
    }

    public static bool IsValidPlacement(byte[] board, int idx, byte val)
    {
        int r = idx / 9, c = idx % 9, br = (r / 3) * 3, bc = (c / 3) * 3;
        for (int i = 0; i < 9; i++)
        {
            if (board[r * 9 + i] == val) return false;
            if (board[i * 9 + c] == val) return false;
            if (board[(br + i / 3) * 9 + (bc + i % 3)] == val) return false;
        }
        return true;
    }

    public static ushort CandidateMask(byte[] board, int idx)
    {
        int r = idx / 9, c = idx % 9, br = (r / 3) * 3, bc = (c / 3) * 3;
        int used = 0;
        for (int i = 0; i < 9; i++)
        {
            used |= 1 << board[r * 9 + i];
            used |= 1 << board[i * 9 + c];
            used |= 1 << board[(br + i / 3) * 9 + (bc + i % 3)];
        }
        ushort mask = 0;
        for (int d = 1; d <= 9; d++) if ((used & (1 << d)) == 0) mask |= (ushort)(1 << d);
        return mask;
    }

    static int CountCandidates(byte[] board, int idx)
    {
        ushort m = CandidateMask(board, idx);
        int cnt = 0;
        for (int d = 1; d <= 9; d++) if ((m & (1 << d)) != 0) cnt++;
        return cnt;
    }

    static bool FillSolved(byte[] board, Random rng)
    {
        int best = -1, bestCnt = 10;
        for (int i = 0; i < 81; i++)
        {
            if (board[i] != 0) continue;
            int cnt = CountCandidates(board, i);
            if (cnt == 0) return false;
            if (cnt < bestCnt) { bestCnt = cnt; best = i; if (cnt == 1) break; }
        }
        if (best < 0) return true;

        var digits = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
        ShuffleBytes(digits, rng);
        ushort mask = CandidateMask(board, best);
        for (int i = 0; i < 9; i++)
        {
            byte d = digits[i];
            if ((mask & (1 << d)) == 0) continue;
            board[best] = d;
            if (FillSolved(board, rng)) return true;
            board[best] = 0;
        }
        return false;
    }

    public static int CountSolutions(byte[] board, int limit = 2)
    {
        int best = -1, bestCnt = 10;
        for (int i = 0; i < 81; i++)
        {
            if (board[i] != 0) continue;
            int cnt = CountCandidates(board, i);
            if (cnt == 0) return 0;
            if (cnt < bestCnt) { bestCnt = cnt; best = i; if (cnt == 1) break; }
        }
        if (best < 0) return 1;

        int found = 0;
        ushort mask = CandidateMask(board, best);
        for (byte d = 1; d <= 9; d++)
        {
            if ((mask & (1 << d)) == 0) continue;
            board[best] = d;
            found += CountSolutions(board, limit - found);
            board[best] = 0;
            if (found >= limit) return found;
        }
        return found;
    }

    static void Shuffle(int[] arr, Random rng)
    {
        for (int i = arr.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (arr[i], arr[j]) = (arr[j], arr[i]);
        }
    }

    static void ShuffleBytes(byte[] arr, Random rng)
    {
        for (int i = arr.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (arr[i], arr[j]) = (arr[j], arr[i]);
        }
    }

    public string FormatTime(int sec) => $"{sec / 60:00}:{sec % 60:00}";

    public string SaveStats(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "STATS.SDK");
        File.WriteAllText(path, $"SDK1|{GamesWon}|{BestSeconds}", Encoding.UTF8);
        return path;
    }

    public void LoadStats(string dir)
    {
        string path = Path.Combine(dir, "STATS.SDK");
        if (!File.Exists(path)) return;
        var p = File.ReadAllText(path, Encoding.UTF8).Trim().Split('|');
        if (p.Length == 3 && p[0] == "SDK1")
        {
            if (int.TryParse(p[1], out int w)) GamesWon = w;
            if (int.TryParse(p[2], out int b)) BestSeconds = b;
        }
    }
}
