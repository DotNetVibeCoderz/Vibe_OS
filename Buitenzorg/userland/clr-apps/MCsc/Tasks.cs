using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace MCsc;

/// <summary>One run of a task: its parameters, and what comes out. The tasks
/// MSBuild itself has are here, written again; a task out of an assembly is
/// made for MSBuild's own object model and is refused.</summary>
public sealed class TaskCall
{
    readonly TargetRunner _r;
    readonly Evaluation _e;
    readonly Scope _scope;
    readonly Target _target;
    readonly string _name;
    public readonly Dictionary<string, string> Given = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Item>> _out = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>"error", or "warning" when the build goes on.</summary>
    public string ErrorsAre = "error";

    public TaskCall(TargetRunner r, string name, Scope scope, Target target) { (_r, _e, _name, _scope, _target) = (r, r.E, name, scope, target); }

    // ---- parameters ----------------------------------------------------------------------

    string Text(string name, string otherwise = "") => Given.TryGetValue(name, out var v) && _e.Text(v, _scope) is { Length: > 0 } text ? text : otherwise;
    bool Flag(string name, bool otherwise = false) => Text(name) is { Length: > 0 } v ? Evaluation.IsTrue(v) : otherwise;
    List<Item> Items(string name) => Given.TryGetValue(name, out var v) ? _e.Includes(v, _scope, name, false).ToList() : new List<Item>();
    string Needed(string name) => Text(name) is { Length: > 0 } v ? v : throw new FormatException("parameter " + name + " kosong");
    string Path(string text) => Evaluation.Resolve(text, _e.Folder);

    /// <summary>What an `Output` asks for: a result, or a parameter as it was given.</summary>
    public List<Item> Result(string name) => _out.TryGetValue(name, out var v) ? v : Given.ContainsKey(name) ? Items(name) : null;

    void Out(string name, IEnumerable<Item> items) => _out[name] = items.ToList();
    void Out(string name, params string[] values) => _out[name] = values.Select(v => new Item(name, Escaping.Do(v))).ToList();

    string Where => _target.File.Length > 0 ? _target.File + " (" + _target.Name + ")" : _target.Name;
    public void Error(string message) => _r.Say(ErrorsAre + ": " + Where + ": " + _name + ": " + message);

    // ---- the tasks ------------------------------------------------------------------------

