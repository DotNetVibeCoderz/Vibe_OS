using System.Text;

namespace HomeFixAI;

internal sealed record FixCase(
    string CategoryId, string CategoryEn,
    string SymptomId, string SymptomEn,
    string SafetyId, string SafetyEn,
    string CauseId, string CauseEn,
    string ToolsId, string ToolsEn,
    string StepsId, string StepsEn,
    string DiyCost, string ProCost, bool CallPro);

internal static class RepairGuide
{
    internal static readonly FixCase[] Cases =
    {
        new("AC / Pendingin", "AC / Cooling",
            "AC kurang dingin & muncul kode E1 / air menetes", "AC not cooling & E1 code / indoor water drip",
            "WAJIB: Matikan MCB AC sebelum membuka tutup filter indoor!", "SAFETY: Switch off AC breaker before opening indoor cover!",
            "Filter udara kotor tebal, saluran drainase tersumbat lendir, atau sensor termistor E1 longgar.",
            "Clogged air filter, blocked condensate drain line, or loose E1 indoor thermistor.",
            "Obeng +, lap mikrofiber, kuas halus, ember air, selang semprot kecil",
            "Phillips screwdriver, microfiber cloth, soft brush, bucket, drain flush tube",
            "1. Matikan MCB AC. 2. Lepas & cuci filter dengan air mengalir, keringkan total. 3. Bilas selang pembuangan air. 4. Bila tetap E1/freon rendah, panggil teknisi bersertifikat.",
            "1. Turn off AC breaker. 2. Remove & rinse mesh filters, air dry fully. 3. Flush condensate drain pipe. 4. If E1 persists or coil ices up, call HVAC technician.",
            "Rp 15.000", "Rp 150.000 - 350.000", false),
        new("Listrik / MCB", "Electrical / Breaker",
            "MCB utama sering turun saat menyalakan pompa / setrika", "Main breaker trips when turning on pump or iron",
            "BAHAYA SENGATAN! Jangan sentuh busbar basah; jangan pernah menjumper MCB.", "SHOCK HAZARD! Never touch live busbars or bypass a tripping breaker.",
            "Beban puncak melebihi daya terpasang (overload) atau kebocoran arus (ELCB/ground fault) di stopkontak lembap.",
            "Peak load exceeds breaker rating (overload) or earth leakage in damp socket/appliance.",
            "Tespen non-kontak, senter, daftar daya watt peralatan",
            "Non-contact voltage tester, flashlight, appliance wattage list",
            "1. Cabut semua peralatan berdaya besar. 2. Naikkan MCB kembali. 3. Colokkan alat satu per satu untuk menemukan pemicu. 4. Jika MCB langsung turun tanpa beban, hubungi instalatir resmi.",
            "1. Unplug high-wattage appliances. 2. Reset breaker firmly. 3. Plug devices back one by one to isolate fault. 4. If breaker trips with zero load, call a licensed electrician.",
            "Rp 0 (Audit)", "Rp 200.000 - 450.000", true),
        new("Pipa & Keran", "Plumbing / Faucet",
            "Keran wastafel menetes terus meski sudah ditutup rapat", "Sink faucet keeps dripping even when tightly shut",
            "Tutup katup utama (stop kran) di bawah wastafel sebelum membongkar keran!", "Turn off under-sink shutoff valve before loosening faucet nut!",
            "Seal karet/O-ring atau cartridge keramik aus akibat kerak mineral air.",
            "Worn rubber washer/O-ring or ceramic cartridge scored by mineral scale.",
            "Kunci inggris, obeng -, seal tape PTFE, karet seal / cartridge baru",
            "Adjustable wrench, flathead screwdriver, PTFE thread tape, replacement washer/cartridge",
            "1. Tutup stop kran & buka keran untuk buang sisa tekanan. 2. Buka tuas & mur penahan. 3. Ganti seal/cartridge & lilit seal tape searah jarum jam. 4. Uji kebocoran perlahan.",
            "1. Close shutoff valve & bleed pressure. 2. Remove handle & retaining nut. 3. Replace washer/cartridge & wrap PTFE tape clockwise. 4. Reopen valve slowly and inspect.",
            "Rp 25.000", "Rp 120.000 - 250.000", false),
        new("Mesin Cuci", "Washing Machine",
            "Mesin cuci berhenti dengan kode error OE (gagal buang air) / UE", "Washer stops with OE drain error or UE unbalanced load",
            "Cabut steker listrik & siapkan handuk/baki sebelum membuka tutup filter pompa bawah!", "Unplug power cord & place shallow tray before opening lower pump filter!",
            "Filter pompa pembuangan tersumbat koin/serat kain (OE) atau cucian menggumpal satu sisi (UE).",
            "Drain pump trap clogged with coins/lint (OE) or heavy laundry bunched on one side (UE).",
            "Baki datar, lap kering, sikat gigi bekas, waterpass mini",
            "Shallow pan, dry towel, old toothbrush, bubble level",
            "1. Cabut steker. 2. Buka pintu kecil kanan bawah & kuras lewat selang darurat. 3. Putar filter pompa, bersihkan koin/kotoran. 4. Ratakan pakaian & cek kaki perata mesin.",
            "1. Unplug washer. 2. Open lower front access door & drain via emergency hose. 3. Unscrew pump trap & clear debris. 4. Redistribute laundry evenly and verify level feet.",
            "Rp 0", "Rp 150.000 - 300.000", false),
        new("Kulkas / Dapur", "Refrigerator",
            "Kulkas menyala tetapi bagian bawah tidak dingin & bunga es tebal", "Fridge runs but lower compartment stays warm with heavy frost",
            "Cabut steker listrik kulkas! Jangan cungkil bunga es dengan pisau tajam (rawan bocor evaporator).", "Unplug fridge! Never chip frost with knives (risk of puncturing evaporator coil).",
            "Karet pintu (gasket) tidak rapat, kondensor belakang berdebu tebal, atau heater defrost mati.",
            "Loose door gasket seal, dusty rear condenser coils, or failed defrost heater/bimetal.",
            "Lap hangat, kuas debu, lembar kertas (uji karet pintu)",
            "Warm damp cloth, soft dust brush, paper strip (door seal test)",
            "1. Uji jepit kertas di karet pintu; bersihkan karet dengan air hangat. 2. Cabut listrik & cairkan bunga es alami 8 jam. 3. Bersihkan debu kisi belakang. 4. Jika berulang dalam 3 hari, cek bimetal ke teknisi.",
            "1. Run paper-pull test on door gasket & clean seal with warm water. 2. Unplug and thaw frost naturally for 8h. 3. Brush rear condenser coils. 4. If frost returns in 3 days, service defrost bimetal.",
            "Rp 0 - 80.000", "Rp 175.000 - 400.000", false),
    };

