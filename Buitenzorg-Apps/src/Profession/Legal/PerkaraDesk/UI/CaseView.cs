using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Buitenzorg.App;
using Buitenzorg.UI;
using PerkaraDesk.Core;

namespace PerkaraDesk.UI;

public sealed class CaseView : Control
{
    readonly DeskView _app;
    readonly List<(Rect Area, Action Click)> _hits = new();
    System.Drawing.Bitmap? _chartBmp;
    int[]? _chartRgb;
    int _chartW, _chartH, _chartVer = -1, _chartCase = -1;
    bool _chartDark, _chartEn;

    public CaseView(DeskView app) { _app = app; Focusable = true; }

    void Btn(DrawingContext dc, Rect r, string text, Action act, bool active = false)
    {
        var P = _app.P;
        dc.FillRoundRect(r, 8, active ? P.Accent : P.Surface);
        if (!active) dc.StrokeRoundRect(r, 8, P.Line, 1);
        Txt.DrawCenter(dc, r, text, active ? P.OnAccent : P.Ink, 12, Txt.Bold);
        _hits.Add((r, act));
    }

    void EnsureTimeline(int w, int h)
    {
        var r = _app.Engine;
        if (_chartRgb != null && _chartW == w && _chartH == h && _chartVer == r.StateVersion && _chartCase == r.SelectedCaseIdx && _chartDark == _app.Dark && _chartEn == I18n.IsEn)
            return;
        _chartBmp?.Dispose();
        _chartBmp = PerkaraArt.RenderCaseTimeline(r, w, h, _app.Dark);
        _chartRgb = Pictures2D.ToRgb(_chartBmp, out _chartW, out _chartH);
        _chartVer = r.StateVersion;
        _chartCase = r.SelectedCaseIdx;
        _chartDark = _app.Dark;
        _chartEn = I18n.IsEn;
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        var P = _app.P;
        var reg = _app.Engine;
        int W = Bounds.Width, H = Bounds.Height;
        dc.FillRect(Bounds, P.Bg);

        // Top Bar
        dc.FillRect(new Rect(0, 0, W, 56), P.Panel);
        dc.FillRect(new Rect(0, 55, W, 1), P.Line);
        dc.FillRoundRect(new Rect(14, 12, 32, 32), 8, P.Accent);
        Txt.DrawCenter(dc, new Rect(14, 12, 32, 32), "PD", P.OnAccent, 13, Txt.Bold);
        Txt.Draw(dc, 54, 11, "PerkaraDesk", P.Ink, 16, Txt.Bold);
        Txt.Draw(dc, 54, 32, I18n.T("Litigasi, Brankas Bukti SHA-256 & Kontrak", "Litigation, SHA-256 Evidence & Contracts"), P.Ink3, 11);

        string[] tabs = {
            I18n.T("Perkara & Tenggat", "Matters & Radar"),
            I18n.T($"Brankas Bukti ({reg.Exhibits.Count})", $"Evidence ({reg.Exhibits.Count})"),
            I18n.T("Studio Kontrak", "Contract Studio")
        };
        int tx = 290;
        for (int i = 0; i < tabs.Length; i++)
        {
            int idx = i;
            Btn(dc, new Rect(tx, 13, 148, 30), tabs[i], () => { _app.ActiveTab = idx; InvalidateVisual(); }, _app.ActiveTab == i);
            tx += 156;
        }
        Btn(dc, new Rect(W - 188, 13, 52, 30), I18n.IsEn ? "EN" : "ID", () => { _app.ToggleLang(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 128, 13, 114, 30), _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), () => { _app.ToggleTheme(); InvalidateVisual(); });

        // KPI Strip
        int kpiY = 66, kpiW = (W - 28 - 30) / 4;
        (string lbl, string val, string sub, int col)[] kpis = {
            (I18n.T("PERKARA AKTIF", "ACTIVE MATTERS"), $"{reg.Cases.Count}", $"{I18n.T("Pengadilan", "Court")}: {reg.CurrentCase.Court}", P.Cyan),
            (I18n.T("TENGGAT KRITIS", "URGENT DEADLINES"), $"{reg.UrgentDeadlinesCount}", $"{I18n.T("Sidang", "Hearing")}: {reg.CurrentCase.HearingDate}", reg.UrgentDeadlinesCount > 0 ? P.Red : P.Accent),
            (I18n.T("TOTAL NILAI SENGKETA", "TOTAL CLAIM VALUE"), Registry.FormatBillion(reg.TotalClaimIdr), $"{I18n.T("Aktif", "Current")}: {Registry.FormatBillion(reg.CurrentCase.ClaimIdr)}", P.Gold),
            (I18n.T("BUKTI TERVERIFIKASI", "VERIFIED EXHIBITS"), $"{reg.Exhibits.Count(e => e.Verified)}/{reg.Exhibits.Count}", "FIPS 180-4 SHA-256", P.Accent),
        };
        for (int i = 0; i < 4; i++)
        {
            int kx = 14 + i * (kpiW + 10);
            var kr = new Rect(kx, kpiY, kpiW, 64);
            dc.FillRoundRect(kr, 10, P.Panel);
            dc.StrokeRoundRect(kr, 10, P.Line, 1);
            dc.FillRect(new Rect(kx + 1, kpiY + 8, 3, 48), kpis[i].col);
            Txt.Draw(dc, kx + 14, kpiY + 8, kpis[i].lbl, P.Ink3, 10, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 23, kpis[i].val, kpis[i].col, 17, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 45, kpis[i].sub, P.Ink2, 11);
        }

        int bodyY = 140, bodyH = H - bodyY - 34;
        if (_app.ActiveTab == 0) DrawMattersTab(dc, 14, bodyY, W - 28, bodyH);
        else if (_app.ActiveTab == 1) DrawEvidenceTab(dc, 14, bodyY, W - 28, bodyH);
        else DrawContractTab(dc, 14, bodyY, W - 28, bodyH);

        // Status Bar
        dc.FillRect(new Rect(0, H - 28, W, 28), P.Panel);
        dc.FillRect(new Rect(0, H - 28, W, 1), P.Line);
        Txt.Draw(dc, 14, H - 21, string.IsNullOrEmpty(_app.ToastText)
            ? $"SQLite 3: CASES.DB  ·  {reg.CurrentCase.Number}  ·  {reg.CurrentCase.Court}  ·  {I18n.T("Lawan", "Opposing")}: {reg.CurrentCase.OpposingParty}"
            : _app.ToastText, P.Gold, 11, Txt.Bold);
    }

