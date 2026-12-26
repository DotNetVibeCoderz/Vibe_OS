using System;
using System.Collections.Generic;

namespace Adwam.Core;

public enum Prayer { Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha, Jumuah }

public enum CalcMethod
{
    Kemenag,
    Mwl,
    UmmAlQura,
    Egyptian,
    Karachi,
    Singapore,
    Isna,
    Custom
}

public enum AsrMethod { Shafi, Hanafi }

public enum ColorThemeKind { Zamrud, EmasPasir, NilaMalam }

public enum MasjidShapeKind { Kubah, LengkungMadinah, Bintang }

public enum QiblaDialKind { Tetesan, Cincin, Bintang }

public sealed class DuaCategory
{
    public string Id = "";
    public string Label = "";
    public string LabelEn = "";
    public int Order;
    public readonly List<DuaEvent> Events = new List<DuaEvent>();
}

public sealed class DuaEvent
{
    public string Id = "";
    public string CategoryId = "";
    public string Label = "";
    public string LabelEn = "";
    public int Order;
    public bool Sequential;
    public readonly List<DuaItem> Duas = new List<DuaItem>();
}

public sealed class DuaSource
{
    public string Book = "";
    public string No = "";
}

public sealed class DuaItem
{
    public string Id = "";
    public string CategoryId = "";
    public string EventId = "";
    public int Order;
    public string Arabic = "";
    public string ArabicFull = "";
    public string TransId = "";
    public string TransEn = "";
    public string Transliteration = "";
    public int Count;
    public bool IsQuran;
    public string Kind = ""; // "" or "hadith"
    public string Grading = "";
    public string Virtue = "";
    public string Footnote = "";
    public string Reference = "";
    public string AudioFile = "";
    public double AudioStart;
    public double AudioEnd;
    public readonly List<(double Start, double End)> AudioSegments = new List<(double, double)>();
    public readonly List<DuaSource> Sources = new List<DuaSource>();
    public string NormalizedArabic = "";
    public string SearchBlob = "";
}

public sealed class FardDef
{
    public string Id = "";
    public string Prayer = "";
    public int Rakah;
}

public sealed class RawatibDef
{
    public string Id = "";
    public string Prayer = "";
    public string Position = ""; // BEFORE / AFTER
    public int Rakah;
    public string Tier = ""; // MUAKKADAH / GHAIRU_MUAKKADAH
    public bool HiddenWhenTravelling;
    public string VariantGroup = "";
    public string VariantLabel = "";
    public bool DefaultVariant;
}

public sealed class CityRecord
{
    public int Id;
    public string Name = "";
    public string Ascii = "";
    public string Country = "";
    public string Admin1 = "";
    public double Latitude;
    public double Longitude;
    public string Timezone = "Asia/Jakarta";
    public double TzOffsetHours = 7.0;
    public int Population;
    public double ElevationM;

    public string DisplayName => Admin1.Length > 0 && Admin1 != Name ? $"{Name}, {Admin1} ({Country})" : $"{Name} ({Country})";
}

public sealed class MosqueRecord
{
    public string Name = "";
    public double Latitude;
    public double Longitude;
    public double DistanceKm;
    public double BearingDeg;
}

public sealed class ReviewItem
{
    public string DuaId = "";
    public int Box = 1; // 1..5 (Leitner: 1d, 3d, 7d, 14d, 30d)
    public int DueEpochDay;
    public int LastReviewedEpochDay;
    public int AddedEpochDay;

    public static int IntervalDays(int box) => box switch
    {
        1 => 1,
        2 => 3,
        3 => 7,
        4 => 14,
        _ => 30
    };
}

public sealed class PrayerSchedule
{
    public DateTime Date;
    public TimeSpan Imsak;
    public TimeSpan Fajr;
    public TimeSpan Sunrise;
    public TimeSpan Dhuha;
    public TimeSpan Dhuhr;
    public TimeSpan Asr;
    public TimeSpan Maghrib;
    public TimeSpan Isha;
    public TimeSpan Midnight;
    public TimeSpan LastThird;

    public TimeSpan TimeOf(Prayer p) => p switch
    {
        Prayer.Fajr => Fajr,
        Prayer.Sunrise => Sunrise,
        Prayer.Dhuhr => Dhuhr,
        Prayer.Jumuah => Dhuhr,
        Prayer.Asr => Asr,
        Prayer.Maghrib => Maghrib,
        Prayer.Isha => Isha,
        _ => Fajr
    };
}

public sealed class HijriDate
{
    public int Year;
    public int Month; // 1..12
    public int Day;   // 1..30

    public static readonly string[] MonthsId =
    {
        "", "Muharram", "Safar", "Rabiul Awal", "Rabiul Akhir",
        "Jumadil Awal", "Jumadil Akhir", "Rajab", "Sya'ban",
        "Ramadan", "Syawal", "Dzulqa'dah", "Dzulhijjah"
    };

    public string MonthName => Month >= 1 && Month <= 12 ? MonthsId[Month] : "";
    public string Formatted => $"{Day} {MonthName} {Year} H";
}

public sealed class AdwamSettings
{
    public bool Dark = true;
    public ColorThemeKind ColorTheme = ColorThemeKind.Zamrud;
    public MasjidShapeKind MasjidShape = MasjidShapeKind.Kubah;
    public QiblaDialKind QiblaDial = QiblaDialKind.Tetesan;
    public string ArabicFont = "Scheherazade New";
    public int ArabicSize = 30;
    public bool ShowIndonesian = true;
    public bool ShowEnglish = false;
    public bool ShowTransliteration = true;

    public string CityName = "Bogor";
    public string CityRegion = "West Java, ID";
    public double Latitude = -6.5944;
    public double Longitude = 106.7892;
    public double ElevationM = 245.0;
    public double TzOffsetHours = 7.0;
    public string Timezone = "Asia/Jakarta";

    public CalcMethod Method = CalcMethod.Kemenag;
    public AsrMethod Asr = AsrMethod.Shafi;
    public double CustomFajrAngle = 20.0;
    public double CustomIshaAngle = 18.0;
    public int OffsetFajr, OffsetSunrise, OffsetDhuhr, OffsetAsr, OffsetMaghrib, OffsetIsha;
    public int DhuhrQabliyahRakah = 4; // 4 or 2
    public bool TravelMode = false;
    public int HijriAdjustment = 0;

    public int TasbihCount = 0;
    public int TasbihTarget = 33;
    public int TasbihPhraseIndex = 0;
}
