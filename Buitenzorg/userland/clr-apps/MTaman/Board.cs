using Buitenzorg.UI;

namespace MTaman;

/// <summary>Board games: the player is 1 (moves first), the computer 2.</summary>
public abstract class BoardScene : GameScene
{
    public float AiDelay;
    public bool PlayerTurn = true;
    protected string Status = "";

    protected void Board(IGfx g, float x, float y, float w, float h, uint wood)
    {
        g.FillRound(x - 10, y - 10, w + 20, h + 20, 14, Col.Shade(wood, 0.55f));
        g.GradientRound(x - 6, y - 6, w + 12, h + 12, 12, wood, Col.Shade(wood, 0.8f));
    }

    protected void Piece(IGfx g, float cx, float cy, float r, int who, float alpha = 1)
    {
        uint c = who == 1 ? 0xFFF5F1E6 : 0xFF202A2E;
        g.FillCircle(cx + 1.5f, cy + 2.5f, r, Col.A(0xFF000000, (int)(70 * alpha)));
        g.Glow(cx - r * 0.3f, cy - r * 0.3f, r * 1.3f, Col.A(Col.Mix(c, 0xFFFFFFFF, 0.5f), (int)(255 * alpha)), Col.A(c, (int)(255 * alpha)));
        g.FillCircle(cx, cy, r, Col.A(c, (int)(120 * alpha)));
    }

    protected void Footer(IGfx g)
    {
        g.Text(Over ? "" : (PlayerTurn ? "Giliranmu" : "Komputer berpikir..."), 20, g.Height - 30, 14, PlayerTurn ? Pal.Leaf : Pal.Dim, true);
        if (Status.Length > 0) g.Text(Status, g.Width - 20, g.Height - 30, 13, Pal.Dim, false, 2);
    }

    public override void Update(float dt)
    {
        if (Over || PlayerTurn) return;
        AiDelay -= dt;
        if (AiDelay <= 0) { AiMove(); }
    }

    public abstract void AiMove();
}

// ------------------------------------------------------------ Reversi

public sealed class ReversiScene : BoardScene
{
    public override string Title => "Reversi";
    public override uint Accent => Pal.Leaf;
    public int[,] B = new int[8, 8];

    static readonly int[,] Weight =
    {
        { 100, -20, 10, 5, 5, 10, -20, 100 }, { -20, -50, -2, -2, -2, -2, -50, -20 }, { 10, -2, 1, 1, 1, 1, -2, 10 }, { 5, -2, 1, 0, 0, 1, -2, 5 },
        { 5, -2, 1, 0, 0, 1, -2, 5 }, { 10, -2, 1, 1, 1, 1, -2, 10 }, { -20, -50, -2, -2, -2, -2, -50, -20 }, { 100, -20, 10, 5, 5, 10, -20, 100 },
    };

    public override void Reset()
    {
        B = new int[8, 8];
        B[3, 3] = B[4, 4] = 2; B[3, 4] = B[4, 3] = 1;
        PlayerTurn = true; Status = "";
    }

