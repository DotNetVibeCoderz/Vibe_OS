using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Marbots.Abstractions;
using Marbots.Kernel;

namespace Marbots.Runtime;

/// <summary>
/// MCP servers that are part of Marbots. The gallery's reference servers are Node.js and Python programs, and Buitenzorg OS has
/// neither: these have the same names, tools and arguments, so templates and prompts written for them go on working.
/// </summary>
public abstract class LocalMcpClient : IMcpClient
{
    /// <summary>The command of such a server; its first argument says which one.</summary>
    public const string Command = "built-in";

    public static IMcpClient Create(McpServerConfig config, string workspace, string data, HttpClient http) => config.Args.FirstOrDefault() switch
    {
        "filesystem" => new FilesystemMcp(config.Args.Count > 1 ? config.Args[1] : workspace),
        "memory" => new MemoryMcp(Path.Combine(data, "memory-graph.json")),
        "sequential-thinking" => new ThinkingMcp(),
        "fetch" => new FetchMcp(http),
        "time" => new TimeMcp(),
        "everything" => new EverythingMcp(),
        var other => throw new InvalidOperationException($"There is no built-in MCP server '{other}'."),
    };

    /// <summary>For a model to read: letters, '+' and '&' as they are.</summary>
    protected static readonly JsonSerializerOptions Plain = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    protected delegate Task<string> Body(JsonElement args, CancellationToken ct);
    private readonly Dictionary<string, (McpToolInfo Info, Body Body)> _tools = [];

    /// <summary>Parameters are "name:type" (string, integer, number, boolean, strings, or JSON of a schema); "name?:type" is optional.</summary>
    protected void Tool(string name, string description, Body body, params string[] parameters)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var p in parameters)
        {
            var at = p.IndexOf(':');
            var (key, type) = (p[..at], p[(at + 1)..]);
            if (key.EndsWith('?')) key = key[..^1];
            else required.Add(key);
            properties[key] = type switch
            {
                "strings" => new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
                _ when type.StartsWith('{') => JsonNode.Parse(type),
                _ => new JsonObject { ["type"] = type },
            };
        }
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required };
        _tools[name] = (new McpToolInfo(name, description, schema.ToJsonString()), body);
    }

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyList<McpToolInfo>> ListToolsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<McpToolInfo>>(_tools.Values.Select(t => t.Info).ToList());

    public async Task<FunctionResult> CallToolAsync(string name, JsonElement arguments, CancellationToken ct)
    {
        if (!_tools.TryGetValue(name, out var tool)) return FunctionResult.Fail($"Unknown tool: {name}");
        try
        {
            var text = await tool.Body(arguments, ct);
            if (text.Length > 60_000) text = text[..60_000] + "…[truncated]";
            return FunctionResult.Ok(text.Length == 0 ? "(empty result)" : text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or JsonException or HttpRequestException or KeyNotFoundException or TimeZoneNotFoundException or FormatException)
        {
            return FunctionResult.Fail(e.Message);
        }
    }

    public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;

    protected static string Text(JsonElement args, string key) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : throw new ArgumentException($"'{key}' is missing.");

    protected static string? TextOr(JsonElement args, string key) => args.ValueKind == JsonValueKind.Object && args.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>A number; models send some of them as text.</summary>
    protected static double? Number(JsonElement args, string key)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(key, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number) return v.GetDouble();
        return v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    protected static bool Flag(JsonElement args, string key) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(key, out var v) && (v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && v.GetString() is "true" or "True"));

    protected static List<string> Texts(JsonElement args, string key) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(e => e.ToString()).ToList() : [];

    protected static IEnumerable<JsonElement> Items(JsonElement args, string key) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : throw new ArgumentException($"'{key}' is missing.");
}

/// <summary>Files of one folder, like <c>@modelcontextprotocol/server-filesystem</c>.</summary>
internal sealed class FilesystemMcp : LocalMcpClient
{
    private readonly string _root;

