// Buitenzorg.App -- desktop settings and sound for managed apps: theme,
// wallpaper, screensaver (+ its delay), animations, cursor size (the SETTING
// syscall), and the sound card (AUDIO_* syscalls). Off the device (dotnet on a
// PC) both answer from an in-memory simulation, so a Settings app runs anywhere.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Buitenzorg.App;

internal static class SettingsNative
{
    [DllImport("buitenzorg")] internal static extern int SettingGet(int key);
    [DllImport("buitenzorg")] internal static extern int SettingSet(int key, int value);
    [DllImport("buitenzorg")] internal static extern int SettingCount(int key);
    [DllImport("buitenzorg")] internal static extern string SettingName(int key, int index, int description);
    [DllImport("buitenzorg")] internal static extern long AudioStat(int field);
    [DllImport("buitenzorg")] internal static extern int AudioSetVolume(int percent);
    [DllImport("buitenzorg")] internal static extern int AudioTone(int hz, int ms);
    [DllImport("buitenzorg")] internal static extern int AudioWrite(byte[] data, int offset, int count, int format);
    [DllImport("buitenzorg")] internal static extern int AudioQueuedMs();
    [DllImport("buitenzorg")] internal static extern int AudioAppVolume(long pid, int volume);
}

/// <summary>The precision touch pad of a laptop, if there is one (shell <c>touchpad</c>).</summary>
public sealed class TouchPadSettings
{
    /// <summary>What it is; empty = none (an older pad works as a mouse).</summary>
    public string Name = "";
    /// <summary>Precision touch pad mode enabled (false = plain mouse fallback).</summary>
    public bool Enabled = true;
    public bool TapToClick = true;
    /// <summary>Double-tap and slide at the same spot drags.</summary>
    public bool TapDrag = true;
    /// <summary>Adaptive pointer acceleration (false = flat 1:1 linear speed).</summary>
    public bool Accel = true;
    /// <summary>The content follows the fingers.</summary>
    public bool Natural = true;
    /// <summary>1 to 10.</summary>
    public int Speed = 5;
    static TouchPadSettings? _sim;

    public static TouchPadSettings Read()
    {
        if (!Shell.IsAvailable) return _sim ??= new TouchPadSettings { Name = "simulasi" };
        var t = new TouchPadSettings();
        foreach (var line in Shell.Run("touchpad --raw").Lines)
        {
            int eq = line.IndexOf('=');
            if (eq < 0) continue;
            string v = line.Substring(eq + 1).Trim();
            switch (line.Substring(0, eq))
            {
                case "pad": t.Name = v; break;
                case "enabled": t.Enabled = v != "off"; break;
                case "tap": t.TapToClick = v == "on"; break;
                case "drag": t.TapDrag = v == "on"; break;
                case "accel": t.Accel = v == "on"; break;
                case "natural": t.Natural = v == "on"; break;
                case "speed": if (int.TryParse(v, out int n)) t.Speed = Math.Clamp(n, 1, 10); break;
            }
        }
        return t;
    }

    /// <summary>Uses and keeps these choices.</summary>
    public void Save()
    {
        if (!Shell.IsAvailable) { _sim = this; return; }
        Shell.Run("touchpad " + (Enabled ? "on" : "off"));
        Shell.Run("touchpad tap " + (TapToClick ? "on" : "off"));
        Shell.Run("touchpad drag " + (TapDrag ? "on" : "off"));
        Shell.Run("touchpad accel " + (Accel ? "on" : "off"));
        Shell.Run("touchpad natural " + (Natural ? "on" : "off"));
        Shell.Run("touchpad speed " + Math.Clamp(Speed, 1, 10));
    }

    /// <summary>Restores factory defaults.</summary>
    public void Reset()
    {
        Enabled = true;
        TapToClick = true;
        TapDrag = true;
        Accel = true;
        Natural = true;
        Speed = 5;
        if (!Shell.IsAvailable) { _sim = this; return; }
        Shell.Run("touchpad reset");
    }
}

