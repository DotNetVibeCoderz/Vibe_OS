// Buitenzorg SDK for VS Code (requirements.md §13.1).
//
// Commands (all shell out to the repo scripts / bz CLI, matching the pipeline
// that builds the suite apps):
//   - buitenzorg.newProject     scaffold via `bz new <template> <name>` (picker)
//   - buitenzorg.buildRun       build C# apps + kernel image, boot in QEMU
//   - buitenzorg.deploy         build image + run the headless smoke test
//   - buitenzorg.debug          boot in QEMU with a GDB server (-s -S) for attach
//   - buitenzorg.validateManifest   `bz manifest validate`
//
// Debugging (type "buitenzorg"): the debug adapter is `bz dap` (sdk/bz/Dap.cs),
// which talks to a running device over bz-link (BZDP, UDP 7070) -- set
// breakpoints in a .js/.ts/.py/.csx file and press F5 (the script is uploaded
// and replayed from a recording: step, step back, variables), or launch a
// native program by name with function breakpoints. Kernel debugging stays
// on QEMU + GDB (buitenzorg.debug).

import * as vscode from "vscode";
import * as cp from "child_process";
import * as path from "path";
import * as fs from "fs";
import { Completions } from "./lsp";

function repoRoot(): string {
  return vscode.workspace.workspaceFolders?.[0]?.uri.fsPath ?? process.cwd();
}

function run(cmd: string, cwd: string, out: vscode.OutputChannel, env?: NodeJS.ProcessEnv): void {
  out.show(true);
  out.appendLine(`$ ${cmd}`);
  const child = cp.spawn(cmd, { cwd, shell: true, env: { ...process.env, ...env } });
  child.stdout.on("data", (d) => out.append(d.toString()));
  child.stderr.on("data", (d) => out.append(d.toString()));
  child.on("close", (code) => out.appendLine(`\n[exit ${code}]`));
}

// PowerShell on Windows, bash elsewhere.
const isWin = process.platform === "win32";
function ps(script: string): string {
  return isWin ? `pwsh -File ${script}` : `bash ${script}`;
}

const TEMPLATES = ["desktop-csharp", "terminal-csharp", "console-csharp", "desktop-c", "console-c", "desktop-zig", "console-zig", "desktop-rust", "console-rust", "desktop-blood", "console-blood", "ai-csharp", "game-csharp", "widget-csharp", "js-app", "ts-app", "python-app", "ai-js", "game-js", "web-app", "notes-web", "minesweeper-csharp", "utilities-csharp", "phone-csharp", "tv-csharp", "watch-csharp", "kiosk-csharp"];

