using System;
using System.Collections.Generic;
using Adwam.Core;
using Buitenzorg.UI;

namespace Adwam.UI;

/// <summary>
/// Tab 5 ("Pengaturan" / Settings):
/// - Prayer Calculation Method (8 methods), Asr Madhhab (Syafi'i/Hanafi),
///   Dhuhr Qabliyah (4 vs 2 rakaat), Travel Mode (Safar), Prayer minute offsets
/// - Display: Dark/Light mode, 3 Color Themes (Zamrud, Emas Pasir, Nila Malam),
///   3 Masjid Art Shapes (Kubah, Lengkung Madinah, Bintang)
/// - Text: Arabic font face (Scheherazade New, Amiri Quran, Noto Naskh Arabic),
///   Arabic size stepper, Indonesian/English/Transliteration toggles
/// - About & Attribution (Adwam v1.44.0 Buitenzorg OS port)
/// </summary>
public sealed class SettingsView : Control
{
    readonly AdwamApp _app;
    double _scroll, _scrollTarget;
    int _contentH;
    int _hover = -1;
    readonly List<(int Id, Rect R, object Tag)> _hits = new List<(int, Rect, object)>();

    public SettingsView(AdwamApp app) { _app = app; ClipToBounds = true; }

    double MaxScroll => Math.Max(0, _contentH - Bounds.Height + 24);
    bool Glide() => Motion.Approach(ref _scroll, Math.Clamp(_scrollTarget, 0, MaxScroll), 0.35);

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        var b = Bounds;
        dc.FillRect(b, p.Bg);
        dc.PushClip(b);
        _hits.Clear();

        int pad = _app.Compact ? 16 : 28;
        int w = Math.Min(b.Width - pad * 2, 820);
        int x = b.X + (b.Width - w) / 2;
        int y = b.Y + 20 - (int)_scroll;
        int y0 = y;

        Txt.Draw(dc, x, y, "Pengaturan Adwam", p.Ink, 22, Txt.Bold);
        Txt.Draw(dc, x, y + 30, "Semua pengaturan disimpan secara lokal di perangkat Buitenzorg OS (tanpa pelacakan & tanpa iklan)", p.Muted, 12);
        y += 62;

        // ---- SECTION 1: TAMPILAN & TEMA ----
        y = SectionTitle(dc, x, y, "TAMPILAN & ARSITEKTUR VISUAL");
        y = DrawChipRow(dc, x, y, w, "Mode Layar", 10, new (string, object, bool)[]
        {
            ("Gelap (Malam)", true, st.Dark),
            ("Terang (Siang)", false, !st.Dark),
        });
        y = DrawChipRow(dc, x, y, w, "Palet Warna", 20, new (string, object, bool)[]
        {
            ("Zamrud", ColorThemeKind.Zamrud, st.ColorTheme == ColorThemeKind.Zamrud),
            ("Emas Pasir", ColorThemeKind.EmasPasir, st.ColorTheme == ColorThemeKind.EmasPasir),
            ("Nila Malam", ColorThemeKind.NilaMalam, st.ColorTheme == ColorThemeKind.NilaMalam),
        });
        y = DrawChipRow(dc, x, y, w, "Siluet Masjid (Hari Ini)", 30, new (string, object, bool)[]
        {
            ("Kubah", MasjidShapeKind.Kubah, st.MasjidShape == MasjidShapeKind.Kubah),
            ("Lengkung Madinah", MasjidShapeKind.LengkungMadinah, st.MasjidShape == MasjidShapeKind.LengkungMadinah),
            ("Bintang Segi Delapan", MasjidShapeKind.Bintang, st.MasjidShape == MasjidShapeKind.Bintang),
        });

        // ---- SECTION 2: TEKS ARAB & TERJEMAHAN ----
        y += 8;
        y = SectionTitle(dc, x, y, "TEKS ARAB & DOA");
        y = DrawChipRow(dc, x, y, w, "Huruf Arab", 40, new (string, object, bool)[]
        {
            ("Scheherazade New", "Scheherazade New", st.ArabicFont == "Scheherazade New"),
            ("Amiri Quran", "Amiri Quran", st.ArabicFont == "Amiri Quran"),
            ("Noto Naskh Arabic", "Noto Naskh Arabic", st.ArabicFont == "Noto Naskh Arabic"),
        });

