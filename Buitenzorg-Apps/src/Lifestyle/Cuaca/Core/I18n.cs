namespace Cuaca.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "Cuaca";
    public static string Subtitle => T("Prakiraan Atmosferik Nusantara & Dunia", "Nusantara & Global Atmospheric Forecast");
    public static string ExportCsv => T("Ekspor CSV", "Export CSV");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string CitiesSec => T("KOTA PEMANTAUAN", "MONITORED CITIES");
    public static string HourlySec => T("KURVA SUHU 24 JAM & PELUANG HUJAN (SKIA)", "24-HOUR TEMPERATURE CURVE & RAIN CHANCE (SKIA)");
    public static string DailySec => T("PRAKIRAAN 7 HARI KE DEPAN", "7-DAY FORECAST");
    public static string FeelsLike => T("Terasa seperti", "Feels like");
    public static string Humidity => T("Kelembapan", "Humidity");
    public static string Wind => T("Angin", "Wind");
    public static string UvIndex => T("Indeks UV", "UV Index");
    public static string Pressure => T("Tekanan", "Pressure");
    public static string ExportedToast => T("Laporan cuaca diekspor ke ", "Weather report exported to ");
    public static string FooterNote => T("Model klimatologi lokal Buitenzorg · Klik kota atau ubah satuan C / F", "Buitenzorg local climatology model · Click any city or toggle C / F");

    public static string CondName(WeatherKind k) => k switch
    {
        WeatherKind.Sunny   => T("Cerah", "Clear & Sunny"),
        WeatherKind.Partly  => T("Cerah Berawan", "Partly Cloudy"),
        WeatherKind.Rain    => T("Hujan Tropis", "Tropical Rain"),
        WeatherKind.Storm   => T("Hujan Petir", "Thunderstorm"),
        WeatherKind.Cloudy  => T("Berawan Sejuk", "Cool Overcast"),
        _                   => k.ToString(),
    };

    public static string DayName(int idx) => (idx % 7) switch
    {
        0 => T("Sen", "Mon"),
        1 => T("Sel", "Tue"),
        2 => T("Rab", "Wed"),
        3 => T("Kam", "Thu"),
        4 => T("Jum", "Fri"),
        5 => T("Sab", "Sat"),
        _ => T("Min", "Sun"),
    };
}
