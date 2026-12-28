using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BoyEmu.Core;

namespace BoyEmu.UI;

public static class BoyArt
{
    public static readonly string[] PaletteNamesId = { "DMG Zaitun", "Pocket Mono", "Amber Buitenzorg" };
    public static readonly string[] PaletteNamesEn = { "DMG Olive",  "Pocket Mono", "Buitenzorg Amber" };

    private static readonly Color[][] Palettes =
    {
        new[]
        {
            Color.FromArgb(155, 188,  15),
            Color.FromArgb(139, 172,  15),
            Color.FromArgb( 48,  98,  48),
            Color.FromArgb( 15,  56,  15),
        },
        new[]
        {
            Color.FromArgb(228, 232, 224),
            Color.FromArgb(164, 172, 160),
            Color.FromArgb( 84,  92,  82),
            Color.FromArgb( 20,  26,  22),
        },
        new[]
        {
            Color.FromArgb(255, 222, 128),
            Color.FromArgb(224, 152,  46),
            Color.FromArgb(136,  72,  18),
            Color.FromArgb( 44,  20,   8),
        },
    };

    public static Bitmap RenderLcd(Sm83Cpu cpu, int paletteIdx, int width, int height)
    {
        int w = Math.Max(160, width);
        int h = Math.Max(144, height);
        var pal = Palettes[Math.Clamp(paletteIdx, 0, Palettes.Length - 1)];

        using var native = new Bitmap(Sm83Cpu.LcdW, Sm83Cpu.LcdH, PixelFormat.Format32bppArgb);
        var data = native.LockBits(new Rectangle(0, 0, Sm83Cpu.LcdW, Sm83Cpu.LcdH), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        byte[] buf = new byte[Math.Abs(data.Stride) * Sm83Cpu.LcdH];
        for (int y = 0; y < Sm83Cpu.LcdH; y++)
        {
            int rowStart = y * data.Stride;
            int off = y * Sm83Cpu.LcdW;
            for (int x = 0; x < Sm83Cpu.LcdW; x++)
            {
                var c = pal[cpu.Lcd[off + x] & 3];
                int p = rowStart + x * 4;
                buf[p + 0] = c.B;
                buf[p + 1] = c.G;
                buf[p + 2] = c.R;
                buf[p + 3] = 255;
            }
        }
        Marshal.Copy(buf, 0, data.Scan0, buf.Length);
        native.UnlockBits(data);

        var scaled = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(scaled);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(native, 0, 0, w, h);

        float cellX = (float)w / Sm83Cpu.LcdW;
        float cellY = (float)h / Sm83Cpu.LcdH;
        if (cellX >= 3f && cellY >= 3f)
        {
            using var gridPen = new Pen(Color.FromArgb(24, 0, 0, 0), 1f);
            for (int x = 1; x < Sm83Cpu.LcdW; x += 2)
                g.DrawLine(gridPen, x * cellX, 0, x * cellX, h);
            for (int y = 1; y < Sm83Cpu.LcdH; y += 2)
                g.DrawLine(gridPen, 0, y * cellY, w, y * cellY);
        }
        return scaled;
    }
}
