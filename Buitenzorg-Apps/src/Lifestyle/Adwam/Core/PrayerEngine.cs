using System;
using System.Collections.Generic;

namespace Adwam.Core;

/// <summary>
/// Pure C# astronomical prayer time, Qibla bearing, Hijri calendar, and Sunnah
/// fasting engine matching Adwam v1.44.0 (Kemenag RI default with elevation
/// correction + MWL, Umm al-Qura, Egyptian, Karachi, Singapore, ISNA, Custom).
/// </summary>
public static class PrayerEngine
{
    public const double KaabaLat = 21.422487;
    public const double KaabaLon = 39.826206;

    const double Deg2Rad = Math.PI / 180.0;
    const double Rad2Deg = 180.0 / Math.PI;

    static double Dsin(double d) => Math.Sin(d * Deg2Rad);
    static double Dcos(double d) => Math.Cos(d * Deg2Rad);
    static double Dtan(double d) => Math.Tan(d * Deg2Rad);
    static double Dasin(double x) => Math.Asin(Math.Clamp(x, -1.0, 1.0)) * Rad2Deg;
    static double Dacos(double x) => Math.Acos(Math.Clamp(x, -1.0, 1.0)) * Rad2Deg;
    static double Datan2(double y, double x) => Math.Atan2(y, x) * Rad2Deg;
    static double Darccot(double x) => Math.Atan(1.0 / x) * Rad2Deg;
    static double FixAngle(double a) { a -= 360.0 * Math.Floor(a / 360.0); return a < 0 ? a + 360.0 : a; }
    static double FixHour(double h) { h -= 24.0 * Math.Floor(h / 24.0); return h < 0 ? h + 24.0 : h; }

    static double JulianDate(int year, int month, int day)
    {
        if (month <= 2) { year -= 1; month += 12; }
        int a = year / 100;
        int b = 2 - a + a / 4;
        return Math.Floor(365.25 * (year + 4716)) + Math.Floor(30.6001 * (month + 1)) + day + b - 1524.5;
    }

    static (double Decl, double EqT) SunPosition(double jd)
    {
        double d = jd - 2451545.0;
        double g = FixAngle(357.529 + 0.98560028 * d);
        double q = FixAngle(280.459 + 0.98564736 * d);
        double l = FixAngle(q + 1.915 * Dsin(g) + 0.020 * Dsin(2 * g));
        double e = 23.439 - 0.00000036 * d;
        double ra = Datan2(Dcos(e) * Dsin(l), Dcos(l)) / 15.0;
        double eqt = q / 15.0 - FixHour(ra);
        double decl = Dasin(Dsin(e) * Dsin(l));
        return (decl, eqt);
    }

    static double HourAngle(double angle, double lat, double decl)
    {
        double num = -Dsin(angle) - Dsin(lat) * Dsin(decl);
        double den = Dcos(lat) * Dcos(decl);
        if (Math.Abs(den) < 1e-9) return 0;
        double ratio = num / den;
        if (ratio > 1.0) return 0;
        if (ratio < -1.0) return 12.0;
        return Dacos(ratio) / 15.0;
    }

    static double AsrTime(double factor, double midday, double lat, double decl)
    {
        double angle = -Darccot(factor + Dtan(Math.Abs(lat - decl)));
        return midday + HourAngle(angle, lat, decl);
    }

    public static (double FajrAngle, double IshaAngle, int IshaIntervalMin, int IhtiyatMin, bool UseElev) MethodParams(AdwamSettings s) =>
        s.Method switch
        {
            CalcMethod.Kemenag   => (20.0, 18.0, 0, 2, true),
            CalcMethod.Mwl       => (18.0, 17.0, 0, 0, false),
            CalcMethod.UmmAlQura => (18.5, 0.0, 90, 0, false),
            CalcMethod.Egyptian  => (19.5, 17.5, 0, 0, false),
            CalcMethod.Karachi   => (18.0, 18.0, 0, 0, false),
            CalcMethod.Singapore => (20.0, 18.0, 0, 1, false),
            CalcMethod.Isna      => (15.0, 15.0, 0, 0, false),
            CalcMethod.Custom    => (s.CustomFajrAngle, s.CustomIshaAngle, 0, 0, true),
            _                    => (20.0, 18.0, 0, 2, true)
        };

