namespace Konversi.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;

    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => T("Konversi", "Konversi");
    public static string Subtitle => T("Konverter Satuan Ilmiah & Mata Uang", "Scientific Unit & Currency Converter");
    public static string ValueLabel => T("Nilai:", "Value:");
    public static string Swap => T("Tukar <->", "Swap <->");
    public static string SaveHist => T("Catat", "Save");
    public static string ExportCsv => T("Ekspor CSV", "Export CSV");
    public static string Categories => T("KATEGORI SATUAN", "UNIT CATEGORIES");
    public static string HistoryTitle => T("RIWAYAT TERAKHIR", "RECENT HISTORY");
    public static string NoHistory => T("Belum ada catatan konversi.", "No conversion history yet.");
    public static string FromUnit => T("DARI SATUAN", "FROM UNIT");
    public static string ToUnit => T("KE SATUAN", "TO UNIT");
    public static string AllMatrix => T("MATRIKS KONVERSI SERENTAK (KLIK UNTUK PILIH TARGET)", "SIMULTANEOUS CONVERSION MATRIX (CLICK TO SET TARGET)");
    public static string FormulaLabel => T("Rumus:", "Formula:");
    public static string QuickValues => T("Nilai Cepat:", "Quick:");
    public static string OfflineRateNote => T("Kurs referensi offline (basis IDR) · Tanpa koneksi internet", "Offline reference rates (IDR base) · Works without internet");
    public static string SiPrecisionNote => T("Presisi ganda IEEE 754 · Standar SI & IEC 80000", "IEEE 754 double precision · SI & IEC 80000 standards");
    public static string InvalidNumber => T("Masukkan angka valid (mis. 100 atau 36.6)", "Enter a valid number (e.g. 100 or 36.6)");
    public static string SavedPrefix => T("Tercatat di riwayat: ", "Saved to history: ");
    public static string ExportedPrefix => T("Diekspor ke ", "Exported to ");
    public static string UnitsSuffix => T(" satuan", " units");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string CategoryName(UnitCategory cat) => cat switch
    {
        UnitCategory.Length => T("Panjang", "Length"),
        UnitCategory.Mass => T("Massa", "Mass"),
        UnitCategory.Temperature => T("Suhu", "Temperature"),
        UnitCategory.Data => T("Data Digital", "Digital Data"),
        UnitCategory.Speed => T("Kecepatan", "Speed"),
        UnitCategory.Currency => T("Mata Uang", "Currency"),
        _ => cat.ToString(),
    };

    public static string CategoryTag(UnitCategory cat) => cat switch
    {
        UnitCategory.Length => "SI · m",
        UnitCategory.Mass => "SI · kg",
        UnitCategory.Temperature => "°C/°F/K",
        UnitCategory.Data => "SI/IEC",
        UnitCategory.Speed => "m/s",
        UnitCategory.Currency => "IDR/FX",
        _ => "",
    };
}
