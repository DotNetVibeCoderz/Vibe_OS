// `bz lsp` -- a language server (LSP 3.17 on stdin/stdout) for what runs on
// Buitenzorg: UI scripts (.js .ts .py .csx), C# apps, and shell scripts.
//
//   bz lsp              what an editor starts (the VS Code extension does)
//   bz lsp --selftest   a session with every request, checked
//
// It answers completion, signature help and hover with the engine Buitenzorg
// Studio uses on the device (MStudio/Completion.cs + Api.cs, compiled in), so
// an editor on a PC knows the same calls: `rect(`, `Ui.Button(`, `aistart(`.
//
// Which files it answers for ("mode" in initializationOptions):
//   auto    files below a folder with an app.manifest or a BUILD.TXT, and every
//           .csx; a .cs only where no .csproj is above it (there the editor's
//           own C# support knows more)
//   always  every file it is asked about
//   off     none
// "apiOnly" (languages): leave out what the document itself declares, for
// editors whose own support lists that already.

using System.Text;
using System.Text.Json.Nodes;
using MStudio;

sealed class LspServer(Stream input, Stream output)
{
    readonly Dictionary<string, (string Lang, List<string> Lines)> _docs = [];
    string _mode = "auto";
    HashSet<string> _apiOnly = [];
    bool _shutdown;