    public static string MethodLabel(CalcMethod m) => m switch
    {
        CalcMethod.Kemenag   => "Kemenag RI (20° / 18°)",
        CalcMethod.Mwl       => "Muslim World League (18° / 17°)",
        CalcMethod.UmmAlQura => "Umm al-Qura (18.5° / 90m)",
        CalcMethod.Egyptian  => "Mesir / Egyptian (19.5° / 17.5°)",
        CalcMethod.Karachi   => "Karachi (18° / 18°)",
        CalcMethod.Singapore => "MUIS Singapura (20° / 18°)",
        CalcMethod.Isna      => "ISNA Amerika Utara (15° / 15°)",
        CalcMethod.Custom    => "Kustom",
        _ => "Kemenag RI"
    };

    public static PrayerSchedule Compute(DateTime date, AdwamSettings s)
    {
        double jd = JulianDate(date.Year, date.Month, date.Day) - s.Longitude / (15.0 * 24.0);
        var (fajrAng, ishaAng, ishaMin, ihtiyat, useElev) = MethodParams(s);

        double SunMidday(double dayFrac)
        {
            var (_, eqt) = SunPosition(jd + dayFrac);
            return FixHour(12.0 - eqt);
        }

        double AtAngle(double angle, double dayFrac, bool beforeNoon)
        {
            var (decl, eqt) = SunPosition(jd + dayFrac);
            double midday = FixHour(12.0 - eqt);
            double ha = HourAngle(angle, s.Latitude, decl);
            return midday + (beforeNoon ? -ha : ha);
        }

        // Standard horizon dip + Kemenag RI elevation correction: 0.833 + 0.0347 * sqrt(elevation_m)
        double horizonDip = 0.833 + (useElev && s.ElevationM > 0 ? 0.0347 * Math.Sqrt(s.ElevationM) : 0.0);

        double fajrH = AtAngle(fajrAng, 5.0 / 24.0, true);
        double sunriseH = AtAngle(horizonDip, 6.0 / 24.0, true);
        double dhuhrH = SunMidday(12.0 / 24.0);
        var (asrDecl, asrEqt) = SunPosition(jd + 15.0 / 24.0);
        double asrFactor = s.Asr == AsrMethod.Hanafi ? 2.0 : 1.0;
        double asrH = AsrTime(asrFactor, FixHour(12.0 - asrEqt), s.Latitude, asrDecl);
        double maghribH = AtAngle(horizonDip, 18.0 / 24.0, false);
        double ishaH = ishaMin > 0
            ? maghribH + ishaMin / 60.0
            : AtAngle(ishaAng, 19.5 / 24.0, false);

        double shift = s.TzOffsetHours - s.Longitude / 15.0;
        TimeSpan ToSpan(double hours, int addMin)
        {
            double totalMin = Math.Round((hours + shift) * 60.0) + addMin;
            while (totalMin < 0) totalMin += 1440;
            while (totalMin >= 1440) totalMin -= 1440;
            return TimeSpan.FromMinutes(totalMin);
        }

        // Kemenag ihtiyat: +2m for Fajr, Dhuhr, Asr, Maghrib, Isha; -2m safety for Sunrise
        var fajr = ToSpan(fajrH, ihtiyat + s.OffsetFajr);
        var sunrise = ToSpan(sunriseH, -ihtiyat + s.OffsetSunrise);
        var dhuhr = ToSpan(dhuhrH, ihtiyat + s.OffsetDhuhr);
        var asr = ToSpan(asrH, ihtiyat + s.OffsetAsr);
        var maghrib = ToSpan(maghribH, ihtiyat + s.OffsetMaghrib);
        var isha = ToSpan(ishaH, ihtiyat + s.OffsetIsha);
        var imsak = fajr.Subtract(TimeSpan.FromMinutes(10));
        if (imsak < TimeSpan.Zero) imsak += TimeSpan.FromDays(1);
        var dhuha = sunrise.Add(TimeSpan.FromMinutes(20));

        // Night duration from Maghrib to next Fajr
        double nightMin = (fajr.TotalMinutes + 1440 - maghrib.TotalMinutes) % 1440;
        var midnight = TimeSpan.FromMinutes((maghrib.TotalMinutes + nightMin / 2.0) % 1440);
        var lastThird = TimeSpan.FromMinutes((maghrib.TotalMinutes + nightMin * 2.0 / 3.0) % 1440);

        return new PrayerSchedule
        {
            Date = date.Date,
            Imsak = imsak,
            Fajr = fajr,
            Sunrise = sunrise,
            Dhuha = dhuha,
            Dhuhr = dhuhr,
            Asr = asr,
            Maghrib = maghrib,
            Isha = isha,
            Midnight = midnight,
            LastThird = lastThird
        };
    }

