using System;
using System.Collections.Generic;
using System.Linq;
using Buitenzorg.App;
using Buitenzorg.Maps;
using Buitenzorg.UI;

namespace CyberMaze3D;

public sealed class CrystalObj { public double X, Y; public bool Collected; public int ColorHex; }

/// <summary>
/// Genuine Real-Time First-Person 3D DDA Textured Raycasting Engine for Buitenzorg OS!
/// Samples the GPT Image Flare neon Kawung cyber-temple wall texture (128x128) with
/// distance fog, directional shading, depth-buffered 3D energy crystals, and tactical 2D minimap.
/// </summary>
public sealed class Maze3DEngine
{
    public const int MapW = 12, MapH = 12;
    public int[,] Grid { get; } = {
        { 1,1,1,1,1,1,1,1,1,1,1,1 },
        { 1,0,0,0,1,0,0,0,0,0,2,1 },
        { 1,0,2,0,1,0,1,1,1,0,0,1 },
        { 1,0,0,0,0,0,0,0,1,0,0,1 },
        { 1,1,1,0,1,2,1,0,1,0,1,1 },
        { 1,0,0,0,1,0,0,0,0,0,0,1 },
        { 1,0,1,0,0,0,1,0,2,1,0,1 },
        { 1,0,1,1,1,0,1,0,0,0,0,1 },
        { 1,0,0,0,0,0,1,1,0,1,0,1 },
        { 1,2,1,0,1,0,0,0,0,1,0,1 },
        { 1,0,0,0,1,0,2,0,0,0,0,1 },
        { 1,1,1,1,1,1,1,1,1,1,1,1 },
    };

    public double PosX { get; private set; } = 1.6;
    public double PosY { get; private set; } = 1.6;
    public double DirX { get; private set; } = 0.94;
    public double DirY { get; private set; } = 0.34;
    public double PlaneX { get; private set; } = -0.22;
    public double PlaneY { get; private set; } = 0.62;
    public int Score { get; private set; }
    public int Steps { get; private set; }
    public int CrystalsCollected => Crystals.Count(c => c.Collected);
    public bool PulseFlash { get; private set; }
    public List<CrystalObj> Crystals { get; } = new();
    public int StateVersion { get; private set; } = 1;

    public Maze3DEngine() { Reset(); }

    public void Reset()
    {
        PosX = 1.55; PosY = 1.55;
        SetAngle(0.42);
        Score = 0; Steps = 0; PulseFlash = false;
        Crystals.Clear();
        Crystals.AddRange(new[]
        {
            new CrystalObj { X = 3.5, Y = 1.6, ColorHex = 0x38BDF8 },
            new CrystalObj { X = 3.5, Y = 5.5, ColorHex = 0x10B981 },
            new CrystalObj { X = 7.5, Y = 5.5, ColorHex = 0xF59E0B },
            new CrystalObj { X = 10.4, Y = 5.5, ColorHex = 0xEC4899 },
            new CrystalObj { X = 10.4, Y = 10.4, ColorHex = 0xFACC15 },
        });
        StateVersion++;
    }

    public void SetAngle(double rad)
    {
        DirX = Math.Cos(rad); DirY = Math.Sin(rad);
        PlaneX = -DirY * 0.66; PlaneY = DirX * 0.66;
        StateVersion++;
    }

    public void LoadDemoCorridor()
    {
        Reset();
        PosX = 1.55; PosY = 3.45;
        SetAngle(0.08); // Looking straight down the neon cyber corridor toward glowing crystals!
        Score = 450; Steps = 18;
        Crystals[0].Collected = true;
        StateVersion++;
    }

    public bool Move(double forward)
    {
        PulseFlash = false;
        double nx = PosX + DirX * forward;
        double ny = PosY + DirY * forward;
        bool moved = false;
        if (Grid[(int)PosY, (int)nx] == 0) { PosX = nx; moved = true; }
        if (Grid[(int)ny, (int)PosX] == 0) { PosY = ny; moved = true; }
        if (moved)
        {
            Steps++;
            foreach (var c in Crystals)
            {
                double dx = PosX - c.X, dy = PosY - c.Y;
                if (!c.Collected && Math.Sqrt(dx * dx + dy * dy) < 0.75)
                {
                    c.Collected = true;
                    Score += 300;
                }
            }
            StateVersion++;
        }
        return moved;
    }

