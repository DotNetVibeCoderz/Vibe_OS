using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using BalapNusantara.Core;

namespace BalapNusantara.UI;

public static class RaceArt
{
    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap RenderViewport(RaceEngine eng, int w, int h, bool dark)
    {
        if (w < 200 || h < 140) return null;
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int horY = (int)(h * 0.44f - eng.HillAt(eng.PlayerZ) * 0.6f);

        // 1. Atmospheric Circuit Sky Gradient
        int skyTop = eng.TrackIndex switch { 0 => 0x16113A, 1 => 0x0C2D57, _ => 0x070B1E };
        int skyBot = eng.TrackIndex switch { 0 => 0xE15B64, 1 => 0xF59E0B, _ => 0x312E81 };
        using (var skyBrush = new LinearGradientBrush(new Point(0, 0), new Point(0, Math.Max(20, horY + 4)), Rgb(skyTop), Rgb(skyBot)))
            g.FillRectangle(skyBrush, 0, 0, w, horY + 4);

        // Glowing Sunset Sun / Moon Disc
        float sunX = w * (eng.TrackIndex == 1 ? 0.74f : 0.50f) - eng.CurveAt(eng.PlayerZ) * 35f;
        float sunY = horY - 38f;
        int sunCol = eng.TrackIndex == 2 ? 0xE2E8F0 : 0xFDE047;
        using (var sGlow = new SolidBrush(Rgb(sunCol, 65)))
            g.FillEllipse(sGlow, sunX - 58, sunY - 58, 116, 116);
        using (var sCore = new SolidBrush(Rgb(sunCol)))
            g.FillEllipse(sCore, sunX - 32, sunY - 32, 64, 64);

        // Mountain / Coastal / Suramadu Bridge Skyline Silhouette
        DrawSkyline(g, eng.TrackIndex, w, horY);

        // 2. Pseudo-3D Perspective Road Segments (back to front!)
        int roadH = h - horY;
        int slices = 54;
        float curve = eng.CurveAt(eng.PlayerZ);

        // Precompute projected slice metrics
        var sliceX = new float[slices + 1];
        var sliceW = new float[slices + 1];
        var sliceY = new float[slices + 1];

        for (int i = 0; i <= slices; i++)
        {
            float p = i / (float)slices; // 0 = bottom (near), 1 = horizon (far)
            float zNorm = 1f / (0.14f + (1f - p) * 0.86f); // perspective depth
            float y = h - p * roadH;
            float roadHalfW = w * 0.44f * (1f - p * 0.90f);
            float curveOffset = curve * (p * p) * w * 0.34f;
            float playerShift = -eng.PlayerX * roadHalfW * 0.78f;
            sliceY[i] = y;
            sliceW[i] = roadHalfW;
            sliceX[i] = w * 0.5f + curveOffset + playerShift;
        }

        // Draw bands from horizon (slices-1) down to camera (0)
        for (int i = slices - 1; i >= 0; i--)
        {
            float yTop = sliceY[i + 1], yBot = sliceY[i];
            float depthZ = eng.PlayerZ + (i / (float)slices) * 260f;
            bool alt = ((int)(depthZ / 16f) % 2) == 0;

            // Terrain strip (Puncak emerald tea hills, Mandalika ocean/sand, Suramadu dark sea)
            int grassCol = eng.TrackIndex switch
            {
                0 => alt ? 0x12452B : 0x165334,
                1 => alt ? 0x0E4C5C : 0x115E6B,
                _ => alt ? 0x0A1B33 : 0x0E2442,
            };
            using (var gb = new SolidBrush(Rgb(grassCol)))
                g.FillRectangle(gb, 0, yTop, w, Math.Max(1.5f, yBot - yTop + 1f));

            // Rumble Curbs
            float cTop = sliceW[i + 1] * 1.14f, cBot = sliceW[i] * 1.14f;
            using (var cb = new SolidBrush(Rgb(alt ? 0xEF4444 : 0xF8FAFC)))
            {
                g.FillPolygon(cb, new[]
                {
                    new PointF(sliceX[i + 1] - cTop, yTop),
                    new PointF(sliceX[i + 1] + cTop, yTop),
                    new PointF(sliceX[i] + cBot, yBot + 1),
                    new PointF(sliceX[i] - cBot, yBot + 1),
                });
            }

            // Asphalt road surface
            int aspCol = alt ? 0x1E2533 : 0x252D3D;
            using (var ab = new SolidBrush(Rgb(aspCol)))
            {
                g.FillPolygon(ab, new[]
                {
                    new PointF(sliceX[i + 1] - sliceW[i + 1], yTop),
                    new PointF(sliceX[i + 1] + sliceW[i + 1], yTop),
                    new PointF(sliceX[i] + sliceW[i], yBot + 1),
                    new PointF(sliceX[i] - sliceW[i], yBot + 1),
                });
            }

            // Dashed golden/white lane divider
            if (alt)
            {
                float dwTop = Math.Max(1.5f, sliceW[i + 1] * 0.035f);
                float dwBot = Math.Max(2.5f, sliceW[i] * 0.035f);
                using var lb = new SolidBrush(Rgb(0xFBBF24, 210));
                g.FillPolygon(lb, new[]
                {
                    new PointF(sliceX[i + 1] - dwTop, yTop),
                    new PointF(sliceX[i + 1] + dwTop, yTop),
                    new PointF(sliceX[i] + dwBot, yBot + 1),
                    new PointF(sliceX[i] - dwBot, yBot + 1),
                });
            }

            // Roadside Tropical Palm Trees / Lamp Posts every 6th segment!
            if (i % 7 == 2)
            {
                float sc = Math.Clamp(sliceW[i] / (w * 0.44f), 0.12f, 1.0f);
                DrawRoadsideProp(g, sliceX[i] - sliceW[i] * 1.48f, yBot, sc, eng.TrackIndex);
                DrawRoadsideProp(g, sliceX[i] + sliceW[i] * 1.48f, yBot, sc, eng.TrackIndex);
            }
        }

        // 3. Draw Rival Cars (sorted far -> near)
        var visibleRivals = new List<(RivalCar Car, float RelZ)>();
        foreach (var rv in eng.Rivals)
        {
            float rel = RaceEngine.WrapRel(rv.Z - eng.PlayerZ);
            if (rel > 8f && rel < 255f) visibleRivals.Add((rv, rel));
        }
        visibleRivals.Sort((a, b) => b.RelZ.CompareTo(a.RelZ));

        foreach (var (rv, relZ) in visibleRivals)
        {
            float p = Math.Clamp(relZ / 260f, 0.02f, 0.96f);
            int si = Math.Clamp((int)(p * slices), 0, slices - 1);
            float cx = sliceX[si] + rv.Lane * sliceW[si] * 0.78f;
            float cy = sliceY[si];
            float sc = Math.Clamp(sliceW[si] / (w * 0.44f), 0.16f, 0.95f);
            DrawCarSprite(g, cx, cy, sc * 0.92f, rv.Color, 0f, false);
        }

        // 4. Sculpted Player Nusantara GT-R Car (Bottom Center)
        DrawCarSprite(g, w * 0.5f, h - 18f, 1.15f, 0xF43F5E, eng.SteerInput, eng.TurboActive);

        return bmp;
    }

