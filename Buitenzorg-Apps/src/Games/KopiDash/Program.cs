using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using Buitenzorg.App;
using Buitenzorg.Maps;
using Buitenzorg.UI;
using Color = System.Drawing.Color;

namespace KopiDash;

public record DrinkRecipe(string NameId, string NameEn, string[] Steps, int PriceRp, int ColorHex);
public sealed class CustomerOrder
{
    public string GuestName { get; set; } = "";
    public DrinkRecipe Drink { get; set; } = null!;
    public int PatiencePct { get; set; } = 85;
}

public sealed class BaristaEngine
{
    public static readonly DrinkRecipe[] Menu =
    [
        new("Es Kopi Susu Aren", "Iced Palm Sugar Latte", ["Espresso", "Susu", "Aren", "Es"],     26000, 0xD97706),
        new("Kopi Tubruk Gayo",  "Gayo Black Coffee",     ["Espresso", "Aren"],                    18000, 0x78350F),
        new("Es Matcha Latte",   "Iced Matcha Latte",     ["Matcha", "Susu", "Es"],                28000, 0x10B981),
        new("Caffe Latte Panas", "Hot Caffe Latte",       ["Espresso", "Susu"],                    24000, 0xF59E0B),
        new("Es Americano",      "Iced Americano",        ["Espresso", "Es"],                      20000, 0x38BDF8),
    ];

    static readonly string[] Guests = ["Rani", "Budi", "Sari", "Dimas", "Nadia", "Fajar", "Putri", "Reza"];

    public List<CustomerOrder> Queue { get; } = new();
    public List<string> CupIngredients { get; } = new();
    public int RevenueRp { get; private set; }
    public int ServedCount { get; private set; }
    public int Streak { get; private set; }
    public int SecondsLeft { get; private set; } = 90;
    public string StatusId { get; private set; } = "Racik bahan sesuai pesanan pelanggan lalu klik SAJIKAN!";
    public string StatusEn { get; private set; } = "Craft ingredients matching a customer order then click SERVE!";
    public int StateVersion { get; private set; } = 1;
    readonly Random _rng = new(99);

    public BaristaEngine() { Reset(); }

    public void Reset()
    {
        Queue.Clear(); CupIngredients.Clear();
        RevenueRp = 0; ServedCount = 0; Streak = 0; SecondsLeft = 90;
        for (int i = 0; i < 3; i++) SpawnCustomer();
        StateVersion++;
    }

    public void LoadDemoRush()
    {
        Reset();
        RevenueRp = 148000; ServedCount = 6; Streak = 4; SecondsLeft = 64;
        CupIngredients.Clear();
        CupIngredients.Add("Espresso"); CupIngredients.Add("Susu");
        StatusId = "KOMBO 4×! Tambahkan Gula Aren & Es lalu Sajikan ke Rani!";
        StatusEn = "4× STREAK! Add Palm Sugar & Ice then Serve to Rani!";
        StateVersion++;
    }

    void SpawnCustomer()
    {
        var d = Menu[_rng.Next(Menu.Length)];
        string g = Guests[_rng.Next(Guests.Length)];
        Queue.Add(new CustomerOrder { GuestName = g, Drink = d, PatiencePct = _rng.Next(68, 98) });
    }

    public void AddIngredient(string ing)
    {
        if (CupIngredients.Count >= 5) return;
        CupIngredients.Add(ing);
        StatusId = "Gelas berisi: " + string.Join(" + ", CupIngredients);
        StatusEn = "Cup contains: " + string.Join(" + ", CupIngredients);
        StateVersion++;
    }

    public void TrashCup()
    {
        CupIngredients.Clear();
        StatusId = "Gelas dikosongkan. Siap meracik baru!";
        StatusEn = "Cup cleared. Ready to craft!";
        StateVersion++;
    }

