using System;
using System.IO;

namespace RlStudio.Core;

public static class I18n
{
    public static bool IsEn { get; set; }
    public static string T(string id, string en) => IsEn ? en : id;

    public static void DetectOsLanguage()
    {
        try
        {
            if (File.Exists("/disk/LANG.CFG"))
            {
                string s = File.ReadAllText("/disk/LANG.CFG").Trim().ToLowerInvariant();
                IsEn = s.StartsWith("en");
            }
        }
        catch { }
    }
}
