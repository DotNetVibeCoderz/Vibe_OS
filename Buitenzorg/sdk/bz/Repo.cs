// `bz repo` on the PC: a package repository for Buitenzorg devices
// (kernel/bzkernel/src/repo.rs is the client).
//
//   bz repo index DIR [--sign]        write DIR/INDEX.TXT from the packages in DIR
//   bz repo serve DIR [--port 8080] [--local] [--sign] [--open | --accept KEYS]
//                                     index, then serve DIR over HTTP; --open takes
//                                     packages from anyone who signs them, --accept
//                                     from the keys a file lists (HEX NAME lines).
//                                     A name belongs to the key that published it
//                                     first (DIR/OWNERS.TXT)
//   bz publish PKG [--repo DIR | --to URL]
//   bz publish --model FILE|URL --name N ...   a language model
//   bz repo --selftest                package -> index -> HTTP round trip on the PC
//   bz repo --check [--port N] [--host-ip IP]
//                                     a whole session against the connected device:
//                                     update, install with a dependency, upgrade,
//                                     a tampered package refused
//
// A folder holds NAME-VERSION.bzpkg, ICONS/NAME.PNG, NAME.model (a model: key=value
// lines), INDEX.TXT and INDEX.SIG (Ed25519 over INDEX.TXT; the device remembers the key).
//
// On the device: `bz repo http://<PC>:8080`, `bz update`, `bz install NAME`,
// `bz upgrade`. Under QEMU user networking the PC is 10.0.2.2.

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

static class RepoCli
{
    public const string IndexName = "INDEX.TXT";

    public const string SignatureName = "INDEX.SIG", IconFolder = "ICONS", OwnersName = "OWNERS.TXT";

    public sealed record Pkg(string Name, string Version, string Title, string Depends)
    {
        /// <summary>app, theme, wallpaper or model.</summary>
        public string Kind = "app";
        public string Category = "", Author = "", License = "", Description = "", Permissions = "";
    }

