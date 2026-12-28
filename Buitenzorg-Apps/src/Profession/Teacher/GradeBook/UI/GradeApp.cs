using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using GradeBook.Core;

namespace GradeBook.UI;

public sealed class GradeApp
{
    public Window W { get; }
    public GradeEngine Engine { get; }
    public GradeView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public GradeApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new GradeEngine(dataDir);
        View = new GradeView(this);
        W = new Window("GradeBook — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "gradebook_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new GradeEngine(tmp);
            Check("10 students loaded with weighted scores & KKM pass rate", eng.Students.Count == 10 && eng.ClassAverage() > 75.0 && eng.PassCount() == 7);
            double s3Before = eng.Students[3].FinalScore;
            eng.AdjustScore(3, "uas", 10); eng.CycleAttendance(3);
            Check("Score update & attendance toggle recalculates final score", eng.Students[3].FinalScore > s3Before && eng.Students[3].Attendance == "Alfa");
            string db = eng.SaveSqlite();
            var tbls = Sqlite3File.Read(db);
            byte[] hdr = File.ReadAllBytes(db);
            Check("Genuine SQLite 3 binary database (GRADEBOOK.DB) read/write", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls.ContainsKey("students") && tbls["students"].Count == 10);
            string csv = eng.ExportCsv();
            Check("Class report card .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("Alya Rahma"));
            using var b1 = GradeArt.RenderAnalytics(eng, 680, 420, true);
            Check("Skia Grade Distribution Histogram & KKM Donut render", b1.Width == 680 && b1.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Analitik KKM", "KKM Analytics");
            I18n.IsEn = true;  string enT = I18n.T("Analitik KKM", "KKM Analytics"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Analitik KKM" && enT == "KKM Analytics");
            var app = new GradeApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"GradeBook: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