    /// <summary>False when it failed; it has said why.</summary>
    public bool Run()
    {
        switch (_name)
        {
            case "Message":
            {
                string text = Text("Text");
                if (Text("Importance", "normal").Equals("high", StringComparison.OrdinalIgnoreCase)) _r.Say(text); else _r.Detail(text);
                return true;
            }
            case "Warning": case "NETSdkWarning": _r.Say("warning: " + Place() + Text("Text")); return true;
            case "Error": case "NETSdkError": _r.Say(ErrorsAre + ": " + Place() + Text("Text")); return false;
            case "Telemetry": case "NETSdkInformation": case "SetEnv" when Text("Name").Length == 0: return true;
            case "Exec": return Exec();
            case "Copy": return Copy(false);
            case "Move": return Copy(true);
            case "Delete":
            {
                var gone = new List<Item>();
                foreach (var i in Items("Files")) { string f = _e.FullOf(i); if (File.Exists(f)) { File.Delete(f); gone.Add(i); } }
                Out("DeletedFiles", gone);
                return true;
            }
            case "MakeDir":
            {
                var made = new List<Item>();
                foreach (var i in Items("Directories")) { string d = _e.FullOf(i); if (!Directory.Exists(d)) { Directory.CreateDirectory(d); made.Add(i); } }
                Out("DirectoriesCreated", made);
                return true;
            }
            case "RemoveDir":
            {
                var gone = new List<Item>();
                foreach (var i in Items("Directories"))
                {
                    string d = _e.FullOf(i);
                    if (!Directory.Exists(d)) continue;
                    // a property that came out empty must not take the project, or the disk, along
                    if ((_e.Folder + "/").StartsWith(d.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase)) { Error(d + " berisi proyek ini; tidak dihapus"); return false; }
                    Directory.Delete(d, true);
                    gone.Add(i);
                }
                Out("RemovedDirectories", gone);
                return true;
            }
            case "Touch":
            {
                var touched = new List<Item>();
                foreach (var i in Items("Files"))
                {
                    string f = _e.FullOf(i);
                    if (File.Exists(f)) File.SetLastWriteTime(f, Text("Time") is { Length: > 0 } t ? DateTime.Parse(t, System.Globalization.CultureInfo.InvariantCulture) : DateTime.Now);
                    else if (Flag("AlwaysCreate")) { Folder(f); File.WriteAllBytes(f, Array.Empty<byte>()); }
                    else { Error(f + " tidak ada"); return false; }
                    touched.Add(i);
                }
                Out("TouchedFiles", touched);
                return true;
            }
            case "WriteLinesToFile": return WriteLines();
            case "ReadLinesFromFile":
            {
                string f = Path(Needed("File"));
                Out("Lines", !File.Exists(f) ? Array.Empty<string>() : File.ReadAllLines(f).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray());
                return true;
            }
            case "CallTarget":
            {
                var results = new List<Item>();
                foreach (var t in Evaluation.List(Text("Targets")))
                {
                    if (!_r.Run(t)) return false;
                    results.AddRange(_r.ResultsOf(t));
                }
                Out("TargetOutputs", results);
                return true;
            }
            case "MSBuild": return Build();
            case "CreateProperty": Out("Value", Items("Value")); Out("ValueSetByTask", Items("Value")); return true;
            case "CreateItem":
            {
                var except = Items("Exclude").Select(i => i.Include).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var made = Given.TryGetValue("Include", out var include) ? _e.Includes(include, _scope, "Include").Where(i => !except.Contains(i.Include)).ToList() : new List<Item>();
                foreach (var m in Evaluation.Split(_e.Expand(Given.GetValueOrDefault("AdditionalMetadata", ""), _scope)))
                    if (m.IndexOf('=') is > 0 and var eq) foreach (var i in made) i.Meta[m.Substring(0, eq).Trim()] = m.Substring(eq + 1).Trim();
                Out("Include", made);
                return true;
            }
            case "RemoveDuplicates":
            {
                var all = Items("Inputs");
                var once = all.DistinctBy(i => i.Include, StringComparer.OrdinalIgnoreCase).ToList();
                Out("Filtered", once);
                Out("HadAnyDuplicates", once.Count < all.Count ? "true" : "false");
                return true;
            }
            case "FindUnderPath":
            {
                string at = Path(Needed("Path")).TrimEnd('/') + "/";
                var files = Items("Files");
                Out("InPath", files.Where(i => _e.FullOf(i).StartsWith(at, StringComparison.OrdinalIgnoreCase)));
                Out("OutOfPath", files.Where(i => !_e.FullOf(i).StartsWith(at, StringComparison.OrdinalIgnoreCase)));
                return true;
            }
            case "FindInList":
            {
                string wanted = Needed("ItemSpecToFind");
                bool name = Flag("MatchFileNameOnly");
                var found = Items("List").Where(i => (name ? System.IO.Path.GetFileName(i.Plain) : i.Plain).Equals(wanted, Flag("CaseSensitive", true) ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase));
                Out("ItemFound", Flag("FindLastMatch") ? found.TakeLast(1) : found.Take(1));
                return true;
            }
            case "ConvertToAbsolutePath": Out("AbsolutePaths", Items("Paths").Select(i => i.Copy(i.Type, Escaping.Do(_e.FullOf(i))))); return true;
            case "CombinePath": Out("CombinedPaths", Items("Paths").Select(i => i.Copy(i.Type, Escaping.Do((Text("BasePath") is { Length: > 0 } b ? b.TrimEnd('/', '\\') + "/" : "") + i.Plain)))); return true;
            case "AssignTargetPath":
            {
                string root = Path(Needed("RootFolder")).TrimEnd('/') + "/";
                Out("AssignedFiles", Items("Files").Select(i =>
                {
                    string f = _e.FullOf(i);
                    var c = i.Copy(i.Type);
                    c.Meta["TargetPath"] = i.Meta.TryGetValue("Link", out var link) && link.Length > 0 ? link : Escaping.Do(f.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? f.Substring(root.Length) : System.IO.Path.GetFileName(f));
                    return c;
                }));
                return true;
            }
            case "Hash": Out("HashResult", Hex(SHA1.HashData(Encoding.UTF8.GetBytes(string.Concat(Items("ItemsToHash").Select(i => i.Plain + "\u2028")))))); return true;
            case "GetFileHash":
            {
                string by = Text("Algorithm", "SHA256");
                bool base64 = Text("HashEncoding").Equals("base64", StringComparison.OrdinalIgnoreCase);
                var items = Items("Files").Select(i => { var c = i.Copy(i.Type); byte[] h = Hash(by, File.ReadAllBytes(_e.FullOf(i))); c.Meta["FileHash"] = base64 ? Convert.ToBase64String(h) : Hex(h); c.Meta["FileHashAlgorithm"] = by; return c; }).ToList();
                Out("Items", items);
                Out("Hash", items.Count == 1 ? items[0].Meta["FileHash"] : "");
                return true;
            }
            case "VerifyFileHash":
            {
                string got = Hex(Hash(Text("Algorithm", "SHA256"), File.ReadAllBytes(Path(Needed("File")))));
                if (got.Equals(Needed("Hash"), StringComparison.OrdinalIgnoreCase)) return true;
                Error(Text("File") + " ber-hash " + got);
                return false;
            }
            case "ZipDirectory": return Zip();
            case "Unzip": return Unzip();
            case "DownloadFile":
            {
                string url = Needed("SourceUrl"), to = Path(Needed("DestinationFolder")) + "/" + Text("DestinationFileName", System.IO.Path.GetFileName(new Uri(Needed("SourceUrl")).LocalPath));
                if (!(File.Exists(to) && Flag("SkipUnchangedFiles")))
                {
                    byte[] data = Web.Get(url);
                    if (data == null) { Error(url + " tidak ada"); return false; }
                    Folder(to);
                    File.WriteAllBytes(to, data);
                }
                Out("DownloadedFile", to);
                return true;
            }
            case "WriteCodeFragment": return WriteCode();
            case "GetAssemblyIdentity":
                Out("Assemblies", Items("AssemblyFiles").Select(i =>
                {
                    var (name, version) = Framework.Identity(File.ReadAllBytes(_e.FullOf(i)));
                    var c = i.Copy(i.Type, Escaping.Do(name + ", Version=" + version));
                    (c.Meta["Name"], c.Meta["Version"]) = (name, version);
                    return c;
                }));
                return true;
        }
        if (_e.Tasks.TryGetValue(_name, out var from)) Error("task ini ada di " + (from.StartsWith("TaskFactory ", StringComparison.Ordinal) ? "kode C# sebaris (" + from.Substring(12) + ")" : from) + "; csc hanya menjalankan task bawaan MSBuild");
        else Error("task ini tidak dikenal csc");
        return false;
    }

