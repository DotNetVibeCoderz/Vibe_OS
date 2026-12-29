using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace KitchenCosting.Core;

public record Ingredient(string Name, int Grams, int PriceKg, int StockGrams, int ParGrams = 1500, int YieldPct = 92)
{
    public int EffectiveGrams => (int)Math.Ceiling(Grams * 100.0 / Math.Max(40, YieldPct));
    public int LineCost => (int)Math.Round((long)EffectiveGrams * PriceKg / 1000.0, MidpointRounding.AwayFromZero);
    public bool LowStock => StockGrams < ParGrams;
}

public record DishRecipe(
    string Id,
    string NameId,
    string NameEn,
    string Category,
    int SellingPrice,
    int DailySales,
    List<Ingredient> Ingredients)
{
    public int UnitCost => Ingredients.Sum(i => i.LineCost);
    public int ContributionMargin => SellingPrice - UnitCost;
    public double FoodCostPct => SellingPrice > 0 ? Math.Round(UnitCost * 100.0 / SellingPrice, 1) : 0;
    public int MaxPortions => Ingredients.Where(i => i.EffectiveGrams > 0).Select(i => i.StockGrams / i.EffectiveGrams).DefaultIfEmpty(0).Min();
    public long DailyRevenue => (long)SellingPrice * DailySales;
    public long DailyProfit => (long)ContributionMargin * DailySales;
}

public record KdsTicket(int Id, string DishId, string DishName, int Portions, int Price, int Cost, int Stage, int ElapsedMin, string TableNo);

