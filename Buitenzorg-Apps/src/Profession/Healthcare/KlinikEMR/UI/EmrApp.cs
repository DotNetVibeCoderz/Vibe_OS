using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using KlinikEMR.Core;

namespace KlinikEMR.UI;

public sealed class EmrApp
{
    public Window W { get; }
    public EmrEngine Engine { get; }
    public EmrView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public EmrApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new EmrEngine(dataDir);
        View = new EmrView(this);
        W = new Window("KlinikEMR — Buitenzorg OS", width, height, headless) { Content = View };
        W.Adaptive(_ => { View.InvalidateMeasure(); View.InvalidateVisual(); });
    }

    public void ToggleTheme() => Dark = !Dark;
    public void ToggleLang() => I18n.IsEn = !I18n.IsEn;
    public void ShowToast(string msg) => ToastText = msg;

    public static (bool Ok, string Report) RunSelfTest()
    {
        int passed = 0, failed = 0;
        var sb = new StringBuilder();
        void Check(string name, bool cond)
        {
            if (cond) { passed++; sb.AppendLine($"  [OK] {name}"); }
            else { failed++; sb.AppendLine($"  [FAIL] {name}"); }
        }
        string tmp = Path.Combine(Path.GetTempPath(), "klinikemr_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new EmrEngine(tmp);
            Check("5 clinic patients & 10 offline ICD-10 codes loaded", eng.Patients.Count == 5 && eng.IcdCatalog.Count == 10);
            bool blocked = !eng.TryPrescribe("Amoxicillin 500 mg", "PENICILLIN", "3x1", 15);
            bool allowed = eng.TryPrescribe("Vitamin B-Complex", "VITAMIN", "1x1", 10);
            Check("Drug allergy guard blocks Penicillin for allergic patient & allows safe Rx", blocked && allowed);
            string db = eng.SaveSqlite();
            var tbls = Sqlite3File.Read(db);
            byte[] hdr = File.ReadAllBytes(db);
            Check("Genuine SQLite 3 binary database (KLINIKEMR.DB) read/write", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls.ContainsKey("patients") && tbls["patients"].Count == 5);
            string rx = eng.ExportPrescriptionTxt();
            Check("Digital Prescription .TXT export", File.Exists(rx) && File.ReadAllText(rx).Contains("RM-00412"));
            using var b1 = EmrArt.RenderVitalsTrend(eng, 680, 440, true);
            Check("Skia Vitals BP & Temperature trend chart render", b1.Width == 680 && b1.Height == 440);
            I18n.IsEn = false; string idT = I18n.T("Rekam SOAP", "SOAP Chart");
            I18n.IsEn = true;  string enT = I18n.T("Rekam SOAP", "SOAP Chart"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Rekam SOAP" && enT == "SOAP Chart");
            var app = new EmrApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"KlinikEMR: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