    string Place()
    {
        string s = "";
        if (Text("File") is { Length: > 0 } f) s += f + (Text("Line") is { Length: > 0 } and not "0" and var l ? " baris " + l : "") + ": ";
        else s += _target.File + ": ";
        return Text("Code") is { Length: > 0 } c ? s + c + ": " : s;
    }

    static void Folder(string file) => Directory.CreateDirectory(Evaluation.Parent(file));
    static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();
    static byte[] Hash(string by, byte[] data) => by.ToUpperInvariant() switch { "SHA256" => SHA256.HashData(data), "SHA384" => SHA384.HashData(data), "SHA512" => SHA512.HashData(data), "SHA1" => SHA1.HashData(data), "MD5" => MD5.HashData(data), _ => throw new FormatException("algoritma " + by + " tidak dikenal") };

    bool Copy(bool move)
    {
        var sources = Items("SourceFiles");
        var to = Items("DestinationFiles");
        string folder = Text("DestinationFolder");
        if (to.Count > 0 && to.Count != sources.Count) { Error(sources.Count + " SourceFiles tetapi " + to.Count + " DestinationFiles"); return false; }
        if (to.Count == 0 && folder.Length == 0 && sources.Count > 0) { Error("DestinationFiles atau DestinationFolder harus diisi"); return false; }
        if (to.Count == 0) to = sources.Select(s => s.Copy(s.Type, Escaping.Do(folder.Replace('\\', '/').TrimEnd('/') + "/" + System.IO.Path.GetFileName(s.Plain)))).ToList();
        bool ok = true;
        var done = new List<Item>();
        for (int i = 0; i < sources.Count; i++)
        {
            string a = _e.FullOf(sources[i]), b = _e.FullOf(to[i]);
            if (!File.Exists(a)) { Error(a + " tidak ada"); ok = false; continue; }
            if (!a.Equals(b, StringComparison.OrdinalIgnoreCase))
            {
                Folder(b);
                if (move) File.Move(a, b, true); else Builder.Copy(a, b);
            }
            foreach (var m in sources[i].Meta) to[i].Meta.TryAdd(m.Key, m.Value);
            done.Add(to[i]);
        }
        Out(move ? "MovedFiles" : "CopiedFiles", done);
        Out("DestinationFiles", to);
        return ok;
    }

