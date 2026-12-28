using Assist;
using Buitenzorg.App;
using HomeFixAI;

internal sealed class FixApp : Desk
{
    static int Main(string[] args) => new FixApp().Start(args);
    protected override string Title => "HomeFixAI";

    int selected;
    string customSymptom = "";

    FixCase ActiveCase => string.IsNullOrWhiteSpace(customSymptom)
        ? RepairGuide.Cases[selected]
        : RepairGuide.DiagnoseText(customSymptom, selected);

    void ExportChecklist()
    {
        string text = RepairGuide.FormatChecklist(ActiveCase, customSymptom, English);
        string file = "/disk/DOCS/FIX" + Guid.NewGuid().ToString("N")[..5] + ".TXT";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, text)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var c = ActiveCase;
        string sym = string.IsNullOrWhiteSpace(customSymptom) ? (English ? c.SymptomEn : c.SymptomId) : customSymptom;
        string prompt = AI.Local
            ? "Safe repair steps for " + sym[..Math.Min(70, sym.Length)]
            : $"Provide a safety-first home troubleshooting guide for ({(English ? c.CategoryEn : c.CategoryId)}): {sym}. Start with electrical/water safety warnings, list required tools, give numbered DIY checks, and state when to call a licensed technician. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "HomeFix AI", AI.Ask(prompt, 440));
    }

    protected override void Draw()
    {
        var c = ActiveCase;

        // Left panel: Appliance categories + custom symptom
        Block(20, 77, 330, 448, P.Panel);
        Text(40, 96, T("Kategori & Gejala", "Category & Symptom"), P.Ink, 18, true);
        int y = 134;
        for (int i = 0; i < RepairGuide.Cases.Length; i++)
        {
            int idx = i;
            var item = RepairGuide.Cases[i];
            Button(40, y, 290, English ? item.CategoryEn : item.CategoryId, () => { selected = idx; customSymptom = ""; }, idx == selected && customSymptom == "", 34);
            y += 42;
        }
        Button(40, 354, 290, T("Tulis Keluhan / Kode Error", "Enter Symptom / Error Code"), () =>
            Edit("AC error E1 / MCB turun / keran bocor", customSymptom, s => customSymptom = s, false, 160));
        Lines(42, 396, string.IsNullOrWhiteSpace(customSymptom) ? (English ? c.SymptomEn : c.SymptomId) : customSymptom, 34, 2, P.Ink2, 12);
        Button(40, 460, 290, AI.Local ? "Local GGUF" : T("Diagnosa dengan AI", "Diagnose with AI"), AskAi, true);

        // Right panel: Safety guard + Diagnostics + Tools + Cost
        Block(365, 77, 535, 448, P.Panel);
        Text(386, 96, (English ? c.CategoryEn : c.CategoryId) + (c.CallPro ? T("  ·  UTAMAKAN TEKNISI", "  ·  PRO RECOMMENDED") : T("  ·  AMAN DIY", "  ·  DIY SAFE")), c.CallPro ? P.Gold : P.Accent, 16, true);

        Block(386, 128, 494, 52, 0x3A1618);
        Lines(400, 136, English ? c.SafetyEn : c.SafetyId, 56, 2, P.Red, 13);

        Text(386, 192, T("Dugaan Penyebab:", "Likely Root Cause:"), P.Cyan, 13, true);
        Lines(386, 212, English ? c.CauseEn : c.CauseId, 58, 2, P.Ink, 13);

        Text(386, 258, T("Perkakas & Estimasi Biaya:", "Required Tools & Cost Estimate:"), P.Gold, 13, true);
        Lines(386, 278, English ? c.ToolsEn : c.ToolsId, 58, 2, P.Ink2, 13);
        Text(386, 322, $"DIY: {c.DiyCost}   |   {T("Teknisi", "Technician")}: {c.ProCost}", P.Accent, 13, true);

        Text(386, 352, T("Langkah Pemeriksaan Aman:", "Safe Diagnostic Steps:"), P.Ink, 13, true);
        Lines(386, 372, English ? c.StepsEn : c.StepsId, 58, 4, P.Ink2, 13);

        Button(386, 460, 240, T("Baca Lengkap", "Read Full Guide"), () =>
            ReadAll("HomeFixAI", RepairGuide.FormatChecklist(c, customSymptom, English)));
        Button(638, 460, 242, T("Ekspor Ceklis (.TXT)", "Export Checklist (.TXT)"), ExportChecklist, true);
    }

    protected override void Verify()
    {
        Check(RepairGuide.Cases.Length == 5, "categories");
        Check(RepairGuide.DiagnoseText("Mesin cuci error OE", 0).CategoryEn == "Washing Machine", "oe detection");
        Check(RepairGuide.DiagnoseText("MCB listrik turun", 0).CallPro, "breaker safety flag");
        Check(RepairGuide.DiagnoseText("Keran dapur bocor", 0).CategoryEn == "Plumbing / Faucet", "plumbing detection");
        string txt = RepairGuide.FormatChecklist(RepairGuide.Cases[0], "E1", false);
        Check(txt.Contains("KEAMANAN") && txt.Contains("E1"), "checklist export");
        Check(AI.Ask("Fix", 6).Length > 0, "local ai");
    }
}
