using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using BentengKebun.Core;
using Buitenzorg.Maps;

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

        // 1. Hand-Painted GPT Image Flare Bogor Botanical Garden Battlefield Backdrop
        bool hasBg = MapBackdrop.DrawInto(bmp, g, typeof(GardenArt).Assembly, "garden_bg.jpg", 0, 0, w, h);
        if (hasBg)
        {
            using var wash = new SolidBrush(dark ? Color.FromArgb(62, 6, 18, 12) : Color.FromArgb(20, 255, 255, 240));
            g.FillRectangle(wash, 0, 0, w, h);
        }

        using var grassA = new SolidBrush(Rgb(dark ? 0x123022 : 0x6BB57B, hasBg ? 28 : 255));
        using var grassB = new SolidBrush(Rgb(dark ? 0x153727 : 0x77C186, hasBg ? 12 : 255));
        using var pathB  = new SolidBrush(Rgb(dark ? 0x4A3A28 : 0xDEC8A4, hasBg ? 195 : 255));
        using var pathRim = new Pen(Rgb(dark ? 0x785F43 : 0xA88E68, 220), 1.8f);
        using var gridP  = new Pen(Rgb(dark ? 0x22543B : 0xFFFFFF, hasBg ? 52 : 255), 1f);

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
                    if (!hasBg || ((r + c) % 2 == 0))
                        g.FillRectangle((r + c) % 2 == 0 ? grassA : grassB, x, y, cw, ch);
                    g.DrawRectangle(gridP, x, y, cw, ch);
                }
            }
        }

        // Start Gate (0,1) & Conservatory Core (9,2)
        using var gateB = new SolidBrush(Rgb(0xF43F5E, 185));
        using var gateRim = new Pen(Color.White, 2f);
        g.FillEllipse(gateB, 0.14f * cw, 1.14f * ch, cw * 0.72f, ch * 0.72f);
        g.DrawEllipse(gateRim, 0.14f * cw, 1.14f * ch, cw * 0.72f, ch * 0.72f);

        using var coreB = new SolidBrush(Rgb(0x10B981, 205));
        using var coreRim = new Pen(Rgb(0xFBBF24), 3f);
        g.FillEllipse(coreB, 9.08f * cw, 2.08f * ch, cw * 0.84f, ch * 0.84f);
        g.DrawEllipse(coreRim, 9.08f * cw, 2.08f * ch, cw * 0.84f, ch * 0.84f);

        // Hover placement preview
        if (hoverCol >= 0 && hoverRow >= 0 && eng.CanPlace(hoverCol, hoverRow))
        {
            using var hb = new SolidBrush(Rgb(0x38BDF8, 80));
            using var hp = new Pen(Rgb(0x38BDF8), 2.2f);
            g.FillRectangle(hb, hoverCol * cw + 2, hoverRow * ch + 2, cw - 4, ch - 4);
            g.DrawRectangle(hp, hoverCol * cw + 2, hoverRow * ch + 2, cw - 4, ch - 4);
        }

        // 2. Botanical Turrets with Hand-Painted Transparent Sprite + Element Glow Ring
        foreach (var tw in eng.Towers)
        {
            float cx = (tw.Col + 0.5f) * cw, cy = (tw.Row + 0.5f) * ch;
            int col = tw.Kind switch { TowerKind.Bamboo => 0x10B981, TowerKind.Orchid => 0xF59E0B, _ => 0x38BDF8 };

            float rx = tw.Range * cw, ry = tw.Range * ch;
            using var rngP = new Pen(Rgb(col, 68), 1.3f) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(rngP, cx - rx, cy - ry, rx * 2, ry * 2);

            // Ground shadow & type-color halo ring
            float pr = Math.Min(cw, ch) * 0.42f;
            using var aura = new SolidBrush(Rgb(col, 85));
            using var rim = new Pen(Rgb(col), 2.4f);
            g.FillEllipse(aura, cx - pr, cy - pr * 0.72f, pr * 2, pr * 1.44f);
            g.DrawEllipse(rim, cx - pr, cy - pr * 0.72f, pr * 2, pr * 1.44f);

            int sprSz = (int)(Math.Min(cw, ch) * 0.94f);
            bool drewSprite = MapBackdrop.DrawSprite(bmp, g, typeof(GardenArt).Assembly, "tower_botanical.png",
                (int)(cx - sprSz / 2f), (int)(cy - sprSz * 0.58f), sprSz, sprSz);
            if (!drewSprite)
            {
                using var core = new SolidBrush(Rgb(col));
                g.FillEllipse(core, cx - pr * 0.5f, cy - pr * 0.5f, pr, pr);
            }
            // Small elemental gem badge at base of turret for instant class readability
            using var gem = new SolidBrush(Rgb(col));
            using var gemRim = new Pen(Color.White, 1.4f);
            g.FillEllipse(gem, cx - 6, cy + pr * 0.36f - 6, 12, 12);
            g.DrawEllipse(gemRim, cx - 6, cy + pr * 0.36f - 6, 12, 12);
        }

        // 3. Pests with HP Bars & Frost Halo
        foreach (var e in eng.Pests)
        {
            float px = e.X * cw, py = e.Y * ch;
            float rad = Math.Min(cw, ch) * (e.Kind == 2 ? 0.34f : (e.Kind == 1 ? 0.27f : 0.22f));
            int eCol = e.Kind == 2 ? 0xA855F7 : (e.Kind == 1 ? 0xF97316 : 0xF43F5E);

            using (var sh = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                g.FillEllipse(sh, px - rad, py + rad * 0.4f, rad * 2, rad * 0.7f);
            if (e.SlowTimer > 0)
            {
                using var fr = new Pen(Rgb(0x38BDF8), 2.4f);
                g.DrawEllipse(fr, px - rad - 3, py - rad - 3, (rad + 3) * 2, (rad + 3) * 2);
            }
            using var eb = new SolidBrush(Rgb(eCol));
            using var er = new Pen(Color.White, 1.6f);
            g.FillEllipse(eb, px - rad, py - rad, rad * 2, rad * 2);
            g.DrawEllipse(er, px - rad, py - rad, rad * 2, rad * 2);

            // Glowing insect eyes
            using var eye = new SolidBrush(Color.FromArgb(254, 240, 138));
            g.FillEllipse(eye, px - rad * 0.4f, py - rad * 0.22f, rad * 0.3f, rad * 0.3f);
            g.FillEllipse(eye, px + rad * 0.1f, py - rad * 0.22f, rad * 0.3f, rad * 0.3f);

            // HP bar
            float bw = rad * 2.4f, bh = 5f;
            float hpPct = Math.Clamp(e.Hp / Math.Max(1f, e.MaxHp), 0f, 1f);
            using var bgHp = new SolidBrush(Rgb(0x0F172A));
            using var fgHp = new SolidBrush(Rgb(hpPct > 0.45f ? 0x22C55E : 0xEF4444));
            g.FillRectangle(bgHp, px - bw / 2, py - rad - 10, bw, bh);
            g.FillRectangle(fgHp, px - bw / 2, py - rad - 10, bw * hpPct, bh);
        }

        // 4. Active Glowing Projectiles / Energy Beams
        foreach (var s in eng.Shots)
        {
            int scol = s.Kind switch { TowerKind.Bamboo => 0x34D399, TowerKind.Orchid => 0xFBBF24, _ => 0x38BDF8 };
            float x1 = s.X * cw, y1 = s.Y * ch, x2 = s.Tx * cw, y2 = s.Ty * ch;
            using var glow = new Pen(Rgb(scol, 110), s.Kind == TowerKind.Orchid ? 8f : 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var beam = new Pen(Rgb(scol), s.Kind == TowerKind.Orchid ? 3.2f : 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(glow, x1, y1, x2, y2);
            g.DrawLine(beam, x1, y1, x2, y2);
            using var hit = new SolidBrush(Rgb(scol, 180));
            g.FillEllipse(hit, x2 - 7, y2 - 7, 14, 14);
        }

        return bmp;
    }
}