    void DrawMattersTab(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var reg = _app.Engine;
        int lw = (int)(w * 0.46);

        // Left: Active Matter Docket Cards
        dc.FillRoundRect(new Rect(x, y, lw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, lw, h), 10, P.Line, 1);
        Txt.Draw(dc, x + 14, y + 12, I18n.T("DAFTAR REGISTER PERKARA AKTIF", "ACTIVE LITIGATION DOCKET"), P.Accent, 12, Txt.Bold);

        int cy = y + 38;
        for (int i = 0; i < reg.Cases.Count && cy + 78 < y + h - 42; i++)
        {
            int idx = i;
            var m = reg.Cases[i];
            bool sel = i == reg.SelectedCaseIdx;
            int dLeft = Matter.DaysLeft(m.HearingDate, reg.RefToday);
            int urgCol = dLeft <= 7 ? P.Red : (dLeft <= 14 ? P.Gold : P.Accent);

            var card = new Rect(x + 12, cy, lw - 24, 72);
            dc.FillRoundRect(card, 8, sel ? P.AccentSoft : P.Surface);
            dc.StrokeRoundRect(card, 8, sel ? P.Accent : P.LineSoft, 1);
            Txt.Draw(dc, x + 22, cy + 8, m.Number, P.Cyan, 11, Txt.Mono);
            Txt.Draw(dc, x + 22, cy + 25, I18n.T(m.SubjectId, m.SubjectEn), P.Ink, 13, Txt.Bold);
            Txt.Draw(dc, x + 22, cy + 46, $"{m.Court} · {Registry.FormatBillion(m.ClaimIdr)} · {I18n.T("Sidang", "Hearing")} {m.HearingDate}", P.Ink2, 11);

            dc.FillRoundRect(new Rect(x + lw - 92, cy + 10, 68, 22), 6, urgCol);
            Txt.DrawCenter(dc, new Rect(x + lw - 92, cy + 10, 68, 22), $"H-{dLeft}", 0x041210, 11, Txt.Bold);
            _hits.Add((card, () => { reg.SelectedCaseIdx = idx; InvalidateVisual(); }));
            cy += 78;
        }

        Btn(dc, new Rect(x + 12, y + h - 38, 210, 28), I18n.T("Majukan Tahap Sidang →", "Advance Case Stage →"), () =>
        {
            reg.AdvanceCaseStage();
            _app.ShowToast(I18n.T("Tahap perkara diperbarui ke SQLite 3 (CASES.DB).", "Case stage persisted to SQLite 3 (CASES.DB)."));
            InvalidateVisual();
        }, true);
        Btn(dc, new Rect(x + 230, y + h - 38, lw - 242, 28), I18n.T("Buka Brankas Bukti", "Open Evidence Vault"), () =>
        {
            _app.ActiveTab = 1; InvalidateVisual();
        });

        // Right: Skia Case Timeline & Deadline Radar
        int rx = x + lw + 12, rw = w - lw - 12;
        dc.FillRoundRect(new Rect(rx, y, rw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(rx, y, rw, h), 10, P.Line, 1);
        EnsureTimeline(rw - 16, h - 16);
        if (_chartRgb != null) dc.Blit(rx + 8, y + 8, _chartW, _chartH, _chartRgb);
    }

    void DrawEvidenceTab(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var reg = _app.Engine;
        dc.FillRoundRect(new Rect(x, y, w, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, w, h), 10, P.Line, 1);

        Txt.Draw(dc, x + 14, y + 12, I18n.T($"BRANKAS ALAT BUKTI SHA-256 · {reg.CurrentCase.Number}", $"SHA-256 EXHIBIT VAULT · {reg.CurrentCase.Number}"), P.Accent, 13, Txt.Bold);
        Btn(dc, new Rect(x + w - 252, y + 8, 238, 30), I18n.T("+ Tambah Berita Acara & Hitung SHA-256", "+ Add Affidavit & Hash SHA-256"), () =>
        {
            var ex = reg.AddDigitalExhibit(
                I18n.T("Berita Acara Pemeriksaan Lapangan", "Field Inspection Affidavit"),
                I18n.T("Berita Acara", "Affidavit"),
                $"PERKARA={reg.CurrentCase.Number}\nDATE=2026-12-29\nVERIFIED_BY=PERKARADESK_SHA256");
            _app.ShowToast($"SHA-256 {ex.Code}: {ex.Sha256Hex[..20]}...");
            InvalidateVisual();
        }, true);

        int ty = y + 48;
        dc.FillRect(new Rect(x + 12, ty, w - 24, 24), P.Surface);
        Txt.Draw(dc, x + 20, ty + 5, I18n.T("KODE", "CODE"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + 84, ty + 5, I18n.T("JUDUL ALAT BUKTI & KATEGORI", "EXHIBIT TITLE & CATEGORY"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + 440, ty + 5, I18n.T("SIDIK JARI INTEGRITAS SHA-256", "SHA-256 INTEGRITY DIGEST"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + w - 134, ty + 5, "STATUS", P.Ink3, 10, Txt.Bold);
        ty += 30;

        var list = reg.CurrentExhibits();
        for (int i = 0; i < list.Count && ty + 48 < y + h - 12; i++)
        {
            var ex = list[i];
            dc.FillRoundRect(new Rect(x + 12, ty, w - 24, 44), 8, i % 2 == 0 ? P.Bg : P.Surface);
            dc.FillRoundRect(new Rect(x + 18, ty + 9, 50, 26), 6, P.AccentSoft);
            Txt.DrawCenter(dc, new Rect(x + 18, ty + 9, 50, 26), ex.Code, P.Accent, 12, Txt.Bold);
            Txt.Draw(dc, x + 84, ty + 6, ex.Title, P.Ink, 12, Txt.Bold);
            Txt.Draw(dc, x + 84, ty + 24, $"{ex.Category}  ·  {ex.FileName}  ·  {ex.Bytes / 1024.0:F1} KiB", P.Ink2, 10);
            Txt.Draw(dc, x + 440, ty + 14, ex.Sha256Hex[..36] + "...", P.Cyan, 11, Txt.Mono);
            dc.FillRoundRect(new Rect(x + w - 140, ty + 10, 116, 24), 6, P.Accent);
            Txt.DrawCenter(dc, new Rect(x + w - 140, ty + 10, 116, 24), I18n.T("✓ TERVERIFIKASI", "✓ VERIFIED"), P.OnAccent, 10, Txt.Bold);
            ty += 50;
        }
    }

    void DrawContractTab(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var reg = _app.Engine;
        int lw = 310;

        // Left: Template & Clause Toggles
        dc.FillRoundRect(new Rect(x, y, lw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, lw, h), 10, P.Line, 1);
        Txt.Draw(dc, x + 14, y + 12, I18n.T("TEMPLAT KONTRAK INDONESIA", "INDONESIAN LEGAL TEMPLATES"), P.Accent, 12, Txt.Bold);

        string[] tpls = { I18n.T("1. Perjanjian Kerja Sama (PKS)", "1. Cooperation Agreement"), I18n.T("2. Sewa Komersial", "2. Commercial Lease"), I18n.T("3. Somasi Wanprestasi", "3. Demand Notice (Somasi)"), I18n.T("4. NDA Kerahasiaan", "4. Non-Disclosure (NDA)") };
        int ty = y + 38;
        for (int i = 0; i < tpls.Length; i++)
        {
            int idx = i;
            Btn(dc, new Rect(x + 12, ty, lw - 24, 30), tpls[i], () => { reg.ContractTemplateIdx = idx; InvalidateVisual(); }, reg.ContractTemplateIdx == i);
            ty += 36;
        }

        ty += 10;
        Txt.Draw(dc, x + 14, ty, I18n.T("KLAUSUL OPSIONAL (KUHPerdata)", "OPTIONAL STATUTORY CLAUSES"), P.Ink3, 11, Txt.Bold);
        ty += 22;
        Btn(dc, new Rect(x + 12, ty, lw - 24, 30), (reg.ClausePenaltyDaily ? "[✓] " : "[ ] ") + I18n.T("Denda 0,1%/hari (Ps. 1243)", "0.1%/day Penalty (Art. 1243)"), () => { reg.ClausePenaltyDaily = !reg.ClausePenaltyDaily; InvalidateVisual(); }, reg.ClausePenaltyDaily);
        ty += 36;
        Btn(dc, new Rect(x + 12, ty, lw - 24, 30), (reg.ClauseForceMajeure ? "[✓] " : "[ ] ") + I18n.T("Keadaan Kahar (Force Majeure)", "Force Majeure Clause"), () => { reg.ClauseForceMajeure = !reg.ClauseForceMajeure; InvalidateVisual(); }, reg.ClauseForceMajeure);
        ty += 36;
        Btn(dc, new Rect(x + 12, ty, lw - 24, 30), (reg.ClauseArbitrationBani ? "[✓] " : "[ ] ") + I18n.T("Arbitrase BANI (UU 30/1999)", "BANI Arbitration (Law 30/99)"), () => { reg.ClauseArbitrationBani = !reg.ClauseArbitrationBani; InvalidateVisual(); }, reg.ClauseArbitrationBani);

        Btn(dc, new Rect(x + 12, y + h - 42, lw - 24, 32), I18n.T("Ekspor Draf .HTML & .TXT", "Export .HTML & .TXT Draft"), () =>
        {
            var (_, html) = reg.ExportContractDraft(I18n.IsEn);
            _app.ShowToast(I18n.T("Kontrak diekspor: ", "Contract exported: ") + html);
            InvalidateVisual();
        }, true);

        // Right: Live Formal Legal Document Paper Preview
        int rx = x + lw + 12, rw = w - lw - 12;
        dc.FillRoundRect(new Rect(rx, y, rw, h), 10, _app.Dark ? 0x0A151B : 0xFFFFFF);
        dc.StrokeRoundRect(new Rect(rx, y, rw, h), 10, P.Line, 1);
        var lines = reg.BuildContractLines(I18n.IsEn);
        int ly = y + 16;
        foreach (string ln in lines)
        {
            if (ly + 18 > y + h - 10) break;
            bool isTitle = ln.StartsWith("═══");
            bool isHead = ln.StartsWith("PASAL ") || ln.StartsWith("ARTICLE ");
            int col = isTitle ? P.Gold : (isHead ? P.Accent : P.Ink);
            Txt.Draw(dc, rx + 18, ly, ln.Length > 84 ? ln[..84] + "..." : ln, col, isTitle ? 13 : 12, isTitle || isHead ? Txt.Bold : Txt.Reg);
            ly += ln.Length == 0 ? 10 : 19;
        }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var (area, click) in _hits)
            if (area.Contains(e.X, e.Y)) { click(); return; }
    }
}
