using Buitenzorg.UI;
using BoyEmu.Core;

namespace BoyEmu.UI;

public sealed class BoyView : Control
{
    private readonly BoyApp _app;
    private readonly List<(int Id, Rect R, string Arg)> _hits = new();
    private int _hoverId = -1;

    private System.Drawing.Bitmap? _lcdBmp;
    private int _cacheW, _cacheH, _cachePal = -1, _cacheFrame = -1;
    private long _cacheInst = -1;

    public BoyView(BoyApp app)
    {
        _app = app;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var cpu = _app.Cpu;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // Top Bar (48px)
        const int topH = 48;
        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "GB", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "BoyEmu", p.Ink, 16, Txt.Bold);
        x += Txt.Width("BoyEmu", 16, Txt.Bold) + 10;

        // ROM Switcher Tabs
        for (int i = 0; i < BuiltInRoms.All.Count; i++)
        {
            var rom = BuiltInRoms.All[i];
            string lbl = I18n.T(rom.TitleId, rom.TitleEn);
            int tw = Txt.Width(lbl, 11, Txt.Bold) + 16;
            bool act = _app.RomIndex == i;
            var tr = new Rect(x, b.Y + 11, tw, 26);
            dc.FillRoundRect(tr, 7, act ? p.Accent : p.Surface);
            dc.StrokeRoundRect(tr, 7, act ? p.Accent : p.Line, 1);
            Txt.DrawCenter(dc, tr, lbl, act ? p.OnAccent : p.Ink2, 11, Txt.Bold);
            _hits.Add((100 + i, tr, $"rom:{i}"));
            x += tw + 6;
        }

