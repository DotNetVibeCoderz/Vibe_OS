using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using DevKit.Core;
using Window = Buitenzorg.UI.Window;

namespace DevKit.UI;

public sealed class DevKitApp
{
    public readonly Window W;
    public readonly DevKitWorkspace Workspace;
    public DevKitEngine Engine { get; }
    public DevPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public DevKitApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DevKitEngine.DefaultDataDir() : dataDir;
        Engine = new DevKitEngine();
        P = DevPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new DevKitWorkspace(this);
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
        P = DevPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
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

    public string ExportTxt()
    {
        string path = Engine.ExportTxt(DataDir);
        ShowToast(I18n.T("toast.export") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tool")
            {
                i++;
                var t = v.ToLowerInvariant() switch
                {
                    "b64"   => DevTool.Base64,
                    "jwt"   => DevTool.Jwt,
                    "regex" => DevTool.RegexLab,
                    "uuid"  => DevTool.Uuid,
                    "time"  => DevTool.EpochColor,
                    _       => DevTool.Hash
                };
                Engine.SelectTool(t);
                Workspace.SyncInput();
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
        var c = new Checks("DevKit");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "DEVK_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;

            // 1. FIPS 180-4 SHA-256 test vector ("abc") & IEEE CRC32 ("123456789" -> CBF43926)
            string shaAbc = DevCryptoTools.Sha256Hex(Encoding.UTF8.GetBytes("abc"));
            c.That(shaAbc == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "FIPS SHA-256('abc') exact");
            string crcTest = DevCryptoTools.Crc32Hex(Encoding.ASCII.GetBytes("123456789"));
            c.That(crcTest == "CBF43926", $"IEEE CRC32('123456789') = {crcTest}");

            // 2. JWT Decoder
            var jwt = DevCryptoTools.DecodeJwt(DevKitEngine.SampleJwt);
            c.That(jwt.Ok && jwt.Header.Contains("HS256") && jwt.Payload.Contains("Buitenzorg"), "JWT Base64Url decoded cleanly");

            // 3. UUID v4 format & Color parser
            string u = DevCryptoTools.MakeUuidV4(new Random(42));
            c.That(u.Length == 36 && u[14] == '4', $"RFC 4122 UUID v4 valid ({u})");
            var col = DevCryptoTools.ParseHexColor("#10B981");
            c.That(col.Ok && col.R == 16 && col.G == 185 && col.B == 129, "HEX -> RGB/HSL exact");

            // 4. All 6 tools + Export .TXT
            var app = new DevKitApp(headless: true, dataDir: dir, width: 1020, height: 620);
            foreach (DevTool dt in Enum.GetValues(typeof(DevTool)))
            {
                app.Engine.SelectTool(dt);
                c.That(app.Engine.Results.Count >= 3, $"tool {dt} computed {app.Engine.Results.Count} results");
            }
            string txt = app.ExportTxt();
            c.That(File.Exists(txt) && File.ReadAllText(txt).Contains("DevKit Output"), "OUTPUT.TXT exported");

            // 5. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("tool.jwt") == "JWT Decoder" && I18n.T("btn.export") == "Export .TXT", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tool.jwt") == "Dekoder JWT" && I18n.T("btn.export") == "Ekspor .TXT", "Indonesian i18n active");

            // 6. Headless rendering across tools & themes
            app.Engine.SelectTool(DevTool.Hash); app.Workspace.SyncInput(); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Hash dark ID ({app.W.LastFrameOps} ops)");

            app.Engine.SelectTool(DevTool.Jwt); app.Workspace.SyncInput(); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render JWT dark ID ({app.W.LastFrameOps} ops)");

            app.Engine.SelectTool(DevTool.RegexLab); app.SetLang(Lang.En); app.Workspace.SyncInput(); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Regex dark EN ({app.W.LastFrameOps} ops)");

            app.Engine.SelectTool(DevTool.EpochColor); app.SetLang(Lang.Id); app.SetTheme(false); app.Workspace.SyncInput(); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Epoch/Color light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