export function activate(context: vscode.ExtensionContext): void {
  const out = vscode.window.createOutputChannel("Buitenzorg");

  context.subscriptions.push(
    // Create a project — pick a template, then a name.
    vscode.commands.registerCommand("buitenzorg.newProject", async () => {
      const template = await vscode.window.showQuickPick(TEMPLATES, {
        title: "Buitenzorg: choose a project template",
        placeHolder: "desktop-csharp",
      });
      if (!template) return;
      const name = await vscode.window.showInputBox({ prompt: "App name" });
      if (!name) return;
      run(`dotnet run --project sdk/bz -- new ${template} "${name.replace(/"/g, "")}"`, repoRoot(), out);
    }),

    // Build & run (dev loop). If the workspace is a template app project (has a
    // build.ps1/build.sh), deploy that app's ELF and boot — so `run myapp` picks
    // it up. Otherwise build every bundled C# app + the image, then boot.
    vscode.commands.registerCommand("buitenzorg.buildRun", () => {
      const root = repoRoot();
      const appBuild = isWin ? "build.ps1" : "build.sh";
      if (fs.existsSync(path.join(root, appBuild))) {
        const cmd = isWin ? `pwsh -File build.ps1 -Run` : `bash build.sh --run`;
        out.appendLine("Detected an app project — building & deploying userapp.elf.");
        out.appendLine("At the OS prompt, launch it with:  run myapp");
        run(cmd, root, out);
      } else {
        run(
          `${ps("scripts/build-hello-csharp.ps1")} ; cd kernel ; cargo run --release -p bzimage -- --run`,
          root,
          out
        );
      }
    }),

    // Deploy = full build + headless smoke test across all boot media.
    vscode.commands.registerCommand("buitenzorg.deploy", () => {
      const root = repoRoot();
      run(`${ps("scripts/build.ps1")} ; ${ps("scripts/smoke-test.ps1")}`, root, out);
    }),

    // Debug the kernel: boot in QEMU with a GDB server, paused (-s -S).
    vscode.commands.registerCommand("buitenzorg.debug", () => {
      const root = repoRoot();
      out.appendLine("QEMU will start paused with a GDB server on :1234.");
      out.appendLine("Attach from a terminal: gdb -> `target remote :1234`");
      out.appendLine("Kernel symbols: kernel/target/x86_64-unknown-none/release/bzkernel");
      run(
        `cd kernel ; cargo run --release -p bzimage -- --run`,
        root,
        out,
        { QEMU_EXTRA: "-s -S" }
      );
    }),

    // bz-link: the running device (UDP, tcp://HOST, serial://COM5 -- see docs/bz-link.md)
    vscode.commands.registerCommand("buitenzorg.deviceConnect", async () => {
      const target = await vscode.window.showInputBox({
        title: "Buitenzorg device",
        prompt: "HOST[:PORT] (UDP), tcp://HOST:PORT, or serial://COM5 -- shown by 'deploy on' on the device",
        placeHolder: "192.168.1.30:7070",
      });
      if (!target) return;
      const code = await vscode.window.showInputBox({ title: "Pairing code", prompt: "4 digits from 'deploy on'" });
      if (!code) return;
      runBz(["device", "connect", target, code], out);
    }),
    vscode.commands.registerCommand("buitenzorg.deviceDeploy", async () => {
      // the active file, else the workspace (a project folder is packed first)
      const file = vscode.window.activeTextEditor?.document.fileName;
      const target = file && !file.endsWith("app.manifest") ? file : repoRoot();
      await vscode.workspace.saveAll();
      runBz(["deploy", target, "--follow", "5"], out);
    }),
    // An installer of the project: `bz pack` (C#, JS, TS, Python, C, Zig, Rust, web)
    vscode.commands.registerCommand("buitenzorg.pack", async (at?: vscode.Uri) => {
      const made = await packProject(at, out);
      if (!made) return;
      const pick = await vscode.window.showInformationMessage(
        `${path.basename(made)} is ready: copy it to a Buitenzorg device and open it to install the app.`,
        "Install on Device",
        "Show in Folder"
      );
      if (pick === "Install on Device") runBz(["deploy", made, "--follow", "5"], out);
      if (pick === "Show in Folder") vscode.commands.executeCommand("revealFileInOS", vscode.Uri.file(made));
    }),
    // A .bzpkg from the explorer, or the project (packed first), onto the device
    vscode.commands.registerCommand("buitenzorg.installPackage", async (at?: vscode.Uri) => {
      const file = at?.fsPath.toLowerCase().endsWith(".bzpkg") ? at.fsPath : await packProject(at, out);
      if (file) runBz(["deploy", file, "--follow", "5"], out);
    }),
    // What `bz install` put on the device, and away with it again
    vscode.commands.registerCommand("buitenzorg.uninstall", async () => {
      const name = await vscode.window.showInputBox({ title: "Uninstall from the device", prompt: "The package's name, as in 'bz list' (e.g. my-app)" });
      if (!name) return;
      if (!/^[a-z0-9-]{1,23}$/.test(name)) {
        vscode.window.showErrorMessage(`Buitenzorg: '${name}' is not a package name (a-z, 0-9 and -).`);
        return;
      }
      runBz(["run", `bz remove ${name}`], out);
    }),
    vscode.commands.registerCommand("buitenzorg.inspectPackage", (at?: vscode.Uri) => {
      if (at) runBz(["inspect", at.fsPath], out);
    }),
    vscode.commands.registerCommand("buitenzorg.deviceRun", async () => {
      const line = await vscode.window.showInputBox({ title: "Run on the device", prompt: "A shell line, e.g. 'ps', 'run hello', 'logs'" });
      if (line) runBz(["run", line], out);
    }),
    vscode.commands.registerCommand("buitenzorg.deviceLogs", async () => {
      const app = await vscode.window.showInputBox({ title: "Device logs", prompt: "A program name for its own log (empty = the whole system log)" });
      if (app === undefined) return;
      runBz(app ? ["logs", app, "-f"] : ["logs", "-f"], out);
    }),

    vscode.commands.registerCommand("buitenzorg.validateManifest", () => {
      const doc = vscode.window.activeTextEditor?.document;
      const manifest = doc?.fileName ?? path.join(repoRoot(), "app.manifest");
      run(`dotnet run --project sdk/bz -- manifest validate "${manifest}"`, repoRoot(), out);
    })
  );

  // Completion, signatures and hover: `bz lsp` on stdio (lsp.ts).
  context.subscriptions.push(
    new Completions(
      () => {
        const bz = findBz();
        return { command: bz.command, args: [...bz.args.slice(0, -1), "lsp"] }; // findBz ends with "dap"
      },
      repoRoot,
      out
    )
  );

  // The debug adapter: `bz dap` on stdio.
  context.subscriptions.push(
    vscode.debug.registerDebugAdapterDescriptorFactory("buitenzorg", {
      createDebugAdapterDescriptor(): vscode.ProviderResult<vscode.DebugAdapterDescriptor> {
        const bz = findBz();
        out.appendLine(`debug adapter: ${bz.command} ${bz.args.join(" ")}`);
        return new vscode.DebugAdapterExecutable(bz.command, bz.args);
      },
    }),
    // F5 without a launch.json: debug the active file on the device.
    vscode.debug.registerDebugConfigurationProvider("buitenzorg", {
      resolveDebugConfiguration(_folder, config) {
        if (!config.type && !config.request && !config.name) {
          const doc = vscode.window.activeTextEditor?.document;
          if (!doc) return undefined;
          config.type = "buitenzorg";
          config.request = "launch";
          config.name = "Buitenzorg: debug file on device";
          config.program = doc.fileName;
        }
        if (!config.program) {
          vscode.window.showErrorMessage("Buitenzorg: 'program' is required (a script, an ELF, or a program name on the device).");
          return undefined;
        }
        return config;
      },
    })
  );
}