    public void Rotate(double deltaRad)
    {
        PulseFlash = false;
        double c = Math.Cos(deltaRad), s = Math.Sin(deltaRad);
        double odx = DirX; DirX = DirX * c - DirY * s; DirY = odx * s + DirY * c;
        double opx = PlaneX; PlaneX = PlaneX * c - PlaneY * s; PlaneY = opx * s + PlaneY * c;
        StateVersion++;
    }

    public void FirePulse()
    {
        PulseFlash = true;
        Score += 25;
        StateVersion++;
    }
}

public static class Raycast3DRenderer
{
    const int TexSize = 128;
    static int[]? _wallTex;

    static int[] EnsureTexture()
    {
        if (_wallTex != null) return _wallTex;
        _wallTex = MapBackdrop.LoadRgb(typeof(Raycast3DRenderer).Assembly, "wall_tex.jpg", TexSize, TexSize);
        if (_wallTex == null)
        {
            _wallTex = new int[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                    _wallTex[y * TexSize + x] = ((x ^ y) & 16) != 0 ? 0x0EA5E9 : 0x1E293B;
        }
        return _wallTex;
    }

    public static int[] Render3DFrame(Maze3DEngine eng, int w, int h)
    {
        var tex = EnsureTexture();
        var buf = new int[w * h];
        var zBuf = new double[w];

        // 1. Cyber Sky/Ceiling & Reflective Grid Floor with Depth Gradient
        int halfH = h / 2;
        for (int y = 0; y < h; y++)
        {
            int rowCol;
            if (y < halfH)
            {
                int t = (y * 28) / Math.Max(1, halfH);
                rowCol = ((8 + t / 2) << 16) | ((12 + t) << 8) | (24 + t * 2);
            }
            else
            {
                int dy = y - halfH;
                int t = (dy * 38) / Math.Max(1, halfH);
                rowCol = ((6 + t / 3) << 16) | ((14 + t) << 8) | (26 + t);
            }
            int rowOff = y * w;
            for (int x = 0; x < w; x++) buf[rowOff + x] = rowCol;
        }

        // 2. Real DDA Textured 3D Wall Column Raycaster
        for (int x = 0; x < w; x++)
        {
            double camX = 2.0 * x / w - 1.0;
            double rayDX = eng.DirX + eng.PlaneX * camX;
            double rayDY = eng.DirY + eng.PlaneY * camX;

            int mapX = (int)eng.PosX, mapY = (int)eng.PosY;
            double deltaDX = Math.Abs(rayDX) < 1e-8 ? 1e20 : Math.Abs(1.0 / rayDX);
            double deltaDY = Math.Abs(rayDY) < 1e-8 ? 1e20 : Math.Abs(1.0 / rayDY);

            int stepX, stepY;
            double sideDX, sideDY;
            if (rayDX < 0) { stepX = -1; sideDX = (eng.PosX - mapX) * deltaDX; }
            else { stepX = 1; sideDX = (mapX + 1.0 - eng.PosX) * deltaDX; }
            if (rayDY < 0) { stepY = -1; sideDY = (eng.PosY - mapY) * deltaDY; }
            else { stepY = 1; sideDY = (mapY + 1.0 - eng.PosY) * deltaDY; }

            int hit = 0, side = 0;
            for (int iter = 0; iter < 32 && hit == 0; iter++)
            {
                if (sideDX < sideDY) { sideDX += deltaDX; mapX += stepX; side = 0; }
                else { sideDY += deltaDY; mapY += stepY; side = 1; }
                if (mapX < 0 || mapX >= Maze3DEngine.MapW || mapY < 0 || mapY >= Maze3DEngine.MapH) { hit = 1; break; }
                if (eng.Grid[mapY, mapX] > 0) hit = eng.Grid[mapY, mapX];
            }

            double perpDist = Math.Max(0.08, side == 0 ? (sideDX - deltaDX) : (sideDY - deltaDY));
            zBuf[x] = perpDist;

            int lineH = (int)(h / perpDist);
            int drawStart = Math.Max(0, -lineH / 2 + halfH);
            int drawEnd = Math.Min(h - 1, lineH / 2 + halfH);

            double wallX = side == 0 ? eng.PosY + perpDist * rayDY : eng.PosX + perpDist * rayDX;
            wallX -= Math.Floor(wallX);
            int texX = Math.Clamp((int)(wallX * TexSize), 0, TexSize - 1);

            double fog = Math.Clamp(1.0 / (1.0 + perpDist * perpDist * 0.085), 0.16, 1.0);
            if (side == 1) fog *= 0.74;

            double step = (double)TexSize / Math.Max(1, lineH);
            double texPos = (drawStart - halfH + lineH / 2.0) * step;

            for (int y = drawStart; y <= drawEnd; y++)
            {
                int texY = ((int)texPos) & (TexSize - 1);
                texPos += step;
                int c = tex[texY * TexSize + texX];
                int r = (int)(((c >> 16) & 255) * fog);
                int g = (int)(((c >> 8) & 255) * fog);
                int b = (int)((c & 255) * fog);
                if (hit == 2) // Golden accent temple wall variant
                {
                    r = Math.Min(255, (int)(r * 1.35 + 18 * fog));
                    g = Math.Min(255, (int)(g * 1.12 + 8 * fog));
                }
                buf[y * w + x] = (r << 16) | (g << 8) | b;
            }
        }

        // 3. Depth-Buffered Glowing 3D Energy Crystals (Billboard Sprites)
        double invDet = 1.0 / (eng.PlaneX * eng.DirY - eng.DirX * eng.PlaneY);
        foreach (var cr in eng.Crystals.Where(c => !c.Collected).OrderByDescending(c => Math.Pow(eng.PosX - c.X, 2) + Math.Pow(eng.PosY - c.Y, 2)))
        {
            double sx = cr.X - eng.PosX, sy = cr.Y - eng.PosY;
            double transX = invDet * (eng.DirY * sx - eng.DirX * sy);
            double transY = invDet * (-eng.PlaneY * sx + eng.PlaneX * sy);
            if (transY <= 0.25) continue;

            int scrX = (int)((w / 2.0) * (1.0 + transX / transY));
            int sprH = Math.Clamp((int)(h * 0.55 / transY), 8, h);
            int sprW = sprH / 2;
            int y0 = Math.Max(0, halfH - sprH / 2), y1 = Math.Min(h - 1, halfH + sprH / 2);
            int x0 = Math.Max(0, scrX - sprW / 2), x1 = Math.Min(w - 1, scrX + sprW / 2);

            for (int x = x0; x <= x1; x++)
            {
                if (transY >= zBuf[x]) continue;
                double nx = Math.Abs((x - scrX) / Math.Max(1.0, sprW / 2.0));
                for (int y = y0; y <= y1; y++)
                {
                    double ny = Math.Abs((y - halfH) / Math.Max(1.0, sprH / 2.0));
                    if (nx + ny <= 1.0)
                        buf[y * w + x] = (nx + ny < 0.42) ? 0xFFFFFF : cr.ColorHex;
                }
            }
        }

        // 4. First-Person Energy Pulse Crosshair & Muzzle Flash
        int cx = w / 2, cy = h / 2;
        for (int d = -8; d <= 8; d++)
        {
            if (Math.Abs(d) >= 3)
            {
                if (cx + d >= 0 && cx + d < w) buf[cy * w + cx + d] = 0x34D399;
                if (cy + d >= 0 && cy + d < h) buf[(cy + d) * w + cx] = 0x34D399;
            }
        }
        if (eng.PulseFlash)
        {
            for (int y = h - 42; y < h; y++)
                for (int x = cx - 18; x <= cx + 18; x++)
                    if (Math.Abs(x - cx) < (h - y) / 2) buf[y * w + x] = 0x38BDF8;
        }
        return buf;
    }
}

public sealed class Maze3DView : Control
{
    readonly Maze3DEngine _eng = new();
    readonly List<(Rect R, Action Act)> _hits = new();
    int[]? _frameRgb;
    int _fw, _fh, _ver = -1;
    bool _dark, _en;
    public Maze3DEngine Engine => _eng;

