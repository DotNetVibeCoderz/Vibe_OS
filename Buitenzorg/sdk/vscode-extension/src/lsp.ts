// Completion, signature help and hover from `bz lsp` (sdk/bz/Lsp.cs): the
// calls a Buitenzorg script or app can make -- rect(), Ui.Button(), aistart()
// -- with the same engine Buitenzorg Studio uses on the device.
//
// A small client for the part of the Language Server Protocol those three
// need, so the extension has no dependencies at run time.

import * as vscode from "vscode";
import * as cp from "child_process";

const LANGUAGES = ["javascript", "typescript", "python", "csharp"];

type Json = any; // eslint-disable-line @typescript-eslint/no-explicit-any

/** JSON-RPC over the stdio of a child process. */
export class LspConnection {
  private child: cp.ChildProcessWithoutNullStreams;
  private buffer: Buffer = Buffer.alloc(0);
  private nextId = 1;
  private waiting = new Map<number, (result: Json) => void>();
  alive = true;

  constructor(command: string, args: string[], cwd: string, private onEnd: (why: string) => void) {
    this.child = cp.spawn(command, args, { cwd });
    this.child.stdout.on("data", (d: Buffer) => this.receive(d));
    this.child.on("error", (e) => this.end(e.message));
    this.child.on("close", (code) => this.end(`exit ${code}`));
    this.child.stdin.on("error", () => undefined); // reported by "close"
  }

  private end(why: string): void {
    if (!this.alive) return;
    this.alive = false;
    for (const resolve of this.waiting.values()) resolve(null);
    this.waiting.clear();
    this.onEnd(why);
  }

  private receive(data: Buffer): void {
    this.buffer = Buffer.concat([this.buffer, data]);
    for (;;) {
      const head = this.buffer.indexOf("\r\n\r\n");
      if (head < 0) return;
      const length = Number(/Content-Length: *(\d+)/i.exec(this.buffer.toString("ascii", 0, head))?.[1] ?? 0);
      if (this.buffer.length < head + 4 + length) return;
      const body = this.buffer.toString("utf8", head + 4, head + 4 + length);
      this.buffer = this.buffer.subarray(head + 4 + length);
      const message = JSON.parse(body);
      const resolve = this.waiting.get(message.id);
      if (resolve) {
        this.waiting.delete(message.id);
        resolve(message.result ?? null);
      }
    }
  }

  private send(message: Json): void {
    if (!this.alive) return;
    const body = Buffer.from(JSON.stringify({ jsonrpc: "2.0", ...message }), "utf8");
    this.child.stdin.write(`Content-Length: ${body.length}\r\n\r\n`);
    this.child.stdin.write(body);
  }

  notify(method: string, params: Json): void {
    this.send({ method, params });
  }

  request(method: string, params: Json): Promise<Json> {
    if (!this.alive) return Promise.resolve(null);
    const id = this.nextId++;
    return new Promise((resolve) => {
      this.waiting.set(id, resolve);
      this.send({ id, method, params });
    });
  }

  async stop(): Promise<void> {
    if (!this.alive) return;
    await this.request("shutdown", {});
    this.notify("exit", {});
  }
}

const KINDS: { [lsp: number]: vscode.CompletionItemKind } = {
  2: vscode.CompletionItemKind.Method,
  3: vscode.CompletionItemKind.Function,
  6: vscode.CompletionItemKind.Variable,
  7: vscode.CompletionItemKind.Class,
  10: vscode.CompletionItemKind.Property,
};

/** Starts `bz lsp` with the first document it can help with. */
export class Completions implements vscode.Disposable {
  private connection: LspConnection | undefined;
  private disposables: vscode.Disposable[] = [];
  private failed = false;

  constructor(private bz: () => { command: string; args: string[] }, private cwd: () => string, private out: vscode.OutputChannel) {
    const selector = LANGUAGES.map((language) => ({ scheme: "file", language }));
    this.disposables.push(
      vscode.workspace.onDidOpenTextDocument((d) => this.open(d)),
      vscode.workspace.onDidCloseTextDocument((d) => this.connection?.notify("textDocument/didClose", { textDocument: { uri: d.uri.toString() } })),
      vscode.workspace.onDidChangeTextDocument((e) => {
        if (this.ours(e.document) && e.contentChanges.length > 0)
          this.connection?.notify("textDocument/didChange", {
            textDocument: { uri: e.document.uri.toString(), version: e.document.version },
            contentChanges: [{ text: e.document.getText() }],
          });
      }),
      vscode.workspace.onDidChangeConfiguration((e) => {
        if (e.affectsConfiguration("buitenzorg.completion")) void this.restart();
      }),
      vscode.languages.registerCompletionItemProvider(
        selector,
        { provideCompletionItems: (d, p, _t, c) => this.complete(d, p, c) },
        "."
      ),
      vscode.languages.registerSignatureHelpProvider(selector, { provideSignatureHelp: (d, p) => this.signature(d, p) }, "(", ","),
      vscode.languages.registerHoverProvider(selector, { provideHover: (d, p) => this.hover(d, p) })
    );
    this.start();
  }

