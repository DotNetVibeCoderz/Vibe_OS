# Buitenzorg OS — marketing images

Twelve visuals for posts, slides and the project page (1536×1024 PNG; 04 and 05 updated 2026-11-20, 09 and 10 added 2026-11-21, 11 added 2026-12-08, 12 added 2026-12-11). 01-11
were generated with GPT Image (Rodin MCP) from prompts that list only
features that are finished and verified. **Those are illustrations, not
screenshots:** the window contents are artistic. 12 is different: it is
composed (PIL) from two real screenshots in a drawn device frame. For real screenshots of the
OS, use the images in [`docs/img`](../img).

| Image | Message | What backs it up |
|---|---|---|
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

Suggested one-liners:

- *Buitenzorg OS — a hybrid, AI-native operating system grown like a garden: a Rust kernel underneath, C# and scripts on top.*
- *From a PC laptop to a Raspberry Pi 4 and RISC-V: one OS, one app model.*
- *Write it on your PC, save, and watch it reload on the device.*
- *An AI assistant that never leaves your machine.*
- *Phone, tablet, TV, watch or kiosk: the same OS finds the right shell for the screen it wakes up on.*
- *Rotate it, dock it, hold a letter: it adapts, and it asks before it changes your screen.*

---

*Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
