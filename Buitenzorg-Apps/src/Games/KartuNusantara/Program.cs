using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using Buitenzorg.App;
using Buitenzorg.Maps;
using Buitenzorg.UI;
using Color = System.Drawing.Color;

namespace KartuNusantara;

public record MythCard(string Id, string NameId, string NameEn, int Cost, int Damage, int Shield, int Heal, string Kind, int ColorHex);
public record BossEnemy(string NameId, string NameEn, int MaxHp, int BaseAtk, int ColorHex);

public sealed class CardEngine
{
    public static readonly MythCard[] DeckCatalog =
    [
        new("C1", "Sabetan Garuda",    "Garuda Strike",    2, 18, 0,  0, "ATK", 0xEF4444),
        new("C2", "Tameng Majapahit",  "Majapahit Shield", 1,  0, 14, 0, "DEF", 0x38BDF8),
        new("C3", "Keris Emas",        "Golden Keris",     1, 10, 4,  0, "HYB", 0xF59E0B),
        new("C4", "Badai Krakatau",    "Krakatau Storm",   3, 28, 0,  0, "ULT", 0xF97316),
        new("C5", "Embun Rinjani",     "Rinjani Dew",      1,  0, 6, 12, "HEL", 0x10B981),
        new("C6", "Auman Siliwangi",   "Siliwangi Roar",   2, 14, 10, 0, "HYB", 0xA855F7),
        new("C7", "Bisa Komodo",       "Komodo Venom",     2, 16, 0,  4, "ATK", 0x22C55E),
        new("C8", "Naga Jawa",         "Javanese Dragon",  3, 24, 12, 0, "ULT", 0xEC4899),
    ];

    public static readonly BossEnemy[] Bosses =
    [
        new("Raksasa Merapi",    "Merapi Giant",     75,  13, 0xEF4444),
        new("Penjaga Candi",     "Temple Warden",    105, 16, 0x8B5CF6),
        new("Raja Samudra",      "Abyssal Sovereign",140, 20, 0x0EA5E9),
    ];

    public int PlayerHp { get; private set; } = 80;
    public int PlayerMaxHp { get; } = 80;
    public int PlayerShield { get; private set; } = 8;
    public int Mana { get; private set; } = 4;
    public int MaxMana { get; private set; } = 4;
    public int StageIdx { get; private set; }
    public int EnemyHp { get; private set; }
    public int EnemyIntentAtk { get; private set; }
    public int Turn { get; private set; } = 1;
    public int Score { get; private set; }
    public bool Victory { get; private set; }
    public bool Defeat { get; private set; }
    public string LastLogId { get; private set; } = "Duel dimulai! Pilih kartu dari tangan untuk menyerang atau bertahan.";
    public string LastLogEn { get; private set; } = "Duel started! Play cards from your hand to strike or shield.";
    public List<MythCard> Hand { get; } = new();
    public int StateVersion { get; private set; } = 1;
    readonly Random _rng = new(404);

    public BossEnemy CurrentBoss => Bosses[Math.Clamp(StageIdx, 0, Bosses.Length - 1)];

    public CardEngine() { StartNewGame(); }

    public void StartNewGame()
    {
        PlayerHp = PlayerMaxHp; PlayerShield = 8; Mana = MaxMana = 4;
        StageIdx = 0; Turn = 1; Score = 0; Victory = Defeat = false;
        LoadStage(0);
    }

    void LoadStage(int idx)
    {
        StageIdx = idx;
        EnemyHp = CurrentBoss.MaxHp;
        EnemyIntentAtk = CurrentBoss.BaseAtk;
        DrawFreshHand();
        StateVersion++;
    }

    public void DrawFreshHand()
    {
        Hand.Clear();
        var pool = DeckCatalog.OrderBy(_ => _rng.Next()).Take(4).ToList();
        Hand.AddRange(pool);
        StateVersion++;
    }

    public bool PlayCard(int handIdx)
    {
        if (Victory || Defeat || handIdx < 0 || handIdx >= Hand.Count) return false;
        var card = Hand[handIdx];
        if (card.Cost > Mana) return false;

        Mana -= card.Cost;
        Hand.RemoveAt(handIdx);
        if (card.Damage > 0)
        {
            EnemyHp = Math.Max(0, EnemyHp - card.Damage);
            Score += card.Damage * 15;
        }
        if (card.Shield > 0) PlayerShield += card.Shield;
        if (card.Heal > 0) PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + card.Heal);

