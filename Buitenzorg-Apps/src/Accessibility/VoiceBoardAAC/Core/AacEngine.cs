using System.Text;
using SqlPilot;

namespace VoiceBoardAAC;

internal sealed record AacTile(
    string Code,
    string LabelId,
    string LabelEn,
    string Role,     // SUBJ, VERB, NEED, FEEL, SOS
    int TileHex,
    int InkHex,
    double CueHz);

internal sealed record AacProfile(string Key, string NameId, string NameEn, AacTile[] Tiles);

internal static class AacEngine
{
    // Fitzgerald Key accessible color coding (high contrast)
    const int ColSubj = 0xEAB308, InkDark = 0x0B1412;
    const int ColVerb = 0x10B981, InkLight = 0xF8FAFC;
    const int ColNeed = 0xEA580C;
    const int ColSoc  = 0x2563EB;
    const int ColSos  = 0xDC2626;

    public static readonly AacProfile[] Profiles =
    [
        new("HOME", "Rumah", "Home",
        [
            new("H1", "Saya", "I / Me", "SUBJ", ColSubj, InkDark, 440),
            new("H2", "Ingin", "Want", "VERB", ColVerb, InkDark, 494),
            new("H3", "Air Minum", "Water", "NEED", ColNeed, InkLight, 523),
            new("H4", "Makan", "Eat Food", "NEED", ColNeed, InkLight, 554),
            new("H5", "Toilet", "Restroom", "NEED", ColNeed, InkLight, 587),
            new("H6", "Istirahat", "Rest", "VERB", ColVerb, InkDark, 622),
            new("H7", "Terima Kasih", "Thank You", "SOC", ColSoc, InkLight, 659),
            new("H8", "Ya / Setuju", "Yes / OK", "SOC", ColSoc, InkLight, 698),
            new("H9", "Tolong!", "Help Me!", "SOS", ColSos, InkLight, 880),
        ]),
        new("MED", "Medis", "Medical",
        [
            new("M1", "Saya", "I Feel", "SUBJ", ColSubj, InkDark, 440),
            new("M2", "Sakit", "Pain", "SOS", ColSos, InkLight, 880),
            new("M3", "Pusing", "Dizzy", "NEED", ColNeed, InkLight, 587),
            new("M4", "Sesak Napas", "Hard Breath", "SOS", ColSos, InkLight, 932),
            new("M5", "Obat", "Medicine", "NEED", ColNeed, InkLight, 523),
            new("M6", "Panggil Dokter", "Call Doctor", "VERB", ColVerb, InkDark, 659),
            new("M7", "Dingin", "Cold", "SOC", ColSoc, InkLight, 494),
            new("M8", "Lebih Baik", "Feeling Better", "SOC", ColSoc, InkLight, 698),
            new("M9", "Darurat!", "Emergency!", "SOS", ColSos, InkLight, 988),
        ]),
        new("SCH", "Sekolah", "School",
        [
            new("S1", "Saya", "I / Me", "SUBJ", ColSubj, InkDark, 440),
            new("S2", "Mengerti", "Understand", "VERB", ColVerb, InkDark, 523),
            new("S3", "Ulangi", "Repeat Please", "VERB", ColVerb, InkDark, 587),
            new("S4", "Buku", "Book", "NEED", ColNeed, InkLight, 494),
            new("S5", "Tanya Guru", "Ask Teacher", "SOC", ColSoc, InkLight, 659),
            new("S6", "Selesai", "Finished", "VERB", ColVerb, InkDark, 698),
            new("S7", "Istirahat", "Break Time", "NEED", ColNeed, InkLight, 554),
            new("S8", "Halo Teman", "Hi Friend", "SOC", ColSoc, InkLight, 622),
            new("S9", "Butuh Bantu", "Need Help", "SOS", ColSos, InkLight, 880),
        ]),
        new("SOS", "Darurat", "Emergency",
        [
            new("E1", "TOLONG!", "HELP NOW!", "SOS", ColSos, InkLight, 988),
            new("E2", "Panggil Keluarga", "Call Family", "SOS", ColSos, InkLight, 880),
            new("E3", "Panggil Ambulans", "Call Ambulance", "SOS", ColSos, InkLight, 932),
            new("E4", "Saya Alergi", "I Have Allergy", "NEED", ColNeed, InkLight, 659),
            new("E5", "Butuh Air", "Need Water", "NEED", ColNeed, InkLight, 523),
            new("E6", "Tidak Bisa Bicara", "Non-Speaking", "SOC", ColSoc, InkLight, 587),
            new("E7", "Tunggu Sebentar", "Wait Please", "VERB", ColVerb, InkDark, 494),
            new("E8", "Sudah Aman", "I Am Safe", "VERB", ColVerb, InkDark, 698),
            new("E9", "Alamat Rumah", "Home Address", "SUBJ", ColSubj, InkDark, 440),
        ]),
    ];

    public static string WriteProfilesSqlite(string dir)
    {
        Directory.CreateDirectory(dir);
        string dbPath = Path.Combine(dir, "VOICEAAC.DB");
        var tbl = new Sqlite3File.TableDef
        {
            Name = "aac_phrases",
            CreateSql = "CREATE TABLE aac_phrases(id INTEGER PRIMARY KEY, profile TEXT, code TEXT, label_id TEXT, label_en TEXT, role TEXT)"
        };
        long rowId = 1;
        foreach (var prof in Profiles)
            foreach (var tile in prof.Tiles)
                tbl.Rows.Add((rowId++, [rowId - 1, prof.Key, tile.Code, tile.LabelId, tile.LabelEn, tile.Role]));
        Sqlite3File.Write(dbPath, [tbl]);
        return dbPath;
    }

    public static string JoinSentence(IReadOnlyList<AacTile> seq, bool en)
        => seq.Count == 0
            ? (en ? "Tap any color-coded tile or use Switch Scan..." : "Ketuk ubin berwarna atau gunakan Switch Scan...")
            : string.Join(" ", seq.Select(t => en ? t.LabelEn : t.LabelId)) + ".";

    public static byte[] BuildSpeechCueWav(IReadOnlyList<AacTile> seq)
    {
        const int sr = 22050;
        var tones = seq.Count > 0 ? seq.Select(t => t.CueHz).ToArray() : [523.25, 659.25];
        int noteSamples = (int)(sr * 0.22);
        int totalSamples = noteSamples * tones.Length;
        int dataBytes = totalSamples * 2;
        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms, Encoding.ASCII, true);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16); bw.Write((short)1); bw.Write((short)1);
        bw.Write(sr); bw.Write(sr * 2); bw.Write((short)2); bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        for (int n = 0; n < tones.Length; n++)
        {
            double f = tones[n];
            for (int i = 0; i < noteSamples; i++)
            {
                double t = i / (double)sr;
                double env = Math.Sin(Math.PI * i / noteSamples);
                double v = Math.Sin(2.0 * Math.PI * f * t) * 0.42 * env;
                bw.Write((short)Math.Clamp(v * 32767.0, -32767.0, 32767.0));
            }
        }
        return ms.ToArray();
    }
}
