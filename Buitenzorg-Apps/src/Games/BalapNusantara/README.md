# BalapNusantara

> **Origin / Status:** **Original** application built specifically for **Buitenzorg OS** (`C# .NET 10 Managed JIT` / `RustCLR`, `Buitenzorg.UI` + `System.Drawing.Common` Skia).
> **Category:** `GAME` · **Version:** `1.0.0` · **Languages:** Bahasa Indonesia (`id`) & English (`en`) · **Themes:** Dark & Light

**BalapNusantara** adalah game balap arkade pseudo-3D bertema sirkuit ikonik Indonesia untuk Buitenzorg OS — pacu supercar **Nusantara GT-R** melintasi *Puncak Pass Bogor*, *Sirkuit Mandalika*, dan *Jembatan Suramadu* dengan proyeksi jalan perspektif Skia, 6 mobil rival, pengukur Turbo Nitro, dan penyimpanan rekor `.BLP`.

**BalapNusantara** is an original pseudo-3D Nusantara arcade circuit racer for Buitenzorg OS — pilot the **Nusantara GT-R** across *Puncak Pass Bogor*, *Mandalika Circuit*, and *Suramadu Bridge* with Skia perspective road projection, 6 rival racers, Turbo Nitro boost, and `.BLP` race record saving.

## 3D Model Showcase (Blender 5.2.2 LTS)

The **Nusantara GT-R** hero car design was modeled & Cycles-rendered in **Blender 5.2.2 LTS** (`docs/3d-model/nusantara-gtr.blend`):

![Nusantara GT-R 3D Cycles Render](docs/3d-model/nusantara-gtr-3d.png)

## Live QEMU Screenshots

| Puncak Pass Bogor (Dark · ID) | Sirkuit Mandalika (Dark · ID) |
|---|---|
| ![Puncak Dark](docs/screenshot/01-puncak-dark.png) | ![Mandalika Dark](docs/screenshot/02-mandalika-dark.png) |
| **Suramadu Bridge (Dark · EN)** | **Puncak Pass Bogor (Light · ID)** |
| ![Suramadu EN](docs/screenshot/03-suramadu-en.png) | ![Puncak Light](docs/screenshot/04-puncak-light.png) |

## Quick Install & Run

```bash
bz install balapnusantara
run balapnusantara --lang id --track 0 --demo --theme dark --size 1020 620
```

## Documentation

- [Architecture](docs/architecture.md)
- [User Guide](docs/user-guide.md)
- [Testing & Verification](docs/testing.md)
- [Marketing Copy (Bahasa Indonesia)](docs/marketing/id/marketing-copy.md) · [Marketing Copy (English)](docs/marketing/en/marketing-copy.md)
- [Package README](../../../packages/Games/BalapNusantara/README.md)
