using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PosKasir.Core;

public sealed class ProductSku
{
    public long Id { get; set; }
    public string Barcode { get; set; } = "";
    public string NameId { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Category { get; set; } = ""; // Beverage, Food, Grocery, Stationery
    public long Price { get; set; }            // IDR
    public int Stock { get; set; }
    public int ColorHex { get; set; }

    public string Name => I18n.IsEn ? NameEn : NameId;
}

public sealed class CartLine
{
    public ProductSku Product { get; init; } = null!;
    public int Qty { get; set; }
    public long LineTotal => Product.Price * Qty;
}

public sealed class SaleRecord
{
    public long Id { get; set; }
    public string ReceiptNo { get; set; } = "";
    public string Timestamp { get; set; } = "";
    public string Cashier { get; set; } = "Rina P.";
    public string PaymentMethod { get; set; } = "QRIS"; // Tunai, QRIS, Debit
    public int ItemCount { get; set; }
    public long Subtotal { get; set; }
    public long Discount { get; set; }
    public long Tax { get; set; }
    public long Total { get; set; }
    public long Tendered { get; set; }
    public long Change { get; set; }
    public string Summary { get; set; } = "";
}

public sealed class PosEngine
{
    public List<ProductSku> Catalog { get; } = new();
    public List<CartLine> Cart { get; } = new();
    public List<SaleRecord> Sales { get; } = new();

    public string ActiveCategory { get; set; } = "ALL";
    public int DiscountPercent { get; set; } = 0; // 0, 5, 10
    public string PaymentMethod { get; set; } = "QRIS"; // Tunai, QRIS, Debit
    public long CashTendered { get; set; } = 0;
    public string CashierName { get; set; } = "Rina P. (Shift A)";
    public string StoreName { get; set; } = "Buitenzorg Mart · Bogor";
    public string LastScanFeedback { get; set; } = "";
    public SaleRecord? LastReceipt { get; private set; }
    public int StateVersion { get; private set; }

    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "POSKASIR.DB");

    public PosEngine(string? dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        SeedDefaultCatalog();
        SeedDefaultShiftSales();
        if (File.Exists(DbPath))
            TryLoadSqlite();
        LastReceipt = Sales.LastOrDefault();
    }

    public static string DefaultDataDir()
    {
        try
        {
            if (Directory.Exists("/disk"))
            {
                string d = "/disk/POSKASIR";
                Directory.CreateDirectory(d);
                return d;
            }
        }
        catch { }
        string local = Path.Combine(Path.GetTempPath(), "buitenzorg_poskasir");
        Directory.CreateDirectory(local);
        return local;
    }

    void SeedDefaultCatalog()
    {
        Catalog.Clear();
        Catalog.AddRange(new[]
        {
            new ProductSku { Id = 1,  Barcode = "8991001001", NameId = "Kopi Susu Bogor 250ml",   NameEn = "Bogor Iced Latte 250ml",   Category = "Beverage",   Price = 18000, Stock = 42, ColorHex = 0x10B981 },
            new ProductSku { Id = 2,  Barcode = "8991001002", NameId = "Teh Melati Dingin 350ml", NameEn = "Jasmine Iced Tea 350ml",   Category = "Beverage",   Price = 8500,  Stock = 65, ColorHex = 0x38BDF8 },
            new ProductSku { Id = 3,  Barcode = "8991001003", NameId = "Air Mineral 600ml",       NameEn = "Mineral Water 600ml",      Category = "Beverage",   Price = 4500,  Stock = 96, ColorHex = 0x0EA5E9 },
            new ProductSku { Id = 4,  Barcode = "8991002001", NameId = "Roti Unyil Cokelat 4pc",  NameEn = "Bogor Mini Brioche 4pc",   Category = "Food",       Price = 16000, Stock = 28, ColorHex = 0xF59E0B },
            new ProductSku { Id = 5,  Barcode = "8991002002", NameId = "Onigiri Tuna Pedas",      NameEn = "Spicy Tuna Onigiri",       Category = "Food",       Price = 14000, Stock = 34, ColorHex = 0xEF4444 },
            new ProductSku { Id = 6,  Barcode = "8991002003", NameId = "Keripik Talas Original",  NameEn = "Bogor Taro Chips 120g",    Category = "Food",       Price = 22000, Stock = 24, ColorHex = 0xA855F7 },
            new ProductSku { Id = 7,  Barcode = "8991003001", NameId = "Beras Pandan Wangi 5kg",  NameEn = "Fragrant Rice 5kg",        Category = "Grocery",    Price = 74500, Stock = 18, ColorHex = 0x14B8A6 },
            new ProductSku { Id = 8,  Barcode = "8991003002", NameId = "Minyak Goreng 1 Liter",   NameEn = "Cooking Oil 1 Liter",      Category = "Grocery",    Price = 19500, Stock = 31, ColorHex = 0xEAB308 },
            new ProductSku { Id = 9,  Barcode = "8991003003", NameId = "Gula Pasir Premium 1kg",  NameEn = "Premium Cane Sugar 1kg",   Category = "Grocery",    Price = 17500, Stock = 27, ColorHex = 0xF97316 },
            new ProductSku { Id = 10, Barcode = "8991004001", NameId = "Buku Tulis A5 80 Hal",    NameEn = "A5 Notebook 80 Pages",     Category = "Stationery", Price = 12500, Stock = 52, ColorHex = 0x6366F1 },
            new ProductSku { Id = 11, Barcode = "8991004002", NameId = "Pena Gel Hitam 0.5mm",    NameEn = "Black Gel Pen 0.5mm",      Category = "Stationery", Price = 6500,  Stock = 88, ColorHex = 0x64748B },
            new ProductSku { Id = 12, Barcode = "8991004003", NameId = "Kertas HVS A4 1 Rim",     NameEn = "A4 Paper Ream 500sh",      Category = "Stationery", Price = 54000, Stock = 15, ColorHex = 0xEC4899 },
        });
    }

