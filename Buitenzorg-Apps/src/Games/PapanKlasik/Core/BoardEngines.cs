using System;
using System.Collections.Generic;
using System.IO;

namespace PapanKlasik.Core;

public enum BoardGameKind { Reversi, ConnectFour }

public sealed class ReversiEngine
{
    public const int N = 8;
    public int[,] Grid { get; } = new int[N, N]; // 0=empty, 1=Black, 2=White
    public int CurrentPlayer { get; private set; } = 1;
    public bool GameOver { get; private set; }
    public int Winner { get; private set; } // 0=draw, 1=P1, 2=P2
    public (int R, int C) LastMove { get; private set; } = (-1, -1);

    private static readonly int[] DR = { -1, -1, -1, 0, 0, 1, 1, 1 };
    private static readonly int[] DC = { -1, 0, 1, -1, 1, -1, 0, 1 };

    private static readonly int[,] Weights =
    {
        { 120, -25,  20,   5,   5,  20, -25, 120 },
        { -25, -45,  -5,  -5,  -5,  -5, -45, -25 },
        {  20,  -5,  15,   3,   3,  15,  -5,  20 },
        {   5,  -5,   3,   3,   3,   3,  -5,   5 },
        {   5,  -5,   3,   3,   3,   3,  -5,   5 },
        {  20,  -5,  15,   3,   3,  15,  -5,  20 },
        { -25, -45,  -5,  -5,  -5,  -5, -45, -25 },
        { 120, -25,  20,   5,   5,  20, -25, 120 },
    };

    public ReversiEngine() => Reset();

    public void Reset()
    {
        Array.Clear(Grid, 0, Grid.Length);
        Grid[3, 3] = 2; Grid[3, 4] = 1;
        Grid[4, 3] = 1; Grid[4, 4] = 2;
        CurrentPlayer = 1;
        GameOver = false;
        Winner = 0;
        LastMove = (-1, -1);
    }

    public void LoadDemoMidgame()
    {
        Reset();
        (int r, int c)[] seq = { (2, 3), (2, 2), (3, 2), (2, 4), (1, 3), (4, 2), (5, 3), (2, 5), (3, 5), (5, 4) };
        foreach (var (r, c) in seq) PlayMove(r, c);
    }

    public (int Black, int White) CountDiscs()
    {
        int b = 0, w = 0;
        for (int r = 0; r < N; r++)
            for (int c = 0; c < N; c++)
                if (Grid[r, c] == 1) b++; else if (Grid[r, c] == 2) w++;
        return (b, w);
    }

    public List<(int R, int C)> GetLegalMoves(int player)
    {
        var list = new List<(int, int)>();
        for (int r = 0; r < N; r++)
            for (int c = 0; c < N; c++)
                if (Grid[r, c] == 0 && GetFlips(r, c, player).Count > 0)
                    list.Add((r, c));
        return list;
    }

    public List<(int R, int C)> GetFlips(int r, int c, int player)
    {
        var all = new List<(int, int)>();
        if (r < 0 || r >= N || c < 0 || c >= N || Grid[r, c] != 0) return all;
        int opp = 3 - player;
        for (int d = 0; d < 8; d++)
        {
            int nr = r + DR[d], nc = c + DC[d];
            var line = new List<(int, int)>();
            while (nr >= 0 && nr < N && nc >= 0 && nc < N && Grid[nr, nc] == opp)
            {
                line.Add((nr, nc));
                nr += DR[d]; nc += DC[d];
            }
            if (line.Count > 0 && nr >= 0 && nr < N && nc >= 0 && nc < N && Grid[nr, nc] == player)
                all.AddRange(line);
        }
        return all;
    }

    public bool PlayMove(int r, int c)
    {
        if (GameOver) return false;
        var flips = GetFlips(r, c, CurrentPlayer);
        if (flips.Count == 0) return false;
        Grid[r, c] = CurrentPlayer;
        foreach (var (fr, fc) in flips) Grid[fr, fc] = CurrentPlayer;
        LastMove = (r, c);

        int next = 3 - CurrentPlayer;
        if (GetLegalMoves(next).Count > 0)
            CurrentPlayer = next;
        else if (GetLegalMoves(CurrentPlayer).Count == 0)
        {
            GameOver = true;
            var (b, w) = CountDiscs();
            Winner = b > w ? 1 : (w > b ? 2 : 0);
        }
        return true;
    }

    public bool PlayAiMove()
    {
        if (GameOver) return false;
        var moves = GetLegalMoves(CurrentPlayer);
        if (moves.Count == 0) return false;
        (int R, int C) best = moves[0];
        int bestScore = int.MinValue;
        foreach (var m in moves)
        {
            int flips = GetFlips(m.R, m.C, CurrentPlayer).Count;
            int score = Weights[m.R, m.C] + flips * 4;
            if (score > bestScore) { bestScore = score; best = m; }
        }
        return PlayMove(best.R, best.C);
    }
}

public sealed class ConnectFourEngine
{
    public const int Rows = 6;
    public const int Cols = 7;
    public int[,] Grid { get; } = new int[Rows, Cols]; // 0=empty, 1=Crimson, 2=Gold
    public int CurrentPlayer { get; private set; } = 1;
    public bool GameOver { get; private set; }
    public int Winner { get; private set; }
    public List<(int R, int C)> WinLine { get; } = new();
    public (int R, int C) LastMove { get; private set; } = (-1, -1);

    public ConnectFourEngine() => Reset();

    public void Reset()
    {
        Array.Clear(Grid, 0, Grid.Length);
        CurrentPlayer = 1;
        GameOver = false;
        Winner = 0;
        WinLine.Clear();
        LastMove = (-1, -1);
    }