        LastLogId = $"{card.NameId}: -{card.Damage} HP musuh, +{card.Shield} perisai, +{card.Heal} pulih!";
        LastLogEn = $"{card.NameEn}: -{card.Damage} enemy HP, +{card.Shield} shield, +{card.Heal} heal!";

        if (EnemyHp <= 0)
        {
            Score += 450;
            if (StageIdx + 1 < Bosses.Length)
            {
                PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + 20);
                MaxMana = Math.Min(6, MaxMana + 1);
                Mana = MaxMana;
                LoadStage(StageIdx + 1);
                LastLogId = $"Bos kalah! Lanjut Tahap {StageIdx + 1}: {CurrentBoss.NameId} (+20 HP)!";
                LastLogEn = $"Boss defeated! Advancing to Stage {StageIdx + 1}: {CurrentBoss.NameEn} (+20 HP)!";
            }
            else
            {
                Victory = true;
                LastLogId = "KEMENANGAN NUSANTARA! Semua Bos Mitologi ditaklukkan!";
                LastLogEn = "NUSANTARA VICTORY! All Mythic Bosses defeated!";
            }
        }
        StateVersion++;
        return true;
    }

    public void EndTurn()
    {
        if (Victory || Defeat) return;
        int incoming = EnemyIntentAtk;
        int blocked = Math.Min(PlayerShield, incoming);
        int dmg = incoming - blocked;
        PlayerShield = Math.Max(0, PlayerShield - incoming);
        PlayerHp = Math.Max(0, PlayerHp - dmg);
        if (PlayerHp <= 0)
        {
            Defeat = true;
            LastLogId = "Pendekar gugur! Tekan Duel Baru untuk mencoba taktik lain.";
            LastLogEn = "Hero fell! Press New Duel to try another deck strategy.";
        }
        else
        {
            Turn++;
            MaxMana = Math.Min(6, 4 + (Turn - 1) / 3);
            Mana = MaxMana;
            EnemyIntentAtk = CurrentBoss.BaseAtk + (Turn % 3 == 0 ? 6 : 0);
            DrawFreshHand();
            LastLogId = $"Giliran {Turn}: Ditahan {blocked}, kena {dmg} dmg. Musuh bersiap menyerang {EnemyIntentAtk}!";
            LastLogEn = $"Turn {Turn}: Blocked {blocked}, took {dmg} dmg. Boss intends {EnemyIntentAtk} ATK!";
        }
        StateVersion++;
    }
}

public static class CardArt
{
    static Color Rgb(int hex, int a = 255) => Color.FromArgb(a, (hex >> 16) & 255, (hex >> 8) & 255, hex & 255);

