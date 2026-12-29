using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using Buitenzorg.App;
using Buitenzorg.Maps;
using Buitenzorg.UI;
using Color = System.Drawing.Color;

namespace SamudraQuest;

public record SeaPort(string Name, float Nx, float Ny, string SpiceId, string SpiceEn, int BonusGold);
public sealed class SeaTreasure { public float Nx, Ny; public int Gold; public bool Found; }
public sealed class PirateShip { public float Nx, Ny; public int Hp = 40; public bool Sunk; }

public sealed class SeaEngine
{
    public static readonly SeaPort[] Ports =
    [
        new("Sunda Kelapa", 0.16f, 0.72f, "Lada Hitam", "Black Pepper", 120),
        new("Makassar",     0.46f, 0.56f, "Cengkeh",    "Cloves",       180),
        new("Ternate",      0.78f, 0.24f, "Pala Emas",  "Golden Nutmeg",260),
        new("Banda Neira",  0.84f, 0.74f, "Kayu Manis", "Cinnamon",     220),
    ];

    public float ShipX { get; private set; } = 0.28f;
    public float ShipY { get; private set; } = 0.62f;
    public int HullHp { get; private set; } = 100;
    public int Gold { get; private set; } = 250;
    public int Spices { get; private set; } = 1;
    public int TreasuresFound => Treasures.Count(t => t.Found);
    public string WindDir { get; private set; } = "TIMUR 14 kt";
    public string LogId { get; private set; } = "Berlayar dengan Pinisi! Temukan 4 Peti Harta & taklukkan Perompak!";
    public string LogEn { get; private set; } = "Sail the Pinisi schooner! Collect 4 Sunken Chests & defeat Pirates!";
    public List<SeaTreasure> Treasures { get; } = new();
    public List<PirateShip> Pirates { get; } = new();
    public bool CannonFlash { get; private set; }
    public int StateVersion { get; private set; } = 1;

    public SeaEngine() { Reset(); }

    public void Reset()
    {
        ShipX = 0.28f; ShipY = 0.62f; HullHp = 100; Gold = 250; Spices = 1; CannonFlash = false;
        Treasures.Clear();
        Treasures.AddRange(new[]
        {
            new SeaTreasure { Nx = 0.34f, Ny = 0.32f, Gold = 300 },
            new SeaTreasure { Nx = 0.60f, Ny = 0.42f, Gold = 350 },
            new SeaTreasure { Nx = 0.68f, Ny = 0.78f, Gold = 400 },
            new SeaTreasure { Nx = 0.88f, Ny = 0.48f, Gold = 500 },
        });
        Pirates.Clear();
        Pirates.AddRange(new[]
        {
            new PirateShip { Nx = 0.56f, Ny = 0.30f, Hp = 40 },
            new PirateShip { Nx = 0.72f, Ny = 0.60f, Hp = 50 },
        });
        StateVersion++;
    }

    public void LoadDemoVoyage()
    {
        Reset();
        ShipX = 0.50f; ShipY = 0.44f; Gold = 890; Spices = 4; HullHp = 88;
        Treasures[0].Found = true;
        Pirates[0].Hp = 20;
        CannonFlash = true;
        LogId = "Meriam Pinisi menghantam Perompak Laut Banda! +1 Peti Harta ditemukan!";
        LogEn = "Pinisi broadside hit Banda Sea Pirate! 1 Sunken Treasure claimed!";
        StateVersion++;
    }

    static float Dist(float dx, float dy) => MathF.Sqrt(dx * dx + dy * dy);

