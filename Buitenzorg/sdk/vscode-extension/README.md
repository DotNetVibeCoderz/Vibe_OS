# Buitenzorg SDK — VS Code Extension

Membangun, menjalankan, dan men-debug app Buitenzorg OS langsung dari VS Code.
Semua perintah men-shell-out ke skrip repo (`scripts/…`) dan CLI `bz`, memakai
pipeline yang sama dengan yang membangun app suite bawaan.

## Perintah (Command Palette → "Buitenzorg:")

| Perintah | Fungsi | Status |
|----------|--------|--------|
| **New Project (pick template)** | scaffold via `bz new <template> <name>` dengan **pemilih template** (.NET, C, Zig, Rust, JavaScript, TypeScript, Python, web) | ✅ berfungsi |
| **Build & Run in QEMU** | build app C# + image kernel, lalu boot di QEMU (loop dev) | ✅ berfungsi |
| **Deploy (build image + smoke test)** | `build.ps1` + `smoke-test.ps1` (verifikasi 4 media) | ✅ berfungsi |
| **Debug Kernel (QEMU + GDB server)** | boot QEMU ditahan dengan server GDB (`-s -S`) di `:1234` untuk di-attach | ✅ GDB kernel-level |
| **F5 / Run and Debug** (tipe `buitenzorg`) | debug skrip / program native di perangkat lewat `bz dap` | ✅ DAP |
| **Connect to Device (bz-link)** | `bz device connect` (UDP, `tcp://`, `serial://COM5`) | ✅ |
| **Make Installer (.bzpkg)** | `bz pack` untuk proyek berkas aktif (atau klik kanan di Explorer): satu berkas yang dibuka di perangkat untuk memasang aplikasinya, dari bahasa apa pun | ✅ |
| **Install Package on Device** | kirim dan pasang sebuah `.bzpkg` (klik kanan), atau proyek ini setelah dipaketkan | ✅ |
| **Uninstall App from Device** | `bz remove NAMA`; datanya tetap ada | ✅ |
| **Inspect Package** | klik kanan `.bzpkg`: isi, izin, tanda tangan, dan SHA-256 tiap berkas | ✅ |
| **Deploy to Device** | `bz deploy` berkas aktif (atau folder proyek) ke perangkat yang hidup, lalu jalankan | ✅ |
| **Run Command on Device** | `bz run "..."` -- keluarannya di panel Output | ✅ |
| **Show Device Logs** | `bz logs -f` (log sistem) atau `bz logs APP -f` (satu program) | ✅ |
| **Validate app.manifest** | `bz manifest validate` | ✅ berfungsi |

## Pelengkapan kode (IntelliSense)

Saat mengetik di berkas `.js`, `.ts`, `.py`, `.csx`, atau `.cs`, ekstensi
menawarkan panggilan yang ada di Buitenzorg: `rect(`, `button(`, `aistart(`,
`Ui.Window(`, anggota tipe C# yang dipakai app. Setelah `(` tanda tangannya
tampil dengan argumen yang sedang diisi, dan arahkan penunjuk ke sebuah nama
untuk melihat keterangannya. Mesinnya sama dengan Buitenzorg Studio di
perangkat; di PC ia berjalan sebagai `bz lsp`.

- Berlaku untuk berkas di bawah folder yang punya `app.manifest` atau
  `BUILD.TXT`, dan untuk semua `.csx`. Proyek JavaScript lain tidak diganggu.
- Berkas `.cs` di dalam proyek (`.csproj`) diserahkan ke ekstensi C#.
- Setelan `buitenzorg.completion`: `auto`, `always`, atau `off`.
- `app.manifest` dilengkapi dan diperiksa dengan skemanya
  (`sdk/manifest.schema.json`).

Butuh `bz` yang sudah dibangun (`dotnet build sdk/bz`). Editor lain yang
mengenal Language Server Protocol bisa memakai `bz lsp` langsung (stdio).

## Membangun & memasang ekstensi

```bash
cd sdk/vscode-extension
npm install
npm run compile              # tsc -> out/, skema manifest -> schemas/
npm test                     # pelengkapan kode dan pembuatan paket terhadap bz yang sebenarnya
```
Lalu tekan **F5** di VS Code (Extension Development Host) untuk mencobanya, atau
paket-kan dengan `vsce package` untuk menghasilkan `.vsix` dan
`code --install-extension buitenzorg-sdk-*.vsix`.

## Debugging

- **App di perangkat (DAP, tipe `buitenzorg`):** debug adapter-nya `bz dap`
  (`sdk/bz/Dap.cs`) yang bicara ke perangkat Buitenzorg yang hidup lewat
  bz-link. Buka berkas `.js/.ts/.py/.csx`, pasang breakpoint, tekan **F5**:
  continue, step over/in/out, **step back**, call stack, variabel, hover.
  Program native (`"program": "crashme"`): breakpoint fungsi, step instruksi,
  register, Debug Console → `dbg`. Panduan + batasan:
  [`docs/debugging.md`](../../docs/debugging.md#-vs-code-breakpoints-on-a-running-device-bz-dap).
  Ekstensi mencari `dist/bz/bz.dll`, lalu `sdk/bz/bin/Debug/net10.0/bz.dll`,
  lalu setelan `buitenzorg.bzPath`, lalu `bz` di PATH.
- **Kernel:** *Debug Kernel* meluncurkan QEMU dengan **GDB server** (`-s -S`);
  attach dari terminal: `gdb` → `target remote :1234`. Simbol kernel di
  `kernel/target/x86_64-unknown-none/release/bzkernel`.

## Catatan

- Ekstensi memanggil `pwsh` di Windows dan `bash` di Linux/macOS untuk skrip.
- Ekstensi memakai folder workspace teratas sebagai root repo.
- Untuk panduan lengkap alur app, lihat [`../../docs/first-app.md`](../../docs/first-app.md).
