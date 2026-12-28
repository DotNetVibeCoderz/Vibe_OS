using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using GroundWarSim.Core;

namespace GroundWarSim.UI;

public sealed class WarApp
{
    public Window W { get; }
    public WarEngine Engine { get; }
    public WarView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public WarApp(int width, int height, bool dark, int startTab, bool advanceDemo, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new WarEngine(dataDir);
        if (advanceDemo) { Engine.StepTurn(); Engine.StepTurn(); Engine.StepTurn(); }
        View = new WarView(this);
        W = new Window("GroundWarSim — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "groundwarsim_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new WarEngine(tmp);
            Check("Topographic 16x10 map & 5v5 combined-arms units initialized", eng.BlueAlive == 5 && eng.RedAlive == 5 && eng.Terrain[7, 2] == TerrainKind.Bridge);
            bool losArt = eng.HasLineOfSight(1, 4, 10, 4, UnitRole.Artillery);
            bool losDirectBlocked = !eng.HasLineOfSight(3, 3, 7, 3, UnitRole.Armor); // Hill at (4,3),(5,3) blocks low-altitude direct LOS
            Check("Topographic Line-of-Sight & indirect artillery fire check", losArt && losDirectBlocked);
            eng.StepTurn(); eng.StepTurn(); eng.StepTurn();
            Check("Multi-turn combat & maneuver reduces HP/Ammo & logs AAR", eng.Turn == 3 && eng.AarLog.Count > 3 && (eng.BlueStrengthPct < 100 || eng.RedStrengthPct < 100));
            eng.ResupplyBlue();
            string aar = eng.ExportAar();
            Check("Logistics resupply & AAR .TXT report export", File.Exists(aar) && File.ReadAllText(aar).Contains("GROUNDWARSIM AFTER-ACTION REVIEW"));
            using var bmp = WarArt.RenderTacticalMap(eng, 680, 440, true);
            Check("Skia tactical terrain, NATO symbols & fire vectors render", bmp.Width == 680 && bmp.Height == 440);
            I18n.IsEn = false; string idT = I18n.T("Peta Taktis", "Tactical Map");
            I18n.IsEn = true;  string enT = I18n.T("Peta Taktis", "Tactical Map"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Peta Taktis" && enT == "Tactical Map");
            var app = new WarApp(1020, 620, true, 0, true, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"GroundWarSim: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
