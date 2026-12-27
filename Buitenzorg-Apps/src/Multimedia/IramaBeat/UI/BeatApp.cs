using System;
using System.IO;
using Buitenzorg.UI;
using IramaBeat.Core;
using Window = Buitenzorg.UI.Window;

namespace IramaBeat.UI;

public sealed class BeatApp
{
    public readonly Window W;
    public readonly BeatWorkspace Workspace;
    public BeatEngine Engine { get; }
    public BeatPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);
    DispatcherTimer _stepTimer;

    public BeatApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? BeatEngine.DefaultDataDir() : dataDir;
        Engine = new BeatEngine(GroovePreset.LoFi);
        P = BeatPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new BeatWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        _stepTimer = CreateStepTimer();
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    DispatcherTimer CreateStepTimer()
    {
        int ms = Math.Clamp((int)(60000.0 / Engine.Bpm / 4.0), 75, 300);
        var t = new DispatcherTimer(ms);
        t.Tick += () =>
        {
            if (Engine.Playing)
            {
                Engine.CurrentStep = (Engine.CurrentStep + 1) % BeatEngine.StepCount;
                Workspace.InvalidateVisual();
            }
        };
        return t;
    }

    public void SyncTempo()
    {
        bool wasPlaying = Engine.Playing;
        _stepTimer?.Stop();
        _stepTimer = CreateStepTimer();
        if (wasPlaying) _stepTimer.Start();
    }

    public void TogglePlay()
    {
        Engine.Playing = !Engine.Playing;
        if (Engine.Playing) _stepTimer.Start(); else _stepTimer.Stop();
        Workspace.InvalidateVisual();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = BeatPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveIrm()
    {
        string path = Engine.SaveIrm(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportWav()
    {
        string path = Engine.ExportWav(DataDir, bars: 2);
        ShowToast(I18n.T("toast.wav") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--groove")
            {
                i++;
                var grv = v.ToLowerInvariant() switch
                {
                    "house"     => GroovePreset.House,
                    "nusantara" => GroovePreset.Nusantara,
                    "synth"     => GroovePreset.Synthwave,
                    _           => GroovePreset.LoFi
                };
                Engine.LoadPreset(grv);
                SyncTempo();
            }
            else if (a == "--step" && int.TryParse(v, out int st))
            {
                i++;
                Engine.CurrentStep = Math.Clamp(st, 0, BeatEngine.StepCount - 1);
            }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("IramaBeat");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "IRAMA_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new BeatApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Engine.TotalHits >= 20 && app.Engine.Bpm == 92, $"Lo-Fi preset loaded ({app.Engine.TotalHits} hits, 92 BPM)");

            app.Engine.LoadPreset(GroovePreset.Nusantara);
            c.That(app.Engine.Bpm == 132 && app.Engine.TotalHits >= 25, "Nusantara preset loaded (132 BPM)");

            app.Engine.LoadPreset(GroovePreset.House);
            c.That(app.Engine.Bpm == 124, "House preset loaded (124 BPM)");

            app.Engine.LoadPreset(GroovePreset.Synthwave);
            c.That(app.Engine.Bpm == 110, "Synthwave preset loaded (110 BPM)");

            app.Engine.LoadPreset(GroovePreset.LoFi);
            int before = app.Engine.TotalHits;
            app.Engine.ToggleStep(0, 1);
            c.That(app.Engine.TotalHits == before + 1, "ToggleStep activates drum pad");
            app.Engine.ToggleMute(0);
            c.That(app.Engine.TotalHits < before, "ToggleMute silences track from active hit count");
            app.Engine.ToggleMute(0);

            // Pure-managed 16-bit PCM synthesis & RIFF WAV export
            var pcm = app.Engine.SynthesizePcm(1);
            c.That(pcm.Length > 30000, $"synthesized {pcm.Length} PCM samples");

            string wav = app.ExportWav();
            var wb = File.ReadAllBytes(wav);
            c.That(File.Exists(wav) && wb.Length > 60000 && wb[0] == (byte)'R' && wb[1] == (byte)'I' && wb[8] == (byte)'W' && wb[9] == (byte)'A',
                $"RIFF/WAVE 16-bit PCM exported ({wb.Length} bytes)");

            // .IRM pattern roundtrip
            string irm = app.SaveIrm();
            var loaded = BeatEngine.LoadIrm(irm);
            c.That(File.Exists(irm) && loaded.Bpm == app.Engine.Bpm && loaded.TotalHits == app.Engine.TotalHits, "IRM pattern roundtrip exact");

            // Skia waveform scope render
            var bmpDark = BeatWaveArt.RenderScope(app.Engine, true, 900, 90);
            var bmpLight = BeatWaveArt.RenderScope(app.Engine, false, 900, 90);
            c.That(bmpDark != null && bmpDark.Width == 900 && bmpLight != null && bmpLight.Height == 90, "Skia BeatWaveArt dark/light rendered");

            // Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("btn.wav") == "Export WAV" && I18n.T("btn.play") == "Play", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("btn.wav") == "Ekspor WAV" && I18n.T("btn.play") == "Putar", "Indonesian i18n active");

            // Headless rendering: Lo-Fi Dark ID, Nusantara Dark ID, Synthwave Dark EN, House Light ID
            app.Engine.CurrentStep = 4; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render LoFi dark ID ({app.W.LastFrameOps} ops)");

            app.Engine.LoadPreset(GroovePreset.Nusantara); app.Engine.CurrentStep = 8; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render Nusantara dark ID ({app.W.LastFrameOps} ops)");

            app.Engine.LoadPreset(GroovePreset.Synthwave); app.SetLang(Lang.En); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render Synthwave dark EN ({app.W.LastFrameOps} ops)");

            app.Engine.LoadPreset(GroovePreset.House); app.SetLang(Lang.Id); app.SetTheme(false); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render House light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
