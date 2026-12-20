// Remote desktop, I/O interfaces and startup apps: the settings behind
// Pengaturan > Layanan. Each is a shell command on the device (`remote --raw`,
// `antarmuka --raw`, `startup --raw`, and their on/off forms); off the device
// a small simulation keeps the state in memory, so the settings page and its
// self-test run anywhere.

namespace Buitenzorg.App;

/// <summary>One I/O interface (network, Wi-Fi, speaker, microphone, USB disks, serial).</summary>
public sealed record IoInterface(string Name, bool On, string Description);

/// <summary>I/O interfaces the user can switch off. A switched-off interface is
/// refused where it enters the system: network frames are dropped, the audio
/// calls answer "denied", USB disks are not mounted, serial input is not read.</summary>
public static class IoInterfaces
{
    static readonly Dictionary<string, bool> Sim = new()
    {
        ["jaringan"] = true, ["wifi"] = true, ["speaker"] = true, ["mikrofon"] = true, ["usb-disk"] = true, ["serial"] = true,
    };
    static readonly Dictionary<string, string> SimText = new()
    {
        ["jaringan"] = "kabel jaringan dan semua lalu lintas IP",
        ["wifi"] = "adaptor Wi-Fi",
        ["speaker"] = "keluaran suara untuk aplikasi",
        ["mikrofon"] = "rekaman suara",
        ["usb-disk"] = "disk dan flashdisk USB (dipasang otomatis)",
        ["serial"] = "masukan dari konsol serial",
    };

    public static List<IoInterface> List()
    {
        var l = new List<IoInterface>();
        if (!Shell.IsAvailable)
        {
            foreach (var kv in Sim) l.Add(new IoInterface(kv.Key, kv.Value, SimText[kv.Key]));
            return l;
        }
        foreach (var line in Shell.Run("antarmuka --raw").Output.Split('\n'))
        {
            var f = line.Split('\t');
            if (f.Length >= 4 && f[0] == "@io") l.Add(new IoInterface(f[1], f[2] == "on", f[3]));
        }
        return l;
    }

    /// <summary>Switch one on or off (remembered in /disk/IO.CFG).</summary>
    public static ShellResult Set(string name, bool on)
    {
        if (!Shell.IsAvailable)
        {
            if (!Sim.ContainsKey(name)) return new ShellResult(false, "antarmuka tidak dikenal: " + name);
            Sim[name] = on;
            return new ShellResult(true, "antarmuka " + name + ": " + (on ? "on" : "off"));
        }
        return Shell.Run("antarmuka " + (on ? "on " : "off ") + name);
    }
}

/// <summary>Apps started after the desktop appears, one at a time (never on the
/// way to the first frame).</summary>
public static class StartupApps
{
    static readonly List<string> Sim = new();

    public static List<string> List()
    {
        if (!Shell.IsAvailable) return new List<string>(Sim);
        var l = new List<string>();
        foreach (var line in Shell.Run("startup --raw").Output.Split('\n'))
        {
            var f = line.Split('\t');
            if (f.Length >= 2 && f[0] == "@startup") l.Add(f[1].Trim());
        }
        return l;
    }

    public static bool Contains(string name) => List().Contains(name.ToLowerInvariant());

    public static ShellResult Set(string name, bool on)
    {
        name = name.ToLowerInvariant();
        if (!Shell.IsAvailable)
        {
            if (on && !Sim.Contains(name)) Sim.Add(name);
            if (!on) Sim.Remove(name);
            return new ShellResult(true, "startup: " + name);
        }
        return Shell.Run("startup " + (on ? "add " : "remove ") + name);
    }
}

/// <summary>The remote-desktop servers' state.</summary>
public sealed record RemoteStatus(bool Vnc, int VncPort, bool VncHasPassword, bool Rdp, int RdpPort, bool Running, int Viewers);

/// <summary>Remote desktop: VNC (password from the secret vault) and RDP (TLS,
/// Buitenzorg accounts). Both run in one system process started after the
/// desktop is up.</summary>
public static class RemoteDesktop
{
    static RemoteStatus _sim = new(false, 5900, false, false, 3389, false, 0);

    public static RemoteStatus Status()
    {
        if (!Shell.IsAvailable) return _sim;
        bool vnc = false, rdp = false, pw = false, run = false;
        int vp = 5900, rp = 3389, viewers = 0;
        foreach (var line in Shell.Run("remote --raw").Output.Split('\n'))
        {
            var f = line.Split('\t');
            if (f.Length < 5 || f[0] != "@remote") continue;
            switch (f[1])
            {
                case "vnc": vnc = f[2] == "on"; int.TryParse(f[3], out vp); pw = f[4].Trim() == "1"; break;
                case "rdp": rdp = f[2] == "on"; int.TryParse(f[3], out rp); break;
                case "server": run = f[2] == "on"; int.TryParse(f[3], out viewers); break;
            }
        }
        return new RemoteStatus(vnc, vp, pw, rdp, rp, run, viewers);
    }

    /// <summary>Switch "vnc" or "rdp" on or off.</summary>
    public static ShellResult Switch(string which, bool on)
    {
        if (which != "vnc" && which != "rdp") return new ShellResult(false, which + " bukan layanan remote");
        if (!Shell.IsAvailable)
        {
            if (which == "vnc" && on && !_sim.VncHasPassword)
                return new ShellResult(false, "vnc: VNC belum berkata sandi");
            _sim = which == "vnc" ? _sim with { Vnc = on } : _sim with { Rdp = on };
            _sim = _sim with { Running = _sim.Vnc || _sim.Rdp };
            return new ShellResult(true, which + (on ? " on" : " off"));
        }
        var r = Shell.Run(which + (on ? " on" : " off"));
        // the shell prints the state; a failure starts with "vnc:" / "rdp:"
        bool ok = r.Ok && !r.Output.StartsWith(which + ":");
        return new ShellResult(ok, r.Output.Trim());
    }

    /// <summary>The VNC password (kept in the secret vault; VNC uses its first 8 characters).</summary>
    public static ShellResult SetVncPassword(string password)
    {
        if (password.Length < 4 || password.Contains('"') || password.Contains('\n'))
            return new ShellResult(false, "sandi 4 karakter atau lebih, tanpa tanda kutip");
        if (!Shell.IsAvailable)
        {
            _sim = _sim with { VncHasPassword = true };
            return new ShellResult(true, "vnc: sandi disimpan di brankas");
        }
        var r = Shell.Run("vnc password \"" + password + "\"");
        return new ShellResult(r.Ok && r.Output.Contains("disimpan"), r.Output.Trim());
    }
}
