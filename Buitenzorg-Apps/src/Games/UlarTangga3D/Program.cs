using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using Buitenzorg.App;
using Buitenzorg.Maps;
using Buitenzorg.UI;
using Color = System.Drawing.Color;

namespace UlarTangga3D;

public sealed class BoardPlayer
{
    public string Name { get; set; } = "";
    public bool IsAi { get; set; }
    public int Pos { get; set; } = 1;
    public int ColorHex { get; set; }
}

public sealed class SnakeLadderEngine
{
    public static readonly Dictionary<int, int> Ladders = new()
    {
        [4] = 25, [13] = 46, [33] = 49, [42] = 63, [50] = 69, [62] = 81, [74] = 92
    };
    public static readonly Dictionary<int, int> Snakes = new()
    {
        [27] = 5, [40] = 3, [43] = 18, [54] = 31, [66] = 45, [76] = 58, [89] = 53, [99] = 41
    };

    public List<BoardPlayer> Players { get; } = new();
    public int CurrentTurn { get; private set; }
    public int LastDice { get; private set; } = 5;
    public int WinnerIdx { get; private set; } = -1;
    public bool VsAi { get; private set; } = true;
    public string LogId { get; private set; } = "Lempar dadu 3D untuk menjelajah 100 pulau Nusantara!";
    public string LogEn { get; private set; } = "Roll the 3D dice to race across 100 Nusantara islands!";
    public int StateVersion { get; private set; } = 1;
    readonly Random _rng = new(77);

    public SnakeLadderEngine(bool vsAi = true) { Reset(vsAi); }

    public void Reset(bool vsAi)
    {
        VsAi = vsAi;
        Players.Clear();
        Players.Add(new BoardPlayer { Name = "Pemain 1", IsAi = false, Pos = 1, ColorHex = 0xEF4444 });
        Players.Add(new BoardPlayer { Name = vsAi ? "AI Nusantara" : "Pemain 2", IsAi = vsAi, Pos = 1, ColorHex = 0x38BDF8 });
        Players.Add(new BoardPlayer { Name = vsAi ? "AI Garuda" : "Pemain 3", IsAi = vsAi, Pos = 1, ColorHex = 0xF59E0B });
        CurrentTurn = 0; LastDice = 5; WinnerIdx = -1;
        LogId = "Permainan baru dimulai! Giliran Pemain 1 melempar dadu.";
        LogEn = "New board game started! Player 1's turn to roll.";
        StateVersion++;
    }

    public void LoadMidGameDemo()
    {
        Players[0].Pos = 63;
        Players[1].Pos = 49;
        Players[2].Pos = 31;
        LastDice = 6;
        LogId = "Pemain 1 naik Tangga Bambu 42 → 63! Lempar dadu lagi!";
        LogEn = "Player 1 climbed Golden Ladder 42 → 63! Bonus roll!";
        StateVersion++;
    }

    public int RollAndMove()
    {
        if (WinnerIdx >= 0) return 0;
        var p = Players[CurrentTurn];
        int dice = _rng.Next(1, 7);
        LastDice = dice;
        int next = p.Pos + dice;
        if (next > 100) next = 100 - (next - 100);
        string evId = "", evEn = "";

        if (Ladders.TryGetValue(next, out int top))
        {
            evId = $" Naik Tangga {next}→{top}!";
            evEn = $" Climbed Ladder {next}→{top}!";
            next = top;
        }
        else if (Snakes.TryGetValue(next, out int tail))
        {
            evId = $" Kena Ular {next}→{tail}!";
            evEn = $" Bitten by Snake {next}→{tail}!";
            next = tail;
        }

        p.Pos = next;
        if (p.Pos == 100)
        {
            WinnerIdx = CurrentTurn;
            LogId = $"🏆 {p.Name} MENANG mencapai Petak 100!";
            LogEn = $"🏆 {p.Name} WINS the Nusantara race at Tile 100!";
        }
        else
        {
            LogId = $"{p.Name} lempar [{dice}] → Petak {p.Pos}.{evId}";
            LogEn = $"{p.Name} rolled [{dice}] → Tile {p.Pos}.{evEn}";
            if (dice != 6) CurrentTurn = (CurrentTurn + 1) % Players.Count;
        }
        StateVersion++;
        return dice;
    }

