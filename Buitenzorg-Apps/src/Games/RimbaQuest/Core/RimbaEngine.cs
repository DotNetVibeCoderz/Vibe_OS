using System.Globalization;
using System.Text;

namespace RimbaQuest.Core;

public enum TileKind { Grass, Tree, Water, Bridge, Stone, Candi, Spring }
public enum Dir { Up, Down, Left, Right }

public sealed class EnemyUnit
{
    public int Id;
    public string NameId;
    public string NameEn;
    public int X, Y;
    public int Hp, MaxHp;
    public int Atk;
    public int XpReward;
    public int GoldReward;
    public int Kind; // 0=Slime, 1=Guardian, 2=Ogre, 3=Boss
    public bool Alive => Hp > 0;

    public EnemyUnit(int id, string nameId, string nameEn, int x, int y, int maxHp, int atk, int xp, int gold, int kind)
    {
        Id = id; NameId = nameId; NameEn = nameEn;
        X = x; Y = y; Hp = maxHp; MaxHp = maxHp;
        Atk = atk; XpReward = xp; GoldReward = gold; Kind = kind;
    }

    public string Name => I18n.T(NameId, NameEn);
}

public sealed class MapItem
{
    public int Id;
    public int X, Y;
    public bool IsCrystal; // true=Pusaka Crystal, false=Gold Chest
    public string LabelId;
    public string LabelEn;
    public bool Collected;

    public MapItem(int id, int x, int y, bool isCrystal, string lid, string len)
    {
        Id = id; X = x; Y = y; IsCrystal = isCrystal; LabelId = lid; LabelEn = len;
    }
}

public sealed class RimbaEngine
{
    public const int MapW = 16;
    public const int MapH = 10;

    public TileKind[,] Map { get; } = new TileKind[MapW, MapH];
    public List<EnemyUnit> Enemies { get; } = new();
    public List<MapItem> Items { get; } = new();
    public List<string> Log { get; } = new();

    public int HeroX { get; private set; } = 2;
    public int HeroY { get; private set; } = 7;
    public Dir Facing { get; private set; } = Dir.Right;

    public int Level { get; private set; } = 1;
    public int Hp { get; private set; } = 60;
    public int MaxHp { get; private set; } = 60;
    public int Mp { get; private set; } = 24;
    public int MaxMp { get; private set; } = 24;
    public int Atk { get; private set; } = 14;
    public int Xp { get; private set; } = 0;
    public int NextXp => Level * 40;
    public int Gold { get; private set; } = 25;
    public int CrystalsCollected => Items.Count(i => i.IsCrystal && i.Collected);
    public int TotalCrystals => Items.Count(i => i.IsCrystal);
    public int Steps { get; private set; } = 0;
    public int Defeated { get; private set; } = 0;
    public bool Victory => CrystalsCollected >= TotalCrystals;
    public bool GameOver => Hp <= 0;

    // Elder NPC position
    public int ElderX { get; } = 3;
    public int ElderY { get; } = 6;

    // Visual combat effect markers
    public int EffectKind { get; private set; } = 0; // 0=none, 1=slash, 2=fireball, 3=heal
    public int EffectX { get; private set; }
    public int EffectY { get; private set; }
    public int FireEndX { get; private set; }
    public int FireEndY { get; private set; }

    public int StateVersion { get; private set; } = 1;

    public RimbaEngine()
    {
        Reset();
    }

    public void Reset()
    {
        BuildMap();
        Enemies.Clear();
        Items.Clear();
        Log.Clear();

        HeroX = 2; HeroY = 7; Facing = Dir.Right;
        Level = 1; Hp = 60; MaxHp = 60; Mp = 24; MaxMp = 24;
        Atk = 14; Xp = 0; Gold = 25; Steps = 0; Defeated = 0;
        EffectKind = 0;

        Enemies.Add(new EnemyUnit(0, "Lendir Rimba", "Jungle Slime", 5, 4, 24, 6, 22, 18, 0));
        Enemies.Add(new EnemyUnit(1, "Lendir Lumut", "Moss Slime", 6, 8, 26, 6, 24, 20, 0));
        Enemies.Add(new EnemyUnit(2, "Penjaga Batu", "Stone Guardian", 10, 4, 42, 10, 38, 35, 1));
        Enemies.Add(new EnemyUnit(3, "Buto Bayangan", "Shadow Ogre", 11, 7, 48, 12, 45, 45, 2));
        Enemies.Add(new EnemyUnit(4, "Raja Candi", "Temple Lord", 13, 2, 72, 15, 80, 90, 3));

        Items.Add(new MapItem(0, 2, 2, true, "Pusaka Zamrud", "Emerald Relic"));
        Items.Add(new MapItem(1, 13, 8, true, "Pusaka Api", "Flame Relic"));
        Items.Add(new MapItem(2, 14, 2, true, "Pusaka Langit", "Sky Relic"));
        Items.Add(new MapItem(3, 4, 8, false, "Peti Emas", "Gold Chest"));
        Items.Add(new MapItem(4, 10, 1, false, "Peti Kuno", "Ancient Chest"));

        AddLog(I18n.T("Selamat datang di Rimba Nusantara! Kumpulkan 3 Kristal Pusaka.",
                      "Welcome to Nusantara Jungle! Collect 3 Sacred Pusaka Crystals."));
        StateVersion++;
    }