    /// <summary>Serves until `exit`; 0 after an orderly shutdown.</summary>
    public int Run()
    {
        while (Read() is JsonObject message)
        {
            string method = (string?)message["method"] ?? "";
            if (method == "exit") break;
            var id = message["id"];
            var args = message["params"] as JsonObject ?? [];
            JsonNode? result;
            try { result = Handle(method, args, out bool known); if (!known) { if (id != null) Error(id, -32601, "not supported: " + method); continue; } }
            catch (Exception e) when (e is not IOException) { if (id != null) Error(id, -32603, e.Message); continue; }
            if (id != null) Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["result"] = result });
        }
        return _shutdown ? 0 : 1;
    }

    JsonNode? Handle(string method, JsonObject a, out bool known)
    {
        known = true;
        switch (method)
        {
            case "initialize":
                var options = a["initializationOptions"] as JsonObject;
                _mode = (string?)options?["mode"] ?? "auto";
                _apiOnly = [.. (options?["apiOnly"] as JsonArray ?? []).Select(n => (string?)n ?? "")];
                return new JsonObject
                {
                    ["serverInfo"] = new JsonObject { ["name"] = "bz lsp" },
                    ["capabilities"] = new JsonObject
                    {
                        ["textDocumentSync"] = 1, // the whole text on every change
                        ["completionProvider"] = new JsonObject { ["triggerCharacters"] = new JsonArray(".") },
                        ["signatureHelpProvider"] = new JsonObject { ["triggerCharacters"] = new JsonArray("(", ",") },
                        ["hoverProvider"] = true,
                    },
                };
            case "initialized": case "$/cancelRequest": case "$/setTrace": case "textDocument/didSave":
                return null;
            case "shutdown": _shutdown = true; return null;
            case "textDocument/didOpen":
            {
                var d = (JsonObject)a["textDocument"]!;
                string uri = (string)d["uri"]!;
                _docs[uri] = (LanguageOf(uri, (string?)d["languageId"] ?? ""), Split((string)d["text"]!));
                return null;
            }
            case "textDocument/didChange":
            {
                string uri = Uri(a);
                string text = (string)((JsonArray)a["contentChanges"]!)[^1]!["text"]!;
                _docs[uri] = (_docs.TryGetValue(uri, out var old) ? old.Lang : LanguageOf(uri, ""), Split(text));
                return null;
            }
            case "textDocument/didClose": _docs.Remove(Uri(a)); return null;
            case "textDocument/completion": return Complete(a);
            case "textDocument/signatureHelp": return Signature(a);
            case "textDocument/hover": return Hover(a);
        }
        known = false;
        return null;
    }

    static string Uri(JsonObject a) => (string)a["textDocument"]!["uri"]!;
    static List<string> Split(string text) => [.. text.Replace("\r\n", "\n").Split('\n')];

    /// <summary>The engine's name of a document's language; "" = none of ours.</summary>
    static string LanguageOf(string uri, string id) => Path.GetExtension(uri).ToLowerInvariant() switch
    {
        ".js" or ".mjs" => "js",
        ".ts" => "ts",
        ".py" => "py",
        ".csx" => "csx",
        ".cs" => "cs",
        _ => id switch { "javascript" => "js", "typescript" => "ts", "python" => "py", "csharp" => "cs", _ => "" },
    };

    /// <summary>The document and the caret, if this server answers for it.</summary>
    bool At(JsonObject a, out string lang, out List<string> lines, out int line, out int col)
    {
        line = (int)a["position"]!["line"]!; col = (int)a["position"]!["character"]!;
        string uri = Uri(a);
        (lang, lines) = _docs.TryGetValue(uri, out var d) ? d : ("", []);
        return lang.Length > 0 && line < lines.Count && Applies(uri, lang);
    }

    bool Applies(string uri, string lang)
    {
        if (_mode == "always") return true;
        if (_mode == "off") return false;
        if (lang == "csx") return true;
        if (!System.Uri.TryCreate(uri, UriKind.Absolute, out var u) || !u.IsFile) return false;
        for (var dir = new FileInfo(u.LocalPath).Directory; dir != null; dir = dir.Parent)
        {
            if (!dir.Exists) continue;
            if (lang == "cs" && dir.EnumerateFiles("*.csproj").Any()) return false;
            if (File.Exists(Path.Combine(dir.FullName, "app.manifest")) || File.Exists(Path.Combine(dir.FullName, "BUILD.TXT"))) return true;
        }
        return false;
    }

    // ---- requests ----------------------------------------------------------------------

    JsonNode? Complete(JsonObject a)
    {
        if (!At(a, out string lang, out var lines, out int line, out int col)) return null;
        bool asked = (int?)a["context"]?["triggerKind"] == 1;
        // typed "." or a letter, or asked for (Ctrl+Space)
        var r = Completion.At(lang, lines, line, col, asked && !Completion.InStringOrComment(lang, lines, line, col));
        var items = new JsonArray();
        bool apiOnly = _apiOnly.Contains(lang);
        foreach (var it in r.Items)
        {
            // an editor lists keywords and the document's words by itself
            if (it.Kind is ItemKind.Keyword or ItemKind.Word || apiOnly && it.Rank == 0) continue;
            items.Add(new JsonObject
            {
                ["label"] = it.Label,
                ["labelDetails"] = it.Callable ? new JsonObject { ["detail"] = it.Params } : null,
                ["kind"] = it.Kind switch { ItemKind.Function => 3, ItemKind.Method => 2, ItemKind.Property => 10, ItemKind.Type => 7, _ => 6 },
                ["detail"] = it.Detail,
                ["sortText"] = items.Count.ToString("d3"),
                ["filterText"] = it.Label,
                ["insertText"] = it.InsertText,
                ["command"] = it.InsertText.EndsWith('(')
                    ? new JsonObject { ["title"] = "signature", ["command"] = "editor.action.triggerParameterHints" } : null,
            });
        }
        return new JsonObject { ["isIncomplete"] = true, ["items"] = items }; // ranked for this prefix: ask again as it grows
    }

    JsonNode? Signature(JsonObject a)
    {
        if (!At(a, out string lang, out var lines, out int line, out int col)) return null;
        var s = Completion.Signature(lang, lines, line, col);
        if (s == null) return null;
        // where an argument stands: the caret's, whichever overload is shown
        int argument = s.Active;
        var list = new JsonArray();
        for (int i = 0; i < s.Count; i++)
        {
            string label = s.Name + "(" + string.Join(", ", s.Overloads[i]) + ")";
            var parameters = new JsonArray();
            int at = s.Name.Length + 1;
            foreach (string p in s.Overloads[i]) { parameters.Add(new JsonObject { ["label"] = new JsonArray(at, at + p.Length) }); at += p.Length + 2; }
            list.Add(new JsonObject { ["label"] = label, ["documentation"] = Text(s.Details[i]), ["parameters"] = parameters });
        }
        return new JsonObject { ["signatures"] = list, ["activeSignature"] = s.Index, ["activeParameter"] = argument };
    }

    JsonNode? Hover(JsonObject a)
    {
        if (!At(a, out string lang, out var lines, out int line, out int col)) return null;
        string text = lines[line];
        static bool Word(char c) => char.IsLetterOrDigit(c) || c == '_';
        int start = Math.Min(col, text.Length), end = start;
        while (start > 0 && Word(text[start - 1])) start--;
        while (end < text.Length && Word(text[end])) end++;
        if (start == end || Completion.InStringOrComment(lang, lines, line, start)) return null;
        string word = text[start..end];
        var it = Completion.At(lang, lines, line, end, true).Items.Find(i => i.Label == word && i.Kind is not (ItemKind.Keyword or ItemKind.Word));
        if (it == null || _apiOnly.Contains(lang) && it.Rank == 0) return null;
        var signatures = new[] { it }.Concat(it.Overloads).Where(i => i.Callable).Select(i => i.Signature + (i.Returns.Length > 0 && i.Returns != "void" ? ": " + i.Returns : ""));
        string head = it.Callable ? string.Join("\n", signatures) : it.Label + (it.Returns.Length > 0 ? ": " + it.Returns : "");
        string about = Text(it.Detail);
        return new JsonObject
        {
            ["contents"] = new JsonObject { ["kind"] = "markdown", ["value"] = "```" + (lang == "csx" ? "cs" : lang) + "\n" + head + "\n```" + (about.Length > 0 ? "\n" + about : "") },
            ["range"] = new JsonObject
            {
                ["start"] = new JsonObject { ["line"] = line, ["character"] = start },
                ["end"] = new JsonObject { ["line"] = line, ["character"] = end },
            },
        };
    }

    /// <summary>What a detail says after its signature ("name(x)  -- text  (+1 overload)").</summary>
    static string Text(string detail)
    {
        int at = detail.IndexOf("  -- ", StringComparison.Ordinal);
        string text = at < 0 ? detail : detail[(at + 5)..];
        int more = text.LastIndexOf("  (+", StringComparison.Ordinal);
        return more < 0 ? text : text[..more];
    }

    // ---- framing ------------------------------------------------------------------------

    JsonNode? Read()
    {
        int length = -1;
        for (string line; (line = ReadHeader()) != ""; )
        {
            if (line == "\0") return null; // the editor is gone
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line[15..].Trim());
        }
        if (length < 0) return null;
        var body = new byte[length];
        input.ReadExactly(body);
        return JsonNode.Parse(body);
    }

    string ReadHeader()
    {
        var s = new StringBuilder();
        for (int b; (b = input.ReadByte()) != '\n'; )
        {
            if (b < 0) return "\0";
            if (b != '\r') s.Append((char)b);
        }
        return s.ToString();
    }

    void Error(JsonNode id, int code, string message) =>
        Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["error"] = new JsonObject { ["code"] = code, ["message"] = message } });

    void Send(JsonObject message)
    {
        byte[] body = Encoding.UTF8.GetBytes(message.ToJsonString());
        output.Write(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"));
        output.Write(body);
        output.Flush();
    }
}

