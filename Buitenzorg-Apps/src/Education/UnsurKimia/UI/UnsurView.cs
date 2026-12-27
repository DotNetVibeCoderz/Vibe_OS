using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using UnsurKimia.Core;

namespace UnsurKimia.UI;

public enum UnsurTab { Table, Molar }

public sealed class UnsurWorkspace : Control
{
    readonly UnsurApp _app;
    readonly TextBox _formulaBox;
    bool _suppressFormula;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 50;
    const int BottomH = 28;

    public static readonly (string Formula, string NameId, string NameEn)[] FormulaPresets =
    {
        ("H2O",      "Air",           "Water"),
        ("CO2",      "Karbon Dioksida","Carbon Dioxide"),
        ("NaCl",     "Garam Dapur",   "Table Salt"),
        ("C6H12O6",  "Glukosa",       "Glucose"),
        ("H2SO4",    "Asam Sulfat",   "Sulfuric Acid"),
        ("Ca(OH)2",  "Kalsium Hidroksida", "Calcium Hydroxide"),
        ("Fe2(SO4)3","Besi(III) Sulfat", "Iron(III) Sulfate"),
    };

    public UnsurWorkspace(UnsurApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _formulaBox = new TextBox { Padding = new Thickness(9, 4), FontSize = 13 };
        _formulaBox.TextChanged += _ =>
        {
            if (_suppressFormula) return;
            _app.SetFormula(_formulaBox.Text, fromBox: true);
        };
        AddVisualChild(_formulaBox);
        SyncFormulaBox();
    }

