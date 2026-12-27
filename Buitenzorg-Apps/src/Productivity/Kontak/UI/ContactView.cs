using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Kontak.Core;

namespace Kontak.UI;

public sealed class ContactWorkspace : Control
{
    readonly ContactApp _app;
    readonly TextBox _searchBox;
    readonly TextBox _nameBox;
    readonly TextBox _phoneBox;
    readonly TextBox _emailBox;
    readonly TextBox _orgBox;

    public ContactGroup ActiveGroup { get; set; } = ContactGroup.All;
    public int SelectedId { get; set; }
    public bool Adding { get; set; }
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int NavW = 192;
    const int ListW = 288;

    public ContactWorkspace(ContactApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;

        _searchBox = new TextBox { Watermark = I18n.T("lbl.search"), Padding = new Thickness(9, 4), FontSize = 12 };
        _nameBox   = new TextBox { Watermark = "Budi Pratama", Padding = new Thickness(9, 4), FontSize = 13 };
        _phoneBox  = new TextBox { Watermark = "+62 812-0000-0000", Padding = new Thickness(9, 4), FontSize = 13 };
        _emailBox  = new TextBox { Watermark = "nama@buitenzorg.os", Padding = new Thickness(9, 4), FontSize = 13 };
        _orgBox    = new TextBox { Watermark = "Gravicode Studios", Padding = new Thickness(9, 4), FontSize = 13 };
        _searchBox.TextChanged += _ => InvalidateVisual();

        AddVisualChild(_searchBox);
        AddVisualChild(_nameBox);
        AddVisualChild(_phoneBox);
        AddVisualChild(_emailBox);
        AddVisualChild(_orgBox);
        SelectFirst();
    }

    public void RefreshWatermark() => _searchBox.Watermark = I18n.T("lbl.search");

    public void SelectFirst()
    {
        var list = _app.Book.Filter(ActiveGroup, _searchBox.Text);
        SelectedId = list.Count > 0 ? list[0].Id : -1;
    }

