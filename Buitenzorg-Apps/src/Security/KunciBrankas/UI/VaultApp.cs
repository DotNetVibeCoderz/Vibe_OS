using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using KunciBrankas.Core;
using Window = Buitenzorg.UI.Window;

namespace KunciBrankas.UI;

public sealed class VaultApp
{
    public readonly Window W;
    public readonly VaultWorkspace Workspace;
    public VaultStore Store { get; private set; }
    public VaultPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";
    public long? FixedUnixSeconds { get; set; }

    readonly DispatcherTimer _totpTimer = new(1000);
    readonly DispatcherTimer _toastTimer = new(2800);

    public VaultApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? VaultStore.DefaultDataDir() : dataDir;
        Store = VaultStore.CreateDefault();
        P = VaultPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new VaultWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _totpTimer.Tick += () => { if (!Store.IsLocked) Workspace.InvalidateVisual(); };
        if (!headless) _totpTimer.Start();
        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };

        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public long NowUnixSeconds() => FixedUnixSeconds ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = VaultPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.RefreshWatermarks();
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

    public string SaveVault()
    {
        string path = Store.SaveEncrypted(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab")
            {
                i++;
                Workspace.Tab = v.ToLowerInvariant() switch
                {
                    "totp" => VaultTab.Totp,
                    "gen" or "generator" => VaultTab.Generator,
                    _ => VaultTab.Vault
                };
                W.UpdateLayout();
            }
            else if (a == "--locked") { Store.IsLocked = true; W.UpdateLayout(); }
            else if (a == "--reveal") { Workspace.RevealPassword = true; }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("KunciBrankas");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KBR_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            // 1. FIPS 180-4 SHA-256 vector ("abc")
            var hAbc = VaultCrypto.Sha256(Encoding.ASCII.GetBytes("abc"));
            c.That(BitConverter.ToString(hAbc).Replace("-", "").ToLowerInvariant() == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "SHA-256('abc') exact FIPS vector");

            // 2. RFC 6238 TOTP test vector: secret "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ" ("12345678901234567890") @ t=59 => 287082 (6 digits)
            string totp59 = VaultCrypto.ComputeTotp("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", 59);
            c.That(totp59 == "287082", $"RFC 6238 TOTP @ t=59 = {totp59} (expected 287082)");
            string totp1111 = VaultCrypto.ComputeTotp("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", 1111111109);
            c.That(totp1111 == "081804", $"RFC 6238 TOTP @ t=1111111109 = {totp1111} (expected 081804)");

            // 3. Encrypt-then-MAC roundtrip, wrong-password rejection, & tamper detection
            var plain = Encoding.UTF8.GetBytes("Rahasia Buitenzorg OS 2026!");
            var enc = VaultCrypto.Encrypt(plain, "MasterKey#99");
            var dec = VaultCrypto.Decrypt(enc, "MasterKey#99");
            c.That(dec != null && Encoding.UTF8.GetString(dec) == "Rahasia Buitenzorg OS 2026!", "Encrypt-then-MAC decrypt exact");
            c.That(VaultCrypto.Decrypt(enc, "WrongPass") == null, "wrong master password rejected");
            enc[40] ^= 0x01; // Flip 1 bit of ciphertext
            c.That(VaultCrypto.Decrypt(enc, "MasterKey#99") == null, "tampered ciphertext rejected by HMAC");

            // 4. Password generator & entropy estimator
            string gen = VaultCrypto.GeneratePassword(24, true, true, true, true, 12345);
            c.That(gen.Length == 24 && VaultCrypto.EstimateEntropyBits(gen) >= 120, $"generated 24-char pwd ({VaultCrypto.EstimateEntropyBits(gen)} bits)");

            // 5. Vault save/load encrypted .KBR roundtrip
            I18n.Current = Lang.Id;
            var app = new VaultApp(headless: true, dataDir: dir, width: 1020, height: 620) { FixedUnixSeconds = 1798372820 };
            c.That(app.Store.Entries.Count == 6 && app.Store.TotpEntries().Count == 5, "6 default entries + 5 TOTP secrets");
            string kbr = app.SaveVault();
            c.That(File.Exists(kbr), "encrypted VAULT.KBR created");
            var reloaded = VaultStore.LoadEncrypted(kbr, "buitenzorg2026");
            c.That(reloaded != null && reloaded.Entries.Count == 6 && reloaded.Entries[0].Title.Contains("GitHub"), "encrypted VAULT.KBR decrypted & reloaded");
            c.That(VaultStore.LoadEncrypted(kbr, "bad-key") == null, "VAULT.KBR rejects wrong master password");

            // 6. Search & category filter
            c.That(app.Store.Query("github", -1).Count == 1, "search query matches GitHub");
            c.That(app.Store.Query("", (int)VaultCategory.Server).Count == 2, "Server category filter matches 2 entries");

            // 7. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("tab.vault") == "Vault" && I18n.T("btn.lock") == "Lock", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tab.vault") == "Brankas" && I18n.T("btn.lock") == "Kunci", "Indonesian i18n active");

            // 8. Render Vault, TOTP, Generator, Lock Screen, EN & Light theme
            foreach (VaultTab vt in Enum.GetValues(typeof(VaultTab)))
            {
                app.Workspace.Tab = vt;
                app.W.UpdateLayout(); app.W.RenderFrame();
                c.That(app.W.LastFrameOps > 25, $"render tab {vt} ({app.W.LastFrameOps} ops)");
            }
            app.Store.IsLocked = true;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 12, $"render lock screen ({app.W.LastFrameOps} ops)");

            app.Store.IsLocked = false;
            app.Workspace.Tab = VaultTab.Vault;
            app.SetLang(Lang.En);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render Vault EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id);
            app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 30, $"render Vault light ({app.W.LastFrameOps} ops)");
        }
        catch (Exception ex)
        {
            c.That(false, "exception: " + ex);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
