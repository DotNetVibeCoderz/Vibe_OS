using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using PetaBidang.Core;

namespace PetaBidang.UI;

public sealed class BpnView : Control
{
    readonly BpnApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    Rect _mapRect;
    System.Drawing.Bitmap? _mapBmp, _suBmp;
    int _mW, _mH, _mVer = -1, _sW, _sH, _sVer = -1;
    bool _mDark, _sDark;

    public BpnView(BpnApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "BP", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "PetaBidang", p.Ink, 15, Txt.Bold);
        x += Txt.Width("PetaBidang", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Peta Kadastral", "Cadastral Map"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Surat Ukur", "Survey Deed"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Buku Tanah SQLite", "Land Registry DB"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor GeoJSON", "Export GeoJSON"), true, "geo");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderMapTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderSuratTab(dc, body, p);
        else RenderRegistryTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"ATR/BPN · PARCELS {eng.Parcels.Count} · TOTAL AREA {eng.TotalLandAreaM2():F0} m² · NJOP Rp {eng.TotalNjopRp() / 1e9:F1}M · OVERLAPS {eng.Overlaps.Count} · SQLITE3", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderMapTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 312, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 16;
        _mapRect = new Rect(leftRect.X + 8, leftRect.Y + 8, cw, ch);
        if (_mapBmp == null || _mW != cw || _mH != ch || _mVer != eng.StateVersion || _mDark != _app.Dark)
        {
            _mapBmp?.Dispose();
            _mapBmp = BpnArt.RenderCadastralMap(eng, cw, ch, _app.Dark);
            _mW = cw; _mH = ch; _mVer = eng.StateVersion; _mDark = _app.Dark;
        }
        dc.DrawImage(_mapBmp, _mapRect.X, _mapRect.Y);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        var badge = new Rect(x, y, w, 28);
        bool hasOv = eng.Overlaps.Count > 0;
        dc.FillRoundRect(badge, 8, hasOv ? p.Danger : p.Accent);
        Txt.DrawCenter(dc, badge, hasOv ? I18n.T($"DETEKSI OVERLAP ({eng.Overlaps[0].OverlapM2:F0} m²)", $"OVERLAP ALERT ({eng.Overlaps[0].OverlapM2:F0} m²)") : I18n.T("TOPOLOGI BERSIH (0 OVERLAP)", "TOPOLOGY CLEAN (0 OVERLAP)"), hasOv ? 0xFFFFFF : p.OnAccent, 11, Txt.Bold);
        y += 36;

        Txt.Draw(dc, x, y, I18n.T("BIDANG TANAH TERDAFTAR (PILIH):", "REGISTERED PARCELS (SELECT):"), p.Accent, 11, Txt.Bold); y += 20;
        for (int i = 0; i < eng.Parcels.Count; i++)
        {
            var pr = eng.Parcels[i];
            bool sel = i == eng.SelectedIdx;
            var rr = new Rect(x, y, w, 46);
            dc.FillRoundRect(rr, 8, sel ? p.AccentSoft : p.Surface);
            dc.StrokeRoundRect(rr, 8, sel ? p.Accent : p.LineSoft, 1);
            Txt.Draw(dc, rr.X + 9, rr.Y + 5, $"{pr.Owner} ({pr.RightType})", p.Ink, 11, Txt.Bold);
            Txt.DrawRight(dc, rr.Right - 9, rr.Y + 6, $"{pr.AreaM2():F0} m²", p.Accent, 10, Txt.Mono);
            Txt.Draw(dc, rr.X + 9, rr.Y + 23, $"NIB {pr.Nib} · Bldg {pr.BuildingAreaM2:F0}m²", p.Ink2, 10, Txt.Mono);
            _hits.Add((40 + i, rr, $"sel:{i}"));
            y += 51;
        }

        if (hasOv)
        {
            var fixBtn = new Rect(x, y + 4, w, 30);
            dc.FillRoundRect(fixBtn, 8, p.Gold);
            Txt.DrawCenter(dc, fixBtn, I18n.T("Koreksi Batas Tumpang Tindih", "Auto-Resolve Boundary Overlap"), 0x1A1002, 11, Txt.Bold);
            _hits.Add((60, fixBtn, "fix"));
        }

        int bw = (w - 8) / 2;
        var suBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(suBtn, 9, p.Surface); dc.StrokeRoundRect(suBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, suBtn, I18n.T("Surat Ukur", "Survey .TXT"), p.Ink, 11, Txt.Bold);
        _hits.Add((70, suBtn, "su"));

        var geoBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(geoBtn, 9, p.Accent);
        Txt.DrawCenter(dc, geoBtn, "GeoJSON", p.OnAccent, 11, Txt.Bold);
        _hits.Add((71, geoBtn, "geo"));
    }

    void RenderSuratTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_suBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion * 10 + eng.SelectedIdx || _sDark != _app.Dark)
        {
            _suBmp?.Dispose();
            _suBmp = BpnArt.RenderSuratUkur(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion * 10 + eng.SelectedIdx; _sDark = _app.Dark;
        }
        dc.DrawImage(_suBmp, card.X + 8, card.Y + 8);
    }

    void RenderRegistryTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("BUKU TANAH DIGITAL ATR/BPN & DATABASE SQLITE 3 (PETABIDANG.DB)", "ATR/BPN LAND REGISTRY & SQLITE 3 DATABASE (PETABIDANG.DB)"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, "GeoJSON", true, "geo");
        y += 38;
        Txt.Draw(dc, x, y, "NIB                 PEMILIK               HAK    TANAH     BANGUNAN   EST. NJOP", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        foreach (var pr in eng.Parcels)
        {
            Txt.Draw(dc, x, y, $"{pr.Nib,-19} {pr.Owner,-21} {pr.RightType,-6} {pr.AreaM2(),5:F0} m²   {pr.BuildingAreaM2,5:F0} m²   Rp {pr.TotalNjopRp() / 1e9:F2} M", p.Ink2, 11, Txt.Mono);
            y += 28;
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 14;
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 12, Txt.Bold) + 18;
        var r = new Rect(rightX - w, y, w, h);
        dc.FillRoundRect(r, 8, primary ? p.Accent : (_hoverId == id ? p.Raised : p.Surface));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg)); return r.X - 8;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int next = -1; foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { next = h.Id; break; }
        if (next != _hoverId) { _hoverId = next; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            string a = h.Arg;
            if (a.StartsWith("tab:")) _app.ActiveTab = int.Parse(a[4..]);
            else if (a == "theme") _app.ToggleTheme();
            else if (a == "lang") _app.ToggleLang();
            else if (a.StartsWith("sel:")) { _app.Engine.SelectedIdx = int.Parse(a[4..]); _mVer = -1; }
            else if (a == "fix") { _app.Engine.FixOverlap(); _app.ShowToast(I18n.T("Batas bidang dikoreksi (0 Overlap!)", "Overlap resolved (0 alerts!)")); }
            else if (a == "geo") { string f = _app.Engine.ExportGeoJson(); _app.ShowToast("GeoJSON: " + System.IO.Path.GetFileName(f)); }
            else if (a == "su") { string f = _app.Engine.ExportSuratUkur(); _app.ShowToast("Surat Ukur: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
        if (_app.ActiveTab == 0 && _mapRect.Contains(e.X, e.Y))
        {
            var (sc, ox, oy) = BpnArt.MapTransform(_mapRect.Width, _mapRect.Height);
            double mx = (e.X - _mapRect.X - ox) / sc;
            double my = (e.Y - _mapRect.Y - oy) / sc;
            for (int i = 0; i < _app.Engine.Parcels.Count; i++)
            {
                if (BpnEngine.PointInPoly(mx, my, _app.Engine.Parcels[i].Vertices))
                {
                    _app.Engine.SelectedIdx = i; _mVer = -1; InvalidateVisual(); return;
                }
            }
        }
    }
}
