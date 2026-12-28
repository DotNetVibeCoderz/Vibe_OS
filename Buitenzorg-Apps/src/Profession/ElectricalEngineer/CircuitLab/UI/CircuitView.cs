using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using CircuitLab.Core;

namespace CircuitLab.UI;

public sealed class CircuitView : Control
{
    readonly CircuitApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _sBmp, _bBmp;
    int _sW, _sH, _sVer = -1, _bW, _bH, _bVer = -1;
    bool _sDark, _bDark;

    public CircuitView(CircuitApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "CL", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "CircuitLab", p.Ink, 15, Txt.Bold);
        x += Txt.Width("CircuitLab", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Skematik & Scope", "Schematic & Scope"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Plot Bode", "Bode Plot"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Netlist SPICE", "SPICE Netlist"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor .CIR", "Export .CIR"), true, "cir");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderScopeTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderBodeTab(dc, body, p);
        else RenderNetlistTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"CIRCUITLAB · f={eng.FreqHz:F0}Hz · fc={eng.CutoffHz():F0}Hz · Gain {eng.RcGainDb(eng.FreqHz):F1}dB · Phase {eng.RcPhaseDeg(eng.FreqHz):F1}° · SPICE 3f5", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderScopeTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 304, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var left = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(left, 12, p.Panel); dc.StrokeRoundRect(left, 12, p.Line, 1);

        int bx = left.X + 12, by = left.Y + 10;
        bx = DrawBtn(dc, 30, bx, by, 26, I18n.T("Filter RC AC", "RC Low-Pass"), eng.Mode == 0, "mode:0");
        bx = DrawBtn(dc, 31, bx, by, 26, I18n.T("Dioda Penyearah", "Diode Rectifier"), eng.Mode == 1, "mode:1");
        DrawBtn(dc, 32, bx, by, 26, I18n.T("Logika Digital", "Digital Logic"), eng.Mode == 2, "mode:2");

        int cw = left.Width - 16, ch = left.Height - 54;
        if (_sBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion || _sDark != _app.Dark)
        {
            _sBmp?.Dispose();
            _sBmp = CircuitArt.RenderSchematicAndScope(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion; _sDark = _app.Dark;
        }
        dc.DrawImage(_sBmp, left.X + 8, left.Y + 46);

        var side = new Rect(left.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int sx = side.X + 14, sy = side.Y + 12, sw = side.Width - 28, kw = (sw - 8) / 2;

        if (eng.Mode == 2)
        {
            Txt.Draw(dc, sx, sy, I18n.T("SAKELAR INPUT LOGIKA", "DIGITAL LOGIC SWITCHES"), p.Accent, 11, Txt.Bold); sy += 26;
            sy = DrawToggle(dc, 50, sx, sy, sw, $"INPUT A : {(eng.LogicA ? "HIGH (1 · 5V)" : "LOW (0 · 0V)")}", eng.LogicA, "tog:a");
            sy = DrawToggle(dc, 51, sx, sy, sw, $"INPUT B : {(eng.LogicB ? "HIGH (1 · 5V)" : "LOW (0 · 0V)")}", eng.LogicB, "tog:b");
            sy += 12;
            DrawKpi(dc, sx, sy, kw, 52, "SUM (A XOR B)", eng.OutXorSum ? "1 (HIGH)" : "0 (LOW)", eng.OutXorSum ? p.Gold : p.Ink3);
            DrawKpi(dc, sx + kw + 8, sy, kw, 52, "CARRY (A AND B)", eng.OutAndCarry ? "1 (HIGH)" : "0 (LOW)", eng.OutAndCarry ? p.Gold : p.Ink3);
            sy += 60;
            DrawKpi(dc, sx, sy, kw, 52, "A OR B", eng.OutOr ? "1 (HIGH)" : "0 (LOW)", eng.OutOr ? p.Cyan : p.Ink3);
            DrawKpi(dc, sx + kw + 8, sy, kw, 52, "A NAND B", eng.OutNand ? "1 (HIGH)" : "0 (LOW)", eng.OutNand ? p.Accent : p.Ink3);
        }
        else
        {
            Txt.Draw(dc, sx, sy, I18n.T("PARAMETER KOMPONEN & PROBE", "COMPONENT BENCH & PROBE"), p.Accent, 11, Txt.Bold); sy += 24;
            DrawStepper(dc, sx, sy, sw, I18n.T("Frekuensi (f)", "Frequency (f)"), $"{eng.FreqHz:F0} Hz", 52, "f:down", "f:up"); sy += 36;
            DrawStepper(dc, sx, sy, sw, I18n.T("Resistor (R)", "Resistor (R)"), $"{eng.ResistanceOhm:F0} Ω", 54, "r:down", "r:up"); sy += 36;
            DrawStepper(dc, sx, sy, sw, I18n.T("Kapasitor (C)", "Capacitor (C)"), $"{eng.CapacitanceNf:F0} nF", 56, "c:down", "c:up"); sy += 44;

            DrawKpi(dc, sx, sy, kw, 50, "Cutoff fc", $"{eng.CutoffHz():F0} Hz", p.Gold);
            DrawKpi(dc, sx + kw + 8, sy, kw, 50, "Gain |H|", $"{eng.RcGainDb(eng.FreqHz):F1} dB", p.Accent);
            sy += 58;
            DrawKpi(dc, sx, sy, kw, 50, "Reaktansi Xc", $"{eng.ReactanceXcOhm(eng.FreqHz):F0} Ω", p.Cyan);
            DrawKpi(dc, sx + kw + 8, sy, kw, 50, "Arus I_rms", $"{eng.CurrentRmsMa():F2} mA", p.Ink);
            sy += 58;
            Txt.Draw(dc, sx, sy, $"Impedansi |Z| : {eng.ImpedanceZOhm(eng.FreqHz):F1} Ω", p.Ink2, 11, Txt.Mono); sy += 22;
            Txt.Draw(dc, sx, sy, $"Pergeseran φ  : {eng.RcPhaseDeg(eng.FreqHz):F1}°", p.Cyan, 11, Txt.Mono);
        }

        var expBtn = new Rect(sx, side.Bottom - 44, sw, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor SPICE .CIR & .CSV", "Export SPICE .CIR & .CSV"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((70, expBtn, "cir"));
    }

    int DrawToggle(DrawingContext dc, int id, int x, int y, int w, string lbl, bool on, string arg)
    {
        var p = _app.P; var r = new Rect(x, y, w, 34);
        dc.FillRoundRect(r, 9, on ? p.AccentSoft : p.Surface);
        dc.StrokeRoundRect(r, 9, on ? p.Cyan : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, lbl, on ? p.Cyan : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return y + 40;
    }

    void RenderBodeTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_bBmp == null || _bW != cw || _bH != ch || _bVer != eng.StateVersion || _bDark != _app.Dark)
        {
            _bBmp?.Dispose();
            _bBmp = CircuitArt.RenderBodePlot(eng, cw, ch, _app.Dark);
            _bW = cw; _bH = ch; _bVer = eng.StateVersion; _bDark = _app.Dark;
        }
        dc.DrawImage(_bBmp, card.X + 8, card.Y + 8);
    }

    void RenderNetlistTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 18;
        Txt.Draw(dc, x, y, I18n.T("PRATINJAU SPICE 3f5 NETLIST (.CIR) & DATA OSILOSKOP (.CSV)", "SPICE 3f5 NETLIST (.CIR) & OSCILLOSCOPE WAVEFORM (.CSV)"), p.Accent, 13, Txt.Bold); y += 34;
        foreach (var ln in eng.BuildSpiceNetlist().Split('\n'))
        {
            Txt.Draw(dc, x, y, ln.TrimEnd(), p.Ink2, 12, Txt.Mono); y += 24;
        }
        y += 20;
        DrawBtn(dc, 80, x, y, 32, I18n.T("Simpan CIRCUIT.CIR & OSCILLOSCOPE.CSV", "Save CIRCUIT.CIR & OSCILLOSCOPE.CSV"), true, "cir");
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 24, val, col, 13, Txt.Bold);
    }

    void DrawStepper(DrawingContext dc, int x, int y, int w, string lbl, string val, int idBase, string decArg, string incArg)
    {
        var p = _app.P;
        Txt.Draw(dc, x, y + 6, lbl, p.Ink2, 11, Txt.Reg);
        var inc = new Rect(x + w - 26, y + 2, 26, 24);
        var dec = new Rect(x + w - 122, y + 2, 26, 24);
        dc.FillRoundRect(dec, 6, p.Surface); dc.StrokeRoundRect(dec, 6, p.LineSoft, 1);
        Txt.DrawCenter(dc, dec, "-", p.Ink, 13, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(dec.Right, y + 2, 70, 24), val, p.Ink, 11, Txt.Mono);
        dc.FillRoundRect(inc, 6, p.Surface); dc.StrokeRoundRect(inc, 6, p.Accent, 1);
        Txt.DrawCenter(dc, inc, "+", p.Accent, 13, Txt.Bold);
        _hits.Add((idBase, dec, decArg)); _hits.Add((idBase + 1, inc, incArg));
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 18; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Surface : p.Panel));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, active ? Txt.Bold : Txt.Reg);
        _hits.Add((id, r, arg)); return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rx, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 18; var r = new Rect(rx - w, y, w, h);
        dc.FillRoundRect(r, 8, primary ? p.Accent : (_hoverId == id ? p.Surface : p.Panel));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return r.X - 6;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int prev = _hoverId; _hoverId = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { _hoverId = h.Id; break; }
        if (prev != _hoverId) InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            var a = h.Arg;
            if (a.StartsWith("tab:")) _app.ActiveTab = int.Parse(a[4..]);
            else if (a == "theme") _app.ToggleTheme();
            else if (a == "lang") _app.ToggleLang();
            else if (a.StartsWith("mode:")) _app.Engine.SelectMode(int.Parse(a[5..]));
            else if (a == "f:down") _app.Engine.AdjustFreq(0.5);
            else if (a == "f:up") _app.Engine.AdjustFreq(2.0);
            else if (a == "r:down") _app.Engine.AdjustResistance(-200);
            else if (a == "r:up") _app.Engine.AdjustResistance(200);
            else if (a == "c:down") _app.Engine.AdjustCapacitance(-25);
            else if (a == "c:up") _app.Engine.AdjustCapacitance(25);
            else if (a == "tog:a") _app.Engine.ToggleA();
            else if (a == "tog:b") _app.Engine.ToggleB();
            else if (a == "cir") { _app.Engine.ExportSpiceAndCsv(); _app.ShowToast("Saved .CIR & .CSV"); }
            InvalidateVisual(); return;
        }
    }
}
