using DesktopTiles;
using Adwam.Core;

sealed class PrayerTimes : Tile
{
    protected override string Title => "PrayerTimes";
    static int Main(string[] args) => new PrayerTimes().Run(args);
    readonly AdwamSettings[] cities =
    {
        new(),
        new() { CityName = "Jakarta", Latitude = -6.2, Longitude = 106.82, ElevationM = 8 },
        new() { CityName = "Makassar", Latitude = -5.15, Longitude = 119.43, ElevationM = 8, TzOffsetHours = 8 },
        new() { CityName = "Jayapura", Latitude = -2.54, Longitude = 140.72, ElevationM = 12, TzOffsetHours = 9 }
    };
    int city;
    DateTime now;
    protected override void Load(string[] args)
    {
        if (int.TryParse(Read("CITY.TXT").FirstOrDefault(),out int n) && n >= 0 && n < cities.Length) city = n;
        Tick();
    }
    protected override bool Tick()
    {
        var next = DateTime.UtcNow.AddHours(cities[city].TzOffsetHours);
        bool changed = next.Minute != now.Minute || next.Hour != now.Hour || next.Date != now.Date;
        now = next;
        return changed;
    }
    static TimeSpan[] Times(PrayerSchedule d) => new[] { d.Fajr,d.Dhuhr,d.Asr,d.Maghrib,d.Isha };
    protected override void Draw()
    {
        var c = cities[city];
        Button(9,39,108,c.CityName,() => { city = (city+1)%cities.Length; Tick(); Store("CITY.TXT",city.ToString()); });
        Text(138,43,now.ToString("HH:mm"),P.Ink,13,true);
        Text(10,71,PrayerEngine.ToHijri(now.Date).Formatted,P.Gold,12);
        var times = Times(PrayerEngine.Compute(now.Date,c));
        int next = Array.FindIndex(times,t => t > now.TimeOfDay);
        TimeSpan remaining = next < 0 ? TimeSpan.FromDays(1)+PrayerEngine.Compute(now.Date.AddDays(1),c).Fajr-now.TimeOfDay : times[next]-now.TimeOfDay;
        if (next < 0) next = 0;
        string[] names = { T("Subuh","Fajr"),T("Zuhur","Dhuhr"),T("Asar","Asr"),"Maghrib",T("Isya","Isha") };
        for (int i = 0; i < 5; i++)
        {
            int ink = i == next ? P.Accent : P.Ink;
            Text(11,96+22*i,names[i],ink,13,i == next);
            Text(139,96+22*i,PrayerEngine.FormatTime(times[i]),ink,13,true);
        }
        Text(10,214,names[next]+T(" dalam "," in ")+(int)Math.Ceiling(remaining.TotalMinutes)+" min",P.Accent,12,true);
    }
    protected override void Verify()
    {
        foreach (var c in cities)
        {
            var times = Times(PrayerEngine.Compute(new DateTime(2026,12,28),c));
            Check(times.SequenceEqual(times.Order()) && times[0] > TimeSpan.Zero && times[4] < TimeSpan.FromDays(1),c.CityName);
        }
        Check(PrayerEngine.ToHijri(now.Date).Month is >= 1 and <= 12,"Hijri");
    }
}