    public bool ServeCup()
    {
        var sortedCup = CupIngredients.OrderBy(x => x).ToArray();
        for (int i = 0; i < Queue.Count; i++)
        {
            var req = Queue[i].Drink.Steps.OrderBy(x => x).ToArray();
            if (sortedCup.SequenceEqual(req))
            {
                Streak++;
                ServedCount++;
                int tip = Streak * 2000;
                int earned = Queue[i].Drink.PriceRp + tip;
                RevenueRp += earned;
                SecondsLeft = Math.Max(5, SecondsLeft - 3);
                string gName = Queue[i].GuestName;
                string dName = Queue[i].Drink.NameId;
                Queue.RemoveAt(i);
                SpawnCustomer();
                CupIngredients.Clear();
                StatusId = $"☕ Disajikan ke {gName} ({dName})! +Rp {earned:N0} (Streak {Streak}×)";
                StatusEn = $"☕ Served to {gName}! +Rp {earned:N0} ({Streak}× Streak!)";
                StateVersion++;
                return true;
            }
        }
        Streak = 0;
        CupIngredients.Clear();
        StatusId = "Resep tidak cocok dengan antrean pelanggan! Streak reset.";
        StatusEn = "Recipe didn't match any order! Streak reset.";
        StateVersion++;
        return false;
    }

    public static string FormatRp(int v) => "Rp " + v.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
}

public static class CafeArt
{
    static Color Rgb(int hex, int a = 255) => Color.FromArgb(a, (hex >> 16) & 255, (hex >> 8) & 255, hex & 255);

    public static System.Drawing.Bitmap RenderCounter(BaristaEngine eng, int w, int h, bool en)
    {
        w = Math.Max(420, w); h = Math.Max(260, h);
        var bmp = new System.Drawing.Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (!MapBackdrop.DrawInto(bmp, g, typeof(CafeArt).Assembly, "cafe_bg.jpg", 0, 0, w, h))
            g.Clear(Color.FromArgb(32, 22, 16));
        using (var veil = new SolidBrush(Color.FromArgb(72, 16, 10, 6)))
            g.FillRectangle(veil, 0, 0, w, h);

        using var fH = new Font("DejaVu Sans", 10f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);

        // 3 Customer Order Cards floating above the Espresso Bar
        int cw = Math.Min(210, (w - 48) / 3);
        for (int i = 0; i < eng.Queue.Count && i < 3; i++)
        {
            var ord = eng.Queue[i];
            int cx = 16 + i * (cw + 12), cy = 44;
            using (var cbg = new SolidBrush(Color.FromArgb(228, 20, 14, 10))) g.FillRectangle(cbg, cx, cy, cw, 118);
            using (var cbd = new Pen(Rgb(ord.Drink.ColorHex), 2.2f)) g.DrawRectangle(cbd, cx, cy, cw, 118);
            g.DrawString($"👤 {ord.GuestName}  ·  {BaristaEngine.FormatRp(ord.Drink.PriceRp)}", fS, new SolidBrush(Color.FromArgb(250, 204, 21)), cx + 8, cy + 8);
            g.DrawString(en ? ord.Drink.NameEn : ord.Drink.NameId, fH, Brushes.White, cx + 8, cy + 28);
            g.DrawString(string.Join(" + ", ord.Drink.Steps), fS, new SolidBrush(Color.FromArgb(148, 226, 213)), cx + 8, cy + 52);

            // Patience Bar
            g.DrawString(en ? $"Patience {ord.PatiencePct}%" : $"Sabar {ord.PatiencePct}%", fS, Brushes.LightGray, cx + 8, cy + 78);
            using (var trk = new SolidBrush(Color.FromArgb(55, 42, 34))) g.FillRectangle(trk, cx + 8, cy + 96, cw - 16, 10);
            Color pCol = ord.PatiencePct > 55 ? Color.FromArgb(16, 185, 129) : Color.FromArgb(245, 158, 11);
            using (var pf = new SolidBrush(pCol)) g.FillRectangle(pf, cx + 8, cy + 96, (cw - 16) * ord.PatiencePct / 100, 10);
        }

        // Foreground Live Crafted Layered Glass Preview on Counter
        int gx = w / 2 - 48, gy = h - 134, gw = 96, gh = 92;
        using (var cBg = new SolidBrush(Color.FromArgb(215, 14, 10, 8))) g.FillRectangle(cBg, gx - 96, gy - 8, 288, 106);
        using (var cBd = new Pen(Color.FromArgb(245, 158, 11), 2f)) g.DrawRectangle(cBd, gx - 96, gy - 8, 288, 106);
        g.DrawString(en ? "ACTIVE CUP:" : "GELAS AKTIF:", fS, new SolidBrush(Color.FromArgb(250, 204, 21)), gx - 86, gy + 4);

        // Glass outline + layered ingredient liquid fills!
        using (var glassBg = new SolidBrush(Color.FromArgb(42, 255, 255, 255))) g.FillRectangle(glassBg, gx + 10, gy + 8, 68, 76);
        for (int k = 0; k < eng.CupIngredients.Count; k++)
        {
            Color lCol = eng.CupIngredients[k] switch
            {
                "Espresso" => Color.FromArgb(92, 46, 22),
                "Susu"     => Color.FromArgb(248, 244, 232),
                "Aren"     => Color.FromArgb(196, 112, 24),
                "Matcha"   => Color.FromArgb(34, 168, 92),
                _          => Color.FromArgb(148, 224, 255),
            };
            int lh = 16;
            using var lBr = new SolidBrush(lCol);
            g.FillRectangle(lBr, gx + 12, gy + 82 - (k + 1) * lh, 64, lh - 1);
        }
        using (var glPen = new Pen(Color.White, 2.2f)) g.DrawRectangle(glPen, gx + 10, gy + 8, 68, 76);
        for (int k = 0; k < eng.CupIngredients.Count; k++)
            g.DrawString($"• {eng.CupIngredients[k]}", fS, Brushes.White, gx + 90, gy + 8 + k * 17);

        // Top & Bottom HUD
        using (var hud = new SolidBrush(Color.FromArgb(218, 14, 9, 6)))
        {
            g.FillRectangle(hud, 0, 0, w, 32);
            g.FillRectangle(hud, 0, h - 28, w, 28);
        }
        g.DrawString($"KOPI DASH BOGOR · {BaristaEngine.FormatRp(eng.RevenueRp)} · STREAK {eng.Streak}× · {eng.SecondsLeft}s", fS, new SolidBrush(Color.FromArgb(250, 204, 21)), 12, 9);
        g.DrawString(en ? eng.StatusEn : eng.StatusId, fS, Brushes.White, 12, h - 21);
        return bmp;
    }
}

