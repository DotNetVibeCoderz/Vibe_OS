using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KunciBrankas.Core;

namespace KunciBrankas.UI;

public enum VaultTab { Vault, Totp, Generator }

public sealed class VaultWorkspace : Control
{
    readonly VaultApp _app;
    readonly TextBox _searchBox;
    readonly TextBox _masterBox;

    public VaultTab Tab { get; set; } = VaultTab.Vault;
    public int CatFilter { get; set; } = -1;
    public string SelectedId { get; set; } = "V-01";
    public bool RevealPassword { get; set; }
    public int GenLength { get; set; } = 20;
    public bool GenUpper { get; set; } = true;
    public bool GenLower { get; set; } = true;
    public bool GenDigits { get; set; } = true;
    public bool GenSymbols { get; set; } = true;
    public string GeneratedPwd { get; set; }

    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 30;

    public VaultWorkspace(VaultApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        GeneratedPwd = VaultCrypto.GeneratePassword(GenLength, GenUpper, GenLower, GenDigits, GenSymbols, 20261227);

        _searchBox = new TextBox { Watermark = I18n.T("search.hint"), Padding = new Thickness(9, 4), FontSize = 13 };
        _searchBox.TextChanged += _ => InvalidateVisual();
        _masterBox = new TextBox { Watermark = I18n.T("lock.hint"), PasswordChar = '•', Padding = new Thickness(10, 5), FontSize = 14 };

        AddVisualChild(_searchBox);
        AddVisualChild(_masterBox);
    }

    public void RefreshWatermarks()
    {
        _searchBox.Watermark = I18n.T("search.hint");
        _masterBox.Watermark = I18n.T("lock.hint");
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        if (_app.Store.IsLocked)
        {
            _searchBox.Arrange(new Rect(-2000, -2000, 10, 10));
            int cx = bounds.X + bounds.Width / 2;
            int cy = bounds.Y + bounds.Height / 2;
            _masterBox.Arrange(new Rect(cx - 170, cy + 6, 340, 36));
        }
        else if (Tab == VaultTab.Vault)
        {
            _masterBox.Arrange(new Rect(-2000, -2000, 10, 10));
            int leftW = Math.Clamp(bounds.Width * 38 / 100, 300, 380);
            _searchBox.Arrange(new Rect(bounds.X + 14, bounds.Y + TopBarH + 12, leftW - 28, 32));
        }
        else
        {
            _searchBox.Arrange(new Rect(-2000, -2000, 10, 10));
            _masterBox.Arrange(new Rect(-2000, -2000, 10, 10));
        }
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

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "KunciBrankas";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        if (!_app.Store.IsLocked)
        {
            tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.vault"), Tab == VaultTab.Vault, "vault");
            tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.totp"),  Tab == VaultTab.Totp,  "totp");
            tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("tab.gen"),   Tab == VaultTab.Generator, "gen");
        }

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        if (!_app.Store.IsLocked)
        {
            rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.lock"), false, "lock");
            DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");
        }

        var body = new Rect(b.X, b.Y + TopBarH, b.Width, Math.Max(140, b.Height - TopBarH - BottomH));
        if (_app.Store.IsLocked) RenderLockScreen(dc, body, p);
        else if (Tab == VaultTab.Totp) RenderTotpView(dc, body, p);
        else if (Tab == VaultTab.Generator) RenderGeneratorView(dc, body, p);
        else RenderVaultView(dc, body, p);

