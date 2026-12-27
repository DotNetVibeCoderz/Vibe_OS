using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Naskah.Core;

namespace Naskah.UI;

public enum ViewMode { Split, Edit, Preview }

/// <summary>
/// Dual-pane WYSIWYG document workspace: rich Markdown editor on left + live A4 Skia paper preview on right.
/// </summary>
public sealed class NaskahWorkspace : Control
{
    readonly NaskahApp _app;
    readonly TextBox _editor;

    public ViewMode Mode { get; set; } = ViewMode.Split;
    bool _syncing;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 46;
    const int SubBarH = 26;
    const int BottomH = 32;

    public NaskahWorkspace(NaskahApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _editor = new TextBox
        {
            AcceptsReturn = true,
            Watermark = I18n.T("editor.hint"),
            Padding = new Thickness(12, 10),
            FontSize = 14
        };
        _editor.TextChanged += tb =>
        {
            if (_syncing) return;
            _app.Doc.Body = tb.Text;
            InvalidateVisual();
        };
        AddVisualChild(_editor);
        SyncFromDoc();
    }

    public void SyncFromDoc()
    {
        _syncing = true;
        _editor.Watermark = I18n.T("editor.hint");
        _editor.Text = _app.Doc.Body ?? "";
        _syncing = false;
        InvalidateVisual();
    }

    public void InsertSnippet(string snippet)
    {
        string cur = _app.Doc.Body ?? "";
        if (cur.Length > 0 && !cur.EndsWith("\n")) cur += "\n";
        _app.Doc.Body = cur + snippet;
        SyncFromDoc();
        _app.ShowToast(I18n.T("toast.inserted"));
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int bodyY = bounds.Y + TopBarH + SubBarH;
        int bodyH = Math.Max(80, bounds.Height - TopBarH - SubBarH - BottomH);
        if (Mode == ViewMode.Preview)
        {
            _editor.Arrange(new Rect(-2000, -2000, 10, 10));
        }
        else
        {
            int edW = Mode == ViewMode.Edit ? bounds.Width - 20 : (bounds.Width / 2) - 16;
            _editor.Arrange(new Rect(bounds.X + 10, bodyY + 6, Math.Max(140, edW), Math.Max(80, bodyH - 12)));
        }
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();

        dc.FillRect(b, p.Bg);

        // ---- 1. TOP TOOLBAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 9, bh = 28;
        string brand = "Naskah";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        // Templates
        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tpl.report"), _app.Doc.TemplateKey == "report", "report");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tpl.letter"), _app.Doc.TemplateKey == "letter", "letter");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("tpl.cv"),     _app.Doc.TemplateKey == "cv",     "cv");
        tx += 6;

        // Quick Markdown format buttons
        tx = DrawBtn(dc, 20, tx, ty, bh, "H1", false, "# Judul Bagian\n");
        tx = DrawBtn(dc, 21, tx, ty, bh, "H2", false, "## Subbagian\n");
        tx = DrawBtn(dc, 22, tx, ty, bh, "B",  false, "**Teks Penting** ");
        tx = DrawBtn(dc, 23, tx, ty, bh, "•",  false, "- Poin baru\n");
        tx = DrawBtn(dc, 24, tx, ty, bh, "”",  false, "> Kutipan ringkas\n");
        tx = DrawBtn(dc, 25, tx, ty, bh, "⊞",  false, "| Kolom A | Kolom B |\n|---|---|\n| Data 1 | Data 2 |\n");

        // Right utilities: ViewMode, Save, HTML, Lang, Theme
        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.html"), false, "html");
        rx = DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");
        rx = DrawRightBtn(dc, 44, rx, ty, bh, Mode switch { ViewMode.Edit => I18n.T("view.edit"), ViewMode.Preview => I18n.T("view.preview"), _ => I18n.T("view.split") }, true, "view");

        // ---- 2. SUB-HEADER BAR ----
        int sy = b.Y + TopBarH;
        dc.FillRect(new Rect(b.X, sy, b.Width, SubBarH), p.Raised);
        dc.Line(b.X, sy + SubBarH - 1, b.Right, sy + SubBarH - 1, p.Line);

        int splitX = b.X + b.Width / 2;
        if (Mode != ViewMode.Preview)
            Txt.Draw(dc, b.X + 14, sy + 6, I18n.T("pane.editor"), p.Muted, 11, Txt.Bold);
        if (Mode != ViewMode.Edit)
        {
            int px = Mode == ViewMode.Preview ? b.X + 14 : splitX + 14;
            Txt.Draw(dc, px, sy + 6, I18n.T("pane.preview"), p.Gold, 11, Txt.Bold);
        }

        // ---- 3. MAIN BODY (EDITOR + A4 SKIA PREVIEW) ----
        int bodyY = sy + SubBarH;
        int bodyH = Math.Max(80, b.Height - TopBarH - SubBarH - BottomH);
        if (Mode == ViewMode.Split)
            dc.Line(splitX, sy, splitX, b.Bottom - BottomH, p.Line);

        if (Mode != ViewMode.Edit)
        {
            int prevX = Mode == ViewMode.Preview ? b.X : splitX + 1;
            int prevW = Mode == ViewMode.Preview ? b.Width : b.Right - splitX - 1;
            var bmp = PageArt.RenderA4(_app.Doc, prevW, bodyH, p);
            if (bmp != null) dc.DrawImage(bmp, prevX, bodyY);
        }

        // ---- 4. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);

        var st = _app.Doc.ComputeStats();
        string leftStats = $"{st.Words} {I18n.T("stat.words")}   ·   {st.Chars} {I18n.T("stat.chars")}   ·   {st.Lines} {I18n.T("stat.lines")}   ·   ~{st.ReadingMinutes} {I18n.T("stat.read")}";
        Txt.Draw(dc, b.X + 14, by + 9, leftStats, p.Muted, 11);

        string rightInfo = !string.IsNullOrEmpty(_app.ToastText) ? _app.ToastText : _app.Doc.Title;
        int rw = Txt.Width(rightInfo, 11, Txt.Bold);
        Txt.Draw(dc, b.Right - rw - 14, by + 9, rightInfo, !string.IsNullOrEmpty(_app.ToastText) ? p.Gold : p.Accent, 11, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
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
        {
            if (h.R.Contains(e.X, e.Y))
            {
                HandleCmd(h.Id, h.Arg);
                e.Handled = true;
                return;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    public void HandleCmd(int id, string arg)
    {
        switch (id)
        {
            case 10: case 11: case 12: _app.LoadTemplate(arg); break;
            case 20: case 21: case 22: case 23: case 24: case 25: InsertSnippet(arg); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: _app.ExportHtml(); break;
            case 43: _app.SaveMarkdown(); break;
            case 44:
                Mode = (ViewMode)(((int)Mode + 1) % 3);
                InvalidateMeasure();
                InvalidateVisual();
                _app.W.UpdateLayout();
                break;
        }
    }
}