    public void SyncFormulaBox()
    {
        _suppressFormula = true;
        _formulaBox.Text = _app.Formula;
        _suppressFormula = false;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        if (_app.Tab != UnsurTab.Molar)
        {
            _formulaBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int x = bounds.X + 30 + 112;
        int y = bounds.Y + TopBarH + 26;
        _formulaBox.Arrange(new Rect(x, y, 250, 32));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        int bw = 114;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "UnsurKimia", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.TabTable, _app.Tab == UnsurTab.Table, "tab:table");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.TabMolar, _app.Tab == UnsurTab.Molar, "tab:molar");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.ExportCsv, false, "export");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        if (_app.Tab == UnsurTab.Table)
            RenderPeriodicView(dc, body, p);
        else
            RenderMolarView(dc, body, p);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.CuratedNote, p.Muted, 11);

        string rightInfo = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"Z={_app.Selected.Z} {_app.Selected.Symbol} ({_app.Selected.Mass:0.###} u) · {_app.Formula}";
        int rw = Txt.Width(rightInfo, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, rightInfo, !string.IsNullOrEmpty(_app.ToastText) ? p.Cyan : p.Muted, 11, Txt.Mono);
    }

    void RenderPeriodicView(DrawingContext dc, Rect body, ChemPalette p)
    {
        int pad = 14;
        int inspW = Math.Clamp(body.Width / 3 - 26, 286, 326);
        var gridCard = new Rect(body.X + pad, body.Y + 12, body.Width - inspW - pad * 3, body.Height - 24);
        var inspCard = new Rect(gridCard.Right + pad, body.Y + 12, inspW, body.Height - 24);

        // ---- LEFT: Periodic Table Card ----
        dc.FillRoundRect(gridCard, 14, p.Surface);
        dc.StrokeRoundRect(gridCard, 14, p.Line, 1);

        // Filter chips strip
        int fx = gridCard.X + 14, fy = gridCard.Y + 12;
        (string Key, string Label)[] filters =
        {
            ("all",        I18n.FilterAll),
            ("nonmetal",   I18n.FilterNonmetal),
            ("alkali",     I18n.FilterAlkali),
            ("transition", I18n.FilterTransition),
            ("halogen",    I18n.FilterHalogen),
            ("noble",      I18n.FilterNoble),
        };
        for (int i = 0; i < filters.Length; i++)
            fx = DrawBtn(dc, 60 + i, fx, fy, 24, filters[i].Label, _app.FilterKey == filters[i].Key, "filter:" + filters[i].Key);

        // Periodic Grid 7 rows x 18 cols
        int gx = gridCard.X + 12, gy = fy + 38;
        int gw = gridCard.Width - 24, gh = gridCard.Bottom - gy - 44;
        int gap = 3;
        int cellW = Math.Max(28, (gw - gap * 17) / 18);
        int cellH = Math.Clamp((gh - gap * 6) / 7, 42, 60);

        // Group header numbers 1..18
        for (int c = 1; c <= 18; c++)
        {
            int cx = gx + (c - 1) * (cellW + gap);
            Txt.DrawCenter(dc, new Rect(cx, gy - 15, cellW, 13), c.ToString(), p.Muted, 9, Txt.Mono);
        }

        // Draw every element tile at (Row, Col)
        for (int i = 0; i < PeriodicData.Elements.Length; i++)
        {
            var el = PeriodicData.Elements[i];
            int cx = gx + (el.Col - 1) * (cellW + gap);
            int cy = gy + (el.Row - 1) * (cellH + gap);
            var tr = new Rect(cx, cy, cellW, cellH);

            bool sel = el.Z == _app.Selected.Z;
            bool match = MatchesFilter(el, _app.FilterKey);
            bool hov = _hoverId == 1000 + el.Z;
            int fcol = PeriodicData.FamilyColor(el.Family);

            int fill = sel ? fcol : (hov ? p.Raised : p.Bg);
            int border = sel ? (p.Dark ? 0xFFFFFF : 0x0F172A) : (match ? fcol : p.LineSoft);
            dc.FillRoundRect(tr, 6, fill);
            dc.StrokeRoundRect(tr, 6, border, sel ? 2 : 1);

            if (!sel && match)
                dc.FillRect(new Rect(tr.X + 3, tr.Y + 2, tr.Width - 6, 3), fcol);

            int zCol = sel ? 0x090D16 : (match ? p.Muted : p.Line);
            int sCol = sel ? 0x090D16 : (match ? p.Ink : p.Muted);
            Txt.Draw(dc, tr.X + 3, tr.Y + 6, el.Z.ToString(), zCol, 8, Txt.Mono);
            Txt.DrawCenter(dc, new Rect(tr.X, tr.Y + 13, tr.Width, 18), el.Symbol, sCol, 13, Txt.Bold);
            if (cellH >= 48)
                Txt.DrawCenter(dc, new Rect(tr.X, tr.Y + 32, tr.Width, 12), el.Mass.ToString("0.#", CultureInfo.InvariantCulture), zCol, 8, Txt.Mono);

            _hits.Add((1000 + el.Z, tr, $"elem:{el.Z}"));
        }

        // Legend bar at bottom of grid card
        int ly = gridCard.Bottom - 26;
        int lx = gridCard.X + 14;
        ElementFamily[] leg =
        {
            ElementFamily.Alkali, ElementFamily.AlkalineEarth, ElementFamily.Transition,
            ElementFamily.Metalloid, ElementFamily.Nonmetal, ElementFamily.Halogen, ElementFamily.NobleGas,
        };
        foreach (var fam in leg)
        {
            string nm = I18n.FamilyName(fam);
            int nw = Txt.Width(nm, 9) + 18;
            if (lx + nw > gridCard.Right - 10) break;
            dc.FillRoundRect(new Rect(lx, ly + 3, 9, 9), 3, PeriodicData.FamilyColor(fam));
            Txt.Draw(dc, lx + 13, ly + 1, nm, p.Sub, 9);
            lx += nw + 4;
        }

        // ---- RIGHT: Atomic Inspector Card with Skia Bohr Model ----
        RenderInspector(dc, inspCard, p, _app.Selected);
    }

    void RenderInspector(DrawingContext dc, Rect r, ChemPalette p, ElementInfo el)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        int pad = 14, x = r.X + pad, w = r.Width - pad * 2, y = r.Y + 12;
        int famCol = PeriodicData.FamilyColor(el.Family);

        // Header badge: Symbol + Name + Family
        var symBox = new Rect(x, y, 52, 52);
        dc.FillRoundRect(symBox, 10, famCol);
        Txt.Draw(dc, symBox.X + 6, symBox.Y + 4, el.Z.ToString(), 0x081018, 10, Txt.Mono);
        Txt.DrawCenter(dc, new Rect(symBox.X, symBox.Y + 16, symBox.Width, 26), el.Symbol, 0x081018, 22, Txt.Bold);

        Txt.Draw(dc, symBox.Right + 12, y + 2, el.Name, p.Ink, 18, Txt.Bold);
        Txt.Draw(dc, symBox.Right + 12, y + 24, I18n.FamilyName(el.Family), famCol, 11, Txt.Bold);
        Txt.Draw(dc, symBox.Right + 12, y + 39, $"{I18n.PeriodLabel} {el.Row} · {I18n.GroupLabel} {el.Col} · {I18n.PhaseName(el.Phase)}", p.Muted, 10);
        y += 62;

        // Skia Bohr Atomic Shell Model Canvas
        Txt.Draw(dc, x, y, I18n.BohrTitle, p.Muted, 10, Txt.Bold);
        y += 16;

        int artH = Math.Clamp(r.Height - 296, 138, 178);
        var artR = new Rect(x, y, w, artH);
        var bmp = BohrArt.Render(el, artR.Width, artR.Height, p);
        if (bmp != null) dc.DrawImage(bmp, artR.X, artR.Y);
        dc.StrokeRoundRect(artR, 8, p.Line, 1);

        // Draw crisp symbol inside nucleus
        Txt.DrawCenter(dc, artR, el.Symbol, 0x081018, 14, Txt.Bold);
        // Shell string pill bottom-right of diagram
        string shellsTxt = $"{I18n.ShellsLabel} {string.Join("·", el.Shells)}";
        int stw = Txt.Width(shellsTxt, 9, Txt.Mono);
        Txt.Draw(dc, artR.Right - stw - 8, artR.Bottom - 15, shellsTxt, p.Muted, 9, Txt.Mono);
        y += artH + 10;

        // 2x2 Metrics Grid
        int mw = (w - 8) / 2, mh = 42;
        DrawStat(dc, new Rect(x, y, mw, mh), I18n.AtomicMass, $"{el.Mass.ToString("0.####", CultureInfo.InvariantCulture)} u", p.Accent, p);
        DrawStat(dc, new Rect(x + mw + 8, y, mw, mh), I18n.Electroneg, el.Electronegativity > 0 ? el.Electronegativity.ToString("0.00", CultureInfo.InvariantCulture) : "—", p.Cyan, p);
        y += mh + 6;
        DrawStat(dc, new Rect(x, y, mw, mh), I18n.MeltPoint, $"{el.MeltK:0.#} K ({el.MeltK - 273.15:0.#} °C)", p.Amber, p);
        DrawStat(dc, new Rect(x + mw + 8, y, mw, mh), I18n.BoilPoint, $"{el.BoilK:0.#} K ({el.BoilK - 273.15:0.#} °C)", famCol, p);
        y += mh + 10;

        // Electron Configuration
        Txt.Draw(dc, x, y, I18n.ElectronCfg, p.Muted, 9, Txt.Bold);
        y += 14;
        var cfgR = new Rect(x, y, w, 24);
        dc.FillRoundRect(cfgR, 6, p.Raised);
        dc.StrokeRoundRect(cfgR, 6, p.LineSoft, 1);
        Txt.Draw(dc, cfgR.X + 9, cfgR.Y + 5, el.Config, p.Ink, 12, Txt.Mono);
        y += 32;

        // Everyday Uses (wrapped cleanly into 2-3 lines)
        if (y + 28 < r.Bottom)
        {
            Txt.Draw(dc, x, y, I18n.UsesTitle, p.Muted, 9, Txt.Bold);
            y += 14;
            foreach (var line in WrapText(el.Uses, w, 11))
            {
                if (y + 14 > r.Bottom - 6) break;
                Txt.Draw(dc, x, y, line, p.Sub, 11);
                y += 15;
            }
        }
    }

    void RenderMolarView(DrawingContext dc, Rect body, ChemPalette p)
    {
        int pad = 16;
        var outer = new Rect(body.X + pad, body.Y + 12, body.Width - pad * 2, body.Height - 24);
        dc.FillRoundRect(outer, 14, p.Surface);
        dc.StrokeRoundRect(outer, 14, p.Line, 1);

        int x = outer.X + 16, y = outer.Y + 16, w = outer.Width - 32;

        // Input Row (TextBox sits at x + 110, y - 2, 250x32)
        Txt.Draw(dc, x, y + 7, I18n.FormulaLabel, p.Ink, 13, Txt.Bold);
        int bx = x + 112 + 260;
        DrawBtn(dc, 70, bx, y, 32, I18n.CalcBtn, true, "calc");

        // Preset formula chips
        y += 44;
        Txt.Draw(dc, x, y, I18n.PresetsLabel, p.Muted, 10, Txt.Bold);
        y += 18;
        int px = x;
        for (int i = 0; i < FormulaPresets.Length; i++)
        {
            var pr = FormulaPresets[i];
            string lbl = $"{pr.Formula} ({(I18n.IsEn ? pr.NameEn : pr.NameId)})";
            int cw = Txt.Width(lbl, 11, Txt.Bold) + 18;
            if (px + cw > x + w) break;
            px = DrawBtn(dc, 80 + i, px, y, 28, lbl, string.Equals(_app.Formula, pr.Formula, StringComparison.Ordinal), "formula:" + pr.Formula);
        }
        y += 42;

        var res = _app.Molar;
        if (res == null || !res.Ok)
        {
            var errR = new Rect(x, y, w, 58);
            dc.FillRoundRect(errR, 10, p.Raised);
            dc.StrokeRoundRect(errR, 10, p.Danger, 1);
            Txt.Draw(dc, errR.X + 16, errR.Y + 20, I18n.FormulaError, p.Danger, 13, Txt.Bold);
            return;
        }

        // Hero KPI Row (Total Molar Mass + Total Atoms + Distinct Elements)
        int kpi1W = (w - 24) / 2;
        int kpi2W = (w - kpi1W - 24) / 2;
        var k1 = new Rect(x, y, kpi1W, 82);
        dc.FillRoundRect(k1, 12, p.AccentSoft);
        dc.StrokeRoundRect(k1, 12, p.Accent, 2);
        Txt.Draw(dc, k1.X + 16, k1.Y + 12, $"{I18n.TotalMolar}  ·  {res.Formula}", p.Accent, 11, Txt.Bold);
        Txt.Draw(dc, k1.X + 16, k1.Y + 34, $"{res.TotalMass.ToString("0.####", CultureInfo.InvariantCulture)} g/mol", p.Ink, 26, Txt.Mono);

        var k2 = new Rect(k1.Right + 12, y, kpi2W, 82);
        dc.FillRoundRect(k2, 12, p.Raised);
        dc.StrokeRoundRect(k2, 12, p.Line, 1);
        Txt.Draw(dc, k2.X + 14, k2.Y + 14, I18n.TotalAtoms, p.Muted, 11, Txt.Bold);
        Txt.Draw(dc, k2.X + 14, k2.Y + 38, res.TotalAtoms.ToString(), p.Cyan, 24, Txt.Mono);

        var k3 = new Rect(k2.Right + 12, y, w - kpi1W - kpi2W - 24, 82);
        dc.FillRoundRect(k3, 12, p.Raised);
        dc.StrokeRoundRect(k3, 12, p.Line, 1);
        Txt.Draw(dc, k3.X + 14, k3.Y + 14, I18n.DistinctElems, p.Muted, 11, Txt.Bold);
        Txt.Draw(dc, k3.X + 14, k3.Y + 38, res.Parts.Count.ToString(), p.Amber, 24, Txt.Mono);
        y += 98;

        // Stacked visual composition bar
        Txt.Draw(dc, x, y, I18n.CompositionTitle, p.Muted, 10, Txt.Bold);
        y += 18;
        var barR = new Rect(x, y, w, 20);
        dc.FillRoundRect(barR, 6, p.Raised);
        int bxCur = barR.X;
        for (int i = 0; i < res.Parts.Count; i++)
        {
            var pt = res.Parts[i];
            int segW = i == res.Parts.Count - 1 ? (barR.Right - bxCur) : Math.Max(8, (int)Math.Round(barR.Width * pt.Percent / 100.0));
            if (segW > 0)
            {
                dc.FillRect(new Rect(bxCur, barR.Y + 2, segW, barR.Height - 4), PeriodicData.FamilyColor(pt.Element.Family));
                bxCur += segW;
            }
        }
        dc.StrokeRoundRect(barR, 6, p.Line, 1);
        y += 32;

        // Per-element detail rows (clickable -> inspect in Periodic Table!)
        foreach (var pt in res.Parts)
        {
            if (y + 44 > outer.Bottom - 10) break;
            var rr = new Rect(x, y, w, 40);
            int fc = PeriodicData.FamilyColor(pt.Element.Family);
            dc.FillRoundRect(rr, 8, p.Raised);
            dc.StrokeRoundRect(rr, 8, p.LineSoft, 1);

            var badge = new Rect(rr.X + 8, rr.Y + 6, 36, 28);
            dc.FillRoundRect(badge, 6, fc);
            Txt.DrawCenter(dc, badge, pt.Element.Symbol, 0x081018, 13, Txt.Bold);

            Txt.Draw(dc, badge.Right + 12, rr.Y + 6, $"{pt.Element.Name} (Z={pt.Element.Z})", p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, badge.Right + 12, rr.Y + 22, $"{pt.Count} × {pt.Element.Mass.ToString("0.####", CultureInfo.InvariantCulture)} u = {pt.SubtotalMass.ToString("0.####", CultureInfo.InvariantCulture)} g/mol", p.Muted, 10, Txt.Mono);

            string pct = $"{pt.Percent:0.00}%";
            int pw = Txt.Width(pct, 15, Txt.Mono);
            Txt.Draw(dc, rr.Right - pw - 16, rr.Y + 11, pct, fc, 15, Txt.Mono);

            // Mini progress bar
            int barW = 140;
            var mb = new Rect(rr.Right - pw - barW - 34, rr.Y + 15, barW, 10);
            dc.FillRoundRect(mb, 5, p.Bg);
            dc.FillRoundRect(new Rect(mb.X, mb.Y, Math.Max(6, (int)(barW * pt.Percent / 100.0)), mb.Height), 5, fc);

            _hits.Add((2000 + pt.Element.Z, rr, $"inspect:{pt.Element.Z}"));
            y += 46;
        }
    }

    static void DrawStat(DrawingContext dc, Rect r, string label, string val, int accent, ChemPalette p)
    {
        dc.FillRoundRect(r, 8, p.Raised);
        dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, r.X + 9, r.Y + 5, label, p.Muted, 9, Txt.Bold);
        Txt.Draw(dc, r.X + 9, r.Y + 20, Txt.Fit(val, r.Width - 16, 12, Txt.Mono), accent, 12, Txt.Mono);
    }

    static bool MatchesFilter(ElementInfo el, string key) => key switch
    {
        "all"        => true,
        "nonmetal"   => el.Family == ElementFamily.Nonmetal || el.Family == ElementFamily.Metalloid,
        "alkali"     => el.Family == ElementFamily.Alkali || el.Family == ElementFamily.AlkalineEarth,
        "transition" => el.Family == ElementFamily.Transition || el.Family == ElementFamily.PostTransition,
        "halogen"    => el.Family == ElementFamily.Halogen,
        "noble"      => el.Family == ElementFamily.NobleGas,
        _            => true,
    };

    static List<string> WrapText(string s, int maxW, int px)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(s)) return lines;
        string cur = "";
        foreach (var word in s.Split(' '))
        {
            string test = cur.Length == 0 ? word : cur + " " + word;
            if (Txt.Width(test, px) <= maxW) cur = test;
            else { if (cur.Length > 0) lines.Add(cur); cur = word; }
        }
        if (cur.Length > 0) lines.Add(cur);
        return lines;
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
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

    void HandleAction(string arg)
    {
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "export") _app.ExportCsv();
        else if (arg == "tab:table") _app.SetTab(UnsurTab.Table);
        else if (arg == "tab:molar") _app.SetTab(UnsurTab.Molar);
        else if (arg == "calc") _app.SetFormula(_formulaBox.Text, fromBox: true);
        else if (arg.StartsWith("filter:")) { _app.FilterKey = arg.Substring(7); InvalidateVisual(); }
        else if (arg.StartsWith("formula:")) _app.SetFormula(arg.Substring(8), fromBox: false);
        else if (arg.StartsWith("elem:") && int.TryParse(arg.Substring(5), out int z)) _app.SelectElement(z);
        else if (arg.StartsWith("inspect:") && int.TryParse(arg.Substring(8), out int iz))
        {
            _app.SelectElement(iz);
            _app.SetTab(UnsurTab.Table);
        }
    }
}
