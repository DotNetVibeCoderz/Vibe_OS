using Buitenzorg.UI;
using BoyEmu.Core;

namespace BoyEmu.UI;

public sealed class BoyApp
{
    public Window W { get; }
    public Sm83Cpu Cpu { get; }
    public BoyView View { get; }
    public bool Dark { get; private set; }
    public int RomIndex { get; private set; }
    public int PaletteIndex { get; private set; }
    public string Toast { get; private set; } = "";
    private string? _savedSlot;

    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public BoyApp(int width, int height, bool dark, int romIndex, int paletteIndex, int initialFrames, bool headless)
    {
        Dark = dark;
        PaletteIndex = Math.Clamp(paletteIndex, 0, 2);
        Cpu = new Sm83Cpu();
        SelectRom(romIndex, initialFrames);
        View = new BoyView(this);
        W = new Window("BoyEmu", width, height, headless) { Content = View };
    }

    public void SelectRom(int index, int bootFrames = 14)
    {
        RomIndex = Math.Clamp(index, 0, BuiltInRoms.All.Count - 1);
        var entry = BuiltInRoms.All[RomIndex];
        Cpu.LoadRom(entry.Data, entry.FileName);
        for (int i = 0; i < Math.Max(1, bootFrames); i++) Cpu.RunFrame();
        Toast = "";
    }

    public void ResetRom() => SelectRom(RomIndex, 6);
    public void ToggleTheme() => Dark = !Dark;
    public void NextPalette() => PaletteIndex = (PaletteIndex + 1) % 3;

    public void PulseButton(GbButton btn)
    {
        Cpu.Pressed = btn;
        for (int i = 0; i < 4; i++) Cpu.RunFrame();
        Cpu.Pressed = GbButton.None;
    }

    public void SaveSlot()
    {
        _savedSlot = Cpu.SaveState();
        Toast = I18n.T($"State .GBS tersimpan (Frame {Cpu.FrameCount})", $"Saved .GBS state (Frame {Cpu.FrameCount})");
    }

    public void LoadSlot()
    {
        if (_savedSlot != null && Cpu.LoadState(_savedSlot))
            Toast = I18n.T($"State .GBS dimuat (Frame {Cpu.FrameCount})", $"Loaded .GBS state (Frame {Cpu.FrameCount})");
        else
            Toast = I18n.T("Belum ada slot .GBS tersimpan.", "No .GBS save slot yet.");
    }
}