    void SeedDefaultShiftSales()
    {
        Sales.Clear();
        Sales.AddRange(new[]
        {
            new SaleRecord { Id = 1, ReceiptNo = "INV-2612-001", Timestamp = "08:14", Cashier = "Rina P.", PaymentMethod = "QRIS",  ItemCount = 3, Subtotal = 42500,  Discount = 0,    Tax = 4675,  Total = 47175,  Tendered = 47175,  Change = 0,     Summary = "2x Kopi Susu, 1x Pena Gel" },
            new SaleRecord { Id = 2, ReceiptNo = "INV-2612-002", Timestamp = "08:42", Cashier = "Rina P.", PaymentMethod = "Tunai", ItemCount = 2, Subtotal = 94000,  Discount = 4700, Tax = 9823,  Total = 99123,  Tendered = 100000, Change = 877,   Summary = "1x Beras 5kg, 1x Minyak 1L" },
            new SaleRecord { Id = 3, ReceiptNo = "INV-2612-003", Timestamp = "09:18", Cashier = "Rina P.", PaymentMethod = "QRIS",  ItemCount = 4, Subtotal = 60500,  Discount = 0,    Tax = 6655,  Total = 67155,  Tendered = 67155,  Change = 0,     Summary = "2x Roti Unyil, 2x Onigiri" },
            new SaleRecord { Id = 4, ReceiptNo = "INV-2612-004", Timestamp = "10:05", Cashier = "Rina P.", PaymentMethod = "Debit", ItemCount = 3, Subtotal = 88500,  Discount = 8850, Tax = 8762,  Total = 88412,  Tendered = 88412,  Change = 0,     Summary = "1x Kertas HVS, 1x Keripik Talas, 1x Buku A5" },
            new SaleRecord { Id = 5, ReceiptNo = "INV-2612-005", Timestamp = "10:49", Cashier = "Rina P.", PaymentMethod = "Tunai", ItemCount = 5, Subtotal = 55000,  Discount = 0,    Tax = 6050,  Total = 61050,  Tendered = 100000, Change = 38950, Summary = "2x Kopi Susu, 2x Teh Melati, 1x Air Mineral" },
        });
    }

    public void LoadDemoCart()
    {
        Cart.Clear();
        AddToCart(Catalog[0], 2); // Kopi Susu
        AddToCart(Catalog[3], 1); // Roti Unyil
        AddToCart(Catalog[5], 1); // Keripik Talas
        DiscountPercent = 5;
        PaymentMethod = "QRIS";
        LastScanFeedback = "SCAN OK: 8991002003 (Keripik Talas)";
        StateVersion++;
    }

