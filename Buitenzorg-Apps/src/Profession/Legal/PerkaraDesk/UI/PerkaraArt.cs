using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using PerkaraDesk.Core;

namespace PerkaraDesk.UI;

public static class PerkaraArt
{
    public static Bitmap RenderCaseTimeline(Registry reg, int w, int h, bool dark)
    {
        w = Math.Max(360, w); h = Math.Max(260, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(11, 25, 23) : Color.FromArgb(255, 255, 255));

        var m = reg.CurrentCase;
        Color ink = dark ? Color.FromArgb(236, 248, 244) : Color.FromArgb(13, 33, 30);
        Color muted = dark ? Color.FromArgb(148, 186, 178) : Color.FromArgb(78, 108, 102);
        using var fH = new Font("DejaVu Sans", 9.5f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        g.DrawString(I18n.T($"LINI MASA LITIGASI · {m.Number}", $"LITIGATION TIMELINE · {m.Number}"), fH, inkBr, 14, 12);

        // 1. Horizontal 6-Step Litigation Progress Rail
        string[] steps = {
            I18n.T("Gugatan", "Filing"), I18n.T("Mediasi", "Mediation"), I18n.T("Bukti", "Evidence"),
            I18n.T("Putusan", "Verdict"), I18n.T("Banding", "Appeal"), I18n.T("Kasasi", "Cassation")
        };
        int railY = 72, padX = 34, spanW = w - padX * 2;
        using (var railBg = new Pen(dark ? Color.FromArgb(28, 56, 50) : Color.FromArgb(204, 224, 218), 5f))
            g.DrawLine(railBg, padX, railY, padX + spanW, railY);
        float progX = padX + spanW * (m.StageIdx / 5f);
        using (var railFg = new Pen(Color.FromArgb(20, 184, 166), 5f))
            g.DrawLine(railFg, padX, railY, progX, railY);

        for (int i = 0; i < 6; i++)
        {
            float nx = padX + spanW * (i / 5f);
            bool done = i <= m.StageIdx;
            bool cur = i == m.StageIdx;
            Color col = cur ? Color.FromArgb(245, 158, 11) : (done ? Color.FromArgb(20, 184, 166) : (dark ? Color.FromArgb(36, 66, 60) : Color.FromArgb(186, 208, 202)));
            float rad = cur ? 10f : 7f;
            using var br = new SolidBrush(col);
            g.FillEllipse(br, nx - rad, railY - rad, rad * 2, rad * 2);
            if (cur) { using var ring = new Pen(Color.White, 2f); g.DrawEllipse(ring, nx - 13, railY - 13, 26, 26); }
            var sz = g.MeasureString(steps[i], fS);
            g.DrawString(steps[i], fS, cur ? new SolidBrush(Color.FromArgb(245, 158, 11)) : (done ? inkBr : mutBr), Math.Clamp(nx - sz.Width / 2f, 4, w - sz.Width - 4), railY + 16);
        }

        // 2. Statutory Court Deadline Countdown Bars across ALL active matters
        int by = 128;
        g.DrawString(I18n.T("RADAR TENGGAT STATUTORIS (HARI TERSISA · BANDING 14 HARI)", "STATUTORY DEADLINE RADAR (DAYS REMAINING · 14D APPEAL)"), fS, new SolidBrush(Color.FromArgb(56, 189, 248)), 14, by);
        by += 24;

        (string label, string date, int days)[] items = {
            (I18n.T("Sidang Terdekat", "Next Court Hearing"), m.HearingDate, Matter.DaysLeft(m.HearingDate, reg.RefToday)),
            (I18n.T("Batas Banding (14 Hari)", "Appeal Window (14 Days)"), m.AppealDeadline, Matter.DaysLeft(m.AppealDeadline, reg.RefToday)),
            (I18n.T("Memori Kasasi / PK", "Cassation / Review"), m.ReviewDeadline, Matter.DaysLeft(m.ReviewDeadline, reg.RefToday)),
        };

        int maxBarW = w - 28;
        foreach (var it in items)
        {
            if (by + 42 > h) break;
            Color urgency = it.days <= 7 ? Color.FromArgb(239, 68, 68) : (it.days <= 21 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(20, 184, 166));
            g.DrawString($"{it.label}  ({it.date})", fS, inkBr, 14, by);
            string dTxt = it.days <= 0 ? I18n.T("HARI INI!", "TODAY!") : $"H-{it.days} " + I18n.T("hari", "days");
            var dsz = g.MeasureString(dTxt, fS);
            using (var uBr = new SolidBrush(urgency)) g.DrawString(dTxt, fS, uBr, w - dsz.Width - 14, by);
            by += 16;

            using (var trk = new SolidBrush(dark ? Color.FromArgb(22, 46, 40) : Color.FromArgb(226, 238, 235)))
                g.FillRectangle(trk, 14, by, maxBarW, 12);
            double frac = Math.Clamp(1.0 - (it.days / 45.0), 0.14, 1.0);
            using (var fill = new SolidBrush(urgency))
                g.FillRectangle(fill, 14, by, (int)(maxBarW * frac), 12);
            by += 24;
        }

        // 3. Portfolio Claim Value Breakdown Strip at Bottom
        if (by + 44 < h)
        {
            g.DrawString(I18n.T("PORTOFOLIO NILAI SENGKETA PER PERKARA", "DISPUTE CLAIM PORTFOLIO BY MATTER"), fS, mutBr, 14, by + 4);
            by += 22;
            long total = Math.Max(1, reg.TotalClaimIdr);
            Color[] cols = { Color.FromArgb(20, 184, 166), Color.FromArgb(56, 189, 248), Color.FromArgb(245, 158, 11), Color.FromArgb(168, 85, 247) };
            int sx = 14;
            for (int i = 0; i < reg.Cases.Count; i++)
            {
                int segW = Math.Max(18, (int)((w - 28) * (reg.Cases[i].ClaimIdr / (double)total)));
                if (sx + segW > w - 14) segW = w - 14 - sx;
                if (segW > 0)
                {
                    using var sb = new SolidBrush(cols[i % cols.Length]);
                    g.FillRectangle(sb, sx, by, segW - 2, 16);
                    if (segW > 54) g.DrawString(reg.Cases[i].Category, fS, new SolidBrush(Color.FromArgb(8, 18, 16)), sx + 4, by + 2);
                }
                sx += segW;
            }
        }
        return bmp;
    }
}
