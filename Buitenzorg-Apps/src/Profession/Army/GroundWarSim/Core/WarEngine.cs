using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GroundWarSim.Core;

public enum TerrainKind { Plain, Forest, Hill, River, Bridge, Town }
public enum UnitRole { Infantry, Armor, Artillery, AirDef }

public sealed class TacticalUnit
{
    public int Id { get; init; }
    public string Callsign { get; init; } = "";
    public bool IsBlue { get; init; }
    public UnitRole Role { get; init; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; } = 100;
    public int Ammo { get; set; } = 100;
    public int Fuel { get; set; } = 100;
    public int Range { get; init; }
    public int Firepower { get; init; }
    public bool Alive => Hp > 0;
}

public sealed class WarEngine
{
    public const int MapW = 16;
    public const int MapH = 10;

    public TerrainKind[,] Terrain { get; } = new TerrainKind[MapW, MapH];
    public int[,] ElevationM { get; } = new int[MapW, MapH];
    public List<TacticalUnit> Units { get; } = new();
    public List<string> AarLog { get; } = new();
    public List<(int Fx, int Fy, int Tx, int Ty, bool Blue)> LastFires { get; } = new();
    public int Turn { get; private set; }
    public int SelectedUnitId { get; set; } = 1;
    public int StateVersion { get; private set; }
    public string DataDir { get; }
    static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

    public WarEngine(string? dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        ResetScenario();
    }

    public static string DefaultDataDir()
    {
        try { if (Directory.Exists("/disk")) { string d = "/disk/GROUNDWARSIM"; Directory.CreateDirectory(d); return d; } } catch { }
        string local = Path.Combine(Path.GetTempPath(), "buitenzorg_groundwarsim");
        Directory.CreateDirectory(local);
        return local;
    }

    public void ResetScenario()
    {
        Turn = 0;
        Units.Clear();
        AarLog.Clear();
        LastFires.Clear();

        for (int y = 0; y < MapH; y++)
        {
            for (int x = 0; x < MapW; x++)
            {
                Terrain[x, y] = TerrainKind.Plain;
                ElevationM[x, y] = 120 + (int)(Math.Sin(x * 0.45) * 35 + Math.Cos(y * 0.6) * 25);
            }
        }

        // River north-to-south around x=7..8 with two strategic bridges
        for (int y = 0; y < MapH; y++)
        {
            int rx = 7 + (y >= 5 ? 1 : 0);
            Terrain[rx, y] = TerrainKind.River;
            ElevationM[rx, y] = 40;
        }
        Terrain[7, 2] = TerrainKind.Bridge; ElevationM[7, 2] = 50;
        Terrain[8, 7] = TerrainKind.Bridge; ElevationM[8, 7] = 50;

        // Tactical Hills & Forests & Objective Towns
        foreach (var (hx, hy) in new[] { (4, 3), (5, 3), (5, 4), (10, 4), (11, 4), (11, 5), (4, 7) })
        {
            Terrain[hx, hy] = TerrainKind.Hill; ElevationM[hx, hy] = 285;
        }
        foreach (var (fx, fy) in new[] { (3, 1), (3, 2), (6, 5), (6, 6), (9, 2), (10, 2), (12, 7), (13, 7) })
        {
            Terrain[fx, fy] = TerrainKind.Forest; ElevationM[fx, fy] = 160;
        }
        Terrain[9, 4] = TerrainKind.Town; ElevationM[9, 4] = 155;
        Terrain[13, 3] = TerrainKind.Town; ElevationM[13, 3] = 165;

        // Blue Force (Task Force Garuda)
        Units.AddRange(new[]
        {
            new TacticalUnit { Id = 1, Callsign = "INF-1 Garuda",  IsBlue = true, Role = UnitRole.Infantry,  X = 4, Y = 2, Range = 3, Firepower = 24 },
            new TacticalUnit { Id = 2, Callsign = "KAV-1 Harimau", IsBlue = true, Role = UnitRole.Armor,     X = 5, Y = 3, Range = 4, Firepower = 34 },
            new TacticalUnit { Id = 3, Callsign = "KAV-2 Badak",   IsBlue = true, Role = UnitRole.Armor,     X = 5, Y = 6, Range = 4, Firepower = 32 },
            new TacticalUnit { Id = 4, Callsign = "ARM-1 Caesar",  IsBlue = true, Role = UnitRole.Artillery, X = 1, Y = 4, Range = 9, Firepower = 28 },
            new TacticalUnit { Id = 5, Callsign = "ARH-1 Mistral", IsBlue = true, Role = UnitRole.AirDef,    X = 2, Y = 7, Range = 5, Firepower = 20 },
        });

        // Red Force (OPFOR Mechanized Battalion)
        Units.AddRange(new[]
        {
            new TacticalUnit { Id = 11, Callsign = "OPF-INF Alpha", IsBlue = false, Role = UnitRole.Infantry,  X = 9,  Y = 4, Range = 3, Firepower = 22 },
            new TacticalUnit { Id = 12, Callsign = "OPF-TNK Bravo", IsBlue = false, Role = UnitRole.Armor,     X = 10, Y = 3, Range = 4, Firepower = 32 },
            new TacticalUnit { Id = 13, Callsign = "OPF-TNK Delta", IsBlue = false, Role = UnitRole.Armor,     X = 10, Y = 7, Range = 4, Firepower = 30 },
            new TacticalUnit { Id = 14, Callsign = "OPF-ART Fox",   IsBlue = false, Role = UnitRole.Artillery, X = 14, Y = 5, Range = 9, Firepower = 26 },
            new TacticalUnit { Id = 15, Callsign = "OPF-SAM Echo",  IsBlue = false, Role = UnitRole.AirDef,    X = 13, Y = 3, Range = 5, Firepower = 18 },
        });

        AarLog.Add("T00: Skenario Operasi Penyeberangan Sungai dimulai (5 Blue vs 5 Red).");
        StateVersion++;
    }

