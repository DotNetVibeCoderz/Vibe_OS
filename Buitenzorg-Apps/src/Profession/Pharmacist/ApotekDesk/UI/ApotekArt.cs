using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ApotekDesk.Core;

namespace ApotekDesk.UI;

public static class ApotekArt
{
    public static Bitmap RenderDoseAndFefo(ApotekEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(320, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 20, 18) : Color.FromArgb(245, 250, 249));

        var (singleMg, singleMl, dailyMg, capped) = eng.CalcPediatricDose();
        var ped = eng.PedDrugs[eng.SelectedPedIdx];
        using var fTitle = new Font("DejaVu Sans Mono", 10f, FontStyle.Bold);
        using var fMed = new Font("DejaVu Sans Mono", 9f, FontStyle.Bold);
        using var fSmall = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Regular);
        using var ink = new SolidBrush(dark ? Color.FromArgb(234, 248, 244) : Color.FromArgb(14, 34, 30));
        using var muted = new SolidBrush(dark ? Color.FromArgb(128, 174, 165) : Color.FromArgb(88, 114, 108));
        using var teal = new SolidBrush(Color.FromArgb(20, 184, 166));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));

        // Top half: Skia Oral Syringe Volume Gauge (0 - 15 mL)
        g.DrawString(I18n.T($"TAKARAN SPUIT SIRUP PEDIATRIK — {ped.Name} ({eng.ChildWeightKg:F1} kg)", $"PEDIATRIC ORAL SYRINGE GAUGE — {ped.Name} ({eng.ChildWeightKg:F1} kg)"), fTitle, teal, 22, 16);

        int syX = 36, syY = 58, syW = w - 120, syH = 56;
        using var barrelBg = new SolidBrush(dark ? Color.FromArgb(18, 38, 34) : Color.FromArgb(228, 240, 237));
        using var barrelPen = new Pen(dark ? Color.FromArgb(56, 116, 106) : Color.FromArgb(130, 168, 160), 2f);
        g.FillRectangle(barrelBg, syX, syY, syW, syH);
        float fillFrac = (float)Math.Clamp(singleMl / 15.0, 0.02, 1.0);
        int fillW = (int)(syW * fillFrac);
        using (var liq = new SolidBrush(capped ? Color.FromArgb(245, 158, 11) : Color.FromArgb(20, 184, 166)))
            g.FillRectangle(liq, syX + 2, syY + 4, Math.Max(4, fillW - 2), syH - 8);
        g.DrawRectangle(barrelPen, syX, syY, syW, syH);
        // Syringe nozzle & plunger
        g.FillRectangle(barrelBg, syX + syW, syY + 18, 28, 20);
        g.DrawRectangle(barrelPen, syX + syW, syY + 18, 28, 20);
        using (var plP = new Pen(Color.FromArgb(245, 158, 11), 3f))
            g.DrawLine(plP, syX + fillW, syY - 4, syX + fillW, syY + syH + 4);

        for (int ml = 0; ml <= 15; ml++)
        {
            float tx = syX + ml * syW / 15f;
            bool maj = ml % 5 == 0;
            g.DrawLine(barrelPen, tx, syY, tx, syY + (maj ? 16 : 9));
            if (maj) g.DrawString($"{ml} mL", fSmall, muted, tx - 14, syY + syH + 6);
        }
        g.DrawString(I18n.T($"Dosis Tunggal: {singleMg:F0} mg = {singleMl:F1} mL ({ped.DosesPerDay}x/hari = {dailyMg:F0} mg/hari)", $"Single Dose: {singleMg:F0} mg = {singleMl:F1} mL ({ped.DosesPerDay}x/day = {dailyMg:F0} mg/day)"), fMed, gold, 36, syY + syH + 30);

        // Bottom half: FEFO Expiry Horizon Chart (Days to Expiry)
        int botTop = syY + syH + 66;
        g.DrawString(I18n.T("HORIZON KADALUARSA BATCH OBAT (FEFO — HARI TERSISA)", "BATCH EXPIRY HORIZON (FEFO — DAYS REMAINING)"), fTitle, teal, 22, botTop);
        int by = botTop + 26;
        int rowH = Math.Max(22, (h - by - 16) / Math.Max(1, eng.Batches.Count));
        int barX = 210, barMaxW = Math.Max(120, w - barX - 96);

        for (int i = 0; i < eng.Batches.Count; i++)
        {
            var b = eng.Batches[i];
            int ry = by + i * rowH;
            string nm = b.DrugName.Length > 21 ? b.DrugName[..21] : b.DrugName;
            g.DrawString($"{b.BatchNo} {nm}", fSmall, ink, 22, ry + 3);
            g.FillRectangle(barrelBg, barX, ry + 3, barMaxW, Math.Max(12, rowH - 8));
            float frac = Math.Clamp(b.DaysToExpiry / 450f, 0.04f, 1f);
            Color c = b.DaysToExpiry <= 60 ? Color.FromArgb(239, 68, 68) : (b.DaysToExpiry <= 120 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(20, 184, 166));
            using var br = new SolidBrush(c);
            g.FillRectangle(br, barX, ry + 3, (int)(barMaxW * frac), Math.Max(12, rowH - 8));
            g.DrawString($"{b.DaysToExpiry}d", fSmall, br, barX + barMaxW + 8, ry + 3);
        }
        return bmp;
    }
}