    internal static FixCase DiagnoseText(string query, int fallbackIdx)
    {
        string q = query.ToLowerInvariant();
        if (q.Contains("ac") || q.Contains("e1") || q.Contains("dingin") || q.Contains("cool")) return Cases[0];
        if (q.Contains("mcb") || q.Contains("listrik") || q.Contains("trip") || q.Contains("breaker")) return Cases[1];
        if (q.Contains("pipa") || q.Contains("keran") || q.Contains("bocor") || q.Contains("leak") || q.Contains("faucet")) return Cases[2];
        if (q.Contains("cuci") || q.Contains("oe") || q.Contains("ue") || q.Contains("washer")) return Cases[3];
        if (q.Contains("kulkas") || q.Contains("fridge") || q.Contains("frost") || q.Contains("es")) return Cases[4];
        return Cases[Math.Clamp(fallbackIdx, 0, Cases.Length - 1)];
    }

    internal static string FormatChecklist(FixCase c, string note, bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine(en ? "HOMEFIXAI — SAFETY-FIRST REPAIR CHECKLIST" : "HOMEFIXAI — CEKLIS PERBAIKAN AMAN RUMAH");
        sb.AppendLine(new string('=', 54));
        sb.AppendLine((en ? "Category : " : "Kategori : ") + (en ? c.CategoryEn : c.CategoryId));
        sb.AppendLine((en ? "Symptom  : " : "Keluhan  : ") + (string.IsNullOrWhiteSpace(note) ? (en ? c.SymptomEn : c.SymptomId) : note));
        sb.AppendLine((en ? "SAFETY   : " : "KEAMANAN : ") + (en ? c.SafetyEn : c.SafetyId));
        sb.AppendLine((en ? "Cause    : " : "Penyebab : ") + (en ? c.CauseEn : c.CauseId));
        sb.AppendLine((en ? "Tools    : " : "Perkakas : ") + (en ? c.ToolsEn : c.ToolsId));
        sb.AppendLine((en ? "Est Cost : " : "Est Biaya: ") + $"DIY {c.DiyCost} | Pro {c.ProCost}");
        sb.AppendLine();
        sb.AppendLine(en ? "STEPS:" : "LANGKAH AMAN:");
        sb.AppendLine(en ? c.StepsEn : c.StepsId);
        return sb.ToString();
    }
}
