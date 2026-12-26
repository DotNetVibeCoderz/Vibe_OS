# Adwam Installer Package (`.bzpkg`)

Official **Buitenzorg OS** installer package for **Adwam v1.44.0** (C# .NET 10 Managed JIT / RustCLR — universal across `x86_64`, `aarch64`, and `riscv64`).

| Field | Value |
|---|---|
| **Package File** | `adwam.bzpkg` |
| **App ID** | `id.haho.adwam` |
| **Version** | `1.44.0` |
| **Category** | `Lifestyle` (`GAYA HIDUP`) |
| **Runtime** | C# .NET 10 Managed JIT (RustCLR, universal architecture) |
| **Permissions** | `audio` |
| **Source Code** | [`src/Lifestyle/Adwam`](../../../src/Lifestyle/Adwam/README.md) |
| **Checksum** | [`adwam.bzpkg.sha256`](adwam.bzpkg.sha256) |

## Installation on Buitenzorg OS

### Option 1 — Graphical Installer (Berkas / Pemasang)
1. Copy `adwam.bzpkg` to `/disk` or a USB drive (`/usb0`).
2. Open **Berkas**, double-click `adwam.bzpkg`, review permissions, and click **Pasang**.
3. Launch from **Start → Terpasang → Adwam**.

### Option 2 — Terminal / Konsol
```sh
bz info /disk/ADWAM.BZP
bz install /disk/ADWAM.BZP
run adwam
```

### Option 3 — Local HTTP Package Repository (`bz repo`)
On your PC:
```powershell
bz repo serve packages/Lifestyle/Adwam --port 8095
```
On Buitenzorg OS (QEMU user networking uses `10.0.2.2` for host PC):
```sh
bz repo http://10.0.2.2:8095
bz update
bz install adwam
run adwam
```

### Option 4 — Verify Integrity on PC
```powershell
bz inspect packages/Lifestyle/Adwam/adwam.bzpkg
```