    public void StartAdd(string name = "", string phone = "", string email = "", string org = "")
    {
        Adding = true;
        _nameBox.Text = name; _phoneBox.Text = phone; _emailBox.Text = email; _orgBox.Text = org;
        _app.W.UpdateLayout();
        InvalidateVisual();
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int lx = bounds.X + 12 + NavW + 10;
        _searchBox.Arrange(new Rect(lx + 10, bounds.Y + TopBarH + 20, ListW - 20, 32));

        if (!Adding)
        {
            _nameBox.Arrange(new Rect(-2000, -2000, 10, 10));
            _phoneBox.Arrange(new Rect(-2000, -2000, 10, 10));
            _emailBox.Arrange(new Rect(-2000, -2000, 10, 10));
            _orgBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int rx = lx + ListW + 10;
        int rw = Math.Max(260, bounds.Right - rx - 12);
        int ry = bounds.Y + TopBarH + 12;
        _nameBox.Arrange(new Rect(rx + 20, ry + 72, rw - 40, 32));
        _phoneBox.Arrange(new Rect(rx + 20, ry + 138, rw - 40, 32));
        _emailBox.Arrange(new Rect(rx + 20, ry + 204, rw - 40, 32));
        _orgBox.Arrange(new Rect(rx + 20, ry + 270, rw - 40, 32));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var bk = _app.Book;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "Kontak";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("btn.add"), true, "add");
        if (!Adding)
        {
            tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("btn.star"),   false, "star");
            DrawBtn(dc, 12, tx, ty, bh, I18n.T("btn.delete"), false, "del");
        }

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.vcf"), false, "vcf");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");

        // ---- 2. 3-PANE DIRECTORY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;

        var navR  = new Rect(body.X + 12, sy, NavW, sh);
        var listR = new Rect(navR.Right + 10, sy, ListW, sh);
        var detR  = new Rect(listR.Right + 10, sy, Math.Max(260, body.Right - listR.Right - 22), sh);

        RenderGroups(dc, navR, p);
        var items = bk.Filter(ActiveGroup, _searchBox.Text);
        RenderList(dc, listR, items, p);
        if (Adding) RenderAddForm(dc, detR, p);
        else RenderDetail(dc, detR, items, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{bk.Items.Count} contacts · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderGroups(DrawingContext dc, Rect r, ContactPalette p)
    {
        var bk = _app.Book;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 12;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.groups"), p.Muted, 10, Txt.Bold);
        y += 20;

        (ContactGroup grp, string key)[] groups =
        {
            (ContactGroup.All,       "grp.all"),
            (ContactGroup.Starred,   "grp.starred"),
            (ContactGroup.Work,      "grp.work"),
            (ContactGroup.Family,    "grp.family"),
            (ContactGroup.Community, "grp.community"),
        };

        for (int i = 0; i < groups.Length; i++)
        {
            var (grp, key) = groups[i];
            bool act = ActiveGroup == grp;
            var gr = new Rect(r.X + 10, y, r.Width - 20, 34);
            dc.FillRoundRect(gr, 8, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(gr, 8, act ? p.Accent : p.LineSoft, 1);
            Txt.Draw(dc, gr.X + 10, gr.Y + 9, I18n.T(key), act ? p.Accent : p.Ink, 12, act ? Txt.Bold : Txt.Regular);

            int cnt = bk.CountGroup(grp);
            var br = new Rect(gr.Right - 28, gr.Y + 7, 20, 20);
            dc.FillRoundRect(br, 10, grp == ContactGroup.Starred ? p.Gold : p.Raised);
            Txt.DrawCenter(dc, br, cnt.ToString(), grp == ContactGroup.Starred ? p.OnAccent : p.Ink, 10, Txt.Bold);
            _hits.Add((100 + i, gr, $"grp:{(int)grp}"));
            y += 40;
        }

        // Stats box at bottom
        var statR = new Rect(r.X + 10, r.Bottom - 78, r.Width - 20, 66);
        dc.FillRoundRect(statR, 10, p.Raised);
        dc.StrokeRoundRect(statR, 10, p.LineSoft, 1);
        Txt.Draw(dc, statR.X + 10, statR.Y + 8, I18n.T("sec.summary"), p.Gold, 9, Txt.Bold);
        Txt.Draw(dc, statR.X + 10, statR.Y + 26, $"{bk.Items.Count} Total · {bk.CountGroup(ContactGroup.Starred)} *", p.Ink, 12, Txt.Bold);
        Txt.Draw(dc, statR.X + 10, statR.Y + 44, "RFC 2426 vCard 3.0", p.Accent, 10);
    }

    void RenderList(DrawingContext dc, Rect r, List<ContactItem> items, ContactPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 48;
        if (items.Count == 0) { Txt.Draw(dc, r.X + 14, y + 14, I18n.T("lbl.empty"), p.Muted, 12); return; }

        foreach (var c in items)
        {
            if (y + 62 > r.Bottom - 8) break;
            bool sel = c.Id == SelectedId && !Adding;
            var cr = new Rect(r.X + 8, y, r.Width - 16, 56);
            dc.FillRoundRect(cr, 9, sel ? p.Raised : p.Bg);
            dc.StrokeRoundRect(cr, 9, sel ? c.AvatarRgb : p.LineSoft, sel ? 2 : 1);

            var av = new Rect(cr.X + 10, cr.Y + 10, 36, 36);
            dc.FillRoundRect(av, 18, c.AvatarRgb);
            Txt.DrawCenter(dc, av, c.Initials, 0xFFFFFF, 13, Txt.Bold);

            Txt.Draw(dc, av.Right + 10, cr.Y + 10, Txt.Fit(c.Name, cr.Width - 82, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, av.Right + 10, cr.Y + 28, Txt.Fit($"{c.Role} · {c.Org}", cr.Width - 68, 10), p.Muted, 10);
            if (c.Starred) Txt.Draw(dc, cr.Right - 20, cr.Y + 10, "*", p.Gold, 15, Txt.Bold);

            _hits.Add((200 + c.Id, cr, $"sel:{c.Id}"));
            y += 62;
        }
    }

    void RenderDetail(DrawingContext dc, Rect r, List<ContactItem> items, ContactPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        var c = items.Find(x => x.Id == SelectedId) ?? (items.Count > 0 ? items[0] : null);
        if (c == null) { Txt.DrawCenter(dc, r, I18n.T("lbl.empty"), p.Muted, 13); return; }

        // Hero header card
        var heroR = new Rect(r.X + 16, r.Y + 16, r.Width - 32, 92);
        dc.FillRoundRect(heroR, 12, p.Raised);
        dc.StrokeRoundRect(heroR, 12, c.AvatarRgb, 1);

        var av = new Rect(heroR.X + 16, heroR.Y + 16, 60, 60);
        dc.FillRoundRect(av, 30, c.AvatarRgb);
        Txt.DrawCenter(dc, av, c.Initials, 0xFFFFFF, 22, Txt.Bold);

        Txt.Draw(dc, av.Right + 16, heroR.Y + 18, c.Name + (c.Starred ? "  *" : ""), p.Ink, 19, Txt.Bold);
        Txt.Draw(dc, av.Right + 16, heroR.Y + 44, $"{c.Role}  —  {c.Org}", c.AvatarRgb, 12, Txt.Bold);
        Txt.Draw(dc, av.Right + 16, heroR.Y + 64, c.City, p.Muted, 11);

        // Info Grid
        int y = heroR.Bottom + 14;
        int x = r.X + 16, w = r.Width - 32, hw = (w - 12) / 2;
        DrawField(dc, new Rect(x, y, hw, 62), I18n.T("lbl.phone"), c.Phone, p.Accent, p);
        DrawField(dc, new Rect(x + hw + 12, y, hw, 62), I18n.T("lbl.email"), c.Email, p.Cyan, p);
        y += 74;

        DrawField(dc, new Rect(x, y, hw, 62), I18n.T("lbl.org"), $"{c.Org} ({c.Role})", p.Ink, p);
        DrawField(dc, new Rect(x + hw + 12, y, hw, 62), I18n.T("lbl.city"), $"{c.City} · {c.Birthday}", p.Gold, p);
        y += 74;

        // Notes Card
        var noteR = new Rect(x, y, w, Math.Max(90, r.Bottom - y - 16));
        dc.FillRoundRect(noteR, 10, p.Bg);
        dc.StrokeRoundRect(noteR, 10, p.LineSoft, 1);
        Txt.Draw(dc, noteR.X + 14, noteR.Y + 10, I18n.T("lbl.notes"), p.Muted, 10, Txt.Bold);
        int ny = noteR.Y + 30;
        foreach (string ln in Txt.Wrap(c.Notes, noteR.Width - 28, 12))
        {
            Txt.Draw(dc, noteR.X + 14, ny, ln, p.Sub, 12);
            ny += 20;
        }
    }

    static void DrawField(DrawingContext dc, Rect r, string lbl, string val, int col, ContactPalette p)
    {
        dc.FillRoundRect(r, 10, p.Bg);
        dc.StrokeRoundRect(r, 10, p.LineSoft, 1);
        Txt.Draw(dc, r.X + 12, r.Y + 10, lbl, p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 12, r.Y + 30, Txt.Fit(val, r.Width - 24, 13, Txt.Bold), col, 13, Txt.Bold);
    }

    void RenderAddForm(DrawingContext dc, Rect r, ContactPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Accent, 2);

        Txt.Draw(dc, r.X + 20, r.Y + 16, I18n.T("sec.new"), p.Accent, 14, Txt.Bold);
        Txt.Draw(dc, r.X + 20, r.Y + 52, I18n.T("lbl.name"), p.Muted, 11, Txt.Bold);
        Txt.Draw(dc, r.X + 20, r.Y + 118, I18n.T("lbl.phone_in"), p.Muted, 11, Txt.Bold);
        Txt.Draw(dc, r.X + 20, r.Y + 184, I18n.T("lbl.email_in"), p.Muted, 11, Txt.Bold);
        Txt.Draw(dc, r.X + 20, r.Y + 250, I18n.T("lbl.org_in"), p.Muted, 11, Txt.Bold);

        int bx = r.X + 20, by = r.Y + 324;
        bx = DrawBtn(dc, 300, bx, by, 32, I18n.T("btn.save_new"), true,  "do:save");
        DrawBtn(dc, 301, bx, by, 32, I18n.T("btn.cancel"), false, "do:cancel");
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

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { nh = _hits[i].Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { HandleCmd(_hits[i].Arg); e.Handled = true; return; }
    }

    void HandleCmd(string arg)
    {
        var bk = _app.Book;
        if (arg == "add") StartAdd();
        else if (arg == "star")
        {
            var cur = bk.Items.Find(x => x.Id == SelectedId);
            if (cur != null) { cur.Starred = !cur.Starred; _app.SaveAll(); }
        }
        else if (arg == "del") { bk.DeleteById(SelectedId); _app.SaveAll(); SelectFirst(); }
        else if (arg == "do:save")
        {
            string nm = string.IsNullOrWhiteSpace(_nameBox.Text) ? "Kontak Baru" : _nameBox.Text.Trim();
            var added = bk.Add(ContactGroup.Work, nm, "Member", string.IsNullOrWhiteSpace(_orgBox.Text) ? "Buitenzorg" : _orgBox.Text.Trim(),
                string.IsNullOrWhiteSpace(_phoneBox.Text) ? "+62 812-0000" : _phoneBox.Text.Trim(),
                string.IsNullOrWhiteSpace(_emailBox.Text) ? "user@buitenzorg.os" : _emailBox.Text.Trim(),
                "Bogor", "2000-01-01", "Added via Kontak", 0x38BDF8, false);
            Adding = false; SelectedId = added.Id; _app.SaveAll(); _app.W.UpdateLayout();
            _app.ShowToast(I18n.T("toast.added"));
        }
        else if (arg == "do:cancel") { Adding = false; _app.W.UpdateLayout(); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveAll();
        else if (arg == "vcf") _app.ExportVcf();
        else if (arg.StartsWith("grp:") && int.TryParse(arg.Substring(4), out int gi))
        {
            ActiveGroup = (ContactGroup)gi; Adding = false; SelectFirst(); _app.W.UpdateLayout();
        }
        else if (arg.StartsWith("sel:") && int.TryParse(arg.Substring(4), out int cid))
        {
            SelectedId = cid; Adding = false; _app.W.UpdateLayout();
        }
        InvalidateVisual();
    }
}
