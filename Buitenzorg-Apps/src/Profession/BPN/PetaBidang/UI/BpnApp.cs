using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using PetaBidang.Core;

namespace PetaBidang.UI;

public sealed class BpnApp
{
    public Window W { get; }
    public BpnEngine Engine { get; }
    public BpnView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public BpnApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new BpnEngine(dataDir);
        View = new BpnView(this);
        W = new Window("PetaBidang — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "petabidang_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new BpnEngine(tmp);
            Check("5 BPN cadastral parcels loaded with Shoelace area math", eng.Parcels.Count == 5 && Math.Abs(eng.Parcels[0].AreaM2() - 360.0) < 0.1);
            Check("Boundary overlap detector catches parcel #2/#3 encroachment", eng.Overlaps.Count == 1 && eng.Overlaps[0].OverlapM2 > 10.0);
            eng.FixOverlap();
            Check("Auto-resolve boundary tool clears all topology overlaps", eng.Overlaps.Count == 0);
            string db = eng.SaveSqlite();
            var tbls = Sqlite3File.Read(db);
            byte[] hdr = File.ReadAllBytes(db);
            Check("Genuine SQLite 3 binary database (PETABIDANG.DB) read/write", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls.ContainsKey("parcels") && tbls["parcels"].Count == 5);
            string geo = eng.ExportGeoJson();
            string su = eng.ExportSuratUkur();
            Check("RFC 7946 .GEOJSON & Surat Ukur .TXT export", File.Exists(geo) && File.ReadAllText(geo).Contains("FeatureCollection") && File.Exists(su) && File.ReadAllText(su).Contains("SURAT UKUR"));
            using var b1 = BpnArt.RenderCadastralMap(eng, 660, 460, true);
            using var b2 = BpnArt.RenderSuratUkur(eng, 660, 420, true);
            Check("Skia Cadastral Parcel Map & Surat Ukur deed render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Surat Ukur", "Survey Deed");
            I18n.IsEn = true;  string enT = I18n.T("Surat Ukur", "Survey Deed"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Surat Ukur" && enT == "Survey Deed");
            var app = new BpnApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"PetaBidang: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
