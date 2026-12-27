using System;
using System.IO;
using Buitenzorg.UI;
using ApiLab.Core;
using Window = Buitenzorg.UI.Window;

namespace ApiLab.UI;

public sealed class ApiLabApp
{
    public readonly Window W;
    public readonly ApiLabWorkspace Workspace;
    public ApiLabEngine Engine { get; }
    public ApiPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public ApiLabApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? ApiLabEngine.DefaultDataDir() : dataDir;
        Engine = new ApiLabEngine();
        P = ApiPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new ApiLabWorkspace(this);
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
        P = ApiPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.SyncFromEngine();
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
        string path = Engine.SaveCollection(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportCurl()
    {
        string path = Engine.ExportCurl(DataDir);
        ShowToast(I18n.T("toast.curl") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--endpoint" && int.TryParse(v, out int ei))
            {
                i++;
                Engine.SelectEndpoint(ei);
                Workspace.SyncFromEngine();
            }
            else if (a == "--headers") Workspace.ShowResHeaders = true;
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("ApiLab");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "APILAB_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new ApiLabApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Engine.Collection.Count == 6 && app.Engine.LastResponse.StatusCode == 200, "6 endpoints loaded & GET catalog 200 OK");

            // JSON pretty printer
            string pretty = JsonPretty.Format("{\"a\":1,\"b\":[true,\"ok\"]}");
            c.That(pretty.Contains("\n  \"a\": 1") && pretty.Contains("\"ok\""), "JSON pretty-printer indents cleanly");

            // Test POST /verify -> 201 Created
            app.Engine.SelectEndpoint(2);
            c.That(app.Engine.Method == "POST" && app.Engine.LastResponse.StatusCode == 201, "POST verify returns 201 Created");

            // Test DELETE -> 200 OK
            app.Engine.SelectEndpoint(5);
            c.That(app.Engine.Method == "DELETE" && app.Engine.LastResponse.RawBody.Contains("freedKiB"), "DELETE purge returns freedKiB");

            // Save collection & export cURL
            app.Engine.SelectEndpoint(2);
            string apiFile = app.SaveAll();
            c.That(File.Exists(apiFile) && File.ReadAllText(apiFile).Contains("APILAB_V1"), "COLLECTION.API saved");

            string shFile = app.ExportCurl();
            string shTxt = File.ReadAllText(shFile);
            c.That(File.Exists(shFile) && shTxt.Contains("curl -X POST") && shTxt.Contains("-d '"), "cURL shell script exported");

            // Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("btn.send") == "Send" && I18n.T("btn.curl") == "Export cURL", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("btn.send") == "Kirim" && I18n.T("btn.curl") == "Ekspor cURL", "Indonesian i18n active");

            // Headless rendering: Catalog Dark ID, POST Verify Dark ID, Health EN, Light ID
            app.Engine.SelectEndpoint(0); app.Workspace.SyncFromEngine(); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 45, $"render GET dark ID ({app.W.LastFrameOps} ops)");

            app.Engine.SelectEndpoint(2); app.Workspace.SyncFromEngine(); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 45, $"render POST dark ID ({app.W.LastFrameOps} ops)");

            app.Engine.SelectEndpoint(1); app.SetLang(Lang.En); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 45, $"render Health dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 45, $"render Light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
