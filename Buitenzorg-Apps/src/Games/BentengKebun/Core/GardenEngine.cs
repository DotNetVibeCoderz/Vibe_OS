using System;
using System.Collections.Generic;
using System.IO;

namespace BentengKebun.Core;

public enum TowerKind { Bamboo, Orchid, Frost }

public sealed class Tower
{
    public int Col { get; init; }
    public int Row { get; init; }
    public TowerKind Kind { get; init; }
    public float Cooldown { get; set; }
    public float Range => Kind switch { TowerKind.Bamboo => 2.5f, TowerKind.Orchid => 3.0f, _ => 2.3f };
    public float Damage => Kind switch { TowerKind.Bamboo => 18f, TowerKind.Orchid => 46f, _ => 12f };
    public float FireInterval => Kind switch { TowerKind.Bamboo => 0.48f, TowerKind.Orchid => 1.15f, _ => 0.80f };
}

public sealed class Pest
{
    public float X { get; set; }
    public float Y { get; set; }
    public int WaypointIdx { get; set; }
    public float Hp { get; set; }
    public float MaxHp { get; init; }
    public float BaseSpeed { get; init; }
    public float SlowTimer { get; set; }
    public int Reward { get; init; }
    public int Kind { get; init; } // 0=Beetle, 1=Grub, 2=Boss
    public bool Dead => Hp <= 0;
    public bool ReachedGoal { get; set; }
}

public sealed class Shot
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Tx { get; set; }
    public float Ty { get; set; }
    public TowerKind Kind { get; init; }
    public float Life { get; set; } = 0.25f;
}

public sealed class GardenEngine
{
    public const int Cols = 10;
    public const int Rows = 7;

    // Winding garden pathway waypoints (Col, Row)
    public static readonly (int C, int R)[] Waypoints =
    {
        (0, 1), (3, 1), (3, 5), (6, 5), (6, 2), (9, 2)
    };

    public bool[,] IsPath { get; } = new bool[Rows, Cols];
    public List<Tower> Towers { get; } = new();
    public List<Pest> Pests { get; } = new();
    public List<Shot> Shots { get; } = new();

    public int Wave { get; private set; } = 1;
    public int Gold { get; private set; } = 220;
    public int Lives { get; private set; } = 10;
    public int Score { get; private set; } = 0;
    public int BestScore { get; private set; } = 0;
    public int Kills { get; private set; } = 0;
    public bool WaveActive { get; private set; }
    public bool GameOver => Lives <= 0;
    public TowerKind SelectedKind { get; set; } = TowerKind.Bamboo;

    int _spawnRemaining;
    float _spawnTimer;

    public GardenEngine()
    {
        BuildPathMask();
        Reset();
    }

    public static int CostOf(TowerKind k) => k switch
    {
        TowerKind.Bamboo => 50,
        TowerKind.Orchid => 85,
        TowerKind.Frost  => 70,
        _                => 50,
    };

    void BuildPathMask()
    {
        for (int i = 0; i < Waypoints.Length - 1; i++)
        {
            var (c1, r1) = Waypoints[i];
            var (c2, r2) = Waypoints[i + 1];
            int dc = Math.Sign(c2 - c1), dr = Math.Sign(r2 - r1);
            int c = c1, r = r1;
            while (true)
            {
                IsPath[r, c] = true;
                if (c == c2 && r == r2) break;
                c += dc; r += dr;
            }
        }
    }

    public void Reset()
    {
        Towers.Clear();
        Pests.Clear();
        Shots.Clear();
        Wave = 1;
        Gold = 240;
        Lives = 10;
        Score = 0;
        Kills = 0;
        WaveActive = false;
        _spawnRemaining = 0;
        _spawnTimer = 0;
    }

    public bool CanPlace(int col, int row)
    {
        if (col < 0 || col >= Cols || row < 0 || row >= Rows) return false;
        if (IsPath[row, col]) return false;
        foreach (var t in Towers) if (t.Col == col && t.Row == row) return false;
        return true;
    }

    public bool TryPlaceTower(int col, int row, TowerKind kind)
    {
        int cost = CostOf(kind);
        if (GameOver || Gold < cost || !CanPlace(col, row)) return false;
        Gold -= cost;
        Towers.Add(new Tower { Col = col, Row = row, Kind = kind });
        return true;
    }

    public void StartNextWave()
    {
        if (GameOver || WaveActive) return;
        WaveActive = true;
        _spawnRemaining = 6 + Wave * 3;
        _spawnTimer = 0.05f;
    }

