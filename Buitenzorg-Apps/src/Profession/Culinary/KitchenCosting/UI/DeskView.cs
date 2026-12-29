using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using KitchenCosting.Core;

namespace KitchenCosting.UI;

public sealed class DeskView
{
    public Window W { get; }
    public Kitchen Engine { get; }
    public KitchenView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public DeskView(int width, int height, bool dark, int startTab, bool headless = false, string? dataDir = null)
    {
        Dark = dark;
        ActiveTab = Math.Clamp(startTab, 0, 2);
        string dir = dataDir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/KITCHENCOSTING" : Path.Combine(Path.GetTempPath(), "buitenzorg_kitchencost"));
        Engine = new Kitchen(dir);
        View = new KitchenView(this);
        W = new Window("KitchenCosting — Buitenzorg OS", width, height, headless) { Content = View };
        W.Adaptive(_ => { View.InvalidateMeasure(); View.InvalidateVisual(); });
    }

    public void ToggleTheme() => Dark = !Dark;
    public void ToggleLang() => I18n.IsEn = !I18n.IsEn;
    public void ShowToast(string msg) => ToastText = msg;

    public static (bool Ok, string Report) RunSelfTest() => SelfTest.Run();
}
