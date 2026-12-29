using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using Buitenzorg.Maps;
using DroneMissionPlanner.Core;

namespace DroneMissionPlanner.UI;

public static class DroneArt
{
    public static Bitmap RenderMissionMap(DroneEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(360, width), h = Math.Max(240, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 17, 24) : Color.FromArgb(234, 244, 240));

        bool hasRealMap = MapBackdrop.DrawInto(
            bmp, g, typeof(DroneArt).Assembly,
            dark ? "bogor_sat_dark.jpg" : "bogor_osm_light.jpg",
            0, 0, w, h);

        int cx = w / 2, cy = h / 2;
        float scale = Math.Min(w, h) / 1160f; // +-580m spans viewport
        float Mx(double xm) => cx + (float)(xm * scale);
        float My(double ym) => cy - (float)(ym * scale);

        // Tactical terrain grid & subtle contour rings
        using (var gPen = new Pen(dark ? Color.FromArgb(hasRealMap ? 60 : 255, 56, 189, 248) : Color.FromArgb(hasRealMap ? 85 : 255, 30, 88, 72), 1f))
        {
            for (int m = -500; m <= 500; m += 100)
            {
                g.DrawLine(gPen, Mx(m), 0, Mx(m), h);
                g.DrawLine(gPen, 0, My(m), w, My(m));
            }
        }

        // Geofence safety circle (520m radius)
        float gfR = (float)(DroneEngine.GeofenceRadiusM * scale);
        using (var gfFill = new SolidBrush(Color.FromArgb(dark ? 16 : 22, 16, 185, 129)))
            g.FillEllipse(gfFill, cx - gfR, cy - gfR, gfR * 2, gfR * 2);
        using (var gfPen = new Pen(Color.FromArgb(180, 245, 158, 11), 2f) { DashStyle = DashStyle.Dash })
            g.DrawEllipse(gfPen, cx - gfR, cy - gfR, gfR * 2, gfR * 2);

        // Mission Route Polyline
        if (eng.Waypoints.Count >= 2)
        {
            var pts = eng.Waypoints.Select(wp => new PointF(Mx(wp.Xm), My(wp.Ym))).ToArray();
            using (var glow = new Pen(Color.FromArgb(65, 56, 189, 248), 7f) { LineJoin = LineJoin.Round })
                g.DrawLines(glow, pts);
            using (var line = new Pen(Color.FromArgb(56, 189, 248), 2.4f) { LineJoin = LineJoin.Round })
                g.DrawLines(line, pts);
        }

        // Waypoint Nodes
        using var fWp = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        foreach (var wp in eng.Waypoints)
        {
            float wx = Mx(wp.Xm), wy = My(wp.Ym);
            bool isHome = wp.Action == "TAKEOFF" || wp.Action == "RTL";
            Color c = isHome ? Color.FromArgb(245, 158, 11) : Color.FromArgb(16, 185, 129);
            using var br = new SolidBrush(c);
            g.FillEllipse(br, wx - 10, wy - 10, 20, 20);
            g.DrawString(isHome ? "H" : wp.Seq.ToString(), fWp, Brushes.Black, wx - 4, wy - 6);
        }

        // Live Simulated Quadcopter Drone Marker + Heading Vector
        float dx = Mx(eng.DroneX), dy = My(eng.DroneY);
        double rad = (eng.HeadingDeg - 90.0) * Math.PI / 180.0;
        using (var hdgPen = new Pen(Color.FromArgb(245, 158, 11), 2.5f))
            g.DrawLine(hdgPen, dx, dy, dx + (float)(Math.Cos(rad) * 28), dy + (float)(Math.Sin(rad) * 28));
        using (var armPen = new Pen(Color.FromArgb(240, 248, 255), 2.6f))
        {
            g.DrawLine(armPen, dx - 11, dy - 11, dx + 11, dy + 11);
            g.DrawLine(armPen, dx + 11, dy - 11, dx - 11, dy + 11);
        }
        using (var rBr = new SolidBrush(Color.FromArgb(16, 185, 129)))
        {
            g.FillEllipse(rBr, dx - 15, dy - 15, 8, 8);
            g.FillEllipse(rBr, dx + 7, dy - 15, 8, 8);
            g.FillEllipse(rBr, dx - 15, dy + 7, 8, 8);
            g.FillEllipse(rBr, dx + 7, dy + 7, 8, 8);
        }

