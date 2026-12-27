using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using BentengKebun.Core;

namespace BentengKebun.UI;

public static class GardenArt
{
    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap RenderField(GardenEngine eng, int w, int h, int hoverCol, int hoverRow, bool dark)
    {
        if (w < 160 || h < 120) return null;
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float cw = w / (float)GardenEngine.Cols;
        float ch = h / (float)GardenEngine.Rows;

        // 1. Botanical Terraced Garden Tiles & Stone Pathway
        using var grassA = new SolidBrush(Rgb(dark ? 0x123022 : 0x6BB57B));
        using var grassB = new SolidBrush(Rgb(dark ? 0x153727 : 0x77C186));
        using var pathB  = new SolidBrush(Rgb(dark ? 0x3D3226 : 0xD6C29F));
        using var pathRim = new Pen(Rgb(dark ? 0x574837 : 0xB39B76), 1.4f);
        using var gridP  = new Pen(Rgb(dark ? 0x0C2318 : 0x559B65), 1f);

        for (int r = 0; r < GardenEngine.Rows; r++)
        {
            for (int c = 0; c < GardenEngine.Cols; c++)
            {
                float x = c * cw, y = r * ch;
                if (eng.IsPath[r, c])
                {
                    g.FillRectangle(pathB, x, y, cw, ch);
                    g.DrawRectangle(pathRim, x + 2, y + 2, cw - 4, ch - 4);
                }
                else
                {
                    g.FillRectangle((r + c) % 2 == 0 ? grassA : grassB, x, y, cw, ch);
                    g.DrawRectangle(gridP, x, y, cw, ch);
                }
            }
        }

        // Start Gate (0,1) & Conservatory Core (9,2)
        using var gateB = new SolidBrush(Rgb(0xF43F5E, 140));
        g.FillEllipse(gateB, 0.15f * cw, 1.15f * ch, cw * 0.7f, ch * 0.7f);
        using var coreB = new SolidBrush(Rgb(0x10B981, 180));
        using var coreRim = new Pen(Rgb(0xFBBF24), 2.5f);
        g.FillEllipse(coreB, 9.10f * cw, 2.10f * ch, cw * 0.8f, ch * 0.8f);
        g.DrawEllipse(coreRim, 9.10f * cw, 2.10f * ch, cw * 0.8f, ch * 0.8f);

        // Hover placement preview
        if (hoverCol >= 0 && hoverRow >= 0 && eng.CanPlace(hoverCol, hoverRow))
        {
            using var hb = new SolidBrush(Rgb(0x38BDF8, 65));
            using var hp = new Pen(Rgb(0x38BDF8), 2f);
            g.FillRectangle(hb, hoverCol * cw + 2, hoverRow * ch + 2, cw - 4, ch - 4);
            g.DrawRectangle(hp, hoverCol * cw + 2, hoverRow * ch + 2, cw - 4, ch - 4);
        }

        // 2. Botanical Turrets + subtle range rings
        foreach (var tw in eng.Towers)
        {
            float cx = (tw.Col + 0.5f) * cw, cy = (tw.Row + 0.5f) * ch;
            int col = tw.Kind switch { TowerKind.Bamboo => 0x10B981, TowerKind.Orchid => 0xF59E0B, _ => 0x38BDF8 };

            float rx = tw.Range * cw, ry = tw.Range * ch;
            using var rngP = new Pen(Rgb(col, 55), 1.2f) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(rngP, cx - rx, cy - ry, rx * 2, ry * 2);

            // Stone pedestal
            float pr = Math.Min(cw, ch) * 0.36f;
            using var ped = new SolidBrush(Rgb(dark ? 0x1E293B : 0x334155));
            using var rim = new Pen(Rgb(col), 2.2f);
            g.FillEllipse(ped, cx - pr, cy - pr, pr * 2, pr * 2);
            g.DrawEllipse(rim, cx - pr, cy - pr, pr * 2, pr * 2);

            // Glowing crystal/turret core
            float cr = pr * 0.52f;
            using var core = new SolidBrush(Rgb(col));
            g.FillEllipse(core, cx - cr, cy - cr, cr * 2, cr * 2);
        }

        // 3. Pests with HP Bars & Frost Halo
        foreach (var e in eng.Pests)
        {
            float px = e.X * cw, py = e.Y * ch;
            float rad = Math.Min(cw, ch) * (e.Kind == 2 ? 0.34f : (e.Kind == 1 ? 0.27f : 0.22f));
            int eCol = e.Kind == 2 ? 0xA855F7 : (e.Kind == 1 ? 0xF97316 : 0xF43F5E);

            if (e.SlowTimer > 0)
            {
                using var fr = new Pen(Rgb(0x38BDF8), 2.2f);
                g.DrawEllipse(fr, px - rad - 3, py - rad - 3, (rad + 3) * 2, (rad + 3) * 2);
            }
            using var eb = new SolidBrush(Rgb(eCol));
            using var er = new Pen(Color.White, 1.3f);
            g.FillEllipse(eb, px - rad, py - rad, rad * 2, rad * 2);
            g.DrawEllipse(er, px - rad, py - rad, rad * 2, rad * 2);

            // HP bar
            float bw = rad * 2.3f, bh = 4f;
            float hpPct = Math.Clamp(e.Hp / Math.Max(1f, e.MaxHp), 0f, 1f);
            using var bgHp = new SolidBrush(Rgb(0x0F172A));
            using var fgHp = new SolidBrush(Rgb(hpPct > 0.45f ? 0x22C55E : 0xEF4444));
            g.FillRectangle(bgHp, px - bw / 2, py - rad - 9, bw, bh);
            g.FillRectangle(fgHp, px - bw / 2, py - rad - 9, bw * hpPct, bh);
        }

        // 4. Active Glowing Projectiles / Energy Beams
        foreach (var s in eng.Shots)
        {
            int scol = s.Kind switch { TowerKind.Bamboo => 0x34D399, TowerKind.Orchid => 0xFBBF24, _ => 0x38BDF8 };
            float x1 = s.X * cw, y1 = s.Y * ch, x2 = s.Tx * cw, y2 = s.Ty * ch;
            using var glow = new Pen(Rgb(scol, 95), s.Kind == TowerKind.Orchid ? 7f : 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var beam = new Pen(Rgb(scol), s.Kind == TowerKind.Orchid ? 3f : 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(glow, x1, y1, x2, y2);
            g.DrawLine(beam, x1, y1, x2, y2);
            using var hit = new SolidBrush(Rgb(scol, 160));
            g.FillEllipse(hit, x2 - 6, y2 - 6, 12, 12);
        }

        return bmp;
    }
}
