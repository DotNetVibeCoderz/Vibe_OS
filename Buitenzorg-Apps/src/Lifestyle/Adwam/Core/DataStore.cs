using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Buitenzorg.AI;

namespace Adwam.Core;

/// <summary>
/// Loads Adwam's bundled assets (taxonomy.json, rawatib.json, duas.json,
/// cities.tsv, mosques.bin) and persists user state in /disk/APPDATA/adwam/.
/// Heavy catalogs (34k cities, 75k mosques) are lazy-loaded so startup on
/// QEMU/RustCLR stays fast.
/// </summary>
public sealed class DataStore
{
    public readonly string AssetsDir;
    public readonly string AppDir;
    public readonly string FontDir;

    public readonly List<DuaCategory> Categories = new List<DuaCategory>();
    public readonly Dictionary<string, DuaEvent> EventsById = new Dictionary<string, DuaEvent>();
    public readonly List<DuaItem> AllDuas = new List<DuaItem>();
    public readonly Dictionary<string, DuaItem> DuasById = new Dictionary<string, DuaItem>();
    public readonly List<FardDef> FardDefs = new List<FardDef>();
    public readonly List<RawatibDef> RawatibDefs = new List<RawatibDef>();

    public AdwamSettings Settings = new AdwamSettings();
    public readonly HashSet<string> TodayChecklist = new HashSet<string>();
    public int ChecklistEpochDay;
    public readonly Dictionary<string, ReviewItem> Reviews = new Dictionary<string, ReviewItem>();
    public readonly Dictionary<string, string> DuaNotes = new Dictionary<string, string>();
    public readonly Dictionary<string, int> SessionCounts = new Dictionary<string, int>();

    List<CityRecord> _cities;
    byte[] _mosquesRaw;
    int _mosqueCount;
    bool _duasLoaded;