        // Right toolbar buttons
        int rx = b.Right - 14;
        rx = DrawRightBtn(dc, 10, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 11, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        rx = DrawRightBtn(dc, 12, rx, b.Y + 10, 28, I18n.T("Reset", "Reset"), false, "reset");
        rx = DrawRightBtn(dc, 13, rx, b.Y + 10, 28, I18n.T("Simpan .GBS", "Save .GBS"), true, "save");

        // Body Layout: Left Tactile DMG Handheld Console + Right SM83 CPU & PPU Debugger (310px)
        const int pad = 14;
        const int dbgW = 310;
        int mainY = b.Y + topH + pad;
        int mainH = Math.Max(300, b.Height - topH - pad * 2);
        int leftW = Math.Max(360, b.Width - dbgW - pad * 3);

        // ---- LEFT: GAME BOY DMG SHELL & 160x144 LCD ----
        var shell = new Rect(b.X + pad, mainY, leftW, mainH);
        dc.FillRoundRect(shell, 18, p.Shell);
        dc.StrokeRoundRect(shell, 18, p.Line, 2);

        // Dark LCD Bezel with Power LED + "DOT MATRIX WITH STEREO SOUND"
        int bezelPad = 18;
        int controlsH = 128;
        int bezelH = Math.Max(200, shell.Height - controlsH - bezelPad * 2);
        var bezel = new Rect(shell.X + bezelPad, shell.Y + bezelPad, shell.Width - bezelPad * 2, bezelH);
        dc.FillRoundRect(bezel, 14, p.Bezel);
        dc.StrokeRoundRect(bezel, 14, p.LineSoft, 1);

        // Bezel Header Strip
        Txt.Draw(dc, bezel.X + 14, bezel.Y + 8, "DOT MATRIX WITH STEREO SOUND", 0x94A3B8, 9, Txt.Bold);
        Txt.DrawRight(dc, bezel.Right - 14, bezel.Y + 8, $"DMG-01 · {cpu.RomTitle}", 0xCBD5E1, 9, Txt.Mono);

        // Power LED
        int ledX = bezel.X + 18, ledY = bezel.Y + bezel.Height / 2 - 12;
        dc.FillRoundRect(new Rect(ledX, ledY, 10, 10), 5, p.Led);
        Txt.Draw(dc, ledX - 8, ledY + 16, "PWR", 0x94A3B8, 8, Txt.Bold);

        // Aspect-locked 10:9 LCD viewport (160x144)
        int availW = bezel.Width - 76;
        int availH = bezel.Height - 40;
        int lcdW = Math.Min(availW, availH * 160 / 144);
        int lcdH = lcdW * 144 / 160;
        if (lcdH > availH) { lcdH = availH; lcdW = lcdH * 160 / 144; }
        int lcdX = bezel.X + 46 + (availW - lcdW) / 2;
        int lcdY = bezel.Y + 26 + (availH - lcdH) / 2;

        if (_lcdBmp == null || _cacheW != lcdW || _cacheH != lcdH || _cachePal != _app.PaletteIndex ||
            _cacheFrame != cpu.FrameCount || _cacheInst != cpu.Instructions)
        {
            _lcdBmp?.Dispose();
            _lcdBmp = BoyArt.RenderLcd(cpu, _app.PaletteIndex, lcdW, lcdH);
            _cacheW = lcdW; _cacheH = lcdH; _cachePal = _app.PaletteIndex;
            _cacheFrame = cpu.FrameCount; _cacheInst = cpu.Instructions;
        }
        dc.DrawImage(_lcdBmp, lcdX, lcdY);
        dc.StrokeRoundRect(new Rect(lcdX - 2, lcdY - 2, lcdW + 4, lcdH + 4), 4, 0x0F172A, 2);

        // Tactile DMG Controls Area below Bezel
        int ctrlY = bezel.Bottom + 14;
        // Left D-Pad
        int dpX = shell.X + 48, dpY = ctrlY + 10;
        DrawPadBtn(dc, 200, dpX + 34, dpY, 32, 28, "U", "btn:up");
        DrawPadBtn(dc, 201, dpX, dpY + 30, 32, 28, "L", "btn:left");
        DrawPadBtn(dc, 202, dpX + 34, dpY + 30, 32, 28, "+", "stepframe");
        DrawPadBtn(dc, 203, dpX + 68, dpY + 30, 32, 28, "R", "btn:right");
        DrawPadBtn(dc, 204, dpX + 34, dpY + 60, 32, 28, "D", "btn:down");

        // Center Palette Switcher & Frame Step Controls
        int midX = shell.X + shell.Width / 2 - 96;
        Txt.Draw(dc, midX, ctrlY + 4, I18n.T("PALET LCD", "LCD PALETTE"), p.Ink3, 9, Txt.Bold);
        string palName = I18n.IsEn ? BoyArt.PaletteNamesEn[_app.PaletteIndex] : BoyArt.PaletteNamesId[_app.PaletteIndex];
        DrawActionBtn(dc, 210, midX, ctrlY + 20, 192, 28, palName, false, "palette");
        DrawActionBtn(dc, 211, midX, ctrlY + 56, 92, 28, I18n.T("+1 Frame", "+1 Frame"), true, "stepframe");
        DrawActionBtn(dc, 212, midX + 100, ctrlY + 56, 92, 28, I18n.T("+10 Frame", "+10 Frames"), false, "step10");

        // Right Iconic Magenta A / B Buttons
        int abX = shell.Right - 134, abY = ctrlY + 22;
        DrawRoundAction(dc, 220, abX, abY + 24, 42, "B", p.Magenta, "btn:b");
        DrawRoundAction(dc, 221, abX + 54, abY + 4, 42, "A", p.Magenta, "btn:a");
        Txt.Draw(dc, abX + 14, abY + 72, "B", p.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, abX + 68, abY + 52, "A", p.Ink3, 10, Txt.Bold);

        // ---- RIGHT: LIVE SHARP SM83 CPU & REGISTER DEBUGGER ----
        var dbg = new Rect(shell.Right + pad, mainY, dbgW, mainH);
        dc.FillRoundRect(dbg, 14, p.Panel);
        dc.StrokeRoundRect(dbg, 14, p.Line, 1);

        int dx = dbg.X + 14, dy = dbg.Y + 14, dw = dbg.Width - 28;
        Txt.Draw(dc, dx, dy, I18n.T("DEBUGGER CPU SHARP SM83", "SHARP SM83 CPU DEBUGGER"), p.Accent, 11, Txt.Bold);
        dy += 22;

        // 16-bit Register Pairs Grid (3x2)
        int rw = (dw - 12) / 3;
        DrawRegBox(dc, dx, dy, rw, "AF", $"${cpu.AF:X4}");
        DrawRegBox(dc, dx + rw + 6, dy, rw, "BC", $"${cpu.BC:X4}");
        DrawRegBox(dc, dx + (rw + 6) * 2, dy, rw, "DE", $"${cpu.DE:X4}");
        dy += 46;
        DrawRegBox(dc, dx, dy, rw, "HL", $"${cpu.HL:X4}");
        DrawRegBox(dc, dx + rw + 6, dy, rw, "SP", $"${cpu.SP:X4}");
        DrawRegBox(dc, dx + (rw + 6) * 2, dy, rw, "PC", $"${cpu.PC:X4}", highlight: true);
        dy += 50;

        // CPU Flags Bar (Z N H C)
        string flagsStr = $"Z:{(cpu.FlagZ ? 1 : 0)}  N:{(cpu.FlagN ? 1 : 0)}  H:{(cpu.FlagH ? 1 : 0)}  C:{(cpu.FlagC ? 1 : 0)}";
        var flRect = new Rect(dx, dy, dw, 28);
        dc.FillRoundRect(flRect, 7, p.Surface);
        dc.StrokeRoundRect(flRect, 7, p.LineSoft, 1);
        Txt.Draw(dc, dx + 10, dy + 6, "FLAGS", p.Ink3, 10, Txt.Bold);
        Txt.DrawRight(dc, dx + dw - 10, dy + 6, flagsStr, p.Amber, 11, Txt.Mono);
        dy += 36;

        // PPU & Cycle Telemetry
        var telRect = new Rect(dx, dy, dw, 58);
        dc.FillRoundRect(telRect, 8, p.Surface);
        dc.StrokeRoundRect(telRect, 8, p.LineSoft, 1);
        Txt.Draw(dc, dx + 10, dy + 7,  $"LCDC: ${cpu.Mem[0xFF40]:X2}   SCX: {cpu.Mem[0xFF43]:000}   SCY: {cpu.Mem[0xFF42]:000}", p.Ink2, 10, Txt.Mono);
        Txt.Draw(dc, dx + 10, dy + 23, $"HRAM $FF80: ${cpu.Mem[0xFF80]:X2}   FRAMES: {cpu.FrameCount}", p.Ink2, 10, Txt.Mono);
        Txt.Draw(dc, dx + 10, dy + 39, $"CYCLES: {cpu.TotalCycles:N0}", p.Accent, 10, Txt.Mono);
        dy += 68;

        // Live Disassembly at PC
        Txt.Draw(dc, dx, dy, I18n.T("DISASSEMBLY LIVE (PC)", "LIVE DISASSEMBLY (PC)"), p.Ink3, 10, Txt.Bold);
        dy += 18;
        int disH = Math.Max(90, dbg.Bottom - dy - 56);
        var disRect = new Rect(dx, dy, dw, disH);
        dc.FillRoundRect(disRect, 8, p.Surface);
        dc.StrokeRoundRect(disRect, 8, p.LineSoft, 1);

        ushort curPc = cpu.PC;
        int ly = disRect.Y + 8;
        for (int row = 0; row < 7 && ly + 16 < disRect.Bottom - 4; row++)
        {
            string asm = cpu.Disassemble(curPc, out int sz);
            bool isPc = row == 0;
            if (isPc) dc.FillRoundRect(new Rect(disRect.X + 4, ly - 2, disRect.Width - 8, 18), 4, p.AccentSoft);
            Txt.Draw(dc, disRect.X + 10, ly, $"{(isPc ? ">" : " ")} ${curPc:X4}: {asm}", isPc ? p.Ink : p.Ink2, 11, Txt.Mono);
            curPc = (ushort)(curPc + sz);
            ly += 19;
        }

        // Single-Step Opcode & Status Toast
        int footY = dbg.Bottom - 44;
        DrawActionBtn(dc, 230, dx, footY, (dw - 6) / 2, 30, I18n.T("Langkah 1 Opcode", "Step 1 Opcode"), false, "stepop");
        DrawActionBtn(dc, 231, dx + (dw - 6) / 2 + 6, footY, (dw - 6) / 2, 30, I18n.T("Muat .GBS", "Load .GBS"), false, "load");

        if (!string.IsNullOrEmpty(_app.Toast))
        {
            var tr = new Rect(shell.X + 18, shell.Bottom - 26, shell.Width - 36, 20);
            Txt.DrawCenter(dc, tr, _app.Toast, p.Accent, 10, Txt.Bold);
        }
    }