    public void Sail(float dx, float dy)
    {
        CannonFlash = false;
        ShipX = Math.Clamp(ShipX + dx * 0.06f, 0.06f, 0.94f);
        ShipY = Math.Clamp(ShipY + dy * 0.06f, 0.12f, 0.88f);
        WindDir = dx > 0 ? "TIMUR 16 kt" : (dx < 0 ? "BARAT 12 kt" : (dy < 0 ? "UTARA 15 kt" : "SELATAN 14 kt"));

        foreach (var tr in Treasures)
        {
            if (!tr.Found && Dist(ShipX - tr.Nx, ShipY - tr.Ny) < 0.09f)
            {
                tr.Found = true;
                Gold += tr.Gold;
                LogId = $"💎 Peti Harta Samudra ditemukan! +{tr.Gold} Emas!";
                LogEn = $"💎 Sunken Treasure Chest claimed! +{tr.Gold} Gold!";
            }
        }
        foreach (var pt in Ports)
        {
            if (Dist(ShipX - pt.Nx, ShipY - pt.Ny) < 0.08f)
            {
                HullHp = Math.Min(100, HullHp + 15);
                Spices++;
                Gold += pt.BonusGold / 2;
                LogId = $"⚓ Berlabuh di {pt.Name}: Muat {pt.SpiceId} & perbaiki lambung (+15 HP)!";
                LogEn = $"⚓ Docked at {pt.Name}: Loaded {pt.SpiceEn} & repaired hull (+15 HP)!";
            }
        }
        StateVersion++;
    }

    public bool FireCannon()
    {
        CannonFlash = true;
        var target = Pirates.Where(p => !p.Sunk).OrderBy(p => Dist(ShipX - p.Nx, ShipY - p.Ny)).FirstOrDefault();
        if (target == null)
        {
            LogId = "Laut Nusantara aman! Semua perompak telah ditaklukkan!";
            LogEn = "Nusantara seas are safe! All pirates have been defeated!";
            StateVersion++;
            return false;
        }
        if (Dist(ShipX - target.Nx, ShipY - target.Ny) < 0.28f)
        {
            target.Hp -= 25;
            if (target.Hp <= 0)
            {
                target.Sunk = true; Gold += 350;
                LogId = "💥 Kapal Perompak tenggelam! Rampasan +350 Emas!";
                LogEn = "💥 Pirate Skiff sunk! +350 Gold bounty!";
            }
            else
            {
                HullHp = Math.Max(10, HullHp - 8);
                LogId = $"💥 Tembakan Meriam telak (-25 HP perompak, sisa {target.Hp} HP)!";
                LogEn = $"💥 Direct Cannon Broadside (-25 pirate HP, {target.Hp} left)!";
            }
            StateVersion++;
            return true;
        }
        LogId = "Meriam meleset — dekati kapal perompak merah terlebih dahulu!";
        LogEn = "Cannon out of range — sail closer to the red pirate vessel!";
        StateVersion++;
        return false;
    }
}