    public FilesystemMcp(string root)
    {
        _root = Path.GetFullPath(root);
        Body read = async (a, ct) =>
        {
            var lines = Number(a, "head") is { } head ? (await File.ReadAllLinesAsync(At(a), ct)).Take((int)head)
                : Number(a, "tail") is { } tail ? (await File.ReadAllLinesAsync(At(a), ct)).TakeLast((int)tail) : null;
            return lines is null ? await File.ReadAllTextAsync(At(a), ct) : string.Join('\n', lines);
        };
        Tool("read_text_file", "Read a file as text. 'head' and 'tail' return only its first or last lines.", read, "path:string", "head?:integer", "tail?:integer");
        Tool("read_file", "The same as read_text_file.", read, "path:string", "head?:integer", "tail?:integer");
        Tool("read_multiple_files", "Read several files at once; one that cannot be read does not stop the others.", async (a, ct) =>
        {
            var sb = new StringBuilder();
            foreach (var p in Texts(a, "paths"))
            {
                string text;
                try { text = await File.ReadAllTextAsync(In(p), ct); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { text = "Error - " + e.Message; }
                sb.Append(p).Append(":\n").Append(text).Append("\n---\n");
            }
            return sb.ToString();
        }, "paths:strings");
        Tool("write_file", "Create a file or replace everything in it.", async (a, ct) =>
        {
            var path = At(a);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, Text(a, "content"), ct);
            return $"Successfully wrote to {Text(a, "path")}";
        }, "path:string", "content:string");
        Tool("edit_file", "Replace pieces of text in a file and show what changed. With dryRun nothing is written.", EditAsync, "path:string",
            """edits:{"type":"array","items":{"type":"object","properties":{"oldText":{"type":"string"},"newText":{"type":"string"}},"required":["oldText","newText"]}}""", "dryRun?:boolean");
        Tool("create_directory", "Create a folder and the folders above it.", (a, _) => { Directory.CreateDirectory(At(a)); return Task.FromResult($"Successfully created directory {Text(a, "path")}"); }, "path:string");
        Tool("list_directory", "List a folder: [FILE] and [DIR].", (a, _) => Task.FromResult(List(At(a), false)), "path:string");
        Tool("list_directory_with_sizes", "List a folder with the sizes of its files.", (a, _) => Task.FromResult(List(At(a), true)), "path:string");
        Tool("directory_tree", "The folders and files below a folder, as JSON.", (a, _) => Task.FromResult(Tree(At(a), Texts(a, "excludePatterns"), 0).ToJsonString(Plain)), "path:string", "excludePatterns?:strings");
        Tool("move_file", "Move or rename a file or folder; the destination must not exist.", (a, _) =>
        {
            var (from, to) = (In(Text(a, "source")), In(Text(a, "destination")));
            if (File.Exists(to) || Directory.Exists(to)) throw new IOException("The destination exists: " + Text(a, "destination"));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (Directory.Exists(from)) Directory.Move(from, to);
            else File.Move(from, to);
            return Task.FromResult($"Successfully moved {Text(a, "source")} to {Text(a, "destination")}");
        }, "source:string", "destination:string");
        Tool("search_files", "Find files by a pattern such as *.md or **/*.cs.", (a, _) =>
        {
            var start = At(a);
            var wanted = ListFilesFunction.GlobToRegex(Text(a, "pattern"));
            var not = Texts(a, "excludePatterns").Select(ListFilesFunction.GlobToRegex).ToList();
            var found = Directory.EnumerateFileSystemEntries(start, "*", SearchOption.AllDirectories).Select(f => Rel(start, f)).Where(r => wanted.IsMatch(r) && !not.Any(n => n.IsMatch(r))).Take(500).ToList();
            return Task.FromResult(found.Count == 0 ? "No matches found" : string.Join('\n', found));
        }, "path:string", "pattern:string", "excludePatterns?:strings");
        Tool("get_file_info", "Size, times and kind of a file or folder.", (a, _) =>
        {
            var path = At(a);
            FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
            if (!info.Exists) throw new FileNotFoundException("No such file or folder: " + Text(a, "path"));
            var size = info is FileInfo f ? f.Length : 0;
            return Task.FromResult(FormattableString.Invariant($"size: {size}\ncreated: {info.CreationTimeUtc:O}\nmodified: {info.LastWriteTimeUtc:O}\nisDirectory: {(info is DirectoryInfo ? "true" : "false")}\nisFile: {(info is FileInfo ? "true" : "false")}"));
        }, "path:string");
        Tool("list_allowed_directories", "The folder this server may use.", (_, _) => Task.FromResult("Allowed directories:\n" + _root));
    }

