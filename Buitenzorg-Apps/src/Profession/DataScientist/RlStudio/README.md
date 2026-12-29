# RL Studio — Buitenzorg OS (`v1.0.0`)

**RL Studio** adalah laboratorium simulasi dan pelatihan **Reinforcement Learning** visual murni C# untuk **Buitenzorg OS**, terinspirasi dari pustaka [**RLNet**](https://github.com/DotNetVibeCoderz/Vibe_Library/tree/main/RLNet).

## Fitur Utama
- **5 Lingkungan Fisika & Domain Interaktif**: *CartPole-v1*, *GridWorld 6×6* (dengan panah arah kebijakan Q-Table langsung di petak), *MountainCar-v0*, *LunarLander-v2*, dan *AlgoTrading-ID*.
- **5 Agen RLNet**: `PPO (Clipped)`, `DQN (Replay)`, `A2C (Actor-Critic)`, `SAC (Soft Actor-Critic)`, dan `Q-Table (Tabular)`.
- **Kurva Pembelajaran Real-Time**: Plot Skia *Episode Reward* & *Moving Average (MA-8)* serta *5-Agent Benchmark* otomatis.
- **SQLite 3 & Ekspor Kebijakan**: Menyimpan checkpoint pelatihan ke `RLSTUDIO.DB` dan mengekspor spesifikasi kebijakan `.JSON`.
- **Dwibahasa & Tema Ganda**: Mendukung Bahasa Indonesia / English serta tema Gelap & Terang.

## Pemasangan di Buitenzorg OS
```bash
bz install rlstudio
run rlstudio
```