    public static List<(int x, int y)> Flips(int[,] b, int x, int y, int who)
    {
        var all = new List<(int, int)>();
        if (b[x, y] != 0) return all;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                var line = new List<(int, int)>();
                int cx = x + dx, cy = y + dy;
                while (cx >= 0 && cy >= 0 && cx < 8 && cy < 8 && b[cx, cy] == 3 - who) { line.Add((cx, cy)); cx += dx; cy += dy; }
                if (line.Count > 0 && cx >= 0 && cy >= 0 && cx < 8 && cy < 8 && b[cx, cy] == who) all.AddRange(line);
            }
        return all;
    }

    public static List<(int x, int y)> Moves(int[,] b, int who)
    {
        var m = new List<(int, int)>();
        for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) if (Flips(b, x, y, who).Count > 0) m.Add((x, y));
        return m;
    }

    public static bool Play(int[,] b, int x, int y, int who)
    {
        var f = Flips(b, x, y, who);
        if (f.Count == 0) return false;
        b[x, y] = who;
        foreach (var (fx, fy) in f) b[fx, fy] = who;
        return true;
    }

    public int Count(int who) { int n = 0; foreach (int v in B) if (v == who) n++; return n; }

    void AfterMove()
    {
        Score = Count(1);
        bool p = Moves(B, 1).Count > 0, c = Moves(B, 2).Count > 0;
        if (!p && !c)
        {
            int me = Count(1), ai = Count(2);
            End(me > ai, me > ai ? "Kamu menang " + me + ":" + ai : me == ai ? "Seri " + me + ":" + ai : "Komputer menang " + ai + ":" + me);
            return;
        }
        if (PlayerTurn && !c) { Status = "Komputer tidak bisa jalan"; return; }
        if (!PlayerTurn && !p) { Status = "Kamu tidak bisa jalan"; return; }
        PlayerTurn = !PlayerTurn;
        AiDelay = 0.5f;
    }

    public bool PlayerMove(int x, int y)
    {
        if (Over || !PlayerTurn || !Play(B, x, y, 1)) return false;
        Status = "";
        AfterMove();
        return true;
    }

    public override void AiMove()
    {
        if (Over || PlayerTurn) return;
        var moves = Moves(B, 2);
        if (moves.Count == 0) { PlayerTurn = true; return; }
        // weights + mobility left to the player after the move
        var best = moves[0]; int bestScore = int.MinValue;
        foreach (var m in moves)
        {
            var copy = (int[,])B.Clone();
            Play(copy, m.x, m.y, 2);
            int s = Weight[m.x, m.y] * 3 + Flips(B, m.x, m.y, 2).Count - Moves(copy, 1).Count * 4;
            if (s > bestScore) { bestScore = s; best = m; }
        }
        Play(B, best.x, best.y, 2);
        Status = "";
        AfterMove();
    }

    (float ox, float oy, float s) Geo(IGfx g)
    {
        float s = Math.Min((g.Width - 80) / 8f, (g.Height - 110) / 8f);
        return ((g.Width - 8 * s) / 2, 62, s);
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF13322A, Pal.Deep);
        var (ox, oy, s) = Geo(g);
        Board(g, ox, oy, 8 * s, 8 * s, 0xFF2F7A4F);
        for (int i = 0; i <= 8; i++)
        {
            g.Line(ox + i * s, oy, ox + i * s, oy + 8 * s, 0x66000000, 1.2f);
            g.Line(ox, oy + i * s, ox + 8 * s, oy + i * s, 0x66000000, 1.2f);
        }
        var hints = PlayerTurn && !Over ? Moves(B, 1) : new List<(int, int)>();
        for (int x = 0; x < 8; x++)
            for (int y = 0; y < 8; y++)
            {
                float cx = ox + x * s + s / 2, cy = oy + y * s + s / 2;
                if (B[x, y] != 0) Piece(g, cx, cy, s * 0.38f, B[x, y]);
                else if (hints.Contains((x, y))) g.FillCircle(cx, cy, s * 0.1f, 0x55FFFFFF);
            }
        Header(g);
        ScoreChip(g, "Putih " + Count(1) + "   Hitam " + Count(2));
        Footer(g);
        OverCard(g);
    }

    public override void Down(float x, float y)
    {
        if (OverHit(App.Gfx, x, y)) return;
        var (ox, oy, s) = Geo(App.Gfx);
        int cx = (int)Math.Floor((x - ox) / s), cy = (int)Math.Floor((y - oy) / s);
        if (cx >= 0 && cy >= 0 && cx < 8 && cy < 8) PlayerMove(cx, cy);
    }
}

// ------------------------------------------------------------ Empat Sejajar

public sealed class FourScene : BoardScene
{
    public override string Title => "Empat Sejajar";
    public override uint Accent => Pal.Berry;
    public int[,] B = new int[7, 6]; // [column, row], row 0 = bottom
    float _dropAnim;
    int _lastCol = -1, _lastRow = -1;

    public override void Reset() { B = new int[7, 6]; PlayerTurn = true; Status = ""; _lastCol = -1; }

    public static int Drop(int[,] b, int col, int who)
    {
        for (int r = 0; r < 6; r++) if (b[col, r] == 0) { b[col, r] = who; return r; }
        return -1;
    }

    public static int Winner(int[,] b)
    {
        int[][] dirs = { new[] { 1, 0 }, new[] { 0, 1 }, new[] { 1, 1 }, new[] { 1, -1 } };
        for (int c = 0; c < 7; c++)
            for (int r = 0; r < 6; r++)
            {
                int w = b[c, r];
                if (w == 0) continue;
                foreach (var d in dirs)
                {
                    int k = 1;
                    while (k < 4)
                    {
                        int cc = c + d[0] * k, rr = r + d[1] * k;
                        if (cc < 0 || cc >= 7 || rr < 0 || rr >= 6 || b[cc, rr] != w) break;
                        k++;
                    }
                    if (k == 4) return w;
                }
            }
        return 0;
    }

    static bool Full(int[,] b) { for (int c = 0; c < 7; c++) if (b[c, 5] == 0) return false; return true; }

    static int Eval(int[,] b)
    {
        int s = 0;
        for (int r = 0; r < 6; r++) { if (b[3, r] == 2) s += 3; else if (b[3, r] == 1) s -= 3; }
        return s;
    }