    /// <summary>A path the model gave, which must stay in the folder.</summary>
    private string In(string path) => WorkspacePaths.Resolve(_root, path);
    private string At(JsonElement a) => In(Text(a, "path"));
    private static string Rel(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    private static string List(string folder, bool sizes)
    {
        var lines = new DirectoryInfo(folder).EnumerateFileSystemInfos().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Select(f => f is FileInfo file ? "[FILE] " + f.Name + (sizes ? $"  {file.Length} bytes" : "") : "[DIR] " + f.Name);
        return string.Join('\n', lines);
    }

    private static JsonArray Tree(string folder, List<string> exclude, int depth)
    {
        var not = exclude.Select(ListFilesFunction.GlobToRegex).ToList();
        var list = new JsonArray();
        foreach (var f in new DirectoryInfo(folder).EnumerateFileSystemInfos().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (not.Any(n => n.IsMatch(f.Name))) continue;
            var entry = new JsonObject { ["name"] = f.Name, ["type"] = f is DirectoryInfo ? "directory" : "file" };
            if (f is DirectoryInfo) entry["children"] = depth < 12 ? Tree(f.FullName, exclude, depth + 1) : new JsonArray();
            list.Add(entry);
        }
        return list;
    }

    private async Task<string> EditAsync(JsonElement a, CancellationToken ct)
    {
        var path = At(a);
        var text = (await File.ReadAllTextAsync(path, ct)).Replace("\r\n", "\n", StringComparison.Ordinal);
        var diff = new StringBuilder($"--- {Text(a, "path")}\n+++ {Text(a, "path")}\n");
        foreach (var e in Items(a, "edits"))
        {
            var (from, to) = (Text(e, "oldText").Replace("\r\n", "\n", StringComparison.Ordinal), Text(e, "newText").Replace("\r\n", "\n", StringComparison.Ordinal));
            var at = from.Length == 0 ? -1 : text.IndexOf(from, StringComparison.Ordinal);
            if (at < 0) throw new InvalidOperationException("Could not find the text of an edit:\n" + from);
            diff.Append("@@ line ").Append(text.AsSpan(0, at).Count('\n') + 1).Append(" @@\n");
            foreach (var l in from.Split('\n')) diff.Append('-').Append(l).Append('\n');
            foreach (var l in to.Split('\n')) diff.Append('+').Append(l).Append('\n');
            text = string.Concat(text.AsSpan(0, at), to, text.AsSpan(at + from.Length));
        }
        if (!Flag(a, "dryRun")) await File.WriteAllTextAsync(path, text, ct);
        return diff.ToString();
    }
}

/// <summary>A graph of things, what is known about them and how they relate, like <c>@modelcontextprotocol/server-memory</c>.</summary>
internal sealed class MemoryMcp : LocalMcpClient
{
    private sealed class Entity
    {
        public string Name { get; set; } = "";
        public string EntityType { get; set; } = "";
        public List<string> Observations { get; set; } = [];
    }

    private sealed record Relation(string From, string To, string RelationType);

    private sealed class Graph
    {
        public List<Entity> Entities { get; set; } = [];
        public List<Relation> Relations { get; set; } = [];
    }