    public IReadOnlyList<ProductSku> FilteredCatalog()
    {
        if (ActiveCategory == "ALL") return Catalog;
        return Catalog.Where(p => p.Category.Equals(ActiveCategory, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public bool ScanBarcode(string code)
    {
        string c = code.Trim();
        var sku = Catalog.FirstOrDefault(p => p.Barcode.Equals(c, StringComparison.OrdinalIgnoreCase));
        if (sku == null)
        {
            LastScanFeedback = I18n.T($"Barcode tidak ditemukan: {c}", $"Barcode not found: {c}");
            StateVersion++;
            return false;
        }
        bool added = AddToCart(sku, 1);
        LastScanFeedback = added
            ? $"SCAN OK: {sku.Barcode} -> {sku.Name}"
            : I18n.T($"Stok habis: {sku.Name}", $"Out of stock: {sku.Name}");
        StateVersion++;
        return added;
    }

    public bool AddToCart(ProductSku sku, int qty = 1)
    {
        var line = Cart.FirstOrDefault(l => l.Product.Id == sku.Id);
        int curQty = line?.Qty ?? 0;
        if (curQty + qty > sku.Stock) return false;
        if (line != null) line.Qty += qty;
        else Cart.Add(new CartLine { Product = sku, Qty = qty });
        StateVersion++;
        return true;
    }

    public void AdjustCartQty(long skuId, int delta)
    {
        var line = Cart.FirstOrDefault(l => l.Product.Id == skuId);
        if (line == null) return;
        int next = line.Qty + delta;
        if (next <= 0) Cart.Remove(line);
        else if (next <= line.Product.Stock) line.Qty = next;
        StateVersion++;
    }

    public void ClearCart()
    {
        Cart.Clear();
        DiscountPercent = 0;
        CashTendered = 0;
        StateVersion++;
    }

    public long CartSubtotal => Cart.Sum(l => l.LineTotal);
    public long CartDiscount => (long)Math.Round(CartSubtotal * (DiscountPercent / 100.0));
    public long CartTaxable => Math.Max(0, CartSubtotal - CartDiscount);
    public long CartTax => (long)Math.Round(CartTaxable * 0.11); // PPN 11%
    public long CartTotal => CartTaxable + CartTax;
    public int CartItems => Cart.Sum(l => l.Qty);

    public SaleRecord? Checkout(long? customTender = null)
    {
        if (Cart.Count == 0) return null;
        long total = CartTotal;
        long tender = PaymentMethod == "Tunai"
            ? Math.Max(total, customTender ?? (CashTendered >= total ? CashTendered : RoundUpCash(total)))
            : total;
        long change = Math.Max(0, tender - total);

        foreach (var line in Cart)
            line.Product.Stock = Math.Max(0, line.Product.Stock - line.Qty);

        long nextId = Sales.Count == 0 ? 1 : Sales.Max(s => s.Id) + 1;
        string summary = string.Join(", ", Cart.Select(l => $"{l.Qty}x {l.Product.NameId.Split(' ')[0]}"));
        var sale = new SaleRecord
        {
            Id = nextId,
            ReceiptNo = $"INV-2612-{nextId:000}",
            Timestamp = DateTime.Now.ToString("HH:mm"),
            Cashier = "Rina P.",
            PaymentMethod = PaymentMethod,
            ItemCount = CartItems,
            Subtotal = CartSubtotal,
            Discount = CartDiscount,
            Tax = CartTax,
            Total = total,
            Tendered = tender,
            Change = change,
            Summary = summary
        };
        Sales.Add(sale);
        LastReceipt = sale;
        Cart.Clear();
        CashTendered = 0;
        DiscountPercent = 0;
        SaveSqlite();
        StateVersion++;
        return sale;
    }

    public static long RoundUpCash(long total)
    {
        if (total <= 50000) return 50000;
        if (total <= 100000) return 100000;
        return ((total + 49999) / 50000) * 50000;
    }

    public long ShiftRevenue => Sales.Sum(s => s.Total);
    public int ShiftTxnCount => Sales.Count;
    public int ShiftItemsSold => Sales.Sum(s => s.ItemCount);
    public long ShiftCashTotal => Sales.Where(s => s.PaymentMethod == "Tunai").Sum(s => s.Total);
    public long ShiftQrisTotal => Sales.Where(s => s.PaymentMethod == "QRIS").Sum(s => s.Total);
    public long ShiftDebitTotal => Sales.Where(s => s.PaymentMethod == "Debit").Sum(s => s.Total);

    public string SaveSqlite()
    {
        var tProducts = new Sqlite3File.TableDef
        {
            Name = "products",
            CreateSql = "CREATE TABLE products (id INTEGER PRIMARY KEY, barcode TEXT, name_id TEXT, name_en TEXT, category TEXT, price INTEGER, stock INTEGER)"
        };
        foreach (var p in Catalog)
            tProducts.Rows.Add((p.Id, new object?[] { p.Id, p.Barcode, p.NameId, p.NameEn, p.Category, p.Price, (long)p.Stock }));

        var tSales = new Sqlite3File.TableDef
        {
            Name = "sales",
            CreateSql = "CREATE TABLE sales (id INTEGER PRIMARY KEY, receipt_no TEXT, ts TEXT, cashier TEXT, method TEXT, items INTEGER, subtotal INTEGER, discount INTEGER, tax INTEGER, total INTEGER, tendered INTEGER, change_amt INTEGER, summary TEXT)"
        };
        foreach (var s in Sales)
            tSales.Rows.Add((s.Id, new object?[] { s.Id, s.ReceiptNo, s.Timestamp, s.Cashier, s.PaymentMethod, (long)s.ItemCount, s.Subtotal, s.Discount, s.Tax, s.Total, s.Tendered, s.Change, s.Summary }));

        Sqlite3File.Write(DbPath, new[] { tProducts, tSales });
        return DbPath;
    }

    public bool TryLoadSqlite()
    {
        var tables = Sqlite3File.Read(DbPath);
        if (tables.Count == 0) return false;
        if (tables.TryGetValue("products", out var pRows) && pRows.Count > 0)
        {
            var colorMap = Catalog.ToDictionary(x => x.Id, x => x.ColorHex);
            Catalog.Clear();
            foreach (var (_, v) in pRows)
            {
                if (v.Length < 7) continue;
                long id = Convert.ToInt64(v[0] ?? 0);
                Catalog.Add(new ProductSku
                {
                    Id = id,
                    Barcode = v[1]?.ToString() ?? "",
                    NameId = v[2]?.ToString() ?? "",
                    NameEn = v[3]?.ToString() ?? "",
                    Category = v[4]?.ToString() ?? "Food",
                    Price = Convert.ToInt64(v[5] ?? 0),
                    Stock = (int)Convert.ToInt64(v[6] ?? 0),
                    ColorHex = colorMap.TryGetValue(id, out int c) ? c : 0x10B981
                });
            }
        }
        if (tables.TryGetValue("sales", out var sRows) && sRows.Count > 0)
        {
            Sales.Clear();
            foreach (var (_, v) in sRows)
            {
                if (v.Length < 13) continue;
                Sales.Add(new SaleRecord
                {
                    Id = Convert.ToInt64(v[0] ?? 0),
                    ReceiptNo = v[1]?.ToString() ?? "",
                    Timestamp = v[2]?.ToString() ?? "",
                    Cashier = v[3]?.ToString() ?? "",
                    PaymentMethod = v[4]?.ToString() ?? "QRIS",
                    ItemCount = (int)Convert.ToInt64(v[5] ?? 0),
                    Subtotal = Convert.ToInt64(v[6] ?? 0),
                    Discount = Convert.ToInt64(v[7] ?? 0),
                    Tax = Convert.ToInt64(v[8] ?? 0),
                    Total = Convert.ToInt64(v[9] ?? 0),
                    Tendered = Convert.ToInt64(v[10] ?? 0),
                    Change = Convert.ToInt64(v[11] ?? 0),
                    Summary = v[12]?.ToString() ?? ""
                });
            }
        }
        StateVersion++;
        return true;
    }

    public string ExportReceiptTxt()
    {
        var r = LastReceipt;
        string path = Path.Combine(DataDir, (r?.ReceiptNo ?? "RECEIPT") + ".TXT");
        var sb = new StringBuilder();
        sb.AppendLine("================================");
        sb.AppendLine("     BUITENZORG MART · BOGOR    ");
        sb.AppendLine("   Jl. Ir. H. Juanda No. 13     ");
        sb.AppendLine("================================");
        if (r != null)
        {
            sb.AppendLine($"No    : {r.ReceiptNo} ({r.Timestamp})");
            sb.AppendLine($"Kasir : {r.Cashier}");
            sb.AppendLine($"Bayar : {r.PaymentMethod}");
            sb.AppendLine("--------------------------------");
            sb.AppendLine(r.Summary);
            sb.AppendLine("--------------------------------");
            sb.AppendLine($"Subtotal : {FormatRp(r.Subtotal)}");
            sb.AppendLine($"Diskon   : -{FormatRp(r.Discount)}");
            sb.AppendLine($"PPN 11%  : {FormatRp(r.Tax)}");
            sb.AppendLine($"TOTAL    : {FormatRp(r.Total)}");
            sb.AppendLine($"Bayar    : {FormatRp(r.Tendered)}");
            sb.AppendLine($"Kembali  : {FormatRp(r.Change)}");
        }
        sb.AppendLine("================================");
        sb.AppendLine("  TERIMA KASIH / THANK YOU!     ");
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public string ExportShiftCsv()
    {
        string path = Path.Combine(DataDir, "SHIFT_REPORT.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("ReceiptNo,Time,Cashier,Method,Items,Subtotal,Discount,Tax,Total");
        foreach (var s in Sales)
            sb.AppendLine($"{s.ReceiptNo},{s.Timestamp},{s.Cashier},{s.PaymentMethod},{s.ItemCount},{s.Subtotal},{s.Discount},{s.Tax},{s.Total}");
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public static string FormatRp(long amount)
    {
        string sign = amount < 0 ? "-" : "";
        long abs = Math.Abs(amount);
        string raw = abs.ToString();
        var sb = new StringBuilder();
        for (int i = 0; i < raw.Length; i++)
        {
            if (i > 0 && (raw.Length - i) % 3 == 0) sb.Append('.');
            sb.Append(raw[i]);
        }
        return $"{sign}Rp {sb}";
    }
}