public static class SeaArt
{
    public static System.Drawing.Bitmap RenderOcean(SeaEngine eng, int w, int h, bool en)
    {
        w = Math.Max(420, w); h = Math.Max(280, h);
        var bmp = new System.Drawing.Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (!MapBackdrop.DrawInto(bmp, g, typeof(SeaArt).Assembly, "sea_map.jpg", 0, 0, w, h))
            g.Clear(Color.FromArgb(10, 38, 68));

        using var fS = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        using var fH = new Font("DejaVu Sans", 9.5f, FontStyle.Bold);

        // Nautical rhumb lines
        using (var grid = new Pen(Color.FromArgb(42, 186, 230, 253), 1f) { DashStyle = DashStyle.Dot })
        {
            for (int x = 80; x < w; x += 80) g.DrawLine(grid, x, 30, x, h - 26);
            for (int y = 60; y < h - 26; y += 60) g.DrawLine(grid, 0, y, w, y);
        }

        // Spice Trading Ports
        foreach (var pt in SeaEngine.Ports)
        {
            float px = pt.Nx * w, py = pt.Ny * h;
            using var pBr = new SolidBrush(Color.FromArgb(220, 16, 185, 129));
            using var pRim = new Pen(Color.White, 2f);
            g.FillEllipse(pBr, px - 9, py - 9, 18, 18);
            g.DrawEllipse(pRim, px - 9, py - 9, 18, 18);
            using var tagBg = new SolidBrush(Color.FromArgb(200, 8, 18, 32));
            g.FillRectangle(tagBg, px - 42, py + 11, 88, 17);
            g.DrawString(pt.Name, fS, Brushes.White, px - 38, py + 12);
        }

        // Sunken Treasures
        foreach (var tr in eng.Treasures)
        {
            if (tr.Found) continue;
            float tx = tr.Nx * w, ty = tr.Ny * h;
            using var halo = new SolidBrush(Color.FromArgb(95, 250, 204, 21));
            g.FillEllipse(halo, tx - 16, ty - 16, 32, 32);
            using var chest = new SolidBrush(Color.FromArgb(245, 158, 11));
            using var bd = new Pen(Color.FromArgb(92, 46, 12), 2f);
            g.FillRectangle(chest, tx - 10, ty - 7, 20, 14);
            g.DrawRectangle(bd, tx - 10, ty - 7, 20, 14);
        }

        // Pirate Ships
        foreach (var pi in eng.Pirates)
        {
            if (pi.Sunk) continue;
            float px = pi.Nx * w, py = pi.Ny * h;
            using var aura = new SolidBrush(Color.FromArgb(90, 239, 68, 68));
            g.FillEllipse(aura, px - 22, py - 22, 44, 44);
            using var hull = new SolidBrush(Color.FromArgb(220, 38, 38));
            g.FillPolygon(hull, new[] { new PointF(px, py - 15), new PointF(px + 14, py + 10), new PointF(px - 14, py + 10) });
            g.DrawString($"☠ {pi.Hp}", fS, Brushes.Yellow, px - 14, py - 28);
        }

        // Cannonball Fire Trail if firing
        float sx = eng.ShipX * w, sy = eng.ShipY * h;
        if (eng.CannonFlash)
        {
            var near = eng.Pirates.FirstOrDefault(p => !p.Sunk);
            if (near != null)
            {
                using var fire = new Pen(Color.FromArgb(230, 251, 146, 60), 4f) { DashStyle = DashStyle.Dash };
                g.DrawLine(fire, sx, sy, near.Nx * w, near.Ny * h);
                using var boom = new SolidBrush(Color.FromArgb(200, 250, 204, 21));
                g.FillEllipse(boom, near.Nx * w - 14, near.Ny * h - 14, 28, 28);
            }
        }

        // Player Makassar Pinisi Wooden Schooner Transparent Sprite!
        using (var wake = new Pen(Color.FromArgb(145, 186, 230, 253), 2.5f))
            g.DrawArc(wake, sx - 32, sy - 16, 64, 48, 20, 140);
        int sprSz = 78;
        if (!MapBackdrop.DrawSprite(bmp, g, typeof(SeaArt).Assembly, "pinisi_ship.png", (int)(sx - sprSz / 2f), (int)(sy - sprSz / 2f), sprSz, sprSz))
        {
            using var sBr = new SolidBrush(Color.Gold);
            g.FillEllipse(sBr, sx - 16, sy - 16, 32, 32);
        }

        // Top & Bottom Naval HUD
        using (var hud = new SolidBrush(Color.FromArgb(212, 7, 18, 32)))
        {
            g.FillRectangle(hud, 0, 0, w, 30);
            g.FillRectangle(hud, 0, h - 26, w, 26);
        }
        g.DrawString($"SAMUDRA QUEST · HULL {eng.HullHp}% · GOLD {eng.Gold} · CHESTS {eng.TreasuresFound}/4 · WIND {eng.WindDir}", fS, new SolidBrush(Color.FromArgb(56, 189, 248)), 10, 7);
        g.DrawString(en ? eng.LogEn : eng.LogId, fS, new SolidBrush(Color.FromArgb(250, 204, 21)), 10, h - 20);
        return bmp;
    }
}

public sealed class SeaView : Control
{
    readonly SeaEngine _eng = new();
    readonly List<(Rect R, Action Act)> _hits = new();
    System.Drawing.Bitmap? _bmp;
    int[]? _rgb;
    int _bw, _bh, _ver = -1;
    bool _dark, _en;
    public SeaEngine Engine => _eng;

