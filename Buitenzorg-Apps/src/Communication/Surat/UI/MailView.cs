using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Surat.Core;

namespace Surat.UI;

public sealed class MailWorkspace : Control
{
    readonly MailApp _app;
    readonly TextBox _searchBox;
    readonly TextBox _toBox;
    readonly TextBox _subjBox;
    readonly TextBox _bodyBox;

    public MailFolder ActiveFolder { get; set; } = MailFolder.Inbox;
    public int SelectedId { get; set; }
    public bool Composing { get; set; }
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int NavW = 196;
    const int ListW = 296;

    public MailWorkspace(MailApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;

        _searchBox = new TextBox { Watermark = I18n.T("lbl.search"), Padding = new Thickness(9, 4), FontSize = 12 };
        _toBox     = new TextBox { Watermark = "tujuan@buitenzorg.os", Padding = new Thickness(9, 4), FontSize = 13 };
        _subjBox   = new TextBox { Watermark = I18n.T("lbl.subject"), Padding = new Thickness(9, 4), FontSize = 13 };
        _bodyBox   = new TextBox { Watermark = I18n.T("lbl.body"), Padding = new Thickness(12, 10), FontSize = 13, AcceptsReturn = true };

        _searchBox.TextChanged += _ => InvalidateVisual();

        AddVisualChild(_searchBox);
        AddVisualChild(_toBox);
        AddVisualChild(_subjBox);
        AddVisualChild(_bodyBox);
        SelectFirst();
    }

    public void RefreshWatermarks()
    {
        _searchBox.Watermark = I18n.T("lbl.search");
        _subjBox.Watermark = I18n.T("lbl.subject");
        _bodyBox.Watermark = I18n.T("lbl.body");
    }

    public void SelectFirst()
    {
        var list = _app.Store.Filter(ActiveFolder, _searchBox.Text);
        SelectedId = list.Count > 0 ? list[0].Id : -1;
    }

