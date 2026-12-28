namespace GudangWMS.Core;

public sealed class Warehouse
{
    public record Item(string Code, string Id, string En, int Initial, int Minimum);
    public record Move(string Time, int Rack, string Kind, int Delta, int Balance);
    public readonly Item[] Items =
    {
        new("88001","Karton S","Box S",72,20), new("88002","Karton M","Box M",8,15),
        new("88003","Karton L","Box L",40,10), new("88004","Lakban","Tape",28,12),
        new("88005","Label","Labels",120,30), new("88006","Tali","Twine",10,10),
        new("88007","Amplop","Envelopes",85,25), new("88008","Palet","Pallets",15,8),
        new("88009","Plastik","Wrap",32,12), new("88010","Busa","Foam",48,10),
        new("88011","Segel","Seals",90,20), new("88012","Kertas","Paper",12,5)
    };
    public readonly int[] Stock;
    public readonly List<Move> History = new();
    readonly string path;

    public Warehouse(string directory)
    {
        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, "GUDANG.DB");
        Stock = Items.Select(i => i.Initial).ToArray();
        if (!File.Exists(path)) return;
        var tables = Sqlite3File.Read(path);
        if (tables.Count == 0) throw new InvalidDataException();
        for (int n = 0; n < tables.Count; n++)
        {
            foreach (var row in tables["moves" + n])
            {
                var v = row.Values;
                int index = Find((string)v[1]!);
                int delta = Convert.ToInt32(v[3]), balance = Convert.ToInt32(v[4]);
                if (index < 0 || Stock[index] + delta != balance) throw new InvalidDataException();
                History.Add(new Move((string)v[0]!, index, (string)v[2]!, delta, balance));
                Stock[index] = balance;
            }
        }
    }

    public int Find(string barcode) => Array.FindIndex(Items, i => i.Code == barcode);
    public bool Low(int index) => Stock[index] <= Items[index].Minimum;
    public static string Position(int i) => "ABC"[i / 4] + "0" + (1 + i % 4);

    public bool Post(int index, string kind, int amount)
    {
        if (amount < 0 || amount > 99999 || (amount == 0 && kind != "COUNT")) return false;
        int balance = kind switch
        {
            "IN" => Stock[index] + amount,
            "OUT" => Stock[index] - amount,
            "COUNT" => amount,
            _ => -1
        };
        if (balance < 0 || balance > 99999) return false;
        var entry = new Move(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"), index, kind,
                             balance - Stock[index], balance);
        // One leaf page per table in the managed SQLite writer.
        var tables = new List<Sqlite3File.TableDef>();
        int i = 0;
        foreach (var m in History.Append(entry))
        {
            if (i % 200 == 0)
            {
                string name = "moves" + tables.Count;
                tables.Add(new Sqlite3File.TableDef
                {
                    Name = name,
                    CreateSql = $"CREATE TABLE {name}(utc TEXT, barcode TEXT, kind TEXT, delta INTEGER, balance INTEGER)"
                });
            }
            tables[^1].Rows.Add((++i, new object?[] { m.Time, Items[m.Rack].Code, m.Kind, m.Delta, m.Balance }));
        }
        string temp = Path.ChangeExtension(path, "TMP");
        Sqlite3File.Write(temp, tables);
        File.Move(temp, path, true);
        History.Add(entry);
        Stock[index] = balance;
        return true;
    }
}