    private void DrawRegBox(DrawingContext dc, int x, int y, int w, string name, string val, bool highlight = false)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, 40);
        dc.FillRoundRect(r, 8, highlight ? p.AccentSoft : p.Surface);
        dc.StrokeRoundRect(r, 8, highlight ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, new Rect(x, y + 4, w, 14), name, p.Ink3, 9, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(x, y + 18, w, 18), val, highlight ? p.Accent : p.Ink, 12, Txt.Mono);
    }

    private void DrawPadBtn(DrawingContext dc, int id, int x, int y, int w, int h, string label, string arg)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 6, hov ? p.Accent : 0x1E2230);
        dc.StrokeRoundRect(r, 6, p.Line, 1);
        Txt.DrawCenter(dc, r, label, 0xF8FAFC, 11, Txt.Bold);
        _hits.Add((id, r, arg));
    }

    private void DrawRoundAction(DrawingContext dc, int id, int x, int y, int sz, string label, int col, string arg)
    {
        var r = new Rect(x, y, sz, sz);
        dc.FillRoundRect(r, sz / 2, col);
        dc.StrokeRoundRect(r, sz / 2, 0xF472B6, 1);
        Txt.DrawCenter(dc, r, label, 0xFFFFFF, 14, Txt.Bold);
        _hits.Add((id, r, arg));
    }

    private void DrawActionBtn(DrawingContext dc, int id, int x, int y, int w, int h, string label, bool primary, string arg)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, primary ? p.Accent : (hov ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 7, primary ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
    }

    private int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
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

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Keys.Right || e.Key == 'd' || e.Key == 'D') _app.PulseButton(GbButton.Right);
        else if (e.Key == Keys.Left || e.Key == 'a' || e.Key == 'A') _app.PulseButton(GbButton.Left);
        else if (e.Key == Keys.Up || e.Key == 'w' || e.Key == 'W') _app.PulseButton(GbButton.Up);
        else if (e.Key == Keys.Down || e.Key == 's' || e.Key == 'S') _app.PulseButton(GbButton.Down);
        else if (e.Key == 'z' || e.Key == 'Z' || e.Key == ' ') _app.PulseButton(GbButton.A);
        else if (e.Key == 'x' || e.Key == 'X') _app.PulseButton(GbButton.B);
        InvalidateVisual();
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

    private void HandleAction(string arg)
    {
        if (arg.StartsWith("rom:"))
        {
            if (int.TryParse(arg[4..], out int idx)) _app.SelectRom(idx);
        }
        else switch (arg)
        {
            case "theme": _app.ToggleTheme(); break;
            case "lang": I18n.Toggle(); break;
            case "reset": _app.ResetRom(); break;
            case "palette": _app.NextPalette(); break;
            case "stepframe": _app.Cpu.RunFrame(); break;
            case "step10": for (int i = 0; i < 10; i++) _app.Cpu.RunFrame(); break;
            case "stepop": _app.Cpu.Step(); _app.Cpu.RenderPpu(); break;
            case "save": _app.SaveSlot(); break;
            case "load": _app.LoadSlot(); break;
            case "btn:up": _app.PulseButton(GbButton.Up); break;
            case "btn:down": _app.PulseButton(GbButton.Down); break;
            case "btn:left": _app.PulseButton(GbButton.Left); break;
            case "btn:right": _app.PulseButton(GbButton.Right); break;
            case "btn:a": _app.PulseButton(GbButton.A); break;
            case "btn:b": _app.PulseButton(GbButton.B); break;
        }
        InvalidateVisual();
    }
}
