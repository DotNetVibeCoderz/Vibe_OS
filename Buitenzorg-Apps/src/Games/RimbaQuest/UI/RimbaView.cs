using Buitenzorg.UI;
using RimbaQuest.Core;

namespace RimbaQuest.UI;

public sealed class RimbaView : Control
{
    private readonly RimbaApp _app;
    private readonly List<(int Id, Rect R, string Arg)> _hits = new();
    private int _hoverId = -1;

    private System.Drawing.Bitmap? _cachedBmp;
    private int _cacheW, _cacheH, _cacheVer = -1;
    private bool _cacheDark;

    public RimbaView(RimbaApp app)
    {
        _app = app;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // Top Bar (48px)
        const int topH = 48;
        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "RQ", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "RimbaQuest", p.Ink, 16, Txt.Bold);
        x += Txt.Width("RimbaQuest", 16, Txt.Bold) + 12;

        // Pusaka Crystal pill
        var eng = _app.Engine;
        string crysTxt = I18n.T($"Pusaka: {eng.CrystalsCollected}/{eng.TotalCrystals}",
                                $"Relics: {eng.CrystalsCollected}/{eng.TotalCrystals}");
        int cw = Txt.Width(crysTxt, 11, Txt.Bold) + 18;
        dc.FillRoundRect(new Rect(x, b.Y + 12, cw, 24), 12, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(x, b.Y + 12, cw, 24), 12, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 12, cw, 24), crysTxt, p.Accent, 11, Txt.Bold);

        // Right toolbar buttons
        int rx = b.Right - 14;
        rx = DrawRightBtn(dc, 10, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 11, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        rx = DrawRightBtn(dc, 12, rx, b.Y + 10, 28, I18n.T("Ulang", "Reset"), false, "reset");
        rx = DrawRightBtn(dc, 13, rx, b.Y + 10, 28, I18n.T("Demo Candi", "Temple Demo"), true, "demo");

        // Layout: Left Map Viewport + Right RPG HUD Sidebar (270px)
        const int pad = 12;
        const int sideW = 268;
        int mainY = b.Y + topH + pad;
        int mainH = Math.Max(220, b.Height - topH - pad * 2);
        int mapW = Math.Max(320, b.Width - sideW - pad * 3);
        var mapRect = new Rect(b.X + pad, mainY, mapW, mainH);

        // Map Card Bezel
        dc.FillRoundRect(mapRect, 12, p.Panel);
        dc.StrokeRoundRect(mapRect, 12, p.Line, 1);
        var inner = new Rect(mapRect.X + 6, mapRect.Y + 6, mapRect.Width - 12, mapRect.Height - 12);

        if (_cachedBmp == null || _cacheW != inner.Width || _cacheH != inner.Height || _cacheVer != eng.StateVersion || _cacheDark != _app.Dark)
        {
            _cachedBmp?.Dispose();
            _cachedBmp = RimbaArt.RenderWorld(eng, inner.Width, inner.Height, _app.Dark);
            _cacheW = inner.Width; _cacheH = inner.Height; _cacheVer = eng.StateVersion; _cacheDark = _app.Dark;
        }
        dc.DrawImage(_cachedBmp, inner.X, inner.Y);

        // Floating Location / Status Banner on map top-left
        string zone = eng.HeroX >= 9
            ? I18n.T("Pelataran Candi Kuno", "Ancient Temple Court")
            : I18n.T("Lembah Rimba Nusantara", "Nusantara Jungle Valley");
        int zw = Txt.Width(zone, 11, Txt.Bold) + 20;
        var zRect = new Rect(inner.X + 10, inner.Y + 10, zw, 24);
        dc.FillRoundRect(zRect, 8, 0x0A120E);
        dc.StrokeRoundRect(zRect, 8, p.Accent, 1);
        Txt.DrawCenter(dc, zRect, zone, 0xECF7F0, 11, Txt.Bold);

        if (eng.Victory)
        {
            var vr = new Rect(inner.X + inner.Width / 2 - 150, inner.Y + 12, 300, 32);
            dc.FillRoundRect(vr, 10, p.Accent);
            Txt.DrawCenter(dc, vr, I18n.T("MENANG! 3 PUSAKA TERKUMPUL!", "VICTORY! ALL 3 RELICS FOUND!"), p.OnAccent, 13, Txt.Bold);
        }

        // Right Sidebar HUD
        var side = new Rect(mapRect.Right + pad, mainY, sideW, mainH);
        dc.FillRoundRect(side, 12, p.Panel);
        dc.StrokeRoundRect(side, 12, p.Line, 1);

        int sy = side.Y + 14;
        int sx = side.X + 14;
        int sw = side.Width - 28;

        // Hero Header
        Txt.Draw(dc, sx, sy, I18n.T("PENDEKAR RIMBA", "JUNGLE HERO"), p.Accent, 11, Txt.Bold);
        Txt.DrawRight(dc, sx + sw, sy, $"Lv.{eng.Level}", p.Gold, 13, Txt.Bold);
        sy += 22;

        // Stat Bars: HP, MP, XP
        sy = DrawBar(dc, sx, sy, sw, "HP", $"{eng.Hp}/{eng.MaxHp}", (float)eng.Hp / Math.Max(1, eng.MaxHp), p.HpBar);
        sy = DrawBar(dc, sx, sy, sw, "MP", $"{eng.Mp}/{eng.MaxMp}", (float)eng.Mp / Math.Max(1, eng.MaxMp), p.MpBar);
        sy = DrawBar(dc, sx, sy, sw, "XP", $"{eng.Xp}/{eng.NextXp}", (float)eng.Xp / Math.Max(1, eng.NextXp), p.XpBar);

        // Quick metrics row (ATK, GOLD, KO)
        sy += 4;
        int mw = (sw - 12) / 3;
        DrawMiniMetric(dc, sx, sy, mw, "ATK", eng.Atk.ToString(), p.Ink);
        DrawMiniMetric(dc, sx + mw + 6, sy, mw, I18n.T("EMAS", "GOLD"), eng.Gold.ToString(), p.Gold);
        DrawMiniMetric(dc, sx + (mw + 6) * 2, sy, mw, "KO", $"{eng.Defeated}/{eng.Enemies.Count}", p.Crystal);
        sy += 48;

        // Skills Row
        Txt.Draw(dc, sx, sy, I18n.T("JURUS & KENDALI", "SKILLS & CONTROLS"), p.Ink3, 10, Txt.Bold);
        sy += 18;
        int bw = (sw - 8) / 3;
        DrawActionBtn(dc, 20, sx, sy, bw, 32, I18n.T("Pedang", "Slash"), true, "slash");
        DrawActionBtn(dc, 21, sx + bw + 4, sy, bw, 32, I18n.T("Bola Api", "Fireball"), false, "fire");
        DrawActionBtn(dc, 22, sx + (bw + 4) * 2, sy, bw, 32, I18n.T("Pulih", "Heal"), false, "heal");
        sy += 40;

        // Tactile D-Pad
        int dBtn = 38;
        int dCx = sx + sw / 2 - dBtn / 2;
        DrawActionBtn(dc, 30, dCx, sy, dBtn, 28, "N", false, "up");
        DrawActionBtn(dc, 31, dCx - dBtn - 6, sy + 32, dBtn, 28, "W", false, "left");
        DrawActionBtn(dc, 32, dCx, sy + 32, dBtn, 28, "S", false, "down");
        DrawActionBtn(dc, 33, dCx + dBtn + 6, sy + 32, dBtn, 28, "E", false, "right");
        sy += 70;

        // Adventure Log Card
        dc.Line(sx, sy, sx + sw, sy, p.LineSoft);
        sy += 8;
        Txt.Draw(dc, sx, sy, I18n.T("CATATAN PETUALANGAN", "QUEST LOG"), p.Ink3, 10, Txt.Bold);
        sy += 18;
        int logH = Math.Max(60, side.Bottom - sy - 12);
        var logRect = new Rect(sx, sy, sw, logH);
        dc.FillRoundRect(logRect, 8, p.Surface);
        dc.StrokeRoundRect(logRect, 8, p.LineSoft, 1);

        int ly = logRect.Y + 8;
        for (int i = Math.Max(0, eng.Log.Count - 4); i < eng.Log.Count; i++)
        {
            string line = eng.Log[i];
            foreach (var part in Wrap(line, sw - 16, 11))
            {
                if (ly + 14 > logRect.Bottom - 4) break;
                Txt.Draw(dc, logRect.X + 8, ly, part, i == eng.Log.Count - 1 ? p.Ink : p.Ink2, 11);
                ly += 15;
            }
            ly += 3;
        }
    }

    private int DrawBar(DrawingContext dc, int x, int y, int w, string label, string val, float pct, int fill)
    {
        var p = _app.P;
        Txt.Draw(dc, x, y, label, p.Ink2, 11, Txt.Bold);
        Txt.DrawRight(dc, x + w, y, val, p.Ink, 11, Txt.Mono);
        var r = new Rect(x, y + 15, w, 9);
        dc.FillRoundRect(r, 4, p.Surface);
        int fw = Math.Max(4, (int)(w * Math.Clamp(pct, 0f, 1f)));
        if (pct > 0f) dc.FillRoundRect(new Rect(r.X, r.Y, fw, r.Height), 4, fill);
        return y + 30;
    }

    private void DrawMiniMetric(DrawingContext dc, int x, int y, int w, string label, string val, int valColor)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, 40);
        dc.FillRoundRect(r, 8, p.Surface);
        dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, new Rect(x, y + 4, w, 14), label, p.Ink3, 9, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(x, y + 18, w, 18), val, valColor, 13, Txt.Bold);
    }

    private void DrawActionBtn(DrawingContext dc, int id, int x, int y, int w, int h, string label, bool primary, string arg)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 8, primary ? p.Accent : (hov ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, primary ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
    }

    private int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return rightX - w - 5;
    }

    private static List<string> Wrap(string text, int maxW, int px)
    {
        var res = new List<string>();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string cur = "";
        foreach (var w in words)
        {
            string next = cur.Length == 0 ? w : cur + " " + w;
            if (Txt.Width(next, px) > maxW && cur.Length > 0)
            {
                res.Add(cur);
                cur = w;
            }
            else cur = next;
        }
        if (cur.Length > 0) res.Add(cur);
        return res;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Keys.Up || e.Key == 'w' || e.Key == 'W') _app.Engine.Move(Dir.Up);
        else if (e.Key == Keys.Down || e.Key == 's' || e.Key == 'S') _app.Engine.Move(Dir.Down);
        else if (e.Key == Keys.Left || e.Key == 'a' || e.Key == 'A') _app.Engine.Move(Dir.Left);
        else if (e.Key == Keys.Right || e.Key == 'd' || e.Key == 'D') _app.Engine.Move(Dir.Right);
        else if (e.Key == ' ') _app.Engine.SwordSlash();
        else if (e.Key == 'f' || e.Key == 'F') _app.Engine.CastFireball();
        else if (e.Key == 'h' || e.Key == 'H') _app.Engine.CastHeal();
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int h = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { h = _hits[i].Id; break; }
        if (h != _hoverId) { _hoverId = h; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].R.Contains(e.X, e.Y))
            {
                HandleAction(_hits[i].Arg);
                e.Handled = true;
                return;
            }
        }
    }

    private void HandleAction(string arg)
    {
        switch (arg)
        {
            case "theme": _app.ToggleTheme(); break;
            case "lang": I18n.Toggle(); break;
            case "reset": _app.Engine.Reset(); break;
            case "demo": _app.Engine.LoadDemoQuest(); break;
            case "up": _app.Engine.Move(Dir.Up); break;
            case "down": _app.Engine.Move(Dir.Down); break;
            case "left": _app.Engine.Move(Dir.Left); break;
            case "right": _app.Engine.Move(Dir.Right); break;
            case "slash": _app.Engine.SwordSlash(); break;
            case "fire": _app.Engine.CastFireball(); break;
            case "heal": _app.Engine.CastHeal(); break;
        }
        InvalidateVisual();
    }
}