/// <summary>Relative mouse settings: speed, acceleration, button swap, natural scroll (shell <c>mouse</c>).</summary>
public sealed class MouseSettings
{
    /// <summary>1 to 10 (5 = 100% exact 1:1).</summary>
    public int Speed = 5;
    /// <summary>Optional ballistic pointer acceleration.</summary>
    public bool Accel;
    /// <summary>Swap left and right buttons (left-handed mode).</summary>
    public bool SwapButtons;
    /// <summary>Natural wheel scrolling (invert scroll direction).</summary>
    public bool NaturalScroll;
    static MouseSettings? _sim;

    public static int SpeedPercent(int speed)
    {
        int s = Math.Clamp(speed, 1, 10);
        return s <= 5 ? 25 + s * 15 : 100 + (s - 5) * 20;
    }

    public static MouseSettings Read()
    {
        if (!Shell.IsAvailable) return _sim ??= new MouseSettings();
        var m = new MouseSettings();
        foreach (var line in Shell.Run("mouse --raw").Lines)
        {
            int eq = line.IndexOf('=');
            if (eq < 0) continue;
            string v = line.Substring(eq + 1).Trim();
            switch (line.Substring(0, eq))
            {
                case "speed": if (int.TryParse(v, out int n)) m.Speed = Math.Clamp(n, 1, 10); break;
                case "accel": m.Accel = v == "on"; break;
                case "swap": m.SwapButtons = v == "on"; break;
                case "natural": m.NaturalScroll = v == "on"; break;
            }
        }
        return m;
    }

    public void Save()
    {
        if (!Shell.IsAvailable) { _sim = this; return; }
        Shell.Run("mouse speed " + Math.Clamp(Speed, 1, 10));
        Shell.Run("mouse accel " + (Accel ? "on" : "off"));
        Shell.Run("mouse swap " + (SwapButtons ? "on" : "off"));
        Shell.Run("mouse natural " + (NaturalScroll ? "on" : "off"));
    }

    public void Reset()
    {
        Speed = 5;
        Accel = false;
        SwapButtons = false;
        NaturalScroll = false;
        if (!Shell.IsAvailable) { _sim = this; return; }
        Shell.Run("mouse reset");
    }
}

/// <summary>The desktop's settings (what the shell's theme / bg / saver / anim / cursor change).</summary>
public static class Settings
{
    public const int ThemeKey = 0, WallpaperKey = 1, ScreensaverKey = 2, ScreensaverDelayKey = 3, AnimationsKey = 4, LargeCursorKey = 5,
        TimeZoneKey = 6, LanguageKey = 7, Clock24HourKey = 8, ClockKey = 9, UiFontKey = 10, MonoFontKey = 11,
        ResolutionKey = 12, UiScaleKey = 13, IconPackKey = 14, DeviceProfileKey = 15, OrientationKey = 16, OskKey = 17,
        ShellModeKey = 18, ShellPackKey = 19, DeviceClassKey = 20, BrightnessKey = 21, ScreenTimeoutKey = 22,
        OverscanKey = 23, WatchFaceKey = 24, TouchModeKey = 25, OskHandKey = 26, AudioOutputKey = 27, AudioInputKey = 28;

