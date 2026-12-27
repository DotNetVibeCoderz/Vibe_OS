using System;
using System.IO;
using Buitenzorg.UI;
using JurnalHarian.Core;
using Window = Buitenzorg.UI.Window;

namespace JurnalHarian.UI;

public sealed class JurnalApp
{
    public readonly Window W;
    public readonly JurnalWorkspace Workspace;
    public JournalBook Book { get; } = new();
    public JournalEntry Selected { get; private set; }
    public JournalMood? MoodFilter { get; set; }
    public JournalPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";
    readonly DispatcherTimer _toastTimer = new(2800);

    public JurnalApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? (Directory.Exists("/data") ? "/data" : Path.GetTempPath()) : dataDir;
        Selected = Book.Entries[0];
        P = JournalPalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new JurnalWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = JournalPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.SyncEditors();
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void SelectIndex(int idx)
    {
        if (idx >= 0 && idx < Book.Entries.Count)
        {
            Selected = Book.Entries[idx];
            Workspace.InvalidateVisual();
        }
    }

    public void CreateQuickEntry()
    {
        Selected = Book.AddNew("2026-12-28", JournalMood.Calm,
            I18n.T("Catatan Sore Baru", "New Afternoon Note"),
            I18n.T("Menuliskan pikiran jernih dan target kecil untuk esok hari secara privat di Buitenzorg OS.", "Capturing clear thoughts and gentle intentions for tomorrow privately on Buitenzorg OS."),
            I18n.T("Bersyukur atas waktu jeda yang menenangkan.", "Grateful for a quiet moment to pause and breathe."));
        Workspace.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveJrn()
    {
        string p = Book.SaveJrn(DataDir);
        ShowToast(I18n.SavedJrn + p);
        return p;
    }

    public string ExportMd()
    {
        string p = Book.ExportMarkdown(DataDir);
        ShowToast(I18n.ExportedMd + p);
        return p;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--entry" && int.TryParse(v, out int idx)) { i++; SelectIndex(idx); Workspace.SyncEditors(); }
            else if (a == "--new") { CreateQuickEntry(); Workspace.SyncEditors(); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
        Workspace.InvalidateVisual();
        W.UpdateLayout();
    }
}
