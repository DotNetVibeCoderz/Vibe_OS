# Laporan Pengujian — `RlStudio` (`v1.0.0`)

## 1. Host PC (.NET 10)
- `dotnet run --project src/Profession/DataScientist/RlStudio/RlStudio.csproj -c Release -- --selftest`
- Hasil: **9/9 checks lulus, 0 gagal** (`MILESTONE: RLSTUDIO OK`):
  - `CartPole-v1` PPO training & reward convergence (`Mean 200.0`)
  - `GridWorld 6×6` Q-Table learning & policy arrows (`Best 12.6`)
  - `MountainCar-v0` DQN physics & episode loop
  - `LunarLander-v2` SAC thruster descent & safe landing (`Mean 139.5`)
  - `AlgoTrading-ID` A2C portfolio simulation & 5-agent benchmark
  - SQLite 3 binary database (`RLSTUDIO.DB`) checkpoint round-trip
  - RLNet Policy `.JSON` export
  - Skia Arena, Learning Curve & 5-Agent Benchmark rendering
  - Headless 2-tab UI layout & render (`1020×620`)

## 2. Live QEMU Buitenzorg OS (`x86_64` RustCLR)
- `bz install rlstudio` -> terpasang `rlstudio v1.0.0` (`153.445 B`)
- `run rlstudio --selftest` -> **9/9 checks lulus, 0 gagal** (`MILESTONE: RLSTUDIO OK`)
- 4 tangkapan layar terverifikasi visual (Gelap/Terang × ID/EN): `01-cartpole-dark.png`, `02-gridworld-dark.png`, `03-lander-en-light.png`, `04-benchmark-en.png`.