    private void BuildMap()
    {
        string[] rows =
        {
            "TTTTTTTTTTTTTTTT",
            "T.G..GGW..SSCSST",
            "T.G.GGGWS.SSCCST",
            "T..G..GB..SSSSST",
            "T.GG..GW..SS.SST",
            "T.G..GGW..S...GT",
            "T...SGGW..GG..GT",
            "T..G.GGGBGGGG.GT",
            "T..GGGGW..GG.GGT",
            "TTTTTTTTTTTTTTTT",
        };
        for (int y = 0; y < MapH; y++)
        {
            for (int x = 0; x < MapW; x++)
            {
                char ch = rows[y][x];
                Map[x, y] = ch switch
                {
                    'T' => TileKind.Tree,
                    'W' => TileKind.Water,
                    'B' => TileKind.Bridge,
                    'S' => TileKind.Stone,
                    'C' => TileKind.Candi,
                    _ => TileKind.Grass,
                };
            }
        }
        // Sacred Healing Spring
        Map[4, 6] = TileKind.Spring;
        // Clear path around temple
        Map[12, 1] = TileKind.Stone;
        Map[12, 2] = TileKind.Stone;
        Map[13, 2] = TileKind.Stone;
        Map[14, 2] = TileKind.Candi;
        Map[13, 1] = TileKind.Candi;
    }

    public bool IsWalkable(int x, int y)
    {
        if (x < 0 || y < 0 || x >= MapW || y >= MapH) return false;
        var t = Map[x, y];
        return t != TileKind.Tree && t != TileKind.Water;
    }

    public EnemyUnit? EnemyAt(int x, int y) => Enemies.FirstOrDefault(e => e.Alive && e.X == x && e.Y == y);
    public MapItem? ItemAt(int x, int y) => Items.FirstOrDefault(i => !i.Collected && i.X == x && i.Y == y);

    public bool Move(Dir dir)
    {
        if (GameOver) return false;
        Facing = dir;
        EffectKind = 0;
        var (dx, dy) = Delta(dir);
        int nx = HeroX + dx, ny = HeroY + dy;

        if (nx == ElderX && ny == ElderY)
        {
            AddLog(I18n.T($"Tetua: Sisa {TotalCrystals - CrystalsCollected} Kristal Pusaka di seberang sungai & Candi!",
                          $"Elder: {TotalCrystals - CrystalsCollected} Pusaka Crystals remain across the river & Temple!"));
            StateVersion++;
            return true;
        }

        var enemy = EnemyAt(nx, ny);
        if (enemy != null)
        {
            AttackEnemy(enemy, Atk, 1);
            EnemyTurn();
            StateVersion++;
            return true;
        }

        if (!IsWalkable(nx, ny))
        {
            StateVersion++;
            return false;
        }

        HeroX = nx; HeroY = ny;
        Steps++;
        if (Mp < MaxMp && Steps % 3 == 0) Mp++;

        if (Map[HeroX, HeroY] == TileKind.Spring)
        {
            Hp = MaxHp; Mp = MaxMp;
            EffectKind = 3; EffectX = HeroX; EffectY = HeroY;
            AddLog(I18n.T("Mata Air Suci memulihkan penuh HP & MP!", "Sacred Spring fully restores HP & MP!"));
        }

        var item = ItemAt(HeroX, HeroY);
        if (item != null)
        {
            item.Collected = true;
            if (item.IsCrystal)
            {
                Xp += 25;
                CheckLevelUp();
                AddLog(I18n.T($"Menemukan {item.LabelId}! ({CrystalsCollected}/{TotalCrystals})",
                              $"Found {item.LabelEn}! ({CrystalsCollected}/{TotalCrystals})"));
            }
            else
            {
                Gold += 45;
                Hp = Math.Min(MaxHp, Hp + 12);
                AddLog(I18n.T($"Membuka {item.LabelId}: +45 Emas, +12 HP!",
                              $"Opened {item.LabelEn}: +45 Gold, +12 HP!"));
            }
        }

        EnemyTurn();
        StateVersion++;
        return true;
    }