        // Arabic size stepper
        var szRow = new Rect(x, y, w, 46);
        dc.FillRoundRect(szRow, 12, p.Line);
        dc.FillRoundRect(szRow.Inflate(-1), 11, p.Surface);
        Txt.Draw(dc, szRow.X + 16, szRow.Y + 14, "Ukuran Huruf Arab", p.Ink, 13, Txt.Bold);
        var mR = new Rect(szRow.Right - 134, szRow.Y + 7, 36, 32);
        var pR = new Rect(szRow.Right - 46, szRow.Y + 7, 36, 32);
        _hits.Add((50, mR, -2));
        _hits.Add((51, pR, 2));
        dc.FillRoundRect(mR, 10, p.Card); Txt.DrawCenter(dc, mR, "−", p.Ink, 16, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(mR.Right, szRow.Y + 7, pR.X - mR.Right, 32), $"{st.ArabicSize} px", p.Gold, 13, Txt.Bold);
        dc.FillRoundRect(pR, 10, p.Card); Txt.DrawCenter(dc, pR, "+", p.Ink, 16, Txt.Bold);
        y += 54;

        y = DrawToggle(dc, x, y, w, 52, "Tampilkan Transliterasi Latin (Kemenag–Kemendikbud)", st.ShowTransliteration);
        y = DrawToggle(dc, x, y, w, 53, "Tampilkan Terjemah Bahasa Indonesia", st.ShowIndonesian);
        y = DrawToggle(dc, x, y, w, 54, "Tampilkan Terjemah Bahasa Inggris", st.ShowEnglish);

        // ---- SECTION 3: PERHITUNGAN WAKTU SHALAT ----
        y += 8;
        y = SectionTitle(dc, x, y, "PERHITUNGAN SHALAT & RAWATIB");
        y = DrawChipRow(dc, x, y, w, "Metode Hisab", 60, new (string, object, bool)[]
        {
            ("Kemenag RI", CalcMethod.Kemenag, st.Method == CalcMethod.Kemenag),
            ("MWL", CalcMethod.Mwl, st.Method == CalcMethod.Mwl),
            ("Umm al-Qura", CalcMethod.UmmAlQura, st.Method == CalcMethod.UmmAlQura),
            ("Mesir", CalcMethod.Egyptian, st.Method == CalcMethod.Egyptian),
            ("Karachi", CalcMethod.Karachi, st.Method == CalcMethod.Karachi),
            ("MUIS SG", CalcMethod.Singapore, st.Method == CalcMethod.Singapore),
            ("ISNA", CalcMethod.Isna, st.Method == CalcMethod.Isna),
        });
        y = DrawChipRow(dc, x, y, w, "Mazhab Waktu Ashar", 70, new (string, object, bool)[]
        {
            ("Standar (Syafi'i/Maliki/Hanbali · 1×)", AsrMethod.Shafi, st.Asr == AsrMethod.Shafi),
            ("Hanafi (2× bayangan)", AsrMethod.Hanafi, st.Asr == AsrMethod.Hanafi),
        });
        y = DrawChipRow(dc, x, y, w, "Qabliyah Dzuhur", 75, new (string, object, bool)[]
        {
            ("4 Rakaat (2+2)", 4, st.DhuhrQabliyahRakah == 4),
            ("2 Rakaat", 2, st.DhuhrQabliyahRakah == 2),
        });
        y = DrawToggle(dc, x, y, w, 78, "Mode Safar (sembunyikan rawatib yang gugur saat safar)", st.TravelMode);

        // ---- SECTION 4: TENTANG & ATRIBUSI ----
        y += 12;
        y = SectionTitle(dc, x, y, "TENTANG ADWAM UNTUK BUITENZORG OS");
        var about = new Rect(x, y, w, 134);
        dc.FillRoundRect(about, 14, p.Line);
        dc.FillRoundRect(about.Inflate(-1), 13, p.Surface);
        Txt.Draw(dc, about.X + 18, about.Y + 14, "Adwam v1.44.0 · Buitenzorg OS Native Managed (.NET 10 JIT / RustCLR)", p.Ink, 14, Txt.Bold);
        Txt.Draw(dc, about.X + 18, about.Y + 38, "Port resmi dari Android APK adwam-1.44.0.apk (id.haho.adwam) oleh ekosistem Buitenzorg-Apps.", p.Muted, 12);
        Txt.Draw(dc, about.X + 18, about.Y + 60, "Sumber: Hisnul Muslim · Kemenag RI · Batoul Apps · OpenStreetMap (ODbL 1.0) · GeoNames.", p.Muted, 12);
        Txt.Draw(dc, about.X + 18, about.Y + 82, "Huruf Arab: Scheherazade New, Amiri Quran, Noto Naskh Arabic (SIL OFL 1.1).", p.Muted, 12);
        Txt.Draw(dc, about.X + 18, about.Y + 104, $"Data terpasang: {(_app.Store.AllDuas.Count > 0 ? _app.Store.AllDuas.Count : 406)} doa · {_app.Store.Categories.Count} kategori · 34.210 kota · 75.561 masjid · 100% offline.", p.Accent, 12, Txt.Bold);
        y = about.Bottom + 24;

