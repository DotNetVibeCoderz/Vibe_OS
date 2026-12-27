using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using NadaLatih.Core;
using NadaLatih.UI;

namespace NadaLatih;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        try { I18n.Current = Settings.Get(Settings.LanguageKey) == 1 ? Lang.En : Lang.Id; }
        catch { I18n.Current = Lang.Id; }

        if (Array.IndexOf(args, "--selftest") >= 0)
            return RunSelftest();

        int initW = 1020, initH = 620;
        for (int i = 0; i + 2 < args.Length; i++)
        {
            if (args[i] == "--size" && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                initW = Math.Clamp(w, 640, 1240);
                initH = Math.Clamp(h, 440, 680);
                break;
            }
        }

        var app = new NadaApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("NADALATIH: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("NadaLatih");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "NADA_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            c.That(Math.Abs(MusicTheory.MidiToFreq(69) - 440.0) < 1e-6, "A4 (MIDI 69) = 440.00 Hz");
            c.That(Math.Abs(MusicTheory.MidiToFreq(60) - 261.625565) < 0.01, "C4 (MIDI 60) = 261.63 Hz");
            c.That(MusicTheory.MidiName(60) == "C4" && MusicTheory.MidiName(69) == "A4", "MIDI note naming exact");

            var cmaj7 = MusicTheory.ChordMidiNotes(0, 2);
            c.That(cmaj7.Length == 4 && cmaj7[0] == 60 && cmaj7[3] == 71, "C Major 7th chord MIDI [60,64,67,71]");

            var pelog = MusicTheory.ScalePitchClasses(0, 3);
            c.That(pelog.Count == 5 && pelog.Contains(0) && pelog.Contains(1) && pelog.Contains(7), "Nusantara Pelog 5-note scale");

            string wav = MusicTheory.ExportChordWav(Path.Combine(tmpDir, "test.wav"), 0, 2, 120);
            byte[] wb = File.ReadAllBytes(wav);
            bool wavMagic = wb.Length > 44000 && wb[0] == 'R' && wb[1] == 'I' && wb[2] == 'F' && wb[3] == 'F' && wb[8] == 'W' && wb[9] == 'A';
            c.That(wavMagic, $"16-bit 44.1kHz PCM WAV exported ({wb.Length} bytes)");

            var bmp = WaveArt.RenderChordWave(cmaj7, 360, 140, MusicPalette.Of(true));
            c.That(bmp != null && bmp.Width == 360 && bmp.Height == 140, "Skia harmonic waveform bitmap rendered");

            I18n.Current = Lang.Id;
            bool idOk = I18n.TabPiano == "Piano & Akor" && MusicTheory.Scales[3].Name == "Pelog Nusantara";
            I18n.Current = Lang.En;
            bool enOk = I18n.TabPiano == "Piano & Chords" && MusicTheory.Scales[3].Name == "Nusantara Pelog";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new NadaApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--tab", "piano", "--root", "0", "--chord", "2", "--scale", "3", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 50, $"headless piano studio render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--tab", "ear", "--answer-demo", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && app.QuizScore == 1 && !app.Dark, $"headless ear quiz render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: NADALATIH OK");
        return c.Ok ? 0 : 1;
    }
}