    public bool SwordSlash()
    {
        if (GameOver) return false;
        var (dx, dy) = Delta(Facing);
        int tx = HeroX + dx, ty = HeroY + dy;
        EffectKind = 1; EffectX = tx; EffectY = ty;

        var enemy = EnemyAt(tx, ty) ?? Enemies.FirstOrDefault(e => e.Alive && Math.Abs(e.X - HeroX) + Math.Abs(e.Y - HeroY) == 1);
        if (enemy != null)
        {
            EffectX = enemy.X; EffectY = enemy.Y;
            AttackEnemy(enemy, Atk + 4, 1);
        }
        else
        {
            AddLog(I18n.T("Tebasan Pedang membelah udara rimba.", "Sword slash cuts through the jungle air."));
        }
        EnemyTurn();
        StateVersion++;
        return true;
    }

    public bool CastFireball()
    {
        if (GameOver) return false;
        if (Mp < 6)
        {
            AddLog(I18n.T("MP tidak cukup untuk Bola Api (butuh 6 MP).", "Not enough MP for Fireball (needs 6 MP)."));
            StateVersion++;
            return false;
        }
        Mp -= 6;
        var (dx, dy) = Delta(Facing);
        EffectKind = 2; EffectX = HeroX; EffectY = HeroY;
        int ex = HeroX, ey = HeroY;
        EnemyUnit? hit = null;
        for (int step = 1; step <= 4; step++)
        {
            int cx = HeroX + dx * step, cy = HeroY + dy * step;
            if (cx < 0 || cy < 0 || cx >= MapW || cy >= MapH || Map[cx, cy] == TileKind.Tree) break;
            ex = cx; ey = cy;
            hit = EnemyAt(cx, cy);
            if (hit != null) break;
        }
        FireEndX = ex; FireEndY = ey;
        if (hit != null)
        {
            AttackEnemy(hit, Atk + 10, 2);
        }
        else
        {
            AddLog(I18n.T("Bola Api melesat membakar semak!", "Fireball blazes across the clearing!"));
        }
        EnemyTurn();
        StateVersion++;
        return true;
    }

    public bool CastHeal()
    {
        if (GameOver) return false;
        if (Mp < 8)
        {
            AddLog(I18n.T("MP tidak cukup untuk Pulih (butuh 8 MP).", "Not enough MP for Heal (needs 8 MP)."));
            StateVersion++;
            return false;
        }
        Mp -= 8;
        int gain = Math.Min(MaxHp - Hp, 28);
        Hp += gain;
        EffectKind = 3; EffectX = HeroX; EffectY = HeroY;
        AddLog(I18n.T($"Mantra Pulih memulihkan +{gain} HP!", $"Heal spell restores +{gain} HP!"));
        StateVersion++;
        return true;
    }

    private void AttackEnemy(EnemyUnit e, int dmg, int effKind)
    {
        e.Hp = Math.Max(0, e.Hp - dmg);
        EffectKind = effKind;
        if (effKind == 1) { EffectX = e.X; EffectY = e.Y; }
        if (e.Hp == 0)
        {
            Defeated++;
            Xp += e.XpReward;
            Gold += e.GoldReward;
            AddLog(I18n.T($"{e.Name} kalah! +{e.XpReward} XP, +{e.GoldReward} Emas.",
                          $"{e.Name} defeated! +{e.XpReward} XP, +{e.GoldReward} Gold."));
            CheckLevelUp();
        }
        else
        {
            AddLog(I18n.T($"Menyerang {e.Name} (-{dmg} HP, sisa {e.Hp}/{e.MaxHp}).",
                          $"Hit {e.Name} (-{dmg} HP, {e.Hp}/{e.MaxHp} left)."));
        }
    }

    private void CheckLevelUp()
    {
        while (Xp >= NextXp)
        {
            Xp -= NextXp;
            Level++;
            MaxHp += 12;
            Hp = MaxHp;
            MaxMp += 6;
            Mp = MaxMp;
            Atk += 4;
            AddLog(I18n.T($"NAIK LEVEL {Level}! HP {MaxHp}, ATK {Atk}!",
                          $"LEVEL UP {Level}! HP {MaxHp}, ATK {Atk}!"));
        }
    }

    private void EnemyTurn()
    {
        foreach (var e in Enemies)
        {
            if (!e.Alive) continue;
            int dist = Math.Abs(e.X - HeroX) + Math.Abs(e.Y - HeroY);
            if (dist == 1)
            {
                int dmg = Math.Max(2, e.Atk - Level);
                Hp = Math.Max(0, Hp - dmg);
                AddLog(I18n.T($"{e.Name} membalas (-{dmg} HP)!", $"{e.Name} strikes back (-{dmg} HP)!"));
            }
            else if (dist <= 3)
            {
                int sx = Math.Sign(HeroX - e.X);
                int sy = Math.Sign(HeroY - e.Y);
                if (sx != 0 && IsWalkable(e.X + sx, e.Y) && EnemyAt(e.X + sx, e.Y) == null && !(e.X + sx == HeroX && e.Y == HeroY))
                    e.X += sx;
                else if (sy != 0 && IsWalkable(e.X, e.Y + sy) && EnemyAt(e.X, e.Y + sy) == null && !(e.X == HeroX && e.Y + sy == HeroY))
                    e.Y += sy;
            }
        }
    }

