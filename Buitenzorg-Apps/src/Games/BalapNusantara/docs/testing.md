# BalapNusantara — Testing & Verification

## Automated Self-Test Suite (`--selftest`)

`BalapNusantara` includes a 6-check automated suite verifying physics, rendering, serialization, localization, and headless UI frames:

| # | Check | Verification Target |
|---|---|---|
| 1 | Turbo acceleration & Nitro burn | Reaches >250 km/h, consumes Nitro, increments score |
| 2 | Pseudo-3D Skia viewport render | Renders all 3 circuits (Puncak, Mandalika, Suramadu) cleanly |
| 3 | `.BLP` record persistence | Saves valid `BLP1|` record file |
| 4 | Bilingual ID/EN switching | Verifies `Sirkuit Mandalika` <-> `Mandalika Circuit` |
| 5 | Headless Dark ID render | Renders Puncak Pass frame (`>35` drawing ops) |
| 6 | Headless Light EN render | Renders Suramadu Bridge light theme frame (`>35` drawing ops) |

## Verification Results

- **PC `.NET 10`**: `dotnet run --project src/Games/BalapNusantara/BalapNusantara.csproj -- --selftest` -> `BalapNusantara: 6 checks, 0 failed` (`MILESTONE: BALAPNUSANTARA OK`)
- **Buitenzorg OS QEMU Live**: `bz install balapnusantara` + `run balapnusantara --selftest` -> `MILESTONE: BALAPNUSANTARA OK`
- **Live Screenshots**: 4 verified QEMU frames captured (`01-puncak-dark.png`, `02-mandalika-dark.png`, `03-suramadu-en.png`, `04-puncak-light.png`).