    public static readonly CityRecord[] QuickCities =
    {
        new CityRecord { Id = 1648473, Name = "Bogor", Ascii = "Bogor", Country = "ID", Admin1 = "West Java", Latitude = -6.5944, Longitude = 106.7892, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 1078351, ElevationM = 245 },
        new CityRecord { Id = 1642911, Name = "Jakarta", Ascii = "Jakarta", Country = "ID", Admin1 = "Jakarta", Latitude = -6.2146, Longitude = 106.8451, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 8540121, ElevationM = 16 },
        new CityRecord { Id = 1650357, Name = "Bandung", Ascii = "Bandung", Country = "ID", Admin1 = "West Java", Latitude = -6.9222, Longitude = 107.6069, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 2528163, ElevationM = 714 },
        new CityRecord { Id = 1625822, Name = "Surabaya", Ascii = "Surabaya", Country = "ID", Admin1 = "East Java", Latitude = -7.2492, Longitude = 112.7508, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 2874314, ElevationM = 5 },
        new CityRecord { Id = 1621177, Name = "Yogyakarta", Ascii = "Yogyakarta", Country = "ID", Admin1 = "Yogyakarta", Latitude = -7.7956, Longitude = 110.3695, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 636660, ElevationM = 113 },
        new CityRecord { Id = 1627896, Name = "Semarang", Ascii = "Semarang", Country = "ID", Admin1 = "Central Java", Latitude = -6.9932, Longitude = 110.4203, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 1656564, ElevationM = 3 },
        new CityRecord { Id = 1214520, Name = "Medan", Ascii = "Medan", Country = "ID", Admin1 = "North Sumatra", Latitude = 3.5833, Longitude = 98.6667, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 2435252, ElevationM = 25 },
        new CityRecord { Id = 1622786, Name = "Makassar", Ascii = "Makassar", Country = "ID", Admin1 = "South Sulawesi", Latitude = -5.1400, Longitude = 119.4221, Timezone = "Asia/Makassar", TzOffsetHours = 8, Population = 1423877, ElevationM = 10 },
        new CityRecord { Id = 1645528, Name = "Denpasar", Ascii = "Denpasar", Country = "ID", Admin1 = "Bali", Latitude = -8.6500, Longitude = 115.2167, Timezone = "Asia/Makassar", TzOffsetHours = 8, Population = 725314, ElevationM = 30 },
        new CityRecord { Id = 2082600, Name = "Jayapura", Ascii = "Jayapura", Country = "ID", Admin1 = "Papua", Latitude = -2.5337, Longitude = 140.7181, Timezone = "Asia/Jayapura", TzOffsetHours = 9, Population = 398478, ElevationM = 50 },
        new CityRecord { Id = 1215502, Name = "Banda Aceh", Ascii = "Banda Aceh", Country = "ID", Admin1 = "Aceh", Latitude = 5.5577, Longitude = 95.3222, Timezone = "Asia/Jakarta", TzOffsetHours = 7, Population = 252899, ElevationM = 8 },
        new CityRecord { Id = 104515,  Name = "Makkah", Ascii = "Mecca", Country = "SA", Admin1 = "Makkah", Latitude = 21.4266, Longitude = 39.8256, Timezone = "Asia/Riyadh", TzOffsetHours = 3, Population = 2042000, ElevationM = 277 },
        new CityRecord { Id = 109223,  Name = "Madinah", Ascii = "Medina", Country = "SA", Admin1 = "Al Madinah", Latitude = 24.4686, Longitude = 39.6142, Timezone = "Asia/Riyadh", TzOffsetHours = 3, Population = 1300000, ElevationM = 608 },
        new CityRecord { Id = 1880252, Name = "Singapore", Ascii = "Singapore", Country = "SG", Admin1 = "Singapore", Latitude = 1.2897, Longitude = 103.8501, Timezone = "Asia/Singapore", TzOffsetHours = 8, Population = 5638700, ElevationM = 15 },
        new CityRecord { Id = 1735161, Name = "Kuala Lumpur", Ascii = "Kuala Lumpur", Country = "MY", Admin1 = "Kuala Lumpur", Latitude = 3.1412, Longitude = 101.6865, Timezone = "Asia/Kuala_Lumpur", TzOffsetHours = 8, Population = 1808000, ElevationM = 66 },
        new CityRecord { Id = 1850147, Name = "Tokyo", Ascii = "Tokyo", Country = "JP", Admin1 = "Tokyo", Latitude = 35.6895, Longitude = 139.6917, Timezone = "Asia/Tokyo", TzOffsetHours = 9, Population = 13960000, ElevationM = 40 },
        new CityRecord { Id = 2643743, Name = "London", Ascii = "London", Country = "GB", Admin1 = "England", Latitude = 51.5085, Longitude = -0.1257, Timezone = "Europe/London", TzOffsetHours = 0, Population = 8982000, ElevationM = 25 },
        new CityRecord { Id = 745044,  Name = "Istanbul", Ascii = "Istanbul", Country = "TR", Admin1 = "Istanbul", Latitude = 41.0138, Longitude = 28.9497, Timezone = "Europe/Istanbul", TzOffsetHours = 3, Population = 15460000, ElevationM = 40 },
    };

    public DataStore(string assetsDir = null, string appDir = null)
    {
        AssetsDir = assetsDir ?? FindAssets();
        AppDir = appDir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/adwam" : Path.Combine(Path.GetTempPath(), "ADWAM-HOST"));
        FontDir = FindFonts();
        ChecklistEpochDay = PrayerEngine.EpochDay(DateTime.Now);
        LoadTaxonomy();
        LoadRawatib();
        LoadUserState();
    }

    public void EnsureDuasLoaded()
    {
        if (_duasLoaded) return;
        _duasLoaded = true;
        LoadDuas();
        LoadMemorize();
    }

    public static string FindAssets()
    {
        string[] candidates =
        {
            "/disk/APPS/adwam/assets",
            "/disk/APPS/ADWAM/ASSETS",
            Path.Combine(AppContext.BaseDirectory, "assets"),
        };
        foreach (var c in candidates)
            if (File.Exists(Path.Combine(c, "content", "duas.json"))) return c;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string p = Path.Combine(dir.FullName, "assets");
            if (File.Exists(Path.Combine(p, "content", "duas.json"))) return p;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Adwam assets not found (content/duas.json)");
    }