    public static (Prayer Current, Prayer Next, TimeSpan Remaining, bool IsNextTomorrow) NextPrayer(DateTime now, PrayerSchedule today, PrayerSchedule tomorrow)
    {
        var t = now.TimeOfDay;
        bool fri = now.DayOfWeek == DayOfWeek.Friday;
        Prayer dhuhrOrJum = fri ? Prayer.Jumuah : Prayer.Dhuhr;

        if (t < today.Fajr) return (Prayer.Isha, Prayer.Fajr, today.Fajr - t, false);
        if (t < today.Sunrise) return (Prayer.Fajr, Prayer.Sunrise, today.Sunrise - t, false);
        if (t < today.Dhuhr) return (Prayer.Sunrise, dhuhrOrJum, today.Dhuhr - t, false);
        if (t < today.Asr) return (dhuhrOrJum, Prayer.Asr, today.Asr - t, false);
        if (t < today.Maghrib) return (Prayer.Asr, Prayer.Maghrib, today.Maghrib - t, false);
        if (t < today.Isha) return (Prayer.Maghrib, Prayer.Isha, today.Isha - t, false);
        var rem = TimeSpan.FromHours(24) - t + tomorrow.Fajr;
        return (Prayer.Isha, Prayer.Fajr, rem, true);
    }

    public static string PrayerNameId(Prayer p) => p switch
    {
        Prayer.Fajr => "Subuh",
        Prayer.Sunrise => "Syuruq",
        Prayer.Dhuhr => "Dzuhur",
        Prayer.Jumuah => "Jumat",
        Prayer.Asr => "Ashar",
        Prayer.Maghrib => "Maghrib",
        Prayer.Isha => "Isya",
        _ => ""
    };

    public static string FormatTime(TimeSpan t) => $"{t.Hours:00}:{t.Minutes:00}";

    public static string FormatCountdown(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        if (t.TotalHours >= 1) return $"{(int)t.TotalHours}j {t.Minutes:00}m";
        if (t.Minutes >= 1) return $"{t.Minutes}m {t.Seconds:00}d";
        return $"{t.Seconds} dtk";
    }

    /// <summary>True Qibla bearing in degrees clockwise from North (0..360).</summary>
    public static double QiblaBearing(double lat, double lon)
    {
        double phi1 = lat * Deg2Rad;
        double phi2 = KaabaLat * Deg2Rad;
        double dLon = (KaabaLon - lon) * Deg2Rad;
        double y = Math.Sin(dLon) * Math.Cos(phi2);
        double x = Math.Cos(phi1) * Math.Sin(phi2) - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(dLon);
        return FixAngle(Math.Atan2(y, x) * Rad2Deg);
    }

