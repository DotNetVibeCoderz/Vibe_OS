# RimbaQuest — Testing & Verification

## Automated Self-Test Suite (`--selftest`)

`RimbaQuest` runs a 10-check automated verification suite:

| # | Check | Verification Target |
|---|---|---|
| 1 | World initialization | 16×10 tilemap with 3 Pusaka Crystals & 5 enemies |
| 2 | Movement | Hero advances east cleanly & increments step counter |
| 3 | Wall collision | Forest canopy trees block illegal movement |
| 4 | Demo Quest state | Loads Lv.3 hero with 2/3 relics at ancient temple court |
| 5 | Fireball combat | Fireball defeats Stone Guardian & grants XP/Gold |
| 6 | Heal spell | Restores HP while consuming MP |
| 7 | `.RMQ` save/load | Round-trip preserves Level, Gold & Crystals collected |
| 8 | Skia tilemap render | Produces full 640×420 RGB frame cleanly |
| 9 | Bilingual toggle | Switches `Pedang` <-> `Slash` live |
| 10 | Headless UI render | Completes full `960×620` layout & render pass |

## Verification Results

- **PC `.NET 10`**: `dotnet run --project src/Games/RimbaQuest/RimbaQuest.csproj -- --selftest` -> `RimbaQuest: 10 checks, 0 failed` (`MILESTONE: RIMBAQUEST OK`)
- **Buitenzorg OS QEMU Live**: `bz install rimbaquest` + `run rimbaquest --selftest` -> `MILESTONE: RIMBAQUEST OK`
- **Live Screenshots**: 4 verified QEMU frames captured (`01-temple-dark.png`, `02-valley-dark.png`, `03-temple-en.png`, `04-temple-light.png`).
