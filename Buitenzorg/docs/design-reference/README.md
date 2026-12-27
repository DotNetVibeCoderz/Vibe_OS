# Buitenzorg OS — Design Reference & Brand System

**English** · [Bahasa Indonesia](README.id.md) · ← Back to [Documentation](../README.md)

![Buitenzorg OS Wordmark](logo/buitenzorg-wordmark-dark.svg)

This directory is the canonical visual design reference for **Buitenzorg OS** (*Kebun Raya Bogor* design language), maintained by **Gravicode Studios**. Use it when building native `Buitenzorg.UI` apps, documentation, marketing graphics, slide decks, hardware stickers, or web portals.

---

## 1. Brand Essence

- **Name**: *Buitenzorg* — historical name of **Bogor** (*zonder zorg*, "without care").
- **Visual Metaphor**: **Botanical Precision**. Deep rainforest shade meets crisp drafting clarity: warm parchment cream ink, chlorophyll emerald accents, turmeric gold milestones, and disciplined structural framing.
- **Core Aesthetic Principles**:
  1. **Calm First**: No neon-purple SaaS clichés, no aggressive strobe gradients, no visual noise.
  2. **Double-Bezel Depth**: Important panels nest a crisp inner card (`1px` subtle top-edge specular highlight) inside a recessed outer canopy frame.
  3. **Tabular Precision**: Numbers in clocks, calculators, monitors, and benchmarks always align cleanly (`tabular-nums` / monospace).
  4. **Active-Voice Plain Copy**: UI buttons and notices state directly what happens (*"Simpan"*, *"Pasang di sini"*, *"Tidak ada berkas yang hilang"*).

---

## 2. Logo System

All official vector assets live in [`logo/`](logo/):

| Asset | File | When to use |
|---|---|---|
| **Primary Mark** | [`logo/buitenzorg-mark.svg`](logo/buitenzorg-mark.svg) | App launchers, splash screens, social avatars, merchandise |
| **Dark Wordmark** | [`logo/buitenzorg-wordmark-dark.svg`](logo/buitenzorg-wordmark-dark.svg) | Dark slides, GitHub dark headers, desktop banners |
| **Light Wordmark** | [`logo/buitenzorg-wordmark-light.svg`](logo/buitenzorg-wordmark-light.svg) | Printable docs, white papers, light-mode pages |
| **Monochrome Mark** | [`logo/buitenzorg-mono.svg`](logo/buitenzorg-mono.svg) | Single-ink print, engraving, keyboard caps, watermarks |
| **Favicon** | [`logo/buitenzorg-favicon.svg`](logo/buitenzorg-favicon.svg) | 16–32 px browser tabs and compact badges |

### Clearspace & Minimum Size Rules
- **Clearspace**: Maintain at least **0.5× the mark height** of empty margin on all four sides.
- **Minimum size**: Mark ≥ **24 px** (digital) / **8 mm** (print); full Wordmark ≥ **160 px** wide.
- **Do not**: Stretch non-uniformly, rotate the mark, place the dark wordmark on light surfaces without its backing card, or substitute arbitrary neon colors.

---

## 3. Color Tokens

Machine-readable tokens are exported in [`tokens.css`](tokens.css) and [`tokens.json`](tokens.json) (W3C Design Tokens format).

### Kebun Dark (Default OS Theme)

| Token | Hex | Contrast vs Canvas | Role |
|---|---|---|---|
| `--bz-bg-night` | `#0B1611` | — | Boot menu, fullscreen backdrop, darkest wells |
| `--bz-bg-canvas` | `#0E1D17` | 1.0:1 | Primary window background |
| `--bz-bg-canopy` | `#15291F` | — | Sidebars, navigation rails, outer bezel frame |
| `--bz-bg-surface` | `#1B3328` | — | Cards, list tiles, input fields |
| `--bz-bg-surface-2` | `#223F32` | — | Hover state and elevated pills |
| `--bz-ink-primary` | `#F3EBD6` | **14.2:1 (AAA)** | Primary titles & body text |
| `--bz-ink-secondary` | `#C9D8CD` | **10.1:1 (AAA)** | Secondary descriptions |
| `--bz-ink-muted` | `#8EA99A` | **5.7:1 (AA)** | Captions, metadata, timestamps |
| `--bz-accent-emerald` | `#5FAE86` | **6.4:1 (AA)** | Primary accent buttons & active states |
| `--bz-accent-emerald-bright` | `#7CC4A4` | **8.4:1 (AAA)** | Hover states, focus rings, progress fills |
| `--bz-accent-turmeric` | `#F2C25B` | **10.8:1 (AAA)** | Milestones, highlights, active knots, stars |
| `--bz-status-danger` | `#C8553D` | — | Destructive actions (delete, erase disk) |