    static bool _sim;
    static readonly int[] SimValues = { 10, 0, 0, 600, 1, 0, 0, 0, 1, 0, 2, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 100, 0, 0, 0, 0, 0, 0, 0 };
    static long _simAdjust;
    static readonly string[][] SimNames =
    {
        new[] { "dark", "light", "neo-brutalism", "clean", "material", "bento", "classic-linux", "classic-windows", "sun", "beos", "kebun" },
        new[] { "nature", "futuristic", "city", "art", "surreal", "imaginary", "space", "minimal" },
        new[] { "starfield", "mystify", "pipes", "marquee", "bouncing", "blank", "off" },
        Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
        new[] { "WIB", "WITA", "WIT", "UTC", "SGT", "ICT", "JST", "AEST", "IST", "GST", "CET", "EST" },
        new[] { "Bahasa Indonesia", "English" },
        Array.Empty<string>(), Array.Empty<string>(),
        new[] { "Bitmap (Noto Sans Mono)", "JetBrains Mono", "Plus Jakarta Sans" },
        new[] { "Bitmap (Noto Sans Mono)", "JetBrains Mono" },
        new[] { "800x600", "1024x768", "1280x720", "1280x800", "1366x768", "1440x900", "1600x900", "1920x1080" },
        new[] { "100 %", "110 %", "125 %" },
        new[] { "bawaan", "daun" },
        new[] { "otomatis", "desktop", "tablet", "phone", "tv", "watch", "hmi" },
        new[] { "auto", "landscape", "portrait" },
        new[] { "otomatis", "selalu", "tidak pernah" },
        new[] { "otomatis", "manual" },
        new[] { "kebun", "kebun-tablet", "kebun-saku", "taman", "kios" },
        new[] { "desktop", "tablet", "phone", "tv", "watch", "hmi" },
        Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
        new[] { "analog", "digital", "kebun", "minimal" },
        new[] { "normal", "besar" },
        new[] { "mati", "kiri", "kanan" },
        new[] { "Otomatis", "Speaker", "Headphone", "Audio USB" },
        new[] { "Otomatis", "Mikrofon bawaan", "Colokan mikrofon" },
    };
    static readonly int[] SimZoneMinutes = { 420, 480, 540, 0, 480, 420, 540, 600, 330, 240, 60, -300 };

    static bool Fallback(Exception e) { if (e is DllNotFoundException || e is EntryPointNotFoundException) { _sim = true; return true; } return false; }

    /// <summary>True off the device, against the in-memory simulation.</summary>
    public static bool IsSimulated { get { _ = Get(ThemeKey); return _sim; } }

    public static int Get(int key)
    {
        if (_sim && key == ClockKey)
            return (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() + SimZoneMinutes[SimValues[TimeZoneKey]] * 60L + _simAdjust);
        if (_sim) return key >= 0 && key < SimValues.Length ? SimValues[key] : -1;
        try { return SettingsNative.SettingGet(key); }
        catch (Exception e) when (Fallback(e)) { return Get(key); }
    }

    public static bool Set(int key, int value)
    {
        if (key == DeviceClassKey) return false; // read only
        if (_sim)
        {
            if (key < 0 || key >= SimValues.Length) return false;
            if (key == ClockKey)
            {
                _simAdjust = value - (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + SimZoneMinutes[SimValues[TimeZoneKey]] * 60L);
                return true;
            }
            if (key < SimNames.Length && SimNames[key].Length > 0 && (value < 0 || value >= SimNames[key].Length)) return false;
            SimValues[key] = value;
            return true;
        }
        try { return SettingsNative.SettingSet(key, value) == 0; }
        catch (Exception e) when (Fallback(e)) { return Set(key, value); }
    }

    /// <summary>The choices of a list setting (themes, wallpapers, screensavers + "off").</summary>
    public static List<string> Choices(int key, bool descriptions = false)
    {
        var list = new List<string>();
        if (!_sim)
        {
            try
            {
                int n = SettingsNative.SettingCount(key);
                for (int i = 0; i < n; i++) list.Add(SettingsNative.SettingName(key, i, descriptions ? 1 : 0));
                return list;
            }
            catch (Exception e) when (Fallback(e)) { }
        }
        if (key >= 0 && key < SimNames.Length)
            foreach (var s in SimNames[key]) list.Add(descriptions ? "(" + s + ")" : s);
        return list;
    }

