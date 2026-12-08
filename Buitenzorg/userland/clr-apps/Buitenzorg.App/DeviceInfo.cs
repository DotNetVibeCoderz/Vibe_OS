// Buitenzorg.App -- what kind of device an app runs on (Sulur S4): the
// DEVICE_INFO syscall. Class, the shell's layout, the logical screen after
// rotation, the safe area an app should keep clear (notches, rounded corners,
// TV overscan, a round watch face), the inputs seen, the battery and the
// screen brightness. Off the device a desktop is simulated
// (`Simulate` changes it for tests).

using System;
using System.Runtime.InteropServices;

namespace Buitenzorg.App;

internal static class DeviceNative
{
    [DllImport("buitenzorg")] internal static extern int DeviceInfo(int[] values);
}

/// <summary>A snapshot of the device (see <see cref="Current"/>).</summary>
public sealed class DeviceInfo
{
    // classes (also Settings.DeviceClass)
    public const int Desktop = 0, Tablet = 1, Phone = 2, Tv = 3, Watch = 4, Hmi = 5;
    // shell layouts
    public const int LayoutDesktop = 0, LayoutTablet = 1, LayoutSaku = 2, LayoutTaman = 3, LayoutKiosk = 4, LayoutUbin = 5,
        LayoutPda = 6, LayoutHub = 7, LayoutCards = 8, LayoutTv = 9, LayoutWatch = 10;
    // input bits (bz_abi DeviceInfo::inputs)
    public const int InputKeyboard = 1, InputPointer = 2, InputTouch = 4, InputRemote = 8, InputGamepad = 16, InputPen = 32;

    public int Generation, Class, Layout, Width, Height, WidthMm, HeightMm;
    public int SafeTop, SafeRight, SafeBottom, SafeLeft, Rotation, Inputs, Flags;
    /// <summary>Battery percent, -1 = mains power (no battery).</summary>
    public int Battery;
    public int Brightness, Dpi, DiagonalTenths;

    public bool IsRound => (Flags & 1) != 0;
    public bool HasBattery => (Flags & 2) != 0;
    public bool IsCharging => (Flags & 4) != 0;
    public bool BatterySimulated => (Flags & 8) != 0;
    public bool IsPortrait => (Flags & 16) != 0;
    public bool IsHandheld => (Flags & 32) != 0;
    public bool ScreenOff => (Flags & 64) != 0;
    /// <summary>The user asked for large touch targets (gloves, industrial panels).</summary>
    public bool LargeTargets => (Flags & 128) != 0;
    public bool HasTouch => (Inputs & InputTouch) != 0;
    public bool HasKeyboard => (Inputs & InputKeyboard) != 0;
    public bool IsTv => Class == Tv;
    public bool IsWatch => Class == Watch;
    public bool IsPhone => Class == Phone;
    public bool IsKiosk => Layout == LayoutKiosk;

    /// <summary>The usable rectangle of a full-screen window (x, y, w, h).</summary>
    public (int X, int Y, int W, int H) SafeRect => (SafeLeft, SafeTop, Width - SafeLeft - SafeRight, Height - SafeTop - SafeBottom);

    /// <summary>The class name ("desktop", "phone", ...).</summary>
    public string ClassName => Class switch { Tablet => "tablet", Phone => "phone", Tv => "tv", Watch => "watch", Hmi => "hmi", _ => "desktop" };

    static DeviceInfo? _sim;
    public static bool IsSimulated { get; private set; }

    /// <summary>The device now (one syscall; cheap, but cache it per frame).</summary>
    public static DeviceInfo Current
    {
        get
        {
            if (_sim != null) return _sim.Copy();
            var v = new int[19];
            try
            {
                if (DeviceNative.DeviceInfo(v) == 0) return FromValues(v);
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { }
            IsSimulated = true;
            _sim = new DeviceInfo { Class = Desktop, Layout = LayoutDesktop, Width = 1280, Height = 720, Inputs = InputKeyboard | InputPointer, Battery = -1, Brightness = 100, Dpi = 96, DiagonalTenths = 153 };
            return _sim.Copy();
        }
    }

    /// <summary>Tests: pretend to be another device (class, w, h, round).</summary>
    public static void Simulate(int cls, int width, int height, bool round = false, int battery = -1)
    {
        IsSimulated = true;
        int layout = cls switch { Phone => LayoutSaku, Tablet => LayoutTablet, Tv => LayoutTv, Watch => LayoutWatch, Hmi => LayoutKiosk, _ => LayoutDesktop };
        int flags = (round ? 1 : 0) | (battery >= 0 ? 2 : 0) | (height > width ? 16 : 0) | (cls == Phone || cls == Tablet ? 32 : 0);
        int inputs = cls switch { Tv => InputRemote, Desktop => InputKeyboard | InputPointer, _ => InputTouch };
        int safe = round ? (int)(Math.Min(width, height) * 0.146) : cls == Tv ? Math.Min(width, height) / 20 : 0;
        _sim = new DeviceInfo
        {
            Generation = (_sim?.Generation ?? 0) + 1, Class = cls, Layout = layout, Width = width, Height = height,
            SafeTop = safe, SafeRight = safe, SafeBottom = safe, SafeLeft = safe, Inputs = inputs, Flags = flags,
            Battery = battery, Brightness = 100, Dpi = cls == Phone ? 320 : 96,
        };
    }

    /// <summary>Tests: back to the real device (or the default simulation).</summary>
    public static void ResetSimulation() { _sim = null; IsSimulated = false; }

    static DeviceInfo FromValues(int[] v) => new DeviceInfo
    {
        Generation = v[0], Class = v[1], Layout = v[2], Width = v[3], Height = v[4], WidthMm = v[5], HeightMm = v[6],
        SafeTop = v[7], SafeRight = v[8], SafeBottom = v[9], SafeLeft = v[10], Rotation = v[11], Inputs = v[12], Flags = v[13],
        Battery = v[14], Brightness = v[15], Dpi = v[16], DiagonalTenths = v[17],
    };

    DeviceInfo Copy() => new DeviceInfo
    {
        Generation = Generation, Class = Class, Layout = Layout, Width = Width, Height = Height, WidthMm = WidthMm, HeightMm = HeightMm,
        SafeTop = SafeTop, SafeRight = SafeRight, SafeBottom = SafeBottom, SafeLeft = SafeLeft, Rotation = Rotation, Inputs = Inputs, Flags = Flags,
        Battery = Battery, Brightness = Brightness, Dpi = Dpi, DiagonalTenths = DiagonalTenths,
    };
}
