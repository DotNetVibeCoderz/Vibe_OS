using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using PapanKlasik.Core;

namespace PapanKlasik.UI;

public static class BoardArt
{
    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap RenderReversi(ReversiEngine eng, int size, bool dark)
    {
        if (size < 120) return null;
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Carved teak wooden frame + emerald felt baize surface
        g.Clear(Rgb(dark ? 0x2B1E14 : 0x5C3D24));
        int frame = 12;
        int inner = size - frame * 2;
        float cell = inner / 8f;

        using var feltA = new SolidBrush(Rgb(0x0E523A));
        using var feltB = new SolidBrush(Rgb(0x115E43));
        using var linePen = new Pen(Rgb(0x093B29), 1.4f);

        for (int r = 0; r < 8; r++)
        {
            for (int c = 0; c < 8; c++)
            {
                float x = frame + c * cell, y = frame + r * cell;
                g.FillRectangle((r + c) % 2 == 0 ? feltA : feltB, x, y, cell, cell);
                g.DrawRectangle(linePen, x, y, cell, cell);
            }
        }

        // Legal move guide dots
        if (!eng.GameOver)
        {
            var legal = eng.GetLegalMoves(eng.CurrentPlayer);
            using var dotBrush = new SolidBrush(Rgb(0xFBBF24, 155));
            using var dotRim = new Pen(Rgb(0xFDE68A, 210), 1.3f);
            foreach (var (lr, lc) in legal)
            {
                float cx = frame + (lc + 0.5f) * cell, cy = frame + (lr + 0.5f) * cell;
                float dr = cell * 0.14f;
                g.FillEllipse(dotBrush, cx - dr, cy - dr, dr * 2, dr * 2);
                g.DrawEllipse(dotRim, cx - dr, cy - dr, dr * 2, dr * 2);
            }
        }

        // Tactile 3D shaded obsidian & ivory discs
        for (int r = 0; r < 8; r++)
        {
            for (int c = 0; c < 8; c++)
            {
                int v = eng.Grid[r, c];
                if (v == 0) continue;
                float cx = frame + (c + 0.5f) * cell, cy = frame + (r + 0.5f) * cell;
                float rad = cell * 0.39f;

                // Soft drop shadow
                using var sh = new SolidBrush(Color.FromArgb(115, 0, 0, 0));
                g.FillEllipse(sh, cx - rad + 2, cy - rad + 3, rad * 2, rad * 2);

                int baseCol = v == 1 ? 0x111827 : 0xF8FAFC;
                int hiCol   = v == 1 ? 0x374151 : 0xFFFFFF;
                int rimCol  = v == 1 ? 0x475569 : 0xCBD5E1;
                using var mainB = new SolidBrush(Rgb(baseCol));
                using var hiB = new SolidBrush(Rgb(hiCol, 130));
                using var rimP = new Pen(Rgb(rimCol), 1.5f);

                g.FillEllipse(mainB, cx - rad, cy - rad, rad * 2, rad * 2);
                g.FillEllipse(hiB, cx - rad * 0.6f, cy - rad * 0.65f, rad * 0.9f, rad * 0.65f);
                g.DrawEllipse(rimP, cx - rad, cy - rad, rad * 2, rad * 2);

                if (eng.LastMove.R == r && eng.LastMove.C == c)
                {
                    using var lm = new SolidBrush(Rgb(0xF59E0B));
                    g.FillEllipse(lm, cx - 4, cy - 4, 8, 8);
                }
            }
        }
        return bmp;
    }

    public static Bitmap RenderConnectFour(ConnectFourEngine eng, int w, int h, int hoverCol, bool dark)
    {
        if (w < 140 || h < 120) return null;
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Sapphire-indigo wooden board casing
        g.Clear(Rgb(dark ? 0x162447 : 0x1E3A8A));
        int pad = 14;
        float cw = (w - pad * 2) / 7f;
        float ch = (h - pad * 2) / 6f;
        float rad = Math.Min(cw, ch) * 0.39f;

        // Hover column lane glow
        if (hoverCol >= 0 && hoverCol < 7 && !eng.GameOver)
        {
            using var hl = new SolidBrush(Color.FromArgb(34, 255, 255, 255));
            g.FillRectangle(hl, pad + hoverCol * cw, pad * 0.5f, cw, h - pad);
        }

        var winSet = new HashSet<(int, int)>(eng.WinLine);

        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 7; c++)
            {
                float cx = pad + (c + 0.5f) * cw;
                float cy = pad + (r + 0.5f) * ch;
                int v = eng.Grid[r, c];

                // Recessed slot hole
                using var hole = new SolidBrush(Rgb(dark ? 0x0A101E : 0xE2E8F0));
                g.FillEllipse(hole, cx - rad, cy - rad, rad * 2, rad * 2);

                if (v != 0)
                {
                    int col = v == 1 ? 0xF43F5E : 0xF59E0B;
                    int inner = v == 1 ? 0xFB7185 : 0xFDE047;
                    using var b = new SolidBrush(Rgb(col));
                    using var ib = new SolidBrush(Rgb(inner, 145));
                    g.FillEllipse(b, cx - rad, cy - rad, rad * 2, rad * 2);
                    g.FillEllipse(ib, cx - rad * 0.62f, cy - rad * 0.62f, rad * 1.0f, rad * 0.72f);

                    if (winSet.Contains((r, c)))
                    {
                        using var wp = new Pen(Color.White, 3.2f);
                        g.DrawEllipse(wp, cx - rad + 2, cy - rad + 2, (rad - 2) * 2, (rad - 2) * 2);
                    }
                    else if (eng.LastMove.R == r && eng.LastMove.C == c)
                    {
                        using var lp = new SolidBrush(Color.White);
                        g.FillEllipse(lp, cx - 4, cy - 4, 8, 8);
                    }
                }
                else
                {
                    using var rim = new Pen(Rgb(0x3B5BDB, 130), 1.5f);
                    g.DrawEllipse(rim, cx - rad, cy - rad, rad * 2, rad * 2);
                }
            }
        }
        return bmp;
    }
}
