using Buitenzorg.UI;
using GudangWMS.Core;
using static GudangWMS.Core.I18n;

namespace GudangWMS.UI;

public sealed partial class WarehouseView : Control
{
    public Window W { get; }
    readonly Warehouse db;
    readonly List<(Rect Area, Action Click)> buttons = new();
    bool dark;
    int tab, selected, quantity = 1, offset;
    string code = "", status = "";
    bool blocked;

    public WarehouseView(int width, int height, bool dark, int tab, string? testDir = null)
    {
        this.dark = dark;
        this.tab = tab;
        db = new Warehouse(testDir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/GUDANGWM" :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Buitenzorg", "GudangWMS")));
        Focusable = true;
        W = new Window("GudangWMS", width, height, testDir != null) { Content = this };
        W.Adaptive(_ => { InvalidateMeasure(); InvalidateVisual(); });
        Focus();
    }

    void Pick(int index)
    {
        blocked = index < 0;
        if (!blocked) selected = index;
        quantity = 1;
        code = "";
        status = blocked ? T("Barcode tidak dikenal", "Unknown barcode") : "";
    }

    void Save(string kind)
    {
        if (blocked || code.Length > 0)
        {
            status = T("Pilih rak atau pindai ulang", "Select a rack or rescan");
            return;
        }
        try
        {
            if (!db.Post(selected, kind, quantity))
            {
                status = T("Jumlah tidak valid", "Invalid quantity");
                return;
            }
            status = Warehouse.Position(selected) + "   " + T("Tersimpan", "Saved");
            quantity = 1;
            offset = 0;
        }
        catch (Exception)
        {
            status = T("Gagal menyimpan", "Save failed");
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key >= '0' && e.Key <= '9')
        {
            if (code.Length < 6) code += e.Key;
            status = "";
        }
        else if (e.Key == Keys.Enter && code.Length > 0)
        {
            Pick(db.Find(code));
            tab = 0;
        }
        else if (e.Key == '\b' && code.Length > 0) code = code[..^1];
        else return;
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var b in buttons)
        {
            if (!b.Area.Contains(e.X, e.Y)) continue;
            b.Click();
            InvalidateVisual();
            return;
        }
    }

    public override void Render(DrawingContext dc)
    {
        var p = dark ? Theme.Dark : Theme.Light;
        var r = Bounds;
        buttons.Clear();
        dc.FillRect(r, p.Bg);
        int x = r.X + 18, y = r.Y + 14, right = r.Right - 18;
        void Button(int left, int top, int width, string text, Action click, bool active = false)
        {
            var area = new Rect(left, top, width, 32);
            dc.FillRoundRect(area, 7, active ? p.Accent : p.Surface);
            Txt.DrawCenter(dc, area, text, active ? p.OnAccent : p.Ink, 12, Txt.Bold);
            buttons.Add((area, click));
        }
        Txt.Draw(dc, x, y + 4, "GudangWMS", p.Ink, 19, Txt.Bold);
        Button(x + 158, y, 108, T("Peta rak", "Rack map"), () => tab = 0, tab == 0);
        Button(x + 274, y, 108, T("Mutasi", "Movements"), () => tab = 1, tab == 1);
        Button(right - 144, y, 50, IsEn ? "EN" : "ID", () => { IsEn = !IsEn; status = ""; });
        Button(right - 86, y, 86, dark ? T("Terang","Light") : T("Gelap","Dark"), () => dark = !dark);
        y += 57;
        Button(right - 312, y - 7, 94, T("Kamera", "Camera"), () =>
        {
            try { Pick(db.Find(Barcode.Capture())); }
            catch (Exception) { Pick(-1); }
            if (blocked) status = T("Gagal pindai Code 39", "Code 39 scan failed");
            tab = 0;
        });
        int low = Enumerable.Range(0, db.Items.Length).Count(db.Low);
        Txt.Draw(dc, x, y, T("TOTAL UNIT  ", "TOTAL UNITS  ") + db.Stock.Sum(), p.Ink, 14, Txt.Bold);
        Txt.Draw(dc, x + 190, y, T("PESAN ULANG  ", "REORDER  ") + low, p.Gold, 14, Txt.Bold);
        Txt.DrawRight(dc, right, y, "Barcode + Enter   " + (code.Length == 0 ? "_____" : code), p.Cyan, 13, Txt.Mono);
        y += 40;
        if (tab == 1)
        {
            Txt.Draw(dc, x, y, T("Riwayat terbaru  /  UTC", "Latest movements  /  UTC"), p.Ink, 16, Txt.Bold);
            Button(right - 114, y, 52, "<", () => offset = Math.Max(0, offset - 1));
            Button(right - 54, y, 54, ">", () => offset = Math.Min(Math.Max(0, db.History.Count - 1), offset + 1));
            y += 46;
            Txt.Draw(dc, x, y, T("WAKTU                 RAK    BARCODE    JENIS    MUTASI    SALDO",
                                 "TIME                  RACK   BARCODE    TYPE     CHANGE    BALANCE"), p.Accent, 13, Txt.Mono);
            y += 26;
            if (db.History.Count == 0) Txt.Draw(dc, x, y, T("Belum ada transaksi", "No movements yet"), p.Ink2, 14, Txt.Reg);
            for (int i = db.History.Count - 1 - offset; i >= 0 && y < r.Bottom - 40; i--, y += 32)
            {
                var m = db.History[i];
                string kind = m.Kind == "IN" ? T("Masuk","In") : m.Kind == "OUT" ? T("Keluar","Out") : T("Opname","Count");
                Txt.Draw(dc, x, y, $"{m.Time}   {Warehouse.Position(m.Rack)}    {db.Items[m.Rack].Code}      {kind,-9}{m.Delta,-10}{m.Balance}", p.Ink, 13, Txt.Mono);
            }
            return;
        }

        int side = right - 224, w = (side - x - 10) / 4, h = (r.Bottom - y - 24) / 3;
        for (int i = 0; i < db.Items.Length; i++)
        {
            int index = i;
            var a = new Rect(x + i % 4 * w, y + i / 4 * h, w - 9, h - 9);
            var item = db.Items[i];
            dc.FillRoundRect(a, 10, selected == i ? p.AccentSoft : p.Panel);
            dc.StrokeRoundRect(a, 10, selected == i ? p.Accent : p.Line, 2);
            int ink = db.Low(i) ? p.Gold : p.Accent;
            Txt.Draw(dc, a.X + 9, a.Y + 10, Warehouse.Position(i), ink, 13, Txt.Bold);
            Txt.DrawRight(dc, a.Right - 8, a.Y + 10, item.Code, p.Ink3, 11, Txt.Mono);
            Txt.Draw(dc, a.X + 9, a.Y + 36, T(item.Id,item.En), p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, a.X + 9, a.Bottom - 41, db.Stock[i].ToString(), ink, 22, Txt.Bold);
            buttons.Add((a, () => Pick(index)));
        }
        dc.FillRoundRect(new Rect(side, y, 224, h * 3 - 9), 10, p.Panel);
        side += 14;
        var current = db.Items[selected];
        Txt.Draw(dc, side, y + 16, Warehouse.Position(selected) + "  /  " + T(current.Id,current.En), p.Ink, 16, Txt.Bold);
        Txt.Draw(dc, side, y + 46, T("Batas pesan  ", "Reorder at  ") + current.Minimum, p.Gold, 13, Txt.Reg);
        Txt.Draw(dc, side, y + 85, T("Jumlah", "Quantity"), p.Ink2, 13, Txt.Bold);
        Txt.DrawRight(dc, right - 15, y + 81, quantity.ToString(), p.Ink, 18, Txt.Bold);
        int left = side;
        foreach (int delta in new[] { -10, -1, 1, 10 })
        {
            Button(left, y + 114, 45, delta > 0 ? "+" + delta : delta.ToString(), () => quantity = Math.Clamp(quantity + delta, 0, 99999));
            left += 50;
        }
        Button(side, y + 166, 196, T("Barang masuk", "Receive"), () => Save("IN"), true);
        Button(side, y + 206, 196, T("Barang keluar", "Dispatch"), () => Save("OUT"));
        Button(side, y + 246, 196, T("Opname = ", "Set stock = ") + quantity, () => Save("COUNT"));
        Txt.Draw(dc, side, y + 293, status, p.Gold, 12, Txt.Bold);
    }
}
