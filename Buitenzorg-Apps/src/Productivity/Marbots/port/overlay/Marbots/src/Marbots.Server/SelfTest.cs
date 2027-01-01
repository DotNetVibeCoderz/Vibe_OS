using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Marbots.Abstractions;
using Marbots.Runtime;

namespace Marbots.Server;

/// <summary><c>marbots --selftest</c>: the whole server at work with a scripted model beside it. No internet, no key.</summary>
internal static class SelfTest
{
    private const string Address = "http://127.0.0.1:5189", ModelAddress = "http://127.0.0.1:5188";
    private static readonly HttpClient Http = new() { BaseAddress = new Uri(Address), Timeout = TimeSpan.FromSeconds(120) };
    private static readonly List<string> Asked = [];
    private static int _done, _failed;

    private static void Check(string what, bool ok, string? got = null)
    {
        _done++;
        if (!ok) _failed++;
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}{(ok || got is null ? "" : $": {(got.Length > 600 ? got[..600] : got).ReplaceLineEndings("|")}")}");
    }

    public static async Task<int> RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "marbots-selftest");
        try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        try
        {
            await using var model = await ModelAsync();
            // the server as `marbots` starts it, with other settings
            _ = Task.Run(() => typeof(SelfTest).Assembly.EntryPoint!.Invoke(null, [new[]
            {
                "--no-browser", "--dangerously-skip-approvals", "--Urls=" + Address, "--Marbots:DataDirectory=" + root,
                "--Marbots:Providers:0:Name=uji", "--Marbots:Providers:0:Kind=openai", $"--Marbots:Providers:0:Endpoint={ModelAddress}/v1", "--Marbots:Providers:0:ApiKey=uji",
                "--Marbots:Providers:0:Models:0=uji-1", "--Marbots:ModelProfiles:0:Name=default", "--Marbots:ModelProfiles:0:Provider=uji", "--Marbots:ModelProfiles:0:Model=uji-1",
                "--Logging:LogLevel:Default=Warning",
            }]));
            Check("the server starts", await ReadyAsync());
            var bots = await Http.GetFromJsonAsync<JsonElement>("/api/v1/bots");
            Check("the team is there", bots.EnumerateArray().Any(b => b.GetProperty("id").GetString() == WellKnown.BossManId) && bots.GetArrayLength() > 3, bots.GetRawText());
            var skills = await Http.GetStringAsync("/api/v1/skills");
            Check("its skills are there", skills.Length > 200, skills);
            await TalkAsync(root, bots.EnumerateArray().First(b => b.GetProperty("kernelFunctions").EnumerateArray().Any(k => k.GetString() == "shell")).GetProperty("id").GetString()!);
            await McpAsync(root);
            await PagesAsync();
            await SocketAsync();
            Check("the database is a file", File.Exists(Directory.GetFiles(root, "*.db").FirstOrDefault()));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException or IOException or OperationCanceledException or WebSocketException or KeyNotFoundException)
        {
            Check("no error", false, e.ToString());
        }
        Console.WriteLine(_failed == 0 ? $"MILESTONE: MARBOTS OK ({_done} checks)" : $"MARBOTS FAILED ({_failed} of {_done})");
        return _failed == 0 ? 0 : 1;
    }

    private static async Task<bool> ReadyAsync()
    {
        for (var i = 0; i < 240; i++)
        {
            try { if ((await Http.GetAsync("/api/v1/system")).IsSuccessStatusCode) return true; }
            catch (HttpRequestException) { }
            await Task.Delay(500);
        }
        return false;
    }

    /// <summary>The MCP servers that are part of the program.</summary>
    private static async Task McpAsync(string root)
    {
        var tools = await (await Http.PostAsync("/api/v1/mcp/filesystem/test", null)).Content.ReadAsStringAsync();
        Check("the gallery's file server runs", tools.Contains("read_text_file", StringComparison.Ordinal) && tools.Contains("search_files", StringComparison.Ordinal), tools);

        var folder = Path.Combine(root, "mcp");
        Directory.CreateDirectory(folder);
        async Task<string> Ask(IMcpClient server, string tool, string args) => (await server.CallToolAsync(tool, JsonDocument.Parse(args).RootElement, default)).Content.Replace("\r\n", "\n", StringComparison.Ordinal);
        IMcpClient Server(params string[] args) => LocalMcpClient.Create(new McpServerConfig { Args = [.. args] }, folder, folder, Http);

        var files = Server("filesystem", folder);
        await Ask(files, "write_file", """{"path":"kebun/daun.txt","content":"pakis\nanggrek\nmelati\n"}""");
        await Ask(files, "edit_file", """{"path":"kebun/daun.txt","edits":[{"oldText":"anggrek","newText":"kantil"}]}""");
        await Ask(files, "move_file", """{"source":"kebun/daun.txt","destination":"kebun/bunga.txt"}""");
        var said = await Ask(files, "read_text_file", """{"path":"kebun/bunga.txt","head":2}""") + "/" + await Ask(files, "search_files", """{"path":".","pattern":"*.txt"}""") + "/" + await Ask(files, "directory_tree", """{"path":"."}""");
        Check("files: write, edit, move, read, search, tree", string.Equals(said, "pakis\nkantil/kebun/bunga.txt/[{\"name\":\"kebun\",\"type\":\"directory\",\"children\":[{\"name\":\"bunga.txt\",\"type\":\"file\"}]}]", StringComparison.OrdinalIgnoreCase /* FAT keeps short names in capitals */), said);
        said = await Ask(files, "read_text_file", """{"path":"../marbots.db"}""");
        Check("files: nothing outside the folder", said.StartsWith("ERROR", StringComparison.Ordinal) && said.Contains("outside", StringComparison.Ordinal), said);

        var memory = Server("memory");
        await Ask(memory, "create_entities", """{"entities":[{"name":"Kebun Raya","entityType":"tempat","observations":["di Bogor"]},{"name":"Reinwardt","entityType":"orang","observations":[]}]}""");
        await Ask(memory, "create_relations", """{"relations":[{"from":"Reinwardt","to":"Kebun Raya","relationType":"mendirikan"}]}""");
        await Ask(memory, "add_observations", """{"observations":[{"entityName":"Kebun Raya","contents":["dibuka 1817"]}]}""");
        said = await Ask(Server("memory"), "search_nodes", """{"query":"1817"}""");
        Check("memory: kept for the next connection", said.Contains("di Bogor", StringComparison.Ordinal) && said.Contains("mendirikan", StringComparison.Ordinal) && !said.Contains("\"orang\"", StringComparison.Ordinal), said);

        said = await Ask(Server("sequential-thinking"), "sequentialthinking", """{"thought":"satu","nextThoughtNeeded":true,"thoughtNumber":1,"totalThoughts":3}""") + await Ask(Server("everything"), "get-sum", """{"a":2.5,"b":"4"}""");
        Check("thinking and everything", said.Contains("\"thoughtHistoryLength\":1", StringComparison.Ordinal) && said.Contains("is 6.5", StringComparison.Ordinal), said);

        said = await Ask(Server("time"), "convert_time", """{"source_timezone":"Asia/Jakarta","time":"08:30","target_timezone":"Asia/Tokyo"}""") + await Ask(Server("time"), "get_current_time", """{"timezone":"Europe/London"}""");
        Check("time zones", said.Contains("T10:30:00+09:00", StringComparison.Ordinal) && said.Contains("+2.0h", StringComparison.Ordinal) && said.Contains("Europe/London", StringComparison.Ordinal) && !said.Contains("ERROR", StringComparison.Ordinal), said);

        said = await Ask(Server("fetch"), "fetch", $$"""{"url":"{{ModelAddress}}/halaman"}""");
        Check("a page as Markdown", said.Contains("# Kebun\n", StringComparison.Ordinal) && said.Contains($"[denah]({ModelAddress}/denah.html)", StringComparison.Ordinal) && said.Contains("- pakis\n- **melati**", StringComparison.Ordinal) && !said.Contains("alert", StringComparison.Ordinal), said);
    }

    /// <summary>A conversation in which the bot writes a file, runs a command, and answers with what the command said.</summary>
    private static async Task TalkAsync(string root, string bot)
    {
        var thread = await (await Http.PostAsJsonAsync("/api/v1/threads", new { botId = bot, title = "Uji" })).Content.ReadFromJsonAsync<JsonElement>();
        var id = thread.GetProperty("id").GetString()!;
        var sent = await Http.PostAsJsonAsync($"/api/v1/threads/{id}/messages", new { text = "Catat tanaman kebun", wait = true, timeoutSeconds = 100 });
        var text = await sent.Content.ReadAsStringAsync();
        var answer = JsonDocument.Parse(text).RootElement;
        var reply = answer.TryGetProperty("reply", out var r) && r.ValueKind == JsonValueKind.Object ? r.GetProperty("content").GetString() ?? "" : "";
        Check("a bot works with its tools and answers", reply.Contains("melati", StringComparison.Ordinal) && reply.Contains("exit code: 0", StringComparison.Ordinal), text + " " + string.Join(" / ", Asked.Select(a => a.Length > 300 ? a[^300..] : a)));
        Check("the file is in the workspace", Directory.GetFiles(root, "kebun.txt", SearchOption.AllDirectories) is [var f] && File.ReadAllText(f).Contains("melati", StringComparison.Ordinal));
        Check("the model knows the system", !Buitenzorg.Here || (Asked.Count > 0 && Asked[0].Contains("Buitenzorg OS", StringComparison.Ordinal) && File.Exists(Buitenzorg.Guide)));
        var messages = await Http.GetFromJsonAsync<JsonElement>($"/api/v1/threads/{id}/messages");
        Check("the conversation is kept", messages.GetArrayLength() >= 5, messages.GetRawText());
        await Http.PostAsJsonAsync("/api/v1/memory", new MemoryRecord { Owner = WellKnown.BossManId, Content = "Pemilik kebun menyukai bunga melati" });
        var found = await Http.GetStringAsync($"/api/v1/memory/{WellKnown.BossManId}/search?q=melati");
        Check("memory is found again", found.Contains("menyukai", StringComparison.Ordinal), found);
    }

    private static async Task PagesAsync()
    {
        foreach (var (page, says) in new[] { ("/", "Marbots"), ("/team", "Boss Man"), ("/settings", "Marbots"), ("/app.css", "--"), ("/_framework/blazor.web.js", "Blazor") })
        {
            using var got = await Http.GetAsync(page);
            var text = await got.Content.ReadAsStringAsync();
            Check($"page {page}", got.IsSuccessStatusCode && text.Contains(says, StringComparison.Ordinal), $"{(int)got.StatusCode} {text}");
        }
    }

    /// <summary>What a browser does to make the page answer to clicks: a circuit over a WebSocket.</summary>
    private static async Task SocketAsync()
    {
        using var asked = await Http.PostAsync("/_blazor/negotiate?negotiateVersion=1", null);
        var token = (await asked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("connectionToken").GetString();
        using var socket = new ClientWebSocket();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await socket.ConnectAsync(new Uri($"{Address.Replace("http", "ws", StringComparison.Ordinal)}/_blazor?id={token}"), limit.Token);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"blazorpack\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, limit.Token);
        var buffer = new byte[256];
        var got = await socket.ReceiveAsync(buffer, limit.Token);
        Check("a page's circuit", Encoding.UTF8.GetString(buffer, 0, got.Count).StartsWith("{}", StringComparison.Ordinal), Encoding.UTF8.GetString(buffer, 0, got.Count));
    }

    /// <summary>A server that speaks OpenAI's protocol: first two tool calls, then what the tools said.</summary>
    private static async Task<WebApplication> ModelAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(["--Urls=" + ModelAddress, "--Logging:LogLevel:Default=Warning"]);
        var app = builder.Build();
        app.MapPost("/v1/chat/completions", async (HttpContext ctx) =>
        {
            using var reader = new StreamReader(ctx.Request.Body);
            var body = await reader.ReadToEndAsync();
            using var doc = JsonDocument.Parse(body);
            var tools = doc.RootElement.GetProperty("messages").EnumerateArray().Where(m => m.GetProperty("role").GetString() == "tool").Select(m => m.GetProperty("content").ToString()).ToArray();
            var able = doc.RootElement.TryGetProperty("tools", out _);
            if (able) Asked.Add(body);
            object say = !able ? new { role = "assistant", content = "Kebun" }
                : tools.Length == 0 ? Call("write_file", new { path = "kebun.txt", content = "melati\nmawar\n" })
                : tools.Length == 1 ? Call("run_shell", new { command = OperatingSystem.IsWindows() ? "Get-Content kebun.txt" : "sort -r kebun.txt | head -1" })
                : new { role = "assistant", content = "Tercatat: " + tools[^1] };
            var stop = able && tools.Length < 2 ? "tool_calls" : "stop";
            var usage = new { prompt_tokens = 10, completion_tokens = 5, total_tokens = 15 };
            if (doc.RootElement.TryGetProperty("stream", out var stream) && stream.GetBoolean())
            {
                ctx.Response.ContentType = "text/event-stream";
                await ctx.Response.WriteAsync("data: " + JsonSerializer.Serialize(new { id = "1", model = "uji-1", choices = new[] { new { index = 0, delta = say, finish_reason = (string?)null } } }) + "\n\n");
                await ctx.Response.WriteAsync("data: " + JsonSerializer.Serialize(new { id = "1", model = "uji-1", choices = new[] { new { index = 0, delta = new { }, finish_reason = stop } }, usage }) + "\n\ndata: [DONE]\n\n");
            }
            else await ctx.Response.WriteAsJsonAsync(new { id = "1", model = "uji-1", choices = new[] { new { index = 0, message = say, finish_reason = stop } }, usage });
        });
        app.MapGet("/halaman", () => Results.Content("""
            <!doctype html><html><head><title>x</title><style>p{color:red}</style></head><body><h1 id=a>Kebun</h1><p>Lihat <a class="b" href="/denah.html">denah</a> &amp; petanya.</p>
            <ul><li>pakis</li><li><b>melati</b></li></ul><script>alert(1)</script></body></html>
            """, "text/html"));
        await app.StartAsync();
        return app;
    }

    private static object Call(string name, object arguments) =>
        new { role = "assistant", content = (string?)null, tool_calls = new[] { new { index = 0, id = "call_" + name, type = "function", function = new { name, arguments = JsonSerializer.Serialize(arguments) } } } };
}
