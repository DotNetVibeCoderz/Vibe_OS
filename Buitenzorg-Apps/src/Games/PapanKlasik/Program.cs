using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using PapanKlasik.Core;
using PapanKlasik.UI;

namespace PapanKlasik;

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

        var app = new PapanApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("PAPANKLASIK: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("PapanKlasik");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "PPKL_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            // 1. Reversi legal moves, flipping & AI
            var rev = new ReversiEngine();
            c.That(rev.GetLegalMoves(1).Count == 4, "Reversi opening has 4 legal moves");
            c.That(rev.PlayMove(2, 3) && rev.CountDiscs() == (4, 1), "Reversi (2,3) flips disc -> 4 vs 1");
            c.That(rev.PlayAiMove() && rev.CountDiscs().White >= 2, "Reversi AI replies legally");

            // 2. Connect Four gravity, threat blocking AI & 4-in-a-row detection
            var c4 = new ConnectFourEngine();
            c4.Drop(0); c4.Drop(6); // P1 (5,0), P2 (5,6)
            c4.Drop(1); c4.Drop(6); // P1 (5,1), P2 (4,6)
            c4.Drop(2);             // P1 has 3 in a row (0,1,2) -> P2 AI MUST block col 3!
            int aiBlock = c4.ChooseBestColumn(2);
            c.That(aiBlock == 3, $"Connect Four Alpha-Beta AI blocks horizontal 3-in-a-row (col {aiBlock})");

            var c4Win = new ConnectFourEngine();
            c4Win.Drop(0); c4Win.Drop(1);
            c4Win.Drop(0); c4Win.Drop(1);
            c4Win.Drop(0); c4Win.Drop(1);
            c4Win.Drop(0); // P1 vertical 4-in-a-row!
            c.That(c4Win.GameOver && c4Win.Winner == 1 && c4Win.WinLine.Count == 4, "Connect Four vertical 4-in-a-row victory detected");

            // 3. Skia board bitmaps
            using var rb = BoardArt.RenderReversi(rev, 360, true);
            using var cb = BoardArt.RenderConnectFour(c4Win, 420, 360, 3, true);
            c.That(rb != null && rb.Width == 360 && cb != null && cb.Width == 420, "Skia Reversi & Connect4 boards rendered");

            // 4. Scoreboard .PPK roundtrip
            var sc = new SessionScore { ReversiP1Wins = 3, ReversiP2Wins = 1, Connect4P1Wins = 2, Connect4P2Wins = 4 };
            string ppk = sc.SavePpk(tmpDir);
            var loaded = SessionScore.LoadPpk(ppk);
            c.That(loaded.ReversiP1Wins == 3 && loaded.Connect4P2Wins == 4, "PPK scoreboard roundtrip exact");

            // 5. Bilingual ID/EN
            I18n.Current = Lang.Id;
            bool idOk = I18n.GameConnect4 == "Empat Beruntun";
            I18n.Current = Lang.En;
            bool enOk = I18n.GameConnect4 == "Connect Four";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            // 6. Headless UI renders across both games & themes
            var app = new PapanApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--game", "reversi", "--demo-midgame", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"headless Reversi render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--game", "connect4", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && !app.Dark, $"headless Connect4 render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: PAPANKLASIK OK");
        return c.Ok ? 0 : 1;
    }
}