    public static System.Drawing.Bitmap RenderArena(CardEngine eng, int w, int h, bool en)
    {
        w = Math.Max(420, w); h = Math.Max(280, h);
        var bmp = new System.Drawing.Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (!MapBackdrop.DrawInto(bmp, g, typeof(CardArt).Assembly, "arena_bg.jpg", 0, 0, w, h))
            g.Clear(Color.FromArgb(14, 18, 28));
        using (var veil = new SolidBrush(Color.FromArgb(88, 6, 10, 18)))
            g.FillRectangle(veil, 0, 0, w, h);

        using var fH = new Font("DejaVu Sans", 11.5f, FontStyle.Bold);
        using var fM = new Font("DejaVu Sans Mono", 9.5f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans", 8.5f, FontStyle.Bold);
        using var wBr = new SolidBrush(Color.FromArgb(245, 248, 255));
        using var gBr = new SolidBrush(Color.FromArgb(250, 204, 21));

        // Left: Hero Medallion & HP/Shield Bars
        int hx = 104, hy = (int)(h * 0.44f);
        using (var hGlow = new SolidBrush(Color.FromArgb(95, 16, 185, 129))) g.FillEllipse(hGlow, hx - 58, hy - 58, 116, 116);
        using (var hCore = new SolidBrush(Color.FromArgb(220, 12, 34, 30))) g.FillEllipse(hCore, hx - 46, hy - 46, 92, 92);
        using (var hRim = new Pen(Color.FromArgb(16, 185, 129), 3.5f)) g.DrawEllipse(hRim, hx - 46, hy - 46, 92, 92);
        g.DrawString("GARUDA", fM, gBr, hx - 28, hy - 12);
        g.DrawString($"🛡 {eng.PlayerShield}", fM, new SolidBrush(Color.FromArgb(56, 189, 248)), hx - 24, hy + 8);
        DrawHpBar(g, hx - 68, hy + 56, 136, 14, eng.PlayerHp, eng.PlayerMaxHp, Color.FromArgb(16, 185, 129), $"HP {eng.PlayerHp}/{eng.PlayerMaxHp}", fS);

        // Right: Mythic Boss Medallion + Telegraphed Intent
        var boss = eng.CurrentBoss;
        int bx = w - 118, by = (int)(h * 0.44f);
        using (var bGlow = new SolidBrush(Rgb(boss.ColorHex, 95))) g.FillEllipse(bGlow, bx - 64, by - 64, 128, 128);
        using (var bCore = new SolidBrush(Color.FromArgb(225, 34, 12, 18))) g.FillEllipse(bCore, bx - 50, by - 50, 100, 100);
        using (var bRim = new Pen(Rgb(boss.ColorHex), 3.5f)) g.DrawEllipse(bRim, bx - 50, by - 50, 100, 100);
        string bName = en ? boss.NameEn : boss.NameId;
        var bsz = g.MeasureString(bName, fS);
        g.DrawString(bName, fS, wBr, bx - bsz.Width / 2f, by - 16);
        g.DrawString($"STAGE {eng.StageIdx + 1}/3", fS, gBr, bx - 32, by + 4);
        DrawHpBar(g, bx - 72, by + 56, 144, 14, eng.EnemyHp, boss.MaxHp, Rgb(boss.ColorHex), $"BOSS {eng.EnemyHp}/{boss.MaxHp}", fS);

        // Telegraphed Intent Badge above Boss
        using (var iBg = new SolidBrush(Color.FromArgb(225, 127, 29, 29))) g.FillRectangle(iBg, bx - 64, by - 92, 128, 24);
        using (var iBd = new Pen(Color.FromArgb(248, 113, 113), 1.6f)) g.DrawRectangle(iBd, bx - 64, by - 92, 128, 24);
        g.DrawString(en ? $"INTENT: {eng.EnemyIntentAtk} ATK" : $"NIAT: {eng.EnemyIntentAtk} SRG", fS, wBr, bx - 52, by - 87);

        // Center VS Crest & Mana Crystals
        using (var vsBg = new SolidBrush(Color.FromArgb(190, 10, 16, 28))) g.FillEllipse(vsBg, w / 2 - 34, hy - 34, 68, 68);
        using (var vsBd = new Pen(Color.FromArgb(250, 204, 21), 2.5f)) g.DrawEllipse(vsBd, w / 2 - 34, hy - 34, 68, 68);
        g.DrawString("VS", fH, gBr, w / 2 - 14, hy - 10);

        // Top Arena HUD Banner
        using (var hud = new SolidBrush(Color.FromArgb(210, 8, 12, 22))) g.FillRectangle(hud, 0, 0, w, 32);
        g.DrawString($"KARTU NUSANTARA · {(en ? "TURN" : "GILIRAN")} {eng.Turn} · {(en ? "SCORE" : "SKOR")} {eng.Score}", fM, gBr, 12, 8);
        string manaTxt = $"MANA: {eng.Mana}/{eng.MaxMana}";
        var msz = g.MeasureString(manaTxt, fM);
        g.DrawString(manaTxt, fM, new SolidBrush(Color.FromArgb(56, 189, 248)), w - msz.Width - 14, 8);

        // Bottom Status Banner
        using (var logBg = new SolidBrush(Color.FromArgb(215, 8, 14, 24))) g.FillRectangle(logBg, 0, h - 30, w, 30);
        g.DrawString(en ? eng.LastLogEn : eng.LastLogId, fS, wBr, 12, h - 22);
        return bmp;
    }

    static void DrawHpBar(Graphics g, float x, float y, float w, float h, int cur, int max, Color col, string lbl, Font f)
    {
        using var bg = new SolidBrush(Color.FromArgb(220, 15, 23, 42));
        using var fg = new SolidBrush(col);
        using var bd = new Pen(Color.FromArgb(180, 255, 255, 255), 1.2f);
        g.FillRectangle(bg, x, y, w, h);
        g.FillRectangle(fg, x + 1, y + 1, (w - 2) * Math.Clamp(cur / (float)Math.Max(1, max), 0f, 1f), h - 2);
        g.DrawRectangle(bd, x, y, w, h);
        g.DrawString(lbl, f, Brushes.White, x + 6, y + 1);
    }
}

public sealed class CardView : Control
{
    readonly CardEngine _eng = new();
    readonly List<(Rect R, Action Act)> _hits = new();
    System.Drawing.Bitmap? _arenaBmp;
    int[]? _arenaRgb;
    int _aw, _ah, _ver = -1;
    bool _en, _dark = true;
    public bool Dark { get => _dark; set { _dark = value; InvalidateVisual(); } }
    public bool En { get => _en; set { _en = value; InvalidateVisual(); } }
    public CardEngine Engine => _eng;

