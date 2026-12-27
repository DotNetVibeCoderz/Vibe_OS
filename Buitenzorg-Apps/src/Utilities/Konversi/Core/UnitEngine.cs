using System.Globalization;
using System.Text;

namespace Konversi.Core;

public enum UnitCategory
{
    Length,
    Mass,
    Temperature,
    Data,
    Speed,
    Currency,
}

public sealed class UnitDef
{
    public string Code { get; }
    public string Symbol { get; }
    public string NameId { get; }
    public string NameEn { get; }
    public double ToBaseFactor { get; } // 0 for affine (Temperature)

    public UnitDef(string code, string symbol, string nameId, string nameEn, double toBaseFactor)
    {
        Code = code;
        Symbol = symbol;
        NameId = nameId;
        NameEn = nameEn;
        ToBaseFactor = toBaseFactor;
    }

    public string Name => I18n.Current == Lang.Id ? NameId : NameEn;
}

public sealed class ConversionRecord
{
    public UnitCategory Category { get; init; }
    public double InputValue { get; init; }
    public string FromCode { get; init; } = "";
    public double OutputValue { get; init; }
    public string ToCode { get; init; } = "";
    public string Summary { get; init; } = "";
}

public sealed class UnitEngine
{
    public static readonly UnitCategory[] AllCategories =
    {
        UnitCategory.Length,
        UnitCategory.Mass,
        UnitCategory.Temperature,
        UnitCategory.Data,
        UnitCategory.Speed,
        UnitCategory.Currency,
    };

    private static readonly Dictionary<UnitCategory, UnitDef[]> UnitsByCat = new()
    {
        [UnitCategory.Length] = new[]
        {
            new UnitDef("m",  "m",  "Meter",       "Meter",       1.0),
            new UnitDef("km", "km", "Kilometer",   "Kilometer",   1000.0),
            new UnitDef("cm", "cm", "Sentimeter",  "Centimeter",  0.01),
            new UnitDef("mm", "mm", "Milimeter",   "Millimeter",  0.001),
            new UnitDef("in", "in", "Inci",        "Inch",        0.0254),
            new UnitDef("ft", "ft", "Kaki",        "Foot",        0.3048),
            new UnitDef("yd", "yd", "Yard",        "Yard",        0.9144),
            new UnitDef("mi", "mi", "Mil",         "Mile",        1609.344),
        },
        [UnitCategory.Mass] = new[]
        {
            new UnitDef("kg", "kg", "Kilogram",    "Kilogram",    1.0),
            new UnitDef("g",  "g",  "Gram",        "Gram",        0.001),
            new UnitDef("mg", "mg", "Miligram",    "Milligram",   0.000001),
            new UnitDef("t",  "t",  "Ton Metrik",  "Metric Ton",  1000.0),
            new UnitDef("lb", "lb", "Pon",         "Pound",       0.45359237),
            new UnitDef("oz", "oz", "Ons",         "Ounce",       0.028349523125),
        },
        [UnitCategory.Temperature] = new[]
        {
            new UnitDef("C",  "°C", "Celsius",     "Celsius",     0),
            new UnitDef("F",  "°F", "Fahrenheit",  "Fahrenheit",  0),
            new UnitDef("K",  "K",  "Kelvin",      "Kelvin",      0),
            new UnitDef("Re", "°Ré","Réaumur",     "Réaumur",     0),
        },
        [UnitCategory.Data] = new[]
        {
            new UnitDef("B",   "B",   "Bita (Byte)",  "Byte",       1.0),
            new UnitDef("bit", "b",   "Bit",          "Bit",        0.125),
            new UnitDef("KB",  "KB",  "Kilobita (SI)","Kilobyte",   1000.0),
            new UnitDef("KiB", "KiB", "Kibibita",     "Kibibyte",   1024.0),
            new UnitDef("MB",  "MB",  "Megabita (SI)","Megabyte",   1_000_000.0),
            new UnitDef("MiB", "MiB", "Mebibita",     "Mebibyte",   1_048_576.0),
            new UnitDef("GB",  "GB",  "Gigabita (SI)","Gigabyte",   1_000_000_000.0),
            new UnitDef("GiB", "GiB", "Gibibita",     "Gibibyte",   1_073_741_824.0),
            new UnitDef("TB",  "TB",  "Terabita (SI)","Terabyte",   1_000_000_000_000.0),
            new UnitDef("TiB", "TiB", "Tebibita",     "Tebibyte",   1_099_511_627_776.0),
        },
        [UnitCategory.Speed] = new[]
        {
            new UnitDef("m/s",  "m/s",  "Meter/detik",  "Meters/sec", 1.0),
            new UnitDef("km/h", "km/h", "Kilometer/jam","Km/hour",    1000.0 / 3600.0),
            new UnitDef("mph",  "mph",  "Mil/jam",      "Miles/hour", 1609.344 / 3600.0),
            new UnitDef("kn",   "kn",   "Knot",         "Knot",       1852.0 / 3600.0),
            new UnitDef("Mach", "Ma",   "Mach (udara)", "Mach (air)", 343.0),
        },
        [UnitCategory.Currency] = new[]
        {
            new UnitDef("IDR", "Rp",  "Rupiah Indonesia",  "Indonesian Rupiah",  1.0),
            new UnitDef("USD", "$",   "Dolar AS",          "US Dollar",          16250.0),
            new UnitDef("EUR", "€",   "Euro",              "Euro",               17650.0),
            new UnitDef("JPY", "¥",   "Yen Jepang",        "Japanese Yen",       106.5),
            new UnitDef("SGD", "S$",  "Dolar Singapura",   "Singapore Dollar",   12120.0),
            new UnitDef("MYR", "RM",  "Ringgit Malaysia",  "Malaysian Ringgit",  3680.0),
            new UnitDef("GBP", "£",   "Pound Sterling",    "British Pound",      20750.0),
            new UnitDef("SAR", "SR",  "Riyal Arab Saudi",  "Saudi Riyal",        4333.0),
        },
    };

