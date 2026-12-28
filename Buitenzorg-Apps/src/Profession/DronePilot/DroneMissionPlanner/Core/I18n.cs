using Buitenzorg.App;

namespace DroneMissionPlanner.Core;

public static class I18n
{
    public static bool IsEn { get; set; }
    public static void DetectOsLanguage()
    {
        try { IsEn = Settings.Get(Settings.LanguageKey) == 1; }
        catch { IsEn = false; }
    }
    public static string T(string id, string en) => IsEn ? en : id;
}
