using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using ApiLab.Core;

namespace ApiLab.UI;

public sealed class ApiLabWorkspace : Control
{
    readonly ApiLabApp _app;
    readonly TextBox _urlBox;
    readonly TextBox _bodyBox;

    public bool ShowResHeaders { get; set; }
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int SideW = 248;

    public ApiLabWorkspace(ApiLabApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _urlBox  = new TextBox { Watermark = I18n.T("lbl.url"), Padding = new Thickness(9, 4), FontSize = 13 };
        _bodyBox = new TextBox { Watermark = "{ }", Padding = new Thickness(10, 8), FontSize = 12, AcceptsReturn = true };
        AddVisualChild(_urlBox);
        AddVisualChild(_bodyBox);
        SyncFromEngine();
    }

    public void SyncFromEngine()
    {
        _urlBox.Watermark = I18n.T("lbl.url");
        _urlBox.Text = _app.Engine.Url;
        _bodyBox.Text = _app.Engine.ReqBody;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int mx = bounds.X + 12 + SideW + 12;
        int mw = Math.Max(340, bounds.Right - mx - 12);
        int topY = bounds.Y + TopBarH + 12;
        _urlBox.Arrange(new Rect(mx + 86, topY + 10, mw - 180, 32));
        _bodyBox.Arrange(new Rect(mx + 12, topY + 78, mw - 24, 96));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var eng = _app.Engine;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "ApiLab";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.res_body"), !ShowResHeaders, "res:body");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.res_hdr"),  ShowResHeaders,  "res:hdr");
        DrawBtn(dc, 12, tx, ty, bh, I18n.T("btn.pretty"), false, "pretty");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.curl"), false, "curl");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");

        // ---- 2. MAIN SPLIT ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;

        var sideR = new Rect(body.X + 12, sy, SideW, sh);
        var mainR = new Rect(sideR.Right + 12, sy, Math.Max(340, body.Right - sideR.Right - 24), sh);

        RenderCollections(dc, sideR, p);
        RenderRequestAndResponse(dc, mainR, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.Collection.Count} endpoints · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderCollections(DrawingContext dc, Rect r, ApiPalette p)
    {
        var eng = _app.Engine;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 12;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.collections"), p.Muted, 10, Txt.Bold);
        y += 22;

        for (int i = 0; i < eng.Collection.Count; i++)
        {
            var ep = eng.Collection[i];
            bool act = i == eng.ActiveIndex;
            var er = new Rect(r.X + 10, y, r.Width - 20, 48);
            dc.FillRoundRect(er, 8, act ? p.Raised : p.Bg);
            dc.StrokeRoundRect(er, 8, act ? ApiLabEngine.MethodColor(ep.Method) : p.LineSoft, act ? 2 : 1);

            int mc = ApiLabEngine.MethodColor(ep.Method);
            var mr = new Rect(er.X + 8, er.Y + 8, 52, 18);
            dc.FillRoundRect(mr, 5, mc);
            Txt.DrawCenter(dc, mr, ep.Method, 0x061610, 9, Txt.Bold);

            Txt.Draw(dc, mr.Right + 8, er.Y + 9, Txt.Fit(ep.Name, er.Width - 76, 11, Txt.Bold), p.Ink, 11, Txt.Bold);
            Txt.Draw(dc, er.X + 8, er.Y + 30, Txt.Fit(ep.Url, er.Width - 16, 10, Txt.Mono), p.Muted, 10, Txt.Mono);

            _hits.Add((100 + i, er, $"ep:{i}"));
            y += 54;
        }
    }

    void RenderRequestAndResponse(DrawingContext dc, Rect r, ApiPalette p)
    {
        var eng = _app.Engine;

        // Top Request Card (height 186)
        var reqR = new Rect(r.X, r.Y, r.Width, 186);
        dc.FillRoundRect(reqR, 12, p.Surface);
        dc.StrokeRoundRect(reqR, 12, p.Line, 1);

        // Method cycle button (left of URL TextBox)
        int mc = ApiLabEngine.MethodColor(eng.Method);
        var methR = new Rect(reqR.X + 12, reqR.Y + 10, 68, 32);
        dc.FillRoundRect(methR, 7, mc);
        Txt.DrawCenter(dc, methR, eng.Method, 0x061610, 11, Txt.Bold);
        _hits.Add((50, methR, "method"));

        // Send CTA button (right of URL TextBox)
        var sendR = new Rect(reqR.Right - 86, reqR.Y + 10, 74, 32);
        dc.FillRoundRect(sendR, 7, p.Accent);
        Txt.DrawCenter(dc, sendR, I18n.T("btn.send"), p.OnAccent, 12, Txt.Bold);
        _hits.Add((51, sendR, "send"));

        // Request Body label + Headers inline summary
        Txt.Draw(dc, reqR.X + 12, reqR.Y + 54, I18n.T("tab.body"), p.Muted, 10, Txt.Bold);
        string hdrSummary = (eng.ReqHeaders ?? "").Replace("\n", "  |  ");
        Txt.Draw(dc, reqR.X + 94, reqR.Y + 54, Txt.Fit(hdrSummary, reqR.Width - 110, 10, Txt.Mono), p.Cyan, 10, Txt.Mono);

        // Bottom Response Card
        int resY = reqR.Bottom + 12;
        var resR = new Rect(r.X, resY, r.Width, r.Bottom - resY);
        dc.FillRoundRect(resR, 12, p.Surface);
        dc.StrokeRoundRect(resR, 12, p.Line, 1);

        var res = eng.LastResponse;
        Txt.Draw(dc, resR.X + 14, resR.Y + 12, I18n.T("sec.response"), p.Muted, 10, Txt.Bold);
        if (res != null)
        {
            int stCol = res.StatusCode >= 200 && res.StatusCode < 300 ? p.Accent : (res.StatusCode >= 400 ? p.Danger : p.Gold);
            string badge = $"{res.StatusCode} {res.StatusText}";
            int bw = Txt.Width(badge, 11, Txt.Bold) + 18;
            var br = new Rect(resR.X + 178, resR.Y + 7, bw, 22);
            dc.FillRoundRect(br, 6, stCol);
            Txt.DrawCenter(dc, br, badge, 0x061610, 11, Txt.Bold);

            string meta = $"{res.LatencyMs} ms   ·   {res.SizeBytes} B   ·   JSON";
            Txt.Draw(dc, resR.Right - Txt.Width(meta, 11, Txt.Bold) - 14, resR.Y + 11, meta, p.Gold, 11, Txt.Bold);
        }

        var codeR = new Rect(resR.X + 12, resR.Y + 36, resR.Width - 24, resR.Height - 48);
        dc.FillRoundRect(codeR, 8, p.Bg);
        dc.StrokeRoundRect(codeR, 8, p.LineSoft, 1);

        if (res == null) return;
        int cy = codeR.Y + 10;
        int lh = Txt.LineH(12, Txt.Mono) + 2;

        if (ShowResHeaders)
        {
            foreach (var (k, v) in res.Headers)
            {
                if (cy + lh > codeR.Bottom - 6) break;
                Txt.Draw(dc, codeR.X + 12, cy, k + ":", p.Cyan, 12, Txt.Mono);
                Txt.Draw(dc, codeR.X + 190, cy, Txt.Fit(v, codeR.Width - 204, 12, Txt.Mono), p.Accent, 12, Txt.Mono);
                cy += lh + 4;
            }
        }
        else
        {
            var lines = (res.PrettyBody ?? "").Replace("\r", "").Split('\n');
            for (int li = 0; li < lines.Length && cy + lh <= codeR.Bottom - 6; li++)
            {
                string ln = lines[li];
                // Line number gutter
                Txt.Draw(dc, codeR.X + 8, cy, $"{li + 1,2}", p.Muted, 11, Txt.Mono);
                DrawHighlightedJsonLine(dc, codeR.X + 34, cy, ln, codeR.Width - 44, p);
                cy += lh;
            }
        }
    }

    static void DrawHighlightedJsonLine(DrawingContext dc, int x, int y, string line, int maxW, ApiPalette p)
    {
        int colon = line.IndexOf("\": ");
        if (colon > 0)
        {
            string keyPart = line.Substring(0, colon + 2);
            string valPart = line.Substring(colon + 2);
            Txt.Draw(dc, x, y, keyPart, p.Cyan, 12, Txt.Mono);
            int kw = Txt.Width(keyPart, 12, Txt.Mono);
            string trimVal = valPart.TrimStart();
            int vCol = trimVal.StartsWith("\"") ? p.Accent
                     : (trimVal.StartsWith("true") || trimVal.StartsWith("false") || trimVal.StartsWith("null") ? p.Violet
                     : (trimVal.Length > 0 && (char.IsDigit(trimVal[0]) || trimVal[0] == '-') ? p.Gold : p.Sub));
            Txt.Draw(dc, x + kw, y, Txt.Fit(valPart, Math.Max(40, maxW - kw), 12, Txt.Mono), vCol, 12, Txt.Mono);
        }
        else
        {
            string tr = line.Trim();
            int col = tr.StartsWith("\"") ? p.Accent : p.Muted;
            Txt.Draw(dc, x, y, Txt.Fit(line, maxW, 12, Txt.Mono), col, 12, Txt.Mono);
        }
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
        var eng = _app.Engine;
        if (arg == "method") eng.CycleMethod();
        else if (arg == "send")
        {
            eng.Url = _urlBox.Text;
            eng.ReqBody = _bodyBox.Text;
            var res = eng.Execute(offlineOnly: false);
            _app.ShowToast($"{I18n.T("toast.sent")} {res.StatusCode} ({res.LatencyMs} ms)");
        }
        else if (arg == "pretty") { _bodyBox.Text = JsonPretty.Format(_bodyBox.Text); }
        else if (arg == "res:body") ShowResHeaders = false;
        else if (arg == "res:hdr") ShowResHeaders = true;
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveAll();
        else if (arg == "curl") _app.ExportCurl();
        else if (arg.StartsWith("ep:") && int.TryParse(arg.Substring(3), out int ei))
        {
            eng.SelectEndpoint(ei);
            SyncFromEngine();
        }
        InvalidateVisual();
    }
}
