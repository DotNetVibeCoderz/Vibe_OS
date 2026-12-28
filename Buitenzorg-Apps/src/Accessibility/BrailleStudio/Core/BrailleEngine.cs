using System.Text;

namespace BrailleStudio;

internal static class BrailleEngine
{
    // Dot bitmasks: bit0=dot1, bit1=dot2, bit2=dot3, bit3=dot4, bit4=dot5, bit5=dot6
    static readonly Dictionary<char, int> LetterMask = new()
    {
        ['a'] = 0b000001, ['b'] = 0b000011, ['c'] = 0b001001, ['d'] = 0b011001, ['e'] = 0b010001,
        ['f'] = 0b001011, ['g'] = 0b011011, ['h'] = 0b010011, ['i'] = 0b001010, ['j'] = 0b011010,
        ['k'] = 0b000101, ['l'] = 0b000111, ['m'] = 0b001101, ['n'] = 0b011101, ['o'] = 0b010101,
        ['p'] = 0b001111, ['q'] = 0b011111, ['r'] = 0b010111, ['s'] = 0b001110, ['t'] = 0b011110,
        ['u'] = 0b100101, ['v'] = 0b100111, ['w'] = 0b111010, ['x'] = 0b101101, ['y'] = 0b111101,
        ['z'] = 0b110101, [' '] = 0b000000, [','] = 0b000010, ['.'] = 0b110010, ['!'] = 0b010110,
        ['?'] = 0b100110, ['-'] = 0b100100,
    };

    public const int NumberIndicatorMask = 0b111100; // dots 3-4-5-6 -> ⠼ (# in BRF)

    static readonly Dictionary<int, char> MaskToLetter = new()
    {
        [0b000001] = 'a', [0b000011] = 'b', [0b001001] = 'c', [0b011001] = 'd', [0b010001] = 'e',
        [0b001011] = 'f', [0b011011] = 'g', [0b010011] = 'h', [0b001010] = 'i', [0b011010] = 'j',
        [0b000101] = 'k', [0b000111] = 'l', [0b001101] = 'm', [0b011101] = 'n', [0b010101] = 'o',
        [0b001111] = 'p', [0b011111] = 'q', [0b010111] = 'r', [0b001110] = 's', [0b011110] = 't',
        [0b100101] = 'u', [0b100111] = 'v', [0b111010] = 'w', [0b101101] = 'x', [0b111101] = 'y',
        [0b110101] = 'z', [0b000000] = ' ', [0b000010] = ',', [0b110010] = '.', [0b010110] = '!',
        [0b100110] = '?', [0b100100] = '-',
    };

    static readonly Dictionary<int, char> MaskToBrf = new()
    {
        [0b000000] = ' ', [0b000001] = 'A', [0b000011] = 'B', [0b001001] = 'C', [0b011001] = 'D',
        [0b010001] = 'E', [0b001011] = 'F', [0b011011] = 'G', [0b010011] = 'H', [0b001010] = 'I',
        [0b011010] = 'J', [0b000101] = 'K', [0b000111] = 'L', [0b001101] = 'M', [0b011101] = 'N',
        [0b010101] = 'O', [0b001111] = 'P', [0b011111] = 'Q', [0b010111] = 'R', [0b001110] = 'S',
        [0b011110] = 'T', [0b100101] = 'U', [0b100111] = 'V', [0b111010] = 'W', [0b101101] = 'X',
        [0b111101] = 'Y', [0b110101] = 'Z', [0b111100] = '#', [0b000010] = '1', [0b110010] = '4',
        [0b010110] = '6', [0b100110] = '8', [0b100100] = '-',
    };

    public static List<(char Src, int Mask)> EncodeToCells(string latin)
    {
        var cells = new List<(char, int)>();
        bool numMode = false;
        foreach (char raw in latin.ToLowerInvariant())
        {
            if (raw >= '0' && raw <= '9')
            {
                if (!numMode)
                {
                    cells.Add(('#', NumberIndicatorMask));
                    numMode = true;
                }
                char mapped = raw == '0' ? 'j' : (char)('a' + (raw - '1'));
                cells.Add((raw, LetterMask[mapped]));
            }
            else
            {
                numMode = false;
                if (LetterMask.TryGetValue(raw, out int m))
                    cells.Add((raw, m));
            }
        }
        return cells;
    }

    public static string ToUnicodeBraille(string latin)
    {
        var sb = new StringBuilder();
        foreach (var (_, mask) in EncodeToCells(latin))
            sb.Append((char)(0x2800 + mask));
        return sb.ToString();
    }

    public static string FromUnicodeBraille(string braille)
    {
        var sb = new StringBuilder();
        bool numMode = false;
        foreach (char ch in braille)
        {
            if (ch < 0x2800 || ch > 0x283F) continue;
            int mask = ch - 0x2800;
            if (mask == NumberIndicatorMask) { numMode = true; continue; }
            if (mask == 0) { numMode = false; sb.Append(' '); continue; }
            if (MaskToLetter.TryGetValue(mask, out char c))
            {
                if (numMode && c >= 'a' && c <= 'j')
                    sb.Append(c == 'j' ? '0' : (char)('1' + (c - 'a')));
                else
                {
                    numMode = false;
                    sb.Append(c);
                }
            }
        }
        return sb.ToString();
    }

    public static string ToBrfAscii(string latin)
    {
        var sb = new StringBuilder();
        int col = 0;
        foreach (var (_, mask) in EncodeToCells(latin))
        {
            sb.Append(MaskToBrf.TryGetValue(mask, out char b) ? b : ' ');
            col++;
            if (col >= 40) { sb.Append("\r\n"); col = 0; }
        }
        return sb.ToString();
    }

    public static char DecodePerkinsMask(int mask)
        => MaskToLetter.TryGetValue(mask & 0x3F, out char c) ? c : '?';

    public static string DescribeDots(int mask)
    {
        var dots = new List<string>();
        for (int d = 0; d < 6; d++)
            if ((mask & (1 << d)) != 0) dots.Add((d + 1).ToString());
        return dots.Count == 0 ? "0" : string.Join("-", dots);
    }
}