    static void DrawSkyline(Graphics g, int track, int w, int horY)
    {
        if (track == 0)
        {
            // Twin volcanic peaks (Mount Salak & Pangrango)
            using var m1 = new SolidBrush(Rgb(0x1E1B3A));
            g.FillPolygon(m1, new[] { new PointF(0, horY + 2), new PointF(w * 0.18f, horY - 78), new PointF(w * 0.40f, horY + 2) });
            g.FillPolygon(m1, new[] { new PointF(w * 0.56f, horY + 2), new PointF(w * 0.78f, horY - 92), new PointF(w, horY + 2) });
            using var m2 = new SolidBrush(Rgb(0x2D2654));
            g.FillPolygon(m2, new[] { new PointF(w * 0.24f, horY + 2), new PointF(w * 0.50f, horY - 52), new PointF(w * 0.76f, horY + 2) });
        }
        else if (track == 1)
        {
            // Mandalika coastal headland hills
            using var h1 = new SolidBrush(Rgb(0x164E63));
            g.FillPolygon(h1, new[] { new PointF(0, horY + 2), new PointF(w * 0.25f, horY - 46), new PointF(w * 0.55f, horY + 2) });
            g.FillPolygon(h1, new[] { new PointF(w * 0.68f, horY + 2), new PointF(w * 0.88f, horY - 38), new PointF(w, horY + 2) });
        }
        else
        {
            // Suramadu twin cable-stayed pylons!
            using var pylon = new Pen(Rgb(0x38BDF8, 175), 3.5f);
            using var cable = new Pen(Rgb(0xFBBF24, 120), 1.2f);
            float p1 = w * 0.28f, p2 = w * 0.72f;
            g.DrawLine(pylon, p1, horY, p1, horY - 92);
            g.DrawLine(pylon, p2, horY, p2, horY - 92);
            for (int k = 1; k <= 4; k++)
            {
                g.DrawLine(cable, p1, horY - 88, p1 - k * 24, horY);
                g.DrawLine(cable, p1, horY - 88, p1 + k * 24, horY);
                g.DrawLine(cable, p2, horY - 88, p2 - k * 24, horY);
                g.DrawLine(cable, p2, horY - 88, p2 + k * 24, horY);
            }
        }
    }