    /// <summary>Does the piece at (c, r) complete four in a row?</summary>
    public static bool WinsAt(int[,] b, int c, int r)
    {
        int w = b[c, r];
        if (w == 0) return false;
        int[] dc = { 1, 0, 1, 1 }, dr = { 0, 1, 1, -1 };
        for (int d = 0; d < 4; d++)
        {
            int n = 1;
            for (int k = 1; k < 4; k++) { int cc = c + dc[d] * k, rr = r + dr[d] * k; if (cc < 0 || cc >= 7 || rr < 0 || rr >= 6 || b[cc, rr] != w) break; n++; }
            for (int k = 1; k < 4; k++) { int cc = c - dc[d] * k, rr = r - dr[d] * k; if (cc < 0 || cc >= 7 || rr < 0 || rr >= 6 || b[cc, rr] != w) break; n++; }
            if (n >= 4) return true;
        }
        return false;
    }

    static readonly int[] Order = { 3, 2, 4, 1, 5, 0, 6 };

    /// <summary>Alpha-beta from the side to move; (lc, lr) was the last move.</summary>
    static int Search(int[,] b, int depth, int alpha, int beta, bool ai, int lc, int lr)
    {
        if (lc >= 0 && WinsAt(b, lc, lr)) return b[lc, lr] == 2 ? 1000 + depth : -1000 - depth;
        if (depth == 0 || Full(b)) return Eval(b);
        int best = ai ? int.MinValue : int.MaxValue;
        foreach (int c in Order)
        {
            int r = Drop(b, c, ai ? 2 : 1);
            if (r < 0) continue;
            int s = Search(b, depth - 1, alpha, beta, !ai, c, r);
            b[c, r] = 0;
            if (ai) { best = Math.Max(best, s); alpha = Math.Max(alpha, best); }
            else { best = Math.Min(best, s); beta = Math.Min(beta, best); }
            if (alpha >= beta) break;
        }
        return best;
    }

    public static int BestColumn(int[,] b, int depth)
    {
        int best = -1, bestScore = int.MinValue;
        foreach (int c in Order)
        {
            int r = Drop(b, c, 2);
            if (r < 0) continue;
            int s = Search(b, depth - 1, int.MinValue, int.MaxValue, false, c, r);
            b[c, r] = 0;
            if (s > bestScore) { bestScore = s; best = c; }
        }
        return best;
    }

    void Check()
    {
        int w = Winner(B);
        if (w == 1) { Score = 1; End(true, "Kamu menang!"); }
        else if (w == 2) End(false, "Komputer menang");
        else if (Full(B)) End(false, "Seri");
    }

    public bool PlayerMove(int col)
    {
        if (Over || !PlayerTurn || col < 0 || col >= 7) return false;
        int r = Drop(B, col, 1);
        if (r < 0) return false;
        _lastCol = col; _lastRow = r; _dropAnim = 0.25f;
        Check();
        PlayerTurn = false;
        AiDelay = 0.45f;
        return true;
    }

    public override void AiMove()
    {
        if (Over || PlayerTurn) return;
        int c = BestColumn(B, 4);
        if (c >= 0) { _lastRow = Drop(B, c, 2); _lastCol = c; _dropAnim = 0.25f; }
        Check();
        PlayerTurn = true;
    }

    public override void Update(float dt) { _dropAnim = Math.Max(0, _dropAnim - dt); base.Update(dt); }

    (float ox, float oy, float s) Geo(IGfx g)
    {
        float s = Math.Min((g.Width - 80) / 7f, (g.Height - 120) / 6f);
        return ((g.Width - 7 * s) / 2, 70, s);
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF2B1B2E, Pal.Deep);
        var (ox, oy, s) = Geo(g);
        Board(g, ox, oy, 7 * s, 6 * s, 0xFF3D5A80);
        for (int c = 0; c < 7; c++)
            for (int r = 0; r < 6; r++)
            {
                float cx = ox + c * s + s / 2, cy = oy + (5 - r) * s + s / 2;
                if (B[c, r] == 0) { g.FillCircle(cx, cy, s * 0.38f, 0xFF16263A); continue; }
                float lift = c == _lastCol && r == _lastRow ? _dropAnim * 4 * s : 0;
                uint col = B[c, r] == 1 ? Pal.Lantern : Pal.Berry;
                g.Glow(cx - s * 0.1f, cy - lift - s * 0.1f, s * 0.42f, Col.Mix(col, 0xFFFFFFFF, 0.4f), col);
            }
        Header(g);
        ScoreChip(g, "Kamu: kuning   Komputer: merah");
        Footer(g);
        OverCard(g);
    }

    public override void Down(float x, float y)
    {
        if (OverHit(App.Gfx, x, y)) return;
        var (ox, _, s) = Geo(App.Gfx);
        PlayerMove((int)Math.Floor((x - ox) / s));
    }

    public override void Key(char k) { if (k >= '1' && k <= '7') PlayerMove(k - '1'); }
}