    bool WriteLines()
    {
        string f = Path(Needed("File"));
        var lines = Items("Lines").Select(i => i.Plain).ToList();
        string text = string.Concat(lines.Select(l => l + Environment.NewLine));
        Folder(f);
        if (Flag("Overwrite"))
        {
            // unchanged stays untouched, so that nothing after it is out of date
            if (Flag("WriteOnlyWhenDifferent") && File.Exists(f) && File.ReadAllText(f) == text) return true;
            File.WriteAllText(f, text);
        }
        else File.AppendAllText(f, text);
        return true;
    }

    bool Zip()
    {
        string from = Path(Needed("SourceDirectory")).TrimEnd('/'), to = Path(Needed("DestinationFile"));
        if (!Directory.Exists(from)) { Error(from + " tidak ada"); return false; }
        if (File.Exists(to) && !Flag("Overwrite")) { Error(to + " sudah ada"); return false; }
        Folder(to);
        using var m = new MemoryStream();
        using (var zip = new ZipArchive(m, ZipArchiveMode.Create, true))
        {
            void Add(string folder, string name)
            {
                foreach (var f in Directory.GetFiles(folder).OrderBy(f => f, StringComparer.Ordinal))
                {
                    if (Evaluation.Full(f) == to) continue;
                    byte[] data = File.ReadAllBytes(f);
                    using var s = zip.CreateEntry(name + System.IO.Path.GetFileName(f)).Open();
                    s.Write(data, 0, data.Length);
                }
                foreach (var d in Directory.GetDirectories(folder).OrderBy(d => d, StringComparer.Ordinal)) Add(d, name + System.IO.Path.GetFileName(d) + "/");
            }
            Add(from, "");
        }
        File.WriteAllBytes(to, m.ToArray());
        return true;
    }

    bool Unzip()
    {
        string to = Path(Needed("DestinationFolder")).TrimEnd('/');
        var files = new List<string>();
        foreach (var i in Items("SourceFiles"))
        {
            using var zip = new ZipArchive(new MemoryStream(File.ReadAllBytes(_e.FullOf(i))), ZipArchiveMode.Read);
            foreach (var e in zip.Entries)
            {
                string name = e.FullName.Replace('\\', '/');
                if (name.EndsWith('/')) continue;
                string f = Evaluation.Full(to + "/" + name);
                if (!f.StartsWith(to + "/", StringComparison.OrdinalIgnoreCase)) { Error(name + " keluar dari foldernya"); return false; }
                Folder(f);
                using var s = e.Open();
                using var m = new MemoryStream();
                s.CopyTo(m);
                File.WriteAllBytes(f, m.ToArray());
                files.Add(f);
            }
        }
        Out("UnzippedFiles", files.ToArray());
        return true;
    }

    /// <summary>C# with assembly attributes: what GenerateAssemblyInfo uses.</summary>
    bool WriteCode()
    {
        if (Text("Language", "C#") is not ("C#" or "c#" or "cs" or "CSharp")) { Error("hanya C#"); return false; }
        string folder = Text("OutputDirectory"), file = Text("OutputFile");
        if (file.Length == 0) file = Hex(MD5.HashData(Encoding.UTF8.GetBytes(Given.GetValueOrDefault("AssemblyAttributes", "")))).Substring(0, 12) + ".cs";
        string f = Path(folder.Length > 0 ? folder.TrimEnd('/', '\\') + "/" + file : file);
        var sb = new StringBuilder("// <auto-generated/>\n");
        foreach (var i in Items("AssemblyAttributes")) sb.Append("[assembly: ").Append(Project.Attribute(i)).Append("]\n");
        Folder(f);
        File.WriteAllText(f, sb.ToString());
        Out("OutputFile", f);
        return true;
    }