    /// <summary>Great-circle Haversine distance in kilometers.</summary>
    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0;
        double dLat = (lat2 - lat1) * Deg2Rad;
        double dLon = (lon2 - lon1) * Deg2Rad;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(lat1 * Deg2Rad) * Math.Cos(lat2 * Deg2Rad)
                 * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0, 1 - a)));
    }

    public static double BearingDeg(double lat1, double lon1, double lat2, double lon2)
    {
        double p1 = lat1 * Deg2Rad, p2 = lat2 * Deg2Rad, dl = (lon2 - lon1) * Deg2Rad;
        double y = Math.Sin(dl) * Math.Cos(p2);
        double x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
        return FixAngle(Math.Atan2(y, x) * Rad2Deg);
    }

    public static string CompassLabel(double deg)
    {
        string[] dirs = { "Utara", "Timur Laut", "Timur", "Tenggara", "Selatan", "Barat Daya", "Barat", "Barat Laut" };
        int idx = (int)Math.Floor(((deg + 22.5) % 360.0) / 45.0);
        return dirs[Math.Clamp(idx, 0, 7)];
    }

    /// <summary>Kuwaiti/Tabular Islamic calendar conversion (with optional user adjustment).</summary>
    public static HijriDate ToHijri(DateTime g, int adjustDays = 0)
    {
        var d = g.Date.AddDays(adjustDays);
        int jd = (int)Math.Floor(JulianDate(d.Year, d.Month, d.Day) + 0.5);
        int l = jd - 1948440 + 10632;
        int n = (l - 1) / 10631;
        l = l - 10631 * n + 354;
        int j = ((10985 - l) / 5316) * ((50 * l) / 17719) + (l / 5670) * ((43 * l) / 15238);
        l = l - ((30 - j) / 15) * ((17719 * j) / 50) - (j / 16) * ((15238 * j) / 43) + 29;
        int month = (24 * l) / 709;
        int day = l - (709 * month) / 24;
        int year = 30 * n + j - 30;
        return new HijriDate { Year = year, Month = Math.Clamp(month, 1, 12), Day = Math.Clamp(day, 1, 30) };
    }

    public static string IslamicEventOn(HijriDate h)
    {
        if (h.Month == 1 && h.Day == 1) return "Tahun Baru Hijriah";
        if (h.Month == 1 && h.Day == 9) return "Puasa Tasu'a";
        if (h.Month == 1 && h.Day == 10) return "Hari Asyura";
        if (h.Month == 3 && h.Day == 12) return "Maulid Nabi Muhammad SAW";
        if (h.Month == 7 && h.Day == 27) return "Isra' Mi'raj";
        if (h.Month == 8 && h.Day == 15) return "Nisfu Sya'ban";
        if (h.Month == 9 && h.Day == 1) return "1 Ramadan (Awal Puasa)";
        if (h.Month == 9 && h.Day == 17) return "Nuzulul Qur'an";
        if (h.Month == 9 && h.Day >= 21 && h.Day % 2 == 1) return "Malam Ganjil 10 Terakhir Ramadan";
        if (h.Month == 10 && h.Day == 1) return "Hari Raya Idul Fitri";
        if (h.Month == 12 && h.Day == 9) return "Hari Arafah";
        if (h.Month == 12 && h.Day == 10) return "Hari Raya Idul Adha";
        if (h.Month == 12 && (h.Day == 11 || h.Day == 12 || h.Day == 13)) return "Hari Tasyrik";
        return "";
    }

    public static (string Status, string Detail, bool IsForbidden, bool IsObligatory) FastingAdvisor(DateTime g, int hijriAdj)
    {
        var h = ToHijri(g, hijriAdj);
        if ((h.Month == 10 && h.Day == 1) || (h.Month == 12 && (h.Day >= 10 && h.Day <= 13)))
            return ("Haram Berpuasa", IslamicEventOn(h) + " — hari raya / tasyrik", true, false);
        if (h.Month == 9)
            return ("Puasa Wajib Ramadan", $"Hari ke-{h.Day} Ramadan {h.Year} H", false, true);

        var reasons = new List<string>();
        if (h.Month == 12 && h.Day == 9) reasons.Add("Puasa Arafah (9 Dzulhijjah)");
        else if (h.Month == 12 && h.Day >= 1 && h.Day <= 8) reasons.Add("Puasa 9 Hari Pertama Dzulhijjah");
        if (h.Month == 1 && h.Day == 9) reasons.Add("Puasa Tasu'a (9 Muharram)");
        if (h.Month == 1 && h.Day == 10) reasons.Add("Puasa Asyura (10 Muharram)");
        if (h.Month == 10 && h.Day >= 2) reasons.Add("Puasa 6 Hari Syawal");
        if (h.Day == 13 || h.Day == 14 || h.Day == 15) reasons.Add($"Ayyamul Bidh ({h.Day} {h.MonthName})");
        if (g.DayOfWeek == DayOfWeek.Monday) reasons.Add("Puasa Sunnah Senin");
        if (g.DayOfWeek == DayOfWeek.Thursday) reasons.Add("Puasa Sunnah Kamis");

        if (reasons.Count > 0)
            return ("Dianjurkan Puasa Sunnah", string.Join(" · ", reasons), false, false);
        return ("Hari Biasa", "Tidak ada jadwal puasa sunnah khusus hari ini", false, false);
    }

    public static string ProhibitedWindowNow(DateTime now, PrayerSchedule sch)
    {
        var t = now.TimeOfDay;
        if (t >= sch.Sunrise && t <= sch.Sunrise.Add(TimeSpan.FromMinutes(15)))
            return "Waktu terlarang shalat: matahari terbit hingga setinggi tombak";
        if (t >= sch.Dhuhr.Subtract(TimeSpan.FromMinutes(10)) && t < sch.Dhuhr)
            return "Waktu terlarang shalat: istiwa' (matahari tepat di atas kepala)";
        if (t >= sch.Maghrib.Subtract(TimeSpan.FromMinutes(15)) && t < sch.Maghrib)
            return "Waktu terlarang shalat: menjelang matahari terbenam";
        return "";
    }

    public static int EpochDay(DateTime d) => (int)(d.Date - new DateTime(1970, 1, 1)).TotalDays;
}
