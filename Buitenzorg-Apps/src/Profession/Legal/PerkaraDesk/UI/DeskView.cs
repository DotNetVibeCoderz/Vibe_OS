using System;
using System.IO;
using Buitenzorg.UI;
using PerkaraDesk.Core;

namespace PerkaraDesk.UI;

public sealed class DeskView
{
    public Window W { get; }
    public Registry Engine { get; }
    public CaseView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public DeskView(int width, int height, bool dark, int startTab, bool headless = false, string? dataDir = null)
    {
        Dark = dark;
        ActiveTab = Math.Clamp(startTab, 0, 2);
        string dir = dataDir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/PERKARADESK" : Path.Combine(Path.GetTempPath(), "buitenzorg_perkaradesk"));
        Engine = new Registry(dir);
        View = new CaseView(this);
        W = new Window("PerkaraDesk — Buitenzorg OS", width, height, headless) { Content = View };
        W.Adaptive(_ => { View.InvalidateMeasure(); View.InvalidateVisual(); });
    }

    public void ToggleTheme() => Dark = !Dark;
    public void ToggleLang() => I18n.IsEn = !I18n.IsEn;
    public void ShowToast(string msg) => ToastText = msg;

    public static (bool Ok, string Report) RunSelfTest() => SelfTest.Run();
}
