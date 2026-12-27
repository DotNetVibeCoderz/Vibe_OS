using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using JurnalHarian.Core;

namespace JurnalHarian.UI;

public sealed class JurnalWorkspace : Control
{
    readonly JurnalApp _app;
    readonly TextBox _titleBox;
    readonly TextBox _gratBox;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 50;
    const int BottomH = 28;
    const int SideW = 286;

    public JurnalWorkspace(JurnalApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _titleBox = new TextBox { Padding = new Thickness(9, 4), FontSize = 14 };
        _gratBox  = new TextBox { Padding = new Thickness(9, 4), FontSize = 12 };
        AddVisualChild(_titleBox);
        AddVisualChild(_gratBox);
        SyncEditors();
    }

    public void SyncEditors()
    {
        var cur = _app.Selected;
        _titleBox.Text = cur?.Title ?? "";
        _gratBox.Text = cur?.Gratitude ?? "";
    }

    public void ApplyBoxesToSelected()
    {
        var cur = _app.Selected;
        if (cur == null) return;
        cur.Title = _titleBox.Text;
        cur.Gratitude = _gratBox.Text;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int mx = bounds.X + 14 + SideW + 14;
        int mw = Math.Max(340, bounds.Right - mx - 14);
        int top = bounds.Y + TopBarH + 12;
        _titleBox.Arrange(new Rect(mx + 18, top + 90, mw - 36, 32));
        _gratBox.Arrange(new Rect(mx + 18, top + 150, mw - 36, 32));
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
        int bw = 116;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "JurnalHarian", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.NewEntry, true, "new");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.SaveBtn, false, "save");
        DrawBtn(dc, 12, tx, ty, bh, I18n.ExportMd, false, "export");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(body.X + 14, sy, SideW, sh);
        var mainR = new Rect(sideR.Right + 14, sy, Math.Max(340, body.Right - sideR.Right - 28), sh);

        RenderSidebar(dc, sideR, p);
        RenderEditor(dc, mainR, p);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.FooterNote, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{_app.Book.Entries.Count} entries · {_app.Book.TotalWords()}{I18n.WordsSuffix} · {I18n.StreakLbl}: {_app.Book.Entries.Count}d";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Emerald : p.Muted, 11, Txt.Mono);
    }

    void RenderSidebar(DrawingContext dc, Rect r, JournalPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int x = r.X + 12, w = r.Width - 24, y = r.Y + 12;
        Txt.Draw(dc, x, y, I18n.EntriesSec, p.Muted, 10, Txt.Bold);
        y += 18;

        // Mood filter strip
        int fx = x;
        fx = DrawBtn(dc, 60, fx, y, 22, I18n.FilterAll, !_app.MoodFilter.HasValue, "flt:all");
        JournalMood[] moods = { JournalMood.Joyful, JournalMood.Calm, JournalMood.Focused, JournalMood.Reflective };
        for (int i = 0; i < moods.Length; i++)
        {
            if (fx + 44 > x + w) break;
            fx = DrawBtn(dc, 61 + i, fx, y, 22, I18n.MoodTag(moods[i]), _app.MoodFilter == moods[i], $"flt:{(int)moods[i]}");
        }
        y += 32;

        // Timeline entries list
        var list = _app.Book.Filter(_app.MoodFilter);
        int maxH = r.Bottom - y - 64;
        for (int i = 0; i < list.Count; i++)
        {
            if ((i + 1) * 68 > maxH) break;
            var e = list[i];
            bool sel = e == _app.Selected;
            bool hov = _hoverId == 100 + i;
            int mc = JournalBook.MoodColor(e.Mood);
            var er = new Rect(x, y, w, 62);
            dc.FillRoundRect(er, 9, sel ? p.AccentSoft : (hov ? p.Raised : p.Bg));
            dc.StrokeRoundRect(er, 9, sel ? mc : p.LineSoft, sel ? 2 : 1);

            dc.FillRoundRect(new Rect(er.X + 4, er.Y + 10, 4, er.Height - 20), 2, mc);
            Txt.Draw(dc, er.X + 14, er.Y + 7, e.Date, p.Muted, 10, Txt.Mono);

            string tag = I18n.MoodName(e.Mood);
            int tw = Txt.Width(tag, 9, Txt.Bold);
            Txt.Draw(dc, er.Right - tw - 10, er.Y + 7, tag, mc, 9, Txt.Bold);

            Txt.Draw(dc, er.X + 14, er.Y + 23, Txt.Fit(e.Title, er.Width - 24, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, er.X + 14, er.Y + 41, Txt.Fit(e.Body, er.Width - 24, 10), p.Muted, 10);

            _hits.Add((100 + i, er, $"sel:{_app.Book.Entries.IndexOf(e)}"));
            y += 68;
        }

        // Mood Spectrum bar at bottom of sidebar
        int by = r.Bottom - 54;
        dc.Line(x, by, x + w, by, p.LineSoft);
        Txt.Draw(dc, x, by + 8, I18n.MoodDist, p.Muted, 9, Txt.Bold);
        var barR = new Rect(x, by + 25, w, 14);
        dc.FillRoundRect(barR, 5, p.Raised);
        int bx = barR.X;
        int total = Math.Max(1, _app.Book.Entries.Count);
        foreach (JournalMood m in Enum.GetValues(typeof(JournalMood)))
        {
            int cnt = 0;
            foreach (var e in _app.Book.Entries) if (e.Mood == m) cnt++;
            if (cnt == 0) continue;
            int seg = Math.Max(8, barR.Width * cnt / total);
            dc.FillRect(new Rect(bx, barR.Y + 2, Math.Min(seg, barR.Right - bx), barR.Height - 4), JournalBook.MoodColor(m));
            bx += seg;
        }
        dc.StrokeRoundRect(barR, 5, p.Line, 1);
    }

    void RenderEditor(DrawingContext dc, Rect r, JournalPalette p)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        var cur = _app.Selected;
        if (cur == null) return;
        int x = r.X + 18, w = r.Width - 36, y = r.Y + 14;

        // Date + Mood selector row
        Txt.Draw(dc, x, y, $"{cur.Date}  ·  {cur.WordCount()}{I18n.WordsSuffix}", p.Accent, 13, Txt.Mono);
        DrawBtn(dc, 75, r.Right - 154, y - 3, 26, I18n.ApplyEdit, true, "apply");
        y += 26;

        // 5 Mood pills
        int mx = x;
        foreach (JournalMood m in Enum.GetValues(typeof(JournalMood)))
        {
            bool act = cur.Mood == m;
            string lbl = I18n.MoodName(m);
            int mw = Txt.Width(lbl, 11, Txt.Bold) + 18;
            var mr = new Rect(mx, y, mw, 26);
            int mc = JournalBook.MoodColor(m);
            dc.FillRoundRect(mr, 13, act ? mc : p.Raised);
            dc.StrokeRoundRect(mr, 13, act ? mc : p.LineSoft, 1);
            Txt.DrawCenter(dc, mr, lbl, act ? 0x110E0C : p.Sub, 11, Txt.Bold);
            _hits.Add((200 + (int)m, mr, $"mood:{(int)m}"));
            mx += mw + 7;
        }

        // Labels right above the arranged TextBoxes (y+90 and y+150)
        Txt.Draw(dc, x, r.Y + 72, I18n.TitleLbl, p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, x, r.Y + 132, I18n.GratitudeLbl, p.Muted, 10, Txt.Bold);

        // Editorial Reflection Card (warm reading typography below TextBoxes!)
        int cardY = r.Y + 196;
        var refCard = new Rect(x, cardY, w, r.Bottom - cardY - 18);
        dc.FillRoundRect(refCard, 12, p.Raised);
        dc.StrokeRoundRect(refCard, 12, p.Line, 1);

        int ry = refCard.Y + 14;
        Txt.Draw(dc, refCard.X + 16, ry, I18n.BodyLbl, p.Muted, 10, Txt.Bold);
        ry += 22;

        // Big warm serif-style editorial headline + wrapped reflection paragraphs
        Txt.Draw(dc, refCard.X + 16, ry, Txt.Fit(cur.Title, refCard.Width - 32, 18, Txt.Bold), p.Ink, 18, Txt.Bold);
        ry += 30;

        foreach (var line in WrapText(cur.Body, refCard.Width - 32, 13))
        {
            if (ry + 20 > refCard.Bottom - 54) break;
            Txt.Draw(dc, refCard.X + 16, ry, line, p.Sub, 13);
            ry += 21;
        }

        // Gratitude Callout strip inside reading card
        if (refCard.Bottom - 52 > ry)
        {
            var gr = new Rect(refCard.X + 16, refCard.Bottom - 46, refCard.Width - 32, 32);
            dc.FillRoundRect(gr, 8, p.AccentSoft);
            dc.StrokeRoundRect(gr, 8, p.Accent, 1);
            Txt.Draw(dc, gr.X + 12, gr.Y + 8, Txt.Fit($"* {cur.Gratitude}", gr.Width - 24, 12, Txt.Bold), p.Accent, 12, Txt.Bold);
        }
    }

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
        int w = Txt.Width(label, 10, Txt.Bold) + 14;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 10, Txt.Bold);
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
        else if (arg == "lang") { _app.ToggleLang(); SyncEditors(); }
        else if (arg == "save") { ApplyBoxesToSelected(); _app.SaveJrn(); }
        else if (arg == "export") { ApplyBoxesToSelected(); _app.ExportMd(); }
        else if (arg == "apply") { ApplyBoxesToSelected(); InvalidateVisual(); }
        else if (arg == "new") { _app.CreateQuickEntry(); SyncEditors(); }
        else if (arg == "flt:all") { _app.MoodFilter = null; InvalidateVisual(); }
        else if (arg.StartsWith("flt:") && int.TryParse(arg.Substring(4), out int fm)) { _app.MoodFilter = (JournalMood)fm; InvalidateVisual(); }
        else if (arg.StartsWith("sel:") && int.TryParse(arg.Substring(4), out int si)) { _app.SelectIndex(si); SyncEditors(); }
        else if (arg.StartsWith("mood:") && int.TryParse(arg.Substring(5), out int mi) && _app.Selected != null) { _app.Selected.Mood = (JournalMood)mi; InvalidateVisual(); }
    }
}
