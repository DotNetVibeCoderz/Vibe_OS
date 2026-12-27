using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace KasHarian.Core;

public enum TxType { Income = 0, Expense = 1 }
public enum WalletKind { Cash = 0, Bank = 1, EWallet = 2 }

public sealed class LedgerTx
{
    public string Id = "";
    public string Date = "2026-12-27";
    public string DescId = "";
    public string DescEn = "";
    public string CategoryId = "Operasional";
    public string CategoryEn = "Operations";
    public long AmountIdr;
    public TxType Type;
    public WalletKind Wallet;

    public string Desc => I18n.IsEn ? (string.IsNullOrEmpty(DescEn) ? DescId : DescEn) : (string.IsNullOrEmpty(DescId) ? DescEn : DescId);
    public string Category => I18n.IsEn ? (string.IsNullOrEmpty(CategoryEn) ? CategoryId : CategoryEn) : (string.IsNullOrEmpty(CategoryId) ? CategoryEn : CategoryId);
}

public sealed class InvoiceLine
{
    public string NameId, NameEn;
    public int Qty;
    public long UnitPriceIdr;
    public string Name => I18n.IsEn ? NameEn : NameId;
    public long Total => Qty * UnitPriceIdr;
}

public sealed class LedgerStore
{
    public readonly List<LedgerTx> Items = new();
    public readonly List<InvoiceLine> InvoiceLines = new();
    public string InvoiceNo { get; set; } = "INV/2026/XII/042";
    public string ClientName { get; set; } = "PT Nusantara Digital Mandiri";
    public string IssuerName { get; set; } = "Gravicode Studios — Bogor";
    int _nextId = 200;

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/KAS";
        if (Directory.Exists("/ram")) return "/ram/KAS";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgKas");
    }

    public static LedgerStore CreateDefault()
    {
        var s = new LedgerStore();
        s.Items.Add(new LedgerTx { Id = "TX-101", Date = "2026-12-02", DescId = "Pembayaran Proyek Aplikasi Buitenzorg", DescEn = "Buitenzorg App Milestone Payment", CategoryId = "Jasa IT", CategoryEn = "IT Services", AmountIdr = 14500000, Type = TxType.Income, Wallet = WalletKind.Bank });
        s.Items.Add(new LedgerTx { Id = "TX-102", Date = "2026-12-05", DescId = "Penjualan Paket Kopi Arabika Bogor", DescEn = "Bogor Arabica Coffee Batch Sales", CategoryId = "Penjualan", CategoryEn = "Product Sales", AmountIdr = 4850000, Type = TxType.Income, Wallet = WalletKind.EWallet });
        s.Items.Add(new LedgerTx { Id = "TX-103", Date = "2026-12-08", DescId = "Sewa Ruang Studio & Listrik", DescEn = "Studio Rent & Electricity", CategoryId = "Operasional", CategoryEn = "Operations", AmountIdr = 3200000, Type = TxType.Expense, Wallet = WalletKind.Bank });
        s.Items.Add(new LedgerTx { Id = "TX-104", Date = "2026-12-12", DescId = "Bahan Baku & Kemasan UMKM", DescEn = "Raw Materials & Packaging", CategoryId = "Bahan Baku", CategoryEn = "Supplies", AmountIdr = 2150000, Type = TxType.Expense, Wallet = WalletKind.Cash });
        s.Items.Add(new LedgerTx { Id = "TX-105", Date = "2026-12-16", DescId = "Langganan Cloud CI & Domain", DescEn = "Cloud CI & Domain Renewal", CategoryId = "Infrastruktur", CategoryEn = "Infrastructure", AmountIdr = 850000, Type = TxType.Expense, Wallet = WalletKind.Bank });
        s.Items.Add(new LedgerTx { Id = "TX-106", Date = "2026-12-20", DescId = "Konsumsi Tim & Rapat Klien", DescEn = "Team Meals & Client Meeting", CategoryId = "Konsumsi", CategoryEn = "Food & Dining", AmountIdr = 1280000, Type = TxType.Expense, Wallet = WalletKind.EWallet });
        s.Items.Add(new LedgerTx { Id = "TX-107", Date = "2026-12-24", DescId = "Pelatihan & Buku Teknis Rust/C#", DescEn = "Rust/C# Technical Books & Course", CategoryId = "Edukasi", CategoryEn = "Learning", AmountIdr = 920000, Type = TxType.Expense, Wallet = WalletKind.EWallet });
        s.Items.Add(new LedgerTx { Id = "TX-108", Date = "2026-12-27", DescId = "Retainer Dukungan Teknis Desember", DescEn = "December Technical Support Retainer", CategoryId = "Jasa IT", CategoryEn = "IT Services", AmountIdr = 5200000, Type = TxType.Income, Wallet = WalletKind.Bank });

        s.InvoiceLines.Add(new InvoiceLine { NameId = "Pengembangan Suite Aplikasi Buitenzorg OS", NameEn = "Buitenzorg OS Productivity App Suite", Qty = 1, UnitPriceIdr = 8500000 });
        s.InvoiceLines.Add(new InvoiceLine { NameId = "Pengemasan Universal .bzpkg & Uji QEMU", NameEn = "Universal .bzpkg Packaging & QEMU QA", Qty = 4, UnitPriceIdr = 750000 });
        s.InvoiceLines.Add(new InvoiceLine { NameId = "Dokumentasi Teknis & Kit Marketing ID/EN", NameEn = "Technical Docs & Bilingual Marketing Kit", Qty = 1, UnitPriceIdr = 2000000 });
        return s;
    }

    public long TotalIncome { get { long s = 0; foreach (var t in Items) if (t.Type == TxType.Income) s += t.AmountIdr; return s; } }
    public long TotalExpense { get { long s = 0; foreach (var t in Items) if (t.Type == TxType.Expense) s += t.AmountIdr; return s; } }
    public long NetBalance => TotalIncome - TotalExpense;
    public int SavingsRate => TotalIncome <= 0 ? 0 : (int)Math.Clamp(Math.Round((TotalIncome - TotalExpense) * 100.0 / TotalIncome), 0, 100);

    public long WalletBalance(WalletKind w)
    {
        long s = 0;
        foreach (var t in Items) if (t.Wallet == w) s += t.Type == TxType.Income ? t.AmountIdr : -t.AmountIdr;
        return s;
    }

    public List<(string Label, double Value)> ExpenseByCategory()
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in Items)
        {
            if (t.Type != TxType.Expense) continue;
            string k = t.Category;
            map[k] = map.TryGetValue(k, out long cur) ? cur + t.AmountIdr : t.AmountIdr;
        }
        var list = new List<(string Label, double Value)>();
        foreach (var kv in map) list.Add((kv.Key, kv.Value));
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        return list;
    }

    public LedgerTx AddTx(string desc, long amountIdr, TxType type, WalletKind wallet)
    {
        var t = new LedgerTx
        {
            Id = "TX-" + (++_nextId),
            Date = "2026-12-27",
            DescId = desc, DescEn = desc,
            CategoryId = type == TxType.Income ? "Pemasukan" : "Operasional",
            CategoryEn = type == TxType.Income ? "Income" : "Operations",
            AmountIdr = Math.Max(1000, amountIdr),
            Type = type, Wallet = wallet
        };
        Items.Insert(0, t);
        return t;
    }

    public long InvoiceSubtotal { get { long s = 0; foreach (var l in InvoiceLines) s += l.Total; return s; } }
    public long InvoiceTax => (long)Math.Round(InvoiceSubtotal * 0.11);
    public long InvoiceTotal => InvoiceSubtotal + InvoiceTax;

    public static string FormatMoney(long idr)
    {
        bool neg = idr < 0;
        long abs = Math.Abs(idr);
        if (I18n.IsEn)
        {
            double usd = abs / 16000.0;
            return (neg ? "-$" : "$") + usd.ToString("N2", CultureInfo.InvariantCulture);
        }
        return (neg ? "-Rp " : "Rp ") + abs.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
    }

    public string SaveKas(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "LEDGER.KAS");
        var sb = new StringBuilder();
        sb.AppendLine("KAS1");
        foreach (var t in Items)
            sb.AppendLine($"{t.Id}|{t.Date}|{(int)t.Type}|{(int)t.Wallet}|{t.AmountIdr}|{Esc(t.CategoryId)}|{Esc(t.CategoryEn)}|{Esc(t.DescId)}|{Esc(t.DescEn)}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static LedgerStore LoadKas(string path)
    {
        var s = CreateDefault();
        if (!File.Exists(path)) return s;
        s.Items.Clear();
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line == "KAS1" || string.IsNullOrWhiteSpace(line)) continue;
            var p = line.Split('|', 9);
            if (p.Length == 9 && int.TryParse(p[2], out int tp) && int.TryParse(p[3], out int wl) && long.TryParse(p[4], out long amt))
                s.Items.Add(new LedgerTx { Id = p[0], Date = p[1], Type = (TxType)tp, Wallet = (WalletKind)wl, AmountIdr = amt, CategoryId = p[5], CategoryEn = p[6], DescId = p[7], DescEn = p[8] });
        }
        return s.Items.Count == 0 ? CreateDefault() : s;
    }

    public string ExportCsv(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "KAS2026.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("ID,Date,Type,Wallet,Category,Description,AmountIDR");
        foreach (var t in Items)
            sb.AppendLine($"{t.Id},{t.Date},{t.Type},{t.Wallet},\"{t.Category}\",\"{t.Desc}\",{t.AmountIdr}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public string ExportInvoiceHtml(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "INVOICE.HTML");
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Invoice " + InvoiceNo + "</title>");
        sb.AppendLine("<style>body{font-family:'Plus Jakarta Sans',sans-serif;max-width:720px;margin:40px auto;color:#142620;}h1{color:#157354;}table{width:100%;border-collapse:collapse;margin:20px 0;}th,td{border:1px solid #cbd9d1;padding:10px;text-align:left;}th{background:#eaf2ee;}.tot{font-weight:700;font-size:18px;color:#157354;}</style></head><body>");
        sb.AppendLine($"<h1>{I18n.T("inv.title")}</h1><p><strong>No:</strong> {InvoiceNo} · <strong>Date:</strong> 2026-12-27</p>");
        sb.AppendLine($"<p><strong>{I18n.T("inv.from")}:</strong> {IssuerName}<br/><strong>{I18n.T("inv.to")}:</strong> {ClientName}</p>");
        sb.AppendLine("<table><tr><th>Item</th><th>Qty</th><th>Unit</th><th>Total</th></tr>");
        foreach (var l in InvoiceLines)
            sb.AppendLine($"<tr><td>{l.Name}</td><td>{l.Qty}</td><td>{FormatMoney(l.UnitPriceIdr)}</td><td>{FormatMoney(l.Total)}</td></tr>");
        sb.AppendLine($"</table><p>{I18n.T("inv.subtotal")}: {FormatMoney(InvoiceSubtotal)}<br/>{I18n.T("inv.tax")}: {FormatMoney(InvoiceTax)}</p>");
        sb.AppendLine($"<p class=\"tot\">{I18n.T("inv.total")}: {FormatMoney(InvoiceTotal)}</p></body></html>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    static string Esc(string s) => (s ?? "").Replace("|", "/").Replace("\r", "").Replace("\n", " ");
}