        // Top HUD Coordinates & Geofence Tag (high-contrast pill over satellite/OSM map)
        using (var hudStrip = new SolidBrush(dark ? Color.FromArgb(190, 6, 14, 22) : Color.FromArgb(215, 244, 250, 248)))
            g.FillRectangle(hudStrip, 0, 0, w, 28);
        using var fHud = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        g.DrawString($"KEBUN RAYA BOGOR ({(dark ? "SAT" : "OSM")}) · {DroneEngine.HomeLat:F4}, {DroneEngine.HomeLon:F4} · GEOFENCE {DroneEngine.GeofenceRadiusM:F0}m", fHud,
            new SolidBrush(dark ? Color.FromArgb(160, 240, 210) : Color.FromArgb(12, 68, 52)), 10, 7);
        return bmp;
    }

    public static Bitmap RenderFlightHud(DroneEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(360, width), h = Math.Max(240, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int cx = w / 2, cy = h / 2;
        // Artificial Horizon Sky & Ground rotated by Roll & shifted by Pitch
        g.TranslateTransform(cx, cy);
        g.RotateTransform((float)(-eng.RollDeg));
        float pitchPx = (float)(eng.PitchDeg * 5.0);
        using (var sky = new LinearGradientBrush(new Rectangle(-w, -h, w * 2, h + (int)pitchPx + 2),
            Color.FromArgb(14, 72, 130), Color.FromArgb(46, 138, 198), LinearGradientMode.Vertical))
            g.FillRectangle(sky, -w, -h, w * 2, h + pitchPx);
        using (var gnd = new LinearGradientBrush(new Rectangle(-w, (int)pitchPx, w * 2, h + 100),
            Color.FromArgb(52, 92, 58), Color.FromArgb(20, 40, 28), LinearGradientMode.Vertical))
            g.FillRectangle(gnd, -w, pitchPx, w * 2, h + 100);
        using (var horPen = new Pen(Color.FromArgb(245, 250, 255), 2.5f))
            g.DrawLine(horPen, -w, pitchPx, w, pitchPx);

        // Pitch ladder
        using (var ladPen = new Pen(Color.FromArgb(210, 240, 255), 1.6f))
        {
            for (int deg = -20; deg <= 20; deg += 10)
            {
                if (deg == 0) continue;
                float py = pitchPx - deg * 5f;
                g.DrawLine(ladPen, -46, py, 46, py);
            }
        }
        g.ResetTransform();

        // Fixed Center Aircraft Bore-Sight Reticle
        using (var bore = new Pen(Color.FromArgb(251, 191, 36), 3f))
        {
            g.DrawLine(bore, cx - 44, cy, cx - 14, cy);
            g.DrawLine(bore, cx + 14, cy, cx + 44, cy);
            g.DrawEllipse(bore, cx - 5, cy - 5, 10, 10);
        }

        // HUD Telemetry Overlays (Left Speed, Right Alt, Top Compass)
        using var hudBg = new SolidBrush(Color.FromArgb(185, 8, 16, 26));
        using var fBig = new Font("DejaVu Sans Mono", 13f, FontStyle.Bold);
        using var fSm = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        var grn = new SolidBrush(Color.FromArgb(52, 211, 153));
        var cyn = new SolidBrush(Color.FromArgb(56, 189, 248));

        g.FillRectangle(hudBg, cx - 110, 14, 220, 32);
        g.DrawString($"HDG {eng.HeadingDeg:000}°  ·  GPS {eng.Satellites} SAT", fSm, grn, cx - 94, 23);

        g.FillRectangle(hudBg, 18, cy - 36, 118, 72);
        g.DrawString("SPD m/s", fSm, cyn, 28, cy - 28);
        g.DrawString($"{eng.GroundSpeedMs:F1}", fBig, Brushes.White, 28, cy - 6);

        g.FillRectangle(hudBg, w - 136, cy - 36, 118, 72);
        g.DrawString("ALT AGL", fSm, grn, w - 126, cy - 28);
        g.DrawString($"{eng.DroneAlt:F0} m", fBig, Brushes.White, w - 126, cy - 6);

        g.FillRectangle(hudBg, 18, h - 42, w - 36, 28);
        g.DrawString($"BAT: {eng.BatteryPct:F0}%   ·   DIST HOME: {eng.DistToHomeM:F0}m   ·   WP #{eng.ActiveWpIdx + 1}/{eng.Waypoints.Count}   ·   PITCH {eng.PitchDeg:F1}°  ROLL {eng.RollDeg:F1}°",
            fSm, Brushes.White, 28, h - 34);
        return bmp;
    }
}
