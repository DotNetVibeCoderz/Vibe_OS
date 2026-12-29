using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using RlStudio.Core;

namespace RlStudio.UI;

public static class RlArt
{
    public static Bitmap RenderEnvironment(RlEngine eng, int w, int h, bool dark)
    {
        w = Math.Max(360, w); h = Math.Max(240, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 17, 30) : Color.FromArgb(242, 247, 253));

        // Blueprint physics grid
        using (var gp = new Pen(dark ? Color.FromArgb(20, 36, 58) : Color.FromArgb(212, 224, 238), 1f))
        {
            for (int gx = 28; gx < w; gx += 32) g.DrawLine(gp, gx, 28, gx, h - 24);
            for (int gy = 28; gy < h - 24; gy += 32) g.DrawLine(gp, 0, gy, w, gy);
        }

        Color ink = dark ? Color.FromArgb(236, 244, 255) : Color.FromArgb(14, 26, 46);
        using var fH = new Font("DejaVu Sans Mono", 9f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);

        switch (eng.Env)
        {
            case RlEnvKind.CartPole: DrawCartPole(g, eng, w, h, dark, fS); break;
            case RlEnvKind.GridWorld: DrawGridWorld(g, eng, w, h, dark, fS); break;
            case RlEnvKind.MountainCar: DrawMountainCar(g, eng, w, h, dark, fS); break;
            case RlEnvKind.LunarLander: DrawLunarLander(g, eng, w, h, dark, fS); break;
            default: DrawAlgoTrading(g, eng, w, h, dark, fS); break;
        }