    private static readonly JsonSerializerOptions Json = new(Plain) { WriteIndented = true };
    private const string EntityList = """entities:{"type":"array","items":{"type":"object","properties":{"name":{"type":"string"},"entityType":{"type":"string"},"observations":{"type":"array","items":{"type":"string"}}},"required":["name","entityType","observations"]}}""";
    private const string RelationList = """relations:{"type":"array","items":{"type":"object","properties":{"from":{"type":"string"},"to":{"type":"string"},"relationType":{"type":"string"}},"required":["from","to","relationType"]}}""";
    /// <summary>One file at a time: every connection reads and writes the same one.</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly string _file;

    public MemoryMcp(string file)
    {
        _file = file;
        Tool("create_entities", "Create new entities in the knowledge graph.", (a, ct) => ChangeAsync(g =>
        {
            var made = Read(a, "entities").Where(e => g.Entities.All(x => x.Name != e.Name)).ToList();
            g.Entities.AddRange(made);
            return made;
        }, ct), EntityList);
        Tool("create_relations", "Create relations between entities, in active voice.", (a, ct) => ChangeAsync(g =>
        {
            var made = Relations(a).Where(r => !g.Relations.Contains(r)).ToList();
            g.Relations.AddRange(made);
            return made;
        }, ct), RelationList);
        Tool("add_observations", "Add observations to entities that exist.", (a, ct) => ChangeAsync(g => Items(a, "observations").Select(o =>
        {
            var name = Text(o, "entityName");
            var e = g.Entities.Find(x => x.Name == name) ?? throw new InvalidOperationException($"Entity with name {name} not found");
            var added = Texts(o, "contents").Where(c => !e.Observations.Contains(c)).ToList();
            e.Observations.AddRange(added);
            return new { entityName = name, addedObservations = added };
        }).ToList(), ct), """observations:{"type":"array","items":{"type":"object","properties":{"entityName":{"type":"string"},"contents":{"type":"array","items":{"type":"string"}}},"required":["entityName","contents"]}}""");
        Tool("delete_entities", "Delete entities and their relations.", (a, ct) => ChangeAsync(g =>
        {
            var names = Texts(a, "entityNames");
            g.Entities.RemoveAll(e => names.Contains(e.Name));
            g.Relations.RemoveAll(r => names.Contains(r.From) || names.Contains(r.To));
            return "Entities deleted successfully";
        }, ct), "entityNames:strings");
        Tool("delete_observations", "Delete observations of entities.", (a, ct) => ChangeAsync(g =>
        {
            foreach (var d in Items(a, "deletions"))
                g.Entities.Find(e => e.Name == Text(d, "entityName"))?.Observations.RemoveAll(Texts(d, "observations").Contains);
            return "Observations deleted successfully";
        }, ct), """deletions:{"type":"array","items":{"type":"object","properties":{"entityName":{"type":"string"},"observations":{"type":"array","items":{"type":"string"}}},"required":["entityName","observations"]}}""");
        Tool("delete_relations", "Delete relations.", (a, ct) => ChangeAsync(g =>
        {
            var gone = Relations(a).ToList();
            g.Relations.RemoveAll(gone.Contains);
            return "Relations deleted successfully";
        }, ct), RelationList);
        Tool("read_graph", "Read the whole knowledge graph.", (_, ct) => AskAsync(g => g, ct));
        Tool("search_nodes", "Find entities by a word in their name, type or observations.", (a, ct) => AskAsync(g =>
        {
            var q = Text(a, "query");
            bool Has(string s) => s.Contains(q, StringComparison.OrdinalIgnoreCase);
            return Part(g, e => Has(e.Name) || Has(e.EntityType) || e.Observations.Any(Has));
        }, ct), "query:string");
        Tool("open_nodes", "Open entities by their names.", (a, ct) => AskAsync(g => Part(g, e => Texts(a, "names").Contains(e.Name)), ct), "names:strings");
    }

