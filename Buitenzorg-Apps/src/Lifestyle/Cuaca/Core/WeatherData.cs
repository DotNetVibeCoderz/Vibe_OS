using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Cuaca.Core;

public enum WeatherKind { Sunny, Partly, Cloudy, Rain, Storm }

public sealed class DayForecast
{
    public int DayIndex { get; init; }
    public WeatherKind Kind { get; init; }
    public double LowC { get; init; }
    public double HighC { get; init; }
    public int RainPct { get; init; }
}

public sealed class CityWeather
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string RegionId { get; init; } = "";
    public string RegionEn { get; init; } = "";
    public WeatherKind Kind { get; init; }
    public double TempC { get; init; }
    public double FeelsC { get; init; }
    public int Humidity { get; init; }
    public int WindKmh { get; init; }
    public string WindDir { get; init; } = "NW";
    public int Uv { get; init; }
    public int PressureHpa { get; init; }
    public double[] HourlyC { get; init; } = Array.Empty<double>(); // 8 slots: 00,03,06,09,12,15,18,21
    public int[] HourlyRain { get; init; } = Array.Empty<int>();
    public DayForecast[] Daily { get; init; } = Array.Empty<DayForecast>();
    public string TipId { get; init; } = "";
    public string TipEn { get; init; } = "";

    public string Region => I18n.IsEn ? RegionEn : RegionId;
    public string Tip => I18n.IsEn ? TipEn : TipId;
}

public static class WeatherData
{
    public static readonly string[] HourLabels = { "00:00", "03:00", "06:00", "09:00", "12:00", "15:00", "18:00", "21:00" };
    public static readonly CityWeather[] Cities = BuildCities();