  private mode(): string {
    return vscode.workspace.getConfiguration("buitenzorg").get<string>("completion") ?? "auto";
  }

  private ours(d: vscode.TextDocument): boolean {
    return d.uri.scheme === "file" && LANGUAGES.includes(d.languageId);
  }

  private start(): void {
    if (this.connection?.alive || this.failed || this.mode() === "off") return;
    const documents = vscode.workspace.textDocuments.filter((d) => this.ours(d));
    if (documents.length === 0) return;
    const bz = this.bz();
    const connection = new LspConnection(bz.command, bz.args, this.cwd(), (why) => {
      if (this.connection !== connection) return;
      // bz is not built, or an older one: say so once and leave the editor alone
      this.failed = true;
      this.out.appendLine(`completion: '${bz.command} ${bz.args.join(" ")}' ended (${why}). Build it with: dotnet build sdk/bz`);
    });
    this.connection = connection;
    // VS Code's own support lists what a script declares itself
    connection.request("initialize", {
      processId: process.pid,
      rootUri: null,
      capabilities: {},
      initializationOptions: { mode: this.mode(), apiOnly: ["js", "ts"] },
    });
    connection.notify("initialized", {});
    for (const d of documents) this.open(d);
  }

  private async restart(): Promise<void> {
    const old = this.connection;
    this.connection = undefined;
    this.failed = false;
    await old?.stop();
    this.start();
  }

  private open(d: vscode.TextDocument): void {
    if (!this.ours(d)) return;
    if (!this.connection?.alive) {
      this.start(); // opens every document, this one too
      return;
    }
    this.connection.notify("textDocument/didOpen", {
      textDocument: { uri: d.uri.toString(), languageId: d.languageId, version: d.version, text: d.getText() },
    });
  }

  private ask(method: string, d: vscode.TextDocument, p: vscode.Position, more: Json = {}): Promise<Json> {
    if (!this.connection?.alive) return Promise.resolve(null);
    return this.connection.request(method, { textDocument: { uri: d.uri.toString() }, position: { line: p.line, character: p.character }, ...more });
  }

  private async complete(d: vscode.TextDocument, p: vscode.Position, c: vscode.CompletionContext): Promise<vscode.CompletionList | undefined> {
    const asked = c.triggerKind === vscode.CompletionTriggerKind.Invoke && d.getWordRangeAtPosition(p) === undefined;
    const r = await this.ask("textDocument/completion", d, p, { context: { triggerKind: asked ? 1 : 2 } });
    if (!r) return undefined;
    const items = r.items.map((i: Json) => {
      const item = new vscode.CompletionItem(
        { label: i.label, detail: i.labelDetails?.detail, description: "Buitenzorg" },
        KINDS[i.kind] ?? vscode.CompletionItemKind.Text
      );
      item.detail = i.detail;
      item.sortText = i.sortText;
      item.insertText = i.insertText;
      item.command = i.command ?? undefined;
      return item;
    });
    return new vscode.CompletionList(items, r.isIncomplete);
  }

  private async signature(d: vscode.TextDocument, p: vscode.Position): Promise<vscode.SignatureHelp | undefined> {
    const r = await this.ask("textDocument/signatureHelp", d, p);
    if (!r) return undefined;
    const help = new vscode.SignatureHelp();
    help.signatures = r.signatures.map((s: Json) => {
      const signature = new vscode.SignatureInformation(s.label, s.documentation);
      signature.parameters = s.parameters.map((q: Json) => new vscode.ParameterInformation(q.label));
      return signature;
    });
    help.activeSignature = r.activeSignature;
    help.activeParameter = r.activeParameter;
    return help;
  }

  private async hover(d: vscode.TextDocument, p: vscode.Position): Promise<vscode.Hover | undefined> {
    const r = await this.ask("textDocument/hover", d, p);
    if (!r) return undefined;
    const { start, end } = r.range;
    return new vscode.Hover(new vscode.MarkdownString(r.contents.value), new vscode.Range(start.line, start.character, end.line, end.character));
  }

  dispose(): void {
    for (const d of this.disposables) d.dispose();
    void this.connection?.stop();
  }
}