    private static List<Entity> Read(JsonElement a, string key) => Items(a, key).Select(e => new Entity { Name = Text(e, "name"), EntityType = Text(e, "entityType"), Observations = Texts(e, "observations") }).ToList();
    private static IEnumerable<Relation> Relations(JsonElement a) => Items(a, "relations").Select(r => new Relation(Text(r, "from"), Text(r, "to"), Text(r, "relationType")));

    private static Graph Part(Graph g, Func<Entity, bool> wanted)
    {
        var found = g.Entities.Where(wanted).ToList();
        var names = found.Select(e => e.Name).ToHashSet();
        return new Graph { Entities = found, Relations = g.Relations.Where(r => names.Contains(r.From) || names.Contains(r.To)).ToList() };
    }

    private async Task<Graph> LoadAsync(CancellationToken ct) =>
        File.Exists(_file) ? JsonSerializer.Deserialize<Graph>(await File.ReadAllTextAsync(_file, ct), Json) ?? new Graph() : new Graph();

    private async Task<string> AskAsync<T>(Func<Graph, T> ask, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try { return JsonSerializer.Serialize(ask(await LoadAsync(ct)), Json); }
        finally { Gate.Release(); }
    }

    private async Task<string> ChangeAsync<T>(Func<Graph, T> change, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var g = await LoadAsync(ct);
            var said = change(g);
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            await File.WriteAllTextAsync(_file, JsonSerializer.Serialize(g, Json), ct);
            return said is string s ? s : JsonSerializer.Serialize(said, Json);
        }
        finally { Gate.Release(); }
    }
}

/// <summary>Thoughts one after another, which may be revised and may branch, like <c>@modelcontextprotocol/server-sequential-thinking</c>.</summary>
internal sealed class ThinkingMcp : LocalMcpClient
{
    private int _thoughts;
    private readonly ConcurrentDictionary<string, int> _branches = new();

    public ThinkingMcp() => Tool("sequentialthinking",
        "Think about a problem step by step: one thought per call. Say how many thoughts you expect (that may change), mark a thought that revises an earlier one or starts a branch, and go on until nextThoughtNeeded is false.",
        (a, _) =>
        {
            Text(a, "thought");
            var number = (int)(Number(a, "thoughtNumber") ?? throw new ArgumentException("'thoughtNumber' is missing."));
            var total = Math.Max(number, (int)(Number(a, "totalThoughts") ?? number));
            if (TextOr(a, "branchId") is { } branch && Number(a, "branchFromThought") is not null) _branches.AddOrUpdate(branch, 1, (_, n) => n + 1);
            var names = new JsonArray([.. _branches.Keys.Select(k => (JsonNode)k)]);
            return Task.FromResult(new JsonObject
            {
                ["thoughtNumber"] = number, ["totalThoughts"] = total, ["nextThoughtNeeded"] = Flag(a, "nextThoughtNeeded"), ["branches"] = names, ["thoughtHistoryLength"] = Interlocked.Increment(ref _thoughts),
            }.ToJsonString(Plain));
        },
        "thought:string", "nextThoughtNeeded:boolean", "thoughtNumber:integer", "totalThoughts:integer", "isRevision?:boolean", "revisesThought?:integer", "branchFromThought?:integer", "branchId?:string", "needsMoreThoughts?:boolean");
}

