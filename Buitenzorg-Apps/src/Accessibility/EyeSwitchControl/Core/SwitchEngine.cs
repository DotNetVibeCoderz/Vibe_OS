using System.Text;

namespace EyeSwitchControl;

internal static class SwitchEngine
{
    public static readonly string[][] ScanRows =
    [
        ["A", "E", "I", "O", "U", "SPC"],
        ["B", "C", "D", "F", "G", "H"],
        ["K", "L", "M", "N", "P", "R"],
        ["S", "T", "W", "Y", "DEL", "OK"],
    ];

    static readonly Dictionary<string, char> MorseMap = new()
    {
        [".-"] = 'A', ["-..."] = 'B', ["-.-."] = 'C', ["-.."] = 'D', ["."] = 'E',
        ["..-."] = 'F', ["--."] = 'G', ["...."] = 'H', [".."] = 'I', [".---"] = 'J',
        ["-.-"] = 'K', [".-.."] = 'L', ["--"] = 'M', ["-."] = 'N', ["---"] = 'O',
        [".--."] = 'P', ["--.-"] = 'Q', [".-."] = 'R', ["..."] = 'S', ["-"] = 'T',
        ["..-"] = 'U', ["...-"] = 'V', [".--"] = 'W', ["-..-"] = 'X', ["-.--"] = 'Y',
        ["--.."] = 'Z',
        ["-----"] = '0', [".----"] = '1', ["..---"] = '2', ["...--"] = '3', ["....-"] = '4',
        ["....."] = '5', ["-...."] = '6', ["--..."] = '7', ["---.."] = '8', ["----."] = '9',
    };

    static readonly string[] DictId =
    [
        "HALO", "TOLONG", "TERIMA", "KASIH", "MINUM", "MAKAN", "DOKTER", "KELUARGA",
        "BUITENZORG", "SAKIT", "BANTUAN", "SELAMAT", "PAGI", "MALAM", "SEHAT", "BACA"
    ];

    static readonly string[] DictEn =
    [
        "HELLO", "HELP", "THANK", "WATER", "FOOD", "DOCTOR", "FAMILY",
        "BUITENZORG", "PAIN", "ASSIST", "GOOD", "MORNING", "NIGHT", "READY", "READ"
    ];

    public static string DecodeMorseMessage(string morse)
    {
        var sb = new StringBuilder();
        var words = morse.Trim().Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (int wi = 0; wi < words.Length; wi++)
        {
            if (wi > 0) sb.Append(' ');
            foreach (string token in words[wi].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
                sb.Append(MorseMap.TryGetValue(token, out char c) ? c : '?');
        }
        return sb.ToString();
    }

    public static string[] PredictWords(string buffer, bool en)
    {
        string last = buffer.TrimEnd().Split(' ').LastOrDefault()?.ToUpperInvariant() ?? "";
        var dict = en ? DictEn : DictId;
        var hits = dict.Where(w => last.Length == 0 || w.StartsWith(last, StringComparison.OrdinalIgnoreCase)).Take(3).ToArray();
        return hits.Length > 0 ? hits : dict.Take(3).ToArray();
    }

    public static string ClassifyHeadBlink(int headYawDeg, int blinkMs)
    {
        if (blinkMs >= 450) return "SELECT";
        if (headYawDeg <= -12) return "PREV";
        if (headYawDeg >= 12) return "NEXT";
        return "CENTER";
    }
}