    public void StartCompose(string to = "", string subject = "", string body = "")
    {
        Composing = true;
        _toBox.Text = to;
        _subjBox.Text = subject;
        _bodyBox.Text = body;
        _app.W.UpdateLayout();
        InvalidateVisual();
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int sx = bounds.X + 12 + NavW + 10;
        _searchBox.Arrange(new Rect(sx + 10, bounds.Y + TopBarH + 20, ListW - 20, 32));

        if (!Composing)
        {
            _toBox.Arrange(new Rect(-2000, -2000, 10, 10));
            _subjBox.Arrange(new Rect(-2000, -2000, 10, 10));
            _bodyBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int rx = sx + ListW + 10;
        int rw = Math.Max(260, bounds.Right - rx - 12);
        int ry = bounds.Y + TopBarH + 12;
        int rh = bounds.Height - TopBarH - BottomH - 24;
        _toBox.Arrange(new Rect(rx + 84, ry + 48, rw - 102, 32));
        _subjBox.Arrange(new Rect(rx + 84, ry + 88, rw - 102, 32));
        _bodyBox.Arrange(new Rect(rx + 16, ry + 132, rw - 32, Math.Max(120, rh - 192)));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var st = _app.Store;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "Surat";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("btn.compose"), true, "compose");
        if (!Composing)
        {
            tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("btn.reply"),   false, "reply");
            tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("btn.star"),    false, "star");
            tx = DrawBtn(dc, 13, tx, ty, bh, I18n.T("btn.archive"), false, "archive");
            DrawBtn(dc, 14, tx, ty, bh, I18n.T("btn.eml"),          false, "eml");
        }

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");

        // ---- 2. 3-PANE BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;

        var navR  = new Rect(body.X + 12, sy, NavW, sh);
        var listR = new Rect(navR.Right + 10, sy, ListW, sh);
        var readR = new Rect(listR.Right + 10, sy, Math.Max(260, body.Right - listR.Right - 22), sh);

        RenderFolders(dc, navR, p);
        var items = st.Filter(ActiveFolder, _searchBox.Text);
        RenderList(dc, listR, items, p);
        if (Composing) RenderCompose(dc, readR, p);
        else RenderReader(dc, readR, items, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{st.AccountEmail} · {st.Messages.Count} msgs · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderFolders(DrawingContext dc, Rect r, MailPalette p)
    {
        var st = _app.Store;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 12;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.folders"), p.Muted, 10, Txt.Bold);
        y += 20;

        (MailFolder fld, string key)[] folders =
        {
            (MailFolder.Inbox,   "fld.inbox"),
            (MailFolder.Starred, "fld.starred"),
            (MailFolder.Sent,    "fld.sent"),
            (MailFolder.Drafts,  "fld.drafts"),
            (MailFolder.Archive, "fld.archive"),
        };

        for (int i = 0; i < folders.Length; i++)
        {
            var (fld, key) = folders[i];
            bool act = ActiveFolder == fld;
            var fr = new Rect(r.X + 10, y, r.Width - 20, 34);
            dc.FillRoundRect(fr, 8, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(fr, 8, act ? p.Accent : p.LineSoft, 1);
            Txt.Draw(dc, fr.X + 12, fr.Y + 9, I18n.T(key), act ? p.Accent : p.Ink, 12, act ? Txt.Bold : Txt.Regular);

            int cnt = fld == MailFolder.Inbox ? st.CountFolder(fld, unreadOnly: true) : st.CountFolder(fld);
            if (cnt > 0)
            {
                string cs = cnt.ToString();
                var br = new Rect(fr.Right - 30, fr.Y + 7, 22, 20);
                dc.FillRoundRect(br, 10, fld == MailFolder.Inbox ? p.Accent : p.Raised);
                Txt.DrawCenter(dc, br, cs, fld == MailFolder.Inbox ? p.OnAccent : p.Muted, 10, Txt.Bold);
            }
            _hits.Add((100 + i, fr, $"fld:{(int)fld}"));
            y += 40;
        }

        // Sync account card at bottom
        var accR = new Rect(r.X + 10, r.Bottom - 84, r.Width - 20, 72);
        dc.FillRoundRect(accR, 10, p.Raised);
        dc.StrokeRoundRect(accR, 10, p.LineSoft, 1);
        Txt.Draw(dc, accR.X + 10, accR.Y + 8, I18n.T("sec.account"), p.Gold, 9, Txt.Bold);
        Txt.Draw(dc, accR.X + 10, accR.Y + 24, Txt.Fit(st.AccountName, accR.Width - 20, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
        Txt.Draw(dc, accR.X + 10, accR.Y + 41, Txt.Fit(st.AccountEmail, accR.Width - 20, 10), p.Accent, 10);
        Txt.Draw(dc, accR.X + 10, accR.Y + 55, Txt.Fit(st.ImapServer, accR.Width - 20, 9), p.Muted, 9);
    }

    void RenderList(DrawingContext dc, Rect r, List<MailMessage> items, MailPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 48; // Below search TextBox
        if (items.Count == 0)
        {
            Txt.Draw(dc, r.X + 14, y + 16, I18n.T("lbl.empty"), p.Muted, 12);
            return;
        }

        foreach (var m in items)
        {
            if (y + 74 > r.Bottom - 8) break;
            bool sel = m.Id == SelectedId && !Composing;
            var mr = new Rect(r.X + 8, y, r.Width - 16, 70);
            dc.FillRoundRect(mr, 9, sel ? p.Raised : p.Bg);
            dc.StrokeRoundRect(mr, 9, sel ? p.Accent : p.LineSoft, sel ? 2 : 1);

            if (m.Unread) dc.FillRoundRect(new Rect(mr.X + 6, mr.Y + 11, 7, 7), 4, p.Accent);
            int nx = mr.X + (m.Unread ? 18 : 10);
            Txt.Draw(dc, nx, mr.Y + 7, Txt.Fit(m.FromName, mr.Width - 95, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
            string dateShort = m.DateStr.Length >= 10 ? m.DateStr.Substring(5, 5) : m.DateStr;
            Txt.Draw(dc, mr.Right - 46, mr.Y + 8, dateShort, p.Muted, 10);
            if (m.Starred) Txt.Draw(dc, mr.Right - 62, mr.Y + 7, "*", p.Gold, 14, Txt.Bold);

            Txt.Draw(dc, mr.X + 10, mr.Y + 26, Txt.Fit(m.Subject, mr.Width - 20, 11, m.Unread ? Txt.Bold : Txt.Regular), p.Sub, 11, m.Unread ? Txt.Bold : Txt.Regular);

            // Tag pill + preview snippet
            int tw = Math.Min(80, Txt.Width(m.Tag, 9, Txt.Bold) + 12);
            var tagR = new Rect(mr.X + 10, mr.Y + 46, tw, 17);
            dc.FillRoundRect(tagR, 5, p.Surface);
            dc.StrokeRoundRect(tagR, 5, m.TagRgb, 1);
            Txt.DrawCenter(dc, tagR, Txt.Fit(m.Tag, tw - 6, 9, Txt.Bold), m.TagRgb, 9, Txt.Bold);

            string snip = (m.Body ?? "").Replace('\n', ' ');
            Txt.Draw(dc, tagR.Right + 6, mr.Y + 48, Txt.Fit(snip, mr.Right - tagR.Right - 14, 10), p.Muted, 10);

            _hits.Add((200 + m.Id, mr, $"msg:{m.Id}"));
            y += 76;
        }
    }

    void RenderReader(DrawingContext dc, Rect r, List<MailMessage> items, MailPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        var msg = items.Find(x => x.Id == SelectedId) ?? (items.Count > 0 ? items[0] : null);
        if (msg == null)
        {
            Txt.DrawCenter(dc, r, I18n.T("lbl.empty"), p.Muted, 13);
            return;
        }

        int x = r.X + 18, y = r.Y + 16, w = r.Width - 36;
        // Tag badge + Date
        int tw = Txt.Width(msg.Tag, 10, Txt.Bold) + 16;
        var tr = new Rect(x, y, tw, 20);
        dc.FillRoundRect(tr, 6, p.Raised);
        dc.StrokeRoundRect(tr, 6, msg.TagRgb, 1);
        Txt.DrawCenter(dc, tr, msg.Tag, msg.TagRgb, 10, Txt.Bold);
        Txt.Draw(dc, r.Right - Txt.Width(msg.DateStr, 11) - 18, y + 3, msg.DateStr, p.Muted, 11);
        y += 28;

        // Subject
        Txt.Draw(dc, x, y, Txt.Fit(msg.Subject, w, 17, Txt.Bold), p.Ink, 17, Txt.Bold);
        y += 28;

        // Sender header box
        var hdrR = new Rect(x, y, w, 50);
        dc.FillRoundRect(hdrR, 9, p.Raised);
        dc.StrokeRoundRect(hdrR, 9, p.LineSoft, 1);
        var avR = new Rect(hdrR.X + 10, hdrR.Y + 9, 32, 32);
        dc.FillRoundRect(avR, 16, msg.TagRgb);
        Txt.DrawCenter(dc, avR, msg.FromName.Substring(0, 1).ToUpperInvariant(), 0xFFFFFF, 14, Txt.Bold);
        Txt.Draw(dc, avR.Right + 10, hdrR.Y + 8, $"{msg.FromName}  <{msg.FromEmail}>", p.Ink, 12, Txt.Bold);
        Txt.Draw(dc, avR.Right + 10, hdrR.Y + 26, $"{I18n.T("lbl.to")} {msg.ToEmail}", p.Muted, 11);
        y += 62;

        // Message body wrapped lines
        int lh = Txt.LineH(13) + 3;
        foreach (string line in Txt.Wrap(msg.Body, w, 13))
        {
            if (y + lh > r.Bottom - 54) break;
            Txt.Draw(dc, x, y, line, p.Sub, 13);
            y += lh;
        }

        // Attachment chip at bottom if present
        if (!string.IsNullOrEmpty(msg.Attachment))
        {
            var attR = new Rect(x, r.Bottom - 44, Math.Min(w, Txt.Width(msg.Attachment, 11, Txt.Bold) + 108), 30);
            dc.FillRoundRect(attR, 8, p.AccentSoft);
            dc.StrokeRoundRect(attR, 8, p.Accent, 1);
            Txt.Draw(dc, attR.X + 12, attR.Y + 8, $"{I18n.T("lbl.attach")} {msg.Attachment}", p.Accent, 11, Txt.Bold);
        }
    }

    void RenderCompose(DrawingContext dc, Rect r, MailPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Accent, 2);

        Txt.Draw(dc, r.X + 16, r.Y + 14, I18n.T("sec.compose"), p.Accent, 13, Txt.Bold);
        Txt.Draw(dc, r.X + 16, r.Y + 55, I18n.T("lbl.to"), p.Muted, 12, Txt.Bold);
        Txt.Draw(dc, r.X + 16, r.Y + 95, I18n.T("lbl.subject"), p.Muted, 12, Txt.Bold);

        int by = r.Bottom - 46;
        int bx = r.X + 16;
        bx = DrawBtn(dc, 300, bx, by, 32, I18n.T("btn.send"),   true,  "do:send");
        bx = DrawBtn(dc, 301, bx, by, 32, I18n.T("btn.draft"),  false, "do:draft");
        DrawBtn(dc, 302, bx, by, 32, I18n.T("btn.cancel"), false, "do:cancel");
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

    MailMessage ActiveMessage => _app.Store.Messages.Find(x => x.Id == SelectedId);

    void HandleCmd(string arg)
    {
        if (arg == "compose") StartCompose();
        else if (arg == "reply" && ActiveMessage != null)
            StartCompose(ActiveMessage.FromEmail, "Re: " + ActiveMessage.Subject, "");
        else if (arg == "star" && ActiveMessage != null) { ActiveMessage.Starred = !ActiveMessage.Starred; _app.SaveAll(); }
        else if (arg == "archive" && ActiveMessage != null)
        {
            ActiveMessage.Folder = MailFolder.Archive;
            _app.SaveAll();
            SelectFirst();
            _app.ShowToast(I18n.T("toast.arch"));
        }
        else if (arg == "eml" && ActiveMessage != null) _app.ExportSelectedEml(ActiveMessage);
        else if (arg == "do:send")
        {
            var sent = _app.Store.SendNew(_toBox.Text, _subjBox.Text, _bodyBox.Text, asDraft: false);
            Composing = false; ActiveFolder = MailFolder.Sent; SelectedId = sent.Id;
            _app.SaveAll(); _app.W.UpdateLayout();
            _app.ShowToast(I18n.T("toast.sent"));
        }
        else if (arg == "do:draft")
        {
            var dr = _app.Store.SendNew(_toBox.Text, _subjBox.Text, _bodyBox.Text, asDraft: true);
            Composing = false; ActiveFolder = MailFolder.Drafts; SelectedId = dr.Id;
            _app.SaveAll(); _app.W.UpdateLayout();
            _app.ShowToast(I18n.T("toast.draft"));
        }
        else if (arg == "do:cancel") { Composing = false; _app.W.UpdateLayout(); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg.StartsWith("fld:") && int.TryParse(arg.Substring(4), out int fi))
        {
            ActiveFolder = (MailFolder)fi; Composing = false; SelectFirst(); _app.W.UpdateLayout();
        }
        else if (arg.StartsWith("msg:") && int.TryParse(arg.Substring(4), out int mid))
        {
            SelectedId = mid; Composing = false;
            var m = ActiveMessage; if (m != null) m.Unread = false;
            _app.W.UpdateLayout();
        }
        InvalidateVisual();
    }
}