    public CardView(bool dark, bool en) { _dark = dark; _en = en; Focusable = true; }
    string T(string id, string en) => _en ? en : id;

    void Btn(DrawingContext dc, Rect r, string txt, Action act, bool active = false, int? bgHex = null)
    {
        int bg = bgHex ?? (active ? 0x10B981 : (_dark ? 0x182538 : 0xE2E8F0));
        int fg = (bgHex.HasValue || active) ? 0xFFFFFF : (_dark ? 0xF1F5F9 : 0x0F172A);
        dc.FillRoundRect(r, 8, bg);
        dc.TextIn(r.X + Math.Max(8, (r.Width - Fonts.MeasureIn(Fonts.UiFont + 1, 12, txt)) / 2), r.Y + (r.Height - 16) / 2, txt, fg, Fonts.UiFont + 1, 12);
        _hits.Add((r, act));
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        int W = Bounds.Width, H = Bounds.Height;
        int bg = _dark ? 0x090F1A : 0xF1F5F9;
        int panel = _dark ? 0x101A2B : 0xFFFFFF;
        int ink = _dark ? 0xF1F5F9 : 0x0F172A;
        int sub = _dark ? 0x94A3B8 : 0x475569;
        dc.FillRect(Bounds, bg);

        // Top Bar
        dc.FillRect(new Rect(0, 0, W, 52), panel);
        dc.FillRoundRect(new Rect(14, 10, 32, 32), 8, 0xF59E0B);
        dc.TextIn(21, 18, "KN", 0x090F1A, Fonts.UiFont + 1, 13);
        dc.TextIn(54, 10, "KartuNusantara", ink, Fonts.UiFont + 1, 16);
        dc.TextIn(54, 30, T("Duel Kartu Mitologi Nusantara · 3 Bos", "Nusantara Mythic Card Duel · 3 Bosses"), sub, Fonts.UiFont, 11);

        Btn(dc, new Rect(W - 340, 11, 118, 30), T("Akhiri Giliran", "End Turn"), () => { _eng.EndTurn(); InvalidateVisual(); }, true);
        Btn(dc, new Rect(W - 214, 11, 92, 30), T("Duel Baru", "New Duel"), () => { _eng.StartNewGame(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 114, 11, 44, 30), _en ? "EN" : "ID", () => { _en = !_en; InvalidateVisual(); });
        Btn(dc, new Rect(W - 64, 11, 52, 30), _dark ? "☀" : "☾", () => { _dark = !_dark; InvalidateVisual(); });

        // Top Arena Viewport (painted GPT Image Flare arena)
        int arenaH = Math.Max(240, H - 246);
        int arenaW = W - 28;
        if (_arenaRgb == null || _ver != _eng.StateVersion || _aw != arenaW || _ah != arenaH)
        {
            _arenaBmp?.Dispose();
            _arenaBmp = CardArt.RenderArena(_eng, arenaW, arenaH, _en);
            _arenaRgb = Pictures2D.ToRgb(_arenaBmp, out _aw, out _ah);
            _ver = _eng.StateVersion;
        }
        dc.Blit(14, 62, _aw, _ah, _arenaRgb!);

        // Bottom Hand of Cards Tray
        int trayY = 62 + arenaH + 10;
        dc.FillRoundRect(new Rect(14, trayY, W - 28, H - trayY - 12), 10, panel);
        dc.TextIn(26, trayY + 8, T($"TANGAN KARTU ({_eng.Hand.Count}) — Klik kartu untuk memainkan (Mana: {_eng.Mana}/{_eng.MaxMana}):",
                                   $"CARD HAND ({_eng.Hand.Count}) — Click a card to cast (Mana: {_eng.Mana}/{_eng.MaxMana}):"), 0xF59E0B, Fonts.UiFont + 1, 12);

        int cardW = Math.Min(215, (W - 68) / 4);
        int cardH = Math.Max(118, H - trayY - 46);
        for (int i = 0; i < _eng.Hand.Count; i++)
        {
            int idx = i;
            var card = _eng.Hand[i];
            int cx = 26 + i * (cardW + 12);
            int cy = trayY + 30;
            bool playable = card.Cost <= _eng.Mana && !_eng.Victory && !_eng.Defeat;
            var cr = new Rect(cx, cy, cardW, cardH);
            dc.FillRoundRect(cr, 10, _dark ? 0x16243A : 0xF8FAFC);
            dc.StrokeRoundRect(cr, 10, playable ? card.ColorHex : 0x475569, playable ? 2 : 1);
            dc.FillRoundRect(new Rect(cx + 8, cy + 8, 30, 24), 6, playable ? 0x0EA5E9 : 0x475569);
            dc.TextIn(cx + 18, cy + 12, $"{card.Cost}", 0xFFFFFF, Fonts.UiFont + 1, 12);
            dc.FillRoundRect(new Rect(cx + cardW - 50, cy + 8, 42, 24), 6, card.ColorHex);
            dc.TextIn(cx + cardW - 43, cy + 13, card.Kind, 0xFFFFFF, Fonts.UiFont + 1, 10);

            dc.TextIn(cx + 10, cy + 40, T(card.NameId, card.NameEn), ink, Fonts.UiFont + 1, 13);
            string stats = (card.Damage > 0 ? $"ATK {card.Damage}  " : "") + (card.Shield > 0 ? $"DEF +{card.Shield}  " : "") + (card.Heal > 0 ? $"HP +{card.Heal}" : "");
            dc.TextIn(cx + 10, cy + 62, stats, card.ColorHex, Fonts.MonoFont, 12);
            Btn(dc, new Rect(cx + 10, cy + cardH - 34, cardW - 20, 26), playable ? T("Mainkan Kartu", "Cast Card") : T("Mana Kurang", "Low Mana"), () =>
            {
                _eng.PlayCard(idx);
                InvalidateVisual();
            }, playable);
        }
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
            var eng = new CardEngine();
            Check(eng.Hand.Count == 4 && eng.Mana == 4, "initial 4-card hand & mana");
            int hp0 = eng.EnemyHp;
            bool played = false;
            for (int i = 0; i < eng.Hand.Count; i++) if (eng.PlayCard(i)) { played = true; break; }
            Check(played && (eng.EnemyHp < hp0 || eng.PlayerShield > 8), "card play mutates arena state");
            eng.EndTurn();
            Check(eng.Turn == 2 && eng.Hand.Count == 4, "end turn resolves enemy intent & redraws");
            using var bmp = CardArt.RenderArena(eng, 680, 360, false);
            Check(bmp.Width == 680 && bmp.Height == 360, "painted arena render");
            var view = new CardView(true, false);
            var w = new Buitenzorg.UI.Window("KartuNusantara", 1020, 620, true) { Content = view };
            w.UpdateLayout(); w.RenderFrame();
            Check(w.LastFrameOps > 25, "headless UI render");
            Console.WriteLine($"KartuNusantara: {ok} checks, {fail} failed");
            if (fail == 0) Console.WriteLine("MILESTONE: KARTUNUSANTARA OK");
            return fail == 0 ? 0 : 1;
        }
        bool dark = !args.Contains("light") && !(Array.IndexOf(args, "--theme") is int ti && ti + 1 < args.Length && args[ti + 1] == "light");
        bool en = args.Contains("en") || (Array.IndexOf(args, "--lang") is int li && li + 1 < args.Length && args[li + 1] == "en");
        var v = new CardView(dark, en);
        if (args.Contains("--demo")) { v.Engine.PlayCard(0); }
        var win = new Buitenzorg.UI.Window("KartuNusantara — Buitenzorg OS", 1020, 620, false) { Content = v };
        win.UpdateLayout(); win.RenderFrame();
        Console.WriteLine("KARTUNUSANTARA: FRAME READY");
        app.Run(win);
        return 0;
    }
}
