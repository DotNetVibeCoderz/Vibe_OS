namespace AtlasDunia.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "AtlasDunia";
    public static string Subtitle => T("Atlas Kartografi Dunia, Nusantara & Kuis Geografi", "World & Nusantara Cartographic Atlas & Geography Quiz");
    public static string TabMap => T("Peta & Geodesik", "Map & Geodesic");
    public static string TabQuiz => T("Kuis Geografi", "Geography Quiz");
    public static string ExportCsv => T("Ekspor CSV", "Export CSV");
    public static string SetOrigin => T("Jadikan Asal", "Set Origin");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string FilterAll => T("Semua", "All");
    public static string GeodesicSec => T("RUTE GEODESIK (HAVERSINE)", "GEODESIC ROUTE (HAVERSINE)");
    public static string DistanceLbl => T("Jarak Busur Besar", "Great-Circle Distance");
    public static string FlightLbl => T("Estimasi Terbang", "Est. Jet Flight");
    public static string BearingLbl => T("Azimuth Arah", "Initial Bearing");
    public static string CapitalLbl => T("Ibu Kota", "Capital");
    public static string PopLbl => T("Populasi", "Population");
    public static string CurrencyLbl => T("Mata Uang", "Currency");
    public static string TzLbl => T("Zona Waktu", "Time Zone");
    public static string CoordsLbl => T("Koordinat", "Coordinates");
    public static string FactSec => T("FAKTA & MARKAH TANAH", "FACT & LANDMARK");
    public static string ClickHint => T("Klik pin kota pada peta atau daftar untuk menghitung jarak geodesik", "Click any city pin on the map or list to compute geodesic distance");

    public static string QuizTitle => T("KUIS IBU KOTA & GEOGRAFI DUNIA", "WORLD CAPITALS & GEOGRAPHY QUIZ");
    public static string QuizPrompt => T("Apa ibu kota dari negara berikut?", "What is the capital city of this country?");
    public static string NextQ => T("Soal Berikutnya ->", "Next Question ->");
    public static string CorrectMsg => T("Tepat sekali! Pengetahuan geografi Anda mantap.", "Spot on! Excellent geography knowledge.");
    public static string WrongMsg => T("Kurang tepat. Jawaban yang benar adalah: ", "Not quite. The correct capital is: ");
    public static string ScoreLbl => T("Skor", "Score");
    public static string StreakLbl => T("Beruntun", "Streak");
    public static string ExportedToast => T("Data atlas disimpan ke ", "Atlas data saved to ");

    public static string RegionName(string reg) => reg switch
    {
        "ASEAN"   => T("Asia Tenggara", "Southeast Asia"),
        "Asia"    => "Asia",
        "Europe"  => T("Eropa", "Europe"),
        "MENA"    => T("Timur Tengah & Afrika", "MENA & Africa"),
        "America" => T("Amerika", "Americas"),
        "Oceania" => T("Oseania", "Oceania"),
        _         => reg,
    };
}
