// The extension's completion, signature help and hover against the real
// `bz lsp`, with a stand-in for the `vscode` module.
//   npm run compile && dotnet build ../bz && npm test
const Module = require("module");
const path = require("path");
const fs = require("fs");
const os = require("os");
const assert = require("assert");

class Position { constructor(line, character) { this.line = line; this.character = character; } }
class Range { constructor(a, b, c, d) { this.start = new Position(a, b); this.end = new Position(c, d); } }
const providers = {};
const events = {};
const on = (name) => (f) => { events[name] = f; return { dispose() {} }; };
const register = (name) => (_selector, provider) => { providers[name] = provider; return { dispose() {} }; };
const settings = { completion: "auto" };
const vscode = {
  Position, Range,
  CompletionItemKind: { Text: 0, Method: 1, Function: 2, Variable: 5, Class: 6, Property: 9 },
  CompletionTriggerKind: { Invoke: 0, TriggerCharacter: 1 },
  CompletionItem: class { constructor(label, kind) { this.label = label; this.kind = kind; } },
  CompletionList: class { constructor(items, isIncomplete) { this.items = items; this.isIncomplete = isIncomplete; } },
  SignatureHelp: class {}, SignatureInformation: class { constructor(l, d) { this.label = l; this.documentation = d; } },
  ParameterInformation: class { constructor(l) { this.label = l; } },
  MarkdownString: class { constructor(v) { this.value = v; } },
  Hover: class { constructor(c, r) { this.contents = c; this.range = r; } },
  workspace: {
    textDocuments: [],
    onDidOpenTextDocument: on("open"), onDidCloseTextDocument: on("close"),
    onDidChangeTextDocument: on("change"), onDidChangeConfiguration: on("settings"),
    getConfiguration: () => ({ get: (k) => settings[k] }),
  },
  languages: {
    registerCompletionItemProvider: register("complete"), registerSignatureHelpProvider: register("signature"), registerHoverProvider: register("hover"),
  },
};
const load = Module._load;
Module._load = (name, ...rest) => (name === "vscode" ? vscode : load(name, ...rest));
const { Completions } = require("../out/lsp.js");

const bz = ["Release", "Debug"]
  .map((c) => path.join(__dirname, "..", "..", "bz", "bin", c, "net10.0", "bz.dll"))
  .filter((f) => fs.existsSync(f))
  .sort((a, b) => fs.statSync(b).mtimeMs - fs.statSync(a).mtimeMs)[0];
const dir = fs.mkdtempSync(path.join(os.tmpdir(), "bz-ext-"));
fs.writeFileSync(path.join(dir, "app.manifest"), "{}");

function documentOf(name, languageId, text) {
  const file = path.join(dir, name);
  return {
    uri: { scheme: "file", toString: () => require("url").pathToFileURL(file).href },
    languageId, version: 1, text,
    getText() { return this.text; },
    getWordRangeAtPosition(p) { return /\w/.test(this.text.split("\n")[p.line][p.character - 1] ?? "") ? {} : undefined; },
  };
}
const typed = { triggerKind: vscode.CompletionTriggerKind.Invoke };
let checks = 0;
function that(ok, what) { checks++; assert(ok, what); }

(async () => {
  const lines = [];
  const js = documentOf("main.js", "javascript", "let lebar = 3;\nrec");
  const make = (command, args) => new Completions(() => ({ command, args }), () => dir, { appendLine: (l) => lines.push(l) });
  let c = make("dotnet", [bz, "lsp"]);
  that(Object.keys(providers).length === 3, "three providers");
  events.open(js); // starts the server; the document is not in the list yet
  vscode.workspace.textDocuments.push(js);
  events.open(js);
  let list = await providers.complete.provideCompletionItems(js, new Position(1, 3), null, typed);
  that(list.items[0].label.label === "rect" && list.items[0].insertText === "rect(" && list.items[0].kind === 2, "rec -> rect(");
  that(!list.items.some((i) => i.label.label === "lebar"), "the document's own names come from VS Code");
  js.text = 'text(10, 20, "Halo", ';
  events.change({ document: js, contentChanges: [{}] });
  const s = await providers.signature.provideSignatureHelp(js, new Position(0, js.text.length));
  that(s.signatures[0].label.startsWith("text(x, y, s, color") && s.activeParameter === 3, "signature of text, fourth argument");
  const h = await providers.hover.provideHover(js, new Position(0, 2));
  that(h.contents.value.includes("text(x, y, s, color, style)") && h.range.end.character === 4, "hover");
  const csx = documentOf("a.csx", "csharp", "Ui.");
  events.open(csx);
  list = await providers.complete.provideCompletionItems(csx, new Position(0, 3), null, { triggerKind: 1 });
  that(list.items.some((i) => i.label.label === "Window"), "Ui. in a C# script");
  settings.completion = "off";
  events.settings({ affectsConfiguration: () => true });
  await new Promise((r) => setTimeout(r, 1500));
  that((await providers.complete.provideCompletionItems(csx, new Position(0, 3), null, typed)) === undefined, "off");
  c.dispose();
  settings.completion = "auto";
  c = make("bz-that-is-not-there", ["lsp"]);
  await new Promise((r) => setTimeout(r, 1000));
  that((await providers.complete.provideCompletionItems(csx, new Position(0, 3), null, typed)) === undefined && lines.length === 1, "a missing bz is said once and harms nothing");
  c.dispose();
  fs.rmSync(dir, { recursive: true });
  console.log(`vscode extension: ${checks} checks, 0 failed`);
})().catch((e) => { console.error("FAIL " + e.message); process.exit(1); });
