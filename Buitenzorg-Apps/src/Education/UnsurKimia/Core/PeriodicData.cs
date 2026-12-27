using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace UnsurKimia.Core;

public enum ElementFamily
{
    Nonmetal,
    NobleGas,
    Alkali,
    AlkalineEarth,
    Metalloid,
    Halogen,
    Transition,
    PostTransition,
    Actinide,
}

public sealed class ElementInfo
{
    public int Z { get; init; }
    public string Symbol { get; init; } = "";
    public string NameId { get; init; } = "";
    public string NameEn { get; init; } = "";
    public double Mass { get; init; }
    public int Row { get; init; }  // 1..7 (Row 7 includes U in col 4 for clean 7x18 grid)
    public int Col { get; init; }  // 1..18
    public ElementFamily Family { get; init; }
    public string Phase { get; init; } = "Solid";
    public double Electronegativity { get; init; } // 0 if N/A
    public double MeltK { get; init; }
    public double BoilK { get; init; }
    public string Config { get; init; } = "";
    public int[] Shells { get; init; } = Array.Empty<int>();
    public string UsesId { get; init; } = "";
    public string UsesEn { get; init; } = "";

    public string Name => I18n.IsEn ? NameEn : NameId;
    public string Uses => I18n.IsEn ? UsesEn : UsesId;
}

public sealed class MolarPart
{
    public ElementInfo Element { get; init; }
    public int Count { get; init; }
    public double SubtotalMass { get; init; }
    public double Percent { get; init; }
}

public sealed class MolarResult
{
    public bool Ok { get; init; }
    public string Formula { get; init; } = "";
    public string Error { get; init; } = "";
    public double TotalMass { get; init; }
    public int TotalAtoms { get; init; }
    public List<MolarPart> Parts { get; init; } = new();
}

public static class PeriodicData
{
    public static readonly ElementInfo[] Elements = BuildElements();
    private static readonly Dictionary<string, ElementInfo> BySymbol;
    private static readonly Dictionary<int, ElementInfo> ByZ;

    static PeriodicData()
    {
        BySymbol = new Dictionary<string, ElementInfo>(StringComparer.Ordinal);
        ByZ = new Dictionary<int, ElementInfo>();
        foreach (var e in Elements)
        {
            BySymbol[e.Symbol] = e;
            ByZ[e.Z] = e;
        }
    }

    public static ElementInfo FindByZ(int z) => ByZ.TryGetValue(z, out var e) ? e : null;
    public static ElementInfo FindBySymbol(string sym) => !string.IsNullOrEmpty(sym) && BySymbol.TryGetValue(sym, out var e) ? e : null;

    public static ElementInfo FindByQuery(string q)
    {
        if (string.IsNullOrWhiteSpace(q)) return null;
        if (int.TryParse(q, out int z)) return FindByZ(z);
        foreach (var e in Elements)
            if (string.Equals(e.Symbol, q, StringComparison.OrdinalIgnoreCase))
                return e;
        return null;
    }

    public static int FamilyColor(ElementFamily f) => f switch
    {
        ElementFamily.Nonmetal       => 0x10B981,
        ElementFamily.NobleGas       => 0xA855F7,
        ElementFamily.Alkali         => 0xF43F5E,
        ElementFamily.AlkalineEarth  => 0xF97316,
        ElementFamily.Metalloid      => 0x14B8A6,
        ElementFamily.Halogen        => 0xEAB308,
        ElementFamily.Transition     => 0x38BDF8,
        ElementFamily.PostTransition => 0x6366F1,
        ElementFamily.Actinide       => 0xEC4899,
        _                            => 0x64748B,
    };

    private static ElementInfo E(int z, string sym, string id, string en, double mass, int r, int c,
        ElementFamily fam, string phase, double eneg, double melt, double boil, string cfg, int[] shells, string uId, string uEn) => new()
    {
        Z = z, Symbol = sym, NameId = id, NameEn = en, Mass = mass, Row = r, Col = c,
        Family = fam, Phase = phase, Electronegativity = eneg, MeltK = melt, BoilK = boil,
        Config = cfg, Shells = shells, UsesId = uId, UsesEn = uEn,
    };