    public static int Theme { get => Get(ThemeKey); set => Set(ThemeKey, value); }
    public static int Wallpaper { get => Get(WallpaperKey); set => Set(WallpaperKey, value); }
    public static int Screensaver { get => Get(ScreensaverKey); set => Set(ScreensaverKey, value); }
    public static int ScreensaverDelaySeconds { get => Get(ScreensaverDelayKey); set => Set(ScreensaverDelayKey, value); }
    public static bool Animations { get => Get(AnimationsKey) == 1; set => Set(AnimationsKey, value ? 1 : 0); }
    public static bool LargeCursor { get => Get(LargeCursorKey) == 1; set => Set(LargeCursorKey, value ? 1 : 0); }
    /// <summary>The desktop's font: an index into <c>Choices(UiFontKey)</c>, 0 = the bitmap font.</summary>
    public static int UiFont { get => Get(UiFontKey); set => Set(UiFontKey, value); }
    /// <summary>The terminal's font: an index into <c>Choices(MonoFontKey)</c>, 0 = the bitmap font.</summary>
    public static int MonoFont { get => Get(MonoFontKey); set => Set(MonoFontKey, value); }
    /// <summary>The screen resolution: an index into <c>Choices(ResolutionKey)</c> ("1280x720");
    /// kept on /disk, it takes effect at the next start (std VGA displays).</summary>
    public static int Resolution { get => Get(ResolutionKey); set => Set(ResolutionKey, value); }
    /// <summary>Text size of the desktop and apps: an index into <c>Choices(UiScaleKey)</c> (100 / 110 / 125 %).</summary>
    public static int UiScale { get => Get(UiScaleKey); set => Set(UiScaleKey, value); }
    /// <summary>Icon pack: an index into <c>Choices(IconPackKey)</c>, 0 = the built-in icons, then /disk/ICONS/*.BIN.</summary>
    public static int IconPack { get => Get(IconPackKey); set => Set(IconPackKey, value); }
    /// <summary>Device profile: 0 = automatic (from the screen size and inputs), then
    /// desktop, tablet, phone, tv, watch, hmi (<c>Choices(DeviceProfileKey)</c>). A
    /// <c>bz.profile=</c> boot override still wins until the next start.</summary>
    public static int DeviceProfile { get => Get(DeviceProfileKey); set => Set(DeviceProfileKey, value); }
    /// <summary>Screen orientation preference: 0 automatic, 1 landscape, 2 portrait.</summary>
    public static int Orientation { get => Get(OrientationKey); set => Set(OrientationKey, value); }
    /// <summary>On-screen keyboard: 0 automatic (not on a desktop without a touch screen), 1 always, 2 never.</summary>
    public static int OnScreenKeyboard { get => Get(OskKey); set => Set(OskKey, value); }
    /// <summary>Shell selection: 0 automatic (the best shell package for the device profile), 1 manual.</summary>
    public static int ShellMode { get => Get(ShellModeKey); set => Set(ShellModeKey, value); }
    /// <summary>The active shell package: an index into <c>Choices(ShellPackKey)</c> (kebun, kebun-tablet,
    /// kebun-saku, taman, kios, then /disk/SHELLS/*.SHL). Setting it switches <see cref="ShellMode"/> to manual.</summary>
    public static int ShellPack
    {
        get => Get(ShellPackKey);
        set { if (Set(ShellPackKey, value) && _sim) SimValues[ShellModeKey] = 1; }
    }

    public const int Desktop = 0, Tablet = 1, Phone = 2, Tv = 3, Watch = 4, Hmi = 5;
    /// <summary>The device class in force (read only): <see cref="Desktop"/>, <see cref="Tablet"/>,
    /// <see cref="Phone"/> ... -- what <see cref="DeviceProfile"/>, a boot override or the automatic
    /// rules decided. A kernel without the setting reads as a desktop.</summary>
    public static int DeviceClass { get { int v = Get(DeviceClassKey); return v < 0 || v > Hmi ? Desktop : v; } }
    /// <summary>A phone or a tablet: touch first, no keyboard to count on.</summary>
    public static bool IsHandheld { get { int c = DeviceClass; return c == Phone || c == Tablet; } }

