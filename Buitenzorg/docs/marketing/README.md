# Buitenzorg OS — marketing images

Nineteen visuals for posts, slides and the project page, plus an opener for update posts (`00-updates`) (1536×1024 PNG; 04 and 05 updated 2026-11-20, 09 and 10 added 2026-11-21, 11 added 2026-12-08, 12 added 2026-12-11, 13-15 added 2026-12-13, 16-19 added 2026-12-16). 01-11
were generated with GPT Image (Rodin MCP) from prompts that list only
features that are finished and verified. **Those are illustrations, not
screenshots:** the window contents are artistic. 12-15 are different: they are
composed (PIL) from real screenshots -- 12 in a drawn device frame, 13-15 over backgrounds generated with GPT Image (Rodin MCP) that hold no product content. 13-19 are composed the same way, and 16-19 put the art on the left and the screenshot under the text. 13-19 come in English (`13-quran.png`, ...) and Indonesian (`13-quran-id.png`, ..., `19-filesystems-id.png`); the apps inside are shown in their own language (Indonesian UI). For real screenshots of the
OS, use the images in [`docs/img`](../img).

| Image | Message | What backs it up |
|---|---|---|
| ![](00-updates.png) `00-updates.png` (+ `-id`) | **Buitenzorg OS Updates -- growing in every direction** (ID: *Pembaruan Buitenzorg OS -- tumbuh ke segala arah*). The opener for an update thread or carousel | An illustration (GPT Image Flare, Rodin MCP), not a screenshot. A banyan whose roots stand on three stones labelled x86-64, ARM64 and RISC-V, with devices in its branches. The left column lists the architectures, devices (PC, laptop, Raspberry Pi, phone, tablet, TV, watch, kiosk) and languages (C#, JavaScript, TypeScript, Python, C) the OS supports. Phones, tablets, TVs and watches run as QEMU device profiles; physical boots so far are the laptop and the Raspberry Pi 4 |
| ![](01-hero.png) `01-hero.png` | **Buitenzorg OS 1.0** — a hybrid OS: Rust kernel, C# apps | v1.0 released 2026-11-05; Rust `no_std` kernel, ring-3 C# (NativeAOT + RustCLR) |
| ![](02-three-architectures.png) `02-three-architectures.png` | **One OS. Three architectures.** | The same kernel and apps on x86-64, ARM64 and RISC-V; CI boots all three |
| ![](03-developer-workflow.png) `03-developer-workflow.png` | **Build, deploy, debug — live** | Studio IDE, VS Code DAP, `bz deploy --watch`, `bz debug --remote`, hot reload |
| ![](04-polyglot-apps.png) `04-polyglot-apps.png` | **Write apps your way** | C#, JavaScript, TypeScript, Python and C# script (`.csx`), with UI apps in each; C programs with an SDL2 subset (DOOM with Freedoom runs on all three architectures) |
| ![](05-multimedia-games.png) `05-multimedia-games.png` | **Play, watch, listen** | Music (WAV/FLAC/MP3/Ogg Vorbis/Opus/MIDI) with a library, video (WebM/MKV/MP4/MOV with VP8 or Motion JPEG, AVI), photos (PNG/JPEG/GIF) with thumbnails, original games incl. the platformer Lompat Kodok, USB gamepads, 3D with glTF models, physics and 3D sound |
| ![](06-connectivity.png) `06-connectivity.png` | **Connected, securely** | Its own network stack: Ethernet/DHCP/DNS, TCP, TLS 1.3, HTTP, WebSocket, downloads, SSH server |
| ![](07-security.png) `07-security.png` | **Secure by design** | Per-app permissions (broker at the syscall boundary), Ed25519-signed packages, isolated address spaces, validated syscall pointers |
| ![](08-real-hardware.png) `08-real-hardware.png` | **Runs on real hardware** | A physical laptop (Intel UHD 620 3D, HD Audio, I219 Ethernet) and a Raspberry Pi 4 (HDMI, USB, Ethernet) |
| ![](09-local-ai.png) `09-local-ai.png` | **AI on your machine** | A local GGUF language model (stories260K on every image) behind the COMPUTE_OP API, with a GPU backend for the Raspberry Pi 4 (V3D, not yet verified on the board) and an exact CPU reference; vision (Sobel edges, histogram); the Asisten AI app; Buitenzorg.AI for C# and `ai*` functions for JS/Python/C# script UI scripts; templates in Studio, MagicAppGen and `bz new`. The tokens/s figure in the window is artistic |
| ![](10-crafted.png) `10-crafted.png` | **Crafted down to the pixel** | TrueType/OpenType fonts with kerning and subpixel placement; 3D on the GPU of the Intel laptop and the Raspberry Pi 4 (V3D); native C# with a reclaiming GC and exceptions; app icons for every app |
| ![](11-every-screen.png) `11-every-screen.png` | **One OS. Every screen.** | Sulur (v2.x): one kernel picks its shell per device -- phone (Kebun Saku, Taman, Ubin, Kartu, Kotak Masuk, Saku), tablet, TV (Layar Lebar, remote focus), watch (Bezel, round screens) and kiosk (assigned access, watchdog); multi-touch, an on-screen keyboard, rotation and safe areas; apps declare `formFactors=`. Booted in QEMU, not yet on a physical phone or watch; real screenshots in [`docs/img/formfactors`](../img/formfactors) |
| ![](12-adapts.png) `12-adapts.png` | **It adapts to the moment.** | Real screenshots (QEMU `virt`, `kernel8.img`): a desktop set to tablet is *offered* the tablet shell (Ya / Selalu / Tidak pernah / Nanti) instead of being switched under the user; a phone's one-handed keyboard with the accent bar of a held "e" in Catatan. Also stated: suspend to idle -- apps freeze 30 s after the screen goes off unless a wake lock (a game, a player) holds it. Verified by self-tests in QEMU, not on a physical phone |
| ![](13-quran.png) `13-quran.png` | **Al-Qur'an, set with care.** | Real screenshots (QEMU x86, `run mquran`): Ayat al-Kursi and 2:257 playing (gold wash, progress line), Ya-Sin in the light *Subuh* theme with its illuminated header and basmala, a 460 px narrow window. Tanzil Uthmani text shaped by rustybuzz in RustBCL's System.Drawing, Indonesian (Kemenag) and English (Saheeh) translations downloaded from tanzil.net, 15 reciters streamed per ayah from the Islamic Network CDN. Guide: [docs/quran.md](../quran.md) |
| ![](14-draw-your-way.png) `14-draw-your-way.png` | **Draw it your way.** | Real screenshots on the device: Taman Main drawn with SkiaSharp, an unmodified Avalonia 11 app (FluentTheme) through Buitenzorg.Avalonia, the Qur'an reader drawn with System.Drawing. All three run the real .NET libraries on RustCLR ([graphics-2d.md](../graphics-2d.md), [avalonia.md](../avalonia.md)) |
| ![](15-debug-managed.png) `15-debug-managed.png` | **Stop on any line.** | Real screenshots: MagicAppGen on a PC stopped at a breakpoint in a System.Drawing app (call stack, locals) through `rustnet debug --dap`, and Buitenzorg Studio's debugger on the device. Managed apps debug at source level on the device with `--clrdap` + portable PDBs |
| ![](16-csharp-compiler.png) `16-csharp-compiler.png` | **Write C#. Compile it right here.** | Real screenshot (QEMU x86): the Terminal writes `/disk/kebun.cs` (a record, LINQ, interpolation) and `csc /disk/kebun.cs --run` compiles it with Roslyn 4.12 on RustCLR and runs it. The compile takes ~160-200 s under QEMU's TCG emulation, which the image does not hide (`164282 ms` is on screen). Guide: [csharp-compiler.md](../csharp-compiler.md) |
| ![](17-debug-threads.png) `17-debug-threads.png` | **Look inside, on every thread.** | Real screenshot: MagicAppGen on a PC (`--screenshot --scene debug-threads`) stopped at a breakpoint inside a `Thread`'s method, reported as *thread 2*, with `petak` (an object) and `tanaman` (a record) opened in the locals. RustCLR's debug adapter debugs every thread, opens objects and evaluates `a.b[i]` watches; Studio on the device does the same ([debugging.md](../debugging.md)) |
| ![](18-vp9-video.png) `18-vp9-video.png` | **VP9, frame for frame.** | Real screenshot (QEMU x86): Video playing `/disk/EMBUN.WEB`, an original VP9 + Opus clip (`run mvideo /disk/EMBUN.WEB`). The decoder (oximedia-codec's libvpx port, vendored no_std) matched ffmpeg/libvpx byte for byte on five test streams; VP9 profile 0 only ([entertainment.md](../entertainment.md)) |
| ![](19-filesystems.png) `19-filesystems.png` | **Plug in your disk. It reads.** | Real screenshot (QEMU x86 with four extra disks made by Linux's tools): `mount` lists UDF, compressed NTFS, an ext4 disk whose journal was replayed in memory (`dmesg ext`), and a disk whose ext2 + exFAT + ext2 partitions sit in an extended partition (`/hd3`, `/hd3-2`, `/hd3-3`). Read-only for all of these ([filesystems.md](../filesystems.md)) |

## 20-25: separate English and Indonesian folders (2026-12-20)

From image 20 on, the two languages live in their own folders:
[`en/`](en) and [`id/`](id), with the same file names in each. They are
composed (PIL) from real screenshots taken on the device (QEMU x86, normal
boot). The backgrounds were generated with GPT Image (Rodin MCP) and hold no
product content. The apps on screen show their own Indonesian UI.

| Image | Message (EN / ID) | What backs it up |
|---|---|---|
| ![](en/20-genai-gallery.png) `20-genai-gallery.png` | **Every model. One gallery.** / *Semua model. Satu galeri.* | Galeri GenAI ([genai.md](../genai.md)). On screen: Azure MAI-Image, FLUX on Replicate and the local generator answering one prompt; five language models (local, Azure gpt-5-mini, DeepSeek, Claude, Llama) answering one question; Microsoft Decision on a support ticket. Real API calls from the device |
| ![](en/21-genai-sound.png) `21-genai-sound.png` | **Words become sound.** / *Kata menjadi suara.* | MusicGen on Replicate and the local melody generator (procedural, not a neural model) from one prompt. ElevenLabs speech and effects work too; ElevenLabs music needs a paid plan |
| ![](en/22-secret-vault.png) `22-secret-vault.png` | **Your keys stay locked.** / *Kunci Anda tetap terkunci.* | `SECRET_OP` vault (ChaCha20 + HMAC-SHA256), Pengaturan > AI, shell `vault`. **The keys on screen are dummies** made for the screenshot, not real keys |
| ![](en/23-ntfs-writes.png) `23-ntfs-writes.png` | **Your Windows disk, read and write.** / *Disk Windows Anda, baca dan tulis.* | NTFS writes on a USB disk: mkdir, a long-name file, a copy, read back ([filesystems.md](../filesystems.md)). Checked against ntfs-3g; not yet tried with Windows' chkdsk |
| ![](en/24-words-to-wallpaper.png) `24-words-to-wallpaper.png` | **Say it. It paints it.** / *Ucapkan. Ia melukisnya.* | `bg ai WORDS` on the device: `genart.rs`, procedural (not a neural model), offline. The wallpaper shown is the real output of the command shown |
| ![](en/25-buitenzorg-gpu.png) `25-buitenzorg-gpu.png` | **A GPU API in the WebGPU style.** / *API GPU gaya WebGPU.* | `Buitenzorg.GPU` + Lab GPU ([graphics-3d.md](../graphics-3d.md)). The screenshot ran under QEMU, so it shows the kernel rasterizer and the CPU compute reference; no shader programs yet |
| ![](en/26-remote-desktop.png) `26-remote-desktop.png` | **Your desktop, from the next room.** / *Desktop Anda, dari ruang sebelah.* | VNC + RDP ([remote-desktop.md](../remote-desktop.md)). The screen in the viewer frame was captured by the outside RDP client `aardwolf` from a Buitenzorg running under QEMU; the frame around it is drawn, not a real program's window |
| ![](en/27-services-and-io.png) `27-services-and-io.png` | **Every tap, yours to close.** / *Setiap keran, Anda yang atur.* | `layanan`, `antarmuka` and Pengaturan > Layanan, real screenshots |
| ![](en/28-startup-apps.png) `28-startup-apps.png` | **Your apps, ready when you are.** / *Aplikasi Anda, siap saat Anda siap.* | The startup box on Pengaturan > Aplikasi; startup apps and the remote server start after the first desktop frame |

## 29-36: the December harvest (2026-12-24)

One series in one style: a painted botanical garden, with a scene for each
feature (a market stall for the store, a glass Wardian case for containers).
The paintings were generated with GPT Image 2.5 Flare (Rodin MCP) and hold no
product content. The windows on them are real screenshots (QEMU x86, normal
boot; in 33 and 34 the mouse pointer was painted out). Ready-to-paste posts:
[`en/POSTS.md`](en/POSTS.md) and [`id/POSTING.md`](id/POSTING.md).

| Image | Message (EN / ID) | What backs it up |
|---|---|---|
| ![](en/29-december-harvest.png) `29-december-harvest.png` | **Year-end harvest.** / *Panen akhir tahun.* | Opener for this round: the seven features of 30-36, as plant labels on the fruit |
| ![](en/30-store.png) `30-store.png` | **The store is open.** / *Pasar sudah buka.* | Pasar (`mpasar`) with the official repository `marketplace/` ([packages.md](../packages.md)): an Ed25519-signed index, a SHA-256 per file, permissions shown before the install. On screen: Congklak, a real package |
| ![](en/31-containers.png) `31-containers.png` | **Try it in a container first.** / *Coba dulu di wadah.* | `wadah` ([containers.md](../containers.md)). On screen: the same file manager showing the same folder. Outside it lists 11 folders and 228 files, inside 8 folders and 165 files. The glass case is art, the window in it is a screenshot |
| ![](en/32-csharp-speed.png) `32-csharp-speed.png` | **22 times faster C#.** / *C# 22 kali lebih cepat.* | RustCLR + JIT, total of fib, sieve, sort and trees: 5597 ms on 2026-12-21, when only `fib` compiled, and 248 ms on 2026-12-23 ([language-benchmark.md](../language-benchmark.md)). i7-8650U, QEMU with WHPX, second round after boot. The two charts have different scales and say so |
| ![](en/33-nuget.png) `33-nuget.png` | **NuGet, no PC needed.** / *NuGet, tanpa PC.* | `csc KEBUN --run` ([csharp-compiler.md](../csharp-compiler.md)): Newtonsoft.Json 13.0.3 downloaded, compiled against and run on the device. Packages that need parts of .NET that RustBCL lacks do not run |
| ![](en/34-mac-disks.png) `34-mac-disks.png` | **Mac disks, readable.** / *Disk Mac kini terbaca.* | APFS and HFS+, read only ([filesystems.md](../filesystems.md)), checked on disk images that macOS made. Encrypted APFS volumes are skipped. NTFS writes on USB disks only; Windows' chkdsk finds nothing wrong with them |
| ![](en/35-sound-devices.png) `35-sound-devices.png` | **Sound, where you want it.** / *Suara, ke mana Anda mau.* | Pengaturan > Suara and the shell's `audio`, while Musik plays. The meters are live. Checked in QEMU with HD Audio and USB audio; the laptop test is still to be done |
| ![](en/36-more-dotnet.png) `36-more-dotnet.png` | **More .NET inside.** / *Lebih banyak .NET di dalam.* | `panen.cs` (DataTable, LINQ to XML, `dynamic`, System.Text.Json) compiled and run on the device. The picture shows part of the source and its real output |

## 37-44: Blood native, BloodHeroUI, production apps, console, ecosystem & installer (2026-12-27)

Same painted botanical + real-screenshot style, in [`en/`](en) and [`id/`](id), with ready-to-paste posts appended to [`en/POSTS.md`](en/POSTS.md) and [`id/POSTING.md`](id/POSTING.md).

| Image | Message (EN / ID) | What backs it up |
|---|---|---|
| ![](en/37-blood-benchmark.png) `37-blood-benchmark.png` | **Blood runs native here.** / *Blood jalan native di sini.* | Blood v0.0.24 running natively over `userland/posix` (musl + `epoll`) and the `bz` SDK on x86-64 & ARM64 (24/24 checks, `MILESTONE: BLOOD OK`), measured in full `langbench` on QEMU WHPX: **2.6 MiB** peak memory (lowest of any compiled language), 85.9 ms compute (`fib + sieve + sort`) |
| ![](en/38-production-apps.png) `38-production-apps.png` | **Built-in apps, ready for work.** / *Aplikasi bawaan, siap untuk kerja.* | Real QEMU screenshots of the upgraded production app suite: Scientific/Programmer Calculator, World Clock, 2-pane Markdown Notes, Explorer Files, 16-filter SIMD Image Studio + Bulk Convert, 4-visualizer Music + EQ, VLC-style Video, and native FlateDecode PDF/EPUB Reader |
| ![](en/39-bootable-installer.png) `39-bootable-installer.png` | **One ISO. Boot and install.** / *Satu ISO. Boot lalu pasang.* | Hybrid BIOS+UEFI bootable installer ISO (`dist/buitenzorg-installer.iso`, [installer.md](../installer.md)): live boot auto-launch (`bz.live=pasang`), interactive GPT/MBR partitioning & formatting, Windows/Linux multi-boot detection, desktop theme selector, and 10-slide animated feature showcase |
| ![](en/40-nes-arcade.png) `40-nes-arcade.png` | **Eight games, built from scratch.** / *Delapan game, buatan sendiri.* | Real QEMU screenshot of `Konsol NES & Koleksi Arcade` (`run mnes`) with 8 original 6502 homebrew cartridges built by `scripts/make-nes-rom.py` (`NES: 11 checks, 0 failed`), CRT scanline toggle, plus multi-level smooth Snake and multi-size Smiley Minesweeper |
| ![](en/41-modern-console.png) `41-modern-console.png` | **A terminal built for today.** / *Konsol modern, penuh warna.* | Real QEMU screenshots (`terminal-konsol.png`, `terminal-spectre.png`) of the multi-tab Konsol & kernel terminal engine ([terminal.md](../terminal.md)): 24-bit color, Sixel graphics, Twemoji color emoji, 16 color schemes + Windows Terminal JSON import, and Spectre.Console / PrettyConsole / RazorConsole running unchanged |
| ![](en/42-third-party-ecosystem.png) `42-third-party-ecosystem.png` | **Open for third-party apps.** / *Ekosistem app pihak ketiga.* | Official third-party & community app repo [`Buitenzorg-Apps`](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg-Apps): real QEMU screenshots of **Adwam v1.44** (34/34 checks, offline prayer times, Qibla compass, 75k OSM mosques, 406 RTL duas) alongside the cross-platform **Buitenzorg App Browser** (Win/Mac/Linux) |
| ![](en/43-polyglot-packages.png) `43-polyglot-packages.png` | **One package. Every language.** / *Satu paket. Semua bahasa.* | Real QEMU screenshot of **Pemasang** (`pemasang-pkg.png`) installing a `.bzpkg` archive ([packages.md](../packages.md)): one Ed25519-signed universal installer format supporting **C#, Blood, Rust, Zig, C, JS, TS, Python, and Web** across x86-64, ARM64, and RISC-V via `bz pack`, Studio (`F8`), VS Code, or Magic App Generator |
| ![](en/44-blood-heroui.png) `44-blood-heroui.png` | **BloodHeroUI, native & crisp.** / *BloodHeroUI, native & tajam.* | Real QEMU WHPX screenshots (`blood-heroui.png`, `blood-heroui-light.png`) of [Porabuild/BloodHeroUI](https://github.com/Porabuild/BloodHeroUI) (Apache-2.0) ported to Blood v0.0.24 over Buitenzorg's native `blood_ui_*` software SDF + Bézier + kernel `FONT_OP` host in `libbz.a` ([blood.md](../blood.md)): 74 typed UI controls, 245 vector Lucide icons, 7 OKLCH Dark/Light themes, `bz new hero-blood`, and `run heroui` (`MILESTONE: BLOODHEROUI OK`) |

Suggested one-liners:

- *Buitenzorg OS — a hybrid, AI-native operating system grown like a garden: a Rust kernel underneath, C# and scripts on top.*
- *From a PC laptop to a Raspberry Pi 4 and RISC-V: one OS, one app model.*
- *Write it on your PC, save, and watch it reload on the device.*
- *An AI assistant that never leaves your machine.*
- *Phone, tablet, TV, watch or kiosk: the same OS finds the right shell for the screen it wakes up on.*
- *Rotate it, dock it, hold a letter: it adapts, and it asks before it changes your screen.*
- *Read, search and listen to the Qur'an -- every ayah shaped right, every recitation one tap away.*
- *Baca, cari, dan dengarkan Al-Qur'an: harakat yang lega, terjemahan Indonesia dan Inggris, 15 qari per ayat.*
- *System.Drawing, SkiaSharp or Avalonia: bring the .NET graphics you know; they run unmodified.*
- *Set a breakpoint on the PC, stop on the device.*

### Posts for the 2026-12-13 updates

**Al-Qur'an (ID).** Aplikasi baru di Buitenzorg OS: Al-Qur'an. Teks Uthmani
dari Tanzil dengan harakat yang lega (Scheherazade New), terjemahan Kemenag
dan Saheeh International, pencarian Arab tanpa harus mengetik harakat, tanda
ayat, dua tema (Isya dan Subuh), dan murattal 15 qari yang diputar per ayat
langsung dari internet -- ayat yang sudah didengar tersimpan untuk didengar
lagi tanpa internet. Semuanya digambar dengan Buitenzorg.UI dan System.Drawing.

**Al-Qur'an (EN).** New on Buitenzorg OS: a Qur'an reader. The Tanzil Uthmani
text with generous room for its marks, Indonesian and English translations,
Arabic search that ignores harakat, bookmarks, two themes, and 15 reciters
streamed ayah by ayah -- kept for offline listening once heard. Built with
Buitenzorg.UI and System.Drawing; the Arabic is shaped by rustybuzz inside the
managed runtime.

**Graphics (EN).** C# apps on Buitenzorg can now draw with the libraries they
already know: System.Drawing, SkiaSharp, and Avalonia 11 with FluentTheme --
the unmodified NuGet packages, running on RustCLR. Right-to-left scripts are
shaped (rustybuzz), so Arabic and Hebrew come out joined and correctly
ordered.

**Debugging (EN).** Managed apps debug at source level: breakpoints, stepping,
pause, call stack and locals -- in Buitenzorg Studio on the device, or in
MagicAppGen on your PC, attached to the device over DAP.

### Posts for the 2026-12-16 updates

**C# compiler (EN).** Buitenzorg now compiles C# by itself. Roslyn, the real
C# compiler, runs inside the OS on RustCLR: write a .cs file, type
`csc kebun.cs --run`, and it is compiled and running -- records, LINQ and
lambdas included, no PC and no SDK. In Studio, a "C# compiled on the device"
project builds the same way with F5.

**Kompiler C# (ID).** Buitenzorg kini bisa mengompilasi C# sendiri. Roslyn,
kompiler C# yang asli, berjalan di dalam OS di atas RustCLR: tulis berkas .cs,
ketik `csc kebun.cs --run`, dan program langsung jadi dan berjalan -- record,
LINQ dan lambda pun bisa, tanpa PC dan tanpa SDK.

**Debugger (EN).** The C# debugger now follows every thread: a breakpoint in
a worker thread stops that thread while the rest keep running. Objects,
arrays, records and strings open in the variables pane, and watch
expressions like `petak.Isi[1].Nama` are read straight from the heap -- on the
device in Studio, or from your PC in MagicAppGen.

**Debugger (ID).** Debugger C# kini mengikuti setiap thread: breakpoint di
thread pekerja menghentikan thread itu, yang lain tetap berjalan. Objek,
array, record dan string bisa dibuka di panel variabel, dan ekspresi watch
seperti `petak.Isi[1].Nama` dibaca langsung dari heap.

**VP9 (EN).** The Video app plays VP9 now -- WebM, MKV and MP4, decoded in pure
Rust, and checked frame by frame against libvpx until every byte matched.

**VP9 (ID).** Aplikasi Video kini memutar VP9 -- WebM, MKV dan MP4, didekode
dengan Rust murni dan dicek frame demi frame terhadap libvpx sampai setiap
byte cocok.

**Filesystems (EN).** Plug in a DVD image, a Windows disk with compressed
folders, a Linux disk that was pulled out without unmounting, or a disk with
logical partitions: Buitenzorg reads them all. An unclean ext4 journal is
replayed in memory, so nothing on the disk changes.

**Sistem berkas (ID).** Colokkan image DVD, disk Windows dengan folder
terkompresi, disk Linux yang dicabut tanpa unmount, atau disk berpartisi
logical: Buitenzorg membaca semuanya. Jurnal ext4 yang belum bersih diputar
ulang di memori, jadi isi disk tidak berubah.

Suggested one-liners:

- *Write C#, compile it on the device, run it -- no PC in the loop.*
- *Tulis C#, kompilasi di perangkat, jalankan -- tanpa PC.*
- *Stop one thread, look inside every object, keep the rest running.*
- *VP9, bit for bit.*
- *The disks you already have, read as they are.*

---

*Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