    public static CityWeather FindByCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        foreach (var c in Cities)
            if (string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase))
                return c;
        return null;
    }

    public static double DisplayTemp(double c, bool useF) => useF ? c * 9.0 / 5.0 + 32.0 : c;
    public static string FormatTemp(double c, bool useF) => $"{DisplayTemp(c, useF).ToString("0.0", CultureInfo.InvariantCulture)}°{(useF ? "F" : "C")}";
    public static string FormatTempInt(double c, bool useF) => $"{Math.Round(DisplayTemp(c, useF))}°";

    public static string ExportCsv(string path, CityWeather city, bool useF)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Cuaca Forecast Report - {city.Name}");
        sb.AppendLine($"Current,{city.Name},{FormatTemp(city.TempC, useF)},{city.Humidity}%,{city.WindKmh} km/h,UV {city.Uv},{city.PressureHpa} hPa");
        sb.AppendLine("Hour,Temp,RainPct");
        for (int i = 0; i < HourLabels.Length; i++)
            sb.AppendLine($"{HourLabels[i]},{DisplayTemp(city.HourlyC[i], useF).ToString("0.0", CultureInfo.InvariantCulture)},{city.HourlyRain[i]}");
        sb.AppendLine("Day,Low,High,RainPct,Condition");
        foreach (var d in city.Daily)
            sb.AppendLine($"{I18n.DayName(d.DayIndex)},{DisplayTemp(d.LowC, useF).ToString("0.0", CultureInfo.InvariantCulture)},{DisplayTemp(d.HighC, useF).ToString("0.0", CultureInfo.InvariantCulture)},{d.RainPct},{d.Kind}");
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    private static DayForecast D(int i, WeatherKind k, double lo, double hi, int r) =>
        new() { DayIndex = i, Kind = k, LowC = lo, HighC = hi, RainPct = r };

    private static CityWeather[] BuildCities() => new[]
    {
        new CityWeather
        {
            Code = "BGR", Name = "Bogor", RegionId = "Jawa Barat (Kota Hujan)", RegionEn = "West Java (Rain City)",
            Kind = WeatherKind.Rain, TempC = 25.4, FeelsC = 27.1, Humidity = 86, WindKmh = 14, WindDir = "SW", Uv = 4, PressureHpa = 1009,
            HourlyC    = new[] { 22.8, 22.1, 22.5, 25.8, 28.4, 25.4, 24.0, 23.2 },
            HourlyRain = new[] { 35, 25, 20, 30, 55, 85, 70, 45 },
            Daily = new[]
            {
                D(0, WeatherKind.Rain,   22, 29, 85), D(1, WeatherKind.Storm,  21, 28, 90),
                D(2, WeatherKind.Partly, 22, 30, 45), D(3, WeatherKind.Rain,   22, 28, 80),
                D(4, WeatherKind.Partly, 22, 30, 40), D(5, WeatherKind.Rain,   21, 28, 75),
                D(6, WeatherKind.Partly, 22, 29, 50),
            },
            TipId = "Siapkan payung sore hari — hujan orografis khas Gunung Salak & Gede.",
            TipEn = "Carry an umbrella this afternoon — classic Mount Salak rain showers expected.",
        },
        new CityWeather
        {
            Code = "JKT", Name = "Jakarta", RegionId = "DKI Jakarta", RegionEn = "Jakarta Capital",
            Kind = WeatherKind.Partly, TempC = 31.2, FeelsC = 34.6, Humidity = 72, WindKmh = 18, WindDir = "N", Uv = 8, PressureHpa = 1010,
            HourlyC    = new[] { 27.2, 26.5, 27.0, 30.1, 32.8, 31.2, 29.5, 28.3 },
            HourlyRain = new[] { 15, 10, 10, 15, 25, 40, 35, 20 },
            Daily = new[]
            {
                D(0, WeatherKind.Partly, 26, 33, 35), D(1, WeatherKind.Sunny,  27, 34, 15),
                D(2, WeatherKind.Rain,   26, 31, 65), D(3, WeatherKind.Partly, 26, 33, 30),
                D(4, WeatherKind.Sunny,  27, 34, 20), D(5, WeatherKind.Partly, 26, 33, 35),
                D(6, WeatherKind.Storm,  25, 31, 75),
            },
            TipId = "Indeks UV tinggi siang hari — gunakan pelindung matahari dan minum cukup air.",
            TipEn = "High midday UV index — stay hydrated and use sun protection outdoors.",
        },
        new CityWeather
        {
            Code = "BDG", Name = "Bandung", RegionId = "Jawa Barat (Dataran Tinggi)", RegionEn = "West Java Highlands",
            Kind = WeatherKind.Cloudy, TempC = 22.6, FeelsC = 22.8, Humidity = 78, WindKmh = 11, WindDir = "E", Uv = 5, PressureHpa = 1014,
            HourlyC    = new[] { 19.2, 18.4, 19.0, 22.4, 25.1, 22.6, 20.8, 19.8 },
            HourlyRain = new[] { 20, 15, 15, 20, 35, 55, 45, 25 },
            Daily = new[]
            {
                D(0, WeatherKind.Cloudy, 18, 25, 50), D(1, WeatherKind.Rain,   18, 24, 70),
                D(2, WeatherKind.Partly, 18, 26, 30), D(3, WeatherKind.Sunny,  17, 26, 15),
                D(4, WeatherKind.Partly, 18, 26, 35), D(5, WeatherKind.Rain,   18, 24, 65),
                D(6, WeatherKind.Cloudy, 18, 25, 40),
            },
            TipId = "Udara malam pegunungan sejuk 18°C — cocok untuk jaket tipis.",
            TipEn = "Crisp 18°C highland evening breeze — light jacket recommended.",
        },
        new CityWeather
        {
            Code = "YOG", Name = "Yogyakarta", RegionId = "DI Yogyakarta", RegionEn = "Special Region of Yogyakarta",
            Kind = WeatherKind.Sunny, TempC = 30.5, FeelsC = 32.8, Humidity = 66, WindKmh = 15, WindDir = "SE", Uv = 9, PressureHpa = 1011,
            HourlyC    = new[] { 25.4, 24.6, 25.2, 29.0, 32.4, 30.5, 28.0, 26.5 },
            HourlyRain = new[] { 10, 5, 5, 10, 15, 20, 15, 10 },
            Daily = new[]
            {
                D(0, WeatherKind.Sunny,  24, 32, 15), D(1, WeatherKind.Sunny,  24, 33, 10),
                D(2, WeatherKind.Partly, 25, 32, 25), D(3, WeatherKind.Partly, 24, 31, 35),
                D(4, WeatherKind.Sunny,  24, 33, 15), D(5, WeatherKind.Rain,   24, 30, 60),
                D(6, WeatherKind.Partly, 24, 32, 25),
            },
            TipId = "Langit cerah ideal untuk kunjungan Candi Prambanan & Malioboro sore.",
            TipEn = "Clear tropical skies — ideal afternoon light for Prambanan & heritage walks.",
        },
        new CityWeather
        {
            Code = "DPS", Name = "Denpasar", RegionId = "Bali", RegionEn = "Bali Island",
            Kind = WeatherKind.Sunny, TempC = 29.8, FeelsC = 32.0, Humidity = 70, WindKmh = 21, WindDir = "SE", Uv = 8, PressureHpa = 1011,
            HourlyC    = new[] { 26.2, 25.8, 26.1, 28.9, 31.4, 29.8, 28.2, 27.1 },
            HourlyRain = new[] { 10, 10, 10, 15, 20, 20, 15, 10 },
            Daily = new[]
            {
                D(0, WeatherKind.Sunny,  25, 31, 15), D(1, WeatherKind.Partly, 25, 31, 25),
                D(2, WeatherKind.Sunny,  26, 32, 10), D(3, WeatherKind.Sunny,  26, 32, 15),
                D(4, WeatherKind.Partly, 25, 31, 30), D(5, WeatherKind.Sunny,  25, 31, 15),
                D(6, WeatherKind.Partly, 25, 31, 25),
            },
            TipId = "Angin laut tenggara segar 21 km/jam — cuaca pantai sangat bersahabat.",
            TipEn = "Steady 21 km/h southeast trade breeze — superb coastal visibility.",
        },
        new CityWeather
        {
            Code = "TYO", Name = "Tokyo", RegionId = "Jepang (Musim Dingin)", RegionEn = "Japan (Winter)",
            Kind = WeatherKind.Sunny, TempC = 8.4, FeelsC = 6.2, Humidity = 44, WindKmh = 16, WindDir = "NW", Uv = 3, PressureHpa = 1022,
            HourlyC    = new[] { 4.2, 3.1, 3.8, 7.2, 10.6, 8.4, 6.5, 5.1 },
            HourlyRain = new[] { 5, 5, 5, 10, 10, 10, 5, 5 },
            Daily = new[]
            {
                D(0, WeatherKind.Sunny,  3, 11, 10), D(1, WeatherKind.Partly, 4, 12, 15),
                D(2, WeatherKind.Cloudy, 5, 10, 30), D(3, WeatherKind.Rain,   4, 9,  70),
                D(4, WeatherKind.Sunny,  2, 10, 10), D(5, WeatherKind.Sunny,  3, 11, 5),
                D(6, WeatherKind.Partly, 4, 12, 20),
            },
            TipId = "Langit musim dingin jernih & kering — pemandangan Gunung Fuji tampak jelas.",
            TipEn = "Crisp dry winter air — clear distant visibility toward Mount Fuji.",
        },
        new CityWeather
        {
            Code = "LON", Name = "London", RegionId = "Inggris Raya", RegionEn = "United Kingdom",
            Kind = WeatherKind.Cloudy, TempC = 6.8, FeelsC = 4.1, Humidity = 81, WindKmh = 22, WindDir = "W", Uv = 1, PressureHpa = 1004,
            HourlyC    = new[] { 5.1, 4.6, 4.9, 6.2, 8.0, 6.8, 5.9, 5.4 },
            HourlyRain = new[] { 40, 35, 30, 45, 55, 60, 50, 40 },
            Daily = new[]
            {
                D(0, WeatherKind.Cloudy, 4, 8,  55), D(1, WeatherKind.Rain,   5, 9,  75),
                D(2, WeatherKind.Cloudy, 3, 7,  40), D(3, WeatherKind.Partly, 2, 8,  25),
                D(4, WeatherKind.Rain,   4, 9,  70), D(5, WeatherKind.Cloudy, 4, 8,  45),
                D(6, WeatherKind.Partly, 3, 9,  30),
            },
            TipId = "Angin barat cukup kencang dengan gerimis berkala — kenakan mantel tahan air.",
            TipEn = "Brisk westerly breeze with intermittent drizzle — waterproof coat advised.",
        },
    };
}
