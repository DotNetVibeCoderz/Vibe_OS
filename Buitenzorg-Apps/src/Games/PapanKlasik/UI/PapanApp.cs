using System;
using System.IO;
using Buitenzorg.UI;
using PapanKlasik.Core;
using Window = Buitenzorg.UI.Window;

namespace PapanKlasik.UI;

public sealed class PapanApp
{
    public readonly Window W;
    public readonly PapanWorkspace Workspace;
    public GamePalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public BoardGameKind Game { get; set; } = BoardGameKind.Reversi;
    public bool VsAi { get; set; } = true;
    public ReversiEngine Reversi { get; } = new();
    public ConnectFourEngine Connect4 { get; } = new();
    public SessionScore Scores { get; } = new();
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public PapanApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? (Directory.Exists("/data") ? "/data" : Path.GetTempPath()) : dataDir;
        P = GamePalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new PapanWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = GamePalette.Of(dark);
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

    public void ResetActiveGame()
    {
        if (Game == BoardGameKind.Reversi) Reversi.Reset();
        else Connect4.Reset();
        Workspace.InvalidateVisual();
    }

    public void PlayReversiClick(int r, int c)
    {
        if (!Reversi.PlayMove(r, c)) return;
        if (VsAi && !Reversi.GameOver && Reversi.CurrentPlayer == 2)
            Reversi.PlayAiMove();
        if (Reversi.GameOver)
        {
            if (Reversi.Winner == 1) Scores.ReversiP1Wins++;
            else if (Reversi.Winner == 2) Scores.ReversiP2Wins++;
        }
        Workspace.InvalidateVisual();
    }

    public void PlayConnect4Click(int col)
    {
        if (!Connect4.Drop(col)) return;
        if (VsAi && !Connect4.GameOver && Connect4.CurrentPlayer == 2)
            Connect4.PlayAiMove();
        if (Connect4.GameOver)
        {
            if (Connect4.Winner == 1) Scores.Connect4P1Wins++;
            else if (Connect4.Winner == 2) Scores.Connect4P2Wins++;
        }
        Workspace.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveScores()
    {
        string path = Scores.SavePpk(DataDir);
        ShowToast(I18n.SavedToast + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--game") { i++; Game = v.Equals("connect4", StringComparison.OrdinalIgnoreCase) ? BoardGameKind.ConnectFour : BoardGameKind.Reversi; }
            else if (a == "--demo-midgame") { Reversi.LoadDemoMidgame(); Connect4.LoadDemoMidgame(); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
        Workspace.InvalidateVisual();
        W.UpdateLayout();
    }
}