    /// <summary>Screen brightness 5..100 % (a backlight when there is one, else the picture is dimmed).</summary>
    public static int Brightness { get => Get(BrightnessKey); set => Set(BrightnessKey, Math.Clamp(value, 5, 100)); }
    /// <summary>Seconds of no input before the screen turns off (0 = never).</summary>
    public static int ScreenTimeout { get => Get(ScreenTimeoutKey); set => Set(ScreenTimeoutKey, Math.Max(0, value)); }
    /// <summary>TV overscan in percent of each edge (0..10).</summary>
    public static int Overscan { get => Get(OverscanKey); set => Set(OverscanKey, Math.Clamp(value, 0, 10)); }
    /// <summary>The watch face (0 analog, 1 digital, 2 kebun, 3 minimal).</summary>
    public static int WatchFace { get => Get(WatchFaceKey); set => Set(WatchFaceKey, value); }
    /// <summary>Large touch targets (gloves, industrial panels).</summary>
    public static bool LargeTouchTargets { get => Get(TouchModeKey) == 1; set => Set(TouchModeKey, value ? 1 : 0); }
    /// <summary>One-handed on-screen keyboard: 0 off, 1 left, 2 right (screens under 960 px wide).</summary>
    public static int OskHand { get => Get(OskHandKey); set => Set(OskHandKey, value); }
    /// <summary>Off the device: pretend to be another class (tests of adaptive layouts).</summary>
    public static void SimulateDeviceClass(int c) { _ = Get(ThemeKey); if (_sim) SimValues[DeviceClassKey] = c; }
}

/// <summary>Date, time and region: the time zone, the interface language, 12/24-hour clock,
/// and setting the clock (the "Tanggal & Waktu" app; the tray clock follows).</summary>
public static class Region
{
    /// <summary>Short zone names ("WIB", ...).</summary>
    public static List<string> TimeZones => Settings.Choices(Settings.TimeZoneKey);
    /// <summary>Places + UTC offset of each zone.</summary>
    public static List<string> TimeZoneDescriptions => Settings.Choices(Settings.TimeZoneKey, descriptions: true);
    public static List<string> Languages => Settings.Choices(Settings.LanguageKey);

    public static int TimeZone { get => Settings.Get(Settings.TimeZoneKey); set => Settings.Set(Settings.TimeZoneKey, value); }
    public static int Language { get => Settings.Get(Settings.LanguageKey); set => Settings.Set(Settings.LanguageKey, value); }
    public static bool Use24Hour { get => Settings.Get(Settings.Clock24HourKey) != 0; set => Settings.Set(Settings.Clock24HourKey, value ? 1 : 0); }

    /// <summary>The local date and time (the RTC + time zone + correction).</summary>
    public static DateTime LocalTime
    {
        get => DateTime.UnixEpoch.AddSeconds((uint)Settings.Get(Settings.ClockKey));
        set => Settings.Set(Settings.ClockKey, (int)(uint)(value - DateTime.UnixEpoch).TotalSeconds);
    }

    /// <summary>"16:05" or "4:05 PM", following the 12/24-hour setting.</summary>
    public static string FormatTime(DateTime t, bool seconds = false)
    {
        string s = seconds ? ":" + t.Second.ToString("00") : "";
        if (Use24Hour) return t.Hour.ToString("00") + ":" + t.Minute.ToString("00") + s;
        int h = t.Hour % 12 == 0 ? 12 : t.Hour % 12;
        return h + ":" + t.Minute.ToString("00") + s + (t.Hour < 12 ? " AM" : " PM");
    }

    static readonly string[] DaysId = { "Minggu", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu" };
    static readonly string[] DaysEn = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
    static readonly string[] MonthsId = { "Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember" };
    static readonly string[] MonthsEn = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    /// <summary>"Selasa, 3 November 2026" (or the English form).</summary>
    public static string FormatDate(DateTime t)
    {
        bool en = Language == 1;
        int wd = (int)t.DayOfWeek;
        return en ? DaysEn[wd] + ", " + MonthsEn[t.Month - 1] + " " + t.Day + ", " + t.Year
                  : DaysId[wd] + ", " + t.Day + " " + MonthsId[t.Month - 1] + " " + t.Year;
    }
}

/// <summary>The sound card: volume, mute, a test tone.</summary>
public static class Audio
{
    static bool _sim;
    static int _simVolume = 70;
    static bool Fallback(Exception e) { if (e is DllNotFoundException || e is EntryPointNotFoundException) { _sim = true; return true; } return false; }

    static long Stat(int field)
    {
        if (_sim) return field switch { 0 => 1, 1 => 48000, 2 => 2, 3 => 16, 4 => _simVolume, 5 => _simVolume == 0 ? 1 : 0, _ => -1 };
        try { return SettingsNative.AudioStat(field); }
        catch (Exception e) when (Fallback(e)) { return Stat(field); }
    }