    public UnitCategory Category { get; private set; } = UnitCategory.Length;
    public int FromIndex { get; private set; } = 1; // km
    public int ToIndex { get; private set; } = 7;   // mi
    public double InputValue { get; private set; } = 42.195;
    public bool InputValid { get; private set; } = true;
    public List<ConversionRecord> History { get; } = new();

    public UnitEngine()
    {
        // Seed 3 helpful example entries in history so the rail feels rich immediately
        RecordExplicit(UnitCategory.Length, 10, "km", "mi");
        RecordExplicit(UnitCategory.Temperature, 100, "C", "F");
        RecordExplicit(UnitCategory.Currency, 100, "USD", "IDR");
    }

    public UnitDef[] Units => UnitsByCat[Category];
    public UnitDef[] GetUnits(UnitCategory cat) => UnitsByCat[cat];
    public UnitDef FromUnit => Units[FromIndex];
    public UnitDef ToUnit => Units[ToIndex];

    public double[] QuickPresets => Category switch
    {
        UnitCategory.Length => new[] { 1.0, 10.0, 42.195, 100.0 },
        UnitCategory.Mass => new[] { 1.0, 5.0, 75.0, 1000.0 },
        UnitCategory.Temperature => new[] { 0.0, 25.0, 37.0, 100.0 },
        UnitCategory.Data => new[] { 1.0, 512.0, 1024.0, 4096.0 },
        UnitCategory.Speed => new[] { 10.0, 60.0, 100.0, 343.0 },
        UnitCategory.Currency => new[] { 1.0, 100.0, 1000.0, 1000000.0 },
        _ => new[] { 1.0, 10.0, 100.0 },
    };

    public void SelectCategory(UnitCategory cat)
    {
        if (Category == cat) return;
        Category = cat;
        switch (cat)
        {
            case UnitCategory.Length:      FromIndex = 1; ToIndex = 7; InputValue = 42.195; break; // km -> mi
            case UnitCategory.Mass:        FromIndex = 0; ToIndex = 4; InputValue = 75.0;   break; // kg -> lb
            case UnitCategory.Temperature: FromIndex = 0; ToIndex = 1; InputValue = 36.6;   break; // C -> F
            case UnitCategory.Data:        FromIndex = 7; ToIndex = 5; InputValue = 16.0;   break; // GiB -> MiB
            case UnitCategory.Speed:       FromIndex = 1; ToIndex = 2; InputValue = 120.0;  break; // km/h -> mph
            case UnitCategory.Currency:    FromIndex = 1; ToIndex = 0; InputValue = 100.0;  break; // USD -> IDR
        }
        InputValid = true;
    }

    public void SetFromIndex(int idx)
    {
        if (idx >= 0 && idx < Units.Length) FromIndex = idx;
    }

    public void SetToIndex(int idx)
    {
        if (idx >= 0 && idx < Units.Length) ToIndex = idx;
    }

    public bool TrySetFromCode(string code)
    {
        var idx = FindCode(Units, code);
        if (idx < 0) return false;
        FromIndex = idx;
        return true;
    }

    public bool TrySetToCode(string code)
    {
        var idx = FindCode(Units, code);
        if (idx < 0) return false;
        ToIndex = idx;
        return true;
    }

    public void Swap()
    {
        (FromIndex, ToIndex) = (ToIndex, FromIndex);
    }

