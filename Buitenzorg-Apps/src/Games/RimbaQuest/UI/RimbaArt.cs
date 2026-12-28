using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using RimbaQuest.Core;

namespace RimbaQuest.UI;

public static class RimbaArt
{
    public static Bitmap RenderWorld(RimbaEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(320, width);
        int h = Math.Max(200, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(10, 18, 14) : Color.FromArgb(228, 240, 231));

        float tw = (float)w / RimbaEngine.MapW;
        float th = (float)h / RimbaEngine.MapH;

        // 1. Draw Terrain Tiles
        for (int y = 0; y < RimbaEngine.MapH; y++)
        {
            for (int x = 0; x < RimbaEngine.MapW; x++)
            {
                float px = x * tw, py = y * th;
                var tile = eng.Map[x, y];
                bool alt = ((x + y) & 1) == 0;

                switch (tile)
                {
                    case TileKind.Grass:
                    {
                        var col = dark
                            ? (alt ? Color.FromArgb(25, 62, 41) : Color.FromArgb(22, 56, 37))
                            : (alt ? Color.FromArgb(118, 184, 126) : Color.FromArgb(106, 174, 116));
                        using var br = new SolidBrush(col);
                        g.FillRectangle(br, px, py, tw + 0.6f, th + 0.6f);
                        if (((x * 7 + y * 13) % 3) == 0)
                        {
                            using var tuft = new Pen(dark ? Color.FromArgb(46, 108, 68) : Color.FromArgb(74, 142, 86), 1.6f);
                            g.DrawLine(tuft, px + tw * 0.30f, py + th * 0.72f, px + tw * 0.24f, py + th * 0.54f);
                            g.DrawLine(tuft, px + tw * 0.30f, py + th * 0.72f, px + tw * 0.38f, py + th * 0.52f);
                        }
                        break;
                    }
                    case TileKind.Tree:
                    {
                        using var gbr = new SolidBrush(dark ? Color.FromArgb(16, 40, 26) : Color.FromArgb(84, 148, 94));
                        g.FillRectangle(gbr, px, py, tw + 0.6f, th + 0.6f);
                        using var shadow = new SolidBrush(Color.FromArgb(95, 6, 18, 12));
                        g.FillEllipse(shadow, px + tw * 0.14f, py + th * 0.54f, tw * 0.76f, th * 0.38f);
                        using var trunk = new SolidBrush(Color.FromArgb(101, 67, 38));
                        g.FillRectangle(trunk, px + tw * 0.42f, py + th * 0.46f, tw * 0.18f, th * 0.36f);
                        using var leaf1 = new SolidBrush(dark ? Color.FromArgb(22, 92, 52) : Color.FromArgb(38, 128, 68));
                        using var leaf2 = new SolidBrush(dark ? Color.FromArgb(34, 128, 72) : Color.FromArgb(62, 162, 88));
                        g.FillEllipse(leaf1, px + tw * 0.08f, py + th * 0.10f, tw * 0.84f, th * 0.62f);
                        g.FillEllipse(leaf2, px + tw * 0.20f, py + th * 0.06f, tw * 0.58f, th * 0.44f);
                        break;
                    }
                    case TileKind.Water:
                    {
                        var col = dark
                            ? (alt ? Color.FromArgb(14, 72, 112) : Color.FromArgb(12, 66, 104))
                            : (alt ? Color.FromArgb(42, 146, 206) : Color.FromArgb(36, 136, 196));
                        using var br = new SolidBrush(col);
                        g.FillRectangle(br, px, py, tw + 0.6f, th + 0.6f);
                        using var wave = new Pen(Color.FromArgb(110, 165, 240, 255), 1.6f);
                        g.DrawArc(wave, px + tw * 0.14f, py + th * 0.25f, tw * 0.40f, th * 0.22f, 20, 140);
                        g.DrawArc(wave, px + tw * 0.44f, py + th * 0.56f, tw * 0.42f, th * 0.22f, 20, 140);
                        break;
                    }
                    case TileKind.Bridge:
                    {
                        using var wbr = new SolidBrush(dark ? Color.FromArgb(14, 72, 112) : Color.FromArgb(42, 146, 206));
                        g.FillRectangle(wbr, px, py, tw + 0.6f, th + 0.6f);
                        using var wood = new SolidBrush(Color.FromArgb(146, 94, 48));
                        g.FillRectangle(wood, px, py + th * 0.10f, tw + 0.6f, th * 0.80f);
                        using var plank = new Pen(Color.FromArgb(92, 56, 28), 1.5f);
                        for (int i = 1; i <= 3; i++)
                            g.DrawLine(plank, px + tw * i / 4f, py + th * 0.10f, px + tw * i / 4f, py + th * 0.90f);
                        using var rail = new SolidBrush(Color.FromArgb(186, 126, 68));
                        g.FillRectangle(rail, px, py + th * 0.08f, tw + 0.6f, th * 0.10f);
                        g.FillRectangle(rail, px, py + th * 0.82f, tw + 0.6f, th * 0.10f);
                        break;
                    }
                    case TileKind.Stone:
                    {
                        var col = dark
                            ? (alt ? Color.FromArgb(52, 58, 62) : Color.FromArgb(46, 52, 56))
                            : (alt ? Color.FromArgb(172, 174, 168) : Color.FromArgb(160, 164, 158));
                        using var br = new SolidBrush(col);
                        g.FillRectangle(br, px, py, tw + 0.6f, th + 0.6f);
                        using var pen = new Pen(Color.FromArgb(70, 20, 24, 26), 1f);
                        g.DrawRectangle(pen, px + 2, py + 2, tw - 4, th - 4);
                        break;
                    }
                    case TileKind.Candi:
                    {
                        using var bg = new SolidBrush(dark ? Color.FromArgb(58, 52, 46) : Color.FromArgb(156, 146, 134));
                        g.FillRectangle(bg, px, py, tw + 0.6f, th + 0.6f);
                        // Borobudur-style stepped stupa shrine
                        using var st1 = new SolidBrush(Color.FromArgb(118, 108, 96));
                        using var st2 = new SolidBrush(Color.FromArgb(148, 136, 120));
                        using var gold = new SolidBrush(Color.FromArgb(245, 192, 62));
                        g.FillRectangle(st1, px + tw * 0.10f, py + th * 0.56f, tw * 0.80f, th * 0.34f);
                        g.FillRectangle(st2, px + tw * 0.22f, py + th * 0.32f, tw * 0.56f, th * 0.26f);
                        g.FillPolygon(gold, new[]
                        {
                            new PointF(px + tw * 0.50f, py + th * 0.06f),
                            new PointF(px + tw * 0.68f, py + th * 0.34f),
                            new PointF(px + tw * 0.32f, py + th * 0.34f),
                        });
                        break;
                    }
                    case TileKind.Spring:
                    {
                        using var gbr = new SolidBrush(dark ? Color.FromArgb(22, 56, 37) : Color.FromArgb(106, 174, 116));
                        g.FillRectangle(gbr, px, py, tw + 0.6f, th + 0.6f);
                        using var glow = new SolidBrush(Color.FromArgb(90, 56, 232, 212));
                        using var pool = new SolidBrush(Color.FromArgb(20, 196, 190));
                        using var ring = new Pen(Color.FromArgb(180, 210, 255, 252), 1.6f);
                        g.FillEllipse(glow, px + tw * 0.04f, py + th * 0.08f, tw * 0.92f, th * 0.84f);
                        g.FillEllipse(pool, px + tw * 0.14f, py + th * 0.18f, tw * 0.72f, th * 0.64f);
                        g.DrawEllipse(ring, px + tw * 0.26f, py + th * 0.30f, tw * 0.48f, th * 0.40f);
                        break;
                    }
                }
            }
        }

        // 2. Draw Items (Pusaka Crystals & Treasure Chests)
        foreach (var item in eng.Items)
        {
            if (item.Collected) continue;
            float cx = (item.X + 0.5f) * tw, cy = (item.Y + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.34f;
            if (item.IsCrystal)
            {
                Color cMain = item.Id switch
                {
                    0 => Color.FromArgb(52, 235, 160),
                    1 => Color.FromArgb(255, 118, 48),
                    _ => Color.FromArgb(80, 196, 255),
                };
                using var halo = new SolidBrush(Color.FromArgb(85, cMain));
                g.FillEllipse(halo, cx - r * 1.45f, cy - r * 1.45f, r * 2.9f, r * 2.9f);
                var poly = new[]
                {
                    new PointF(cx, cy - r * 1.15f),
                    new PointF(cx + r * 0.78f, cy),
                    new PointF(cx, cy + r * 1.15f),
                    new PointF(cx - r * 0.78f, cy),
                };
                using var br = new SolidBrush(cMain);
                using var pen = new Pen(Color.White, 1.5f);
                g.FillPolygon(br, poly);
                g.DrawPolygon(pen, poly);
            }
            else
            {
                using var body = new SolidBrush(Color.FromArgb(164, 96, 36));
                using var lid = new SolidBrush(Color.FromArgb(245, 188, 52));
                using var darkPen = new Pen(Color.FromArgb(62, 34, 14), 1.5f);
                g.FillRectangle(body, cx - r, cy - r * 0.65f, r * 2f, r * 1.35f);
                g.FillRectangle(lid, cx - r, cy - r * 0.22f, r * 2f, r * 0.30f);
                g.DrawRectangle(darkPen, cx - r, cy - r * 0.65f, r * 2f, r * 1.35f);
            }
        }

        // 3. Draw Village Elder NPC
        {
            float cx = (eng.ElderX + 0.5f) * tw, cy = (eng.ElderY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.34f;
            using var sh = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
            g.FillEllipse(sh, cx - r, cy + r * 0.55f, r * 2f, r * 0.6f);
            using var robe = new SolidBrush(Color.FromArgb(148, 92, 46));
            using var head = new SolidBrush(Color.FromArgb(242, 206, 172));
            using var beard = new SolidBrush(Color.FromArgb(236, 240, 244));
            using var hat = new SolidBrush(Color.FromArgb(196, 142, 54));
            using var staff = new Pen(Color.FromArgb(245, 200, 72), 2.5f);
            g.FillEllipse(robe, cx - r * 0.78f, cy - r * 0.15f, r * 1.56f, r * 1.15f);
            g.FillEllipse(head, cx - r * 0.50f, cy - r * 0.88f, r * 1.0f, r * 0.90f);
            g.FillEllipse(beard, cx - r * 0.36f, cy - r * 0.26f, r * 0.72f, r * 0.44f);
            g.FillRectangle(hat, cx - r * 0.62f, cy - r * 1.02f, r * 1.24f, r * 0.30f);
            g.DrawLine(staff, cx + r * 0.86f, cy - r * 0.95f, cx + r * 0.86f, cy + r * 0.95f);
        }

        // 4. Draw Enemies with HP Bars
        foreach (var e in eng.Enemies)
        {
            if (!e.Alive) continue;
            float cx = (e.X + 0.5f) * tw, cy = (e.Y + 0.5f) * th;
            float r = Math.Min(tw, th) * (e.Kind == 3 ? 0.42f : 0.34f);

            using var sh = new SolidBrush(Color.FromArgb(100, 0, 0, 0));
            g.FillEllipse(sh, cx - r, cy + r * 0.52f, r * 2f, r * 0.58f);

            if (e.Kind == 0) // Slime
            {
                using var body = new SolidBrush(Color.FromArgb(132, 232, 64));
                using var rim = new Pen(Color.FromArgb(54, 128, 22), 1.6f);
                g.FillEllipse(body, cx - r, cy - r * 0.55f, r * 2f, r * 1.45f);
                g.DrawEllipse(rim, cx - r, cy - r * 0.55f, r * 2f, r * 1.45f);
                using var eye = new SolidBrush(Color.FromArgb(20, 32, 16));
                g.FillEllipse(eye, cx - r * 0.42f, cy - r * 0.12f, r * 0.28f, r * 0.28f);
                g.FillEllipse(eye, cx + r * 0.14f, cy - r * 0.12f, r * 0.28f, r * 0.28f);
            }
            else if (e.Kind == 1) // Stone Guardian
            {
                using var body = new SolidBrush(Color.FromArgb(118, 124, 134));
                using var rune = new SolidBrush(Color.FromArgb(250, 178, 36));
                using var pen = new Pen(Color.FromArgb(46, 52, 60), 1.8f);
                g.FillRectangle(body, cx - r * 0.92f, cy - r * 0.92f, r * 1.84f, r * 1.75f);
                g.DrawRectangle(pen, cx - r * 0.92f, cy - r * 0.92f, r * 1.84f, r * 1.75f);
                g.FillRectangle(rune, cx - r * 0.48f, cy - r * 0.42f, r * 0.30f, r * 0.22f);
                g.FillRectangle(rune, cx + r * 0.18f, cy - r * 0.42f, r * 0.30f, r * 0.22f);
                g.FillRectangle(rune, cx - r * 0.28f, cy + r * 0.12f, r * 0.56f, r * 0.18f);
            }
            else if (e.Kind == 2) // Shadow Ogre
            {
                using var body = new SolidBrush(Color.FromArgb(98, 42, 146));
                using var horn = new SolidBrush(Color.FromArgb(236, 224, 196));
                using var eye = new SolidBrush(Color.FromArgb(255, 72, 148));
                g.FillEllipse(body, cx - r * 0.96f, cy - r * 0.85f, r * 1.92f, r * 1.72f);
                g.FillPolygon(horn, new[] { new PointF(cx - r * 0.7f, cy - r * 0.6f), new PointF(cx - r * 1.0f, cy - r * 1.15f), new PointF(cx - r * 0.35f, cy - r * 0.78f) });
                g.FillPolygon(horn, new[] { new PointF(cx + r * 0.7f, cy - r * 0.6f), new PointF(cx + r * 1.0f, cy - r * 1.15f), new PointF(cx + r * 0.35f, cy - r * 0.78f) });
                g.FillEllipse(eye, cx - r * 0.44f, cy - r * 0.24f, r * 0.30f, r * 0.26f);
                g.FillEllipse(eye, cx + r * 0.14f, cy - r * 0.24f, r * 0.30f, r * 0.26f);
            }
            else // Temple Lord Boss
            {
                using var aura = new SolidBrush(Color.FromArgb(75, 255, 68, 48));
                g.FillEllipse(aura, cx - r * 1.35f, cy - r * 1.25f, r * 2.7f, r * 2.5f);
                using var body = new SolidBrush(Color.FromArgb(182, 24, 38));
                using var crown = new SolidBrush(Color.FromArgb(250, 198, 42));
                using var eye = new SolidBrush(Color.FromArgb(255, 236, 110));
                g.FillEllipse(body, cx - r * 0.96f, cy - r * 0.78f, r * 1.92f, r * 1.66f);
                g.FillPolygon(crown, new[]
                {
                    new PointF(cx - r * 0.70f, cy - r * 0.65f),
                    new PointF(cx - r * 0.56f, cy - r * 1.18f),
                    new PointF(cx - r * 0.18f, cy - r * 0.85f),
                    new PointF(cx,             cy - r * 1.28f),
                    new PointF(cx + r * 0.18f, cy - r * 0.85f),
                    new PointF(cx + r * 0.56f, cy - r * 1.18f),
                    new PointF(cx + r * 0.70f, cy - r * 0.65f),
                });
                g.FillEllipse(eye, cx - r * 0.45f, cy - r * 0.22f, r * 0.30f, r * 0.24f);
                g.FillEllipse(eye, cx + r * 0.15f, cy - r * 0.22f, r * 0.30f, r * 0.24f);
            }

            // Mini HP bar above enemy
            float bw = tw * 0.78f, bh = 5f;
            float bx = cx - bw / 2f, by = cy - r - 8f;
            float pct = Math.Clamp((float)e.Hp / Math.Max(1, e.MaxHp), 0f, 1f);
            using var barBg = new SolidBrush(Color.FromArgb(190, 14, 18, 22));
            using var barFg = new SolidBrush(e.Kind == 3 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68));
            g.FillRectangle(barBg, bx, by, bw, bh);
            g.FillRectangle(barFg, bx + 1, by + 1, (bw - 2) * pct, bh - 2);
        }

        // 5. Draw Hero Adventurer
        {
            float cx = (eng.HeroX + 0.5f) * tw, cy = (eng.HeroY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.37f;
            using var sh = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
            g.FillEllipse(sh, cx - r, cy + r * 0.54f, r * 2f, r * 0.60f);

            // Crimson scarf + cobalt tunic
            using var scarf = new SolidBrush(Color.FromArgb(228, 42, 54));
            using var tunic = new SolidBrush(Color.FromArgb(37, 99, 235));
            using var skin = new SolidBrush(Color.FromArgb(248, 212, 176));
            using var hair = new SolidBrush(Color.FromArgb(46, 30, 18));
            using var blade = new Pen(Color.FromArgb(228, 240, 255), 3.0f);
            using var hilt = new Pen(Color.FromArgb(245, 192, 48), 3.0f);

            g.FillPolygon(scarf, new[]
            {
                new PointF(cx - r * 0.2f, cy - r * 0.1f),
                new PointF(cx - r * 1.18f, cy + r * 0.35f),
                new PointF(cx - r * 0.72f, cy + r * 0.65f),
            });
            g.FillEllipse(tunic, cx - r * 0.74f, cy - r * 0.12f, r * 1.48f, r * 1.08f);
            g.FillEllipse(skin, cx - r * 0.52f, cy - r * 0.90f, r * 1.04f, r * 0.90f);
            g.FillPie(hair, cx - r * 0.56f, cy - r * 0.96f, r * 1.12f, r * 0.78f, 180, 180);
            g.FillRectangle(scarf, cx - r * 0.52f, cy - r * 0.76f, r * 1.04f, r * 0.18f);

            // Sword pointed toward facing direction
            float sx = eng.Facing == Dir.Left ? -1 : eng.Facing == Dir.Right ? 1 : 0.6f;
            float sy = eng.Facing == Dir.Up ? -1 : eng.Facing == Dir.Down ? 1 : -0.35f;
            g.DrawLine(blade, cx + sx * r * 0.45f, cy + sy * r * 0.20f, cx + sx * r * 1.25f, cy + sy * r * 0.95f);
            g.DrawLine(hilt, cx + sx * r * 0.35f, cy + sy * r * 0.30f, cx + sx * r * 0.62f, cy + sy * r * 0.05f);
        }

        // 6. Combat & Spell Effects
        if (eng.EffectKind == 1) // Sword slash arc
        {
            float cx = (eng.EffectX + 0.5f) * tw, cy = (eng.EffectY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.58f;
            using var slashOuter = new Pen(Color.FromArgb(220, 251, 191, 36), 5f);
            using var slashCore = new Pen(Color.White, 2.2f);
            g.DrawArc(slashOuter, cx - r, cy - r, r * 2f, r * 2f, -55, 130);
            g.DrawArc(slashCore, cx - r, cy - r, r * 2f, r * 2f, -45, 110);
        }
        else if (eng.EffectKind == 2) // Fireball beam + blast
        {
            float x1 = (eng.EffectX + 0.5f) * tw, y1 = (eng.EffectY + 0.5f) * th;
            float x2 = (eng.FireEndX + 0.5f) * tw, y2 = (eng.FireEndY + 0.5f) * th;
            using var beamOuter = new Pen(Color.FromArgb(190, 249, 115, 22), 11f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var beamCore = new Pen(Color.FromArgb(245, 254, 240, 138), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(beamOuter, x1, y1, x2, y2);
            g.DrawLine(beamCore, x1, y1, x2, y2);
            float br = Math.Min(tw, th) * 0.52f;
            using var burst1 = new SolidBrush(Color.FromArgb(150, 239, 68, 68));
            using var burst2 = new SolidBrush(Color.FromArgb(220, 251, 191, 36));
            using var burst3 = new SolidBrush(Color.FromArgb(245, 255, 251, 220));
            g.FillEllipse(burst1, x2 - br * 1.15f, y2 - br * 1.15f, br * 2.3f, br * 2.3f);
            g.FillEllipse(burst2, x2 - br * 0.78f, y2 - br * 0.78f, br * 1.56f, br * 1.56f);
            g.FillEllipse(burst3, x2 - br * 0.40f, y2 - br * 0.40f, br * 0.80f, br * 0.80f);
        }
        else if (eng.EffectKind == 3) // Heal aura
        {
            float cx = (eng.EffectX + 0.5f) * tw, cy = (eng.EffectY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.58f;
            using var pen = new Pen(Color.FromArgb(220, 52, 211, 153), 3.5f);
            g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
        }

        return bmp;
    }
}