    /// <summary>Is a sound card present (a PC's AC'97; none on a Raspberry Pi yet)?</summary>
    public static bool IsPresent => Stat(0) == 1;
    public static int SampleRate => (int)Stat(1);
    /// <summary>Master volume, 0-100.</summary>
    public static int Volume
    {
        get => (int)Math.Max(0, Stat(4));
        set
        {
            int v = Math.Clamp(value, 0, 100);
            if (_sim) { _simVolume = v; return; }
            try { SettingsNative.AudioSetVolume(v); }
            catch (Exception e) when (Fallback(e)) { _simVolume = v; }
        }
    }
    public static bool IsMuted => Stat(5) == 1;

    /// <summary>Where sound can go on this machine; the first choice lets the
    /// system decide. The list changes when a USB sound card comes or goes.</summary>
    public static List<string> Outputs => Settings.Choices(Settings.AudioOutputKey);
    /// <summary>A few words on each of <see cref="Outputs"/>, as they are now.</summary>
    public static List<string> OutputDetails => Settings.Choices(Settings.AudioOutputKey, true);
    public static int Output { get => Math.Max(0, Settings.Get(Settings.AudioOutputKey)); set => Settings.Set(Settings.AudioOutputKey, value); }
    /// <summary>What recordings can come from.</summary>
    public static List<string> Inputs => Settings.Choices(Settings.AudioInputKey);
    public static List<string> InputDetails => Settings.Choices(Settings.AudioInputKey, true);
    public static int Input { get => Math.Max(0, Settings.Get(Settings.AudioInputKey)); set => Settings.Set(Settings.AudioInputKey, value); }

    /// <summary>How loud it is now, 0..1 each: the output's left and right
    /// (the mix of all programs, before the master volume) and the input's
    /// (what a recording program gets; 0 while none records).</summary>
    public static (double OutLeft, double OutRight, double InLeft, double InRight) Levels
    {
        get
        {
            if (_sim) { double t = Environment.TickCount64 / 300.0; return (0.5 + 0.4 * Math.Sin(t), 0.5 + 0.4 * Math.Sin(t + 0.6), 0, 0); }
            uint v;
            try { v = (uint)Native.AudioRead(4, null); }
            catch (Exception e) when (Fallback(e)) { return Levels; }
            return ((v & 255) / 255.0, (v >> 8 & 255) / 255.0, (v >> 16 & 255) / 255.0, (v >> 24) / 255.0);
        }
    }
    /// <summary>The PCM format word of AUDIO_WRITE: rate | channels &lt;&lt; 20 | bits &lt;&lt; 24.</summary>
    public static int Format(int rate, int channels, int bits) => rate | channels << 20 | bits << 24;

    /// <summary>Whether the card streams (the mixer: PCs today).</summary>
    public static bool CanStream
    {
        get
        {
            if (_sim) return false;
            try { return SettingsNative.AudioQueuedMs() >= 0; }
            catch (Exception e) when (Fallback(e)) { return false; }
        }
    }

    /// <summary>Queue PCM in this program's mixer stream: returns the bytes taken
    /// (fewer when about two seconds are already queued -- write the rest later),
    /// -1 without a streaming card. Off the device everything is "taken".</summary>
    public static int Write(byte[] data, int offset, int count, int format)
    {
        if (_sim) return count;
        try { return SettingsNative.AudioWrite(data, offset, count, format); }
        catch (Exception e) when (Fallback(e)) { return count; }
    }

    /// <summary>Milliseconds of this program's stream not played yet.</summary>
    public static int QueuedMs
    {
        get
        {
            if (_sim) return 0;
            try { return Math.Max(0, SettingsNative.AudioQueuedMs()); }
            catch (Exception e) when (Fallback(e)) { return 0; }
        }
    }

    /// <summary>A program's volume in the mixer (pid 0 = this one).</summary>
    public static int AppVolume(long pid = 0, int set = -1)
    {
        if (_sim) return set < 0 ? 100 : set;
        try { return SettingsNative.AudioAppVolume(pid, set); }
        catch (Exception e) when (Fallback(e)) { return set < 0 ? 100 : set; }
    }

