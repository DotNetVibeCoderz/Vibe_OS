using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Buitenzorg.App;
using Buitenzorg.UI;
using RlStudio.Core;
using SqlPilot;

namespace RlStudio.UI;

public sealed class RlCanvas : Control
{
    readonly RlApp _app;
    readonly List<(Rect Area, Action Click)> _hits = new();
    System.Drawing.Bitmap? _envBmp, _curveBmp;
    int[]? _envRgb, _curveRgb;
    int _envW, _envH, _curveW, _curveH, _ver = -1, _tab = -1;
    bool _dark, _en;

    public RlCanvas(RlApp app) { _app = app; Focusable = true; }

    void Btn(DrawingContext dc, Rect r, string text, Action act, bool active = false)
    {
        var P = _app.P;
        dc.FillRoundRect(r, 8, active ? P.Accent : P.Surface);
        if (!active) dc.StrokeRoundRect(r, 8, P.Line, 1);
        Txt.DrawCenter(dc, r, text, active ? P.OnAccent : P.Ink, 12, Txt.Bold);
        _hits.Add((r, act));
    }

    void EnsureVisuals(int tab, int w1, int h1, int w2, int h2)
    {
        var e = _app.Engine;
        if (_ver == e.StateVersion && _tab == tab && _dark == _app.Dark && _en == I18n.IsEn && _envRgb != null && _envW == w1)
            return;
        _envBmp?.Dispose(); _curveBmp?.Dispose();
        if (tab == 0)
        {
            _envBmp = RlArt.RenderEnvironment(e, w1, h1, _app.Dark);
            _envRgb = Pictures2D.ToRgb(_envBmp, out _envW, out _envH);
            _curveBmp = RlArt.RenderLearningCurve(e, w2, h2, _app.Dark);
            _curveRgb = Pictures2D.ToRgb(_curveBmp, out _curveW, out _curveH);
        }
        else
        {
            _envBmp = RlArt.RenderAgentBenchmark(e, w1, h1, _app.Dark);
            _envRgb = Pictures2D.ToRgb(_envBmp, out _envW, out _envH);
            _curveRgb = null;
        }
        _ver = e.StateVersion; _tab = tab; _dark = _app.Dark; _en = I18n.IsEn;
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        var P = _app.P;
        var e = _app.Engine;
        int W = Bounds.Width, H = Bounds.Height;
        dc.FillRect(Bounds, P.Bg);

        // Header
        dc.FillRect(new Rect(0, 0, W, 56), P.Panel);
        dc.FillRect(new Rect(0, 55, W, 1), P.Line);
        dc.FillRoundRect(new Rect(14, 12, 32, 32), 8, P.Accent);
        Txt.DrawCenter(dc, new Rect(14, 12, 32, 32), "RL", P.OnAccent, 13, Txt.Bold);
        Txt.Draw(dc, 54, 11, "RL Studio", P.Ink, 16, Txt.Bold);
        Txt.Draw(dc, 54, 32, I18n.T("Simulasi Reinforcement Learning · RLNet Core", "Reinforcement Learning Studio · RLNet Core"), P.Ink3, 11);

        Btn(dc, new Rect(320, 13, 168, 30), I18n.T("Arena Simulasi RL", "RL Simulation Arena"), () => { _app.ActiveTab = 0; InvalidateVisual(); }, _app.ActiveTab == 0);
        Btn(dc, new Rect(496, 13, 184, 30), I18n.T("Benchmark 5 Agen", "5-Agent Benchmark"), () => { _app.ActiveTab = 1; InvalidateVisual(); }, _app.ActiveTab == 1);
        Btn(dc, new Rect(W - 188, 13, 52, 30), I18n.IsEn ? "EN" : "ID", () => { _app.ToggleLang(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 128, 13, 114, 30), _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), () => { _app.ToggleTheme(); InvalidateVisual(); });

        // Environment & Agent Selector Strip
        dc.FillRoundRect(new Rect(14, 64, W - 28, 42), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(14, 64, W - 28, 42), 10, P.Line, 1);
        Txt.Draw(dc, 24, 78, "ENV:", P.Cyan, 11, Txt.Bold);
        RlEnvKind[] envs = [RlEnvKind.CartPole, RlEnvKind.GridWorld, RlEnvKind.MountainCar, RlEnvKind.LunarLander, RlEnvKind.AlgoTrading];
        for (int i = 0; i < envs.Length; i++)
        {
            var ev = envs[i];
            Btn(dc, new Rect(64 + i * 96, 70, 90, 30), ev.ToString(), () => { e.Select(ev, e.Agent); InvalidateVisual(); }, e.Env == ev);
        }
        Txt.Draw(dc, 558, 78, "AGENT:", P.Gold, 11, Txt.Bold);
        RlAgentKind[] agents = [RlAgentKind.PPO, RlAgentKind.DQN, RlAgentKind.A2C, RlAgentKind.SAC, RlAgentKind.QTable];
        for (int i = 0; i < agents.Length; i++)
        {
            var ag = agents[i];
            Btn(dc, new Rect(612 + i * 76, 70, 70, 30), ag.ToString(), () => { e.Select(e.Env, ag); InvalidateVisual(); }, e.Agent == ag);
        }

        // KPI Cards
        int kpiY = 114, kpiW = (W - 28 - 30) / 4;
        (string lbl, string val, string sub, int col)[] kpis = [
            (I18n.T("EPISODE TERLATIH", "TRAINED EPISODES"), $"{e.TotalEpisodes}", $"α={e.LearningRate:0.00} · γ={e.DiscountGamma:0.00}", P.Cyan),
            (I18n.T("RATA-RATA REWARD", "MEAN REWARD (MA-8)"), $"{e.MeanReward:F1}", $"{I18n.T("Terakhir", "Latest")}: {e.CurrentReward:F1}", P.Accent),
            (I18n.T("REWARD TERBAIK", "BEST EPISODE"), $"{e.BestReward:F1}", $"Env: {e.Env}", P.Gold),
            (I18n.T("EKSPLORASI (ε)", "EXPLORATION (ε)"), $"{e.Epsilon:F2}", $"SQLite 3: RLSTUDIO.DB", P.Violet),
        ];
        for (int i = 0; i < 4; i++)
        {
            int kx = 14 + i * (kpiW + 10);
            var kr = new Rect(kx, kpiY, kpiW, 58);
            dc.FillRoundRect(kr, 10, P.Panel);
            dc.StrokeRoundRect(kr, 10, P.Line, 1);
            dc.FillRect(new Rect(kx + 1, kpiY + 8, 3, 42), kpis[i].col);
            Txt.Draw(dc, kx + 14, kpiY + 7, kpis[i].lbl, P.Ink3, 10, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 21, kpis[i].val, kpis[i].col, 16, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 40, kpis[i].sub, P.Ink2, 10);
        }

        int bodyY = 180, bodyH = H - bodyY - 34;
        if (_app.ActiveTab == 0)
        {
            int lw = (int)((W - 28) * 0.54);
            int rw = (W - 28) - lw - 12;
            dc.FillRoundRect(new Rect(14, bodyY, lw, bodyH), 10, P.Panel);
            dc.StrokeRoundRect(new Rect(14, bodyY, lw, bodyH), 10, P.Line, 1);
            dc.FillRoundRect(new Rect(14 + lw + 12, bodyY, rw, bodyH), 10, P.Panel);
            dc.StrokeRoundRect(new Rect(14 + lw + 12, bodyY, rw, bodyH), 10, P.Line, 1);

            EnsureVisuals(0, lw - 16, bodyH - 54, rw - 16, bodyH - 54);
            if (_envRgb != null) dc.Blit(22, bodyY + 8, _envW, _envH, _envRgb);
            if (_curveRgb != null) dc.Blit(14 + lw + 20, bodyY + 8, _curveW, _curveH, _curveRgb);

            // Simulation Controls under Environment
            Btn(dc, new Rect(22, bodyY + bodyH - 38, 152, 30), I18n.T("▶ Latih +25 Episode", "▶ Train +25 Episodes"), () => { e.TrainEpisodes(25); _app.ShowToast(I18n.T($"Dilatih hingga {e.TotalEpisodes} ep · Mean {e.MeanReward:F1}", $"Trained to {e.TotalEpisodes} ep · Mean {e.MeanReward:F1}")); InvalidateVisual(); }, true);
            Btn(dc, new Rect(182, bodyY + bodyH - 38, 114, 30), I18n.T("Langkah +5", "Step +5"), () => { e.StepLiveDemo(); InvalidateVisual(); });
            Btn(dc, new Rect(304, bodyY + bodyH - 38, 86, 30), "Reset", () => { e.ResetTraining(); e.TrainEpisodes(15); InvalidateVisual(); });
            Btn(dc, new Rect(398, bodyY + bodyH - 38, lw - 392, 30), $"γ={e.DiscountGamma:0.00}", () => { e.DiscountGamma = e.DiscountGamma >= 0.98 ? 0.90 : Math.Round(e.DiscountGamma + 0.04, 2); InvalidateVisual(); });

            // Export Policy & Save SQLite under Learning Curve
            Btn(dc, new Rect(14 + lw + 20, bodyY + bodyH - 38, 186, 30), I18n.T("Ekspor Kebijakan .JSON", "Export Policy .JSON"), () =>
            {
                string p = e.ExportPolicyJson();
                _app.ShowToast("JSON: " + p);
                InvalidateVisual();
            }, true);
            Btn(dc, new Rect(14 + lw + 214, bodyY + bodyH - 38, rw - 210, 30), I18n.T("Simpan Checkpoint DB", "Save SQLite Checkpoint"), () =>
            {
                string p = e.SaveSqlite();
                _app.ShowToast("SQLite 3: " + p);
                InvalidateVisual();
            });
        }
        else
        {
            dc.FillRoundRect(new Rect(14, bodyY, W - 28, bodyH), 10, P.Panel);
            dc.StrokeRoundRect(new Rect(14, bodyY, W - 28, bodyH), 10, P.Line, 1);
            EnsureVisuals(1, W - 44, bodyH - 54, 100, 100);
            if (_envRgb != null) dc.Blit(22, bodyY + 8, _envW, _envH, _envRgb);
            Btn(dc, new Rect(22, bodyY + bodyH - 38, 210, 30), I18n.T("Jalankan Benchmark +30 Ep", "Run Benchmark +30 Ep"), () => { e.TrainEpisodes(30); InvalidateVisual(); }, true);
            Btn(dc, new Rect(240, bodyY + bodyH - 38, 210, 30), I18n.T("Ekspor Kebijakan .JSON", "Export Policy .JSON"), () => { _app.ShowToast("JSON: " + e.ExportPolicyJson()); InvalidateVisual(); });
        }

        // Footer
        dc.FillRect(new Rect(0, H - 28, W, 28), P.Panel);
        dc.FillRect(new Rect(0, H - 28, W, 1), P.Line);
        Txt.Draw(dc, 14, H - 21, string.IsNullOrEmpty(_app.ToastText)
            ? $"RLNet Core Engine · 5 Envs × 5 Agents · SQLite 3 (RLSTUDIO.DB) · {e.Env} / {e.Agent}"
            : _app.ToastText, P.Gold, 11, Txt.Bold);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var (area, click) in _hits)
            if (area.Contains(e.X, e.Y)) { click(); return; }
    }
}