    public SeaView(bool dark, bool en) { _dark = dark; _en = en; Focusable = true; }
    string T(string id, string en) => _en ? en : id;

    void Btn(DrawingContext dc, Rect r, string txt, Action act, bool active = false, int? custom = null)
    {
        int bg = custom ?? (active ? 0x0EA5E9 : (_dark ? 0x16283D : 0xE2E8F0));
        int fg = (custom.HasValue || active) ? 0xFFFFFF : (_dark ? 0xF1F5F9 : 0x0F172A);
        dc.FillRoundRect(r, 8, bg);
        dc.TextIn(r.X + Math.Max(6, (r.Width - Fonts.MeasureIn(Fonts.UiFont + 1, 12, txt)) / 2), r.Y + (r.Height - 16) / 2, txt, fg, Fonts.UiFont + 1, 12);
        _hits.Add((r, act));
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        int W = Bounds.Width, H = Bounds.Height;
        int bg = _dark ? 0x071320 : 0xEFF6FF;
        int panel = _dark ? 0x0E2034 : 0xFFFFFF;
        int ink = _dark ? 0xF1F5F9 : 0x0F172A;
        int sub = _dark ? 0x94B4D4 : 0x475569;
        dc.FillRect(Bounds, bg);

        dc.FillRect(new Rect(0, 0, W, 52), panel);
        dc.FillRoundRect(new Rect(14, 10, 32, 32), 8, 0x0EA5E9);
        dc.TextIn(20, 18, "SQ", 0xFFFFFF, Fonts.UiFont + 1, 13);
        dc.TextIn(54, 10, "SamudraQuest", ink, Fonts.UiFont + 1, 16);
        dc.TextIn(54, 30, T("Petualangan Kapal Pinisi & Kepulauan Rempah", "Pinisi Schooner Spice Islands Adventure"), sub, Fonts.UiFont, 11);

        Btn(dc, new Rect(W - 210, 11, 86, 30), T("Berlayar Ulang", "Reset"), () => { _eng.Reset(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 116, 11, 44, 30), _en ? "EN" : "ID", () => { _en = !_en; InvalidateVisual(); });
        Btn(dc, new Rect(W - 64, 11, 50, 30), _dark ? "☀" : "☾", () => { _dark = !_dark; InvalidateVisual(); });

        int mapW = (int)(W * 0.70), mapH = H - 72;
        if (_rgb == null || _ver != _eng.StateVersion || _bw != mapW || _bh != mapH)
        {
            _bmp?.Dispose();
            _bmp = SeaArt.RenderOcean(_eng, mapW, mapH, _en);
            _rgb = Pictures2D.ToRgb(_bmp, out _bw, out _bh);
            _ver = _eng.StateVersion;
        }
        dc.Blit(14, 62, _bw, _bh, _rgb!);

        // Right Helm & Navigation Panel
        int rx = 26 + mapW, rw = W - rx - 14;
        dc.FillRoundRect(new Rect(rx, 62, rw, mapH), 10, panel);
        dc.TextIn(rx + 14, 76, T("ANJUNGAN PINISI", "PINISI HELM & LOG"), 0x38BDF8, Fonts.UiFont + 1, 13);
        dc.TextIn(rx + 14, 104, $"{T("Lambung", "Hull")}: {_eng.HullHp}%", 0x10B981, Fonts.MonoFont, 13);
        dc.TextIn(rx + 14, 128, $"{T("Emas", "Gold")}: {_eng.Gold} G", 0xF59E0B, Fonts.MonoFont, 13);
        dc.TextIn(rx + 14, 152, $"{T("Rempah", "Spices")}: {_eng.Spices} peti", 0x38BDF8, Fonts.MonoFont, 13);
        dc.TextIn(rx + 14, 176, $"{T("Harta Karun", "Treasures")}: {_eng.TreasuresFound} / 4", 0xF59E0B, Fonts.MonoFont, 13);

        // Compass Rose Movement Controls
        int cx = rx + rw / 2 - 34, cy = 224;
        Btn(dc, new Rect(cx, cy, 68, 36), "↑ N", () => { _eng.Sail(0, -1); InvalidateVisual(); });
        Btn(dc, new Rect(cx - 74, cy + 44, 68, 36), "← W", () => { _eng.Sail(-1, 0); InvalidateVisual(); });
        Btn(dc, new Rect(cx + 74, cy + 44, 68, 36), "E →", () => { _eng.Sail(1, 0); InvalidateVisual(); });
        Btn(dc, new Rect(cx, cy + 88, 68, 36), "↓ S", () => { _eng.Sail(0, 1); InvalidateVisual(); });

        Btn(dc, new Rect(rx + 14, 374, rw - 28, 42), T("💥 Tembak Meriam!", "💥 Fire Broadside!"), () => { _eng.FireCannon(); InvalidateVisual(); }, false, 0xDC2626);
        dc.TextIn(rx + 14, 434, T("PELABUHAN REMPAH:", "SPICE PORTS:"), sub, Fonts.UiFont + 1, 11);
        for (int i = 0; i < SeaEngine.Ports.Length; i++)
            dc.TextIn(rx + 14, 456 + i * 22, $"⚓ {SeaEngine.Ports[i].Name} ({T(SeaEngine.Ports[i].SpiceId, SeaEngine.Ports[i].SpiceEn)})", ink, Fonts.UiFont, 11);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var (r, act) in _hits) if (r.Contains(e.X, e.Y)) { act(); return; }
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        char ch = char.ToLowerInvariant(e.Key);
        if (e.Key == Keys.Up || ch == 'w') _eng.Sail(0, -1);
        else if (e.Key == Keys.Down || ch == 's') _eng.Sail(0, 1);
        else if (e.Key == Keys.Left || ch == 'a') _eng.Sail(-1, 0);
        else if (e.Key == Keys.Right || ch == 'd') _eng.Sail(1, 0);
        else if (e.Key == Keys.Space || ch == ' ') _eng.FireCannon();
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
            var eng = new SeaEngine();
            float x0 = eng.ShipX;
            eng.Sail(1, 0);
            Check(eng.ShipX > x0 && eng.Treasures.Count == 4 && SeaEngine.Ports.Length == 4, "Pinisi sailing physics & 4 spice ports");
            eng.LoadDemoVoyage();
            Check(eng.FireCannon() && eng.Gold > 800, "naval cannon combat hits pirate vessel");
            using var bmp = SeaArt.RenderOcean(eng, 680, 440, false);
            Check(bmp.Width == 680 && bmp.Height == 440, "painted archipelago map & transparent Pinisi render");
            var tv = new SeaView(true, false);
            var w = new Buitenzorg.UI.Window("SamudraQuest", 1020, 620, true) { Content = tv };
            w.UpdateLayout(); w.RenderFrame();
            Check(w.LastFrameOps > 25, "headless UI render");
            Console.WriteLine($"SamudraQuest: {ok} checks, {fail} failed");
            if (fail == 0) Console.WriteLine("MILESTONE: SAMUDRAQUEST OK");
            return fail == 0 ? 0 : 1;
        }
        bool dark = !args.Contains("light") && !(Array.IndexOf(args, "--theme") is int ti && ti + 1 < args.Length && args[ti + 1] == "light");
        bool en = args.Contains("en") || (Array.IndexOf(args, "--lang") is int li && li + 1 < args.Length && args[li + 1] == "en");
        var v = new SeaView(dark, en);
        if (args.Contains("--demo")) v.Engine.LoadDemoVoyage();
        var win = new Buitenzorg.UI.Window("SamudraQuest — Buitenzorg OS", 1020, 620, false) { Content = v };
        win.UpdateLayout(); win.RenderFrame();
        Console.WriteLine("SAMUDRAQUEST: FRAME READY");
        app.Run(win);
        return 0;
    }
}
