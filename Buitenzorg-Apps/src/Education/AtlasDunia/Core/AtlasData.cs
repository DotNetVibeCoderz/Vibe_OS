using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AtlasDunia.Core;

public sealed class PlaceInfo
{
    public string Code { get; init; } = "";
    public string CountryId { get; init; } = "";
    public string CountryEn { get; init; } = "";
    public string Capital { get; init; } = "";
    public string Region { get; init; } = "";
    public double Lat { get; init; }
    public double Lon { get; init; }
    public string Pop { get; init; } = "";
    public string Currency { get; init; } = "";
    public string Tz { get; init; } = "";
    public int FlagTop { get; init; }
    public int FlagMid { get; init; }
    public int FlagBot { get; init; }
    public string FactId { get; init; } = "";
    public string FactEn { get; init; } = "";

    public string Country => I18n.IsEn ? CountryEn : CountryId;
    public string Fact => I18n.IsEn ? FactEn : FactId;
}

public static class AtlasData
{
    public static readonly PlaceInfo[] Places = BuildPlaces();

    public static PlaceInfo FindByCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        foreach (var p in Places)
            if (string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase))
                return p;
        return null;
    }

    public static double HaversineKm(PlaceInfo a, PlaceInfo b)
    {
        if (a == null || b == null) return 0;
        const double R = 6371.0088;
        double dLat = Rad(b.Lat - a.Lat);
        double dLon = Rad(b.Lon - a.Lon);
        double la1 = Rad(a.Lat), la2 = Rad(b.Lat);
        double s1 = Math.Sin(dLat / 2.0), s2 = Math.Sin(dLon / 2.0);
        double h = s1 * s1 + Math.Cos(la1) * Math.Cos(la2) * s2 * s2;
        return 2.0 * R * Math.Asin(Math.Min(1.0, Math.Sqrt(h)));
    }

    public static double BearingDeg(PlaceInfo a, PlaceInfo b)
    {
        if (a == null || b == null || (Math.Abs(a.Lat - b.Lat) < 1e-6 && Math.Abs(a.Lon - b.Lon) < 1e-6)) return 0;
        double la1 = Rad(a.Lat), la2 = Rad(b.Lat), dLon = Rad(b.Lon - a.Lon);
        double y = Math.Sin(dLon) * Math.Cos(la2);
        double x = Math.Cos(la1) * Math.Sin(la2) - Math.Sin(la1) * Math.Cos(la2) * Math.Cos(dLon);
        return (Math.Atan2(y, x) * 180.0 / Math.PI + 360.0) % 360.0;
    }

    public static string CompassLabel(double deg)
    {
        string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        return dirs[(int)Math.Round(deg / 45.0) % 8];
    }

    public static string FormatFlightTime(double km)
    {
        if (km < 1) return "0h 00m";
        double hours = km / 840.0 + 0.4; // typical commercial cruise + climb/descent
        int h = (int)hours;
        int m = (int)Math.Round((hours - h) * 60);
        if (m == 60) { h++; m = 0; }
        return $"{h}h {m:D2}m";
    }

    private static double Rad(double d) => d * Math.PI / 180.0;

    public static string ExportCsv(string path, PlaceInfo origin)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Code,Country,Capital,Region,Lat,Lon,DistanceFromOriginKm");
        foreach (var p in Places)
        {
            double km = HaversineKm(origin, p);
            sb.Append(p.Code).Append(',')
              .Append(p.CountryEn).Append(',')
              .Append(p.Capital).Append(',')
              .Append(p.Region).Append(',')
              .Append(p.Lat.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
              .Append(p.Lon.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
              .AppendLine(km.ToString("0.0", CultureInfo.InvariantCulture));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    private static PlaceInfo P(string code, string id, string en, string cap, string reg, double lat, double lon,
        string pop, string cur, string tz, int f1, int f2, int f3, string fid, string fen) => new()
    {
        Code = code, CountryId = id, CountryEn = en, Capital = cap, Region = reg, Lat = lat, Lon = lon,
        Pop = pop, Currency = cur, Tz = tz, FlagTop = f1, FlagMid = f2, FlagBot = f3, FactId = fid, FactEn = fen,
    };

    private static PlaceInfo[] BuildPlaces() => new[]
    {
        // ASEAN & Nusantara
        P("ID", "Indonesia",       "Indonesia",      "Jakarta",       "ASEAN",  -6.21,  106.85, "281 Juta", "IDR (Rp)", "UTC+7..9", 0xDC2626, 0xDC2626, 0xF8FAFC, "Negara kepulauan terbesar (17.000+ pulau); Kebun Raya Bogor & Candi Borobudur.", "World's largest archipelago (17,000+ islands); Bogor Botanical Gardens & Borobudur."),
        P("SG", "Singapura",       "Singapore",      "Singapore",     "ASEAN",   1.35,  103.82, "6.0 Juta", "SGD (S$)", "UTC+8",    0xEF4444, 0xEF4444, 0xF8FAFC, "Pusat maritim & finansial Asia Tenggara dengan arsitektur Gardens by the Bay.", "Southeast Asian maritime & fintech hub renowned for Gardens by the Bay."),
        P("MY", "Malaysia",        "Malaysia",       "Kuala Lumpur",  "ASEAN",   3.14,  101.69, "34 Juta",  "MYR (RM)", "UTC+8",    0x1D4ED8, 0xEF4444, 0xF8FAFC, "Menara Kembar Petronas & keanekaragaman hayati hutan hujan Kalimantan.", "Home to the Petronas Twin Towers and ancient Bornean rainforests."),
        P("TH", "Thailand",        "Thailand",       "Bangkok",       "ASEAN",  13.76,  100.50, "71 Juta",  "THB",      "UTC+7",    0xDC2626, 0x1E3A8A, 0xDC2626, "Terkenal dengan kuil bersejarah Grand Palace dan kuliner tropis dunia.", "Renowned for the Grand Palace, ornate temples, and vibrant river markets."),
        P("VN", "Vietnam",         "Vietnam",        "Hanoi",         "ASEAN",  21.03,  105.85, "100 Juta", "VND",      "UTC+7",    0xDC2626, 0xFACC15, 0xDC2626, "Teluk Ha Long dengan ribuan pulau kapur dan sejarah ribuan tahun di Hanoi.", "Famous for Ha Long Bay limestone karsts and millennia-old Hanoi heritage."),
        P("PH", "Filipina",        "Philippines",    "Manila",        "ASEAN",  14.60,  120.98, "115 Juta", "PHP",      "UTC+8",    0x2563EB, 0xFACC15, 0xDC2626, "Kepulauan 7.641 pulau di Cincin Api Pasifik dengan terumbu karang kaya.", "Archipelago of 7,641 islands on the Pacific Ring of Fire with rich reefs."),
        // East & South Asia
        P("JP", "Jepang",          "Japan",          "Tokyo",         "Asia",   35.68,  139.65, "124 Juta", "JPY (¥)",  "UTC+9",    0xF8FAFC, 0xDC2626, 0xF8FAFC, "Gunung Fuji, kereta cepat Shinkansen, dan inovasi robotika & semikonduktor.", "Mount Fuji, Shinkansen bullet trains, and precision robotics & optics."),
        P("KR", "Korea Selatan",   "South Korea",    "Seoul",         "Asia",   37.57,  126.98, "51 Juta",  "KRW",      "UTC+9",    0xF8FAFC, 0x2563EB, 0xDC2626, "Istana Gyeongbokgung, aksara ilmiah Hangul, dan pusat teknologi semikonduktor.", "Gyeongbokgung Palace, Hangul script, and global semiconductor powerhouse."),
        P("CN", "Tiongkok",        "China",          "Beijing",       "Asia",   39.90,  116.41, "1.41 M",   "CNY",      "UTC+8",    0xDC2626, 0xFACC15, 0xDC2626, "Tembok Besar sepanjang 21.000 km, Jalur Sutra, dan jaringan rel cepat luas.", "21,000 km Great Wall, historic Silk Road, and vast high-speed rail network."),
        P("IN", "India",           "India",          "New Delhi",     "Asia",   28.61,   77.21, "1.43 M",   "INR",      "UTC+5:30", 0xF97316, 0xF8FAFC, 0x16A34A, "Taj Mahal di Agra, Pegunungan Himalaya, dan pelopor angka nol matematika.", "Taj Mahal in Agra, the Himalayas, and birthplace of the zero numeral system."),
        // Middle East & Africa
        P("SA", "Arab Saudi",      "Saudi Arabia",   "Riyadh",        "MENA",   24.71,   46.68, "36 Juta",  "SAR",      "UTC+3",    0x15803D, 0x15803D, 0xF8FAFC, "Rumah Dua Masjid Suci (Makkah & Madinah) dan gurun Rub' al Khali.", "Home to the Two Holy Mosques (Makkah & Madinah) and Al-Ula canyons."),
        P("AE", "Uni Emirat Arab", "UAE",            "Abu Dhabi",     "MENA",   24.45,   54.38, "10 Juta",  "AED",      "UTC+4",    0x16A34A, 0xF8FAFC, 0x0F172A, "Menara tertinggi Burj Khalifa, Masjid Agung Sheikh Zayed & hub penerbangan.", "Burj Khalifa, Sheikh Zayed Grand Mosque, and global aviation crossroads."),
        P("TR", "Turki",           "Turkey",         "Ankara",        "MENA",   39.93,   32.86, "85 Juta",  "TRY",      "UTC+3",    0xDC2626, 0xF8FAFC, 0xDC2626, "Jembatan antarbenua Asia-Eropa di Selat Bosporus, Hagia Sophia & Kapadokia.", "Transcontinental bridge across the Bosphorus, Hagia Sophia & Cappadocia."),
        P("EG", "Mesir",           "Egypt",          "Cairo",         "MENA",   30.04,   31.24, "112 Juta", "EGP",      "UTC+2",    0xDC2626, 0xF8FAFC, 0x0F172A, "Piramida Giza, Sungai Nil terpanjang, dan Terusan Suez yang strategis.", "Pyramids of Giza, the Nile River, and the strategic Suez Canal."),
        P("KE", "Kenya",           "Kenya",          "Nairobi",       "MENA",   -1.29,   36.82, "55 Juta",  "KES",      "UTC+3",    0x0F172A, 0xDC2626, 0x15803D, "Lembah Celah Besar Afrika Timur dan cagar satwa savana Maasai Mara.", "East African Great Rift Valley and the iconic Maasai Mara wildlife reserve."),
        P("ZA", "Afrika Selatan",  "South Africa",   "Pretoria",      "MENA",  -25.75,   28.19, "60 Juta",  "ZAR",      "UTC+2",    0x15803D, 0xFACC15, 0x1D4ED8, "Tanjung Harapan pertemuan Samudra Atlantik & Hindia, Gunung Meja Cape Town.", "Cape of Good Hope meeting two oceans and Table Mountain over Cape Town."),
        // Europe
        P("GB", "Inggris Raya",    "United Kingdom", "London",        "Europe", 51.51,   -0.13, "68 Juta",  "GBP (£)",  "UTC+0",    0x1E3A8A, 0xF8FAFC, 0xDC2626, "Observatorium Greenwich (Meridian 0°), Sungai Thames, dan sejarah komputasi.", "Royal Observatory Greenwich (Prime Meridian 0°), Thames & computing heritage."),
        P("FR", "Prancis",         "France",         "Paris",         "Europe", 48.86,    2.35, "68 Juta",  "EUR (€)",  "UTC+1",    0x1D4ED8, 0xF8FAFC, 0xDC2626, "Menara Eiffel, Museum Louvre, dan penetapan Sistem Satuan Internasional (SI).", "Eiffel Tower, the Louvre, and historic home of the SI Metric System."),
        P("DE", "Jerman",          "Germany",        "Berlin",        "Europe", 52.52,   13.40, "84 Juta",  "EUR (€)",  "UTC+1",    0x0F172A, 0xDC2626, 0xFACC15, "Gerbang Brandenburg, pusat rekayasa presisi, optik, dan mesin industri.", "Brandenburg Gate and global center of precision engineering & optics."),
        P("NL", "Belanda",         "Netherlands",    "Amsterdam",     "Europe", 52.37,    4.90, "18 Juta",  "EUR (€)",  "UTC+1",    0xDC2626, 0xF8FAFC, 0x1D4ED8, "Teknik hidrolik tanggul laut kelas dunia, kanal bersejarah & litografi EUV.", "World-class coastal engineering, historic canals, and EUV chip lithography."),
        P("IT", "Italia",          "Italy",          "Rome",          "Europe", 41.90,   12.50, "59 Juta",  "EUR (€)",  "UTC+1",    0x16A34A, 0xF8FAFC, 0xDC2626, "Koloseum Romawi, situs Warisan Dunia UNESCO terbanyak, dan seni Renaisans.", "Roman Colosseum, most UNESCO World Heritage sites, and Renaissance art."),
        // Americas
        P("US", "Amerika Serikat", "United States",  "Washington DC", "America",38.91,  -77.04, "336 Juta", "USD ($)",  "UTC-5..8", 0x1D4ED8, 0xF8FAFC, 0xDC2626, "Grand Canyon, NASA Kennedy Space Center, dan inovasi internet modern.", "Grand Canyon, NASA spaceflight heritage, and modern computing hubs."),
        P("CA", "Kanada",          "Canada",         "Ottawa",        "America",45.42,  -75.70, "41 Juta",  "CAD",      "UTC-5..8", 0xDC2626, 0xF8FAFC, 0xDC2626, "Garis pantai terpanjang di dunia, Pegunungan Rocky, dan danau glasial luas.", "World's longest coastline, Rocky Mountains, and vast glacial freshwater lakes."),
        P("MX", "Meksiko",         "Mexico",         "Mexico City",   "America",19.43,  -99.13, "129 Juta", "MXN",      "UTC-6",    0x15803D, 0xF8FAFC, 0xDC2626, "Piramida Chichen Itza & Teotihuacan serta warisan peradaban Maya-Aztek.", "Chichen Itza & Teotihuacan pyramids and rich Mesoamerican biodiversity."),
        P("BR", "Brasil",          "Brazil",         "Brasilia",      "America",-15.79, -47.88, "216 Juta", "BRL",      "UTC-3",    0x16A34A, 0xFACC15, 0x1D4ED8, "Hutan Hujan Amazon paru-paru dunia, Sungai Amazon, dan Patung Kristus Rio.", "Amazon Rainforest, mighty Amazon River basin, and modernist Brasilia."),
        P("AR", "Argentina",       "Argentina",      "Buenos Aires",  "America",-34.60, -58.38, "46 Juta",  "ARS",      "UTC-3",    0x38BDF8, 0xF8FAFC, 0x38BDF8, "Gletser Patagonia, Pegunungan Andes puncak Aconcagua, dan Air Terjun Iguazu.", "Patagonian glaciers, Mount Aconcagua in the Andes, and Iguazu Falls."),
        // Oceania
        P("AU", "Australia",       "Australia",      "Canberra",      "Oceania",-35.28, 149.13, "27 Juta",  "AUD",      "UTC+10",   0x1E3A8A, 0xDC2626, 0xF8FAFC, "Great Barrier Reef terumbu karang terbesar, Uluru, dan Gedung Opera Sydney.", "Great Barrier Reef, red monolith Uluru, and Sydney Opera House."),
        P("NZ", "Selandia Baru",   "New Zealand",    "Wellington",    "Oceania",-41.29, 174.78, "5.2 Juta", "NZD",      "UTC+12",   0x1E3A8A, 0xDC2626, 0xF8FAFC, "Fyord Milford Sound, gletser Pegunungan Alpen Selatan, dan budaya Maori.", "Milford Sound fjords, Southern Alps glaciers, and rich Maori heritage."),
    };
}
