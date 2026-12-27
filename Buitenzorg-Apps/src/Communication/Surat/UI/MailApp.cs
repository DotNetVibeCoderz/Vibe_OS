using System;
using System.IO;
using Buitenzorg.UI;
using Surat.Core;
using Window = Buitenzorg.UI.Window;

namespace Surat.UI;

public sealed class MailApp
{
    public readonly Window W;
    public readonly MailWorkspace Workspace;
    public MailboxStore Store { get; private set; }
    public MailPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public MailApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? MailboxStore.DefaultDataDir() : dataDir;
        Store = new MailboxStore(I18n.IsEn);
        P = MailPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new MailWorkspace(this);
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
        P = MailPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Store.LoadDefault(I18n.IsEn);
        Workspace.RefreshWatermarks();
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

    public string SaveAll() => Store.SaveMbx(DataDir);

    public string ExportSelectedEml(MailMessage msg)
    {
        string path = Store.ExportEml(msg, DataDir);
        ShowToast(I18n.T("toast.eml") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--compose")
            {
                Workspace.StartCompose(
                    I18n.IsEn ? "team@buitenzorg.os" : "tim@buitenzorg.os",
                    I18n.IsEn ? "Wave 2 Milestone Complete!" : "Laporan Penuntasan Wave 2 Buitenzorg OS",
                    I18n.IsEn ? "Hello team,\n\nAll 12 Wave 2 apps are now built, packaged as universal .bzpkg, and verified on QEMU.\n\nRegards,\nFadhil"
                              : "Halo tim,\n\nSeluruh 12 aplikasi Wave 2 kini telah selesai dibangun, dikemas dalam .bzpkg universal, dan terverifikasi di QEMU.\n\nSalam,\nFadhil");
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
        var c = new Checks("Surat");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "SURAT_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new MailApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Store.Messages.Count == 7 && app.Store.CountFolder(MailFolder.Inbox) == 4, "7 seeded messages (4 in Inbox)");
            c.That(app.Store.CountFolder(MailFolder.Inbox, unreadOnly: true) == 2, "2 unread Inbox messages");
            c.That(app.Store.Filter(MailFolder.Inbox, "GrafikaMath").Count == 1, "search filters by keyword accurately");

            var sent = app.Store.SendNew("uji@buitenzorg.os", "Uji Kirim", "Halo dari QEMU");
            c.That(sent.Folder == MailFolder.Sent && app.Store.Messages.Count == 8, "SendNew appends to Sent folder");

            string mbx = app.SaveAll();
            var reloaded = MailboxStore.LoadMbx(mbx);
            c.That(File.Exists(mbx) && reloaded.Messages.Count == 8 && reloaded.Messages[0].Subject == "Uji Kirim", "MBX roundtrip exact");

            string eml = app.ExportSelectedEml(sent);
            string emlTxt = File.ReadAllText(eml);
            c.That(File.Exists(eml) && emlTxt.Contains("MIME-Version: 1.0") && emlTxt.Contains("Subject: Uji Kirim"), "RFC 5322 .EML export valid");

            app.SetLang(Lang.En);
            c.That(I18n.T("fld.inbox") == "Inbox" && app.Store.Filter(MailFolder.Inbox, "GrafikaMath").Count == 1, "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("fld.inbox") == "Kotak Masuk", "Indonesian i18n active");

            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Inbox dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.StartCompose("tim@buitenzorg.os", "Subjek Uji", "Isi pesan");
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render Compose dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Composing = false; app.SetLang(Lang.En);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Inbox dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Inbox light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