    public Maze3DView(bool dark, bool en) { _dark = dark; _en = en; Focusable = true; }
    string T(string id, string en) => _en ? en : id;

    void Btn(DrawingContext dc, Rect r, string txt, Action act, bool active = false, int? custom = null)
    {
        int bg = custom ?? (active ? 0x0EA5E9 : (_dark ? 0x162438 : 0xE2E8F0));
        int fg = (custom.HasValue || active) ? 0xFFFFFF : (_dark ? 0xF1F5F9 : 0x0F172A);
        dc.FillRoundRect(r, 8, bg);
        dc.TextIn(r.X + Math.Max(6, (r.Width - Fonts.MeasureIn(Fonts.UiFont + 1, 12, txt)) / 2), r.Y + (r.Height - 16) / 2, txt, fg, Fonts.UiFont + 1, 12);
        _hits.Add((r, act));
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        int W = Bounds.Width, H = Bounds.Height;
        int bg = _dark ? 0x060C16 : 0xEFF6FF;
        int panel = _dark ? 0x0D1728 : 0xFFFFFF;
        int ink = _dark ? 0xF1F5F9 : 0x0F172A;
        int sub = _dark ? 0x8BA6C8 : 0x475569;
        dc.FillRect(Bounds, bg);

        dc.FillRect(new Rect(0, 0, W, 52), panel);
        dc.FillRoundRect(new Rect(14, 10, 32, 32), 8, 0x0EA5E9);
        dc.TextIn(19, 18, "3D", 0xFFFFFF, Fonts.UiFont + 1, 13);
        dc.TextIn(54, 10, "CyberMaze3D", ink, Fonts.UiFont + 1, 16);
        dc.TextIn(54, 30, T("Penjelajah Labirin 3D Raycasting Tekstur Kawung Neon", "Real-Time 3D Textured Raycasting Cyber-Labyrinth"), sub, Fonts.UiFont, 11);

        Btn(dc, new Rect(W - 210, 11, 86, 30), T("Ulangi", "Reset"), () => { _eng.Reset(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 116, 11, 44, 30), _en ? "EN" : "ID", () => { _en = !_en; InvalidateVisual(); });
        Btn(dc, new Rect(W - 64, 11, 50, 30), _dark ? "☀" : "☾", () => { _dark = !_dark; InvalidateVisual(); });

        // Left: True Real-Time 3D Textured Raycaster Viewport!
        int vpW = (int)(W * 0.69), vpH = H - 74;
        if (_frameRgb == null || _ver != _eng.StateVersion || _fw != vpW || _fh != vpH)
        {
            _frameRgb = Raycast3DRenderer.Render3DFrame(_eng, vpW, vpH);
            _fw = vpW; _fh = vpH; _ver = _eng.StateVersion;
        }
        dc.Blit(14, 62, _fw, _fh, _frameRgb);
        dc.StrokeRoundRect(new Rect(14, 62, vpW, vpH), 6, 0x38BDF8, 2);

        // HUD Overlay on 3D Viewport
        dc.BlendRoundRect(new Rect(24, 72, 300, 28), 6, 0x040B14, 200);
        dc.TextIn(34, 78, $"3D RAYCASTER · CRYSTALS {_eng.CrystalsCollected}/5 · SCORE {_eng.Score}", 0x38BDF8, Fonts.MonoFont, 11);

        // Right Sidebar: Live 2D Tactical Radar Minimap + 3D Movement & Pulse Controls
        int rx = 26 + vpW, rw = W - rx - 14;
        dc.FillRoundRect(new Rect(rx, 62, rw, vpH), 10, panel);
        dc.TextIn(rx + 14, 74, T("RADAR LABIRIN 2D (LIVE)", "LIVE 2D TACTICAL RADAR"), 0x38BDF8, Fonts.UiFont + 1, 12);

        // Render 12x12 Minimap
        int cell = Math.Min((rw - 28) / Maze3DEngine.MapW, 18);
        int mx = rx + (rw - cell * Maze3DEngine.MapW) / 2, my = 98;
        for (int r = 0; r < Maze3DEngine.MapH; r++)
            for (int c = 0; c < Maze3DEngine.MapW; c++)
            {
                int tile = _eng.Grid[r, c];
                int col = tile == 2 ? 0xF59E0B : (tile == 1 ? 0x1E3A5F : 0x091320);
                dc.FillRect(new Rect(mx + c * cell, my + r * cell, cell - 1, cell - 1), col);
            }
        foreach (var cr in _eng.Crystals.Where(c => !c.Collected))
            dc.FillRoundRect(new Rect(mx + (int)(cr.X * cell) - 3, my + (int)(cr.Y * cell) - 3, 6, 6), 3, cr.ColorHex);
        // Player dot + look direction ray
        int px = mx + (int)(_eng.PosX * cell), py = my + (int)(_eng.PosY * cell);
        dc.FillRoundRect(new Rect(px - 4, py - 4, 8, 8), 4, 0x10B981);
        dc.FillRect(new Rect(px + (int)(_eng.DirX * 10) - 2, py + (int)(_eng.DirY * 10) - 2, 4, 4), 0xFACC15);

        int ctrlY = my + Maze3DEngine.MapH * cell + 16;
        dc.TextIn(rx + 14, ctrlY, $"{T("Posisi", "Pos")}: ({_eng.PosX:F1}, {_eng.PosY:F1}) · {T("Langkah", "Steps")}: {_eng.Steps}", 0xF59E0B, Fonts.MonoFont, 11);

        int cx = rx + rw / 2 - 36, dy = ctrlY + 24;
        Btn(dc, new Rect(cx, dy, 72, 34), "↑ W", () => { _eng.Move(0.45); InvalidateVisual(); }, true);
        Btn(dc, new Rect(cx - 78, dy + 40, 72, 34), "← A", () => { _eng.Rotate(-0.32); InvalidateVisual(); });
        Btn(dc, new Rect(cx + 78, dy + 40, 72, 34), "D →", () => { _eng.Rotate(0.32); InvalidateVisual(); });
        Btn(dc, new Rect(cx, dy + 80, 72, 34), "↓ S", () => { _eng.Move(-0.45); InvalidateVisual(); });
        Btn(dc, new Rect(rx + 14, dy + 124, rw - 28, 36), T("⚡ Tembak Pulse Laser", "⚡ Fire Pulse Laser"), () => { _eng.FirePulse(); InvalidateVisual(); }, false, 0x8B5CF6);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var (r, act) in _hits) if (r.Contains(e.X, e.Y)) { act(); return; }
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        char ch = char.ToLowerInvariant(e.Key);
        if (e.Key == Keys.Up || ch == 'w') _eng.Move(0.45);
        else if (e.Key == Keys.Down || ch == 's') _eng.Move(-0.45);
        else if (e.Key == Keys.Left || ch == 'a') _eng.Rotate(-0.28);
        else if (e.Key == Keys.Right || ch == 'd') _eng.Rotate(0.28);
        else if (e.Key == Keys.Space || ch == ' ') _eng.FirePulse();
        else return;
        InvalidateVisual();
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
            var eng = new Maze3DEngine();
            double x0 = eng.PosX;
            Check(eng.Move(0.35) && eng.PosX != x0 && eng.Steps == 1, "3D DDA collision movement & step tracking");
            eng.Rotate(0.3);
            Check(Math.Abs(eng.DirX * eng.DirX + eng.DirY * eng.DirY - 1.0) < 0.01, "camera basis vector orthonormal");
            eng.LoadDemoCorridor();
            var frame = Raycast3DRenderer.Render3DFrame(eng, 480, 320);
            Check(frame.Length == 480 * 320 && frame.Distinct().Count() > 60, "real-time textured 3D raycast frame renders rich colors");
            var tv = new Maze3DView(true, false);
            var w = new Buitenzorg.UI.Window("CyberMaze3D", 1020, 620, true) { Content = tv };
            w.UpdateLayout(); w.RenderFrame();
            Check(w.LastFrameOps > 25, "headless 3D viewport + 2D radar render");
            Console.WriteLine($"CyberMaze3D: {ok} checks, {fail} failed");
            if (fail == 0) Console.WriteLine("MILESTONE: CYBERMAZE3D OK");
            return fail == 0 ? 0 : 1;
        }
        bool dark = !args.Contains("light") && !(Array.IndexOf(args, "--theme") is int ti && ti + 1 < args.Length && args[ti + 1] == "light");
        bool en = args.Contains("en") || (Array.IndexOf(args, "--lang") is int li && li + 1 < args.Length && args[li + 1] == "en");
        var v = new Maze3DView(dark, en);
        if (args.Contains("--demo")) v.Engine.LoadDemoCorridor();
        var win = new Buitenzorg.UI.Window("CyberMaze3D — Buitenzorg OS", 1020, 620, false) { Content = v };
        win.UpdateLayout(); win.RenderFrame();
        Console.WriteLine("CYBERMAZE3D: FRAME READY");
        app.Run(win);
        return 0;
    }
}