/// <summary>Web pages as Markdown, like <c>mcp-server-fetch</c>.</summary>
internal sealed partial class FetchMcp : LocalMcpClient
{
    public FetchMcp(HttpClient http) => Tool("fetch", "Fetch a URL and return it as Markdown. Long pages come in parts: give start_index to read on.", async (a, ct) =>
    {
        if (!Uri.TryCreate(Text(a, "url"), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) throw new ArgumentException("Only absolute http(s) URLs are allowed.");
        using var req = new HttpRequestMessage(HttpMethod.Get, uri);
        req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (compatible; ModelContextProtocol/1.0)");
        using var resp = await http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"Failed to fetch {uri} - status code {(int)resp.StatusCode}");
        var html = (resp.Content.Headers.ContentType?.MediaType ?? "").Contains("html", StringComparison.OrdinalIgnoreCase) || body.AsSpan(0, Math.Min(200, body.Length)).Contains("<html", StringComparison.OrdinalIgnoreCase);
        var text = html && !Flag(a, "raw") ? ToMarkdown(body, uri) : body;
        var (start, max) = ((int)(Number(a, "start_index") ?? 0), Math.Clamp((int)(Number(a, "max_length") ?? 5000), 1, 50_000));
        if (start >= text.Length) return "<error>No more content available.</error>";
        var part = text.Substring(start, Math.Min(max, text.Length - start));
        var more = start + part.Length < text.Length ? $"\n\n<error>Content truncated. Call the fetch tool with a start_index of {start + part.Length} to get more content.</error>" : "";
        return $"Contents of {uri}:\n{part}{more}";
    }, "url:string", "max_length?:integer", "start_index?:integer", "raw?:boolean");

    internal static string ToMarkdown(string html, Uri page)
    {
        var s = Hidden().Replace(html, " ");
        // what is in <pre> keeps its lines and spaces
        var code = new List<string>();
        s = Pre().Replace(s, m => { code.Add("\n```\n" + WebUtility.HtmlDecode(Tags().Replace(m.Groups[1].Value, "")).Trim('\n') + "\n```\n"); return $"\u0001{code.Count - 1}\u0002"; });
        s = Spaces().Replace(s, " ");
        s = Heading().Replace(s, m => "\n\n" + new string('#', m.Groups[1].Value[0] - '0') + " " + Tags().Replace(m.Groups[2].Value, "").Trim() + "\n\n");
        s = Link().Replace(s, m =>
        {
            var text = Tags().Replace(m.Groups[2].Value, "").Trim();
            var to = WebUtility.HtmlDecode(m.Groups[1].Value);
            return text.Length == 0 || to.StartsWith('#') || to.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ? text : $"[{text}]({(Uri.TryCreate(page, to, out var full) ? full.ToString() : to)})";
        });
        s = Bold().Replace(s, "**$2**");
        s = Code().Replace(s, "`$1`");
        s = Item().Replace(s, "\n- ");
        s = Cell().Replace(s, " | ");
        s = Break().Replace(s, "\n");
        s = Block().Replace(s, "\n\n");
        s = WebUtility.HtmlDecode(Tags().Replace(s, ""));
        s = Empty().Replace(Ends().Replace(s, "\n"), "\n\n").Trim();
        return Kept().Replace(s, m => code[int.Parse(m.Groups[1].ValueSpan, CultureInfo.InvariantCulture)]);
    }

    private const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.Singleline;
    [GeneratedRegex(@"<!--.*?-->|<(script|style|noscript|svg|head|template|iframe)\b.*?</\1\s*>", Any)] private static partial Regex Hidden();
    [GeneratedRegex(@"<pre\b[^>]*>(.*?)</pre\s*>", Any)] private static partial Regex Pre();
    [GeneratedRegex(@"<h([1-6])\b[^>]*>(.*?)</h\1\s*>", Any)] private static partial Regex Heading();
    [GeneratedRegex(@"<a\b[^>]*?\bhref\s*=\s*[""']([^""']*)[""'][^>]*>(.*?)</a\s*>", Any)] private static partial Regex Link();
    [GeneratedRegex(@"<(b|strong)\b[^>]*>\s*(.*?)\s*</\1\s*>", Any)] private static partial Regex Bold();
    [GeneratedRegex(@"<code\b[^>]*>(.*?)</code\s*>", Any)] private static partial Regex Code();
    [GeneratedRegex(@"<li\b[^>]*>\s*", Any)] private static partial Regex Item();
    [GeneratedRegex(@"</t[dh]\s*>\s*(?=<t[dh]\b)", Any)] private static partial Regex Cell();
    [GeneratedRegex(@"<br\b[^>]*>|</tr\s*>|</dt\s*>", Any)] private static partial Regex Break();
    [GeneratedRegex(@"</?(p|div|section|article|header|footer|main|nav|aside|ul|ol|dl|table|blockquote|figure|form)\b[^>]*>", Any)] private static partial Regex Block();
    [GeneratedRegex("<[^>]+>")] private static partial Regex Tags();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"[ \t]*\n[ \t]*")] private static partial Regex Ends();
    [GeneratedRegex(@"\n{3,}")] private static partial Regex Empty();
    [GeneratedRegex("\u0001([0-9]+)\u0002")] private static partial Regex Kept();
}

