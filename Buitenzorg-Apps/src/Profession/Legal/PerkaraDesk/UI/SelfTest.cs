using System;
using System.IO;
using System.Text;
using PerkaraDesk.Core;

namespace PerkaraDesk.UI;

public static class SelfTest
{
    public static (bool Ok, string Report) Run()
    {
        int passed = 0, failed = 0;
        var sb = new StringBuilder();
        void Check(string name, bool cond)
        {
            if (cond) { passed++; sb.AppendLine($"  [OK] {name}"); }
            else { failed++; sb.AppendLine($"  [FAIL] {name}"); }
        }
        string tmp = Path.Combine(Path.GetTempPath(), "perkara_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var reg = new Registry(tmp);
            Check("4 Indonesian litigation & arbitration matters loaded", reg.Cases.Count == 4 && reg.TotalClaimIdr > 5_000_000_000L);
            Check("Urgent statutory court deadlines detected", reg.UrgentDeadlinesCount >= 2);
            int beforeStage = reg.CurrentCase.StageIdx;
            reg.AdvanceCaseStage();
            Check("Advance litigation stage updates state", reg.CurrentCase.StageIdx == (beforeStage + 1) % 6);
            var ex = reg.AddDigitalExhibit("Berita Acara Uji", "Berita Acara", "PAYLOAD_TEST_SHA256");
            Check("SHA-256 Exhibit Vault computes 64-hex FIPS 180-4 digest", ex.Sha256Hex.Length == 64 && ex.Verified);
            byte[] hdr = File.ReadAllBytes(reg.DbPath);
            var reg2 = new Registry(tmp);
            Check("Genuine SQLite 3 (CASES.DB) persistence & reload", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && reg2.Exhibits.Count == reg.Exhibits.Count);
            var (txt, html) = reg.ExportContractDraft(false);
            Check("Indonesian legal contract .TXT & styled .HTML export", File.Exists(txt) && File.Exists(html) && File.ReadAllText(html).Contains("KUHPerdata") && File.ReadAllText(html).Contains("BANI"));
            using var b1 = PerkaraArt.RenderCaseTimeline(reg, 520, 380, true);
            Check("Skia Litigation Timeline & Statutory Deadline Radar render", b1.Width == 520 && b1.Height == 380);
            var app = new DeskView(1020, 620, true, 0, headless: true, dataDir: tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020 && app.W.LastFrameOps > 30);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"PerkaraDesk: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
