using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace KetikCepat.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    public static void DetectOsLanguage()
    {
        try
        {
            int v = Settings.Get(Settings.LanguageKey);
            Current = v == 1 ? Lang.En : Lang.Id;
        }
        catch { Current = Lang.Id; }
    }

    static readonly Dictionary<string, (string Id, string En)> Dict = new()
    {
        ["app.title"]   = ("KetikCepat — Pelatih 10 Jari & Tes WPM", "KetikCepat — 10-Finger Typing & WPM Trainer"),
        ["btn.reset"]   = ("Ulang", "Restart"),
        ["btn.next"]    = ("Berikutnya →", "Next Lesson →"),
        ["theme.light"] = ("Terang", "Light"),
        ["theme.dark"]  = ("Gelap", "Dark"),
        ["hud.wpm"]     = ("KECEPATAN (WPM)", "SPEED (WPM)"),
        ["hud.acc"]     = ("AKURASI", "ACCURACY"),
        ["hud.prog"]    = ("PROGRES", "PROGRESS"),
        ["hud.best"]    = ("REKOR TERBAIK", "BEST WPM"),
        ["lbl.nextkey"] = ("TOMBOL BERIKUTNYA", "NEXT TARGET KEY"),
        ["lbl.weak"]    = ("Tombol perlu dilatih", "Weakest keys"),
        ["lbl.done"]    = ("PELAJARAN SELESAI! Tekan Berikutnya atau Ulang.", "LESSON COMPLETE! Click Next Lesson or Restart."),
        ["lbl.hint"]    = ("Ketik langsung pada papan ketik Anda untuk memulai hitungan WPM.", "Start typing directly on your keyboard to measure live WPM."),
        ["f.lp"]        = ("Kelingking Kiri", "Left Pinky"),
        ["f.lr"]        = ("Jari Manis Kiri", "Left Ring"),
        ["f.lm"]        = ("Jari Tengah Kiri", "Left Middle"),
        ["f.li"]        = ("Jari Telunjuk Kiri", "Left Index"),
        ["f.ri"]        = ("Jari Telunjuk Kanan", "Right Index"),
        ["f.rm"]        = ("Jari Tengah Kanan", "Right Middle"),
        ["f.rr"]        = ("Jari Manis Kanan", "Right Ring"),
        ["f.rp"]        = ("Kelingking Kanan", "Right Pinky"),
        ["f.th"]        = ("Ibu Jari (Spasi)", "Thumb (Space)"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