    private static ElementInfo[] BuildElements() => new[]
    {
        // Period 1
        E(1,  "H",  "Hidrogen",   "Hydrogen",   1.008,   1, 1,  ElementFamily.Nonmetal,      "Gas",    2.20, 14.0,   20.3,   "1s1",                     new[]{1},                 "Bahan bakar roket, sintesis amonia, sel bahan bakar bersih.", "Rocket fuel, ammonia synthesis, clean fuel cells."),
        E(2,  "He", "Helium",     "Helium",     4.0026,  1, 18, ElementFamily.NobleGas,      "Gas",    0.00, 0.95,   4.2,    "1s2",                     new[]{2},                 "Pendingin kriogenik magnet MRI dan balon penelitian atmosfer.", "Cryogenic MRI magnet cooling and weather balloons."),
        // Period 2
        E(3,  "Li", "Litium",     "Lithium",    6.94,    2, 1,  ElementFamily.Alkali,        "Solid",  0.98, 453.7,  1603,   "[He] 2s1",                new[]{2,1},               "Baterai isi ulang EV & perangkat portabel, kaca tahan panas.", "Rechargeable EV & mobile batteries, heat-resistant glass."),
        E(4,  "Be", "Berilium",   "Beryllium",  9.0122,  2, 2,  ElementFamily.AlkalineEarth, "Solid",  1.57, 1560,   2742,   "[He] 2s2",                new[]{2,2},               "Paduan dirgantara ringan dan jendela tabung sinar-X.", "Lightweight aerospace alloys and X-ray tube windows."),
        E(5,  "B",  "Boron",      "Boron",      10.81,   2, 13, ElementFamily.Metalloid,     "Solid",  2.04, 2349,   4200,   "[He] 2s2 2p1",            new[]{2,3},               "Kaca borosilikat laboratorium, fiberglass, semikonduktor.", "Laboratory borosilicate glass, fiberglass, semiconductor doping."),
        E(6,  "C",  "Karbon",     "Carbon",     12.011,  2, 14, ElementFamily.Nonmetal,      "Solid",  2.55, 3823,   4098,   "[He] 2s2 2p2",            new[]{2,4},               "Tulang punggung kimia organik, intan, grafit, serat karbon.", "Backbone of organic life, diamond, graphite, carbon fiber."),
        E(7,  "N",  "Nitrogen",   "Nitrogen",   14.007,  2, 15, ElementFamily.Nonmetal,      "Gas",    3.04, 63.2,   77.4,   "[He] 2s2 2p3",            new[]{2,5},               "78% atmosfer Bumi, pupuk pertanian, pengawetan kriogenik.", "78% of Earth's atmosphere, fertilizers, cryo-preservation."),
        E(8,  "O",  "Oksigen",    "Oxygen",     15.999,  2, 16, ElementFamily.Nonmetal,      "Gas",    3.44, 54.4,   90.2,   "[He] 2s2 2p4",            new[]{2,6},               "Respirasi makhluk hidup, pembuatan baja, oksidator roket.", "Biological respiration, steelmaking, rocket oxidizer."),
        E(9,  "F",  "Fluorin",    "Fluorine",   18.998,  2, 17, ElementFamily.Halogen,       "Gas",    3.98, 53.5,   85.0,   "[He] 2s2 2p5",            new[]{2,7},               "Pasta gigi pencegah karies, polimer PTFE (Teflon), etsa chip.", "Dental fluoride, PTFE (Teflon) coatings, silicon etching."),
        E(10, "Ne", "Neon",       "Neon",       20.180,  2, 18, ElementFamily.NobleGas,      "Gas",    0.00, 24.6,   27.1,   "[He] 2s2 2p6",            new[]{2,8},               "Lampu papan reklame bercahaya merah-jingga & laser He-Ne.", "Glowing reddish-orange signage and He-Ne gas lasers."),
        // Period 3
        E(11, "Na", "Natrium",    "Sodium",     22.990,  3, 1,  ElementFamily.Alkali,        "Solid",  0.93, 371.0,  1156,   "[Ne] 3s1",                new[]{2,8,1},             "Garam dapur (NaCl), lampu jalan natrium, pendingin reaktor.", "Table salt (NaCl), sodium-vapor lamps, heat exchangers."),
        E(12, "Mg", "Magnesium",  "Magnesium",  24.305,  3, 2,  ElementFamily.AlkalineEarth, "Solid",  1.31, 923,    1363,   "[Ne] 3s2",                new[]{2,8,2},             "Inti klorofil tumbuhan, paduan laptop & rangka otomotif ringan.", "Chlorophyll core in plants, ultra-light laptop & auto alloys."),
        E(13, "Al", "Aluminium",  "Aluminum",   26.982,  3, 13, ElementFamily.PostTransition,"Solid",  1.61, 933.5,  2792,   "[Ne] 3s2 3p1",            new[]{2,8,3},             "Badan pesawat terbang, kemasan minuman, kabel transmisi.", "Aircraft fuselages, recyclable packaging, power lines."),
        E(14, "Si", "Silikon",    "Silicon",    28.085,  3, 14, ElementFamily.Metalloid,     "Solid",  1.90, 1687,   3538,   "[Ne] 3s2 3p2",            new[]{2,8,4},             "Wafer mikroprosesor, panel surya fotovoltaik, kaca optik.", "Microprocessor wafers, solar photovoltaic cells, optical glass."),
        E(15, "P",  "Fosfor",     "Phosphorus", 30.974,  3, 15, ElementFamily.Nonmetal,      "Solid",  2.19, 317.3,  553.7,  "[Ne] 3s2 3p3",            new[]{2,8,5},             "Rantai DNA & ATP sel, pupuk fosfat, pemantik korek api.", "DNA & cellular ATP backbone, fertilizers, safety matches."),
        E(16, "S",  "Belerang",   "Sulfur",     32.06,   3, 16, ElementFamily.Nonmetal,      "Solid",  2.58, 388.4,  717.8,  "[Ne] 3s2 3p4",            new[]{2,8,6},             "Asam sulfat industri, vulkanisasi karet ban, obat kulit.", "Industrial sulfuric acid, tire rubber vulcanization."),
        E(17, "Cl", "Klorin",     "Chlorine",   35.45,   3, 17, ElementFamily.Halogen,       "Gas",    3.16, 171.6,  239.1,  "[Ne] 3s2 3p5",            new[]{2,8,7},             "Desinfeksi air minum bersih, pipa PVC, bahan kimia farmasi.", "Clean drinking water disinfection, PVC pipes, pharma."),
        E(18, "Ar", "Argon",      "Argon",      39.948,  3, 18, ElementFamily.NobleGas,      "Gas",    0.00, 83.8,   87.3,   "[Ne] 3s2 3p6",            new[]{2,8,8},             "Gas pelindung pengelasan TIG/MIG & jendela kaca insulasi.", "Inert shielding gas for welding and insulated glass windows."),
        // Period 4 (complete 19..36!)
        E(19, "K",  "Kalium",     "Potassium",  39.098,  4, 1,  ElementFamily.Alkali,        "Solid",  0.82, 336.7,  1032,   "[Ar] 4s1",                new[]{2,8,8,1},           "Elektrolit saraf & jantung, pupuk NPK pertanian global.", "Nerve & heart electrolyte, essential NPK agricultural fertilizer."),
        E(20, "Ca", "Kalsium",    "Calcium",    40.078,  4, 2,  ElementFamily.AlkalineEarth, "Solid",  1.00, 1115,   1757,   "[Ar] 4s2",                new[]{2,8,8,2},           "Struktur tulang & gigi, semen konstruksi, batu kapur.", "Bone & teeth structure, Portland cement, limestone."),
        E(21, "Sc", "Skandium",   "Scandium",   44.956,  4, 3,  ElementFamily.Transition,    "Solid",  1.36, 1814,   3109,   "[Ar] 3d1 4s2",            new[]{2,8,9,2},           "Paduan aluminium-skandium super kuat untuk rangka pesawat.", "High-strength aluminum-scandium aerospace frames."),
        E(22, "Ti", "Titanium",   "Titanium",   47.867,  4, 4,  ElementFamily.Transition,    "Solid",  1.54, 1941,   3560,   "[Ar] 3d2 4s2",            new[]{2,8,10,2},          "Implan medis biokompatibel, mesin jet, pigmen putih TiO2.", "Biocompatible medical implants, jet engines, TiO2 pigment."),
        E(23, "V",  "Vanadium",   "Vanadium",   50.942,  4, 5,  ElementFamily.Transition,    "Solid",  1.63, 2183,   3680,   "[Ar] 3d3 4s2",            new[]{2,8,11,2},          "Baja perkakas tahan guncangan dan baterai aliran redoks.", "Shock-resistant tool steel and redox flow grid batteries."),
        E(24, "Cr", "Kromium",    "Chromium",   51.996,  4, 6,  ElementFamily.Transition,    "Solid",  1.66, 2180,   2944,   "[Ar] 3d5 4s1",            new[]{2,8,13,1},          "Baja tahan karat (stainless steel) & pelapis anti korosi.", "Stainless steel metallurgy and corrosion-resistant plating."),
        E(25, "Mn", "Mangan",     "Manganese",  54.938,  4, 7,  ElementFamily.Transition,    "Solid",  1.55, 1519,   2334,   "[Ar] 3d5 4s2",            new[]{2,8,13,2},          "Penguat baja rel kereta api dan katoda baterai alkalin.", "Railway steel toughener and alkaline/Li-ion battery cathodes."),
        E(26, "Fe", "Besi",       "Iron",       55.845,  4, 8,  ElementFamily.Transition,    "Solid",  1.83, 1811,   3134,   "[Ar] 3d6 4s2",            new[]{2,8,14,2},          "Logam konstruksi utama baja, hemoglobin pengangkut oksigen.", "Primary structural steel metal, blood hemoglobin oxygen carrier."),
        E(27, "Co", "Kobalt",     "Cobalt",     58.933,  4, 9,  ElementFamily.Transition,    "Solid",  1.88, 1768,   3200,   "[Ar] 3d7 4s2",            new[]{2,8,15,2},          "Superaloi turbin gas, magnet permanen, pigmen biru kobalt.", "Gas-turbine superalloys, strong magnets, cobalt-blue glass."),
        E(28, "Ni", "Nikel",      "Nickel",     58.693,  4, 10, ElementFamily.Transition,    "Solid",  1.91, 1728,   3186,   "[Ar] 3d8 4s2",            new[]{2,8,16,2},          "Katoda baterai EV (Indonesia produsen utama), baja tahan karat.", "EV battery cathodes (key Indonesian mineral), stainless steel."),
        E(29, "Cu", "Tembaga",    "Copper",     63.546,  4, 11, ElementFamily.Transition,    "Solid",  1.90, 1358,   2835,   "[Ar] 3d10 4s1",           new[]{2,8,18,1},          "Kabel listrik, jalur PCB elektronik, pendingin CPU, perunggu.", "Electrical wiring, PCB traces, CPU heatsinks, bronze alloys."),
        E(30, "Zn", "Seng",       "Zinc",       65.38,   4, 12, ElementFamily.Transition,    "Solid",  1.65, 692.7,  1180,   "[Ar] 3d10 4s2",           new[]{2,8,18,2},          "Galvanisasi baja anti-karat, paduan kuningan, nutrisi imun.", "Anti-rust steel galvanizing, brass alloys, immune nutrition."),
        E(31, "Ga", "Galium",     "Gallium",    69.723,  4, 13, ElementFamily.PostTransition,"Solid",  1.81, 302.9,  2477,   "[Ar] 3d10 4s2 4p1",       new[]{2,8,18,3},          "Semikonduktor GaN pengisi daya cepat & LED biru-putih.", "GaN fast-charger semiconductors and high-efficiency LEDs."),
        E(32, "Ge", "Germanium",  "Germanium",  72.630,  4, 14, ElementFamily.Metalloid,     "Solid",  2.01, 1211,   3106,   "[Ar] 3d10 4s2 4p2",       new[]{2,8,18,4},          "Serat optik kecepatan tinggi dan lensa kamera inframerah.", "High-speed fiber optics and thermal infrared camera lenses."),
        E(33, "As", "Arsenik",    "Arsenic",    74.922,  4, 15, ElementFamily.Metalloid,     "Solid",  2.18, 1090,   887,    "[Ar] 3d10 4s2 4p3",       new[]{2,8,18,5},          "Chip frekuensi radio GaAs dan laser semikonduktor.", "High-frequency GaAs RF chips and semiconductor diode lasers."),
        E(34, "Se", "Selenium",   "Selenium",   78.971,  4, 16, ElementFamily.Nonmetal,      "Solid",  2.55, 494,    958,    "[Ar] 3d10 4s2 4p4",       new[]{2,8,18,6},          "Panel surya film tipis CIGS, fotokonduktor, antioksidan mikro.", "CIGS thin-film solar cells, photoconductors, trace nutrient."),
        E(35, "Br", "Bromin",     "Bromine",    79.904,  4, 17, ElementFamily.Halogen,       "Liquid", 2.96, 265.8,  332.0,  "[Ar] 3d10 4s2 4p5",       new[]{2,8,18,7},          "Penghambat api elektronik, sanitasi air, kimia fotografi.", "Flame retardants in electronics, water treatment, optics."),
        E(36, "Kr", "Kripton",    "Krypton",    83.798,  4, 18, ElementFamily.NobleGas,      "Gas",    3.00, 115.8,  119.9,  "[Ar] 3d10 4s2 4p6",       new[]{2,8,18,8},          "Lampu kilat fotografi berkecepatan tinggi & laser excimer.", "High-speed photography flashes and lithography excimer lasers."),
        // Iconic Heavy Elements across Periods 5, 6, 7 (14 elements -> total 50!)
        E(47, "Ag", "Perak",      "Silver",     107.868, 5, 11, ElementFamily.Transition,    "Solid",  1.93, 1235,   2435,   "[Kr] 4d10 5s1",           new[]{2,8,18,18,1},       "Konduktor listrik terbaik di alam, panel surya, cermin presisi.", "Highest electrical conductivity of any element, solar paste, mirrors."),
        E(50, "Sn", "Timah",      "Tin",        118.710, 5, 14, ElementFamily.PostTransition,"Solid",  1.96, 505.1,  2875,   "[Kr] 4d10 5s2 5p2",       new[]{2,8,18,18,4},       "Solder elektronik bebas timbal (Bangka Belitung), pelapis kaleng.", "Lead-free electronics solder (key Bangka Belitung mineral), tinplate."),
        E(53, "I",  "Iodin",      "Iodine",     126.904, 5, 17, ElementFamily.Halogen,       "Solid",  2.66, 386.9,  457.4,  "[Kr] 4d10 5s2 5p5",       new[]{2,8,18,18,7},       "Hormon tiroid dalam garam beryodium, antiseptik medis, layar LCD.", "Thyroid health in iodized salt, medical antiseptics, LCD polarizers."),
        E(54, "Xe", "Xenon",      "Xenon",      131.293, 5, 18, ElementFamily.NobleGas,      "Gas",    2.60, 161.4,  165.0,  "[Kr] 4d10 5s2 5p6",       new[]{2,8,18,18,8},       "Propulsi pendorong ion satelit ruang angkasa & lampu proyektor.", "Spacecraft Hall-effect ion thrusters and cinema projector lamps."),
        E(55, "Cs", "Sesium",     "Cesium",     132.905, 6, 1,  ElementFamily.Alkali,        "Solid",  0.79, 301.6,  944,    "[Xe] 6s1",                new[]{2,8,18,18,8,1},     "Standar definisi 1 detik SI pada jam atom GPS super presisi.", "Defines the SI second in ultra-precise GPS atomic clocks."),
        E(56, "Ba", "Barium",     "Barium",     137.327, 6, 2,  ElementFamily.AlkalineEarth, "Solid",  0.89, 1000,   2170,   "[Xe] 6s2",                new[]{2,8,18,18,8,2},     "Media kontras pencitraan medis sinar-X dan kembang api hijau.", "Medical X-ray gastrointestinal imaging and green pyrotechnics."),
        E(74, "W",  "Wolfram",    "Tungsten",   183.84,  6, 6,  ElementFamily.Transition,    "Solid",  2.36, 3695,   5828,   "[Xe] 4f14 5d4 6s2",       new[]{2,8,18,32,12,2},    "Titik leleh tertinggi semua logam; mata bor karbida & filamen.", "Highest melting point of all metals; carbide drills & filaments."),
        E(78, "Pt", "Platina",    "Platinum",   195.084, 6, 10, ElementFamily.Transition,    "Solid",  2.28, 2041,   4098,   "[Xe] 4f14 5d9 6s1",       new[]{2,8,18,32,17,1},    "Katalis sel bahan bakar hidrogen, konverter katalitik, sensor.", "Hydrogen fuel-cell catalyst, catalytic converters, lab sensors."),
        E(79, "Au", "Emas",       "Gold",       196.967, 6, 11, ElementFamily.Transition,    "Solid",  2.54, 1337,   3129,   "[Xe] 4f14 5d10 6s1",      new[]{2,8,18,32,18,1},    "Konektor mikrochip bebas oksidasi, perisai termal satelit, cadangan nilai.", "Corrosion-free microchip contacts, spacecraft thermal foil, bullion."),
        E(80, "Hg", "Raksa",      "Mercury",    200.592, 6, 12, ElementFamily.Transition,    "Liquid", 2.00, 234.3,  629.9,  "[Xe] 4f14 5d10 6s2",      new[]{2,8,18,32,18,2},    "Satu-satunya logam cair pada suhu ruang; barometer & lampu UV.", "Only metal liquid at room temperature; barometers & UV lamps."),
        E(82, "Pb", "Timbal",     "Lead",       207.2,   6, 14, ElementFamily.PostTransition,"Solid",  2.33, 600.6,  2022,   "[Xe] 4f14 5d10 6s2 6p2",  new[]{2,8,18,32,18,4},    "Perisai radiasi ruang sinar-X medis dan baterai aki otomotif.", "Medical X-ray radiation shielding and automotive lead-acid batteries."),
        E(86, "Rn", "Radon",      "Radon",      222.0,   6, 18, ElementFamily.NobleGas,      "Gas",    0.00, 202.0,  211.5,  "[Xe] 4f14 5d10 6s2 6p6",  new[]{2,8,18,32,18,8},    "Gas mulia radioaktif alami untuk studi geologi & deteksi sesar.", "Natural radioactive noble gas studied in geology & fault tracking."),
        E(88, "Ra", "Radium",     "Radium",     226.0,   7, 2,  ElementFamily.AlkalineEarth, "Solid",  0.90, 973,    2010,   "[Rn] 7s2",                new[]{2,8,18,32,18,8,2},  "Sejarah penemuan radioaktivitas Marie Curie; radioterapi target.", "Historic radioactivity discovery by Marie Curie; targeted radiotherapy."),
        E(92, "U",  "Uranium",    "Uranium",    238.029, 7, 4,  ElementFamily.Actinide,      "Solid",  1.38, 1405,   4404,   "[Rn] 5f3 6d1 7s2",        new[]{2,8,18,32,21,9,2},  "Bahan bakar reaktor PLTN energi rendah karbon & penanggalan batuan.", "Low-carbon nuclear fission fuel and radiometric rock dating."),
    };