public sealed class CafeView : Control
{
    readonly BaristaEngine _eng = new();
    readonly List<(Rect R, Action Act)> _hits = new();
    System.Drawing.Bitmap? _bmp;
    int[]? _rgb;
    int _bw, _bh, _ver = -1;
    bool _dark, _en;
    public BaristaEngine Engine => _eng;

    public CafeView(bool dark, bool en) { _dark = dark; _en = en; Focusable = true; }
    string T(string id, string en) => _en ? en : id;

    void Btn(DrawingContext dc, Rect r, string txt, Action act, bool active = false, int? custom = null)
    {
        int bg = custom ?? (active ? 0xD97706 : (_dark ? 0x241B16 : 0xEFE7DF));
        int fg = (custom.HasValue || active) ? 0xFFFFFF : (_dark ? 0xF8F2EC : 0x271911);
        dc.FillRoundRect(r, 8, bg);
        dc.TextIn(r.X + Math.Max(8, (r.Width - Fonts.MeasureIn(Fonts.UiFont + 1, 12, txt)) / 2), r.Y + (r.Height - 16) / 2, txt, fg, Fonts.UiFont + 1, 12);
        _hits.Add((r, act));
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        int W = Bounds.Width, H = Bounds.Height;
        int bg = _dark ? 0x120D0A : 0xF8F4F0;
        int panel = _dark ? 0x1D1511 : 0xFFFFFF;
        int ink = _dark ? 0xFAF3EC : 0x1F1510;
        int sub = _dark ? 0xB89F8D : 0x6B5446;
        dc.FillRect(Bounds, bg);

        dc.FillRect(new Rect(0, 0, W, 52), panel);
        dc.FillRoundRect(new Rect(14, 10, 32, 32), 8, 0xD97706);
        dc.TextIn(20, 18, "KD", 0xFFFFFF, Fonts.UiFont + 1, 13);
        dc.TextIn(54, 10, "KopiDash", ink, Fonts.UiFont + 1, 16);
        dc.TextIn(54, 30, T("Game Kasual Barista Kopi Nusantara · Bogor", "Nusantara Coffee Barista Casual Dash"), sub, Fonts.UiFont, 11);

        Btn(dc, new Rect(W - 210, 11, 86, 30), T("Shift Baru", "New Shift"), () => { _eng.Reset(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 116, 11, 44, 30), _en ? "EN" : "ID", () => { _en = !_en; InvalidateVisual(); });
        Btn(dc, new Rect(W - 64, 11, 50, 30), _dark ? "☀" : "☾", () => { _dark = !_dark; InvalidateVisual(); });

        int vpH = H - 194, vpW = W - 28;
        if (_rgb == null || _ver != _eng.StateVersion || _bw != vpW || _bh != vpH)
        {
            _bmp?.Dispose();
            _bmp = CafeArt.RenderCounter(_eng, vpW, vpH, _en);
            _rgb = Pictures2D.ToRgb(_bmp, out _bw, out _bh);
            _ver = _eng.StateVersion;
        }
        dc.Blit(14, 62, _bw, _bh, _rgb!);

        // Bottom Barista Crafting Station
        int stY = 62 + vpH + 10;
        dc.FillRoundRect(new Rect(14, stY, W - 28, H - stY - 12), 10, panel);
        dc.TextIn(26, stY + 10, T("STASIUN BARISTA — Tambah Bahan ke Gelas:", "BARISTA STATION — Add Ingredients to Cup:"), 0xF59E0B, Fonts.UiFont + 1, 12);

        (string key, string lbl, int col)[] ings = [
            ("Espresso", "☕ Espresso", 0x78350F),
            ("Susu",     T("🥛 Susu Segar", "🥛 Fresh Milk"), 0x0284C7),
            ("Aren",     T("🍯 Gula Aren", "🍯 Palm Sugar"), 0xD97706),
            ("Matcha",   "🍵 Matcha Uji", 0x059669),
            ("Es",       T("🧊 Es Kristal", "🧊 Ice Cubes"), 0x0EA5E9),
        ];
        int bw = (W - 64 - 40) / 5;
        for (int i = 0; i < ings.Length; i++)
        {
            var ing = ings[i];
            Btn(dc, new Rect(26 + i * (bw + 10), stY + 32, bw, 36), ing.lbl, () => { _eng.AddIngredient(ing.key); InvalidateVisual(); }, false, ing.col);
        }
        Btn(dc, new Rect(26, stY + 76, 360, 34), T("✓ SAJIKAN KE PELANGGAN!", "✓ SERVE TO CUSTOMER!"), () => { _eng.ServeCup(); InvalidateVisual(); }, false, 0x10B981);
        Btn(dc, new Rect(398, stY + 76, 176, 34), T("🗑 Buang Gelas", "🗑 Clear Cup"), () => { _eng.TrashCup(); InvalidateVisual(); }, false, 0xDC2626);
        dc.TextIn(592, stY + 84, $"{T("Terjual", "Served")}: {_eng.ServedCount}  ·  {BaristaEngine.FormatRp(_eng.RevenueRp)}", 0xF59E0B, Fonts.MonoFont, 13);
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
            var eng = new BaristaEngine();
            Check(eng.Queue.Count == 3 && BaristaEngine.Menu.Length == 5, "3 customer orders & 5 Nusantara coffee recipes");
            foreach (string s in eng.Queue[0].Drink.Steps) eng.AddIngredient(s);
            Check(eng.ServeCup() && eng.ServedCount == 1 && eng.RevenueRp > 15000 && eng.Streak == 1, "crafting & serving matching recipe awards Rupiah + streak");
            using var bmp = CafeArt.RenderCounter(eng, 680, 380, false);
            Check(bmp.Width == 680 && bmp.Height == 380, "painted Bogor cafe counter render");
            var tv = new CafeView(true, false);
            var w = new Buitenzorg.UI.Window("KopiDash", 1020, 620, true) { Content = tv };
            w.UpdateLayout(); w.RenderFrame();
            Check(w.LastFrameOps > 25, "headless UI render");
            Console.WriteLine($"KopiDash: {ok} checks, {fail} failed");
            if (fail == 0) Console.WriteLine("MILESTONE: KOPIDASH OK");
            return fail == 0 ? 0 : 1;
        }
        bool dark = !args.Contains("light") && !(Array.IndexOf(args, "--theme") is int ti && ti + 1 < args.Length && args[ti + 1] == "light");
        bool en = args.Contains("en") || (Array.IndexOf(args, "--lang") is int li && li + 1 < args.Length && args[li + 1] == "en");
        var v = new CafeView(dark, en);
        if (args.Contains("--demo")) v.Engine.LoadDemoRush();
        var win = new Buitenzorg.UI.Window("KopiDash — Buitenzorg OS", 1020, 620, false) { Content = v };
        win.UpdateLayout(); win.RenderFrame();
        Console.WriteLine("KOPIDASH: FRAME READY");
        app.Run(win);
        return 0;
    }
}