    public static string FindFonts()
    {
        if (File.Exists("/disk/QURAN/SCHEHER.TTF")) return "/disk/QURAN";
        if (File.Exists("/disk/FONTS/SCHEHER.TTF")) return "/disk/FONTS";
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string q = Path.Combine(dir.FullName, "Buitenzorg", "assets", "quran");
            if (File.Exists(Path.Combine(q, "SCHEHER.TTF"))) return q;
            string q2 = Path.Combine(dir.FullName, "assets", "quran");
            if (File.Exists(Path.Combine(q2, "SCHEHER.TTF"))) return q2;
            dir = dir.Parent;
        }
        return "";
    }

    void LoadTaxonomy()
    {
        string path = Path.Combine(AssetsDir, "content", "taxonomy.json");
        if (!File.Exists(path)) return;
        var root = Json.Parse(File.ReadAllText(path));
        if (Json.At(root, "categories") is not List<object> cats) return;
        foreach (var cObj in cats)
        {
            var cat = new DuaCategory
            {
                Id = Json.Str(cObj, "id") ?? "",
                Label = Json.Str(cObj, "label") ?? "",
                LabelEn = Json.Str(cObj, "label_en") ?? "",
                Order = IntOf(cObj, "order"),
            };
            if (Json.At(cObj, "events") is List<object> evs)
            {
                foreach (var eObj in evs)
                {
                    var ev = new DuaEvent
                    {
                        Id = Json.Str(eObj, "id") ?? "",
                        CategoryId = cat.Id,
                        Label = Json.Str(eObj, "label") ?? "",
                        LabelEn = Json.Str(eObj, "label_en") ?? "",
                        Order = IntOf(eObj, "order"),
                        Sequential = Json.At(eObj, "sequential") is true,
                    };
                    cat.Events.Add(ev);
                    EventsById[ev.Id] = ev;
                }
            }
            Categories.Add(cat);
        }
        Categories.Sort((a, b) => a.Order.CompareTo(b.Order));
    }

    void LoadRawatib()
    {
        string path = Path.Combine(AssetsDir, "content", "rawatib.json");
        if (!File.Exists(path)) return;
        var root = Json.Parse(File.ReadAllText(path));
        if (Json.At(root, "fard") is List<object> fards)
        {
            foreach (var f in fards)
            {
                FardDefs.Add(new FardDef
                {
                    Id = Json.Str(f, "id") ?? "",
                    Prayer = Json.Str(f, "prayer") ?? "",
                    Rakah = IntOf(f, "rakah"),
                });
            }
        }
        if (Json.At(root, "rawatib") is List<object> raws)
        {
            foreach (var r in raws)
            {
                RawatibDefs.Add(new RawatibDef
                {
                    Id = Json.Str(r, "id") ?? "",
                    Prayer = Json.Str(r, "prayer") ?? "",
                    Position = Json.Str(r, "position") ?? "",
                    Rakah = IntOf(r, "rakah"),
                    Tier = Json.Str(r, "tier") ?? "",
                    HiddenWhenTravelling = Json.At(r, "hidden_when_travelling") is true,
                    VariantGroup = Json.Str(r, "variant_group") ?? "",
                    VariantLabel = Json.Str(r, "variant_label") ?? "",
                    DefaultVariant = Json.At(r, "default_variant") is true,
                });
            }
        }
    }

    void LoadDuas()
    {
        string path = Path.Combine(AssetsDir, "content", "duas.json");
        if (!File.Exists(path)) return;
        var root = Json.Parse(File.ReadAllText(path));
        if (Json.At(root, "duas") is not List<object> list) return;
        foreach (var obj in list)
        {
            var d = new DuaItem
            {
                Id = Json.Str(obj, "id") ?? "",
                CategoryId = Json.Str(obj, "category") ?? "",
                EventId = Json.Str(obj, "event") ?? "",
                Order = IntOf(obj, "order"),
                Arabic = Json.Str(obj, "arabic") ?? "",
                ArabicFull = Json.Str(obj, "arabic_full") ?? "",
                Transliteration = Json.Str(obj, "transliteration") ?? "",
                Count = IntOf(obj, "count"),
                IsQuran = Json.At(obj, "is_quran") is true,
                Kind = Json.Str(obj, "kind") ?? "",
                Grading = Json.Str(obj, "grading") ?? "",
                Virtue = Json.Str(obj, "virtue") ?? "",
                Footnote = Json.Str(obj, "footnote") ?? "",
                Reference = Json.Str(obj, "reference") ?? "",
            };
            if (Json.At(obj, "translations") is Dictionary<string, object> tr)
            {
                if (tr.TryGetValue("id", out var tid) && tid is string sid) d.TransId = sid;
                if (tr.TryGetValue("en", out var ten) && ten is string sen) d.TransEn = sen;
            }
            if (Json.At(obj, "sources") is List<object> srcs)
            {
                foreach (var sObj in srcs)
                {
                    d.Sources.Add(new DuaSource
                    {
                        Book = Json.Str(sObj, "book") ?? "",
                        No = Json.Str(sObj, "no") ?? "",
                    });
                }
            }
            if (Json.At(obj, "audio") is Dictionary<string, object> aud)
            {
                if (aud.TryGetValue("file", out var af) && af is string sf) d.AudioFile = sf;
                if (aud.TryGetValue("range", out var rng) && rng is List<object> rl && rl.Count >= 2)
                {
                    d.AudioStart = ToDbl(rl[0]);
                    d.AudioEnd = ToDbl(rl[1]);
                }
                if (aud.TryGetValue("segments", out var segs) && segs is List<object> sl)
                {
                    foreach (var sg in sl)
                        if (sg is List<object> pair && pair.Count >= 2)
                            d.AudioSegments.Add((ToDbl(pair[0]), ToDbl(pair[1])));
                }
            }
            d.NormalizedArabic = NormalizeArabic(d.Arabic);
            var evLabel = EventsById.TryGetValue(d.EventId, out var ev) ? ev.Label + " " + ev.LabelEn : "";
            var srcStr = new StringBuilder();
            foreach (var sc in d.Sources) srcStr.Append(sc.Book).Append(' ').Append(sc.No).Append(' ');
            d.SearchBlob = (d.TransId + " " + d.TransEn + " " + d.Transliteration + " " + evLabel + " " + srcStr).ToLowerInvariant();
            AllDuas.Add(d);
            DuasById[d.Id] = d;
            if (ev != null) ev.Duas.Add(d);
        }
    }

    static double ToDbl(object v) => v is double dd ? dd : 0.0;
    static int IntOf(object obj, string key) => Json.At(obj, key) is double d ? (int)d : 0;

    public static string NormalizeArabic(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s)
        {
            // strip Arabic diacritics / harakat & tatweel
            if ((ch >= '\u064B' && ch <= '\u065F') || ch == '\u0670' || ch == '\u0640' || (ch >= '\u06D6' && ch <= '\u06ED')) continue;
            if (ch == 'أ' || ch == 'إ' || ch == 'آ' || ch == 'ٱ') sb.Append('ا');
            else if (ch == 'ى') sb.Append('ي');
            else if (ch == 'ة') sb.Append('ه');
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    public List<DuaItem> SearchDuas(string query, int limit = 60)
    {
        EnsureDuasLoaded();
        var hits = new List<DuaItem>();
        if (string.IsNullOrWhiteSpace(query)) return hits;
        string q = query.Trim().ToLowerInvariant();
        string qAr = NormalizeArabic(query.Trim());
        bool hasArabic = false;
        foreach (char c in qAr) if (c >= '\u0600' && c <= '\u06FF') { hasArabic = true; break; }

        foreach (var d in AllDuas)
        {
            if (hasArabic ? d.NormalizedArabic.Contains(qAr) : d.SearchBlob.Contains(q))
            {
                hits.Add(d);
                if (hits.Count >= limit) break;
            }
        }
        return hits;
    }

    public string AudioPathOf(DuaItem d)
    {
        if (d == null || string.IsNullOrEmpty(d.AudioFile)) return "";
        string p = Path.Combine(AssetsDir, "audio", d.AudioFile);
        return File.Exists(p) ? p : "";
    }

    public bool HasAudio(DuaItem d) => AudioPathOf(d).Length > 0;

    // ---- Lazy Cities (34,210 rows in cities.tsv) ----------------------------------

    public int CitiesCount => _cities?.Count ?? QuickCities.Length;

    void EnsureCitiesLoaded()
    {
        if (_cities != null) return;
        _cities = new List<CityRecord>(35000);
        string path = Path.Combine(AssetsDir, "cities.tsv");
        if (!File.Exists(path)) { _cities.AddRange(QuickCities); return; }
        foreach (var line in File.ReadLines(path))
        {
            if (line.Length < 10) continue;
            var p = line.Split('\t');
            if (p.Length < 10) continue;
            if (!double.TryParse(p[5], NumberStyles.Float, CultureInfo.InvariantCulture, out double lat)) continue;
            if (!double.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out double lon)) continue;
            double.TryParse(p[9], NumberStyles.Float, CultureInfo.InvariantCulture, out double elev);
            int.TryParse(p[0], out int id);
            int.TryParse(p[8], out int pop);
            string tz = p[7];
            _cities.Add(new CityRecord
            {
                Id = id,
                Name = p[1],
                Ascii = p[2],
                Country = p[3],
                Admin1 = p[4],
                Latitude = lat,
                Longitude = lon,
                Timezone = tz,
                TzOffsetHours = EstimateTzOffset(tz, lon),
                Population = pop,
                ElevationM = elev,
            });
        }
    }

    public static double EstimateTzOffset(string tz, double lon) => tz switch
    {
        "Asia/Jakarta" or "Asia/Pontianak" or "Asia/Bangkok" or "Asia/Ho_Chi_Minh" => 7.0,
        "Asia/Makassar" or "Asia/Singapore" or "Asia/Kuala_Lumpur" or "Asia/Shanghai" or "Asia/Manila" or "Asia/Hong_Kong" or "Asia/Taipei" or "Australia/Perth" => 8.0,
        "Asia/Jayapura" or "Asia/Tokyo" or "Asia/Seoul" => 9.0,
        "Asia/Riyadh" or "Asia/Qatar" or "Asia/Kuwait" or "Asia/Bahrain" or "Europe/Istanbul" or "Europe/Moscow" => 3.0,
        "Asia/Dubai" or "Asia/Muscat" => 4.0,
        "Asia/Karachi" => 5.0,
        "Asia/Kolkata" => 5.5,
        "Asia/Dhaka" => 6.0,
        "Africa/Cairo" or "Asia/Amman" or "Asia/Beirut" or "Asia/Jerusalem" => 2.0,
        "Europe/London" or "UTC" or "Africa/Casablanca" => 0.0,
        "Europe/Paris" or "Europe/Berlin" or "Europe/Amsterdam" or "Europe/Madrid" or "Europe/Rome" => 1.0,
        "America/New_York" or "America/Toronto" => -5.0,
        "America/Chicago" => -6.0,
        "America/Los_Angeles" => -8.0,
        "Australia/Sydney" or "Australia/Melbourne" => 10.0,
        _ => Math.Round(lon / 15.0)
    };

    public List<CityRecord> SearchCities(string query, int limit = 30)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new List<CityRecord>(QuickCities);
        EnsureCitiesLoaded();
        string q = query.Trim().ToLowerInvariant();
        var starts = new List<CityRecord>();
        var contains = new List<CityRecord>();
        foreach (var c in _cities)
        {
            string nl = c.Name.ToLowerInvariant();
            string al = c.Ascii.ToLowerInvariant();
            if (nl.StartsWith(q) || al.StartsWith(q)) starts.Add(c);
            else if (nl.Contains(q) || al.Contains(q) || c.Admin1.ToLowerInvariant().Contains(q)) contains.Add(c);
            if (starts.Count >= limit * 2) break;
        }
        starts.Sort((a, b) => b.Population.CompareTo(a.Population));
        var res = new List<CityRecord>();
        foreach (var c in starts) { res.Add(c); if (res.Count >= limit) return res; }
        contains.Sort((a, b) => b.Population.CompareTo(a.Population));
        foreach (var c in contains) { res.Add(c); if (res.Count >= limit) return res; }
        return res;
    }

    // ---- Lazy Mosques (MSQ1 binary: 75,561 mosques in mosques.bin) ----------------

    public int TotalMosquesInDatabase
    {
        get { EnsureMosquesLoaded(); return _mosqueCount; }
    }

    void EnsureMosquesLoaded()
    {
        if (_mosquesRaw != null) return;
        string path = Path.Combine(AssetsDir, "mosques.bin");
        if (!File.Exists(path)) { _mosquesRaw = Array.Empty<byte>(); return; }
        var b = File.ReadAllBytes(path);
        if (b.Length < 8 || b[0] != 'M' || b[1] != 'S' || b[2] != 'Q' || b[3] != '1')
        {
            _mosquesRaw = Array.Empty<byte>();
            return;
        }
        _mosquesRaw = b;
        _mosqueCount = (b[4] << 24) | (b[5] << 16) | (b[6] << 8) | b[7];
    }

    static int ReadI32BE(byte[] b, int off) => (b[off] << 24) | (b[off + 1] << 16) | (b[off + 2] << 8) | b[off + 3];

    public List<MosqueRecord> FindNearbyMosques(double lat, double lon, double maxKm = 15.0, int limit = 40, string nameFilter = "")
    {
        EnsureMosquesLoaded();
        var list = new List<MosqueRecord>();
        if (_mosquesRaw.Length < 8) return list;

        int latMin = (int)((lat - maxKm / 111.0) * 1_000_000);
        int latMax = (int)((lat + maxKm / 111.0) * 1_000_000);
        double lonScale = Math.Max(0.1, Math.Cos(lat * Math.PI / 180.0));
        int lonMin = (int)((lon - maxKm / (111.0 * lonScale)) * 1_000_000);
        int lonMax = (int)((lon + maxKm / (111.0 * lonScale)) * 1_000_000);
        string nf = (nameFilter ?? "").Trim().ToLowerInvariant();

        int off = 8;
        int len = _mosquesRaw.Length;
        for (int i = 0; i < _mosqueCount && off + 10 <= len; i++)
        {
            int la = ReadI32BE(_mosquesRaw, off);
            int lo = ReadI32BE(_mosquesRaw, off + 4);
            int nlen = (_mosquesRaw[off + 8] << 8) | _mosquesRaw[off + 9];
            off += 10;
            if (off + nlen > len) break;
            if (nlen > 0 && la >= latMin && la <= latMax && lo >= lonMin && lo <= lonMax)
            {
                string name = Encoding.UTF8.GetString(_mosquesRaw, off, nlen);
                if (nf.Length == 0 || name.ToLowerInvariant().Contains(nf))
                {
                    double mLat = la / 1_000_000.0;
                    double mLon = lo / 1_000_000.0;
                    double dist = PrayerEngine.DistanceKm(lat, lon, mLat, mLon);
                    if (dist <= maxKm)
                    {
                        list.Add(new MosqueRecord
                        {
                            Name = name,
                            Latitude = mLat,
                            Longitude = mLon,
                            DistanceKm = dist,
                            BearingDeg = PrayerEngine.BearingDeg(lat, lon, mLat, mLon),
                        });
                    }
                }
            }
            off += nlen;
        }
        list.Sort((a, b) => a.DistanceKm.CompareTo(b.DistanceKm));
        if (list.Count > limit) list.RemoveRange(limit, list.Count - limit);
        return list;
    }

    // ---- User Persistence (/disk/APPDATA/adwam/) ----------------------------------

    void EnsureAppDir()
    {
        try { Directory.CreateDirectory(AppDir); } catch { }
    }

    public void LoadUserState()
    {
        try
        {
            string cfg = Path.Combine(AppDir, "ADWAM.CFG");
            if (File.Exists(cfg))
            {
                foreach (var line in File.ReadAllLines(cfg))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    switch (k)
                    {
                        case "dark": Settings.Dark = v != "0"; break;
                        case "theme": if (Enum.TryParse<ColorThemeKind>(v, out var ct)) Settings.ColorTheme = ct; break;
                        case "masjidShape": if (Enum.TryParse<MasjidShapeKind>(v, out var ms)) Settings.MasjidShape = ms; break;
                        case "qiblaDial": if (Enum.TryParse<QiblaDialKind>(v, out var qd)) Settings.QiblaDial = qd; break;
                        case "arabicFont": if (v.Length > 0) Settings.ArabicFont = v; break;
                        case "arabicSize": if (int.TryParse(v, out int asz)) Settings.ArabicSize = Math.Clamp(asz, 20, 48); break;
                        case "showId": Settings.ShowIndonesian = v != "0"; break;
                        case "showEn": Settings.ShowEnglish = v == "1"; break;
                        case "showTr": Settings.ShowTransliteration = v != "0"; break;
                        case "city": Settings.CityName = v; break;
                        case "region": Settings.CityRegion = v; break;
                        case "lat": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double la)) Settings.Latitude = la; break;
                        case "lon": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double lo)) Settings.Longitude = lo; break;
                        case "elev": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double el)) Settings.ElevationM = el; break;
                        case "tzOff": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double tz)) Settings.TzOffsetHours = tz; break;
                        case "tz": Settings.Timezone = v; break;
                        case "method": if (Enum.TryParse<CalcMethod>(v, out var cm)) Settings.Method = cm; break;
                        case "asr": if (Enum.TryParse<AsrMethod>(v, out var am)) Settings.Asr = am; break;
                        case "dhuhrQab": if (int.TryParse(v, out int dq)) Settings.DhuhrQabliyahRakah = dq == 2 ? 2 : 4; break;
                        case "travel": Settings.TravelMode = v == "1"; break;
                        case "hijriAdj": if (int.TryParse(v, out int ha)) Settings.HijriAdjustment = Math.Clamp(ha, -2, 2); break;
                        case "offFajr": int.TryParse(v, out Settings.OffsetFajr); break;
                        case "offSunrise": int.TryParse(v, out Settings.OffsetSunrise); break;
                        case "offDhuhr": int.TryParse(v, out Settings.OffsetDhuhr); break;
                        case "offAsr": int.TryParse(v, out Settings.OffsetAsr); break;
                        case "offMaghrib": int.TryParse(v, out Settings.OffsetMaghrib); break;
                        case "offIsha": int.TryParse(v, out Settings.OffsetIsha); break;
                        case "tasbihCount": int.TryParse(v, out Settings.TasbihCount); break;
                        case "tasbihTarget": if (int.TryParse(v, out int tt)) Settings.TasbihTarget = tt; break;
                        case "tasbihPhrase": int.TryParse(v, out Settings.TasbihPhraseIndex); break;
                    }
                }
            }
        }
        catch { }

        // Checklist for today
        try
        {
            string chk = Path.Combine(AppDir, "CHECKLIST.TXT");
            int today = PrayerEngine.EpochDay(DateTime.Now);
            if (File.Exists(chk))
            {
                var lines = File.ReadAllLines(chk);
                if (lines.Length > 0 && int.TryParse(lines[0].Trim(), out int day) && day == today)
                {
                    ChecklistEpochDay = day;
                    for (int i = 1; i < lines.Length; i++)
                        if (lines[i].Trim().Length > 0) TodayChecklist.Add(lines[i].Trim());
                }
            }
        }
        catch { }

        // Memorize (loaded lazily once duas.json is loaded)
    }

    void LoadMemorize()
    {
        Reviews.Clear();
        try
        {
            string mem = Path.Combine(AppDir, "MEMORIZE.TXT");
            if (File.Exists(mem))
            {
                foreach (var line in File.ReadAllLines(mem))
                {
                    var p = line.Split('\t');
                    if (p.Length >= 5 && DuasById.ContainsKey(p[0]))
                    {
                        Reviews[p[0]] = new ReviewItem
                        {
                            DuaId = p[0],
                            Box = Math.Clamp(int.Parse(p[1]), 1, 5),
                            DueEpochDay = int.Parse(p[2]),
                            LastReviewedEpochDay = int.Parse(p[3]),
                            AddedEpochDay = int.Parse(p[4]),
                        };
                    }
                }
            }
            else
            {
                int today = PrayerEngine.EpochDay(DateTime.Now);
                foreach (var seedId in new[] { "wake_01", "morning_01", "eat_01" })
                {
                    if (DuasById.ContainsKey(seedId))
                        Reviews[seedId] = new ReviewItem { DuaId = seedId, Box = 1, DueEpochDay = today, LastReviewedEpochDay = 0, AddedEpochDay = today };
                }
            }
        }
        catch { }
    }

    public void SaveSettings()
    {
        EnsureAppDir();
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("dark=" + (Settings.Dark ? "1" : "0"));
            sb.AppendLine("theme=" + Settings.ColorTheme);
            sb.AppendLine("masjidShape=" + Settings.MasjidShape);
            sb.AppendLine("qiblaDial=" + Settings.QiblaDial);
            sb.AppendLine("arabicFont=" + Settings.ArabicFont);
            sb.AppendLine("arabicSize=" + Settings.ArabicSize);
            sb.AppendLine("showId=" + (Settings.ShowIndonesian ? "1" : "0"));
            sb.AppendLine("showEn=" + (Settings.ShowEnglish ? "1" : "0"));
            sb.AppendLine("showTr=" + (Settings.ShowTransliteration ? "1" : "0"));
            sb.AppendLine("city=" + Settings.CityName);
            sb.AppendLine("region=" + Settings.CityRegion);
            sb.AppendLine("lat=" + Settings.Latitude.ToString("F5", CultureInfo.InvariantCulture));
            sb.AppendLine("lon=" + Settings.Longitude.ToString("F5", CultureInfo.InvariantCulture));
            sb.AppendLine("elev=" + Settings.ElevationM.ToString("F1", CultureInfo.InvariantCulture));
            sb.AppendLine("tzOff=" + Settings.TzOffsetHours.ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("tz=" + Settings.Timezone);
            sb.AppendLine("method=" + Settings.Method);
            sb.AppendLine("asr=" + Settings.Asr);
            sb.AppendLine("dhuhrQab=" + Settings.DhuhrQabliyahRakah);
            sb.AppendLine("travel=" + (Settings.TravelMode ? "1" : "0"));
            sb.AppendLine("hijriAdj=" + Settings.HijriAdjustment);
            sb.AppendLine("offFajr=" + Settings.OffsetFajr);
            sb.AppendLine("offSunrise=" + Settings.OffsetSunrise);
            sb.AppendLine("offDhuhr=" + Settings.OffsetDhuhr);
            sb.AppendLine("offAsr=" + Settings.OffsetAsr);
            sb.AppendLine("offMaghrib=" + Settings.OffsetMaghrib);
            sb.AppendLine("offIsha=" + Settings.OffsetIsha);
            sb.AppendLine("tasbihCount=" + Settings.TasbihCount);
            sb.AppendLine("tasbihTarget=" + Settings.TasbihTarget);
            sb.AppendLine("tasbihPhrase=" + Settings.TasbihPhraseIndex);
            File.WriteAllText(Path.Combine(AppDir, "ADWAM.CFG"), sb.ToString());
        }
        catch { }
    }

    public bool ToggleChecklist(string itemKey)
    {
        int today = PrayerEngine.EpochDay(DateTime.Now);
        if (ChecklistEpochDay != today) { TodayChecklist.Clear(); ChecklistEpochDay = today; }
        bool now;
        if (TodayChecklist.Contains(itemKey)) { TodayChecklist.Remove(itemKey); now = false; }
        else { TodayChecklist.Add(itemKey); now = true; }
        SaveChecklist();
        return now;
    }

    public void SaveChecklist()
    {
        EnsureAppDir();
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine(ChecklistEpochDay.ToString());
            foreach (var k in TodayChecklist) sb.AppendLine(k);
            File.WriteAllText(Path.Combine(AppDir, "CHECKLIST.TXT"), sb.ToString());
        }
        catch { }
    }

    public bool ToggleMemorize(string duaId)
    {
        if (Reviews.ContainsKey(duaId)) { Reviews.Remove(duaId); SaveMemorize(); return false; }
        int today = PrayerEngine.EpochDay(DateTime.Now);
        Reviews[duaId] = new ReviewItem { DuaId = duaId, Box = 1, DueEpochDay = today, LastReviewedEpochDay = 0, AddedEpochDay = today };
        SaveMemorize();
        return true;
    }

    public void GradeMemorize(string duaId, bool remembered)
    {
        if (!Reviews.TryGetValue(duaId, out var r)) return;
        int today = PrayerEngine.EpochDay(DateTime.Now);
        r.Box = remembered ? Math.Min(5, r.Box + 1) : 1;
        r.LastReviewedEpochDay = today;
        r.DueEpochDay = today + ReviewItem.IntervalDays(r.Box);
        SaveMemorize();
    }

    public void SaveMemorize()
    {
        EnsureAppDir();
        try
        {
            var sb = new StringBuilder();
            foreach (var r in Reviews.Values)
                sb.AppendLine($"{r.DuaId}\t{r.Box}\t{r.DueEpochDay}\t{r.LastReviewedEpochDay}\t{r.AddedEpochDay}");
            File.WriteAllText(Path.Combine(AppDir, "MEMORIZE.TXT"), sb.ToString());
        }
        catch { }
    }

    public void ApplyCity(CityRecord c)
    {
        Settings.CityName = c.Name;
        Settings.CityRegion = c.Admin1.Length > 0 ? $"{c.Admin1}, {c.Country}" : c.Country;
        Settings.Latitude = c.Latitude;
        Settings.Longitude = c.Longitude;
        Settings.ElevationM = c.ElevationM;
        Settings.Timezone = c.Timezone;
        Settings.TzOffsetHours = c.TzOffsetHours;
        SaveSettings();
    }
}
