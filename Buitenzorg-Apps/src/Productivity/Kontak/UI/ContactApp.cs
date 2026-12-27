using System;
using System.IO;
using Buitenzorg.UI;
using Kontak.Core;
using Window = Buitenzorg.UI.Window;

namespace Kontak.UI;

public sealed class ContactApp
{
    public readonly Window W;
    public readonly ContactWorkspace Workspace;
    public ContactBook Book { get; }
    public ContactPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public ContactApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? ContactBook.DefaultDataDir() : dataDir;
        Book = new ContactBook(I18n.IsEn);
        P = ContactPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new ContactWorkspace(this);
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
        P = ContactPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Book.LoadDefault(I18n.IsEn);
        Workspace.RefreshWatermark();
        Workspace.SelectFirst();
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveAll()
    {
        string path = Book.SaveKtk(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportVcf()
    {
        string path = Book.ExportVcard(DataDir);
        ShowToast(I18n.T("toast.vcf") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--add")
            {
                Workspace.StartAdd(
                    I18n.IsEn ? "Dewi Anggraini" : "Dewi Anggraini",
                    "+62 812-9988-7766", "dewi@buitenzorg.os", "Buitenzorg Labs");
            }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Kontak");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KONT_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new ContactApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Book.Items.Count == 7 && app.Book.CountGroup(ContactGroup.Starred) == 4, "7 seeded contacts (4 favorites)");
            c.That(app.Book.Filter(ContactGroup.All, "Yogyakarta").Count == 1, "city search filter exact");

            var added = app.Book.Add(ContactGroup.Work, "Siti Rahma", "QA", "Gravicode", "+62 811", "siti@buitenzorg.os", "Bogor", "1995-04-10", "QA Lead", 0x10B981, true);
            c.That(app.Book.Items.Count == 8 && added.Initials == "SR", "Add contact & initials exact");

            string ktk = app.SaveAll();
            var loaded = ContactBook.LoadKtk(ktk);
            c.That(File.Exists(ktk) && loaded.Items.Count == 8, "KTK roundtrip exact");

            string vcf = app.ExportVcf();
            string vcfTxt = File.ReadAllText(vcf);
            c.That(File.Exists(vcf) && vcfTxt.Contains("BEGIN:VCARD") && vcfTxt.Contains("VERSION:3.0") && vcfTxt.Contains("FN:Siti Rahma"), "RFC 2426 vCard 3.0 export valid");

            app.SetLang(Lang.En);
            c.That(I18n.T("grp.all") == "All Contacts" && I18n.T("btn.vcf") == "Export vCard", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("grp.all") == "Semua Kontak" && I18n.T("btn.vcf") == "Ekspor vCard", "Indonesian i18n active");

            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Directory dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.StartAdd("Dewi", "+62", "dewi@buitenzorg.os", "Labs");
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render Add Form dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Adding = false; app.SetLang(Lang.En); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Directory dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Directory light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