    public static MolarResult CalculateMolarMass(string formula)
    {
        if (string.IsNullOrWhiteSpace(formula))
            return new MolarResult { Ok = false, Formula = formula ?? "", Error = I18n.FormulaError };

        string clean = formula.Replace(" ", "");
        int pos = 0;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!ParseGroup(clean, ref pos, counts, false) || pos != clean.Length || counts.Count == 0)
            return new MolarResult { Ok = false, Formula = clean, Error = I18n.FormulaError };

        double total = 0;
        int totalAtoms = 0;
        var parts = new List<MolarPart>();
        foreach (var kv in counts)
        {
            var el = FindBySymbol(kv.Key);
            if (el == null)
                return new MolarResult { Ok = false, Formula = clean, Error = I18n.FormulaError };
            double sub = el.Mass * kv.Value;
            total += sub;
            totalAtoms += kv.Value;
            parts.Add(new MolarPart { Element = el, Count = kv.Value, SubtotalMass = sub });
        }

        // Compute % and sort descending by mass contribution
        for (int i = 0; i < parts.Count; i++)
        {
            var pt = parts[i];
            parts[i] = new MolarPart
            {
                Element = pt.Element,
                Count = pt.Count,
                SubtotalMass = pt.SubtotalMass,
                Percent = total > 0 ? (pt.SubtotalMass / total) * 100.0 : 0,
            };
        }
        parts.Sort((a, b) => b.SubtotalMass.CompareTo(a.SubtotalMass));