static class LspCli
{
    public static int Run(string[] rest)
    {
        if (rest is ["--selftest"]) return SelfTest();
        if (rest.Length > 0) { Console.Error.WriteLine("usage: bz lsp [--selftest]"); return 2; }
        return new LspServer(Console.OpenStandardInput(), Console.OpenStandardOutput()).Run();
    }

    /// <summary>A session as an editor has it, over pipes.</summary>
    static int SelfTest()
    {
        int checks = 0, failed = 0;
        void That(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }
        string dir = Path.Combine(Path.GetTempPath(), "bz-lsp-" + Guid.NewGuid().ToString("n"));
        string app = Path.Combine(dir, "app", "src"), plain = Path.Combine(dir, "plain"), proj = Path.Combine(dir, "app", "proj");
        foreach (string d in new[] { app, plain, proj }) Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(dir, "app", "app.manifest"), "{}");
        File.WriteAllText(Path.Combine(proj, "X.csproj"), "<Project/>");
        try
        {
            var c = new Client("auto", "js");
            var caps = c.Init["capabilities"]!;
            That((bool)caps["hoverProvider"]! && (string)caps["completionProvider"]!["triggerCharacters"]![0]! == ".", "capabilities");

            string js = c.Open(Path.Combine(app, "main.js"), "javascript", "window(\"Kebun\", 320, 200);\nfunction gambar(x) { }\nrec");
            var items = c.Complete(js, 2, 3);
            That(items.Count > 0 && (string)items[0]!["label"]! == "rect" && (string)items[0]!["insertText"]! == "rect(", "rec -> rect(");
            That(((string)items[0]!["detail"]!).Contains("persegi"), "a completion says what the call does");
            c.Change(js, "window(\"Kebun\", 320, 200);\nfunction gambar(x) { }\ngam");
            That(c.Complete(js, 2, 3).Count == 0, "apiOnly: what the document declares is the editor's");
            c.Change(js, "rect(1, 2, ");
            var sig = c.Ask("textDocument/signatureHelp", js, 0, 11)!;
            That((string)sig["signatures"]![0]!["label"]! == "rect(x, y, w, h, color, radius)" && (int)sig["activeParameter"]! == 2, "signature of rect, third argument");
            var range = sig["signatures"]![0]!["parameters"]![2]!["label"]!;
            That(((string)sig["signatures"]![0]!["label"]!)[(int)range[0]!..(int)range[1]!] == "w", "the parameter's place in the label");
            var hover = c.Ask("textDocument/hover", js, 0, 2)!;
            That(((string)hover["contents"]!["value"]!).Contains("rect(x, y, w, h, color, radius)") && (int)hover["range"]!["end"]!["character"]! == 4, "hover on rect");
            c.Change(js, "// rect\nlet s = \"rect\";");
            That(c.Ask("textDocument/hover", js, 0, 4) == null && c.Ask("textDocument/hover", js, 1, 10) == null, "no hover in comments and strings");

            string cs = c.Open(Path.Combine(app, "app.cs"), "csharp", "var xs = new List<int>();\nxs.");
            items = c.Complete(cs, 1, 3);
            That(items.Any(i => (string)i!["label"]! == "Add") && !items.Any(i => (string)i!["label"]! == "WriteLine"), "C#: members of the variable's type");
            string csx = c.Open(Path.Combine(plain, "coba.csx"), "csharp", "Ui.But");
            That(c.Complete(csx, 0, 6) is [var button, ..] && (string)button!["label"]! == "Button", "C# script: Ui.Button, wherever it is");
            string py = c.Open(Path.Combine(app, "a.py"), "python", "def tanam(jenis):\n    pass\ntan");
            That(c.Complete(py, 2, 3) is [var def, ..] && (string)def!["label"]! == "tanam", "Python: the document's own function");

            string other = c.Open(Path.Combine(plain, "web.js"), "javascript", "rec");
            That(c.Complete(other, 0, 3).Count == 0, "a script that is not for Buitenzorg gets nothing");
            string own = c.Open(Path.Combine(proj, "a.cs"), "csharp", "Console.Wri");
            That(c.Complete(own, 0, 11).Count == 0, "a C# project is left to the editor's C# support");
            That((int)c.Raw("workspace/symbol", [])["error"]!["code"]! == -32601, "an unknown request is refused, not ignored");
            c.Close(js);
            That(c.Complete(js, 0, 3).Count == 0, "a closed document");
            That(c.Quit() == 0, "shutdown and exit");

            var all = new Client("always");
            other = all.Open(Path.Combine(plain, "web.js"), "javascript", "rec");
            That(all.Complete(other, 0, 3).Count > 0, "mode always");
            all.Quit();
        }
        finally { Directory.Delete(dir, true); }
        Console.WriteLine($"bz lsp: {checks} checks, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    sealed class Client
    {
        readonly System.IO.Pipes.AnonymousPipeServerStream _to = new(System.IO.Pipes.PipeDirection.Out), _from = new(System.IO.Pipes.PipeDirection.In);
        readonly Task<int> _server;
        int _id;
        public readonly JsonNode Init;

        public Client(string mode, params string[] apiOnly)
        {
            var input = new System.IO.Pipes.AnonymousPipeClientStream(System.IO.Pipes.PipeDirection.In, _to.ClientSafePipeHandle);
            var output = new System.IO.Pipes.AnonymousPipeClientStream(System.IO.Pipes.PipeDirection.Out, _from.ClientSafePipeHandle);
            _server = Task.Run(() => new LspServer(input, output).Run());
            Init = Raw("initialize", new JsonObject
            {
                ["initializationOptions"] = new JsonObject { ["mode"] = mode, ["apiOnly"] = new JsonArray([.. apiOnly.Select(l => (JsonNode)l)]) },
            })["result"]!;
            Notify("initialized", []);
        }

        void Write(JsonObject message)
        {
            byte[] body = Encoding.UTF8.GetBytes(message.ToJsonString());
            _to.Write(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"));
            _to.Write(body);
        }

        void Notify(string method, JsonObject args) => Write(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method, ["params"] = args });

        public JsonNode Raw(string method, JsonObject args)
        {
            Write(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = ++_id, ["method"] = method, ["params"] = args });
            int length = 0;
            for (string? line; (line = Line()) != ""; ) length = int.Parse(line[15..]);
            var body = new byte[length];
            _from.ReadExactly(body);
            return JsonNode.Parse(body)!;
        }

        string Line()
        {
            var s = new StringBuilder();
            for (int b; (b = _from.ReadByte()) != '\n'; ) if (b < 0) throw new IOException("the server ended"); else if (b != '\r') s.Append((char)b);
            return s.ToString();
        }

        public string Open(string path, string language, string text)
        {
            string uri = new Uri(path).AbsoluteUri;
            Notify("textDocument/didOpen", new JsonObject { ["textDocument"] = new JsonObject { ["uri"] = uri, ["languageId"] = language, ["version"] = 1, ["text"] = text } });
            return uri;
        }

        public void Change(string uri, string text) => Notify("textDocument/didChange", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri, ["version"] = 2 },
            ["contentChanges"] = new JsonArray(new JsonObject { ["text"] = text }),
        });

        public void Close(string uri) => Notify("textDocument/didClose", new JsonObject { ["textDocument"] = new JsonObject { ["uri"] = uri } });

        public JsonNode? Ask(string method, string uri, int line, int character) => Raw(method, new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = uri },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character },
        })["result"];

        public JsonArray Complete(string uri, int line, int character) => Ask("textDocument/completion", uri, line, character)?["items"] as JsonArray ?? [];

        public int Quit()
        {
            Raw("shutdown", []);
            Notify("exit", []);
            return _server.Result;
        }
    }
}
