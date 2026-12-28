namespace ContainerLoad3D.Core;

public record Bay(int L, int W, int H, int Limit, int Front, int Rear);
public record Cargo(int L, int W, int H, int Kg, int Count);
public record Box(int Id, int X, int Y, int Z, int L, int W, int H, int Kg)
{
    public int Volume => L * W * H;
}

public static class Planner
{
    // Illustrative dimensions in cm, payload in kg, supports measured from the front.
    public static readonly Bay[] Vehicles =
    {
        new(590, 235, 239, 22000, 45, 545),
        new(1203, 235, 239, 25000, 100, 1103),
        new(420, 200, 205, 3500, 40, 355)
    };

    public static Cargo[] Example() => new Cargo[]
    {
        new(110, 90, 85, 210, 12),
        new(75, 65, 60, 65, 18),
        new(60, 45, 40, 22, 24)
    };

    public static List<Box> Solve(Bay bay, Cargo[] cargo)
    {
        if (cargo.Any(c => c.L <= 0 || c.W <= 0 || c.H <= 0 || c.Kg <= 0 || c.Count < 0))
            throw new ArgumentException("Invalid cargo");
        var best = new List<Box>();
        int bestVolume = 0;
        var ids = Enumerable.Range(0, cargo.Length);
        foreach (var order in new[] { ids, ids.OrderByDescending(i => (long)cargo[i].L * cargo[i].W * cargo[i].H),
                                       ids.OrderBy(i => cargo[i].Kg) })
        foreach (bool splitLength in new[] { false, true })
        foreach (bool rotateFirst in new[] { false, true })
        {
            var spaces = new List<Box> { new(-1, 0, 0, 0, bay.L, bay.W, bay.H, 0) };
            var plan = new List<Box>();
            int weight = 0;
            foreach (int id in order)
            {
                var c = cargo[id];
                for (int n = 0; n < c.Count && c.Kg <= bay.Limit - weight; n++)
                {
                    int index = -1, l = 0, w = 0;
                    for (int j = 0; j < spaces.Count; j++)
                    {
                        var s = spaces[j];
                        if (s.H < c.H) continue;
                        if (index >= 0 && (s.X > spaces[index].X ||
                            (s.X == spaces[index].X && s.Volume >= spaces[index].Volume))) continue;
                        bool normal = c.L <= s.L && c.W <= s.W;
                        bool rotated = c.W <= s.L && c.L <= s.W;
                        if (!normal && !rotated) continue;
                        bool turn = rotated && (rotateFirst || !normal);
                        index = j;
                        l = turn ? c.W : c.L;
                        w = turn ? c.L : c.W;
                    }
                    if (index < 0) break;
                    var a = spaces[index];
                    spaces.RemoveAt(index);
                    plan.Add(new Box(id, a.X, a.Y, a.Z, l, w, c.H, c.Kg));
                    weight += c.Kg;
                    // Partition the remainder. The upper space never overhangs its supporting box.
                    if (a.H > c.H) spaces.Add(a with { Z = a.Z + c.H, H = a.H - c.H, L = l, W = w });
                    if (a.L > l) spaces.Add(a with { X = a.X + l, L = a.L - l, W = splitLength ? a.W : w });
                    if (a.W > w) spaces.Add(a with { Y = a.Y + w, W = a.W - w, L = splitLength ? l : a.L });
                }
            }
            int volume = plan.Sum(b => b.Volume);
            if (volume > bestVolume || volume == bestVolume && plan.Count > best.Count)
            {
                best = plan;
                bestVolume = volume;
            }
        }
        if (best.Count == 0) return best;
        int shift = (bay.L - best.Max(b => b.X + b.L)) / 2;
        return best.OrderBy(b => b.X).ThenBy(b => b.Z).ThenBy(b => b.Y)
                   .Select(b => b with { X = b.X + shift }).ToList();
    }

    public static (double Front, double Rear) Reactions(Bay vehicle, IEnumerable<Box> boxes)
    {
        double mass = 0, moment = 0;
        foreach (var b in boxes)
        {
            mass += b.Kg;
            moment += b.Kg * (b.X + b.L / 2.0 - vehicle.Front);
        }
        double rear = moment / (vehicle.Rear - vehicle.Front);
        return (mass - rear, rear);
    }
}
