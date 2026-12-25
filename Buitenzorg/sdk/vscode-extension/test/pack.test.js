// "Make Installer", "Install Package on Device", "Uninstall": the commands of the
// extension against the real `bz`, with a stand-in for the `vscode` module.
const Module = require("module");
const path = require("path");
const fs = require("fs");
const os = require("os");
const assert = require("assert");

const root = path.resolve(__dirname, "..", "..", "..");
const commands = {}, output = [], infos = [], errors = [], ran = [];
let choice, typed;
const nothing = { dispose() {} };
const vscode = {
  Uri: { file: (p) => ({ fsPath: p }) },
  ProgressLocation: { Notification: 15 },
  DebugAdapterExecutable: class {},
  commands: {
    registerCommand: (name, f) => { commands[name] = f; return nothing; },
    executeCommand: (name, ...a) => ran.push([name, ...a]),
  },
  debug: { registerDebugAdapterDescriptorFactory: () => nothing, registerDebugConfigurationProvider: () => nothing },
  window: {
    activeTextEditor: undefined,
    createOutputChannel: () => ({ show() {}, append: (s) => output.push(s), appendLine: (s) => output.push(s + "\n"), dispose() {} }),
    showInformationMessage: async (m) => { infos.push(m); return choice; },
    showErrorMessage: async (m) => { errors.push(m); },
    showInputBox: async () => typed,
    withProgress: (_o, f) => f(),
  },
  workspace: { workspaceFolders: [{ uri: { fsPath: root } }], saveAll: async () => true, getConfiguration: () => ({ get: () => "" }), textDocuments: [] },
};
const lsp = { Completions: class { dispose() {} } };
const load = Module._load;
Module._load = (name, ...rest) => (name === "vscode" ? vscode : name === "./lsp" ? lsp : load(name, ...rest));
const extension = require("../out/extension.js");

(async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), "bz pack-")); // a space in the path
  try {
    extension.activate({ subscriptions: [] });
    const project = path.join(dir, "halo");
    fs.mkdirSync(path.join(project, "data"), { recursive: true });
    fs.writeFileSync(path.join(project, "app.manifest"), JSON.stringify({ id: "com.example.halo-dunia", name: "Halo", type: "console", language: "javascript", version: "1.2.0" }));
    fs.writeFileSync(path.join(project, "main.js"), 'console.log("halo");\n');
    fs.writeFileSync(path.join(project, "data", "isi.txt"), "isi\n");

    assert.strictEqual(extension.projectOf(path.join(project, "data", "isi.txt"), dir), project, "the project above a file in a sub-folder");
    assert.strictEqual(extension.projectOf(dir, dir), undefined, "a folder without an app.manifest is no project");

    choice = "Show in Folder";
    await commands["buitenzorg.pack"]({ fsPath: path.join(project, "main.js") });
    const made = path.join(project, "halo-dunia.bzpkg");
    assert.ok(fs.existsSync(made), "the package lies in the project\n" + output.join(""));
    assert.strictEqual(fs.readFileSync(made).subarray(0, 4).toString(), "BZPK");
    assert.ok(infos[0].startsWith("halo-dunia.bzpkg is ready"), infos[0]);
    assert.deepStrictEqual(ran[0], ["revealFileInOS", { fsPath: made }]);

    await commands["buitenzorg.inspectPackage"]({ fsPath: made });
    for (let i = 0; i < 100 && !output.join("").includes("entry="); i++) await new Promise((r) => setTimeout(r, 100));
    assert.match(output.join(""), /title=Halo[^]*entry=APPS\/halo-dunia\/MAIN\.JS/i);

    fs.writeFileSync(path.join(project, "app.manifest"), JSON.stringify({ id: "com.example.halo-dunia", name: "Halo", type: "console", language: "cobol" }));
    await commands["buitenzorg.pack"]({ fsPath: project });
    assert.match(errors[0], /not made/);
    assert.match(output.join(""), /language: 'cobol'/);

    typed = "Bukan; nama";
    await commands["buitenzorg.uninstall"]();
    assert.match(errors[1], /not a package name/);
    console.log("pack: 11 checks, 0 failed");
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
})().catch((e) => { console.error(e); process.exit(1); });