public sealed class Kitchen
{
    public List<DishRecipe> Recipes { get; } = new();
    public List<KdsTicket> Queue { get; } = new();
    public int SelectedRecipeIdx { get; set; }
    public int ScalePortions { get; set; } = 10;
    public int Serial { get; private set; } = 104;
    public int StateVersion { get; private set; } = 1;
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "KITCHEN.DB");

    public DishRecipe Current => Recipes[Math.Clamp(SelectedRecipeIdx, 0, Math.Max(0, Recipes.Count - 1))];

    // Compatibility properties used by legacy callers/tests
    public string Name => Current.NameId;
    public int Price { get => Current.SellingPrice; set => UpdateCurrentPrice(value); }
    public int UnitCost => Current.UnitCost;
    public double FoodCost => Current.FoodCostPct;
    public int Capacity => Current.MaxPortions;

    public Kitchen(string dir)
    {
        DataDir = dir;
        Directory.CreateDirectory(dir);
        SeedDefaultMenu();
        if (File.Exists(DbPath)) TryLoad();
        else Save();
    }

    void SeedDefaultMenu()
    {
        Recipes.Clear();
        Recipes.Add(new DishRecipe("M01", "Nasi Ayam Bakar Madu", "Honey Grilled Chicken Rice", "Main", 36000, 48, new List<Ingredient>
        {
            new("Ayam Fillet Paha", 145, 44000, 6800, 2000, 88),
            new("Beras Pandan Wangi", 120, 16500, 12000, 3000, 100),
            new("Madu & Kecap Bakar", 28, 72000, 1800, 800, 96),
            new("Lalapan & Sambal Terasi", 65, 22000, 2600, 1000, 85),
            new("Kemasan & Minyak", 20, 35000, 3500, 1000, 100),
        }));
        Recipes.Add(new DishRecipe("M02", "Sate Maranggi Purwakarta", "Maranggi Beef Satay", "Grill", 48000, 26, new List<Ingredient>
        {
            new("Daging Sapi Has Dalam", 130, 128000, 3400, 2500, 90),
            new("Bumbu Ketumbar & Asam", 25, 48000, 1400, 600, 95),
            new("Lontong Daun Pisang", 140, 14000, 5200, 1500, 100),
            new("Sambal Tomat Segar", 50, 24000, 1900, 800, 90),
        }));
        Recipes.Add(new DishRecipe("M03", "Kopi Susu Gula Aren", "Palm Sugar Iced Latte", "Cafe", 24000, 74, new List<Ingredient>
        {
            new("Espresso Arabika Gayo", 18, 220000, 2200, 800, 98),
            new("Susu Segar Full Cream", 130, 21000, 8400, 3000, 98),
            new("Sirup Gula Aren Organik", 32, 46000, 2600, 1000, 100),
            new("Es Kristal & Cup 14oz", 15, 65000, 4000, 1200, 100),
        }));
        Recipes.Add(new DishRecipe("M04", "Soto Mie Bogor Spesial", "Bogor Noodle Beef Soto", "Soup", 30000, 58, new List<Ingredient>
        {
            new("Tetelan & Daging Sandung", 90, 92000, 2100, 2500, 86),
            new("Mie Kuning & Bihun", 110, 19000, 5600, 1800, 100),
            new("Risol Bihun & Kol", 75, 28000, 3200, 1200, 92),
            new("Kaldu Rempah & Emping", 45, 52000, 1900, 1000, 95),
        }));
        Recipes.Add(new DishRecipe("M05", "Croissant Almond Matcha", "Matcha Almond Croissant", "Bakery", 34000, 15, new List<Ingredient>
        {
            new("Tepung & Butter Normandy", 95, 118000, 1200, 1800, 92),
            new("Bubuk Matcha Uji Grade", 12, 340000, 480, 400, 96),
            new("Almond Slice Panggang", 22, 165000, 900, 500, 98),
        }));

        Queue.Clear();
        Queue.Add(new KdsTicket(101, "M01", "Nasi Ayam Bakar Madu", 3, 36000, Recipes[0].UnitCost, 1, 9, "Meja 04"));
        Queue.Add(new KdsTicket(102, "M03", "Kopi Susu Gula Aren", 4, 24000, Recipes[2].UnitCost, 2, 4, "Takeaway"));
        Queue.Add(new KdsTicket(103, "M02", "Sate Maranggi Purwakarta", 2, 48000, Recipes[1].UnitCost, 0, 2, "Meja 07"));
        Queue.Add(new KdsTicket(104, "M04", "Soto Mie Bogor Spesial", 2, 30000, Recipes[3].UnitCost, 1, 12, "Meja 02"));
    }

    public string MenuMatrixClass(DishRecipe r)
    {
        double avgSales = Recipes.Average(x => x.DailySales);
        double avgMargin = Recipes.Average(x => x.ContributionMargin);
        bool highPop = r.DailySales >= avgSales;
        bool highProfit = r.ContributionMargin >= avgMargin;
        if (highPop && highProfit) return "STAR";
        if (highPop && !highProfit) return "PLOWHORSE";
        if (!highPop && highProfit) return "PUZZLE";
        return "DOG";
    }

    public double AvgFoodCostPct => Recipes.Count == 0 ? 0 : Math.Round(Recipes.Average(r => r.FoodCostPct), 1);
    public long TotalDailyRevenue => Recipes.Sum(r => r.DailyRevenue);
    public long TotalDailyProfit => Recipes.Sum(r => r.DailyProfit);
    public int LowStockCount => Recipes.SelectMany(r => r.Ingredients).Count(i => i.LowStock);

    public void UpdateCurrentPrice(int newPrice)
    {
        int clamped = Math.Clamp(newPrice, 5000, 500000);
        Recipes[SelectedRecipeIdx] = Current with { SellingPrice = clamped };
        StateVersion++;
        Save();
    }

    public void AdjustIngredientGrams(int ingIdx, int deltaGrams)
    {
        var list = Current.Ingredients;
        if (ingIdx < 0 || ingIdx >= list.Count) return;
        var cur = list[ingIdx];
        list[ingIdx] = cur with { Grams = Math.Clamp(cur.Grams + deltaGrams, 5, 1000) };
        StateVersion++;
        Save();
    }

    public void RestockCurrentRecipe(int addGrams = 2000)
    {
        var list = Current.Ingredients;
        for (int i = 0; i < list.Count; i++)
            list[i] = list[i] with { StockGrams = Math.Min(50000, list[i].StockGrams + addGrams) };
        StateVersion++;
        Save();
    }

    public bool Order(int portions, string tableNo = "Meja 09")
    {
        var r = Current;
        if (portions < 1 || portions > 999 || portions > r.MaxPortions || Queue.Count >= 64) return false;
        for (int i = 0; i < r.Ingredients.Count; i++)
        {
            var ing = r.Ingredients[i];
            r.Ingredients[i] = ing with { StockGrams = ing.StockGrams - ing.EffectiveGrams * portions };
        }
        Serial++;
        Queue.Add(new KdsTicket(Serial, r.Id, r.NameId, portions, r.SellingPrice, r.UnitCost, 0, 1, tableNo));
        StateVersion++;
        Save();
        return true;
    }

    public void Advance(int idx)
    {
        if (idx < 0 || idx >= Queue.Count) return;
        if (Queue[idx].Stage >= 2) Queue.RemoveAt(idx);
        else Queue[idx] = Queue[idx] with { Stage = Queue[idx].Stage + 1, ElapsedMin = Queue[idx].ElapsedMin + 3 };
        StateVersion++;
        Save();
    }

    public void Save()
    {
        var tRec = new Sqlite3File.TableDef
        {
            Name = "recipes",
            CreateSql = "CREATE TABLE recipes(id TEXT, name_id TEXT, name_en TEXT, category TEXT, price INTEGER, daily_sales INTEGER)"
        };
        var tIng = new Sqlite3File.TableDef
        {
            Name = "ingredients",
            CreateSql = "CREATE TABLE ingredients(dish_id TEXT, name TEXT, grams INTEGER, price_kg INTEGER, stock INTEGER, par INTEGER, yield_pct INTEGER)"
        };
        var tOrd = new Sqlite3File.TableDef
        {
            Name = "orders",
            CreateSql = "CREATE TABLE orders(dish_id TEXT, dish TEXT, portions INTEGER, price INTEGER, cost INTEGER, stage INTEGER, elapsed INTEGER, table_no TEXT)"
        };
        int rid = 1, iid = 1;
        foreach (var r in Recipes)
        {
            tRec.Rows.Add((rid++, new object?[] { r.Id, r.NameId, r.NameEn, r.Category, r.SellingPrice, r.DailySales }));
            foreach (var ing in r.Ingredients)
                tIng.Rows.Add((iid++, new object?[] { r.Id, ing.Name, ing.Grams, ing.PriceKg, ing.StockGrams, ing.ParGrams, ing.YieldPct }));
        }
        foreach (var t in Queue)
            tOrd.Rows.Add((t.Id, new object?[] { t.DishId, t.DishName, t.Portions, t.Price, t.Cost, t.Stage, t.ElapsedMin, t.TableNo }));

        string tmp = Path.ChangeExtension(DbPath, "TMP");
        Sqlite3File.Write(tmp, new[] { tRec, tIng, tOrd });
        File.Move(tmp, DbPath, true);
    }

    void TryLoad()
    {
        try
        {
            var tables = Sqlite3File.Read(DbPath);
            if (!tables.ContainsKey("recipes") || tables["recipes"].Count == 0) return;
            var ingByDish = new Dictionary<string, List<Ingredient>>();
            if (tables.TryGetValue("ingredients", out var ingRows))
            {
                foreach (var row in ingRows)
                {
                    var a = row.Values;
                    string did = (string)a[0]!;
                    if (!ingByDish.TryGetValue(did, out var list)) ingByDish[did] = list = new();
                    list.Add(new Ingredient((string)a[1]!, Convert.ToInt32(a[2]), Convert.ToInt32(a[3]), Convert.ToInt32(a[4]), Convert.ToInt32(a[5]), Convert.ToInt32(a[6])));
                }
            }
            Recipes.Clear();
            foreach (var row in tables["recipes"])
            {
                var a = row.Values;
                string did = (string)a[0]!;
                Recipes.Add(new DishRecipe(did, (string)a[1]!, (string)a[2]!, (string)a[3]!, Convert.ToInt32(a[4]), Convert.ToInt32(a[5]),
                    ingByDish.TryGetValue(did, out var l) ? l : new List<Ingredient>()));
            }
            Queue.Clear();
            if (tables.TryGetValue("orders", out var ordRows))
            {
                foreach (var row in ordRows)
                {
                    var a = row.Values;
                    int tid = (int)row.RowId;
                    if (tid > Serial) Serial = tid;
                    Queue.Add(new KdsTicket(tid, (string)a[0]!, (string)a[1]!, Convert.ToInt32(a[2]), Convert.ToInt32(a[3]), Convert.ToInt32(a[4]), Convert.ToInt32(a[5]), Convert.ToInt32(a[6]), (string)a[7]!));
                }
            }
        }
        catch { SeedDefaultMenu(); }
    }

    public string ExportCsv()
    {
        string path = Path.Combine(DataDir, "KITCHEN_MENU_COSTING.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("DishID,DishName,Category,SellingPriceIDR,UnitCostHPP,FoodCostPct,MarginIDR,DailySales,MatrixClass,MaxPortions");
        foreach (var r in Recipes)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},\"{1}\",{2},{3},{4},{5:F1},{6},{7},{8},{9}",
                r.Id, r.NameId, r.Category, r.SellingPrice, r.UnitCost, r.FoodCostPct, r.ContributionMargin, r.DailySales, MenuMatrixClass(r), r.MaxPortions));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public static string FormatRp(long v) => "Rp " + v.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
}