    public void LoadDemoQuest()
    {
        Reset();
        Level = 3; MaxHp = 84; Hp = 72; MaxMp = 36; Mp = 28; Atk = 22; Xp = 65; Gold = 148;
        Steps = 34; Defeated = 2;
        HeroX = 10; HeroY = 3; Facing = Dir.Right;
        Items[0].Collected = true; // Pusaka Zamrud
        Items[1].Collected = true; // Pusaka Api
        Items[3].Collected = true; // Gold chest
        Enemies[0].Hp = 0; // Slime defeated
        Enemies[1].Hp = 0; // Moss slime defeated
        Enemies[2].X = 11; Enemies[2].Y = 3; Enemies[2].Hp = 18; // Stone Guardian mid-fight
        EffectKind = 2; EffectX = 10; EffectY = 3; FireEndX = 11; FireEndY = 3;
        Log.Clear();
        AddLog(I18n.T("Menemukan Pusaka Zamrud & Pusaka Api (2/3)!", "Found Emerald & Flame Relics (2/3)!"));
        AddLog(I18n.T("NAIK LEVEL 3! Memasuki pelataran Candi Kuno.", "LEVEL UP 3! Entered the Ancient Temple court."));
        AddLog(I18n.T("Bola Api menghantam Penjaga Batu (-32 HP, sisa 18/42)!", "Fireball hits Stone Guardian (-32 HP, 18/42 left)!"));
        StateVersion++;
    }

    public string SaveState()
    {
        var sb = new StringBuilder();
        sb.AppendLine("RMQ1");
        sb.AppendLine($"HERO|{HeroX}|{HeroY}|{(int)Facing}|{Level}|{Hp}|{MaxHp}|{Mp}|{MaxMp}|{Atk}|{Xp}|{Gold}|{Steps}|{Defeated}");
        sb.AppendLine("ITEMS|" + string.Join(",", Items.Select(i => i.Collected ? "1" : "0")));
        sb.AppendLine("ENEMIES|" + string.Join(";", Enemies.Select(e => $"{e.X},{e.Y},{e.Hp}")));
        return sb.ToString();
    }

    public bool LoadState(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var lines = text.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 4 || lines[0] != "RMQ1") return false;
        try
        {
            var h = lines[1].Split('|');
            if (h.Length < 14 || h[0] != "HERO") return false;
            HeroX = int.Parse(h[1], CultureInfo.InvariantCulture);
            HeroY = int.Parse(h[2], CultureInfo.InvariantCulture);
            Facing = (Dir)int.Parse(h[3], CultureInfo.InvariantCulture);
            Level = int.Parse(h[4], CultureInfo.InvariantCulture);
            Hp = int.Parse(h[5], CultureInfo.InvariantCulture);
            MaxHp = int.Parse(h[6], CultureInfo.InvariantCulture);
            Mp = int.Parse(h[7], CultureInfo.InvariantCulture);
            MaxMp = int.Parse(h[8], CultureInfo.InvariantCulture);
            Atk = int.Parse(h[9], CultureInfo.InvariantCulture);
            Xp = int.Parse(h[10], CultureInfo.InvariantCulture);
            Gold = int.Parse(h[11], CultureInfo.InvariantCulture);
            Steps = int.Parse(h[12], CultureInfo.InvariantCulture);
            Defeated = int.Parse(h[13], CultureInfo.InvariantCulture);

            var it = lines[2].Split('|')[1].Split(',');
            for (int i = 0; i < Math.Min(it.Length, Items.Count); i++)
                Items[i].Collected = it[i] == "1";

            var en = lines[3].Split('|')[1].Split(';');
            for (int i = 0; i < Math.Min(en.Length, Enemies.Count); i++)
            {
                var p = en[i].Split(',');
                Enemies[i].X = int.Parse(p[0], CultureInfo.InvariantCulture);
                Enemies[i].Y = int.Parse(p[1], CultureInfo.InvariantCulture);
                Enemies[i].Hp = int.Parse(p[2], CultureInfo.InvariantCulture);
            }
            StateVersion++;
            return true;
        }
        catch { return false; }
    }

    private void AddLog(string msg)
    {
        Log.Add(msg);
        if (Log.Count > 6) Log.RemoveAt(0);
    }

    private static (int dx, int dy) Delta(Dir d) => d switch
    {
        Dir.Up => (0, -1),
        Dir.Down => (0, 1),
        Dir.Left => (-1, 0),
        _ => (1, 0),
    };
}