    /// <summary>Other projects, or this one with other properties.</summary>
    bool Build()
    {
        var results = new List<Item>();
        foreach (var project in Items("Projects"))
        {
            var with = new Dictionary<string, string>(_r.Options.Properties, StringComparer.OrdinalIgnoreCase);
            foreach (var list in new[] { _e.Expand(Given.GetValueOrDefault("Properties", ""), _scope), _e.Metadata(project, "Properties"), _e.Metadata(project, "AdditionalProperties") })
                foreach (var p in Evaluation.Split(list))
                    if (p.IndexOf('=') is > 0 and var eq) with[p.Substring(0, eq).Trim()] = Escaping.Undo(p.Substring(eq + 1).Trim());
            foreach (var gone in Evaluation.List(Text("RemoveProperties"))) with.Remove(gone);
            var targets = Evaluation.List(Text("Targets"));
            if (_e.FullOf(project).Equals(_e.File, StringComparison.OrdinalIgnoreCase) && Same(with, _r.Options.Properties))
            {
                // the same build: targets that ran do not run again
                foreach (var t in targets) { if (!_r.Run(t)) return false; results.AddRange(_r.ResultsOf(t)); }
                continue;
            }
            if (!File.Exists(_e.FullOf(project)))
            {
                if (Text("SkipNonexistentProjects").Equals("true", StringComparison.OrdinalIgnoreCase)) continue;
                Error(project.Plain + " tidak ada");
                return false;
            }
            var got = _r.Builder.Targets(_e.FullOf(project), with, targets);
            if (got == null) return false;
            results.AddRange(got);
        }
        Out("TargetOutputs", results);
        return true;
    }

    static bool Same(Dictionary<string, string> a, Dictionary<string, string> b) => a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var v) && v == p.Value);

    // ---- Exec -------------------------------------------------------------------------------

    bool Exec()
    {
        string command = Text("Command").Replace("\r", "").Trim();
        if (command.Length == 0) { Error("Command kosong"); return false; }
        string at = Text("WorkingDirectory") is { Length: > 0 } w ? Path(w) : _e.Folder;
        if (!Directory.Exists(at)) { Error("folder " + at + " tidak ada"); return false; }
        if (!Flag("EchoOff")) _r.Detail(command);
        var (code, output) = Shell.IsDevice ? Shell.OnDevice(command, at) : Shell.OnPc(command, at);
        var lines = output.Replace("\r", "").TrimEnd('\n').Split('\n').Where((l, i) => l.Length > 0 || i > 0).ToList();
        bool quiet = Text("StandardOutputImportance", "high") is "low" or "Low" || Flag("ConsoleToMSBuild") && Text("StandardOutputImportance").Length == 0 && !_r.Options.Verbose;
        if (!quiet) foreach (var l in lines) _r.Say(l);
        Out("ExitCode", code.ToString());
        Out("ConsoleOutput", lines.Where(l => l.Trim().Length > 0).Select(l => l.Trim()).ToArray());
        if (code == 0 || Flag("IgnoreExitCode")) return true;
        Error("\"" + command.Split('\n')[0] + "\" selesai dengan kode " + code);
        return false;
    }

    /// <summary>The commands of Exec and of the build events: Buitenzorg's shell
    /// on the device, cmd or sh on a PC.</summary>
    static class Shell
    {
        public static bool IsDevice => Buitenzorg.App.Shell.IsAvailable;

        public static (int, string) OnDevice(string command, string at)
        {
            string before = Buitenzorg.App.Shell.Run("pwd").Output.Trim();
            var there = Buitenzorg.App.Shell.Run("cd \"" + at + "\"");
            if (!there.Ok) return (1, there.Output);
            string script = null;
            try
            {
                // more than one line is a script
                if (command.IndexOf('\n') >= 0)
                {
                    script = System.IO.Path.GetTempPath().TrimEnd('/') + "/EXEC" + Environment.ProcessId % 10000 + ".SH";
                    File.WriteAllText(script, command + "\n");
                }
                var r = Buitenzorg.App.Shell.Run(script == null ? command : "sh " + script);
                return (r.Ok ? 0 : 1, r.Output);
            }
            finally
            {
                if (script != null) File.Delete(script);
                if (before.Length > 0) Buitenzorg.App.Shell.Run("cd \"" + before + "\"");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static (int, string) OnPc(string command, string at)
        {
            bool windows = System.IO.Path.DirectorySeparatorChar == '\\';
            string script = System.IO.Path.GetTempPath() + "csc-exec-" + Guid.NewGuid().ToString("N") + (windows ? ".cmd" : ".sh");
            File.WriteAllText(script, windows ? "@echo off\r\n" + command.Replace("\n", "\r\n") + "\r\n" : command + "\n");
            try
            {
                var start = new ProcessStartInfo(windows ? "cmd.exe" : "/bin/sh") { WorkingDirectory = at, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false };
                if (windows) start.Arguments = "/q /c \"" + script + "\""; else start.ArgumentList.Add(script);
                using var p = Process.Start(start);
                p.StandardInput.Close();
                var errors = p.StandardError.ReadToEndAsync();
                string text = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return (p.ExitCode, text + errors.GetAwaiter().GetResult());
            }
            finally { File.Delete(script); }
        }
    }
}