    /// <summary>Play a sine tone (blocks for its length).</summary>
    public static bool Beep(int hz = 880, int ms = 200)
    {
        if (_sim) return true;
        try { return SettingsNative.AudioTone(hz, ms) == 0; }
        catch (Exception e) when (Fallback(e)) { return true; }
    }
}

/// <summary>One attached USB printer reported by the kernel (<c>printer --raw</c>).</summary>
public sealed class PrinterInfo
{
    public int Index;
    public string Name = "";
    public string UsbId = "";
    public string Driver = "";
    public string StatusCode = "ready";
    public string StatusText = "Siap mencetak";
    public string DeviceId = "";
}

/// <summary>USB printer discovery and printing actions (<c>printer</c> / <c>print</c>).</summary>
public static class Printers
{
    static readonly List<PrinterInfo> SimPrinters = new()
    {
        new PrinterInfo
        {
            Index = 0,
            Name = "Canon PIXMA E410 (simulasi)",
            UsbId = "04A9:181E",
            Driver = "Canon PIXMA (IVEC/BJRaster3)",
            StatusCode = "ready",
            StatusText = "Siap mencetak",
            DeviceId = "MFG:Canon;CMD:BJL,BJRaster3,BSCCe,IVEC;MDL:E410 series;CLS:PRINTER;",
        }
    };

    public static List<PrinterInfo> List()
    {
        if (!Shell.IsAvailable) return new List<PrinterInfo>(SimPrinters);
        var list = new List<PrinterInfo>();
        foreach (var line in Shell.Run("printer --raw").Lines)
        {
            if (!line.StartsWith("@p\t")) continue;
            var f = line.Split('\t');
            if (f.Length < 8) continue;
            int.TryParse(f[1], out int idx);
            list.Add(new PrinterInfo
            {
                Index = idx,
                Name = f[2],
                UsbId = f[3],
                Driver = f[4],
                StatusCode = f[5],
                StatusText = f[6],
                DeviceId = f[7] == "-" ? "" : f[7],
            });
        }
        return list;
    }

    public static (bool Ok, string Message) PrintTest(int index = 0, bool mono = false)
    {
        if (!Shell.IsAvailable)
            return (true, "Halaman uji terkirim ke " + SimPrinters[0].Name + (mono ? " (hitam-putih)." : " (warna CMYK)."));
        var r = Shell.Run("print test --printer " + index + (mono ? " --mono" : ""));
        string msg = r.Output.Trim();
        return (!msg.StartsWith("Gagal") && !msg.StartsWith("print:"), msg.Length > 0 ? msg : "Halaman uji terkirim.");
    }

    public static (bool Ok, string Message) PrintFile(string path, int index = 0, bool mono = false)
    {
        string clean = (path ?? "").Trim();
        if (clean.Length == 0 || clean.Contains(' ') || clean.Contains('"') || clean.Contains(';') || clean.Contains('|'))
            return (false, "Path berkas tidak boleh kosong atau berisi spasi/karakter khusus.");
        if (!Shell.IsAvailable)
            return (true, "Berkas " + clean + " terkirim ke " + SimPrinters[0].Name + (mono ? " (mono)." : " (warna)."));
        var r = Shell.Run("print " + clean + " --printer " + index + (mono ? " --mono" : ""));
        string msg = r.Output.Trim();
        return (!msg.StartsWith("Gagal") && !msg.StartsWith("print:"), msg.Length > 0 ? msg : "Berkas terkirim.");
    }

    public static (bool Ok, string Message) Reset(int index = 0)
    {
        if (!Shell.IsAvailable)
            return (true, "printer #" + index + ": USB SOFT_RESET terkirim (simulasi).");
        var r = Shell.Run("printer reset " + index);
        string msg = r.Output.Trim();
        return (!msg.Contains("gagal") && !msg.Contains("tidak ada"), msg.Length > 0 ? msg : "Reset terkirim.");
    }
}