        // Top & Bottom Telemetry HUD Bars
        using (var hud = new SolidBrush(Color.FromArgb(215, 7, 14, 24)))
        {
            g.FillRectangle(hud, 0, 0, w, 26);
            g.FillRectangle(hud, 0, h - 24, w, 24);
        }
        g.DrawString($"RLNET ARENA · {eng.Env.ToString().ToUpperInvariant()} · AGENT: {eng.Agent}", fH, new SolidBrush(Color.FromArgb(56, 189, 248)), 10, 5);
        g.DrawString($"EP {eng.TotalEpisodes} · REWARD {eng.CurrentReward:F1} · ε={eng.Epsilon:F2} · γ={eng.DiscountGamma:F2}", fS, new SolidBrush(Color.FromArgb(16, 185, 129)), 10, h - 18);
        return bmp;
    }

    static void DrawCartPole(Graphics g, RlEngine eng, int w, int h, bool dark, Font fS)
    {
        int trackY = (int)(h * 0.72f);
        using (var trk = new Pen(dark ? Color.FromArgb(72, 108, 148) : Color.FromArgb(120, 148, 180), 4f))
            g.DrawLine(trk, 32, trackY, w - 32, trackY);

        float cx = w / 2f + (float)(eng.CartX / 2.4 * (w * 0.36));
        int cw = 78, ch = 34;
        // Cart body
        using (var cBr = new SolidBrush(Color.FromArgb(56, 189, 248)))
            g.FillRectangle(cBr, cx - cw / 2f, trackY - ch, cw, ch);
        using (var wBr = new SolidBrush(Color.FromArgb(15, 23, 42)))
        {
            g.FillEllipse(wBr, cx - 28, trackY - 8, 16, 16);
            g.FillEllipse(wBr, cx + 12, trackY - 8, 16, 16);
        }

        // Inverted pendulum pole
        float poleLen = Math.Min(138f, h * 0.44f);
        float px = cx + (float)Math.Sin(eng.PoleTheta) * poleLen;
        float py = (trackY - ch) - (float)Math.Cos(eng.PoleTheta) * poleLen;
        using (var polePen = new Pen(Color.FromArgb(245, 158, 11), 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(polePen, cx, trackY - ch, px, py);
        using (var tip = new SolidBrush(Color.FromArgb(16, 185, 129)))
            g.FillEllipse(tip, px - 10, py - 10, 20, 20);
        using (var pivot = new SolidBrush(Color.White))
            g.FillEllipse(pivot, cx - 6, trackY - ch - 6, 12, 12);

        // Force arrow indicator
        float fx = eng.LastAction == 1 ? cx + cw / 2f + 28 : cx - cw / 2f - 28;
        using (var fp = new Pen(Color.FromArgb(16, 185, 129), 4f) { EndCap = LineCap.ArrowAnchor })
            g.DrawLine(fp, eng.LastAction == 1 ? cx + cw / 2f + 4 : cx - cw / 2f - 4, trackY - ch / 2f, fx, trackY - ch / 2f);

        g.DrawString($"x={eng.CartX:F2}m  θ={eng.PoleTheta * 57.3:F1}°  F={(eng.LastAction == 1 ? "+10N" : "-10N")}", fS,
            new SolidBrush(Color.FromArgb(245, 158, 11)), 16, 36);
    }

    static void DrawGridWorld(Graphics g, RlEngine eng, int w, int h, bool dark, Font fS)
    {
        int size = Math.Min(w - 64, h - 76);
        int cell = size / RlEngine.GridN;
        int ox = (w - cell * RlEngine.GridN) / 2, oy = (h - cell * RlEngine.GridN) / 2 + 2;
        string[] arrows = ["↑", "→", "↓", "←"];

        for (int r = 0; r < RlEngine.GridN; r++)
        {
            for (int c = 0; c < RlEngine.GridN; c++)
            {
                int x = ox + c * cell, y = oy + r * cell;
                int tile = eng.GridMap[r, c];
                Color bg = tile switch
                {
                    1 => dark ? Color.FromArgb(30, 44, 66) : Color.FromArgb(148, 163, 184),
                    2 => Color.FromArgb(153, 27, 27),
                    3 => Color.FromArgb(6, 95, 70),
                    _ => dark ? Color.FromArgb(15, 29, 48) : Color.FromArgb(255, 255, 255),
                };
                using (var br = new SolidBrush(bg)) g.FillRectangle(br, x + 2, y + 2, cell - 4, cell - 4);
                using (var bd = new Pen(dark ? Color.FromArgb(38, 62, 92) : Color.FromArgb(196, 212, 232), 1.2f))
                    g.DrawRectangle(bd, x + 2, y + 2, cell - 4, cell - 4);

                if (tile == 3) g.DrawString("★", fS, new SolidBrush(Color.FromArgb(250, 204, 21)), x + cell / 2 - 6, y + cell / 2 - 8);
                else if (tile == 2) g.DrawString("✕", fS, new SolidBrush(Color.FromArgb(252, 165, 165)), x + cell / 2 - 5, y + cell / 2 - 8);
                else if (tile == 0)
                {
                    int bestA = 0; double bestQ = eng.QTable[r, c, 0];
                    for (int a = 1; a < 4; a++) if (eng.QTable[r, c, a] > bestQ) { bestQ = eng.QTable[r, c, a]; bestA = a; }
                    g.DrawString(arrows[bestA], fS, new SolidBrush(Color.FromArgb(56, 189, 248)), x + cell / 2 - 5, y + cell / 2 - 8);
                }

                if (r == eng.AgentGy && c == eng.AgentGx)
                {
                    using var agBr = new SolidBrush(Color.FromArgb(245, 158, 11));
                    g.FillEllipse(agBr, x + 6, y + 6, cell - 12, cell - 12);
                    g.DrawString("AI", fS, new SolidBrush(Color.FromArgb(10, 18, 28)), x + cell / 2 - 8, y + cell / 2 - 6);
                }
            }
        }
    }

    static void DrawMountainCar(Graphics g, RlEngine eng, int w, int h, bool dark, Font fS)
    {
        var pts = new PointF[48];
        for (int i = 0; i < 48; i++)
        {
            double pos = -1.2 + i * (1.8 / 47.0);
            double elev = Math.Sin(3.0 * pos) * 0.45 + 0.55;
            float px = 20 + (float)((pos + 1.2) / 1.8 * (w - 40));
            float py = h - 42 - (float)(elev * (h - 104));
            pts[i] = new PointF(px, py);
        }
        using (var hillPen = new Pen(Color.FromArgb(16, 185, 129), 3.5f)) g.DrawLines(hillPen, pts);

        // Goal flag at x = 0.5
        float gx = 20 + (float)((0.5 + 1.2) / 1.8 * (w - 40));
        float gy = h - 42 - (float)((Math.Sin(1.5) * 0.45 + 0.55) * (h - 104));
        using (var pole = new Pen(Color.FromArgb(245, 158, 11), 2.5f)) g.DrawLine(pole, gx, gy, gx, gy - 28);
        using (var flg = new SolidBrush(Color.FromArgb(245, 158, 11))) g.FillPolygon(flg, new[] { new PointF(gx, gy - 28), new PointF(gx + 18, gy - 21), new PointF(gx, gy - 14) });

        // Car sprite on curve
        float cx = 20 + (float)((eng.CarPos + 1.2) / 1.8 * (w - 40));
        float cy = h - 42 - (float)((Math.Sin(3.0 * eng.CarPos) * 0.45 + 0.55) * (h - 104));
        using (var carBr = new SolidBrush(Color.FromArgb(56, 189, 248))) g.FillEllipse(carBr, cx - 14, cy - 16, 28, 16);
        g.DrawString($"pos={eng.CarPos:F2}  vel={eng.CarVel:F3}", fS, new SolidBrush(Color.FromArgb(245, 158, 11)), 16, 36);
    }

    static void DrawLunarLander(Graphics g, RlEngine eng, int w, int h, bool dark, Font fS)
    {
        int groundY = h - 42;
        using (var surf = new SolidBrush(dark ? Color.FromArgb(30, 41, 59) : Color.FromArgb(148, 163, 184)))
            g.FillRectangle(surf, 0, groundY, w, 20);
        // Illuminated landing pad
        int padW = 96, padX = (w - padW) / 2;
        using (var pad = new SolidBrush(Color.FromArgb(16, 185, 129))) g.FillRectangle(pad, padX, groundY - 4, padW, 6);
        using (var flag = new Pen(Color.FromArgb(245, 158, 11), 2f))
        {
            g.DrawLine(flag, padX, groundY - 4, padX, groundY - 24);
            g.DrawLine(flag, padX + padW, groundY - 4, padX + padW, groundY - 24);
        }

        // Rocket module
        float lx = w / 2f + (float)(eng.LanderX * w * 0.42);
        float ly = groundY - 20 - (float)(eng.LanderY * (h - 110));
        if (eng.MainThrusterOn)
        {
            using var flame = new SolidBrush(Color.FromArgb(245, 158, 11));
            g.FillPolygon(flame, new[] { new PointF(lx - 8, ly + 16), new PointF(lx + 8, ly + 16), new PointF(lx, ly + 42) });
        }
        using (var body = new SolidBrush(Color.FromArgb(56, 189, 248)))
            g.FillPolygon(body, new[] { new PointF(lx, ly - 18), new PointF(lx + 15, ly + 14), new PointF(lx - 15, ly + 14) });
        using (var legs = new Pen(Color.White, 2f))
        {
            g.DrawLine(legs, lx - 12, ly + 12, lx - 20, ly + 22);
            g.DrawLine(legs, lx + 12, ly + 12, lx + 20, ly + 22);
        }
        g.DrawString($"alt={eng.LanderY * 100:F0}m  vy={eng.LanderVy:F2}  THRUST={(eng.MainThrusterOn ? "ON" : "OFF")}", fS, new SolidBrush(Color.FromArgb(245, 158, 11)), 16, 36);
    }

    static void DrawAlgoTrading(Graphics g, RlEngine eng, int w, int h, bool dark, Font fS)
    {
        double minP = eng.Prices.Min() - 1, maxP = eng.Prices.Max() + 1;
        var pts = new PointF[eng.Prices.Length];
        for (int i = 0; i < eng.Prices.Length; i++)
        {
            float px = 20 + i * ((w - 40f) / (eng.Prices.Length - 1));
            float py = h - 42 - (float)((eng.Prices[i] - minP) / Math.Max(0.1, maxP - minP) * (h - 94));
            pts[i] = new PointF(px, py);
        }
        using (var pPen = new Pen(Color.FromArgb(56, 189, 248), 2.5f)) g.DrawLines(pPen, pts);
        for (int i = 1; i < eng.Prices.Length; i++)
        {
            if (eng.TradeActions[i] == 1)
            {
                using var buyBr = new SolidBrush(Color.FromArgb(16, 185, 129));
                g.FillEllipse(buyBr, pts[i].X - 4, pts[i].Y - 4, 8, 8);
            }
            else if (eng.TradeActions[i] == -1)
            {
                using var sellBr = new SolidBrush(Color.FromArgb(239, 68, 68));
                g.FillEllipse(sellBr, pts[i].X - 4, pts[i].Y - 4, 8, 8);
            }
        }
        g.DrawString($"PORTFOLIO RETURN: {eng.PortfolioReturnPct:+0.0;-0.0}% (GREEN=BUY / RED=SELL)", fS, new SolidBrush(Color.FromArgb(16, 185, 129)), 16, 36);
    }

    public static Bitmap RenderLearningCurve(RlEngine eng, int w, int h, bool dark)
    {
        w = Math.Max(340, w); h = Math.Max(220, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(13, 24, 41) : Color.FromArgb(255, 255, 255));

        Color ink = dark ? Color.FromArgb(236, 244, 255) : Color.FromArgb(14, 27, 46);
        Color muted = dark ? Color.FromArgb(140, 166, 198) : Color.FromArgb(84, 108, 138);
        using var fH = new Font("DejaVu Sans", 9.5f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        g.DrawString(I18n.T($"KURVA REWARD PELATIHAN ({eng.Agent} · {eng.TotalEpisodes} EPISODE)",
                            $"EPISODE REWARD LEARNING CURVE ({eng.Agent} · {eng.TotalEpisodes} EPISODES)"), fH, inkBr, 12, 10);

        int padL = 48, padT = 36, padR = 16, padB = 34;
        int gw = w - padL - padR, gh = h - padT - padB;
        if (eng.EpisodeRewards.Count < 2) return bmp;

        double minR = eng.EpisodeRewards.Min();
        double maxR = eng.EpisodeRewards.Max();
        if (Math.Abs(maxR - minR) < 1.0) { minR -= 5; maxR += 5; }

        using (var gp = new Pen(dark ? Color.FromArgb(26, 44, 68) : Color.FromArgb(218, 228, 240), 1f))
        {
            for (int k = 0; k <= 4; k++)
            {
                float y = padT + gh * (k / 4f);
                g.DrawLine(gp, padL, y, padL + gw, y);
                double v = maxR - (maxR - minR) * (k / 4.0);
                g.DrawString($"{v:F0}", fS, mutBr, 6, y - 6);
            }
        }

        PointF[] rawPts = new PointF[eng.EpisodeRewards.Count];
        PointF[] maPts = new PointF[eng.MovingAvgRewards.Count];
        for (int i = 0; i < eng.EpisodeRewards.Count; i++)
        {
            float px = padL + i * (gw / (float)(eng.EpisodeRewards.Count - 1));
            float pyRaw = padT + gh - (float)((eng.EpisodeRewards[i] - minR) / (maxR - minR) * gh);
            float pyMa = padT + gh - (float)((eng.MovingAvgRewards[i] - minR) / (maxR - minR) * gh);
            rawPts[i] = new PointF(px, pyRaw);
            maPts[i] = new PointF(px, pyMa);
        }

        using (var pRaw = new Pen(Color.FromArgb(110, 56, 189, 248), 1.6f)) g.DrawLines(pRaw, rawPts);
        using (var pMa = new Pen(Color.FromArgb(16, 185, 129), 3.0f)) g.DrawLines(pMa, maPts);
        g.DrawString(I18n.T("Biru: Reward Episode  ·  Hijau: Rata-rata Bergerak (MA-8)", "Blue: Episode Reward  ·  Green: Moving Average (MA-8)"), fS, mutBr, padL, h - 20);
        return bmp;
    }

    public static Bitmap RenderAgentBenchmark(RlEngine eng, int w, int h, bool dark)
    {
        w = Math.Max(420, w); h = Math.Max(260, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(11, 22, 38) : Color.FromArgb(255, 255, 255));

        Color ink = dark ? Color.FromArgb(236, 244, 255) : Color.FromArgb(14, 27, 46);
        Color muted = dark ? Color.FromArgb(140, 166, 198) : Color.FromArgb(84, 108, 138);
        using var fH = new Font("DejaVu Sans", 10f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        g.DrawString(I18n.T($"PERBANDINGAN 5 AGEN RLNET PADA {eng.Env.ToString().ToUpperInvariant()}",
                            $"5-AGENT RLNET BENCHMARK ON {eng.Env.ToString().ToUpperInvariant()}"), fH, inkBr, 14, 12);

        Color[] cols = { Color.FromArgb(16, 185, 129), Color.FromArgb(56, 189, 248), Color.FromArgb(139, 92, 246), Color.FromArgb(245, 158, 11), Color.FromArgb(244, 63, 94) };
        double minV = Math.Min(0, eng.Benchmarks.Min(b => b.MeanReward));
        double maxV = Math.Max(10, eng.Benchmarks.Max(b => Math.Abs(b.MeanReward)) * 1.15);

        int by = 48, barX = 166, barMaxW = w - barX - 110;
        for (int i = 0; i < eng.Benchmarks.Count; i++)
        {
            var b = eng.Benchmarks[i];
            g.DrawString(b.Name, fS, b.Agent == eng.Agent ? new SolidBrush(Color.FromArgb(16, 185, 129)) : inkBr, 14, by + 6);
            using (var trk = new SolidBrush(dark ? Color.FromArgb(22, 38, 60) : Color.FromArgb(226, 234, 246)))
                g.FillRectangle(trk, barX, by + 4, barMaxW, 20);
            double frac = Math.Clamp((b.MeanReward - minV) / Math.Max(1, maxV - minV), 0.12, 1.0);
            using (var fb = new SolidBrush(cols[i % cols.Length]))
                g.FillRectangle(fb, barX, by + 4, (int)(barMaxW * frac), 20);
            g.DrawString($"{b.MeanReward:F1} ({b.StabilityPct:F0}%)", fS, mutBr, barX + barMaxW + 8, by + 6);
            by += 44;
        }
        return bmp;
    }
}