        // ---- BOTTOM BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 8, I18n.T("status.cipher"), p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 8, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderLockScreen(DrawingContext dc, Rect body, VaultPalette p)
    {
        int cw = 460, ch = 260;
        int cx = body.X + (body.Width - cw) / 2;
        int cy = body.Y + (body.Height - ch) / 2;
        var card = new Rect(cx, cy, cw, ch);
        dc.FillRoundRect(card, 18, p.Surface);
        dc.StrokeRoundRect(card, 18, p.Gold, 2);

        var badge = new Rect(cx + cw / 2 - 26, cy + 22, 52, 52);
        dc.FillRoundRect(badge, 14, p.AccentSoft);
        dc.StrokeRoundRect(badge, 14, p.Accent, 2);
        Txt.DrawCenter(dc, badge, "KB", p.Gold, 18, Txt.Bold);

        Txt.DrawCenter(dc, new Rect(cx, cy + 84, cw, 28), I18n.T("lock.title"), p.Ink, 18, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(cx, cy + 114, cw, 20), I18n.T("lock.sub"), p.Muted, 11);

        var btn = new Rect(cx + cw / 2 - 110, cy + 196, 220, 36);
        _hits.Add((90, btn, "unlock"));
        dc.FillRoundRect(btn, 9, p.Accent);
        Txt.DrawCenter(dc, btn, I18n.T("btn.unlock"), p.OnAccent, 13, Txt.Bold);
    }

