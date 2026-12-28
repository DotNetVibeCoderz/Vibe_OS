using Buitenzorg.UI;
using RimbaQuest.Core;

namespace RimbaQuest.UI;

public sealed class RimbaApp
{
    public Window W { get; }
    public RimbaEngine Engine { get; }
    public RimbaView View { get; }
    public bool Dark { get; private set; }
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public RimbaApp(int width, int height, bool dark, bool demoQuest, bool headless)
    {
        Dark = dark;
        Engine = new RimbaEngine();
        if (demoQuest) Engine.LoadDemoQuest();
        View = new RimbaView(this);
        W = new Window("RimbaQuest", width, height, headless) { Content = View };
    }

    public void ToggleTheme() => Dark = !Dark;
}
