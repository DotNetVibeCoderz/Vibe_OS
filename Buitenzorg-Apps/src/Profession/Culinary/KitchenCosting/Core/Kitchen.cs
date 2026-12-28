namespace KitchenCosting.Core;

public record Ingredient(string Name, int Grams, int PriceKg, int Stock);
public record Ticket(int Id, string Dish, int Portions, int Price, int Cost, int Stage);

public sealed class Kitchen
{
    public string Name = "Nasi ayam";
    public int Price = 25000;
    public int Serial;
    public List<Ingredient> Items = new()
    {
        new("Beras",100,16000,5000), new("Ayam",120,42000,3000),
        new("Sayur",80,18000,2400), new("Bumbu",20,56000,500)
    };
    public List<Ticket> Queue = new();
    public int UnitCost => (int)Math.Round(Items.Sum(i => (long)i.Grams * i.PriceKg) / 1000.0, MidpointRounding.AwayFromZero);
    public double FoodCost => UnitCost * 100.0 / Price;
    public int Capacity => Items.Where(i => i.Grams > 0).Select(i => i.Stock / i.Grams).DefaultIfEmpty(0).Min();
    readonly string path;

    public Kitchen(string dir)
    {
        Directory.CreateDirectory(dir);
        path = Path.Combine(dir,"KITCHEN.DB");
        if (!File.Exists(path)) return;
        var tables = Sqlite3File.Read(path);
        var recipe = tables["recipe"][0].Values;
        Name = (string)recipe[0]!;
        Price = Convert.ToInt32(recipe[1]);
        Serial = Convert.ToInt32(recipe[2]);
        Items.Clear();
        foreach (var row in tables["ingredients"])
        {
            var a = row.Values;
            Items.Add(new Ingredient((string)a[0]!,Convert.ToInt32(a[1]),Convert.ToInt32(a[2]),Convert.ToInt32(a[3])));
        }
        foreach (var row in tables["orders"])
        {
            var a = row.Values;
            Queue.Add(new Ticket((int)row.RowId,(string)a[0]!,Convert.ToInt32(a[1]),Convert.ToInt32(a[2]),Convert.ToInt32(a[3]),Convert.ToInt32(a[4])));
        }
    }

    public void Save()
    {
        var recipe = new Sqlite3File.TableDef { Name = "recipe", CreateSql = "CREATE TABLE recipe(dish TEXT, price INTEGER, serial INTEGER)" };
        recipe.Rows.Add((1,new object?[] { Name,Price,Serial }));
        var ingredients = new Sqlite3File.TableDef { Name = "ingredients", CreateSql = "CREATE TABLE ingredients(name TEXT, grams INTEGER, price_kg INTEGER, stock INTEGER)" };
        foreach (var i in Items) ingredients.Rows.Add((ingredients.Rows.Count+1,new object?[] { i.Name,i.Grams,i.PriceKg,i.Stock }));
        var orders = new Sqlite3File.TableDef { Name = "orders", CreateSql = "CREATE TABLE orders(dish TEXT, portions INTEGER, price INTEGER, cost INTEGER, stage INTEGER)" };
        foreach (var t in Queue) orders.Rows.Add((t.Id,new object?[] { t.Dish,t.Portions,t.Price,t.Cost,t.Stage }));
        string tmp = Path.ChangeExtension(path,"TMP");
        Sqlite3File.Write(tmp,new[] { recipe,ingredients,orders });
        File.Move(tmp,path,true);
    }

    public bool Order(int portions)
    {
        if (portions < 1 || portions > 999 || portions > Capacity || Queue.Count >= 64) return false;
        var before = Items;
        var ticket = new Ticket(Serial+1,Name,portions,Price,UnitCost,0);
        Items = Items.Select(i => i with { Stock = i.Stock - i.Grams * portions }).ToList();
        Queue.Add(ticket);
        Serial++;
        try { Save(); }
        catch { Serial--; Queue.RemoveAt(Queue.Count-1); Items = before; throw; }
        return true;
    }

    public void Advance(int i)
    {
        var before = Queue.ToList();
        if (Queue[i].Stage == 2) Queue.RemoveAt(i);
        else Queue[i] = Queue[i] with { Stage = Queue[i].Stage + 1 };
        try { Save(); }
        catch { Queue = before; throw; }
    }
}
