using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using SD = System.Drawing;

namespace PikselKarya.Core;

public enum PixelTool { Pen, Eraser, Fill, Picker }
public enum SpritePreset { Robot, Kujang, Phoenix }

public sealed class PixelCanvasModel
{
    public const int GridSize = 16;
    public const int FrameCount = 4;

    // 16-color Nusantara Retro Palette (index 0 = transparent -1, indices 0..15 stored as palette index+1, 0 = empty)
    public static readonly int[] Palette =
    {
        0x0F172A, 0xF8FAFC, 0x10B981, 0x06B6D4,
        0x3B82F6, 0x6366F1, 0xF59E0B, 0xFDE047,
        0xF97316, 0xEF4444, 0xEC4899, 0xA855F7,
        0x22C55E, 0x92400E, 0x94A3B8, 0x334155
    };

    // 0 = transparent, 1..16 = Palette[val - 1]
    public readonly byte[][,] Frames = new byte[FrameCount][,];
    public int ActiveFrame = 0;
    public int SelectedColor = 3; // 1-based (index 2 = Emerald)
    public PixelTool Tool = PixelTool.Pen;
    public SpritePreset Preset = SpritePreset.Robot;
    public bool MirrorX = false;
    public bool ShowGrid = true;
    public bool OnionSkin = true;
    public bool Playing = false;
    public int PreviewFrame = 0;

    readonly Stack<(int Frame, byte[,] Snapshot)> _undo = new();

    public PixelCanvasModel(SpritePreset preset = SpritePreset.Robot)
    {
        for (int f = 0; f < FrameCount; f++) Frames[f] = new byte[GridSize, GridSize];
        LoadPreset(preset);
    }

    public byte[,] Current => Frames[ActiveFrame];

    public void PushUndo()
    {
        var copy = (byte[,])Current.Clone();
        _undo.Push((ActiveFrame, copy));
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        var (f, snap) = _undo.Pop();
        Frames[f] = snap;
        ActiveFrame = f;
        return true;
    }

    public void ClearActive()
    {
        PushUndo();
        Array.Clear(Current, 0, Current.Length);
    }

    public int CountFilledPixels(int frame)
    {
        int n = 0;
        var g = Frames[frame];
        for (int y = 0; y < GridSize; y++)
            for (int x = 0; x < GridSize; x++)
                if (g[y, x] != 0) n++;
        return n;
    }

    public void ApplyTool(int x, int y, bool recordUndo = true)
    {
        if (x < 0 || x >= GridSize || y < 0 || y >= GridSize) return;
        if (Tool == PixelTool.Picker)
        {
            byte v = Current[y, x];
            if (v > 0) SelectedColor = v;
            return;
        }
        if (recordUndo) PushUndo();
        if (Tool == PixelTool.Pen)
        {
            Current[y, x] = (byte)SelectedColor;
            if (MirrorX) Current[y, GridSize - 1 - x] = (byte)SelectedColor;
        }
        else if (Tool == PixelTool.Eraser)
        {
            Current[y, x] = 0;
            if (MirrorX) Current[y, GridSize - 1 - x] = 0;
        }
        else if (Tool == PixelTool.Fill)
        {
            FloodFill(x, y, (byte)SelectedColor);
        }
    }

    public void FloodFill(int sx, int sy, byte replacement)
    {
        var g = Current;
        byte target = g[sy, sx];
        if (target == replacement) return;
        var q = new Queue<(int x, int y)>();
        q.Enqueue((sx, sy));
        while (q.Count > 0)
        {
            var (x, y) = q.Dequeue();
            if (x < 0 || x >= GridSize || y < 0 || y >= GridSize) continue;
            if (g[y, x] != target) continue;
            g[y, x] = replacement;
            q.Enqueue((x + 1, y)); q.Enqueue((x - 1, y));
            q.Enqueue((x, y + 1)); q.Enqueue((x, y - 1));
        }
    }

    static byte CharToIdx(char ch) => ch switch
    {
        '.' => 0,
        '0' => 1, '1' => 2, '2' => 3, '3' => 4,
        '4' => 5, '5' => 6, '6' => 7, '7' => 8,
        '8' => 9, '9' => 10, 'A' => 11, 'B' => 12,
        'C' => 13, 'D' => 14, 'E' => 15, 'F' => 16,
        _ => 0
    };

    static char IdxToChar(byte v) => v == 0 ? '.' : "0123456789ABCDEF"[Math.Clamp(v - 1, 0, 15)];

    void Stamp(int frame, string[] rows)
    {
        var g = Frames[frame];
        Array.Clear(g, 0, g.Length);
        for (int y = 0; y < GridSize && y < rows.Length; y++)
            for (int x = 0; x < GridSize && x < rows[y].Length; x++)
                g[y, x] = CharToIdx(rows[y][x]);
    }

