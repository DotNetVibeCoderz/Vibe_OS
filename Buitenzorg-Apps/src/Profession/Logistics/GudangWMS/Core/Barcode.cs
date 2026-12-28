using Buitenzorg.Media;

namespace GudangWMS.Core;

public static class Barcode
{
    // Code 39 digits and start/stop. Each bit represents a wide bar or space.
    static readonly int[] Patterns = { 0x034, 0x121, 0x061, 0x160, 0x031, 0x130,
                                       0x070, 0x025, 0x124, 0x064, 0x094 };

    public static string Capture()
    {
        using var camera = new Camera();
        if (Camera.IsSimulated || !camera.Start()) return "";
        for (int retry = 0; retry < 12; retry++)
        {
            Thread.Sleep(70);
            if (!camera.ReadFrame(out int w, out int h, out var pixels, out _, out _)) continue;
            for (int y = h / 4; y < h * 3 / 4; y += 4)
            {
                string code = Decode(pixels, y * w, w);
                if (code.Length > 0) return code;
            }
        }
        return "";
    }

    public static string Decode(int[] pixels, int start, int width)
    {
        var runs = new List<int>();
        bool black = false;
        int length = 0;
        for (int i = start; i < start + width; i++)
        {
            int rgb = pixels[i];
            bool dark = ((rgb >> 16) & 255) + 2 * ((rgb >> 8) & 255) + (rgb & 255) < 512;
            if (dark != black)
            {
                runs.Add(length);
                length = 0;
                black = dark;
            }
            length++;
        }
        runs.Add(length);
        // Seven symbols of nine runs separated by narrow gaps, with white margins.
        for (int first = 1; first + 69 < runs.Count; first += 2)
        {
            string result = "";
            for (int symbol = 0; symbol < 7; symbol++)
            {
                int pos = first + symbol * 10;
                int total = 0, bits = 0;
                for (int j = 0; j < 9; j++) total += runs[pos + j];
                for (int j = 0; j < 9; j++)
                    bits = (bits << 1) | (runs[pos + j] * 8 > total ? 1 : 0);
                int value = Array.IndexOf(Patterns, bits);
                if (symbol == 0 || symbol == 6)
                {
                    if (value != 10 || runs[symbol == 0 ? first - 1 : pos + 9] * 3 < total) break;
                    if (symbol == 6) return result;
                }
                else if (value >= 0 && value < 10) result += (char)('0' + value);
                else break;
            }
        }
        return "";
    }
}
