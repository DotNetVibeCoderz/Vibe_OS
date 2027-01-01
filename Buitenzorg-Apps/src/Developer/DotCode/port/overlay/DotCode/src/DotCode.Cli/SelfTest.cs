using System.Text.Json;
using DotCode.Abstractions;
using DotCode.Engine;
using DotCode.Engine.Agent;
using DotCode.Engine.Permissions;
using DotCode.Engine.Sessions;
using DotCode.Engine.Util;
using DotCode.Tui.Input;

namespace DotCode.Cli;

/// <summary><c>dotcode --selftest</c>: the agent at work with a scripted model. No network, no key.</summary>
internal static class SelfTest
{
    private static int _done, _failed;

    private static void Check(string what, bool ok, string? got = null)
    {
        _done++;
        if (!ok) _failed++;
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}{(ok || got is null ? "" : $": {got.ReplaceLineEndings("|")}")}");
    }

    private static string Quoted(string text) => "\"" + JsonEncodedText.Encode(text) + "\"";

    public static async Task<int> RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "dotcode-selftest");
        try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        Directory.CreateDirectory(root);
        // settings, sessions and logs of this test stay in its folder
        Environment.SetEnvironmentVariable("DOTCODE_CONFIG_DIR", Path.Combine(root, "config"));
        var dir = Path.Combine(root, "proyek");
        Directory.CreateDirectory(dir);
        try
        {
            Check("a shell is found", ProcessRunner.BashPath is not null || OperatingSystem.IsWindows());
            await Work(root, dir);
            await Refused(root, dir);
            Check("rules for commands", ShellCommand.IsReadOnly("ls -la | head -3") && !ShellCommand.IsReadOnly("rm -rf /disk"));
            Check("two languages", UiText.For("id").UsageByModel != UiText.For("en").UsageByModel);
        }
        catch (Exception e) { Check("no surprise", false, e.ToString()); }
        try { Directory.Delete(root, true); } catch (IOException) { }
        Console.WriteLine($"dotcode: {_done - _failed} of {_done} checks passed");
        Console.WriteLine($"MILESTONE: DOTCODE {(_failed == 0 ? "OK" : "FAIL")}");
        return _failed == 0 ? 0 : 1;
    }

    private static AgentRuntime Runtime(string root, string dir, string script, bool ask)
    {
        var path = Path.Combine(root, "script.json");
        File.WriteAllText(path, script);
        var settings = $$$"""{"providers":{"mock":{"type":"mock","script":{{{Quoted(path)}}}}},"autoCompact":false}""";
        return AgentRuntime.Create(new RuntimeOptions { Cwd = dir, Model = "mock:scripted", SettingsJson = settings, NoMcp = true, DangerouslySkipPermissions = !ask });
    }

    /// <summary>Write, Edit, Bash, Grep, Glob and Read, each asked for by the scripted model.</summary>
    private static async Task Work(string root, string dir)
    {
        var file = Path.Combine(dir, "CATATAN.TXT");
        await using var runtime = Runtime(root, dir, $$$"""
            {"responses":[
              {"toolCalls":[{"name":"Write","input":{"file_path":{{{Quoted(file)}}},"content":"durian\nmangga\nsalak\n"}}]},
              {"toolCalls":[{"name":"Edit","input":{"file_path":{{{Quoted(file)}}},"old_string":"mangga","new_string":"rambutan"}}]},
              {"toolCalls":[{"name":"Bash","input":{"command":"sort -r CATATAN.TXT | head -1; echo $((6 * 7)); exit 3"}}]},
              {"toolCalls":[{"name":"Bash","input":{"command":"mkdir -p sub && cd sub && pwd"}}]},
              {"toolCalls":[{"name":"Grep","input":{"pattern":"r[a-z]+an$","path":{{{Quoted(dir)}}},"output_mode":"content"}}]},
              {"toolCalls":[{"name":"Glob","input":{"pattern":"**/*.{TXT,txt}","path":{{{Quoted(dir)}}}}}]},
              {"toolCalls":[{"name":"Read","input":{"file_path":{{{Quoted(file)}}}}}]},
              {"text":"Selesai."}]}
            """, ask: false);
        var session = runtime.CreateSession();
        session.Title = "uji"; // no request for a title
        var did = new List<ToolCompletedEvent>();
        session.Sink = new DelegateEventSink(e => { if (e is ToolCompletedEvent t) lock (did) did.Add(t); });
        var result = await session.RunTurnAsync("kerjakan");
        ToolCompletedEvent? At(int i) => i < did.Count ? did[i] : null;
        // what the model was told
        string Told(int i) => string.Join("\n", session.Messages.SelectMany(m => m.ToolResults).Where(r => r.ToolUseId == At(i)?.ToolUseId).Select(r => r.TextContent));
        void Did(string what, int i, bool error, Func<string, bool> ok) => Check(what, At(i)?.IsError == error && ok(Told(i)), Told(i));
        Did("a file is written", 0, false, _ => File.Exists(file));
        Did("a file is edited", 1, false, _ => File.ReadAllText(file) == "durian\nrambutan\nsalak\n");
        Did("a command runs and its exit code comes back", 2, true, o => o.Contains("salak") && o.Contains("42") && o.Contains('3'));
        Did("a command changes the folder", 3, false, o => o.Contains("sub", StringComparison.OrdinalIgnoreCase));
        Did("text is searched", 4, false, o => o.Contains("durian") && o.Contains("rambutan") && !o.Contains("salak"));
        Did("files are found", 5, false, o => o.Contains("CATATAN.TXT", StringComparison.OrdinalIgnoreCase));
        Did("a file is read", 6, false, o => o.Contains("rambutan") && o.Contains("salak"));
        Check("the answer", result.Text == "Selesai.", result.Text);
        Check("the session is kept", SessionStore.List(dir).Count == 1, SessionStore.List(dir).Count.ToString());
    }

    /// <summary>Nobody is there to say yes, so what needs a yes does not happen.</summary>
    private static async Task Refused(string root, string dir)
    {
        var file = Path.Combine(dir, "CATATAN.TXT");
        await using var runtime = Runtime(root, dir, """{"responses":[{"toolCalls":[{"name":"Bash","input":{"command":"rm CATATAN.TXT"}}]},{"text":"Baik."}]}""", ask: true);
        var session = runtime.CreateSession(persist: false);
        session.Title = "uji";
        await session.RunTurnAsync("hapus");
        Check("without a yes nothing is deleted", File.Exists(file));
    }
}