    /// <summary>A .bzpkg archive (format v1, see bzpkg.rs).</summary>
    public static byte[] Build(string manifest, IEnumerable<(string Name, byte[] Data)> files)
    {
        var list = files.ToList();
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write("BZPK"u8.ToArray());
            w.Write((ushort)1);
            w.Write((ushort)list.Count);
            var mb = Encoding.UTF8.GetBytes(manifest);
            w.Write((uint)mb.Length);
            w.Write(mb);
            foreach (var (name, data) in list)
            {
                var fname = Encoding.ASCII.GetBytes(name.ToUpperInvariant());
                w.Write((byte)fname.Length);
                w.Write(fname);
                w.Write((uint)data.Length);
                w.Write(SHA256.HashData(data));
                w.Write(data);
            }
        }
        var body = ms.ToArray();
        return body.Concat(SHA256.HashData(body)).ToArray();
    }

    /// <summary>The manifest fields of a .bzpkg, or null when it is not one.</summary>
    public static Pkg? ReadManifest(byte[] b)
    {
        if (b.Length < 44 || b[0] != 'B' || b[1] != 'Z' || b[2] != 'P' || b[3] != 'K') return null;
        int mlen = (int)BitConverter.ToUInt32(b, 8);
        if (12 + mlen > b.Length) return null;
        var kv = Encoding.UTF8.GetString(b, 12, mlen).Split('\n')
            .Select(l => l.Split('=', 2)).Where(p => p.Length == 2)
            .GroupBy(p => p[0].Trim()).ToDictionary(g => g.Key, g => g.First()[1].Trim());
        string name = kv.GetValueOrDefault("name", "");
        if (name.Length == 0) return null;
        string V(string key) => kv.GetValueOrDefault(key, "");
        return new Pkg(name, kv.GetValueOrDefault("version", "0"), kv.GetValueOrDefault("title", name), V("depends"))
        {
            Kind = V("kind") is "theme" or "wallpaper" ? V("kind") : "app",
            Category = V("category"), Author = V("author"), License = V("license"), Description = V("description"), Permissions = V("permissions"),
        };
    }

    const long MaxPackageBytes = 64L << 20;

    static bool IsSkippedSubdir(string root, string file)
    {
        var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
        var parts = rel.Split('/');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i] is "src" or ".git" or "bin" or "obj" or "ICONS" or "node_modules") return true;
        }
        return false;
    }

    static string? FindIcon(string rootDir, string pkgFile, string pkgName)
    {
        string[] candidates =
        {
            Path.Combine(rootDir, IconFolder, pkgName + ".png"),
            Path.ChangeExtension(pkgFile, ".png"),
            Path.Combine(Path.GetDirectoryName(pkgFile) ?? rootDir, pkgName + ".png"),
            Path.Combine(Path.GetDirectoryName(pkgFile) ?? rootDir, "icon.png"),
        };
        foreach (var c in candidates)
            if (File.Exists(c)) return c;
        return null;
    }

    static string Qualify(string rootDir, string file, string? baseUrl)
    {
        string rel = Path.GetRelativePath(rootDir, file).Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(baseUrl)) return rel;
        return baseUrl.TrimEnd('/') + "/" + rel.TrimStart('/');
    }

    /// <summary>Write DIR/INDEX.TXT (scanning subfolders recursively, plus optional extra
    /// directories indexed with absolute URLs); returns the packages it lists.</summary>
    public static List<Pkg> WriteIndex(
        string dir,
        bool sign = false,
        Org.BouncyCastle.Crypto.Parameters.Ed25519PrivateKeyParameters? key = null,
        IReadOnlyList<(string Dir, string BaseUrl)>? extras = null)
    {
        static string C(string s) => string.IsNullOrWhiteSpace(s) ? "-" : s.Replace('\t', ' ').ReplaceLineEndings(" ").Trim();
        var rows = new List<(string Name, string Version, string FileRef, string Line, Pkg Pkg)>();

        void Scan(string rootDir, string? baseUrl)
        {
            if (!Directory.Exists(rootDir)) return;
            foreach (var f in Directory.GetFiles(rootDir, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                if (IsSkippedSubdir(rootDir, f)) continue;
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".model")
                {
                    var kv = File.ReadAllLines(f).Select(l => l.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0].Trim(), x => x[1].Trim());
                    string K(string k) => kv.GetValueOrDefault(k, "");
                    var mp = new Pkg(K("name"), K("version"), K("title"), "") { Kind = "model", Category = "MODEL AI", Author = K("author"), License = K("license"), Description = K("description") };
                    if (mp.Name.Length == 0) continue;
                    string? iconFile = FindIcon(rootDir, f, mp.Name);
                    string iconCol = iconFile != null ? $"{Qualify(rootDir, iconFile, baseUrl)}:{Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(iconFile)))}" : "-";
                    string url = K("url");
                    if (!url.Contains("://") && !string.IsNullOrWhiteSpace(baseUrl)) url = baseUrl.TrimEnd('/') + "/" + url.TrimStart('/');
                    long size = long.TryParse(K("size"), out var sz) ? sz : 0;
                    string line = $"{mp.Name}\t{mp.Version}\t{url}\t{K("sha256")}\t-\t{C(mp.Title)}\t{mp.Kind}\t{C(mp.Category)}\t{size}\t{C(mp.Author)}\t{iconCol}\t-\t{C(mp.License)}\t{C(mp.Description)}\n";
                    rows.Add((mp.Name, mp.Version, url, line, mp));
                    continue;
                }
                if (ext is not (".bzpkg" or ".bzp")) continue;
                var info = new FileInfo(f);
                if (info.Length > MaxPackageBytes)
                {
                    Console.Error.WriteLine($"bz repo: {f} exceeds 64 MiB ({info.Length} bytes), skipped");
                    continue;
                }
                var bytes = File.ReadAllBytes(f);
                var p = ReadManifest(bytes);
                if (p == null) { Console.Error.WriteLine($"bz repo: {Path.GetFileName(f)} is not a .bzpkg, skipped"); continue; }
                string deps = string.IsNullOrWhiteSpace(p.Depends) ? "-" : string.Join(',', p.Depends.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                string fileRef = Qualify(rootDir, f, baseUrl);
                string? iconPath = FindIcon(rootDir, f, p.Name);
                string iconCol2 = iconPath != null ? $"{Qualify(rootDir, iconPath, baseUrl)}:{Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(iconPath)))}" : "-";
                string rowLine = $"{p.Name}\t{p.Version}\t{fileRef}\t{Convert.ToHexStringLower(SHA256.HashData(bytes))}\t{deps}\t{C(p.Title)}\t{p.Kind}\t{C(p.Category)}\t{bytes.Length}\t{C(p.Author)}\t{iconCol2}\t{C(p.Permissions)}\t{C(p.License)}\t{C(p.Description)}\n";
                rows.Add((p.Name, p.Version, fileRef, rowLine, p));
            }
        }

        Scan(dir, null);
        if (extras != null)
            foreach (var (extraDir, baseUrl) in extras)
                Scan(extraDir, baseUrl);

        // Deterministic sort (by Name, Version, FileRef) and exact (Name, Version) dedup
        var seen = new HashSet<(string, string)>(EqualityComparer<(string, string)>.Default);
        var sb = new StringBuilder("BZREPO 1\n");
        var pkgs = new List<Pkg>();
        foreach (var r in rows.OrderBy(r => r.Name, StringComparer.Ordinal).ThenBy(r => r.Version, StringComparer.Ordinal).ThenBy(r => r.FileRef, StringComparer.Ordinal))
        {
            if (!seen.Add((r.Name, r.Version))) continue;
            sb.Append(r.Line);
            pkgs.Add(r.Pkg);
        }
        var index = Encoding.UTF8.GetBytes(sb.ToString());
        File.WriteAllBytes(Path.Combine(dir, IndexName), index);
        // an index that was signed stays signed: devices refuse it otherwise
        string sig = Path.Combine(dir, SignatureName);
        if (sign || key != null || File.Exists(sig))
        {
            string? text = Signing.SignIndex(index, key);
            if (text != null) File.WriteAllText(sig, text);
            else
            {
                File.Delete(sig);
                Console.Error.WriteLine("bz repo: no signing key ('bz keygen'): the index is not signed");
            }
        }
        return pkgs;
    }

    /// <summary>A minimal HTTP/1.0 file server for DIR: its files and icons; `POST /publish`
    /// when it takes packages (<see cref="Accept"/>).</summary>
    public sealed class Server : IDisposable
    {
        readonly TcpListener _listener;
        readonly string _dir;
        readonly Thread _thread;
        volatile bool _stop;
        public int Port { get; }
        public Action<string>? Log { get; init; }
        /// <summary>Whether a key may publish; null = nobody may.</summary>
        public Func<string, bool>? Accept { get; init; }
        const int MaxUpload = 40 << 20;
        readonly object _publishing = new();

        public Server(string dir, int port, bool localOnly)
        {
            _dir = Path.GetFullPath(dir);
            _listener = new TcpListener(localOnly ? IPAddress.Loopback : IPAddress.Any, port);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _thread = new Thread(Loop) { IsBackground = true };
            _thread.Start();
        }

        void Loop()
        {
            while (!_stop)
            {
                TcpClient c;
                try { c = _listener.AcceptTcpClient(); }
                catch { return; }
                ThreadPool.QueueUserWorkItem(_ => Serve(c));
            }
        }

        void Serve(TcpClient c)
        {
            using (c)
            {
                try
                {
                    c.ReceiveTimeout = 10000;
                    var s = c.GetStream();
                    var head = new List<byte>();
                    while (head.Count < 8192)
                    {
                        int b = s.ReadByte();
                        if (b < 0) return;
                        head.Add((byte)b);
                        int n = head.Count;
                        if (n >= 4 && head[n - 4] == '\r' && head[n - 3] == '\n' && head[n - 2] == '\r' && head[n - 1] == '\n') break;
                    }
                    var lines = Encoding.ASCII.GetString(head.ToArray()).Split("\r\n");
                    var line = lines[0].Split(' ');
                    string name = line.Length >= 2 ? Uri.UnescapeDataString(line[1].TrimStart('/')) : "";
                    if (line[0] == "POST" && name == "publish")
                    {
                        int length = lines.Select(l => l.Split(':', 2)).Where(h => h.Length == 2 && h[0].Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                            .Select(h => int.TryParse(h[1], out int n) ? n : -1).FirstOrDefault(-1);
                        (int code, string message) answer;
                        if (Accept == null) answer = (403, "this repository takes no packages");
                        else if (length is <= 0 or > MaxUpload) answer = (413, "no body, or one of more than 40 MB");
                        else
                        {
                            var upload = new byte[length];
                            s.ReadExactly(upload);
                            lock (_publishing) answer = Receive(_dir, upload, Accept);
                        }
                        Log?.Invoke($"{((IPEndPoint)c.Client.RemoteEndPoint!).Address} POST /publish -> {answer.code} {answer.message}");
                        var text = Encoding.UTF8.GetBytes(answer.message + "\n");
                        s.Write(Encoding.ASCII.GetBytes($"HTTP/1.0 {answer.code} {(answer.code == 200 ? "OK" : "Refused")}\r\nContent-Length: {text.Length}\r\nContent-Type: text/plain; charset=utf-8\r\nConnection: close\r\n\r\n"));
                        s.Write(text);
                        s.Flush();
                        return;
                    }
                    string fullPath = Path.GetFullPath(Path.Combine(_dir, name.Replace('/', Path.DirectorySeparatorChar)));
                    string rootPrefix = _dir.EndsWith(Path.DirectorySeparatorChar) ? _dir : _dir + Path.DirectorySeparatorChar;
                    byte[] body;
                    string status;
                    // allow files inside the repository folder (including nested category subfolders), blocking traversal
                    if (line[0] != "GET" || name.Length == 0 || name == OwnersName || name.Contains('\\') || name.Contains("..")
                        || !fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
                    {
                        status = "404 Not Found";
                        body = Encoding.ASCII.GetBytes("not found\n");
                    }
                    else
                    {
                        status = "200 OK";
                        body = File.ReadAllBytes(fullPath);
                    }
                    Log?.Invoke($"{((IPEndPoint)c.Client.RemoteEndPoint!).Address} GET /{name} -> {status} ({body.Length} bytes)");
                    var h = Encoding.ASCII.GetBytes($"HTTP/1.0 {status}\r\nContent-Length: {body.Length}\r\nContent-Type: application/octet-stream\r\nConnection: close\r\n\r\n");
                    s.Write(h);
                    s.Write(body);
                    s.Flush();
                }
                catch (IOException) { }
                catch (SocketException) { }
            }
        }

        public void Dispose() { _stop = true; _listener.Stop(); }
    }

    public static int Run(string[] args)
    {
        switch (args)
        {
            case ["index", var dir, .. var how]:
            {
                if (!Directory.Exists(dir)) return Fail($"not a folder: {dir}");
                bool sign = false;
                var extras = new List<(string Dir, string BaseUrl)>();
                for (int i = 0; i < how.Length; i++)
                {
                    if (how[i] == "--sign") sign = true;
                    else if (how[i] == "--extra" && i + 2 < how.Length)
                    {
                        extras.Add((how[i + 1], how[i + 2]));
                        i += 2;
                    }
                    else return Fail("usage: bz repo index DIR [--sign] [--extra EXTRA_DIR BASE_URL]...");
                }
                if (sign && !Signing.HasKey) return Fail("no signing key: run 'bz keygen' first");
                var pkgs = WriteIndex(dir, sign, extras: extras);
                Console.WriteLine($"{Path.Combine(dir, IndexName)}: {pkgs.Count} package(s)");
                foreach (var p in pkgs) Console.WriteLine($"  {p.Name} {p.Version}" + (p.Depends.Length > 0 ? $" (depends {p.Depends})" : ""));
                return 0;
            }
            case ["serve", var dir, .. var rest]:
            {
                if (!Directory.Exists(dir)) return Fail($"not a folder: {dir}");
                int port = 8080;
                bool local = rest.Contains("--local");
                int i = Array.IndexOf(rest, "--port");
                if (i >= 0 && i + 1 < rest.Length && !int.TryParse(rest[i + 1], out port)) return Fail("--port N");
                bool sign = rest.Contains("--sign");
                if (sign && !Signing.HasKey) return Fail("no signing key: run 'bz keygen' first");
                Func<string, bool>? accept = null;
                int a = Array.IndexOf(rest, "--accept");
                if (rest.Contains("--open")) accept = _ => true;
                else if (a >= 0)
                {
                    if (a + 1 >= rest.Length || !File.Exists(rest[a + 1])) return Fail("--accept FILE (a public key and a name on each line)");
                    // read again for each package: a key can be added while it runs
                    string keys = rest[a + 1];
                    accept = k => File.ReadLines(keys).Any(l => l.Split(' ', 2)[0].Trim().Equals(k, StringComparison.OrdinalIgnoreCase));
                }
                var pkgs = WriteIndex(dir, sign);
                using var server = new Server(dir, port, local) { Log = Console.WriteLine, Accept = accept };
                Console.WriteLine($"bz repo: {pkgs.Count} package(s) from {Path.GetFullPath(dir)} on http://{(local ? "127.0.0.1" : "0.0.0.0")}:{server.Port}/ -- Ctrl+C stops");
                Console.WriteLine($"on the device: bz repo http://<this PC's IP>:{server.Port}   (QEMU user-net: http://10.0.2.2:{server.Port}), then bz update");
                Thread.Sleep(Timeout.Infinite);
                return 0;
            }
            case ["publish", "--model", var source, .. var rest]:
            {
                var (ok, msg) = PublishModel(source, rest).GetAwaiter().GetResult();
                Console.WriteLine(msg);
                return ok ? 0 : 1;
            }
            case ["publish", var file, "--to", var url]:
            {
                var (ok, msg) = Send(file, url).GetAwaiter().GetResult();
                Console.WriteLine(msg);
                return ok ? 0 : 1;
            }
            case ["publish", var file, .. var rest]:
            {
                int i = Array.IndexOf(rest, "--repo");
                string dir = i >= 0 && i + 1 < rest.Length ? rest[i + 1] : "repo";
                var (ok, msg) = Publish(file, dir, rest.Contains("--force"));
                Console.WriteLine(msg);
                return ok ? 0 : 1;
            }
            case ["--selftest"]:
                return SelfTest();
            default:
                return Fail("usage: bz repo index DIR [--sign] | bz repo serve DIR [--port N] [--local] [--sign] [--open | --accept KEYS] | bz repo --selftest | bz repo --check [--port N] [--host-ip IP]");
        }
    }

    static int Fail(string m) { Console.Error.WriteLine("bz: " + m); return 1; }

    /// <summary>`bz publish PKG [--repo DIR] [--force]`: copy a package into a
    /// repository folder and rewrite its index (a running `bz repo serve` of
    /// that folder serves it at once). The same name + version again is refused
    /// unless --force; a newer version keeps the older file next to it.</summary>
    public static (bool Ok, string Message) Publish(string file, string dir, bool force)
    {
        if (!File.Exists(file)) return (false, $"bz publish: not found: {file}");
        var picture = Path.ChangeExtension(file, ".png");
        return Publish(File.ReadAllBytes(file), Path.GetFileName(file), File.Exists(picture) ? File.ReadAllBytes(picture) : null, dir, force);
    }

    static (bool Ok, string Message) Publish(byte[] bytes, string file, byte[]? icon, string dir, bool force)
    {
        var p = ReadManifest(bytes);
        if (p == null) return (false, $"bz publish: {file} is not a .bzpkg");
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir))
        {
            string ext = Path.GetExtension(f).ToLowerInvariant();
            if (ext is not (".bzpkg" or ".bzp")) continue;
            var q = ReadManifest(File.ReadAllBytes(f));
            if (q != null && q.Name == p.Name && q.Version == p.Version && !force)
                return (false, $"bz publish: {p.Name} {p.Version} is already in {dir} ({Path.GetFileName(f)}); bump the version or pass --force");
        }
        // one file per version: NAME-VERSION.bzpkg (the device fetches it by this name)
        string safeVer = new string(p.Version.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' ? c : '_').ToArray());
        string target = Path.Combine(dir, $"{p.Name}-{safeVer}.bzpkg");
        File.WriteAllBytes(target, bytes);
        if (icon != null)
        {
            Directory.CreateDirectory(Path.Combine(dir, IconFolder));
            File.WriteAllBytes(Path.Combine(dir, IconFolder, p.Name + ".png"), icon);
        }
        var pkgs = WriteIndex(dir);
        return (true, $"published {p.Name} {p.Version} -> {target}; {Path.Combine(dir, IndexName)} lists {pkgs.Count} package file(s)");
    }

    /// <summary>`bz publish --model FILE|URL --name N [--title T] [--version V] [--author A] [--license L]
    /// [--description D] [--sha256 H --size BYTES] [--repo DIR]`: offer a GGUF language model. A file is
    /// copied into the repository; one at a URL stays there, and is read once to know its hash.</summary>
    static async Task<(bool, string)> PublishModel(string source, string[] args)
    {
        string V(string key, string or = "") { int i = Array.IndexOf(args, "--" + key); return i >= 0 && i + 1 < args.Length ? args[i + 1].ReplaceLineEndings(" ") : or; }
        string name = V("name"), dir = V("repo", "repo"), sha = V("sha256").ToLowerInvariant(), url = source;
        if (name.Length is 0 or > 23 || !name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')) return (false, "bz publish: --name: 1-23 of a-z 0-9 -");
        Directory.CreateDirectory(dir);
        long.TryParse(V("size"), out long size);
        if (!source.Contains("://"))
        {
            if (!File.Exists(source)) return (false, $"bz publish: not found: {source}");
            url = name + ".gguf";
            var target = Path.Combine(dir, url);
            if (Path.GetFullPath(target) != Path.GetFullPath(source)) File.Copy(source, target, true);
            size = new FileInfo(target).Length;
            using var f = File.OpenRead(target);
            sha = Convert.ToHexStringLower(await SHA256.HashDataAsync(f));
        }
        else if (sha.Length != 64 || size <= 0)
        {
            Console.WriteLine($"bz publish: reading {source} for its size and SHA-256 ...");
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            using var body = await http.GetStreamAsync(source);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[1 << 20];
            size = 0;
            for (int n; (n = await body.ReadAsync(buffer)) > 0; size += n) hash.AppendData(buffer, 0, n);
            sha = Convert.ToHexStringLower(hash.GetHashAndReset());
        }
        File.WriteAllText(Path.Combine(dir, name + ".model"),
            $"name={name}\nversion={V("version", "1.0")}\ntitle={V("title", name)}\nurl={url}\nsize={size}\nsha256={sha}\nauthor={V("author")}\nlicense={V("license")}\ndescription={V("description")}\n");
        var pkgs = WriteIndex(dir);
        return (true, $"published model {name} ({size:N0} bytes); {Path.Combine(dir, IndexName)} lists {pkgs.Count} item(s)");
    }

    // An upload is: length of the package (4 bytes), the signed package, its icon; and that signed again.
    static byte[]? Upload(byte[] package, byte[]? icon, Org.BouncyCastle.Crypto.Parameters.Ed25519PrivateKeyParameters? key = null) =>
        Signing.Sign([.. BitConverter.GetBytes(package.Length), .. package, .. icon ?? []], key);

    /// <summary>`bz publish PKG --to URL`: send it to a repository that takes packages.</summary>
    static async Task<(bool, string)> Send(string file, string url)
    {
        if (!File.Exists(file)) return (false, $"bz publish: not found: {file}");
        var bytes = File.ReadAllBytes(file);
        if (ReadManifest(bytes) == null) return (false, $"bz publish: {file} is not a .bzpkg");
        if (Signing.Split(bytes).Key == null) bytes = Signing.Sign(bytes)!;
        var picture = Path.ChangeExtension(file, ".png");
        var upload = bytes == null ? null : Upload(bytes, File.Exists(picture) ? File.ReadAllBytes(picture) : null);
        if (upload == null) return (false, "bz publish: no signing key: run 'bz keygen' first");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        try
        {
            var r = await http.PostAsync(url.TrimEnd('/') + "/publish", new ByteArrayContent(upload));
            return (r.IsSuccessStatusCode, $"{url}: {(await r.Content.ReadAsStringAsync()).Trim()}");
        }
        catch (HttpRequestException e) { return (false, $"bz publish: {url}: {e.Message}"); }
    }

    /// <summary>The server's side of it: the answer's status and text.</summary>
    static (int, string) Receive(string dir, byte[] upload, Func<string, bool> accept)
    {
        var (body, key, valid) = Signing.Split(upload);
        if (key == null || !valid) return (400, "the upload is not signed, or its signature does not hold");
        if (body.Length < 4 || BitConverter.ToInt32(body) is var n && (n <= 0 || n > body.Length - 4)) return (400, "not an upload of bz publish");
        var package = body[4..(4 + n)];
        var icon = body.Length > 4 + n ? body[(4 + n)..] : null;
        var (_, by, ok) = Signing.Split(package);
        string hex = Signing.Hex(key);
        if (by == null || !ok || Signing.Hex(by) != hex) return (400, "the package is not signed by the key that sends it");
        if (!accept(hex)) return (403, $"key {hex[..16]}... may not publish here");
        var p = ReadManifest(package);
        if (p == null || p.Name.Length > 23 || !p.Name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')) return (400, "not a .bzpkg");
        if (icon != null && (icon.Length > 512 << 10 || !icon.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G']))) return (400, "the icon is not a PNG of at most 512 KB");
        // a name belongs to whoever published it first
        string owners = Path.Combine(dir, OwnersName);
        var known = File.Exists(owners) ? File.ReadAllLines(owners).Select(l => l.Split(' ')).Where(f => f.Length == 2).ToDictionary(f => f[0], f => f[1]) : new();
        if (known.TryGetValue(p.Name, out var owner) ? owner != hex : Directory.EnumerateFiles(dir, p.Name + "-*.bzpkg").Any())
            return (403, $"'{p.Name}' belongs to another publisher");
        var (done, message) = Publish(package, p.Name, icon, dir, false);
        if (!done) return (409, message);
        if (!known.ContainsKey(p.Name)) File.AppendAllText(owners, $"{p.Name} {hex}\n");
        return (200, $"published {p.Name} {p.Version}");
    }

    static byte[] ScriptPackage(string name, string version, string file, string script, string depends = "") =>
        Build($"name={name}\nversion={version}\ntitle={name} (uji repo)\nkind=console\ncategory=LAINNYA\nentry={file}\n" + (depends.Length > 0 ? $"depends={depends}\n" : ""),
              new[] { (file, Encoding.ASCII.GetBytes(script)) });

    /// <summary>On the PC only: packages -> index -> served -> fetched back.</summary>
    static int SelfTest()
    {
        int checks = 0, failed = 0;
        void Expect(bool ok, string what) { checks++; if (!ok) failed++; Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what); }
        string dir = Path.Combine(Path.GetTempPath(), "bzrepo-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "RLIB.BZP"), ScriptPackage("repolib", "1.0", "RLIB.SH", "echo repolib\n"));
            File.WriteAllBytes(Path.Combine(dir, "RAPP.BZP"), ScriptPackage("repoapp", "1.10", "RAPP.SH", "echo repoapp\n", "repolib"));
            File.WriteAllText(Path.Combine(dir, "NOTES.TXT"), "not a package");
            var pkgs = WriteIndex(dir);
            Expect(pkgs.Count == 2, "index: 2 packages (a text file skipped)");
            using var server = new Server(dir, 0, localOnly: true);
            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{server.Port}/") };
            var index = http.GetStringAsync(IndexName).GetAwaiter().GetResult();
            var lines = index.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Expect(lines[0] == "BZREPO 1" && lines.Length == 3, "INDEX.TXT served: header + 2 entries");
            var app = lines.Select(l => l.Split('\t')).First(f => f[0] == "repoapp");
            Expect(app[1] == "1.10" && app[4] == "repolib" && app[2] == "RAPP.BZP", "repoapp 1.10 depends on repolib");
            var bytes = http.GetByteArrayAsync(app[2]).GetAwaiter().GetResult();
            Expect(Convert.ToHexStringLower(SHA256.HashData(bytes)) == app[3], "the package's SHA-256 matches the index");
            var miss = http.GetAsync("../secret").GetAwaiter().GetResult();
            var none = http.GetAsync("NOPE.BZP").GetAwaiter().GetResult();
            Expect(miss.StatusCode == HttpStatusCode.NotFound && none.StatusCode == HttpStatusCode.NotFound, "outside the folder / missing -> 404");

            // bz publish: a new version next to the old one; the same version again refused
            string pkgFile = Path.Combine(dir, "..", "bzpub-" + Environment.ProcessId + ".bzpkg");
            File.WriteAllBytes(pkgFile, ScriptPackage("repoapp", "1.11", "RAPP.SH", "echo repoapp 1.11\n", "repolib"));
            var (ok1, _) = Publish(pkgFile, dir, force: false);
            var (ok2, again) = Publish(pkgFile, dir, force: false);
            File.Delete(pkgFile);
            var idx = File.ReadAllLines(Path.Combine(dir, IndexName));
            Expect(ok1 && idx.Count(l => l.StartsWith("repoapp\t")) == 2 && idx.Any(l => l.StartsWith("repoapp\t1.11\trepoapp-1.11.bzpkg")),
                   "bz publish repoapp 1.11: next to 1.10, both in the index");
            Expect(!ok2 && again.Contains("already"), "publishing the same version again is refused");

            // Recursive subfolder & extra absolute-URL indexing
            string sub = Path.Combine(dir, "Lifestyle", "SubApp");
            Directory.CreateDirectory(sub);
            File.WriteAllBytes(Path.Combine(sub, "subapp.bzpkg"), ScriptPackage("subapp", "1.0", "SUB.SH", "echo sub\n"));
            byte[] subPng = [0x89, (byte)'P', (byte)'N', (byte)'G', 9, 8, 7];
            File.WriteAllBytes(Path.Combine(sub, "subapp.png"), subPng);
            string extDir = Path.Combine(Path.GetTempPath(), "bzrepo-ext-" + Environment.ProcessId);
            Directory.CreateDirectory(Path.Combine(extDir, "Games", "ExtApp"));
            File.WriteAllBytes(Path.Combine(extDir, "Games", "ExtApp", "extapp.bzpkg"), ScriptPackage("extapp", "2.1", "EXT.SH", "echo ext\n"));
            File.WriteAllBytes(Path.Combine(extDir, "Games", "ExtApp", "extapp.png"), subPng);
            try
            {
                var rpkgs = WriteIndex(dir, extras: new[] { (extDir, "https://raw.githubusercontent.com/org/apps/main/packages") });
                var rlines = File.ReadAllLines(Path.Combine(dir, IndexName));
                var subRow = rlines.Select(l => l.Split('\t')).FirstOrDefault(f => f[0] == "subapp");
                var extRow = rlines.Select(l => l.Split('\t')).FirstOrDefault(f => f[0] == "extapp");
                Expect(subRow != null && subRow[2] == "Lifestyle/SubApp/subapp.bzpkg" && subRow[10].StartsWith("Lifestyle/SubApp/subapp.png:"),
                    "recursive subfolder package + sibling PNG icon indexed");
                Expect(extRow != null && extRow[2] == "https://raw.githubusercontent.com/org/apps/main/packages/Games/ExtApp/extapp.bzpkg"
                    && extRow[10].StartsWith("https://raw.githubusercontent.com/org/apps/main/packages/Games/ExtApp/extapp.png:"),
                    "extra directory indexed with absolute GitHub raw URLs");
                var fetchedSub = http.GetByteArrayAsync("Lifestyle/SubApp/subapp.bzpkg").GetAwaiter().GetResult();
                Expect(fetchedSub.Length > 0, "nested subfolder package served over HTTP");
            }
            finally { try { Directory.Delete(extDir, true); } catch { } }

            MarketTest(dir, Expect);
        }
        catch (Exception e) { failed++; Console.WriteLine("  FAIL " + e.Message); }
        finally { try { Directory.Delete(dir, true); } catch { } }
        Console.WriteLine($"bz repo: {checks} checks, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>The marketplace: what the index says of a theme and a model, its signature, and packages sent in.</summary>
    static void MarketTest(string dir, Action<bool, string> expect)
    {
        var ani = Signing.Key(new string('1', 64));
        var budi = Signing.Key(new string('2', 64));
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2, 3];
        byte[] Theme(string version) => Build($"name=tema-uji\nversion={version}\ntitle=Tema Uji\nkind=theme\ncategory=TEMA\nauthor=Ani\nlicense=MIT\ndescription=Hijau\ttua\n",
            new[] { ("THEMES/UJI.THM", Encoding.ASCII.GetBytes("name=uji\naccent=#00FF00\n")) });
        byte[] Sent(byte[] package, Org.BouncyCastle.Crypto.Parameters.Ed25519PrivateKeyParameters key, byte[]? icon = null) => Upload(Signing.Sign(package, key)!, icon, key)!;

        expect(Receive(dir, Sent(Theme("1.0"), ani, png), _ => false).Item1 == 403, "a key that is not on the list may not publish");
        expect(Receive(dir, Sent(Theme("1.0"), ani, png), _ => true) == (200, "published tema-uji 1.0"), "a signed theme is taken");
        expect(Receive(dir, Sent(Theme("1.0"), ani), _ => true).Item1 == 409, "the same version again: 409");
        expect(Receive(dir, Sent(Theme("1.1"), budi), _ => true).Item1 == 403, "the name belongs to its first publisher");
        expect(Receive(dir, Sent(Theme("1.1"), ani), _ => true).Item1 == 200, "who may publish a newer version");
        expect(Receive(dir, Upload(Theme("1.2"), null, ani)!, _ => true).Item1 == 400, "a package without a signature is refused");
        var bad = Sent(Theme("1.2"), ani);
        bad[40] ^= 1;
        expect(Receive(dir, bad, _ => true).Item1 == 400, "an upload changed on the way is refused");

        var gguf = Path.Combine(dir, "..", "bzmodel-" + Environment.ProcessId + ".gguf");
        File.WriteAllBytes(gguf, [1, 2, 3]);
        var (ok, _) = PublishModel(gguf, ["--name", "model-uji", "--title", "Model Uji", "--license", "MIT", "--repo", dir]).GetAwaiter().GetResult();
        File.Delete(gguf);
        WriteIndex(dir, key: budi);
        var index = File.ReadAllBytes(Path.Combine(dir, IndexName));
        var rows = Encoding.UTF8.GetString(index).Split('\n').Select(l => l.Split('\t')).ToList();
        var theme = rows.Last(r => r[0] == "tema-uji");
        expect(theme.Length == 14 && theme[6] == "theme" && theme[9] == "Ani" && theme[10] == $"ICONS/tema-uji.png:{Convert.ToHexStringLower(SHA256.HashData(png))}" && theme[12] == "MIT" && theme[13] == "Hijau tua",
            "the index has a theme's kind, author, icon, licence and description");
        var model = rows.First(r => r[0] == "model-uji");
        expect(ok && model[2] == "model-uji.gguf" && model[6] == "model" && model[8] == "3" && model[3] == Convert.ToHexStringLower(SHA256.HashData([1, 2, 3])), "a model: its file, size and hash");
        var sig = File.ReadAllText(Path.Combine(dir, SignatureName)).Split(' ', '\n');
        var check = new Org.BouncyCastle.Crypto.Signers.Ed25519Signer();
        check.Init(false, new Org.BouncyCastle.Crypto.Parameters.Ed25519PublicKeyParameters(Convert.FromHexString(sig[2]), 0));
        check.BlockUpdate(index, 0, index.Length);
        expect(sig[0] == "BZSIG" && sig[2] == Signing.Hex(budi.GeneratePublicKey().GetEncoded()) && check.VerifySignature(Convert.FromHexString(sig[3])), "INDEX.SIG signs INDEX.TXT");
    }

    /// <summary>A whole session against the connected device.</summary>
    public static int Check(IDebugDevice dev, string[] args)
    {
        int port = 8089;
        string hostIp = "10.0.2.2";
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--port") int.TryParse(args[i + 1], out port);
            if (args[i] == "--host-ip") hostIp = args[i + 1];
        }
        int checks = 0, failed = 0;
        void Expect(bool ok, string what, string got) { checks++; if (!ok) failed++; Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what + (ok ? "" : "\n         got: " + got.Trim().Replace("\n", "\n              "))); }
        string Run(string line) => dev.Exec(line).Output;
        string dir = Path.Combine(Path.GetTempPath(), "bzrepo-check-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "RLIB.BZP"), ScriptPackage("repolib", "1.0", "RLIB.SH", "echo repolib-satu\n"));
            File.WriteAllBytes(Path.Combine(dir, "RAPP.BZP"), ScriptPackage("repoapp", "1.0", "RAPP.SH", "echo repoapp-v1\n", "repolib"));
            File.WriteAllBytes(Path.Combine(dir, "RBAD.BZP"), ScriptPackage("repobad", "1.0", "RBAD.SH", "echo bad\n"));
            WriteIndex(dir);
            // a tampered package: the bytes no longer match the index
            File.WriteAllBytes(Path.Combine(dir, "RBAD.BZP"), ScriptPackage("repobad", "1.0", "RBAD.SH", "echo evil\n"));
            using var server = new Server(dir, port, localOnly: true);
            Console.WriteLine($"bz repo: serving {dir} on 127.0.0.1:{server.Port} (the device sees http://{hostIp}:{server.Port})");
            foreach (var p in new[] { "repoapp", "repolib", "repobad" }) Run("bz remove " + p);

            var r = Run($"bz repo http://{hostIp}:{server.Port}");
            Expect(r.Contains("bz update"), "bz repo URL", r);
            r = Run("bz update");
            Expect(r.Contains("3 paket"), "bz update: 3 packages in the index", r);
            r = Run("bz search repo");
            Expect(r.Contains("[ ] repoapp") && r.Contains("butuh repolib"), "bz search lists the repo with dependencies", r);
            r = Run("bz install repoapp");
            Expect(r.Contains("dependensi: repolib") && r.Contains("terpasang: repolib") && r.Contains("terpasang: repoapp"), "bz install repoapp: repolib first (dependency), then repoapp", r);
            r = Run("repoapp");
            Expect(r.Contains("repoapp-v1"), "the installed package runs", r);

            File.WriteAllBytes(Path.Combine(dir, "RAPP.BZP"), ScriptPackage("repoapp", "1.1", "RAPP.SH", "echo repoapp-v2\n", "repolib"));
            WriteIndex(dir);
            File.WriteAllBytes(Path.Combine(dir, "RBAD.BZP"), ScriptPackage("repobad", "1.0", "RBAD.SH", "echo evil\n").Concat(new byte[] { 1 }).ToArray());
            r = Run("bz update");
            Expect(r.Contains("repoapp 1.0 -> 1.1"), "bz update sees repoapp 1.1", r);
            r = Run("bz upgrade");
            Expect(r.Contains("diperbarui: repoapp 1.0 -> 1.1"), "bz upgrade installs it", r);
            r = Run("repoapp");
            Expect(r.Contains("repoapp-v2"), "the new version runs", r);
            r = Run("bz install repobad");
            Expect(r.Contains("SHA-256 tidak cocok") || r.Contains("checksum"), "a package that does not match the index is refused", r);
            r = Run("bz rollback repoapp");
            Expect(r.Contains("dikembalikan: repoapp 1.1 -> 1.0"), "bz rollback repoapp: back to 1.0", r);
            r = Run("repoapp");
            Expect(r.Contains("repoapp-v1"), "the old version runs again", r);
            r = Run("bz rollback repoapp");
            Expect(r.Contains("1.0 -> 1.1"), "a second rollback goes forward to 1.1", r);
            r = Run("bz install repolib");
            Expect(r.Contains("sudah terpasang"), "installing an installed package is a no-op", r);
        }
        catch (Exception e) { failed++; Console.WriteLine("  FAIL " + e.Message); }
        finally
        {
            foreach (var p in new[] { "repoapp", "repolib", "repobad" }) { try { dev.Exec("bz remove " + p); } catch { } }
            try { dev.Exec("bz repo off"); } catch { }
            try { Directory.Delete(dir, true); } catch { }
        }
        Console.WriteLine($"bz repo: {checks} checks, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