        return new MolarResult
        {
            Ok = true,
            Formula = clean,
            TotalMass = total,
            TotalAtoms = totalAtoms,
            Parts = parts,
        };
    }

    private static bool ParseGroup(string s, ref int pos, Dictionary<string, int> acc, bool expectClose)
    {
        while (pos < s.Length)
        {
            char ch = s[pos];
            if (ch == ')')
            {
                if (!expectClose) return false;
                pos++;
                return true;
            }
            if (ch == '(')
            {
                pos++;
                var inner = new Dictionary<string, int>(StringComparer.Ordinal);
                if (!ParseGroup(s, ref pos, inner, true) || inner.Count == 0) return false;
                int mult = ReadNumber(s, ref pos);
                foreach (var kv in inner)
                    acc[kv.Key] = acc.GetValueOrDefault(kv.Key) + kv.Value * mult;
                continue;
            }
            if (char.IsUpper(ch))
            {
                int start = pos++;
                while (pos < s.Length && char.IsLower(s[pos])) pos++;
                string sym = s.Substring(start, pos - start);
                if (FindBySymbol(sym) == null) return false;
                int count = ReadNumber(s, ref pos);
                acc[sym] = acc.GetValueOrDefault(sym) + count;
                continue;
            }
            return false;
        }
        return !expectClose;
    }

    private static int ReadNumber(string s, ref int pos)
    {
        int start = pos;
        while (pos < s.Length && char.IsDigit(s[pos])) pos++;
        if (pos == start) return 1;
        return int.TryParse(s.Substring(start, pos - start), out int n) && n > 0 ? n : 1;
    }

    public static string ExportReportCsv(string path, ElementInfo selected, MolarResult molar)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# UnsurKimia Chemistry Report");
        sb.AppendLine($"SelectedElement,{selected.Z},{selected.Symbol},{selected.NameEn},{selected.Mass.ToString("0.####", CultureInfo.InvariantCulture)},{selected.Config}");
        if (molar != null && molar.Ok)
        {
            sb.AppendLine($"MolarFormula,{molar.Formula},{molar.TotalMass.ToString("0.####", CultureInfo.InvariantCulture)} g/mol,{molar.TotalAtoms} atoms");
            sb.AppendLine("Symbol,Element,Count,SubtotalMass,Percent");
            foreach (var p in molar.Parts)
            {
                sb.Append(p.Element.Symbol).Append(',')
                  .Append(p.Element.NameEn).Append(',')
                  .Append(p.Count).Append(',')
                  .Append(p.SubtotalMass.ToString("0.####", CultureInfo.InvariantCulture)).Append(',')
                  .AppendLine(p.Percent.ToString("0.00", CultureInfo.InvariantCulture));
            }
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