    public bool TryParseInput(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            InputValue = 0;
            InputValid = true;
            return true;
        }
        var norm = raw.Trim().Replace(',', '.').Replace(" ", "");
        if (double.TryParse(norm, NumberStyles.Float, CultureInfo.InvariantCulture, out var val) && double.IsFinite(val))
        {
            InputValue = val;
            InputValid = true;
            return true;
        }
        InputValid = false;
        return false;
    }

    public void SetValue(double v)
    {
        InputValue = v;
        InputValid = true;
    }

    public double CurrentResult => Convert(Category, InputValue, FromUnit.Code, ToUnit.Code);

    public static double Convert(UnitCategory cat, double value, string fromCode, string toCode)
    {
        if (string.Equals(fromCode, toCode, StringComparison.OrdinalIgnoreCase))
            return value;

        if (cat == UnitCategory.Temperature)
        {
            double c = fromCode.ToUpperInvariant() switch
            {
                "C"  => value,
                "F"  => (value - 32.0) * 5.0 / 9.0,
                "K"  => value - 273.15,
                "RE" => value * 1.25,
                _    => value,
            };
            return toCode.ToUpperInvariant() switch
            {
                "C"  => c,
                "F"  => c * 9.0 / 5.0 + 32.0,
                "K"  => c + 273.15,
                "RE" => c * 0.8,
                _    => c,
            };
        }

        var list = UnitsByCat[cat];
        var f = FindUnit(list, fromCode);
        var t = FindUnit(list, toCode);
        if (f == null || t == null) return value;
        return value * (f.ToBaseFactor / t.ToBaseFactor);
    }

    public string DescribeFormula()
    {
        if (FromUnit.Code == ToUnit.Code)
            return $"1 {FromUnit.Symbol} = 1 {ToUnit.Symbol}";

        if (Category == UnitCategory.Temperature)
        {
            return (FromUnit.Code, ToUnit.Code) switch
            {
                ("C", "F")  => "(°C × 9/5) + 32",
                ("F", "C")  => "(°F − 32) × 5/9",
                ("C", "K")  => "°C + 273.15",
                ("K", "C")  => "K − 273.15",
                ("C", "Re") => "°C × 4/5",
                ("Re", "C") => "°Ré × 5/4",
                _           => $"{FromUnit.Symbol} → °C → {ToUnit.Symbol}",
            };
        }

        double ratio = FromUnit.ToBaseFactor / ToUnit.ToBaseFactor;
        return $"1 {FromUnit.Symbol} = {FormatNumber(ratio)} {ToUnit.Symbol}";
    }

    public ConversionRecord RecordCurrent()
    {
        var outVal = CurrentResult;
        var rec = new ConversionRecord
        {
            Category = Category,
            InputValue = InputValue,
            FromCode = FromUnit.Code,
            OutputValue = outVal,
            ToCode = ToUnit.Code,
            Summary = $"{FormatNumber(InputValue)} {FromUnit.Symbol} = {FormatNumber(outVal)} {ToUnit.Symbol}",
        };
        History.Insert(0, rec);
        if (History.Count > 16) History.RemoveAt(History.Count - 1);
        return rec;
    }

    private void RecordExplicit(UnitCategory cat, double val, string fromCode, string toCode)
    {
        var list = UnitsByCat[cat];
        var f = FindUnit(list, fromCode)!;
        var t = FindUnit(list, toCode)!;
        var res = Convert(cat, val, fromCode, toCode);
        History.Add(new ConversionRecord
        {
            Category = cat,
            InputValue = val,
            FromCode = f.Code,
            OutputValue = res,
            ToCode = t.Code,
            Summary = $"{FormatNumber(val)} {f.Symbol} = {FormatNumber(res)} {t.Symbol}",
        });
    }

    public string ExportHistoryCsv(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Category,Input,FromUnit,Output,ToUnit");
        foreach (var h in History)
        {
            sb.Append(h.Category).Append(',')
              .Append(h.InputValue.ToString("G15", CultureInfo.InvariantCulture)).Append(',')
              .Append(h.FromCode).Append(',')
              .Append(h.OutputValue.ToString("G15", CultureInfo.InvariantCulture)).Append(',')
              .AppendLine(h.ToCode);
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public static string FormatNumber(double v)
    {
        if (!double.IsFinite(v)) return "—";
        if (Math.Abs(v) < 1e-12) return "0";
        double abs = Math.Abs(v);
        if (abs >= 1e10 || abs < 1e-5)
            return v.ToString("0.####E+0", CultureInfo.InvariantCulture);
        if (abs >= 1000)
            return v.ToString("#,##0.##", CultureInfo.InvariantCulture);
        if (abs >= 1)
            return v.ToString("0.####", CultureInfo.InvariantCulture);
        return v.ToString("0.######", CultureInfo.InvariantCulture);
    }

    public static bool TryParseCategory(string name, out UnitCategory cat)
    {
        switch (name.Trim().ToLowerInvariant())
        {
            case "length": case "panjang": cat = UnitCategory.Length; return true;
            case "mass": case "massa": cat = UnitCategory.Mass; return true;
            case "temp": case "temperature": case "suhu": cat = UnitCategory.Temperature; return true;
            case "data": case "digital": cat = UnitCategory.Data; return true;
            case "speed": case "kecepatan": cat = UnitCategory.Speed; return true;
            case "currency": case "fx": case "uang": cat = UnitCategory.Currency; return true;
            default: cat = UnitCategory.Length; return false;
        }
    }

    private static int FindCode(UnitDef[] arr, string code)
    {
        for (int i = 0; i < arr.Length; i++)
            if (string.Equals(arr[i].Code, code, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static UnitDef FindUnit(UnitDef[] arr, string code)
    {
        int i = FindCode(arr, code);
        return i >= 0 ? arr[i] : null;
    }
}