    public void LoadDemoMidgame()
    {
        Reset();
        int[] cols = { 3, 2, 3, 4, 2, 3, 4, 2, 5, 4, 1 };
        foreach (int c in cols) Drop(c);
    }

    public int CountTokens(int player)
    {
        int n = 0;
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
                if (Grid[r, c] == player) n++;
        return n;
    }

    public int FindDropRow(int col)
    {
        if (col < 0 || col >= Cols) return -1;
        for (int r = Rows - 1; r >= 0; r--)
            if (Grid[r, col] == 0) return r;
        return -1;
    }

    public bool Drop(int col)
    {
        if (GameOver) return false;
        int row = FindDropRow(col);
        if (row < 0) return false;
        Grid[row, col] = CurrentPlayer;
        LastMove = (row, col);

        if (CheckWin(CurrentPlayer, WinLine))
        {
            GameOver = true;
            Winner = CurrentPlayer;
            return true;
        }

        bool full = true;
        for (int c = 0; c < Cols; c++) if (Grid[0, c] == 0) { full = false; break; }
        if (full) { GameOver = true; Winner = 0; return true; }

        CurrentPlayer = 3 - CurrentPlayer;
        return true;
    }

    public bool CheckWin(int p, List<(int R, int C)> outLine = null)
    {
        int[] dr = { 0, 1, 1, -1 };
        int[] dc = { 1, 0, 1, 1 };
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Cols; c++)
            {
                if (Grid[r, c] != p) continue;
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + 3 * dr[d], nc = c + 3 * dc[d];
                    if (nr < 0 || nr >= Rows || nc < 0 || nc >= Cols) continue;
                    if (Grid[r + dr[d], c + dc[d]] == p &&
                        Grid[r + 2 * dr[d], c + 2 * dc[d]] == p &&
                        Grid[nr, nc] == p)
                    {
                        if (outLine != null)
                        {
                            outLine.Clear();
                            for (int k = 0; k < 4; k++) outLine.Add((r + k * dr[d], c + k * dc[d]));
                        }
                        return true;
                    }
                }
            }
        }
        return false;
    }

    // 4-ply Alpha-Beta AI (blocks immediate threats & builds center threats!)
    public int ChooseBestColumn(int aiPlayer)
    {
        int[] order = { 3, 2, 4, 1, 5, 0, 6 };
        int opp = 3 - aiPlayer;

        // 1. Immediate win
        foreach (int c in order)
        {
            int r = FindDropRow(c);
            if (r < 0) continue;
            Grid[r, c] = aiPlayer;
            bool w = CheckWin(aiPlayer);
            Grid[r, c] = 0;
            if (w) return c;
        }
        // 2. Immediate block
        foreach (int c in order)
        {
            int r = FindDropRow(c);
            if (r < 0) continue;
            Grid[r, c] = opp;
            bool w = CheckWin(opp);
            Grid[r, c] = 0;
            if (w) return c;
        }
        // 3. Alpha-Beta 3-ply lookahead
        int bestCol = -1, bestScore = int.MinValue;
        foreach (int c in order)
        {
            int r = FindDropRow(c);
            if (r < 0) continue;
            Grid[r, c] = aiPlayer;
            int sc = -AlphaBeta(3, int.MinValue + 1, int.MaxValue - 1, opp);
            Grid[r, c] = 0;
            if (sc > bestScore) { bestScore = sc; bestCol = c; }
        }
        return bestCol;
    }

    private int AlphaBeta(int depth, int alpha, int beta, int player)
    {
        int opp = 3 - player;
        if (CheckWin(opp)) return -10000 - depth;
        if (depth == 0) return Evaluate(player);

        int[] order = { 3, 2, 4, 1, 5, 0, 6 };
        bool any = false;
        int best = int.MinValue + 1;
        foreach (int c in order)
        {
            int r = FindDropRow(c);
            if (r < 0) continue;
            any = true;
            Grid[r, c] = player;
            int val = -AlphaBeta(depth - 1, -beta, -alpha, opp);
            Grid[r, c] = 0;
            if (val > best) best = val;
            if (val > alpha) alpha = val;
            if (alpha >= beta) break;
        }
        return any ? best : 0;
    }

    private int Evaluate(int player)
    {
        int opp = 3 - player, score = 0;
        for (int r = 0; r < Rows; r++)
            if (Grid[r, 3] == player) score += 6;
            else if (Grid[r, 3] == opp) score -= 6;
        return score;
    }

    public bool PlayAiMove()
    {
        if (GameOver) return false;
        int col = ChooseBestColumn(CurrentPlayer);
        return col >= 0 && Drop(col);
    }
}

public sealed class SessionScore
{
    public int ReversiP1Wins { get; set; }
    public int ReversiP2Wins { get; set; }
    public int Connect4P1Wins { get; set; }
    public int Connect4P2Wins { get; set; }

    public string SavePpk(string dir)
    {
        Directory.CreateDirectory(dir);
        string p = Path.Combine(dir, "SCORES.PPK");
        File.WriteAllText(p, $"PPK1|{ReversiP1Wins}|{ReversiP2Wins}|{Connect4P1Wins}|{Connect4P2Wins}\n");
        return p;
    }

    public static SessionScore LoadPpk(string path)
    {
        var s = new SessionScore();
        if (!File.Exists(path)) return s;
        var parts = File.ReadAllText(path).Trim().Split('|');
        if (parts.Length >= 5 && parts[0] == "PPK1")
        {
            int.TryParse(parts[1], out int a); s.ReversiP1Wins = a;
            int.TryParse(parts[2], out int b); s.ReversiP2Wins = b;
            int.TryParse(parts[3], out int c); s.Connect4P1Wins = c;
            int.TryParse(parts[4], out int d); s.Connect4P2Wins = d;
        }
        return s;
    }
}
