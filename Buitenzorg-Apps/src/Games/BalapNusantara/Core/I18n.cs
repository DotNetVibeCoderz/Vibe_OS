namespace BalapNusantara.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "BalapNusantara";
    public static string Subtitle => T("Balap Arkade Pseudo-3D Sirkuit Nusantara", "Pseudo-3D Nusantara Arcade Circuit Racer");
    public static string StartBtn => T("Mulai Balap", "Start Race");
    public static string PauseBtn => T("Jeda", "Pause");
    public static string ResetBtn => T("Ulangi", "Restart");
    public static string TurboBtn => T("TURBO!", "TURBO!");
    public static string SaveBtn => T("Simpan Rekor", "Save Record");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string TrackSec => T("PILIH SIRKUIT NUSANTARA", "SELECT CIRCUIT");
    public static string TelemetrySec => T("TELEMETRI KOKPIT GT", "GT COCKPIT TELEMETRY");
    public static string SpeedLbl => T("Kecepatan", "Speed");
    public static string LapLbl => T("Putaran", "Lap");
    public static string TimeLbl => T("Waktu", "Time");
    public static string NitroLbl => T("Daya Turbo", "Turbo Nitro");
    public static string RankLbl => T("Posisi", "Position");
    public static string ScoreLbl => T("Skor", "Score");
    public static string ControlsSec => T("KENDALI (KEYBOARD / KLIK)", "CONTROLS (KEYS / CLICK)");
    public static string SteerLeft => T("<- Kiri", "<- Left");
    public static string SteerRight => T("Kanan ->", "Right ->");
    public static string ControlsHint => T("A/D atau Panah Kiri/Kanan: Belok · Spasi: Turbo Nitro · W/S: Gas/Rem", "A/D or Left/Right: Steer · Space: Turbo Nitro · W/S: Throttle/Brake");
    public static string SavedToast => T("Rekor balapan disimpan ke ", "Race record saved to ");

    public static string TrackName(int idx) => idx switch
    {
        0 => T("Puncak Pass Bogor", "Puncak Pass Bogor"),
        1 => T("Sirkuit Mandalika", "Mandalika Circuit"),
        _ => T("Jembatan Suramadu", "Suramadu Bridge"),
    };

    public static string TrackSub(int idx) => idx switch
    {
        0 => T("Tikungan Pegunungan · 3 Lap", "Mountain Hairpins · 3 Laps"),
        1 => T("Pesisir Lombok · Cepat", "Lombok Coast · High Speed"),
        _ => T("Lintasan Selat Madura · Malam", "Madura Strait · Night Run"),
    };
}
