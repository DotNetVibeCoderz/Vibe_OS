using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using DevKit.Core;

namespace DevKit.UI;

public sealed class DevKitWorkspace : Control
{
    readonly DevKitApp _app;
    readonly TextBox _inputBox;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int SideW = 224;

    public DevKitWorkspace(DevKitApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _inputBox = new TextBox { Padding = new Thickness(9, 4), FontSize = 13 };
        AddVisualChild(_inputBox);
        SyncInput();
    }

    public void SyncInput() => _inputBox.Text = _app.Engine.InputText;

    protected override void ArrangeOverride(Rect bounds)
    {
        int mx = bounds.X + 14 + SideW + 14;
        int mw = Math.Max(300, bounds.Right - mx - 14);
        _inputBox.Arrange(new Rect(mx + 14, bounds.Y + TopBarH + 46, mw - 120, 32));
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
        string brand = "DevKit";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        DrawBtn(dc, 10, tx, ty, bh, eng.ActiveTool == DevTool.Uuid ? I18n.T("btn.regen") : I18n.T("btn.run"), true, "run");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.export"), false, "export");

        // ---- 2. SPLIT BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(body.X + 14, sy, SideW, sh);
        var mainR = new Rect(sideR.Right + 14, sy, Math.Max(300, body.Right - sideR.Right - 28), sh);

        // Left Tool List
        dc.FillRoundRect(sideR, 12, p.Surface);
        dc.StrokeRoundRect(sideR, 12, p.Line, 1);
        int y = sideR.Y + 12;
        Txt.Draw(dc, sideR.X + 12, y, I18n.T("sec.tools"), p.Muted, 10, Txt.Bold);
        y += 22;

        (DevTool t, string key, string badge, int col)[] tools =
        {
            (DevTool.Base64,     "tool.b64",   "B64", 0x10B981),
            (DevTool.Hash,       "tool.hash",  "SHA", 0x38BDF8),
            (DevTool.Jwt,        "tool.jwt",   "JWT", 0xF43F5E),
            (DevTool.RegexLab,   "tool.regex", "RGX", 0xF59E0B),
            (DevTool.Uuid,       "tool.uuid",  "UID", 0xA78BFA),
            (DevTool.EpochColor, "tool.time",  "CLK", 0x06B6D4),
        };

        for (int i = 0; i < tools.Length; i++)
        {
            var (t, key, badge, col) = tools[i];
            bool act = eng.ActiveTool == t;
            var tr = new Rect(sideR.X + 10, y, sideR.Width - 20, 44);
            dc.FillRoundRect(tr, 9, act ? p.Raised : p.Bg);
            dc.StrokeRoundRect(tr, 9, act ? col : p.LineSoft, act ? 2 : 1);

            var br = new Rect(tr.X + 8, tr.Y + 11, 36, 22);
            dc.FillRoundRect(br, 6, col);
            Txt.DrawCenter(dc, br, badge, 0x061610, 10, Txt.Bold);
            Txt.Draw(dc, br.Right + 10, tr.Y + 14, I18n.T(key), p.Ink, 12, act ? Txt.Bold : Txt.Regular);
            _hits.Add((100 + i, tr, $"tool:{(int)t}"));
            y += 50;
        }

        // Right Workspace: Input Card + Output Cards
        var inCard = new Rect(mainR.X, mainR.Y, mainR.Width, 84);
        dc.FillRoundRect(inCard, 12, p.Surface);
        dc.StrokeRoundRect(inCard, 12, p.Line, 1);
        Txt.Draw(dc, inCard.X + 14, inCard.Y + 12, I18n.T("sec.input"), p.Muted, 10, Txt.Bold);

        var runR = new Rect(inCard.Right - 96, inCard.Y + 34, 82, 32);
        dc.FillRoundRect(runR, 7, p.Accent);
        Txt.DrawCenter(dc, runR, eng.ActiveTool == DevTool.Uuid ? I18n.T("btn.regen") : I18n.T("btn.run"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((150, runR, "run"));

        var outCard = new Rect(mainR.X, inCard.Bottom + 12, mainR.Width, mainR.Bottom - inCard.Bottom - 12);
        dc.FillRoundRect(outCard, 12, p.Surface);
        dc.StrokeRoundRect(outCard, 12, p.Line, 1);
        Txt.Draw(dc, outCard.X + 14, outCard.Y + 12, I18n.T("sec.output"), p.Muted, 10, Txt.Bold);

        if (eng.ActiveTool == DevTool.EpochColor)
        {
            var sw = new Rect(outCard.Right - 86, outCard.Y + 8, 72, 22);
            dc.FillRoundRect(sw, 6, eng.PreviewColorRgb);
            dc.StrokeRoundRect(sw, 6, p.Ink, 1);
        }

        int oy = outCard.Y + 36;
        foreach (var (lbl, val, col) in eng.Results)
        {
            var lines = Txt.WrapMono(val, outCard.Width - 52, 12);
            int lh = Txt.LineH(12, Txt.Mono) + 2;
            int ch = 26 + Math.Max(1, Math.Min(3, lines.Count)) * lh + 6;
            if (oy + ch > outCard.Bottom - 8) break;

            var cr = new Rect(outCard.X + 14, oy, outCard.Width - 28, ch);
            dc.FillRoundRect(cr, 9, p.Bg);
            dc.StrokeRoundRect(cr, 9, p.LineSoft, 1);
            dc.FillRoundRect(new Rect(cr.X, cr.Y, 5, cr.Height), 2, col);

            Txt.Draw(dc, cr.X + 14, cr.Y + 7, lbl, col, 10, Txt.Bold);
            int ly = cr.Y + 24;
            for (int k = 0; k < lines.Count && k < 3; k++)
            {
                Txt.Draw(dc, cr.X + 14, ly, lines[k], p.Ink, 12, Txt.Mono);
                ly += lh;
            }
            oy += ch + 8;
        }

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, I18n.T("status.tail"), p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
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
        if (arg == "run") { _app.Engine.InputText = _inputBox.Text; _app.Engine.Compute(); _app.ShowToast(I18n.T("toast.done")); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "export") _app.ExportTxt();
        else if (arg.StartsWith("tool:") && int.TryParse(arg.Substring(5), out int ti))
        {
            _app.Engine.SelectTool((DevTool)ti);
            SyncInput();
        }
        InvalidateVisual();
    }
}