### Kebun Light (*Kertas Kebun*)
Canvas `#F7F4EC`, Canopy `#EDE7D8`, Surface `#FFFFFF`, Primary Ink `#14261C` (**14.8:1 AAA**), Emerald Accent `#266B4C`, Turmeric `#B97D10`, Terracotta Danger `#B8422B`.

---

## 4. Typography Scale

| Role | Font Family | Bundled Asset | Weight / Tracking |
|---|---|---|---|
| **Display / Hero** | **Josefin Sans** | `assets/fonts/JosefinSans.ttf` | 600–700, tracking `+0.04em` (uppercase badges `+0.14em`) |
| **UI & Body** | **Plus Jakarta Sans** (fallback: `Inter`, system sans) | System TrueType | 400 body / 600 headings, line-height `1.5` |
| **Code & Metrics** | **JetBrains Mono** (fallback: `Cascadia Mono`) | Terminal TTF | 400–500, `font-variant-numeric: tabular-nums` |

| Level | Size | Line Height | Usage |
|---|---|---|---|
| Hero | `44–56 px` | `1.08` | Installer welcome, presentation cover, marketing banners |
| H1 | `28 px` | `1.22` | Page title, document header |
| H2 | `20 px` | `1.30` | Section heading, settings group |
| H3 | `16 px` | `1.35` | Card title, dialog prompt |
| Body | `15 px` | `1.55` | Paragraphs, list descriptions |
| Small / UI | `13 px` | `1.40` | Toolbars, breadcrumbs, table cells |
| Caption | `12 px` | `1.35` | Timestamps, keyboard hints, footnotes |

---

## 5. Layout, Spacing, Icons & Motion

- **Spacing Grid**: Strict **4 px** base (`4, 8, 12, 16, 20, 24, 32, 48, 64`).
- **Corner Radii**: `6 px` buttons & inputs, `10 px` OS windows & cards, `14–20 px` outer Double-Bezel frames, `22%` squircle app icons.
- **App Icons**: Master canvas `128×128 px` (rendered at `44×44 px` on desktop and `24×24 px` in Start menu). Keep primary silhouette inside the centered `88×88 px` safe zone using [`templates/app-icon-template.svg`](templates/app-icon-template.svg).
- **Motion Curve**: Standard physics-weighted curve `cubic-bezier(0.32, 0.72, 0, 1)` — `140 ms` micro-interactions, `260 ms` panel transitions, `520–900 ms` ceremonial botanical stem / slide crossfades.

---

## 6. `Buitenzorg.UI` Component Guidelines

1. **Window Chrome & Headers**: Put view switchers and search in a single tidy 40–44 px top bar (`Dock.Top`); avoid stacked multi-row toolbars.
2. **Primary vs Destructive Actions**: Maximum **one** `accent` button per view. Destructive operations (`Hapus`, `Format`, `Hapus dan pasang`) use the `danger` class (`#C8553D`) and state plainly what will be removed.
3. **Empty & Error States**: Always pair an empty list or error banner with the concrete next action (*"Belum ada catatan — tekan Baru untuk mulai menulis"*).
4. **Adaptive Layouts**: Support `800×600` up to `1920×1080` and portrait `480×800` cleanly using `Grid` (`*` / `Auto`) and `ScrollViewer` rather than fixed pixel offsets.

---

## 7. Ready-to-Use Templates

| Template | File | Features |
|---|---|---|
| **Presentation Slide Deck** | [`templates/slide-deck-template.html`](templates/slide-deck-template.html) | Interactive 16:9 HTML deck with keyboard arrows (`←`/`→`), theme toggle (Dark/Light), Cover, Agenda, Feature Grid, Benchmark Chart, Architecture, and Closing slides; prints cleanly to 16:9 PDF. |
| **Technical Document (HTML/PDF)** | [`templates/document-template.html`](templates/document-template.html) | Printable A4 technical specification / proposal with branded header, metadata bar, callouts, benchmark tables, and `@page` print CSS. |
| **Technical Document (Markdown)** | [`templates/document-template.md`](templates/document-template.md) | Standardized Markdown blueprint for RFCs, release notes, and design proposals in `docs/`. |
| **App Icon Master Grid** | [`templates/app-icon-template.svg`](templates/app-icon-template.svg) | 128×128 squircle SVG with safe-area dashed guides and optical keyline. |
