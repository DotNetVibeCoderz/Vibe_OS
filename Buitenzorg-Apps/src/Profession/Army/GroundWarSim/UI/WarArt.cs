using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using GroundWarSim.Core;

namespace GroundWarSim.UI;

public static class WarArt
{
    public static Bitmap RenderTacticalMap(WarEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(360, width), h = Math.Max(220, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(14, 22, 16) : Color.FromArgb(228, 238, 226));

        float tw = (float)w / WarEngine.MapW;
        float th = (float)h / WarEngine.MapH;

        for (int y = 0; y < WarEngine.MapH; y++)
        {
            for (int x = 0; x < WarEngine.MapW; x++)
            {
                float px = x * tw, py = y * th;
                var kind = eng.Terrain[x, y];
                Color c = kind switch
                {
                    TerrainKind.River  => dark ? Color.FromArgb(16, 56, 88) : Color.FromArgb(96, 175, 228),
                    TerrainKind.Bridge => dark ? Color.FromArgb(118, 92, 54) : Color.FromArgb(182, 152, 102),
                    TerrainKind.Hill   => dark ? Color.FromArgb(62, 56, 40) : Color.FromArgb(186, 172, 134),
                    TerrainKind.Forest => dark ? Color.FromArgb(20, 52, 32) : Color.FromArgb(112, 168, 118),
                    TerrainKind.Town   => dark ? Color.FromArgb(52, 56, 68) : Color.FromArgb(172, 178, 190),
                    _                  => dark ? Color.FromArgb(24, 38, 26) : Color.FromArgb(178, 208, 168)
                };
                using (var br = new SolidBrush(c)) g.FillRectangle(br, px, py, tw + 0.6f, th + 0.6f);

                if (kind == TerrainKind.Hill)
                {
                    using var cp = new Pen(dark ? Color.FromArgb(105, 94, 64) : Color.FromArgb(132, 118, 82), 1.4f);
                    g.DrawEllipse(cp, px + tw * 0.16f, py + th * 0.18f, tw * 0.68f, th * 0.64f);
                }
                else if (kind == TerrainKind.Forest)
                {
                    using var tb = new SolidBrush(dark ? Color.FromArgb(30, 82, 48) : Color.FromArgb(66, 126, 74));
                    g.FillEllipse(tb, px + tw * 0.22f, py + th * 0.2f, tw * 0.36f, th * 0.36f);
                    g.FillEllipse(tb, px + tw * 0.45f, py + th * 0.44f, tw * 0.34f, th * 0.34f);
                }
                else if (kind == TerrainKind.Town)
                {
                    using var bb = new SolidBrush(dark ? Color.FromArgb(128, 140, 158) : Color.FromArgb(92, 104, 122));
                    g.FillRectangle(bb, px + tw * 0.22f, py + th * 0.22f, tw * 0.24f, th * 0.26f);
                    g.FillRectangle(bb, px + tw * 0.52f, py + th * 0.46f, tw * 0.28f, th * 0.30f);
                }
            }
        }

        // Grid overlay
        using (var gPen = new Pen(Color.FromArgb(dark ? 38 : 42, 255, 255, 255), 1f))
        {
            for (int x = 1; x < WarEngine.MapW; x++) g.DrawLine(gPen, x * tw, 0, x * tw, h);
            for (int y = 1; y < WarEngine.MapH; y++) g.DrawLine(gPen, 0, y * th, w, y * th);
        }

        // Active Fire Engagement Vectors (Tracers / Artillery Arcs)
        foreach (var f in eng.LastFires)
        {
            float x1 = (f.Fx + 0.5f) * tw, y1 = (f.Fy + 0.5f) * th;
            float x2 = (f.Tx + 0.5f) * tw, y2 = (f.Ty + 0.5f) * th;
            Color fc = f.Blue ? Color.FromArgb(210, 56, 189, 248) : Color.FromArgb(210, 239, 68, 68);
            using var pen = new Pen(fc, 2.2f) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, x1, y1, x2, y2);
        }

        // NATO-style Tactical Unit Symbols + HP bars
        using var fTag = new Font("DejaVu Sans Mono", 7.5f, FontStyle.Bold);
        foreach (var u in eng.Units.Where(x => x.Alive))
        {
            float cx = (u.X + 0.5f) * tw, cy = (u.Y + 0.5f) * th;
            float uw = tw * 0.72f, uh = th * 0.56f;
            float ux = cx - uw / 2f, uy = cy - uh / 2f;

            Color bg = u.IsBlue ? Color.FromArgb(14, 72, 118) : Color.FromArgb(128, 24, 28);
            Color bd = u.IsBlue ? Color.FromArgb(56, 189, 248) : Color.FromArgb(248, 113, 113);
            if (u.Id == eng.SelectedUnitId) bd = Color.FromArgb(251, 191, 36);

            using (var br = new SolidBrush(bg)) g.FillRectangle(br, ux, uy, uw, uh);
            using (var pen = new Pen(bd, u.Id == eng.SelectedUnitId ? 2.6f : 1.8f)) g.DrawRectangle(pen, ux, uy, uw, uh);

            string sym = u.Role switch
            {
                UnitRole.Armor => "TNK",
                UnitRole.Artillery => "ART",
                UnitRole.AirDef => "SAM",
                _ => "INF"
            };
            var sz = g.MeasureString(sym, fTag);
            g.DrawString(sym, fTag, Brushes.White, cx - sz.Width / 2f, cy - sz.Height / 2f);

            // Mini HP bar under symbol
            float bw = uw;
            using (var hbg = new SolidBrush(Color.FromArgb(180, 10, 14, 18))) g.FillRectangle(hbg, ux, uy + uh + 2, bw, 4);
            using (var hfg = new SolidBrush(u.Hp > 45 ? Color.FromArgb(16, 185, 129) : Color.FromArgb(245, 158, 11)))
                g.FillRectangle(hfg, ux, uy + uh + 2, bw * (u.Hp / 100f), 4);
        }

        return bmp;
    }
}
