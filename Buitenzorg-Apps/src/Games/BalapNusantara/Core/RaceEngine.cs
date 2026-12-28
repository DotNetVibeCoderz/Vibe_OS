using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BalapNusantara.Core;

public sealed class RivalCar
{
    public float Z { get; set; }     // Distance along track (0..TrackLength)
    public float Lane { get; set; }  // -0.65 .. +0.65
    public float Speed { get; init; }
    public int Color { get; init; }
}

public sealed class RaceEngine
{
    public const float TrackLength = 2400f;
    public const int TotalLaps = 3;

    public int TrackIndex { get; private set; } = 0;
    public float PlayerX { get; set; } = 0f;       // -1.2 .. +1.2
    public float PlayerZ { get; private set; } = 0f;
    public float SpeedKmh { get; private set; } = 0f;
    public float MaxSpeedKmh => TurboActive ? 315f : 245f;
    public float Nitro { get; private set; } = 100f;
    public bool TurboActive { get; set; }
    public float SteerInput { get; set; } // -1..+1
    public int Lap { get; private set; } = 1;
    public float ElapsedSec { get; private set; }
    public int Score { get; private set; }
    public int Overtakes { get; private set; }
    public bool Finished { get; private set; }
    public List<RivalCar> Rivals { get; } = new();

    public RaceEngine() => LoadTrack(0);

    public void LoadTrack(int idx)
    {
        TrackIndex = Math.Clamp(idx, 0, 2);
        PlayerX = 0f;
        PlayerZ = 0f;
        SpeedKmh = 90f;
        Nitro = 100f;
        TurboActive = false;
        SteerInput = 0f;
        Lap = 1;
        ElapsedSec = 0f;
        Score = 0;
        Overtakes = 0;
        Finished = false;

        Rivals.Clear();
        int[] cols = { 0x38BDF8, 0xF59E0B, 0x10B981, 0xA855F7, 0xF43F5E, 0xE2E8F0 };
        float[] lanes = { -0.52f, 0.45f, -0.10f, 0.56f, -0.48f, 0.12f };
        for (int i = 0; i < 6; i++)
        {
            Rivals.Add(new RivalCar
            {
                Z = 180f + i * 340f,
                Lane = lanes[i],
                Speed = 135f + (i % 3) * 24f,
                Color = cols[i],
            });
        }
    }

    public float CurveAt(float z)
    {
        float u = (z % TrackLength) / TrackLength * 2f * (float)Math.PI;
        return TrackIndex switch
        {
            0 => (float)(Math.Sin(u * 2.0) * 1.35 + Math.Cos(u * 4.0) * 0.55), // Puncak twisty!
            1 => (float)(Math.Sin(u * 3.0) * 0.95),                             // Mandalika sweeping
            _ => (float)(Math.Sin(u * 1.0) * 0.45),                             // Suramadu long fast curves
        };
    }

    public float HillAt(float z)
    {
        float u = (z % TrackLength) / TrackLength * 2f * (float)Math.PI;
        return TrackIndex == 0 ? (float)Math.Sin(u * 3.0) * 18f : (float)Math.Sin(u * 2.0) * 8f;
    }

    public void LoadDemoAction(int track)
    {
        LoadTrack(track);
        SpeedKmh = track == 1 ? 286f : (track == 2 ? 298f : 262f);
        TurboActive = true;
        Nitro = 74f;
        SteerInput = track == 0 ? -0.35f : 0.25f;
        PlayerX = track == 0 ? -0.18f : 0.15f;
        PlayerZ = 420f;
        Lap = 2;
        ElapsedSec = 41.8f;
        Score = 2480;
        Overtakes = 4;
        // Position 3 rivals vividly right ahead in the 3D perspective camera!
        Rivals[0].Z = PlayerZ + 62f; Rivals[0].Lane = 0.42f;
        Rivals[1].Z = PlayerZ + 135f; Rivals[1].Lane = -0.38f;
        Rivals[2].Z = PlayerZ + 230f; Rivals[2].Lane = 0.08f;
    }

    public void Step(float dt, bool throttle = true, bool brake = false)
    {
        if (Finished) return;
        ElapsedSec += dt;

        if (TurboActive && Nitro > 0) Nitro = Math.Max(0, Nitro - dt * 28f);
        else { TurboActive = false; Nitro = Math.Min(100f, Nitro + dt * 9f); }

        float target = brake ? 60f : (throttle ? MaxSpeedKmh : 110f);
        if (Math.Abs(PlayerX) > 1.02f) target = Math.Min(target, 125f); // Off-road grass drag
        float accel = target > SpeedKmh ? (TurboActive ? 140f : 78f) : -150f;
        SpeedKmh = Math.Clamp(SpeedKmh + accel * dt, 0f, 330f);

        float dz = SpeedKmh * 0.45f * dt;
        float curve = CurveAt(PlayerZ);
        PlayerX = Math.Clamp(PlayerX + (SteerInput * 1.85f - curve * (SpeedKmh / 280f) * 0.48f) * dt, -1.25f, 1.25f);

        float prevZ = PlayerZ;
        PlayerZ += dz;
        Score += (int)(dz * (TurboActive ? 2.0f : 1.0f));

        if (PlayerZ >= TrackLength)
        {
            PlayerZ -= TrackLength;
            Lap++;
            if (Lap > TotalLaps) { Lap = TotalLaps; Finished = true; Score += 1500; }
        }

        // Advance rival traffic & check overtakes / collision bump
        foreach (var rv in Rivals)
        {
            float relBefore = WrapRel(rv.Z - prevZ);
            rv.Z = (rv.Z + rv.Speed * 0.45f * dt) % TrackLength;
            float relAfter = WrapRel(rv.Z - PlayerZ);
            if (relBefore > 0 && relBefore < 40 && relAfter <= 0)
            {
                Overtakes++;
                Score += 250;
            }
            if (Math.Abs(relAfter) < 14f && Math.Abs(PlayerX - rv.Lane) < 0.34f)
            {
                SpeedKmh *= 0.62f;
                PlayerX += PlayerX < rv.Lane ? -0.18f : 0.18f;
            }
        }
    }

    public int CurrentRank()
    {
        int ahead = 0;
        foreach (var rv in Rivals)
            if (WrapRel(rv.Z - PlayerZ) > 0 && WrapRel(rv.Z - PlayerZ) < 600) ahead++;
        return Math.Clamp(ahead + 1, 1, 7);
    }

    public static float WrapRel(float d)
    {
        while (d < -TrackLength / 2f) d += TrackLength;
        while (d > TrackLength / 2f) d -= TrackLength;
        return d;
    }

    public string SaveRecord(string dir)
    {
        Directory.CreateDirectory(dir);
        string p = Path.Combine(dir, "BALAP.BLP");
        File.WriteAllText(p, $"BLP1|{TrackIndex}|{Score}|{Overtakes}|{ElapsedSec.ToString("0.00", CultureInfo.InvariantCulture)}\n");
        return p;
    }
}
