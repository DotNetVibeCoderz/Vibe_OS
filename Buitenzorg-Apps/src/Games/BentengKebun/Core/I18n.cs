namespace BentengKebun.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "BentengKebun";
    public static string Subtitle => T("Pertahanan Menara Kebun Raya Nusantara", "Botanical Nusantara Tower Defense");
    public static string StartWave => T("Mulai Gelombang", "Launch Wave");
    public static string PauseBtn => T("Jeda", "Pause");
    public static string ResumeBtn => T("Lanjut", "Resume");
    public static string NewGame => T("Ulangi", "Restart");
    public static string SaveScore => T("Simpan Skor", "Save Score");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string StatusSec => T("STATUS KEBUN RAYA", "CONSERVATORY STATUS");
    public static string BuildSec => T("BANGUN MENARA BOTANI", "BUILD BOTANICAL TURRET");
    public static string WaveLbl => T("Gelombang", "Wave");
    public static string GoldLbl => T("Emas", "Gold");
    public static string LivesLbl => T("Nyawa", "Lives");
    public static string ScoreLbl => T("Skor", "Score");
    public static string TipSec => T("STRATEGI PERTAHANAN", "DEFENSE STRATEGY");
    public static string TipBody => T(
        "Pilih menara lalu klik petak rumput hijau untuk membangun. Padukan Embun Bogor (pelambat) dengan Meriam Anggrek di tikungan jalur!",
        "Select a turret then click any green garden tile to build. Pair Bogor Frost (slow) with Orchid Cannons at path bends!");
    public static string SavedToast => T("Skor tertinggi disimpan ke ", "High score saved to ");
    public static string FooterHint => T("Klik petak rumput untuk pasang menara · Tekan Mulai Gelombang untuk mempertahankan Kebun Raya", "Click any grass tile to place a turret · Press Launch Wave to defend the Conservatory");

    public static string TowerName(TowerKind k) => k switch
    {
        TowerKind.Bamboo => T("Panah Bambu", "Bamboo Archer"),
        TowerKind.Orchid => T("Meriam Anggrek", "Orchid Cannon"),
        TowerKind.Frost  => T("Embun Bogor", "Bogor Frost"),
        _                => k.ToString(),
    };

    public static string TowerDesc(TowerKind k) => k switch
    {
        TowerKind.Bamboo => T("Tembak cepat · 50 Emas", "Rapid darts · 50 Gold"),
        TowerKind.Orchid => T("Daya ledak besar · 85 Emas", "Heavy blast · 85 Gold"),
        TowerKind.Frost  => T("Pelambat -45% · 70 Emas", "Slows -45% · 70 Gold"),
        _                => "",
    };
}