    public bool HasLineOfSight(int x0, int y0, int x1, int y1, UnitRole role)
    {
        if (role == UnitRole.Artillery) return true; // indirect high-angle ballistic fire
        int startElev = ElevationM[x0, y0];
        int endElev = ElevationM[x1, y1];
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        if (steps <= 1) return true;

        for (int i = 1; i < steps; i++)
        {
            double f = (double)i / steps;
            int mx = (int)Math.Round(x0 + (x1 - x0) * f);
            int my = (int)Math.Round(y0 + (y1 - y0) * f);
            double lineElev = startElev + (endElev - startElev) * f;
            int blockH = ElevationM[mx, my] + (Terrain[mx, my] == TerrainKind.Forest ? 25 : 0);
            if (blockH > lineElev + 45) return false;
        }
        return true;
    }

    public void StepTurn()
    {
        Turn++;
        LastFires.Clear();

        foreach (var u in Units.Where(x => x.Alive))
        {
            var enemies = Units.Where(e => e.Alive && e.IsBlue != u.IsBlue)
                               .OrderBy(e => Hypot(e.X - u.X, e.Y - u.Y)).ToList();
            if (enemies.Count == 0) break;
            var tgt = enemies[0];
            double dist = Hypot(tgt.X - u.X, tgt.Y - u.Y);

            // Advance maneuver if out of range & has fuel
            if (dist > u.Range && u.Role != UnitRole.Artillery && u.Fuel >= 6)
            {
                int dx = Math.Sign(tgt.X - u.X);
                int dy = Math.Sign(tgt.Y - u.Y);
                int nx = Math.Clamp(u.X + dx, 0, MapW - 1);
                int ny = Math.Clamp(u.Y + dy, 0, MapH - 1);
                if (Terrain[nx, ny] == TerrainKind.River)
                {
                    // Steer toward nearest bridge (y=2 or y=7)
                    ny = Math.Clamp(u.Y + (u.Y < 5 ? Math.Sign(2 - u.Y) : Math.Sign(7 - u.Y)), 0, MapH - 1);
                    nx = u.X;
                }
                if (!Units.Any(o => o.Alive && o.X == nx && o.Y == ny))
                {
                    u.X = nx; u.Y = ny; u.Fuel = Math.Max(0, u.Fuel - 6);
                }
                dist = Hypot(tgt.X - u.X, tgt.Y - u.Y);
            }

            // Engage target if within range, has ammo & clear LOS
            if (dist <= u.Range && u.Ammo >= 10 && HasLineOfSight(u.X, u.Y, tgt.X, tgt.Y, u.Role))
            {
                double coverMult = Terrain[tgt.X, tgt.Y] switch
                {
                    TerrainKind.Town => 0.65,
                    TerrainKind.Forest => 0.75,
                    TerrainKind.Hill => 0.80,
                    _ => 1.0
                };
                double elevBonus = ElevationM[u.X, u.Y] > ElevationM[tgt.X, tgt.Y] + 40 ? 1.18 : 1.0;
                int dmg = Math.Max(6, (int)Math.Round(u.Firepower * coverMult * elevBonus * 0.65));
                tgt.Hp = Math.Max(0, tgt.Hp - dmg);
                u.Ammo = Math.Max(0, u.Ammo - 10);
                LastFires.Add((u.X, u.Y, tgt.X, tgt.Y, u.IsBlue));
                AarLog.Add($"T{Turn:00}: {u.Callsign} -> {tgt.Callsign} (-{dmg} HP, {Terrain[tgt.X, tgt.Y]})" + (!tgt.Alive ? " [KO]" : ""));
            }
        }
        StateVersion++;
    }

    public void ResupplyBlue()
    {
        foreach (var u in Units.Where(x => x.Alive && x.IsBlue))
        {
            u.Ammo = Math.Min(100, u.Ammo + 35);
            u.Fuel = Math.Min(100, u.Fuel + 35);
        }
        AarLog.Add($"T{Turn:00}: Konvoi logistik memasok ulang amunisi & BBM Blue Force (+35%).");
        StateVersion++;
    }

    public int BlueAlive => Units.Count(u => u.IsBlue && u.Alive);
    public int RedAlive => Units.Count(u => !u.IsBlue && u.Alive);
    public int BlueStrengthPct => (int)Math.Round(Units.Where(u => u.IsBlue).Average(u => u.Hp));
    public int RedStrengthPct => (int)Math.Round(Units.Where(u => !u.IsBlue).Average(u => u.Hp));

    public string ExportAar()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"AAR_TURN{Turn:00}.TXT");
        var sb = new StringBuilder();
        sb.AppendLine("=== GROUNDWARSIM AFTER-ACTION REVIEW (AAR) ===");
        sb.AppendLine($"Turn: {Turn} | Blue Alive: {BlueAlive}/5 ({BlueStrengthPct}%) | Red Alive: {RedAlive}/5 ({RedStrengthPct}%)");
        foreach (var line in AarLog) sb.AppendLine(line);
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
