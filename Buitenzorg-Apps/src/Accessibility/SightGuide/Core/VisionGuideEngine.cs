using System.Text;

namespace SightGuide;

internal sealed record SceneSample(
    string Id,
    string NameId,
    string NameEn,
    string NarrationId,
    string NarrationEn,
    string OcrText,
    string HazardId,
    string HazardEn,
    int AccentHex);

internal sealed record BanknoteSpec(
    string Code,
    string LabelId,
    string LabelEn,
    int ColorHex,
    int R, int G, int B,
    double BeaconHz);

internal static class VisionGuideEngine
{
    public static readonly SceneSample[] Scenes =
    [
        new("SC1", "Meja Kerja & Cangkir", "Desk & Hot Mug",
            "Di depan Anda pada jarak 50 cm ada laptop terbuka di tengah meja dan cangkir kopi hangat di sisi kanan (arah jam 2).",
            "50 cm ahead is an open laptop centered on the desk with a warm coffee mug at your 2 o'clock right.",
            "BUITENZORG OS - CATATAN RAPAT 09:00",
            "Perhatian: Cangkir berisi air panas di kanan.",
            "Caution: Hot beverage mug on your right.", 0x10B981),
        new("SC2", "Penyeberangan Zebra Cross", "Crosswalk Intersection",
            "Jalur pemandu kuning lurus 3 meter ke depan menuju zebra cross. Lampu pejalan kaki saat ini HIJAU, kendaraan berhenti.",
            "Yellow tactile paving leads 3 meters straight to a crosswalk. Pedestrian signal is GREEN, traffic stopped.",
            "ZEBRA CROSS - LAMPU HIJAU 18 DETIK",
            "Aman menyeberang lurus, perhatikan trotoar 10 cm di seberang.",
            "Safe to cross straight, 10 cm curb ahead on far side.", 0x38BDF8),
        new("SC3", "Botol Obat & Dosis", "Medicine Label & Dose",
            "Botol plastik putih bertutup biru. Label cetak terbaca: Paracetamol 500 mg, minum 1 tablet sesudah makan, 3 kali sehari.",
            "White medicine bottle with blue cap. Printed label reads: Paracetamol 500 mg, take 1 tablet after meals, 3x daily.",
            "PARACETAMOL 500 MG | 3x1 SESUDAH MAKAN | EXP 11/2028",
            "Kedaluwarsa masih aman hingga November 2028.",
            "Expiry date is valid through November 2028.", 0xF59E0B),
        new("SC4", "Struk Kasir & Kembalian", "Checkout Receipt",
            "Struk kertas termal di atas meja kasir. Total belanja Rp 45.000, tunai Rp 50.000, uang kembalian Rp 5.000.",
            "Thermal receipt on counter. Total Rp 45,000, cash Rp 50,000, change due Rp 5,000.",
            "TOTAL RP 45.000 | TUNAI RP 50.000 | KEMBALI RP 5.000",
            "Pastikan menerima 1 lembar Rp 5.000 berwarna cokelat.",
            "Confirm receiving one brown Rp 5,000 banknote.", 0xA855F7),
    ];

    public static readonly BanknoteSpec[] Banknotes =
    [
        new("IDR100K", "Rp 100.000 (Merah)", "IDR 100,000 (Red)",    0xDC2626, 220, 38, 38, 880.0),
        new("IDR50K",  "Rp 50.000 (Biru)",   "IDR 50,000 (Blue)",    0x2563EB, 37, 99, 235, 740.0),
        new("IDR20K",  "Rp 20.000 (Hijau)",  "IDR 20,000 (Green)",   0x16A34A, 22, 163, 74, 622.25),
        new("IDR10K",  "Rp 10.000 (Ungu)",   "IDR 10,000 (Purple)",  0x7C3AED, 124, 58, 237, 523.25),
        new("USD20",   "$20 USD (Hijau Abu)","$20 USD (Sage Green)", 0x65A30D, 101, 163, 13, 698.46),
    ];

    public static BanknoteSpec IdentifyBanknoteByRgb(int r, int g, int b)
    {
        BanknoteSpec best = Banknotes[0];
        int bestDist = int.MaxValue;
        foreach (var note in Banknotes)
        {
            int dr = r - note.R, dg = g - note.G, db = b - note.B;
            int dist = dr * dr + dg * dg + db * db;
            if (dist < bestDist)
            {
                bestDist = dist;
                best = note;
            }
        }
        return best;
    }

    public static int MagnifiedFontPx(int zoom) => zoom switch
    {
        2 => 17,
        4 => 22,
        _ => 27
    };

    public static string BuildAudioLog(SceneSample s, BanknoteSpec note, int zoom, bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine(en ? "=== SIGHTGUIDE ACCESSIBILITY REPORT ===" : "=== LAPORAN AKSESIBILITAS SIGHTGUIDE ===");
        sb.AppendLine($"Scene: {(en ? s.NameEn : s.NameId)}  |  Magnifier: {zoom}x");
        sb.AppendLine($"Narration: {(en ? s.NarrationEn : s.NarrationId)}");
        sb.AppendLine($"OCR: {s.OcrText}");
        sb.AppendLine($"Safety: {(en ? s.HazardEn : s.HazardId)}");
        sb.AppendLine($"Currency Detected: {(en ? note.LabelEn : note.LabelId)}");
        return sb.ToString();
    }

    public static byte[] BuildAudioBeaconWav(double freqHz, int pulses = 2)
    {
        const int sr = 22050;
        double dur = 0.22 * Math.Clamp(pulses, 1, 5);
        int samples = (int)(sr * dur);
        int dataBytes = samples * 2;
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
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            double local = t % 0.22;
            double env = local < 0.14 ? Math.Sin(Math.PI * local / 0.14) : 0.0;
            double v = Math.Sin(2.0 * Math.PI * freqHz * t) * 0.45 * env;
            bw.Write((short)Math.Clamp(v * 32767.0, -32767.0, 32767.0));
        }
        return ms.ToArray();
    }
}
