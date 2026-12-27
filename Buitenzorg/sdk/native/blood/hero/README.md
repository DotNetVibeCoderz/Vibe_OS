# BloodHeroUI for Buitenzorg OS

Native port of [BloodHeroUI](https://github.com/Porabuild/BloodHeroUI) (v0.1.4,
Apache-2.0) migrated to **Blood v0.0.24** and running natively on **Buitenzorg OS**
(`x86_64` and `aarch64`) via the built-in `blood_ui_*` host backend in `libbz.a`
(`userland/posix/src/bz_blood_ui.c`).

## Included Packages

| Package | Path | Contents |
|---------|------|----------|
| `hero.core` | `core/` | Pure OKLCH color math, contrast, date/time/selection/filter logic |
| `hero.theme` | `theme/` | 7 accent presets (Light & Dark), design tokens, 245 vector Lucide icons |
| `hero` | `components/` | 74 typed UI controls (buttons, forms, inputs, tabs, cards, tables, overlays, pickers, dates) |
| `hero.scene` | `scene/` | Deterministic headless test harness (`hero.scene.Harness`) |

## Quick Start

Create a new BloodHeroUI project with the Buitenzorg SDK CLI:

```sh
bz new hero-blood my-app
cd my-app
bz pack .
```

Or add the local packages in your `workspace.blood` and `package.blood` — see
`userland/blood-heroui/` and `sdk/templates/hero-blood/` for complete examples.

## Attribution & License

- BloodHeroUI is licensed under the **Apache License 2.0** (`LICENSE`).
- Lucide icons (v1.31.0, ISC/MIT) and third-party attributions are preserved in `NOTICE`.
- Buitenzorg OS 0.0.24 migration changes: updated `ui.motion.*` to `motion.*`,
  added `hero.ThemeSpec`, and added pure-Blood collision-aware `Popover.resolve`.