    public void LoadDemoBattle()
    {
        Reset();
        Gold = 420;
        TryPlaceTower(2, 2, TowerKind.Bamboo);
        TryPlaceTower(4, 3, TowerKind.Frost);
        TryPlaceTower(5, 4, TowerKind.Orchid);
        TryPlaceTower(7, 3, TowerKind.Bamboo);
        TryPlaceTower(7, 1, TowerKind.Orchid);
        StartNextWave();
        for (int i = 0; i < 62; i++) Step(0.08f);
    }

    public void Step(float dt)
    {
        if (GameOver) return;

        // 1. Spawn pests
        if (WaveActive && _spawnRemaining > 0)
        {
            _spawnTimer -= dt;
            if (_spawnTimer <= 0)
            {
                SpawnPest();
                _spawnRemaining--;
                _spawnTimer = Math.Max(0.45f, 1.05f - Wave * 0.08f);
            }
        }

        // 2. Move pests along waypoints
        for (int i = Pests.Count - 1; i >= 0; i--)
        {
            var e = Pests[i];
            if (e.SlowTimer > 0) e.SlowTimer = Math.Max(0, e.SlowTimer - dt);
            float spd = e.BaseSpeed * (e.SlowTimer > 0 ? 0.55f : 1.0f);

            if (e.WaypointIdx < Waypoints.Length)
            {
                var (tc, tr) = Waypoints[e.WaypointIdx];
                float tx = tc + 0.5f, ty = tr + 0.5f;
                float dx = tx - e.X, dy = ty - e.Y;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                if (dist <= spd * dt)
                {
                    e.X = tx; e.Y = ty; e.WaypointIdx++;
                    if (e.WaypointIdx >= Waypoints.Length)
                    {
                        e.ReachedGoal = true;
                        Lives = Math.Max(0, Lives - 1);
                        Pests.RemoveAt(i);
                    }
                }
                else
                {
                    e.X += (dx / dist) * spd * dt;
                    e.Y += (dy / dist) * spd * dt;
                }
            }
        }

        // 3. Towers acquire & shoot foremost pest in range
        foreach (var tw in Towers)
        {
            if (tw.Cooldown > 0) tw.Cooldown -= dt;
            if (tw.Cooldown > 0) continue;

            Pest target = null;
            int bestWp = -1;
            float cx = tw.Col + 0.5f, cy = tw.Row + 0.5f;
            foreach (var e in Pests)
            {
                float d = (float)Math.Sqrt((e.X - cx) * (e.X - cx) + (e.Y - cy) * (e.Y - cy));
                if (d <= tw.Range && e.WaypointIdx > bestWp)
                {
                    bestWp = e.WaypointIdx;
                    target = e;
                }
            }
            if (target != null)
            {
                tw.Cooldown = tw.FireInterval;
                target.Hp -= tw.Damage;
                if (tw.Kind == TowerKind.Frost) target.SlowTimer = 2.4f;
                Shots.Add(new Shot { X = cx, Y = cy, Tx = target.X, Ty = target.Y, Kind = tw.Kind, Life = 0.22f });

                if (target.Dead)
                {
                    Gold += target.Reward;
                    Score += target.Reward * 10;
                    if (Score > BestScore) BestScore = Score;
                    Kills++;
                    Pests.Remove(target);
                }
            }
        }

        // 4. Decay projectile trails
        for (int i = Shots.Count - 1; i >= 0; i--)
        {
            Shots[i].Life -= dt;
            if (Shots[i].Life <= 0) Shots.RemoveAt(i);
        }

        // 5. Wave completion
        if (WaveActive && _spawnRemaining == 0 && Pests.Count == 0)
        {
            WaveActive = false;
            Gold += 45 + Wave * 10;
            Score += 150 * Wave;
            if (Score > BestScore) BestScore = Score;
            Wave++;
        }
    }

    void SpawnPest()
    {
        int kind = (_spawnRemaining == 1 && Wave >= 2) ? 2 : (_spawnRemaining % 3 == 0 ? 1 : 0);
        float hp = kind switch { 2 => 180 + Wave * 45, 1 => 95 + Wave * 22, _ => 48 + Wave * 12 };
        float spd = kind switch { 2 => 0.85f, 1 => 1.05f, _ => 1.55f };
        int rew = kind switch { 2 => 35, 1 => 18, _ => 12 };
        Pests.Add(new Pest
        {
            X = Waypoints[0].C + 0.5f, Y = Waypoints[0].R + 0.5f,
            WaypointIdx = 1, Hp = hp, MaxHp = hp, BaseSpeed = spd, Reward = rew, Kind = kind,
        });
    }

    public string SaveHighScore(string dir)
    {
        Directory.CreateDirectory(dir);
        string p = Path.Combine(dir, "BENTENG.BKB");
        File.WriteAllText(p, $"BKB1|{BestScore}|{Wave}|{Kills}\n");
        return p;
    }
}