    static void DrawRoadsideProp(Graphics g, float x, float y, float sc, int track)
    {
        if (track == 2)
        {
            // Glowing Suramadu highway lamp post
            float ph = 78f * sc;
            using var pole = new Pen(Rgb(0x64748B), Math.Max(1.5f, 3.5f * sc));
            g.DrawLine(pole, x, y, x, y - ph);
            using var glow = new SolidBrush(Rgb(0xFBBF24, 140));
            g.FillEllipse(glow, x - 7 * sc, y - ph - 7 * sc, 14 * sc, 14 * sc);
            return;
        }
        // Tropical Nusantara Palm Tree
        float th = 86f * sc;
        using var trunk = new Pen(Rgb(0x5C3D24), Math.Max(2f, 6f * sc));
        g.DrawLine(trunk, x, y, x, y - th);
        using var leaf = new SolidBrush(Rgb(0x10B981));
        float r = 24f * sc;
        g.FillEllipse(leaf, x - r * 1.2f, y - th - r * 0.5f, r * 2.4f, r * 0.9f);
        g.FillEllipse(leaf, x - r * 0.9f, y - th - r * 0.9f, r * 1.8f, r * 0.9f);
    }

    static void DrawCarSprite(Graphics g, float cx, float bottomY, float sc, int bodyCol, float steer, bool turbo)
    {
        float cw = 96f * sc, ch = 46f * sc;
        float tilt = steer * 10f * sc;
        float left = cx - cw * 0.5f + tilt;
        float top = bottomY - ch;

        // Ground shadow
        using (var sh = new SolidBrush(Color.FromArgb(145, 0, 0, 0)))
            g.FillEllipse(sh, left - 6 * sc, bottomY - 9 * sc, cw + 12 * sc, 15 * sc);

        // Wide rear tires
        using (var tire = new SolidBrush(Rgb(0x0F172A)))
        {
            g.FillRectangle(tire, left + 4 * sc, bottomY - 18 * sc, 18 * sc, 18 * sc);
            g.FillRectangle(tire, left + cw - 22 * sc, bottomY - 18 * sc, 18 * sc, 18 * sc);
        }

        // Main aerodynamic lower chassis
        using (var body = new SolidBrush(Rgb(bodyCol)))
        {
            g.FillPolygon(body, new[]
            {
                new PointF(left + 6 * sc, top + ch * 0.42f),
                new PointF(left + cw - 6 * sc, top + ch * 0.42f),
                new PointF(left + cw, bottomY - 6 * sc),
                new PointF(left, bottomY - 6 * sc),
            });
        }

        // Cockpit greenhouse & glass rear window
        using (var glass = new SolidBrush(Rgb(0x0F172A)))
        {
            g.FillPolygon(glass, new[]
            {
                new PointF(left + cw * 0.22f, top + ch * 0.08f),
                new PointF(left + cw * 0.78f, top + ch * 0.08f),
                new PointF(left + cw * 0.86f, top + ch * 0.44f),
                new PointF(left + cw * 0.14f, top + ch * 0.44f),
            });
        }
        using (var glHi = new SolidBrush(Rgb(0x38BDF8, 90)))
            g.FillRectangle(glHi, left + cw * 0.28f, top + ch * 0.14f, cw * 0.44f, ch * 0.14f);

        // Rear GT wing spoiler
        using (var wing = new SolidBrush(Rgb(0x1E293B)))
            g.FillRectangle(wing, left + 2 * sc, top + ch * 0.34f, cw - 4 * sc, 6 * sc);

        // Glowing LED Taillights
        using (var tail = new SolidBrush(Rgb(0xFDE047)))
        {
            g.FillRectangle(tail, left + 8 * sc, top + ch * 0.56f, 18 * sc, 7 * sc);
            g.FillRectangle(tail, left + cw - 26 * sc, top + ch * 0.56f, 18 * sc, 7 * sc);
        }

        // Turbo Nitro Twin Exhaust Flames!
        if (turbo)
        {
            using var outerF = new SolidBrush(Rgb(0x38BDF8, 210));
            using var innerF = new SolidBrush(Rgb(0xFDE047, 235));
            float fy = bottomY - 8 * sc;
            g.FillPolygon(outerF, new[] { new PointF(cx - 18 * sc, fy), new PointF(cx - 8 * sc, fy), new PointF(cx - 13 * sc, fy + 22 * sc) });
            g.FillPolygon(outerF, new[] { new PointF(cx + 8 * sc, fy), new PointF(cx + 18 * sc, fy), new PointF(cx + 13 * sc, fy + 22 * sc) });
            g.FillPolygon(innerF, new[] { new PointF(cx - 15 * sc, fy), new PointF(cx - 11 * sc, fy), new PointF(cx - 13 * sc, fy + 13 * sc) });
            g.FillPolygon(innerF, new[] { new PointF(cx + 11 * sc, fy), new PointF(cx + 15 * sc, fy), new PointF(cx + 13 * sc, fy + 13 * sc) });
        }
    }
}