    public void LoadPreset(SpritePreset preset)
    {
        Preset = preset;
        _undo.Clear();
        ActiveFrame = 0;
        PreviewFrame = 0;

        if (preset == SpritePreset.Robot)
        {
            SelectedColor = 3; // Emerald
            string[] baseBot =
            {
                ".......66.......",
                ".......77.......",
                ".......EE.......",
                "....22222222....",
                "...2233333322...",
                "...2307337032...",
                "...2301331032...",
                "...2233333322...",
                "....22F22F22....",
                "..6.22266222.6..",
                "..622267762226..",
                "....22266222....",
                "....22222222....",
                ".....FF..FF.....",
                ".....88..88.....",
                "......7..7......",
            };
            for (int f = 0; f < 4; f++)
            {
                var r = (string[])baseBot.Clone();
                if (f == 1) { r[0] = "......6776......"; r[14] = ".....98..89....."; r[15] = ".....77..77....."; }
                if (f == 2) { r[5] = "...2300330032..."; r[6] = "...2333333332..."; r[15] = "......8..8......"; }
                if (f == 3) { r[0] = ".......77......."; r[9] = ".6..22266222..6."; r[14] = ".....89..98....."; }
                Stamp(f, r);
            }
        }
        else if (preset == SpritePreset.Kujang)
        {
            SelectedColor = 7; // Gold
            string[] baseBlade =
            {
                "...........77...",
                "..........766...",
                ".........766....",
                "........7667....",
                ".......76637....",
                "......766336....",
                ".....766336.....",
                ".....76666......",
                "......6666......",
                "......6D6.......",
                ".....DDD........",
                "....DD6D........",
                "...DDD..........",
                "..66D...........",
                "..76............",
                "................",
            };
            for (int f = 0; f < 4; f++)
            {
                var r = (string[])baseBlade.Clone();
                if (f == 0) { r[2] = "....1....766...."; r[11] = "....DD6D...3...."; }
                if (f == 1) { r[1] = "...1......766..."; r[7] = ".....76666..1..."; }
                if (f == 2) { r[4] = "...3...76637...."; r[13] = "..66D.....7....."; }
                if (f == 3) { r[3] = ".....1..7667...."; r[10] = ".....DDD...1...."; }
                Stamp(f, r);
            }
        }
        else
        {
            SelectedColor = 10; // Crimson
            string[] wingUp =
            {
                "..7..........7..",
                ".897........798.",
                ".9987..77..7899.",
                "..998766667899..",
                "...9986776899...",
                "....99601699....",
                ".....966669.....",
                ".....897798.....",
                "......8998......",
                "......7887......",
                ".....7.66.7.....",
                "....7..77..7....",
                ".......88.......",
                "......8778......",
                ".....7....7.....",
                "................",
            };
            string[] wingMid =
            {
                "................",
                ".......77.......",
                "......6666......",
                ".78999677699987.",
                "7899886016889987",
                ".78998666689987.",
                "...8999779998...",
                ".....899998.....",
                "......8998......",
                "......7887......",
                ".....7.66.7.....",
                ".......77.......",
                "......8778......",
                ".....7....7.....",
                "................",
                "................",
            };
            Stamp(0, wingUp);
            Stamp(1, wingMid);
            Stamp(2, wingUp);
            Stamp(3, wingMid);
        }
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "PikselKarya");
    }

    public string SavePxl(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "SPRITE.PXL");
        var sb = new StringBuilder();
        sb.AppendLine("PIKSELKARYA_V1");
        for (int f = 0; f < FrameCount; f++)
        {
            sb.AppendLine($"FRAME {f}");
            for (int y = 0; y < GridSize; y++)
            {
                var row = new char[GridSize];
                for (int x = 0; x < GridSize; x++) row[x] = IdxToChar(Frames[f][y, x]);
                sb.AppendLine(new string(row));
            }
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static PixelCanvasModel LoadPxl(string path)
    {
        var m = new PixelCanvasModel();
        if (!File.Exists(path)) return m;
        int f = -1, y = 0;
        foreach (string line in File.ReadAllLines(path))
        {
            if (line.StartsWith("FRAME ") && int.TryParse(line.Substring(6), out int fi))
            {
                f = fi; y = 0; continue;
            }
            if (f >= 0 && f < FrameCount && y < GridSize && line.Length >= GridSize)
            {
                for (int x = 0; x < GridSize; x++) m.Frames[f][y, x] = CharToIdx(line[x]);
                y++;
            }
        }
        return m;
    }

    /// <summary>
    /// Exports a crisp 8x upscaled 4-frame horizontal sprite sheet PNG (512x128).
    /// </summary>
    public string ExportPngSheet(string dir, int scale = 8)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "SPRITESHEET.PNG");
        int fw = GridSize * scale;
        using var bmp = new SD.Bitmap(fw * FrameCount, fw);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(SD.Color.Transparent);
            for (int f = 0; f < FrameCount; f++)
            {
                var grid = Frames[f];
                for (int y = 0; y < GridSize; y++)
                {
                    for (int x = 0; x < GridSize; x++)
                    {
                        byte v = grid[y, x];
                        if (v == 0) continue;
                        int rgb = Palette[v - 1];
                        using var br = new SolidBrush(SD.Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF));
                        g.FillRectangle(br, f * fw + x * scale, y * scale, scale, scale);
                    }
                }
            }
        }
        bmp.Save(path, ImageFormat.Png);
        return path;
    }
}