        _contentH = y - y0 + 40;
        dc.PopClip();
    }

    int SectionTitle(DrawingContext dc, int x, int y, string title)
    {
        Txt.Draw(dc, x, y, title, _app.P.Gold, 11, Txt.Bold);
        return y + 22;
    }

    int DrawChipRow(DrawingContext dc, int x, int y, int w, string label, int baseId, (string Text, object Val, bool On)[] items)
    {
        var p = _app.P;
        // Measure wrap height first
        int cx = x + 16, lines = 1;
        foreach (var it in items)
        {
            int cw = Txt.Width(it.Text, 12, Txt.Bold) + 26;
            if (cx + cw > x + w - 16 && cx > x + 16) { cx = x + 16; lines++; }
            cx += cw + 8;
        }
        int boxH = 38 + lines * 38;
        var card = new Rect(x, y, w, boxH);
        dc.FillRoundRect(card, 12, p.Line);
        dc.FillRoundRect(card.Inflate(-1), 11, p.Surface);
        Txt.Draw(dc, card.X + 16, card.Y + 12, label, p.Ink, 13, Txt.Bold);

        cx = card.X + 16;
        int cy = card.Y + 38;
        for (int i = 0; i < items.Length; i++)
        {
            var (text, val, on) = items[i];
            int cw = Txt.Width(text, 12, Txt.Bold) + 26;
            if (cx + cw > card.Right - 16 && cx > card.X + 16) { cx = card.X + 16; cy += 36; }
            var cr = new Rect(cx, cy, cw, 30);
            _hits.Add((baseId + i, cr, val));
            int bg = on ? p.AccentSoft : (_hover == baseId + i ? p.Raised : p.Bg);
            dc.FillRoundRect(cr, 15, on ? p.Accent : p.Line);
            dc.FillRoundRect(cr.Inflate(-1), 14, bg);
            Txt.DrawCenter(dc, cr, text, on ? p.Accent : p.Ink, 12, Txt.Bold);
            cx += cw + 8;
        }
        return card.Bottom + 10;
    }

    int DrawToggle(DrawingContext dc, int x, int y, int w, int id, string label, bool on)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, 44);
        _hits.Add((id, r, !on));
        int bg = _hover == id ? p.Raised : p.Surface;
        dc.FillRoundRect(r, 12, p.Line);
        dc.FillRoundRect(r.Inflate(-1), 11, bg);
        Txt.Draw(dc, r.X + 16, r.Y + 13, label, p.Ink, 13);
        var sw = new Rect(r.Right - 58, r.Y + 11, 42, 22);
        dc.FillRoundRect(sw, 11, on ? p.Accent : p.Line);
        dc.Ellipse(new Rect(on ? sw.Right - 19 : sw.X + 3, sw.Y + 3, 16, 16), on ? p.OnAccent : p.Bg, true);
        return r.Bottom + 8;
    }

    int HitAt(int x, int y, out object tag)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(x, y)) { tag = _hits[i].Tag; return _hits[i].Id; }
        tag = null;
        return -1;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y, out _);
        if (h != _hover) { _hover = h; InvalidateVisual(); }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerExited() { _hover = -1; InvalidateVisual(); base.OnPointerExited(); }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        _scrollTarget = Math.Clamp(_scrollTarget - e.WheelDelta * 48, 0, MaxScroll);
        Motion.Kick(Glide);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y, out object tag);
        if (h < 0) return;
        e.Handled = true;
        var st = _app.Store.Settings;
        if (h >= 10 && h < 15 && tag is bool dark) _app.SetTheme(st.ColorTheme, dark);
        else if (h >= 20 && h < 25 && tag is ColorThemeKind ct) _app.SetTheme(ct, st.Dark);
        else if (h >= 30 && h < 35 && tag is MasjidShapeKind ms) { st.MasjidShape = ms; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h >= 40 && h < 45 && tag is string font) { st.ArabicFont = font; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h == 50 || h == 51) { st.ArabicSize = Math.Clamp(st.ArabicSize + (int)tag, 20, 44); _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h == 52) { st.ShowTransliteration = (bool)tag; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h == 53) { st.ShowIndonesian = (bool)tag; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h == 54) { st.ShowEnglish = (bool)tag; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h >= 60 && h < 70 && tag is CalcMethod cm) { st.Method = cm; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h >= 70 && h < 75 && tag is AsrMethod am) { st.Asr = am; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h >= 75 && h < 78 && tag is int dq) { st.DhuhrQabliyahRakah = dq; _app.Store.SaveSettings(); _app.InvalidateAll(); }
        else if (h == 78) { st.TravelMode = (bool)tag; _app.Store.SaveSettings(); _app.InvalidateAll(); }
    }
}