    public static PointF TileCenter(int tile, int ox, int oy, float cell)
    {
        int t = Math.Clamp(tile, 1, 100) - 1;
        int row = t / 10;
        int col = (row % 2 == 0) ? (t % 10) : (9 - (t % 10));
        return new PointF(ox + (col + 0.5f) * cell, oy + (9 - row + 0.5f) * cell);
    }
}

public static class BoardArt
{
    static Color Rgb(int hex, int a = 255) => Color.FromArgb(a, (hex >> 16) & 255, (hex >> 8) & 255, hex & 255);

    public static System.Drawing.Bitmap RenderBoard(SnakeLadderEngine eng, int w, int h, bool dark)
    {
        w = Math.Max(420, w); h = Math.Max(360, h);
        var bmp = new System.Drawing.Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (!MapBackdrop.DrawInto(bmp, g, typeof(BoardArt).Assembly, "board_bg.jpg", 0, 0, w, h))
            g.Clear(dark ? Color.FromArgb(12, 26, 36) : Color.FromArgb(224, 242, 254));
        using (var veil = new SolidBrush(dark ? Color.FromArgb(80, 6, 16, 26) : Color.FromArgb(30, 255, 255, 255)))
            g.FillRectangle(veil, 0, 0, w, h);

        int boardPx = Math.Min(w - 24, h - 24);
        float cell = boardPx / 10f;
        int ox = (w - boardPx) / 2, oy = (h - boardPx) / 2;

        using var fNum = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        using var bdPen = new Pen(Color.FromArgb(135, 255, 255, 255), 1.1f);

        // 1. 10x10 Boustrophedon Numbered Tiles (translucent glass over archipelago art)
        for (int tile = 1; tile <= 100; tile++)
        {
            int t = tile - 1, row = t / 10, col = row % 2 == 0 ? t % 10 : 9 - (t % 10);
            float tx = ox + col * cell, ty = oy + (9 - row) * cell;
            bool alt = (row + col) % 2 == 0;
            Color tileCol = tile == 100 ? Color.FromArgb(215, 245, 158, 11)
                          : (tile == 1 ? Color.FromArgb(200, 16, 185, 129)
                          : (alt ? Color.FromArgb(135, 12, 32, 46) : Color.FromArgb(105, 16, 48, 64)));
            using var br = new SolidBrush(tileCol);
            g.FillRectangle(br, tx + 1, ty + 1, cell - 2, cell - 2);
            g.DrawRectangle(bdPen, tx + 1, ty + 1, cell - 2, cell - 2);
            g.DrawString(tile.ToString(), fNum, tile == 100 ? Brushes.Black : Brushes.White, tx + 4, ty + 3);
        }

        // 2. Golden Bamboo Ladders
        foreach (var kv in SnakeLadderEngine.Ladders)
        {
            var a = SnakeLadderEngine.TileCenter(kv.Key, ox, oy, cell);
            var b = SnakeLadderEngine.TileCenter(kv.Value, ox, oy, cell);
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len = Math.Max(1f, MathF.Sqrt(dx * dx + dy * dy));
            float nx = -dy / len * 6.5f, ny = dx / len * 6.5f;
            using var rail = new Pen(Color.FromArgb(245, 196, 52), 3.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var rung = new Pen(Color.FromArgb(254, 240, 138), 2.4f);
            g.DrawLine(rail, a.X + nx, a.Y + ny, b.X + nx, b.Y + ny);
            g.DrawLine(rail, a.X - nx, a.Y - ny, b.X - nx, b.Y - ny);
            int rungs = Math.Max(3, (int)(len / 18f));
            for (int r = 1; r < rungs; r++)
            {
                float frac = r / (float)rungs;
                float rx = a.X + dx * frac, ry = a.Y + dy * frac;
                g.DrawLine(rung, rx + nx, ry + ny, rx - nx, ry - ny);
            }
        }

        // 3. Curved Emerald-Crimson Snakes
        foreach (var kv in SnakeLadderEngine.Snakes)
        {
            var head = SnakeLadderEngine.TileCenter(kv.Key, ox, oy, cell);
            var tail = SnakeLadderEngine.TileCenter(kv.Value, ox, oy, cell);
            float mx = (head.X + tail.X) / 2f + ((kv.Key % 2 == 0) ? 26f : -26f);
            float my = (head.Y + tail.Y) / 2f;
            using var outer = new Pen(Color.FromArgb(225, 220, 38, 38), 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var stripe = new Pen(Color.FromArgb(220, 250, 204, 21), 2.5f) { DashStyle = DashStyle.Dot };
            g.DrawBezier(outer, head, new PointF(mx, head.Y + 18), new PointF(mx, tail.Y - 18), tail);
            g.DrawBezier(stripe, head, new PointF(mx, head.Y + 18), new PointF(mx, tail.Y - 18), tail);
            using var hBr = new SolidBrush(Color.FromArgb(239, 68, 68));
            g.FillEllipse(hBr, head.X - 8, head.Y - 8, 16, 16);
            g.FillEllipse(Brushes.Yellow, head.X - 4, head.Y - 4, 3, 3);
            g.FillEllipse(Brushes.Yellow, head.X + 1, head.Y - 4, 3, 3);
        }

        // 4. 3D-Shaded Player Pawn Tokens
        for (int i = 0; i < eng.Players.Count; i++)
        {
            var pl = eng.Players[i];
            var pt = SnakeLadderEngine.TileCenter(pl.Pos, ox, oy, cell);
            float offX = (i - 1) * 11f, offY = (i == 1 ? -6f : 5f);
            float px = pt.X + offX, py = pt.Y + offY;
            using var sh = new SolidBrush(Color.FromArgb(150, 0, 0, 0));
            g.FillEllipse(sh, px - 10, py + 2, 20, 10);
            using var pb = new SolidBrush(Rgb(pl.ColorHex));
            using var rim = new Pen(Color.White, 2.2f);
            g.FillEllipse(pb, px - 10, py - 12, 20, 20);
            g.DrawEllipse(rim, px - 10, py - 12, 20, 20);
            g.DrawString($"P{i + 1}", new Font("DejaVu Sans Mono", 7f, FontStyle.Bold), Brushes.White, px - 7, py - 8);
        }

        return bmp;
    }
}

public sealed class BoardView : Control
{
    readonly SnakeLadderEngine _eng = new();
    readonly List<(Rect R, Action Act)> _hits = new();
    System.Drawing.Bitmap? _bmp;
    int[]? _rgb;
    int _bw, _bh, _ver = -1;
    bool _dark, _en;
    public SnakeLadderEngine Engine => _eng;

    public BoardView(bool dark, bool en) { _dark = dark; _en = en; Focusable = true; }
    string T(string id, string en) => _en ? en : id;

    void Btn(DrawingContext dc, Rect r, string txt, Action act, bool active = false)
    {
        int bg = active ? 0x10B981 : (_dark ? 0x18263A : 0xE2E8F0);
        int fg = active ? 0xFFFFFF : (_dark ? 0xF1F5F9 : 0x0F172A);
        dc.FillRoundRect(r, 8, bg);
        dc.TextIn(r.X + Math.Max(8, (r.Width - Fonts.MeasureIn(Fonts.UiFont + 1, 12, txt)) / 2), r.Y + (r.Height - 16) / 2, txt, fg, Fonts.UiFont + 1, 12);
        _hits.Add((r, act));
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        int W = Bounds.Width, H = Bounds.Height;
        int bg = _dark ? 0x08101C : 0xF1F5F9;
        int panel = _dark ? 0x0F1B2E : 0xFFFFFF;
        int ink = _dark ? 0xF1F5F9 : 0x0F172A;
        int sub = _dark ? 0x94A3B8 : 0x475569;
        dc.FillRect(Bounds, bg);

        dc.FillRect(new Rect(0, 0, W, 52), panel);
        dc.FillRoundRect(new Rect(14, 10, 32, 32), 8, 0x10B981);
        dc.TextIn(20, 18, "UT", 0x04120E, Fonts.UiFont + 1, 13);
        dc.TextIn(54, 10, "UlarTangga3D", ink, Fonts.UiFont + 1, 16);
        dc.TextIn(54, 30, T("Papan Petualangan 10×10 Kepulauan Nusantara", "10×10 Nusantara Archipelago Snakes & Ladders"), sub, Fonts.UiFont, 11);

        Btn(dc, new Rect(W - 310, 11, 96, 30), _eng.VsAi ? "vs AI" : "3 Pemain", () => { _eng.Reset(!_eng.VsAi); InvalidateVisual(); });
        Btn(dc, new Rect(W - 206, 11, 86, 30), T("Ulangi", "Reset"), () => { _eng.Reset(_eng.VsAi); InvalidateVisual(); });
        Btn(dc, new Rect(W - 112, 11, 44, 30), _en ? "EN" : "ID", () => { _en = !_en; InvalidateVisual(); });
        Btn(dc, new Rect(W - 62, 11, 48, 30), _dark ? "☀" : "☾", () => { _dark = !_dark; InvalidateVisual(); });

        int boardW = (int)(W * 0.64), boardH = H - 72;
        if (_rgb == null || _ver != _eng.StateVersion || _bw != boardW || _bh != boardH)
        {
            _bmp?.Dispose();
            _bmp = BoardArt.RenderBoard(_eng, boardW, boardH, _dark);
            _rgb = Pictures2D.ToRgb(_bmp, out _bw, out _bh);
            _ver = _eng.StateVersion;
        }
        dc.Blit(14, 62, _bw, _bh, _rgb!);

        // Right Sidebar: 3D Shaded Dice + Player Scorecards + Roll Action
        int rx = 26 + boardW, rw = W - rx - 14;
        dc.FillRoundRect(new Rect(rx, 62, rw, boardH), 10, panel);
        dc.TextIn(rx + 16, 76, T("DADU 3D & GILIRAN", "3D DICE & TURN"), 0xF59E0B, Fonts.UiFont + 1, 12);

        // Drawn 3D-style Ivory Dice Face
        int dx = rx + rw / 2 - 42, dy = 104;
        dc.FillRoundRect(new Rect(dx + 5, dy + 6, 84, 84), 16, 0x050B14);
        dc.FillRoundRect(new Rect(dx, dy, 84, 84), 16, 0xF8FAFC);
        dc.StrokeRoundRect(new Rect(dx, dy, 84, 84), 16, 0xF59E0B, 2);
        DrawDicePips(dc, dx, dy, 84, _eng.LastDice);

        Btn(dc, new Rect(rx + 16, 204, rw - 32, 40), T("🎲 Lempar Dadu!", "🎲 Roll Dice!"), () =>
        {
            _eng.RollAndMove();
            if (_eng.VsAi && _eng.WinnerIdx < 0 && _eng.Players[_eng.CurrentTurn].IsAi)
                _eng.RollAndMove();
            InvalidateVisual();
        }, true);

        int py = 260;
        dc.TextIn(rx + 16, py, T("POSISI PEMAIN (TARGET 100):", "PLAYER STANDINGS (GOAL 100):"), sub, Fonts.UiFont + 1, 11);
        py += 22;
        for (int i = 0; i < _eng.Players.Count; i++)
        {
            var pl = _eng.Players[i];
            bool cur = i == _eng.CurrentTurn;
            dc.FillRoundRect(new Rect(rx + 16, py, rw - 32, 54), 8, cur ? (_dark ? 0x163147 : 0xDBEAFE) : (_dark ? 0x152336 : 0xF8FAFC));
            dc.FillRoundRect(new Rect(rx + 24, py + 14, 24, 24), 12, pl.ColorHex);
            dc.TextIn(rx + 56, py + 8, pl.Name + (cur ? " ◄" : ""), ink, Fonts.UiFont + 1, 13);
            dc.TextIn(rx + 56, py + 28, $"{T("Petak", "Tile")} {pl.Pos} / 100", 0xF59E0B, Fonts.MonoFont, 12);
            dc.FillRect(new Rect(rx + 150, py + 32, rw - 178, 8), _dark ? 0x0A1422 : 0xCBD5E1);
            dc.FillRect(new Rect(rx + 150, py + 32, Math.Max(4, (rw - 178) * pl.Pos / 100), 8), pl.ColorHex);
            py += 62;
        }

        dc.FillRoundRect(new Rect(rx + 16, 62 + boardH - 76, rw - 32, 62), 8, _dark ? 0x132234 : 0xF1F5F9);
        string msg = T(_eng.LogId, _eng.LogEn);
        int cut = Math.Min(36, msg.Length);
        if (cut < msg.Length) { int sp = msg[..cut].LastIndexOf(' '); if (sp > 16) cut = sp; }
        dc.TextIn(rx + 26, 62 + boardH - 64, msg[..cut], ink, Fonts.UiFont, 12);
        if (cut < msg.Length) dc.TextIn(rx + 26, 62 + boardH - 44, msg[cut..].TrimStart(), 0x38BDF8, Fonts.UiFont, 12);
    }

    static void DrawDicePips(DrawingContext dc, int x, int y, int sz, int n)
    {
        int c1 = x + sz / 4, c2 = x + sz / 2, c3 = x + sz * 3 / 4;
        int r1 = y + sz / 4, r2 = y + sz / 2, r3 = y + sz * 3 / 4;
        void Pip(int px, int py) => dc.FillRoundRect(new Rect(px - 6, py - 6, 12, 12), 6, 0x0F172A);
        if (n is 1 or 3 or 5) Pip(c2, r2);
        if (n >= 2) { Pip(c1, r1); Pip(c3, r3); }
        if (n >= 4) { Pip(c3, r1); Pip(c1, r3); }
        if (n == 6) { Pip(c1, r2); Pip(c3, r2); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var (r, act) in _hits) if (r.Contains(e.X, e.Y)) { act(); return; }
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            int ok = 0, fail = 0;
            void Check(bool cond, string m) { if (cond) { ok++; Console.WriteLine($"  [OK] {m}"); } else { fail++; Console.WriteLine($"  [FAIL] {m}"); } }
            var eng = new SnakeLadderEngine(true);
            Check(eng.Players.Count == 3 && SnakeLadderEngine.Ladders.Count == 7 && SnakeLadderEngine.Snakes.Count == 8, "10x10 board, 7 ladders & 8 snakes");
            int d = eng.RollAndMove();
            Check(d is >= 1 and <= 6 && eng.Players[0].Pos > 1, "dice roll advances pawn");
            eng.LoadMidGameDemo();
            using var bmp = BoardArt.RenderBoard(eng, 620, 520, true);
            Check(bmp.Width == 620 && bmp.Height == 520, "painted tropical board render");
            var tv = new BoardView(true, false);
            var w = new Buitenzorg.UI.Window("UlarTangga3D", 1020, 620, true) { Content = tv };
            w.UpdateLayout(); w.RenderFrame();
            Check(w.LastFrameOps > 25, "headless UI render");
            Console.WriteLine($"UlarTangga3D: {ok} checks, {fail} failed");
            if (fail == 0) Console.WriteLine("MILESTONE: ULARTANGGA3D OK");
            return fail == 0 ? 0 : 1;
        }
        bool dark = !args.Contains("light") && !(Array.IndexOf(args, "--theme") is int ti && ti + 1 < args.Length && args[ti + 1] == "light");
        bool en = args.Contains("en") || (Array.IndexOf(args, "--lang") is int li && li + 1 < args.Length && args[li + 1] == "en");
        var v = new BoardView(dark, en);
        if (args.Contains("--demo")) v.Engine.LoadMidGameDemo();
        var win = new Buitenzorg.UI.Window("UlarTangga3D — Buitenzorg OS", 1020, 620, false) { Content = v };
        win.UpdateLayout(); win.RenderFrame();
        Console.WriteLine("ULARTANGGA3D: FRAME READY");
        app.Run(win);
        return 0;
    }
}