/** The project folder of a file or folder: the nearest one above it with an
 *  app.manifest; without an argument, that of the active file, else the workspace. */
export function projectOf(at: string | undefined, stop: string): string | undefined {
  if (!at) return undefined;
  let dir = fs.existsSync(at) && fs.statSync(at).isDirectory() ? at : path.dirname(at);
  for (;;) {
    if (fs.existsSync(path.join(dir, "app.manifest"))) return dir;
    const up = path.dirname(dir);
    if (up === dir || path.relative(stop, dir) === "") return undefined;
    dir = up;
  }
}

/** `bz pack` of the project into its own folder; the package's path, or undefined
 *  after an error message (the details are in the output channel). */
async function packProject(at: vscode.Uri | undefined, out: vscode.OutputChannel): Promise<string | undefined> {
  const project =
    projectOf(at?.fsPath, repoRoot()) ?? projectOf(vscode.window.activeTextEditor?.document.fileName, repoRoot()) ?? projectOf(repoRoot(), repoRoot());
  if (!project) {
    vscode.window.showErrorMessage("Buitenzorg: open a file of a project first (a folder with an app.manifest; 'New Project' makes one).");
    return undefined;
  }
  await vscode.workspace.saveAll();
  const code = await vscode.window.withProgress(
    { location: vscode.ProgressLocation.Notification, title: `Packing ${path.basename(project)}...` },
    () => runBz(["pack", project], out, project)
  );
  const packages = fs.readdirSync(project).filter((f) => f.endsWith(".bzpkg")).map((f) => path.join(project, f));
  packages.sort((a, b) => fs.statSync(b).mtimeMs - fs.statSync(a).mtimeMs);
  if (code === 0 && packages.length > 0) return packages[0];
  vscode.window.showErrorMessage("Buitenzorg: the package was not made, see the output for what is wrong.");
  return undefined;
}

/** Run `bz ARGS` (the same bz the debugger uses) into the output channel; its exit code. */
function runBz(args: string[], out: vscode.OutputChannel, cwd = repoRoot()): Promise<number> {
  const bz = findBz();
  const all = [...bz.args.slice(0, -1), ...args]; // findBz ends with "dap"
  out.show(true);
  out.appendLine(`$ ${bz.command} ${all.join(" ")}`);
  return new Promise((done) => {
    const child = cp.spawn(bz.command, all, { cwd });
    child.stdout.on("data", (d) => out.append(d.toString()));
    child.stderr.on("data", (d) => out.append(d.toString()));
    child.on("error", (e) => {
      out.appendLine(`${bz.command}: ${e.message} (set "buitenzorg.bzPath" to the bz CLI)`);
      done(-1);
    });
    child.on("close", (code) => {
      out.appendLine(`[exit ${code}]`);
      done(code ?? -1);
    });
  });
}

/** `bz dap`: the configured bz, the workspace's build of it, or bz on PATH. */
function findBz(): { command: string; args: string[] } {
  const configured = vscode.workspace.getConfiguration("buitenzorg").get<string>("bzPath") ?? "";
  const candidates = configured
    ? [configured]
    : [path.join(repoRoot(), "dist", "bz", "bz.dll"), ...["Debug", "Release"].map((c) => path.join(repoRoot(), "sdk", "bz", "bin", c, "net10.0", "bz.dll"))];
  // of the workspace's builds the one made last
  const made = (f: string): number => (fs.existsSync(f) ? fs.statSync(f).mtimeMs : 0);
  candidates.sort((a, b) => made(b) - made(a));
  for (const c of candidates) {
    if (c.toLowerCase().endsWith(".dll") && fs.existsSync(c)) return { command: "dotnet", args: [c, "dap"] };
    if (configured && fs.existsSync(c)) return { command: c, args: ["dap"] };
  }
  return { command: "bz", args: ["dap"] };
}

export function deactivate(): void {}
