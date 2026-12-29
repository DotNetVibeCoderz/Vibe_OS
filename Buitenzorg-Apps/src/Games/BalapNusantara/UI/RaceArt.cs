using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using BalapNusantara.Core;
using Buitenzorg.Maps;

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

        int horY = (int)(h * 0.45f - eng.HillAt(eng.PlayerZ) * 0.55f);

        // 1. Hand-Painted GPT Image Flare Circuit Horizon Skybox (Puncak / Mandalika / Suramadu!)
        string skyAsset = eng.TrackIndex switch
        {
            0 => "sky_puncak.jpg",
            1 => "sky_mandalika.jpg",
            _ => "sky_suramadu.jpg",
        };
        bool hasSky = MapBackdrop.DrawInto(bmp, g, typeof(RaceArt).Assembly, skyAsset, 0, 0, w, Math.Max(40, horY + 6));
        if (!hasSky)
        {
            int skyTop = eng.TrackIndex switch { 0 => 0x16113A, 1 => 0x0C2D57, _ => 0x070B1E };
            int skyBot = eng.TrackIndex switch { 0 => 0xE15B64, 1 => 0xF59E0B, _ => 0x312E81 };
            using var skyBrush = new LinearGradientBrush(new Point(0, 0), new Point(0, Math.Max(20, horY + 4)), Rgb(skyTop), Rgb(skyBot));
            g.FillRectangle(skyBrush, 0, 0, w, horY + 4);
        }

        // 2. Pseudo-3D Perspective Road Segments (54 slices back to front!)
        int roadH = h - horY;
        int slices = 54;
        float curve = eng.CurveAt(eng.PlayerZ);

        var sliceX = new float[slices + 1];
        var sliceW = new float[slices + 1];
        var sliceY = new float[slices + 1];

        for (int i = 0; i <= slices; i++)
        {
            float p = i / (float)slices;
            float y = h - p * roadH;
            float roadHalfW = w * 0.44f * (1f - p * 0.90f);
            float curveOffset = curve * (p * p) * w * 0.34f;
            float playerShift = -eng.PlayerX * roadHalfW * 0.78f;
            sliceY[i] = y;
            sliceW[i] = roadHalfW;
            sliceX[i] = w * 0.5f + curveOffset + playerShift;
        }

        for (int i = slices - 1; i >= 0; i--)
        {
            float yTop = sliceY[i + 1], yBot = sliceY[i];
            float depthZ = eng.PlayerZ + (i / (float)slices) * 260f;
            bool alt = ((int)(depthZ / 16f) % 2) == 0;

            int grassCol = eng.TrackIndex switch
            {
                0 => alt ? 0x134A2E : 0x195D3A,
                1 => alt ? 0x0E4C5C : 0x136373,
                _ => alt ? 0x0A1B33 : 0x0F2647,
            };
            using (var gb = new SolidBrush(Rgb(grassCol)))
                g.FillRectangle(gb, 0, yTop, w, Math.Max(1.5f, yBot - yTop + 1f));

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

            int aspCol = alt ? 0x1D2432 : 0x252E40;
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

            if (alt)
            {
                float dwTop = Math.Max(1.5f, sliceW[i + 1] * 0.035f);
                float dwBot = Math.Max(2.5f, sliceW[i] * 0.035f);
                using var lb = new SolidBrush(Rgb(0xFBBF24, 215));
                g.FillPolygon(lb, new[]
                {
                    new PointF(sliceX[i + 1] - dwTop, yTop),
                    new PointF(sliceX[i + 1] + dwTop, yTop),
                    new PointF(sliceX[i] + dwBot, yBot + 1),
                    new PointF(sliceX[i] - dwBot, yBot + 1),
                });
            }

            if (i % 7 == 2)
            {
                float sc = Math.Clamp(sliceW[i] / (w * 0.44f), 0.12f, 1.0f);
                DrawRoadsideProp(g, sliceX[i] - sliceW[i] * 1.48f, yBot, sc, eng.TrackIndex);
                DrawRoadsideProp(g, sliceX[i] + sliceW[i] * 1.48f, yBot, sc, eng.TrackIndex);
            }
        }

        // 3. Rival Cars (sorted far -> near)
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
            DrawRivalCar(g, cx, cy, sc * 0.92f, rv.Color);
        }

        // 4. Glossy GPT Image Flare Transparent Nusantara GT-R Supercar Sprite (Bottom Center!)
        float carCx = w * 0.5f + eng.SteerInput * 14f;
        int sprW = Math.Clamp((int)(w * 0.29f), 140, 224);
        int sprH = (int)(sprW * 140f / 220f);
        int carX = (int)(carCx - sprW / 2f);
        int carY = h - sprH - 8;

        // Ground contact shadow beneath tires
        using (var sh = new SolidBrush(Color.FromArgb(165, 0, 0, 0)))
            g.FillEllipse(sh, carX - 10, h - 22, sprW + 20, 20);

        bool drewGtr = MapBackdrop.DrawSprite(bmp, g, typeof(RaceArt).Assembly, "car_gtr.png", carX, carY, sprW, sprH);
        if (!drewGtr)
            DrawRivalCar(g, carCx, h - 18f, 1.15f, 0xF43F5E);

        // Twin Neon Turbo Nitro Exhaust Flames roaring from GT-R twin pipes!
        if (eng.TurboActive)
        {
            using var outerF = new SolidBrush(Rgb(0x38BDF8, 220));
            using var innerF = new SolidBrush(Rgb(0xFDE047, 245));
            float fy = carY + sprH * 0.72f;
            float lPipe = carCx - sprW * 0.16f, rPipe = carCx + sprW * 0.16f;
            g.FillPolygon(outerF, new[] { new PointF(lPipe - 9, fy), new PointF(lPipe + 9, fy), new PointF(lPipe, fy + 28) });
            g.FillPolygon(outerF, new[] { new PointF(rPipe - 9, fy), new PointF(rPipe + 9, fy), new PointF(rPipe, fy + 28) });
            g.FillPolygon(innerF, new[] { new PointF(lPipe - 4, fy), new PointF(lPipe + 4, fy), new PointF(lPipe, fy + 16) });
            g.FillPolygon(innerF, new[] { new PointF(rPipe - 4, fy), new PointF(rPipe + 4, fy), new PointF(rPipe, fy + 16) });
        }

        return bmp;
    }

    static void DrawRoadsideProp(Graphics g, float x, float y, float sc, int track)
    {
        if (track == 2)
        {
            float ph = 78f * sc;
            using var pole = new Pen(Rgb(0x64748B), Math.Max(1.5f, 3.5f * sc));
            g.DrawLine(pole, x, y, x, y - ph);
            using var glow = new SolidBrush(Rgb(0xFBBF24, 150));
            g.FillEllipse(glow, x - 7 * sc, y - ph - 7 * sc, 14 * sc, 14 * sc);
            return;
        }
        float th = 86f * sc;
        using var trunk = new Pen(Rgb(0x5C3D24), Math.Max(2f, 6f * sc));
        g.DrawLine(trunk, x, y, x, y - th);
        using var leaf = new SolidBrush(Rgb(0x10B981));
        float r = 24f * sc;
        g.FillEllipse(leaf, x - r * 1.2f, y - th - r * 0.5f, r * 2.4f, r * 0.9f);
        g.FillEllipse(leaf, x - r * 0.9f, y - th - r * 0.9f, r * 1.8f, r * 0.9f);
    }

    static void DrawRivalCar(Graphics g, float cx, float bottomY, float sc, int bodyCol)
    {
        float cw = 96f * sc, ch = 46f * sc;
        float left = cx - cw * 0.5f, top = bottomY - ch;
        using (var sh = new SolidBrush(Color.FromArgb(145, 0, 0, 0)))
            g.FillEllipse(sh, left - 6 * sc, bottomY - 9 * sc, cw + 12 * sc, 15 * sc);
        using (var tire = new SolidBrush(Rgb(0x0F172A)))
        {
            g.FillRectangle(tire, left + 4 * sc, bottomY - 18 * sc, 18 * sc, 18 * sc);
            g.FillRectangle(tire, left + cw - 22 * sc, bottomY - 18 * sc, 18 * sc, 18 * sc);
        }
        using (var body = new SolidBrush(Rgb(bodyCol)))
            g.FillPolygon(body, new[] { new PointF(left + 6 * sc, top + ch * 0.42f), new PointF(left + cw - 6 * sc, top + ch * 0.42f), new PointF(left + cw, bottomY - 6 * sc), new PointF(left, bottomY - 6 * sc) });
        using (var glass = new SolidBrush(Rgb(0x0F172A)))
            g.FillPolygon(glass, new[] { new PointF(left + cw * 0.22f, top + ch * 0.08f), new PointF(left + cw * 0.78f, top + ch * 0.08f), new PointF(left + cw * 0.86f, top + ch * 0.44f), new PointF(left + cw * 0.14f, top + ch * 0.44f) });
        using (var wing = new SolidBrush(Rgb(0x1E293B)))
            g.FillRectangle(wing, left + 2 * sc, top + ch * 0.34f, cw - 4 * sc, 6 * sc);
        using (var tail = new SolidBrush(Rgb(0xFDE047)))
        {
            g.FillRectangle(tail, left + 8 * sc, top + ch * 0.56f, 18 * sc, 7 * sc);
            g.FillRectangle(tail, left + cw - 26 * sc, top + ch * 0.56f, 18 * sc, 7 * sc);
        }
    }
}
