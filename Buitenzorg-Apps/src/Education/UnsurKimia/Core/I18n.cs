namespace UnsurKimia.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "UnsurKimia";
    public static string Subtitle => T("Tabel Periodik & Kalkulator Massa Molar", "Periodic Table & Molar Mass Calculator");
    public static string TabTable => T("Tabel Periodik", "Periodic Table");
    public static string TabMolar => T("Massa Molar", "Molar Mass");
    public static string ExportCsv => T("Ekspor CSV", "Export CSV");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string FilterAll => T("Semua", "All");
    public static string FilterNonmetal => T("Nonlogam", "Nonmetals");
    public static string FilterAlkali => T("Alkali", "Alkali");
    public static string FilterTransition => T("Transisi", "Transition");
    public static string FilterHalogen => T("Halogen", "Halogens");
    public static string FilterNoble => T("Gas Mulia", "Noble Gas");

    public static string BohrTitle => T("MODEL ATOM BOHR (SKIA)", "BOHR ATOM MODEL (SKIA)");
    public static string AtomicMass => T("Massa Atom", "Atomic Mass");
    public static string Electroneg => T("Keelektronegatifan", "Electronegativity");
    public static string MeltPoint => T("Titik Leleh", "Melting Point");
    public static string BoilPoint => T("Titik Didih", "Boiling Point");
    public static string ElectronCfg => T("KONFIGURASI ELEKTRON", "ELECTRON CONFIGURATION");
    public static string ShellsLabel => T("Kulit K-Q:", "Shells K-Q:");
    public static string UsesTitle => T("KEGUNAAN & FAKTA", "USES & FACTS");
    public static string PeriodLabel => T("Periode", "Period");
    public static string GroupLabel => T("Golongan", "Group");
    public static string CuratedNote => T("50 unsur kunci IUPAC · Periode 1–4 lengkap + logam berat pilihan", "50 key IUPAC elements · Full Periods 1–4 + iconic heavy elements");

    public static string FormulaLabel => T("Rumus Kimia:", "Formula:");
    public static string CalcBtn => T("Hitung", "Calculate");
    public static string PresetsLabel => T("SENYAWA POPULER", "COMMON COMPOUNDS");
    public static string TotalMolar => T("MASSA MOLAR TOTAL", "TOTAL MOLAR MASS");
    public static string CompositionTitle => T("KOMPOSISI PERSENTASE MASSA UNSUR", "ELEMENTAL MASS PERCENTAGE COMPOSITION");
    public static string TotalAtoms => T("Total Atom", "Total Atoms");
    public static string DistinctElems => T("Jenis Unsur", "Elements");
    public static string FormulaError => T("Rumus tidak valid — gunakan simbol IUPAC (mis. H2O, Ca(OH)2, C6H12O6)", "Invalid formula — use IUPAC symbols (e.g. H2O, Ca(OH)2, C6H12O6)");
    public static string ExportedToast => T("Laporan kimia disimpan ke ", "Chemistry report saved to ");

    public static string FamilyName(ElementFamily f) => f switch
    {
        ElementFamily.Nonmetal => T("Nonlogam Reaktif", "Reactive Nonmetal"),
        ElementFamily.NobleGas => T("Gas Mulia", "Noble Gas"),
        ElementFamily.Alkali => T("Logam Alkali", "Alkali Metal"),
        ElementFamily.AlkalineEarth => T("Alkali Tanah", "Alkaline Earth"),
        ElementFamily.Metalloid => T("Metaloid", "Metalloid"),
        ElementFamily.Halogen => T("Halogen", "Halogen"),
        ElementFamily.Transition => T("Logam Transisi", "Transition Metal"),
        ElementFamily.PostTransition => T("Logam Pasca-Transisi", "Post-Transition Metal"),
        ElementFamily.Actinide => T("Aktinida", "Actinide"),
        _ => f.ToString(),
    };

    public static string PhaseName(string phase) => phase switch
    {
        "Gas" => T("Gas", "Gas"),
        "Liquid" => T("Cair", "Liquid"),
        _ => T("Padat", "Solid"),
    };
}
