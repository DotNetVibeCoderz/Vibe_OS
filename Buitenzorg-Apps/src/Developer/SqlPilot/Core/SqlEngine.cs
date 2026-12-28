using System.Text;

namespace SqlPilot;

internal sealed record OrderRow(int Id, string City, string Product, int Qty, int TotalK);
internal sealed record QueryResult(string Sql, string Plan, string[] Columns, List<string[]> Rows, bool Blocked, string GuardReason);

internal static class SqlEngine
{
    internal static readonly OrderRow[] Orders =
    {
        new(101, "Bogor",      "Kopi Arabika", 12, 420),
        new(102, "Jakarta",    "Teh Hijau",    25, 500),
        new(103, "Bandung",    "Kopi Arabika", 18, 630),
        new(104, "Bogor",      "Madu Hutan",    9, 540),
        new(105, "Yogyakarta", "Batik Tulis",   4, 880),
        new(106, "Jakarta",    "Madu Hutan",   15, 900),
        new(107, "Surabaya",   "Teh Hijau",    20, 400),
        new(108, "Bogor",      "Batik Tulis",   3, 660),
    };

    static readonly string[] Forbidden = { "DROP ", "DELETE ", "UPDATE ", "INSERT ", "ALTER ", "TRUNCATE ", "REPLACE ", "ATTACH ", "PRAGMA " };

    internal static bool IsReadOnlySafe(string sql, out string reason)
    {
        string up = " " + sql.Trim().ToUpperInvariant() + " ";
        if (!up.TrimStart().StartsWith("SELECT "))
        {
            reason = "Only SELECT queries are permitted in Read-Only Guard.";
            return false;
        }
        foreach (var bad in Forbidden)
            if (up.Contains(bad))
            {
                reason = $"Blocked unsafe SQL keyword: {bad.Trim()}";
                return false;
            }
        reason = "SAFE · READ-ONLY SELECT";
        return true;
    }

    internal static QueryResult RunNaturalQuery(string question)
    {
        string q = question.Trim().ToLowerInvariant();
        if (q.Contains("drop") || q.Contains("delete") || q.Contains("hapus") || q.Contains("update"))
        {
            string unsafeSql = q.Contains("drop") ? "DROP TABLE orders;" : "DELETE FROM orders WHERE city='Bogor';";
            IsReadOnlySafe(unsafeSql, out string why);
            return new QueryResult(unsafeSql, "EXECUTION ABORTED BY READ-ONLY GUARD", new[] { "Status" }, new() { new[] { why } }, true, why);
        }

        if (q.Contains("bogor"))
        {
            var rows = Orders.Where(o => o.City == "Bogor")
                .Select(o => new[] { o.Id.ToString(), o.City, o.Product, o.Qty.ToString(), $"Rp {o.TotalK}k" }).ToList();
            return new QueryResult(
                "SELECT id, city, product, qty, total_k FROM orders WHERE city = 'Bogor' ORDER BY total_k DESC;",
                "SEARCH orders USING INDEX idx_orders_city (city=?) · USE TEMP B-TREE FOR ORDER BY",
                new[] { "ID", "City", "Product", "Qty", "Total" }, rows, false, "SAFE · READ-ONLY");
        }

        if (q.Contains("kota") || q.Contains("city") || q.Contains("group") || q.Contains("total") || q.Contains("omzet"))
        {
            var rows = Orders.GroupBy(o => o.City)
                .Select(g => new { City = g.Key, Cnt = g.Count(), Sum = g.Sum(x => x.TotalK) })
                .OrderByDescending(x => x.Sum)
                .Select(x => new[] { x.City, x.Cnt.ToString(), $"Rp {x.Sum}k" }).ToList();
            return new QueryResult(
                "SELECT city, COUNT(*) AS orders, SUM(total_k) AS revenue_k FROM orders GROUP BY city ORDER BY revenue_k DESC;",
                "SCAN orders · USE TEMP B-TREE FOR GROUP BY · USE TEMP B-TREE FOR ORDER BY",
                new[] { "City", "Orders", "Revenue" }, rows, false, "SAFE · READ-ONLY");
        }

        if (q.Contains("top") || q.Contains("terbesar") || q.Contains("tertinggi") || q.Contains("highest"))
        {
            var rows = Orders.OrderByDescending(o => o.TotalK).Take(4)
                .Select(o => new[] { o.Id.ToString(), o.City, o.Product, $"Rp {o.TotalK}k" }).ToList();
            return new QueryResult(
                "SELECT id, city, product, total_k FROM orders ORDER BY total_k DESC LIMIT 4;",
                "SCAN orders · USE TEMP B-TREE FOR ORDER BY (LIMIT 4)",
                new[] { "ID", "City", "Product", "Total" }, rows, false, "SAFE · READ-ONLY");
        }

        var all = Orders.Take(6)
            .Select(o => new[] { o.Id.ToString(), o.City, o.Product, o.Qty.ToString(), $"Rp {o.TotalK}k" }).ToList();
        return new QueryResult(
            "SELECT id, city, product, qty, total_k FROM orders LIMIT 6;",
            "SCAN orders (sequential leaf-page read · 8 rows total)",
            new[] { "ID", "City", "Product", "Qty", "Total" }, all, false, "SAFE · READ-ONLY");
    }

    internal static string WriteDemoSqlite(string dir)
    {
        Directory.CreateDirectory(dir);
        string dbPath = Path.Combine(dir, "SQLPILOT.DB");
        var tbl = new Sqlite3File.TableDef
        {
            Name = "orders",
            CreateSql = "CREATE TABLE orders (id INTEGER PRIMARY KEY, city TEXT, product TEXT, qty INTEGER, total_k INTEGER)"
        };
        foreach (var o in Orders)
            tbl.Rows.Add((o.Id, new object?[] { o.Id, o.City, o.Product, o.Qty, o.TotalK }));
        Sqlite3File.Write(dbPath, new[] { tbl });
        return dbPath;
    }

    internal static string ExportCsv(QueryResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", r.Columns));
        foreach (var row in r.Rows)
            sb.AppendLine(string.Join(",", row.Select(v => $"\"{v}\"")));
        return sb.ToString();
    }
}
