using Buitenzorg.App;

namespace RimbaQuest.Core;

public static class I18n
{
    public static string Lang { get; private set; } = "id";
    public static bool IsEn => Lang == "en";

    public static void Init(string? explicitLang = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitLang))
        {
            Lang = explicitLang.Trim().ToLowerInvariant().StartsWith("en") ? "en" : "id";
            return;
        }
        try
        {
            Lang = Settings.Get(Settings.LanguageKey) == 1 ? "en" : "id";
        }
        catch { Lang = "id"; }
    }

    public static void Toggle() => Lang = IsEn ? "id" : "en";

    public static string T(string id, string en) => IsEn ? en : id;
}
