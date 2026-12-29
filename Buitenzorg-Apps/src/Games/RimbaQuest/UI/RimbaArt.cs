using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Buitenzorg.Maps;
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

        // 1. Hand-Painted GPT Image Flare Nusantara Jungle & Ancient Temple World Map
        bool hasBg = MapBackdrop.DrawInto(bmp, g, typeof(RimbaArt).Assembly, "rimba_bg.jpg", 0, 0, w, h);
        if (hasBg)
        {
            using var wash = new SolidBrush(dark ? Color.FromArgb(68, 6, 14, 10) : Color.FromArgb(18, 255, 255, 240));
            g.FillRectangle(wash, 0, 0, w, h);
        }
        else
        {
            g.Clear(dark ? Color.FromArgb(10, 18, 14) : Color.FromArgb(228, 240, 231));
        }

        float tw = (float)w / RimbaEngine.MapW;
        float th = (float)h / RimbaEngine.MapH;

        // 2. Tactical Terrain Overlay Tiles (translucent over painted world so every tile is readable!)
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
                        if (!hasBg)
                        {
                            using var br = new SolidBrush(dark ? (alt ? Color.FromArgb(25, 62, 41) : Color.FromArgb(22, 56, 37)) : (alt ? Color.FromArgb(118, 184, 126) : Color.FromArgb(106, 174, 116)));
                            g.FillRectangle(br, px, py, tw + 0.6f, th + 0.6f);
                        }
                        else
                        {
                            using var grid = new Pen(Color.FromArgb(26, 255, 255, 255), 1f);
                            g.DrawRectangle(grid, px, py, tw, th);
                        }
                        break;
                    }
                    case TileKind.Tree:
                    {
                        using var shadow = new SolidBrush(Color.FromArgb(125, 4, 18, 10));
                        g.FillEllipse(shadow, px + tw * 0.12f, py + th * 0.50f, tw * 0.78f, th * 0.40f);
                        using var trunk = new SolidBrush(Color.FromArgb(101, 67, 38));
                        g.FillRectangle(trunk, px + tw * 0.42f, py + th * 0.46f, tw * 0.18f, th * 0.36f);
                        using var leaf1 = new SolidBrush(Color.FromArgb(225, 18, 86, 46));
                        using var leaf2 = new SolidBrush(Color.FromArgb(235, 36, 134, 72));
                        g.FillEllipse(leaf1, px + tw * 0.08f, py + th * 0.10f, tw * 0.84f, th * 0.62f);
                        g.FillEllipse(leaf2, px + tw * 0.20f, py + th * 0.06f, tw * 0.58f, th * 0.44f);
                        break;
                    }
                    case TileKind.Water:
                    {
                        using var br = new SolidBrush(Color.FromArgb(hasBg ? 185 : 255, 14, 96, 146));
                        g.FillRectangle(br, px, py, tw + 0.6f, th + 0.6f);
                        using var wave = new Pen(Color.FromArgb(150, 165, 240, 255), 1.6f);
                        g.DrawArc(wave, px + tw * 0.14f, py + th * 0.25f, tw * 0.40f, th * 0.22f, 20, 140);
                        g.DrawArc(wave, px + tw * 0.44f, py + th * 0.56f, tw * 0.42f, th * 0.22f, 20, 140);
                        break;
                    }
                    case TileKind.Bridge:
                    {
                        using var wbr = new SolidBrush(Color.FromArgb(180, 14, 92, 138));
                        g.FillRectangle(wbr, px, py, tw + 0.6f, th + 0.6f);
                        using var wood = new SolidBrush(Color.FromArgb(156, 102, 52));
                        g.FillRectangle(wood, px, py + th * 0.10f, tw + 0.6f, th * 0.80f);
                        using var plank = new Pen(Color.FromArgb(88, 52, 24), 1.5f);
                        for (int i = 1; i <= 3; i++)
                            g.DrawLine(plank, px + tw * i / 4f, py + th * 0.10f, px + tw * i / 4f, py + th * 0.90f);
                        break;
                    }
                    case TileKind.Stone:
                    {
                        using var br = new SolidBrush(Color.FromArgb(hasBg ? 115 : 255, 56, 62, 66));
                        g.FillRectangle(br, px, py, tw + 0.6f, th + 0.6f);
                        using var pen = new Pen(Color.FromArgb(90, 220, 215, 195), 1f);
                        g.DrawRectangle(pen, px + 2, py + 2, tw - 4, th - 4);
                        break;
                    }
                    case TileKind.Candi:
                    {
                        using var st1 = new SolidBrush(Color.FromArgb(225, 118, 108, 96));
                        using var st2 = new SolidBrush(Color.FromArgb(235, 148, 136, 120));
                        using var gold = new SolidBrush(Color.FromArgb(245, 192, 62));
                        g.FillRectangle(st1, px + tw * 0.10f, py + th * 0.56f, tw * 0.80f, th * 0.34f);
                        g.FillRectangle(st2, px + tw * 0.22f, py + th * 0.32f, tw * 0.56f, th * 0.26f);
                        g.FillPolygon(gold, new[] { new PointF(px + tw * 0.50f, py + th * 0.06f), new PointF(px + tw * 0.68f, py + th * 0.34f), new PointF(px + tw * 0.32f, py + th * 0.34f) });
                        break;
                    }
                    case TileKind.Spring:
                    {
                        using var glow = new SolidBrush(Color.FromArgb(120, 56, 232, 212));
                        using var pool = new SolidBrush(Color.FromArgb(220, 20, 196, 190));
                        using var ring = new Pen(Color.FromArgb(220, 210, 255, 252), 1.8f);
                        g.FillEllipse(glow, px + tw * 0.04f, py + th * 0.08f, tw * 0.92f, th * 0.84f);
                        g.FillEllipse(pool, px + tw * 0.14f, py + th * 0.18f, tw * 0.72f, th * 0.64f);
                        g.DrawEllipse(ring, px + tw * 0.26f, py + th * 0.30f, tw * 0.48f, th * 0.40f);
                        break;
                    }
                }
            }
        }

        // 3. Draw Items (Pusaka Crystals & Treasure Chests)
        foreach (var item in eng.Items)
        {
            if (item.Collected) continue;
            float cx = (item.X + 0.5f) * tw, cy = (item.Y + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.36f;
            if (item.IsCrystal)
            {
                Color cMain = item.Id switch { 0 => Color.FromArgb(52, 235, 160), 1 => Color.FromArgb(255, 118, 48), _ => Color.FromArgb(80, 196, 255) };
                using var halo = new SolidBrush(Color.FromArgb(110, cMain));
                g.FillEllipse(halo, cx - r * 1.5f, cy - r * 1.5f, r * 3f, r * 3f);
                var poly = new[] { new PointF(cx, cy - r * 1.15f), new PointF(cx + r * 0.78f, cy), new PointF(cx, cy + r * 1.15f), new PointF(cx - r * 0.78f, cy) };
                using var br = new SolidBrush(cMain);
                using var pen = new Pen(Color.White, 1.8f);
                g.FillPolygon(br, poly); g.DrawPolygon(pen, poly);
            }
            else
            {
                using var body = new SolidBrush(Color.FromArgb(164, 96, 36));
                using var lid = new SolidBrush(Color.FromArgb(245, 188, 52));
                using var darkPen = new Pen(Color.FromArgb(62, 34, 14), 1.6f);
                g.FillRectangle(body, cx - r, cy - r * 0.65f, r * 2f, r * 1.35f);
                g.FillRectangle(lid, cx - r, cy - r * 0.22f, r * 2f, r * 0.30f);
                g.DrawRectangle(darkPen, cx - r, cy - r * 0.65f, r * 2f, r * 1.35f);
            }
        }

        // 4. Village Elder NPC
        {
            float cx = (eng.ElderX + 0.5f) * tw, cy = (eng.ElderY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.34f;
            using var sh = new SolidBrush(Color.FromArgb(115, 0, 0, 0));
            g.FillEllipse(sh, cx - r, cy + r * 0.55f, r * 2f, r * 0.6f);
            using var robe = new SolidBrush(Color.FromArgb(148, 92, 46));
            using var head = new SolidBrush(Color.FromArgb(242, 206, 172));
            using var hat = new SolidBrush(Color.FromArgb(196, 142, 54));
            using var staff = new Pen(Color.FromArgb(245, 200, 72), 2.5f);
            g.FillEllipse(robe, cx - r * 0.78f, cy - r * 0.15f, r * 1.56f, r * 1.15f);
            g.FillEllipse(head, cx - r * 0.50f, cy - r * 0.88f, r * 1.0f, r * 0.90f);
            g.FillRectangle(hat, cx - r * 0.62f, cy - r * 1.02f, r * 1.24f, r * 0.30f);
            g.DrawLine(staff, cx + r * 0.86f, cy - r * 0.95f, cx + r * 0.86f, cy + r * 0.95f);
        }

        // 5. Enemies with HP Bars
        foreach (var e in eng.Enemies)
        {
            if (!e.Alive) continue;
            float cx = (e.X + 0.5f) * tw, cy = (e.Y + 0.5f) * th;
            float r = Math.Min(tw, th) * (e.Kind == 3 ? 0.44f : 0.35f);
            using var sh = new SolidBrush(Color.FromArgb(125, 0, 0, 0));
            g.FillEllipse(sh, cx - r, cy + r * 0.52f, r * 2f, r * 0.58f);

            Color eCol = e.Kind switch { 0 => Color.FromArgb(132, 232, 64), 1 => Color.FromArgb(132, 142, 156), 2 => Color.FromArgb(126, 58, 212), _ => Color.FromArgb(204, 28, 42) };
            if (e.Kind == 3)
            {
                using var aura = new SolidBrush(Color.FromArgb(95, 255, 68, 48));
                g.FillEllipse(aura, cx - r * 1.35f, cy - r * 1.25f, r * 2.7f, r * 2.5f);
            }
            using var body = new SolidBrush(eCol);
            using var rim = new Pen(Color.White, 1.5f);
            g.FillEllipse(body, cx - r * 0.92f, cy - r * 0.78f, r * 1.84f, r * 1.62f);
            g.DrawEllipse(rim, cx - r * 0.92f, cy - r * 0.78f, r * 1.84f, r * 1.62f);
            using var eye = new SolidBrush(Color.FromArgb(255, 240, 120));
            g.FillEllipse(eye, cx - r * 0.42f, cy - r * 0.20f, r * 0.28f, r * 0.26f);
            g.FillEllipse(eye, cx + r * 0.14f, cy - r * 0.20f, r * 0.28f, r * 0.26f);

            float bw = tw * 0.80f, bh = 5.5f;
            float bx = cx - bw / 2f, by = cy - r - 8f;
            float pct = Math.Clamp((float)e.Hp / Math.Max(1, e.MaxHp), 0f, 1f);
            using var barBg = new SolidBrush(Color.FromArgb(205, 14, 18, 22));
            using var barFg = new SolidBrush(e.Kind == 3 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68));
            g.FillRectangle(barBg, bx, by, bw, bh);
            g.FillRectangle(barFg, bx + 1, by + 1, (bw - 2) * pct, bh - 2);
        }

        // 6. Hand-Painted GPT Image Flare Hero Adventurer Sprite!
        {
            float cx = (eng.HeroX + 0.5f) * tw, cy = (eng.HeroY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.44f;
            using var sh = new SolidBrush(Color.FromArgb(135, 0, 0, 0));
            g.FillEllipse(sh, cx - r, cy + r * 0.46f, r * 2f, r * 0.55f);
            using var heroRing = new Pen(Color.FromArgb(190, 250, 204, 21), 2f);
            g.DrawEllipse(heroRing, cx - r, cy + r * 0.42f, r * 2f, r * 0.60f);

            int sprSz = (int)(Math.Min(tw, th) * 1.38f);
            bool drewHero = MapBackdrop.DrawSprite(bmp, g, typeof(RimbaArt).Assembly, "rimba_hero.png",
                (int)(cx - sprSz / 2f), (int)(cy - sprSz * 0.62f), sprSz, sprSz);
            if (!drewHero)
            {
                using var tunic = new SolidBrush(Color.FromArgb(37, 99, 235));
                g.FillEllipse(tunic, cx - r, cy - r, r * 2, r * 2);
            }
        }

        // 7. Combat & Spell Effects
        if (eng.EffectKind == 1)
        {
            float cx = (eng.EffectX + 0.5f) * tw, cy = (eng.EffectY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.62f;
            using var slashOuter = new Pen(Color.FromArgb(230, 251, 191, 36), 5.5f);
            using var slashCore = new Pen(Color.White, 2.4f);
            g.DrawArc(slashOuter, cx - r, cy - r, r * 2f, r * 2f, -55, 130);
            g.DrawArc(slashCore, cx - r, cy - r, r * 2f, r * 2f, -45, 110);
        }
        else if (eng.EffectKind == 2)
        {
            float x1 = (eng.EffectX + 0.5f) * tw, y1 = (eng.EffectY + 0.5f) * th;
            float x2 = (eng.FireEndX + 0.5f) * tw, y2 = (eng.FireEndY + 0.5f) * th;
            using var beamOuter = new Pen(Color.FromArgb(200, 249, 115, 22), 11f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var beamCore = new Pen(Color.FromArgb(245, 254, 240, 138), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(beamOuter, x1, y1, x2, y2); g.DrawLine(beamCore, x1, y1, x2, y2);
            float br = Math.Min(tw, th) * 0.54f;
            using var burst1 = new SolidBrush(Color.FromArgb(160, 239, 68, 68));
            using var burst2 = new SolidBrush(Color.FromArgb(230, 251, 191, 36));
            g.FillEllipse(burst1, x2 - br * 1.15f, y2 - br * 1.15f, br * 2.3f, br * 2.3f);
            g.FillEllipse(burst2, x2 - br * 0.72f, y2 - br * 0.72f, br * 1.44f, br * 1.44f);
        }
        else if (eng.EffectKind == 3)
        {
            float cx = (eng.EffectX + 0.5f) * tw, cy = (eng.EffectY + 0.5f) * th;
            float r = Math.Min(tw, th) * 0.60f;
            using var pen = new Pen(Color.FromArgb(230, 52, 211, 153), 4f);
            g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
        }

        return bmp;
    }
}