public sealed class RlApp
{
    public Buitenzorg.UI.Window W { get; }
    public RlEngine Engine { get; }
    public RlCanvas View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public RlApp(int width, int height, bool dark, int startTab, RlEnvKind env, RlAgentKind agent, bool headless = false, string? dataDir = null)
    {
        Dark = dark; ActiveTab = Math.Clamp(startTab, 0, 1);
        Engine = new RlEngine(dataDir, env, agent);
        View = new RlCanvas(this);
        W = new Buitenzorg.UI.Window("RL Studio — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "rlstudio_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new RlEngine(tmp, RlEnvKind.CartPole, RlAgentKind.PPO);
            Check("CartPole-v1 PPO agent trains & achieves high reward", eng.TotalEpisodes == 45 && eng.MeanReward > 60 && eng.BestReward > 100);
            eng.Select(RlEnvKind.GridWorld, RlAgentKind.QTable);
            Check("GridWorld 6x6 Q-Table learns policy & positive reward", eng.EpisodeRewards.Count == 45 && eng.BestReward > 5.0);
            eng.Select(RlEnvKind.MountainCar, RlAgentKind.DQN);
            Check("MountainCar-v0 DQN physics & episode simulation", eng.EpisodeRewards.Count == 45);
            eng.Select(RlEnvKind.LunarLander, RlAgentKind.SAC);
            Check("LunarLander-v2 SAC thruster descent & landing reward", eng.BestReward > 50);
            eng.Select(RlEnvKind.AlgoTrading, RlAgentKind.A2C);
            Check("AlgoTrading-ID A2C portfolio simulation", eng.Prices.Length == 48 && eng.Benchmarks.Count == 5);
            byte[] hdr = File.ReadAllBytes(eng.DbPath);
            var tbls = Sqlite3File.Read(eng.DbPath);
            Check("Genuine SQLite 3 (RLSTUDIO.DB) checkpoint persistence", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls["rl_checkpoints"].Count == 5);
            string js = eng.ExportPolicyJson();
            Check("RLNet Policy .JSON export", File.Exists(js) && File.ReadAllText(js).Contains("RLNet Core Engine"));
            using var b1 = RlArt.RenderEnvironment(eng, 520, 340, true);
            using var b2 = RlArt.RenderLearningCurve(eng, 420, 340, true);
            using var b3 = RlArt.RenderAgentBenchmark(eng, 860, 340, false);
            Check("Skia Arena, Learning Curve & 5-Agent Benchmark render", b1.Width == 520 && b2.Width == 420 && b3.Width == 860);
            var app = new RlApp(1020, 620, true, 0, RlEnvKind.CartPole, RlAgentKind.PPO, headless: true, dataDir: tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            Check("Headless 2-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020 && app.W.LastFrameOps > 30);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"RlStudio: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