/// <summary>Time in any time zone, like <c>mcp-server-time</c>.</summary>
internal sealed class TimeMcp : LocalMcpClient
{
    public TimeMcp()
    {
        var here = TimeZoneInfo.Local.Id;
        Tool("get_current_time", "The current time in a time zone.", (a, _) =>
        {
            var zone = Zone(Text(a, "timezone"));
            return Task.FromResult(Show(Text(a, "timezone"), TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone), zone).ToJsonString(Plain));
        }, $$"""timezone:{"type":"string","description":"IANA name such as 'Asia/Jakarta' or 'Europe/London'. Use '{{JsonEncodedText.Encode(here)}}' when the user names none."}""");
        Tool("convert_time", "Convert a time of today from one time zone to another.", (a, _) =>
        {
            var (from, to) = (Zone(Text(a, "source_timezone")), Zone(Text(a, "target_timezone")));
            var time = TimeOnly.ParseExact(Text(a, "time"), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None);
            var day = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, from).Date + time.ToTimeSpan();
            var source = new DateTimeOffset(day, from.GetUtcOffset(day));
            var target = TimeZoneInfo.ConvertTime(source, to);
            var hours = (target.Offset - source.Offset).TotalHours;
            return Task.FromResult(new JsonObject
            {
                ["source"] = Show(Text(a, "source_timezone"), source, from), ["target"] = Show(Text(a, "target_timezone"), target, to),
                ["time_difference"] = (hours >= 0 ? "+" : "") + hours.ToString("0.0#", CultureInfo.InvariantCulture) + "h",
            }.ToJsonString(Plain));
        }, "source_timezone:string", """time:{"type":"string","description":"24-hour time, HH:MM"}""", "target_timezone:string");
    }

    private static TimeZoneInfo Zone(string name) => TimeZoneInfo.TryFindSystemTimeZoneById(name, out var z) ? z : throw new ArgumentException("Invalid timezone: " + name);

    private static JsonObject Show(string name, DateTimeOffset t, TimeZoneInfo zone) => new()
    {
        ["timezone"] = name, ["datetime"] = t.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture), ["day_of_week"] = t.DayOfWeek.ToString(), ["is_dst"] = zone.IsDaylightSavingTime(t),
    };
}

/// <summary>A few small tools to try MCP with, like <c>@modelcontextprotocol/server-everything</c>.</summary>
internal sealed class EverythingMcp : LocalMcpClient
{
    public EverythingMcp()
    {
        Tool("echo", "Echoes back the input.", (a, _) => Task.FromResult("Echo: " + Text(a, "message")), "message:string");
        Tool("get-sum", "Returns the sum of two numbers.", (a, _) =>
        {
            var (x, y) = (Number(a, "a") ?? throw new ArgumentException("'a' is missing."), Number(a, "b") ?? throw new ArgumentException("'b' is missing."));
            return Task.FromResult(FormattableString.Invariant($"The sum of {x} and {y} is {x + y}."));
        }, "a:number", "b:number");
        Tool("trigger-long-running-operation", "Waits, to try out a tool that takes long.", async (a, ct) =>
        {
            var seconds = Math.Clamp(Number(a, "duration") ?? 10, 0, 120);
            await Task.Delay(TimeSpan.FromSeconds(seconds), ct);
            return FormattableString.Invariant($"Long running operation completed. Duration: {seconds} seconds.");
        }, "duration?:number");
    }
}