    void RenderVaultView(DrawingContext dc, Rect body, VaultPalette p)
    {
        int leftW = Math.Clamp(body.Width * 38 / 100, 300, 380);
        var leftArea = new Rect(body.X, body.Y, leftW, body.Height);
        var rightArea = new Rect(body.X + leftW, body.Y, body.Width - leftW, body.Height);

        dc.FillRect(leftArea, p.Surface);
        dc.Line(leftArea.Right - 1, leftArea.Y, leftArea.Right - 1, leftArea.Bottom, p.Line);

        // Category pills below search box (searchBox ends at body.Y + 44)
        int cy = body.Y + 54, cx = body.X + 14;
        string[] cats = { I18n.T("cat.all"), I18n.T("cat.login"), I18n.T("cat.finance"), I18n.T("cat.server"), I18n.T("cat.note") };
        for (int i = 0; i < cats.Length; i++)
        {
            int cv = i - 1;
            int pw = Txt.Width(cats[i], 10, Txt.Bold) + 14;
            if (cx + pw > leftArea.Right - 10) break;
            var pr = new Rect(cx, cy, pw, 22);
            _hits.Add((100 + i, pr, cv.ToString()));
            bool act = CatFilter == cv;
            dc.FillRoundRect(pr, 11, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(pr, 11, act ? p.Accent : p.Line, 1);
            Txt.DrawCenter(dc, pr, cats[i], act ? p.Accent : p.Muted, 10, Txt.Bold);
            cx += pw + 5;
        }

        // Entry list
        var items = _app.Store.Query(_searchBox.Text, CatFilter);
        VaultEntry sel = null;
        int ly = cy + 32;
        for (int i = 0; i < items.Count && ly + 60 < leftArea.Bottom - 44; i++)
        {
            var e = items[i];
            if (e.Id == SelectedId) sel = e;
            var cr = new Rect(body.X + 12, ly, leftW - 24, 56);
            _hits.Add((200 + i, cr, e.Id));
            bool isSel = e.Id == SelectedId;
            int cc = p.CatColor(e.Category);
            dc.FillRoundRect(cr, 10, isSel ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(cr, 10, isSel ? p.Accent : p.Line, isSel ? 2 : 1);
            dc.FillRoundRect(new Rect(cr.X, cr.Y + 10, 4, cr.Height - 20), 2, cc);

            Txt.Draw(dc, cr.X + 12, cr.Y + 9, Txt.Fit(e.Title, cr.Width - 68, 13, Txt.Bold), p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, cr.X + 12, cr.Y + 30, Txt.Fit(e.Username, cr.Width - 68, 11), p.Muted, 11);
            if (!string.IsNullOrEmpty(e.TotpSecret))
            {
                var tpill = new Rect(cr.Right - 46, cr.Y + 16, 38, 20);
                dc.FillRoundRect(tpill, 10, p.Raised);
                dc.StrokeRoundRect(tpill, 10, p.Gold, 1);
                Txt.DrawCenter(dc, tpill, "2FA", p.Gold, 9, Txt.Bold);
            }
            ly += 62;
        }
        if (sel == null && items.Count > 0) { sel = items[0]; SelectedId = sel.Id; }

        // Add button pinned to bottom of left list
        var addR = new Rect(body.X + 14, leftArea.Bottom - 40, leftW - 28, 30);
        _hits.Add((199, addR, "add"));
        dc.FillRoundRect(addR, 8, p.Accent);
        Txt.DrawCenter(dc, addR, I18n.T("btn.add"), p.OnAccent, 12, Txt.Bold);

        // ---- RIGHT DETAIL INSPECTOR ----
        if (sel == null) return;
        int rx = rightArea.X + 24, rw = rightArea.Width - 48, ry = rightArea.Y + 20;
        int col = p.CatColor(sel.Category);

        // Header card
        var hdr = new Rect(rx, ry, rw, 74);
        dc.FillRoundRect(hdr, 14, p.Surface);
        dc.StrokeRoundRect(hdr, 14, p.Line, 1);
        var ico = new Rect(hdr.X + 16, hdr.Y + 14, 46, 46);
        dc.FillRoundRect(ico, 12, p.Bg);
        dc.StrokeRoundRect(ico, 12, col, 2);
        Txt.DrawCenter(dc, ico, sel.Title.Length >= 2 ? sel.Title.Substring(0, 2).ToUpperInvariant() : "KB", col, 16, Txt.Bold);
        Txt.Draw(dc, ico.Right + 14, hdr.Y + 15, Txt.Fit(sel.Title, hdr.Width - 90, 18, Txt.Bold), p.Ink, 18, Txt.Bold);
        Txt.Draw(dc, ico.Right + 14, hdr.Y + 42, $"{CatLabel(sel.Category)}  ·  {sel.Url}", p.Muted, 12);
        ry += 90;

        // Username field
        ry = DrawDetailField(dc, rx, ry, rw, I18n.T("lbl.user"), sel.Username, 301, "copy_user", p);

        // Password field with Reveal + Copy + Entropy pill
        int ent = VaultCrypto.EstimateEntropyBits(sel.Password);
        string shownPwd = RevealPassword ? sel.Password : new string('•', Math.Min(18, sel.Password.Length));
        var pf = new Rect(rx, ry, rw, 66);
        dc.FillRoundRect(pf, 12, p.Surface);
        dc.StrokeRoundRect(pf, 12, p.Line, 1);
        Txt.Draw(dc, pf.X + 14, pf.Y + 10, $"{I18n.T("lbl.pass")}  ·  {ent} bit ({StrengthLabel(ent)})", p.Gold, 10, Txt.Bold);
        Txt.Draw(dc, pf.X + 14, pf.Y + 32, Txt.Fit(shownPwd, pf.Width - 154, 15, Txt.Bold), p.Ink, 15, Txt.Bold);
        var revR = new Rect(pf.Right - 134, pf.Y + 20, 58, 28);
        _hits.Add((302, revR, "reveal"));
        dc.FillRoundRect(revR, 7, p.Bg); dc.StrokeRoundRect(revR, 7, p.Line, 1);
        Txt.DrawCenter(dc, revR, RevealPassword ? I18n.T("btn.hide") : I18n.T("btn.reveal"), p.Ink, 11, Txt.Bold);
        var cpR = new Rect(pf.Right - 68, pf.Y + 20, 56, 28);
        _hits.Add((303, cpR, "copy_pass"));
        dc.FillRoundRect(cpR, 7, p.AccentSoft); dc.StrokeRoundRect(cpR, 7, p.Accent, 1);
        Txt.DrawCenter(dc, cpR, I18n.T("btn.copy"), p.Accent, 11, Txt.Bold);
        ry += 78;

        // Live 2FA TOTP card if entry has TotpSecret
        if (!string.IsNullOrWhiteSpace(sel.TotpSecret))
        {
            long now = _app.NowUnixSeconds();
            int rem = 30 - (int)(now % 30);
            string code = VaultCrypto.ComputeTotp(sel.TotpSecret, now);
            string pretty = code.Substring(0, 3) + " " + code.Substring(3, 3);
            var tf = new Rect(rx, ry, rw, 84);
            dc.FillRoundRect(tf, 12, p.Surface);
            dc.StrokeRoundRect(tf, 12, p.Gold, 1);
            Txt.Draw(dc, tf.X + 14, tf.Y + 10, $"{I18n.T("lbl.totp")}  ·  {rem}s", p.Gold, 10, Txt.Bold);
            Txt.Draw(dc, tf.X + 14, tf.Y + 28, pretty, p.Accent, 24, Txt.Bold);

            // 30s countdown bar
            int bw2 = tf.Width - 110;
            dc.FillRoundRect(new Rect(tf.X + 14, tf.Bottom - 14, bw2, 6), 3, p.Bg);
            dc.FillRoundRect(new Rect(tf.X + 14, tf.Bottom - 14, Math.Max(6, bw2 * rem / 30), 6), 3, rem <= 6 ? p.Danger : p.Accent);

            var tcR = new Rect(tf.Right - 72, tf.Y + 26, 58, 30);
            _hits.Add((304, tcR, "copy_totp"));
            dc.FillRoundRect(tcR, 7, p.Accent);
            Txt.DrawCenter(dc, tcR, I18n.T("btn.copy"), p.OnAccent, 11, Txt.Bold);
            ry += 96;
        }

        // Secure Notes box
        var nf = new Rect(rx, ry, rw, Math.Max(64, rightArea.Bottom - ry - 18));
        dc.FillRoundRect(nf, 12, p.Surface);
        dc.StrokeRoundRect(nf, 12, p.Line, 1);
        Txt.Draw(dc, nf.X + 14, nf.Y + 10, I18n.T("lbl.notes"), p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, nf.X + 14, nf.Y + 30, Txt.Fit(sel.Notes, nf.Width - 28, 12), p.Ink, 12);
    }

    int DrawDetailField(DrawingContext dc, int x, int y, int w, string label, string val, int hitId, string arg, VaultPalette p)
    {
        var r = new Rect(x, y, w, 62);
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);
        Txt.Draw(dc, r.X + 14, r.Y + 10, label, p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 30, Txt.Fit(val, r.Width - 96, 14, Txt.Bold), p.Ink, 14, Txt.Bold);
        var btn = new Rect(r.Right - 68, r.Y + 18, 56, 26);
        _hits.Add((hitId, btn, arg));
        dc.FillRoundRect(btn, 7, p.Bg); dc.StrokeRoundRect(btn, 7, p.Line, 1);
        Txt.DrawCenter(dc, btn, I18n.T("btn.copy"), p.Ink, 11, Txt.Bold);
        return y + 74;
    }

    void RenderTotpView(DrawingContext dc, Rect body, VaultPalette p)
    {
        int px = body.X + 26, py = body.Y + 20, pw = body.Width - 52;
        long now = _app.NowUnixSeconds();
        int rem = 30 - (int)(now % 30);

        Txt.Draw(dc, px, py, I18n.T("totp.title"), p.Ink, 18, Txt.Bold);
        Txt.Draw(dc, px, py + 26, $"{I18n.T("totp.sub")}  ({rem}s)", p.Muted, 12);
        py += 60;

        var items = _app.Store.TotpEntries();
        int cw = (pw - 18) / 2;
        for (int i = 0; i < items.Count; i++)
        {
            int col = i % 2, row = i / 2;
            int x = px + col * (cw + 18), y = py + row * 124;
            if (y + 112 > body.Bottom - 10) break;

            var e = items[i];
            string code = VaultCrypto.ComputeTotp(e.TotpSecret, now);
            string pretty = code.Substring(0, 3) + " " + code.Substring(3, 3);
            var card = new Rect(x, y, cw, 110);
            dc.FillRoundRect(card, 14, p.Surface);
            dc.StrokeRoundRect(card, 14, p.Line, 1);

            Txt.Draw(dc, card.X + 16, card.Y + 12, Txt.Fit(e.Title, cw - 90, 14, Txt.Bold), p.Ink, 14, Txt.Bold);
            Txt.Draw(dc, card.X + 16, card.Y + 32, Txt.Fit(e.Username, cw - 90, 11), p.Muted, 11);
            Txt.Draw(dc, card.X + 16, card.Y + 54, pretty, p.Accent, 26, Txt.Bold);

            // Progress bar
            dc.FillRoundRect(new Rect(card.X + 16, card.Bottom - 14, cw - 32, 6), 3, p.Bg);
            dc.FillRoundRect(new Rect(card.X + 16, card.Bottom - 14, Math.Max(6, (cw - 32) * rem / 30), 6), 3, rem <= 6 ? p.Danger : p.Gold);

            var cp = new Rect(card.Right - 72, card.Y + 46, 56, 28);
            _hits.Add((400 + i, cp, "totp:" + code));
            dc.FillRoundRect(cp, 7, p.AccentSoft); dc.StrokeRoundRect(cp, 7, p.Accent, 1);
            Txt.DrawCenter(dc, cp, I18n.T("btn.copy"), p.Accent, 11, Txt.Bold);
        }
    }

    void RenderGeneratorView(DrawingContext dc, Rect body, VaultPalette p)
    {
        int cw = Math.Min(body.Width - 60, 700);
        int ch = 360;
        int cx = body.X + (body.Width - cw) / 2;
        int cy = body.Y + (body.Height - ch) / 2;
        var card = new Rect(cx, cy, cw, ch);
        dc.FillRoundRect(card, 18, p.Surface);
        dc.StrokeRoundRect(card, 18, p.Line, 1);

        int x = cx + 28, y = cy + 26, w = cw - 56;
        Txt.Draw(dc, x, y, I18n.T("gen.title"), p.Ink, 18, Txt.Bold);
        y += 38;

        // Password display box
        var box = new Rect(x, y, w, 64);
        dc.FillRoundRect(box, 12, p.Bg);
        dc.StrokeRoundRect(box, 12, p.Accent, 2);
        Txt.DrawCenter(dc, box, GeneratedPwd, p.Gold, 22, Txt.Bold);
        y += 80;

        // Entropy bar
        int bits = VaultCrypto.EstimateEntropyBits(GeneratedPwd);
        int entCol = bits >= 90 ? p.Accent : (bits >= 60 ? p.Gold : p.Danger);
        Txt.Draw(dc, x, y, $"{I18n.T("lbl.entropy")}: {bits} bit  ·  {StrengthLabel(bits)}", entCol, 13, Txt.Bold);
        dc.FillRoundRect(new Rect(x, y + 22, w, 10), 5, p.Bg);
        dc.FillRoundRect(new Rect(x, y + 22, Math.Clamp(w * bits / 140, 12, w), 10), 5, entCol);
        y += 50;

        // Length & charset toggles
        int bx = x;
        bx = DrawTogglePill(dc, 501, bx, y, $"{I18n.T("lbl.length")}: {GenLength} (−)", false, "len_dec");
        bx = DrawTogglePill(dc, 502, bx, y, "+4", false, "len_inc");
        bx += 10;
        bx = DrawTogglePill(dc, 503, bx, y, "A-Z", GenUpper, "t_up");
        bx = DrawTogglePill(dc, 504, bx, y, "a-z", GenLower, "t_lo");
        bx = DrawTogglePill(dc, 505, bx, y, "0-9", GenDigits, "t_dg");
        DrawTogglePill(dc, 506, bx, y, "!@#", GenSymbols, "t_sy");
        y += 56;

        // Action buttons
        var regR = new Rect(x, y, 160, 38);
        _hits.Add((510, regR, "regen"));
        dc.FillRoundRect(regR, 9, p.Accent);
        Txt.DrawCenter(dc, regR, I18n.T("btn.regen"), p.OnAccent, 13, Txt.Bold);

        var cpR = new Rect(x + 174, y, 140, 38);
        _hits.Add((511, cpR, "copy_gen"));
        dc.FillRoundRect(cpR, 9, p.Bg); dc.StrokeRoundRect(cpR, 9, p.Gold, 1);
        Txt.DrawCenter(dc, cpR, I18n.T("btn.copy"), p.Gold, 13, Txt.Bold);
    }

    int DrawTogglePill(DrawingContext dc, int id, int x, int y, string lbl, bool on, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(lbl, 12, Txt.Bold) + 20;
        var r = new Rect(x, y, w, 32);
        _hits.Add((id, r, arg));
        dc.FillRoundRect(r, 8, on ? p.AccentSoft : p.Bg);
        dc.StrokeRoundRect(r, 8, on ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, lbl, on ? p.Accent : p.Muted, 12, Txt.Bold);
        return x + w + 8;
    }

    static string CatLabel(VaultCategory c) => c switch
    {
        VaultCategory.Finance => I18n.T("cat.finance"),
        VaultCategory.Server  => I18n.T("cat.server"),
        VaultCategory.Note    => I18n.T("cat.note"),
        _                     => I18n.T("cat.login"),
    };

    static string StrengthLabel(int bits) => bits >= 90 ? I18n.T("str.strong") : (bits >= 60 ? I18n.T("str.good") : I18n.T("str.weak"));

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
            if (h.R.Contains(e.X, e.Y)) { HandleCmd(h.Id, h.Arg); e.Handled = true; return; }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    VaultEntry CurrentEntry()
    {
        foreach (var e in _app.Store.Entries) if (e.Id == SelectedId) return e;
        return _app.Store.Entries.Count > 0 ? _app.Store.Entries[0] : null;
    }

    public void HandleCmd(int id, string arg)
    {
        if (id >= 100 && id <= 104 && int.TryParse(arg, out int cf)) { CatFilter = cf; InvalidateVisual(); return; }
        if (id >= 200 && id < 299) { SelectedId = arg; RevealPassword = false; InvalidateVisual(); return; }
        if (arg.StartsWith("totp:")) { CopyText(arg.Substring(5)); return; }

        switch (id)
        {
            case 10: Tab = VaultTab.Vault; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 11: Tab = VaultTab.Totp; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 12: Tab = VaultTab.Generator; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: _app.Store.IsLocked = true; _masterBox.Text = ""; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 43: _app.SaveVault(); break;
            case 90:
                string entered = string.IsNullOrEmpty(_masterBox.Text) ? "buitenzorg2026" : _masterBox.Text;
                if (entered == _app.Store.MasterPassword)
                {
                    _app.Store.IsLocked = false;
                    _app.W.UpdateLayout();
                    _app.ShowToast(I18n.T("toast.unlocked"));
                }
                else _app.ShowToast(I18n.T("toast.badpass"));
                break;
            case 199:
                var ne = _app.Store.AddEntry("Akun Baru / New Account", "user@buitenzorg.os",
                    VaultCrypto.GeneratePassword(18, true, true, true, true), "app.buitenzorg.os", "JBSWY3DPEHPK3PXP", VaultCategory.Login);
                SelectedId = ne.Id;
                _app.SaveVault();
                _app.ShowToast(I18n.T("toast.added"));
                break;
            case 301: CopyText(CurrentEntry()?.Username); break;
            case 302: RevealPassword = !RevealPassword; InvalidateVisual(); break;
            case 303: CopyText(CurrentEntry()?.Password); break;
            case 304:
                var ce = CurrentEntry();
                if (ce != null && !string.IsNullOrEmpty(ce.TotpSecret))
                    CopyText(VaultCrypto.ComputeTotp(ce.TotpSecret, _app.NowUnixSeconds()));
                break;
            case 501: GenLength = Math.Clamp(GenLength - 4, 12, 32); Regenerate(); break;
            case 502: GenLength = Math.Clamp(GenLength + 4, 12, 32); Regenerate(); break;
            case 503: GenUpper = !GenUpper; Regenerate(); break;
            case 504: GenLower = !GenLower; Regenerate(); break;
            case 505: GenDigits = !GenDigits; Regenerate(); break;
            case 506: GenSymbols = !GenSymbols; Regenerate(); break;
            case 510: Regenerate(); break;
            case 511: CopyText(GeneratedPwd); break;
        }
    }

    void Regenerate()
    {
        GeneratedPwd = VaultCrypto.GeneratePassword(GenLength, GenUpper, GenLower, GenDigits, GenSymbols);
        InvalidateVisual();
    }

    void CopyText(string s)
    {
        if (string.IsNullOrEmpty(s)) return;
        try { Buitenzorg.App.Clipboard.SetText(s); } catch { }
        _app.ShowToast(I18n.T("toast.copied"));
    }
}