// ------------------------------------------------------------ Tiga Sejajar

public sealed class ThreeScene : BoardScene
{
    public override string Title => "Tiga Sejajar";
    public override uint Accent => Pal.Sky;
    public int[] B = new int[9];
    static readonly int[][] Lines = { new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 }, new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 }, new[] { 0, 4, 8 }, new[] { 2, 4, 6 } };

    public override void Reset() { B = new int[9]; PlayerTurn = true; Status = ""; }

    public static int Winner(int[] b)
    {
        foreach (var l in Lines) if (b[l[0]] != 0 && b[l[0]] == b[l[1]] && b[l[1]] == b[l[2]]) return b[l[0]];
        return 0;
    }

    static int Minimax(int[] b, bool ai, int depth, int alpha, int beta)
    {
        int w = Winner(b);
        if (w == 2) return 10 - depth;
        if (w == 1) return depth - 10;
        if (Array.IndexOf(b, 0) < 0) return 0;
        int best = ai ? int.MinValue : int.MaxValue;
        for (int i = 0; i < 9; i++)
        {
            if (b[i] != 0) continue;
            b[i] = ai ? 2 : 1;
            int s = Minimax(b, !ai, depth + 1, alpha, beta);
            b[i] = 0;
            if (ai) { best = Math.Max(best, s); alpha = Math.Max(alpha, s); }
            else { best = Math.Min(best, s); beta = Math.Min(beta, s); }
            if (alpha >= beta) break;
        }
        return best;
    }

    public static int BestMove(int[] b)
    {
        int best = -1, bestScore = int.MinValue;
        for (int i = 0; i < 9; i++)
        {
            if (b[i] != 0) continue;
            b[i] = 2;
            int s = Minimax(b, false, 1, int.MinValue, int.MaxValue);
            b[i] = 0;
            if (s > bestScore) { bestScore = s; best = i; }
        }
        return best;
    }

    void Check()
    {
        int w = Winner(B);
        if (w == 1) { Score = 1; End(true, "Kamu menang!"); }
        else if (w == 2) End(false, "Komputer menang");
        else if (Array.IndexOf(B, 0) < 0) End(false, "Seri");
    }

    public bool PlayerMove(int i)
    {
        if (Over || !PlayerTurn || i < 0 || i > 8 || B[i] != 0) return false;
        B[i] = 1;
        Check();
        PlayerTurn = false;
        AiDelay = 0.4f;
        return true;
    }

    public override void AiMove()
    {
        if (Over || PlayerTurn) return;
        int m = BestMove(B);
        if (m >= 0) B[m] = 2;
        Check();
        PlayerTurn = true;
    }

    (float ox, float oy, float s) Geo(IGfx g)
    {
        float s = Math.Min(g.Width - 80, g.Height - 120) / 3f;
        return ((g.Width - 3 * s) / 2, 66, s);
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF14303F, Pal.Deep);
        var (ox, oy, s) = Geo(g);
        for (int i = 1; i < 3; i++)
        {
            g.Line(ox + i * s, oy + 8, ox + i * s, oy + 3 * s - 8, Col.A(Pal.Sky, 160), 4);
            g.Line(ox + 8, oy + i * s, ox + 3 * s - 8, oy + i * s, Col.A(Pal.Sky, 160), 4);
        }
        for (int i = 0; i < 9; i++)
        {
            float cx = ox + i % 3 * s + s / 2, cy = oy + i / 3 * s + s / 2, r = s * 0.28f;
            if (B[i] == 1)
            {
                g.Line(cx - r, cy - r, cx + r, cy + r, Pal.Lantern, 8);
                g.Line(cx + r, cy - r, cx - r, cy + r, Pal.Lantern, 8);
            }
            else if (B[i] == 2) g.StrokeCircle(cx, cy, r, Pal.Berry, 8);
        }
        Header(g);
        ScoreChip(g, "Kamu: X   Komputer: O");
        Footer(g);
        OverCard(g);
    }

    public override void Down(float x, float y)
    {
        if (OverHit(App.Gfx, x, y)) return;
        var (ox, oy, s) = Geo(App.Gfx);
        int cx = (int)Math.Floor((x - ox) / s), cy = (int)Math.Floor((y - oy) / s);
        if (cx >= 0 && cy >= 0 && cx < 3 && cy < 3) PlayerMove(cy * 3 + cx);
    }

    public override void Key(char k) { if (k >= '1' && k <= '9') PlayerMove(k - '1'); }
}
