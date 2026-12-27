using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Slaid.Core;

namespace Slaid.UI;

public sealed class SlaidWorkspace : Control
{
    readonly SlaidApp _app;
    readonly TextBox _titleBox;
    readonly TextBox _bodyBox;

    public bool Presenting { get; set; }
    bool _syncing;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 46;
    const int BottomH = 28;
    const int FilmW = 210;
    const int EditH = 128;

    public SlaidWorkspace(SlaidApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;

        _titleBox = new TextBox { Watermark = I18n.T("lbl.title"), Padding = new Thickness(9, 4), FontSize = 13 };
        _titleBox.TextChanged += tb => { if (_syncing) return; _app.Deck.Active.Title = tb.Text; InvalidateVisual(); };

        _bodyBox = new TextBox { AcceptsReturn = true, Watermark = I18n.T("lbl.body"), Padding = new Thickness(9, 5), FontSize = 12 };
        _bodyBox.TextChanged += tb => { if (_syncing) return; _app.Deck.Active.Body = tb.Text; InvalidateVisual(); };

        AddVisualChild(_titleBox);
        AddVisualChild(_bodyBox);
        SyncFromSlide();
    }

    public void SyncFromSlide()
    {
        _syncing = true;
        var s = _app.Deck.Active;
        _titleBox.Watermark = I18n.T("lbl.title");
        _bodyBox.Watermark = I18n.T("lbl.body");
        _titleBox.Text = s.Title ?? "";
        _bodyBox.Text = s.Body ?? "";
        _syncing = false;
        InvalidateVisual();
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Presenting)
        {
            _titleBox.Arrange(new Rect(-2000, -2000, 10, 10));
            _bodyBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int ex = bounds.X + FilmW + 14;
        int ew = Math.Max(200, bounds.Width - FilmW - 28);
        int ey = bounds.Bottom - BottomH - EditH + 8;
        _titleBox.Arrange(new Rect(ex, ey, ew, 30));
        _bodyBox.Arrange(new Rect(ex, ey + 36, ew, EditH - 50));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        if (Presenting)
        {
            RenderPresentMode(dc, b, p);
            return;
        }

        // ---- 1. TOP TOOLBAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 9, bh = 28;
        string brand = "Slaid";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 8;

        // Deck Themes
        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("deck.obsidian"), _app.Deck.Style == DeckTheme.Obsidian, "obsidian");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("deck.royal"),    _app.Deck.Style == DeckTheme.Sapphire, "sapphire");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("deck.ivory"),    _app.Deck.Style == DeckTheme.Ivory,    "ivory");
        tx += 8;

        // Layouts
        var act = _app.Deck.Active;
        tx = DrawBtn(dc, 20, tx, ty, bh, I18n.T("lay.hero"),    act.Layout == SlideLayout.Hero,    "0");
        tx = DrawBtn(dc, 21, tx, ty, bh, I18n.T("lay.bullets"), act.Layout == SlideLayout.Bullets, "1");
        tx = DrawBtn(dc, 22, tx, ty, bh, I18n.T("lay.metrics"), act.Layout == SlideLayout.Metrics, "2");
        tx = DrawBtn(dc, 23, tx, ty, bh, I18n.T("lay.quote"),   act.Layout == SlideLayout.Quote,   "3");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.html"), false, "html");
        rx = DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");
        DrawRightBtn(dc, 44, rx, ty, bh, I18n.T("btn.present"), true, "present");

        // ---- 2. LEFT FILMSTRIP SIDEBAR ----
        int bodyY = b.Y + TopBarH;
        int bodyH = b.Height - TopBarH - BottomH;
        var filmR = new Rect(b.X, bodyY, FilmW, bodyH);
        dc.FillRect(filmR, p.Surface);
        dc.Line(filmR.Right - 1, filmR.Y, filmR.Right - 1, filmR.Bottom, p.Line);

        Txt.Draw(dc, filmR.X + 12, filmR.Y + 10, I18n.T("lbl.slides"), p.Gold, 10, Txt.Bold);
        var addR = new Rect(filmR.Right - 66, filmR.Y + 6, 56, 22);
        _hits.Add((50, addR, "add"));
        dc.FillRoundRect(addR, 6, p.Accent);
        Txt.DrawCenter(dc, addR, I18n.T("btn.add"), p.OnAccent, 10, Txt.Bold);

        int sy = filmR.Y + 36;
        for (int i = 0; i < _app.Deck.Slides.Count && sy + 76 < filmR.Bottom - 32; i++)
        {
            var sl = _app.Deck.Slides[i];
            bool isSel = i == _app.Deck.ActiveIndex;
            var tr = new Rect(filmR.X + 10, sy, FilmW - 20, 72);
            _hits.Add((100 + i, tr, i.ToString()));
            dc.FillRoundRect(tr, 9, isSel ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(tr, 9, isSel ? p.Accent : p.Line, isSel ? 2 : 1);
            Txt.Draw(dc, tr.X + 10, tr.Y + 8, $"#{i + 1} · {sl.Layout}", isSel ? p.Gold : p.Muted, 10, Txt.Bold);
            Txt.Draw(dc, tr.X + 10, tr.Y + 26, Txt.Fit(sl.Title, tr.Width - 20, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, tr.X + 10, tr.Y + 46, Txt.Fit(sl.Subtitle, tr.Width - 20, 10), p.Muted, 10);
            sy += 80;
        }

        // Delete button at bottom of sidebar
        if (_app.Deck.Slides.Count > 1)
        {
            var delR = new Rect(filmR.X + 12, filmR.Bottom - 32, FilmW - 24, 24);
            _hits.Add((51, delR, "del"));
            dc.FillRoundRect(delR, 6, p.Bg); dc.StrokeRoundRect(delR, 6, p.Line, 1);
            Txt.DrawCenter(dc, delR, I18n.T("btn.del"), p.Muted, 11, Txt.Bold);
        }

        // ---- 3. MAIN 16:9 SKIA SLIDE STAGE ----
        var stageR = new Rect(b.X + FilmW, bodyY, b.Width - FilmW, bodyH - EditH);
        int maxW = stageR.Width - 36;
        int maxH = stageR.Height - 24;
        int sw = Math.Min(maxW, maxH * 16 / 9);
        int sh = sw * 9 / 16;
        int sx = stageR.X + (stageR.Width - sw) / 2;
        int slideY = stageR.Y + (stageR.Height - sh) / 2;

        dc.FillRoundRect(new Rect(sx - 3, slideY - 3, sw + 6, sh + 6), 10, p.Line);
        var bmp = SlideArt.RenderSlide(act, _app.Deck.ActiveIndex + 1, _app.Deck.Slides.Count, _app.Deck.Style, sw, sh);
        if (bmp != null) dc.DrawImage(bmp, sx, slideY);

        // ---- 4. BOTTOM EDITOR STRIP ----
        int editY = b.Bottom - BottomH - EditH;
        dc.Line(b.X + FilmW, editY, b.Right, editY, p.Line);

        // ---- 5. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        string notes = $"{I18n.T("lbl.notes")}: {Txt.Fit(act.SpeakerNotes, b.Width - 260, 11)}";
        Txt.Draw(dc, b.X + 14, by + 7, notes, p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderPresentMode(DrawingContext dc, Rect b, SlaidPalette p)
    {
        dc.FillRect(b, 0x050908);
        int maxW = b.Width - 32, maxH = b.Height - 64;
        int sw = Math.Min(maxW, maxH * 16 / 9);
        int sh = sw * 9 / 16;
        int sx = b.X + (b.Width - sw) / 2;
        int sy = b.Y + (b.Height - 44 - sh) / 2;

        var bmp = SlideArt.RenderSlide(_app.Deck.Active, _app.Deck.ActiveIndex + 1, _app.Deck.Slides.Count, _app.Deck.Style, sw, sh);
        if (bmp != null) dc.DrawImage(bmp, sx, sy);

        // Presenter control bar at bottom
        int cy = b.Bottom - 38;
        int cx = b.X + b.Width / 2;
        DrawBtn(dc, 60, cx - 150, cy, 28, "◀", false, "prev");
        Txt.DrawCenter(dc, new Rect(cx - 108, cy, 84, 28), $"{_app.Deck.ActiveIndex + 1} / {_app.Deck.Slides.Count}", p.Gold, 13, Txt.Bold);
        DrawBtn(dc, 61, cx - 20, cy, 28, "▶", false, "next");
        DrawBtn(dc, 62, cx + 32, cy, 28, I18n.T("btn.exit_pres"), true, "exit");
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 14;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 4;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 14;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        return rightX - w - 5;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        foreach (var h in _hits)
            if (h.R.Contains(e.X, e.Y)) { HandleCmd(h.Id, h.Arg); e.Handled = true; return; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Keys.F5) { Presenting = true; _app.W.UpdateLayout(); InvalidateVisual(); e.Handled = true; }
        else if (e.Key == Keys.Escape && Presenting) { Presenting = false; _app.W.UpdateLayout(); InvalidateVisual(); e.Handled = true; }
        else if (Presenting && (e.Key == Keys.Right || e.Key == Keys.Space)) { HandleCmd(61, "next"); e.Handled = true; }
        else if (Presenting && e.Key == Keys.Left) { HandleCmd(60, "prev"); e.Handled = true; }
    }

    public void HandleCmd(int id, string arg)
    {
        if (id >= 100 && id < 200 && int.TryParse(arg, out int si))
        {
            _app.Deck.ActiveIndex = Math.Clamp(si, 0, _app.Deck.Slides.Count - 1);
            SyncFromSlide(); return;
        }
        if (id >= 20 && id <= 23 && int.TryParse(arg, out int lay))
        {
            _app.Deck.Active.Layout = (SlideLayout)lay;
            InvalidateVisual(); return;
        }
        switch (id)
        {
            case 10: _app.Deck.Style = DeckTheme.Obsidian; InvalidateVisual(); break;
            case 11: _app.Deck.Style = DeckTheme.Sapphire; InvalidateVisual(); break;
            case 12: _app.Deck.Style = DeckTheme.Ivory;    InvalidateVisual(); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: _app.ExportHtml(); break;
            case 43: _app.SaveDeck(); break;
            case 44: Presenting = true;  _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 62: Presenting = false; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 60: _app.Deck.ActiveIndex = Math.Max(0, _app.Deck.ActiveIndex - 1); SyncFromSlide(); break;
            case 61: _app.Deck.ActiveIndex = Math.Min(_app.Deck.Slides.Count - 1, _app.Deck.ActiveIndex + 1); SyncFromSlide(); break;
            case 50: _app.Deck.AddSlide(I18n.IsEn); SyncFromSlide(); _app.ShowToast(I18n.T("toast.added")); break;
            case 51: if (_app.Deck.DeleteActive()) SyncFromSlide(); break;
        }
    }
}
