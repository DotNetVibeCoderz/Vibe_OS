using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace KasHarian.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    public static void DetectOsLanguage()
    {
        try
        {
            int v = Settings.Get(Settings.LanguageKey);
            Current = v == 1 ? Lang.En : Lang.Id;
        }
        catch { Current = Lang.Id; }
    }

    static readonly Dictionary<string, (string Id, string En)> Dict = new()
    {
        ["app.title"]     = ("KasHarian — Keuangan, Pembukuan & Invoice", "KasHarian — Finance, Ledger & Invoices"),
        ["tab.ledger"]    = ("Buku Kas", "Cashbook"),
        ["tab.invoice"]   = ("Studio Invoice", "Invoice Studio"),
        ["kpi.balance"]   = ("SALDO BERSIH", "NET BALANCE"),
        ["kpi.income"]    = ("TOTAL PEMASUKAN", "TOTAL INCOME"),
        ["kpi.expense"]   = ("TOTAL PENGELUARAN", "TOTAL EXPENSE"),
        ["kpi.margin"]    = ("RASIO TABUNGAN", "SAVINGS RATE"),
        ["lbl.wallets"]   = ("SALDO PER DOMPET", "WALLET BALANCES"),
        ["lbl.txs"]       = ("RIWAYAT TRANSAKSI", "TRANSACTION LEDGER"),
        ["lbl.chart"]     = ("DISTRIBUSI PENGELUARAN", "EXPENSE BREAKDOWN"),
        ["lbl.add"]       = ("Catat Transaksi Cepat", "Quick Add Entry"),
        ["input.desc"]    = ("Keterangan transaksi...", "Transaction description..."),
        ["btn.income"]    = ("+ Masuk", "+ Income"),
        ["btn.expense"]   = ("- Keluar", "- Expense"),
        ["btn.csv"]       = ("Ekspor CSV", "Export CSV"),
        ["btn.inv_html"]  = ("Ekspor Invoice HTML", "Export Invoice HTML"),
        ["theme.light"]   = ("Terang", "Light"),
        ["theme.dark"]    = ("Gelap", "Dark"),
        ["inv.title"]     = ("INVOICE TAGIHAN RESMI", "OFFICIAL COMMERCIAL INVOICE"),
        ["inv.to"]        = ("DITAGIHKAN KEPADA", "BILLED TO"),
        ["inv.from"]      = ("DARI PENYEDIA", "FROM ISSUER"),
        ["inv.subtotal"]  = ("Subtotal", "Subtotal"),
        ["inv.tax"]       = ("PPN 11%", "VAT 11%"),
        ["inv.total"]     = ("TOTAL TAGIHAN", "TOTAL DUE"),
        ["toast.added"]   = ("Transaksi dicatat", "Transaction recorded"),
        ["toast.csv"]     = ("CSV diekspor:", "CSV exported:"),
        ["toast.inv"]     = ("Invoice diekspor:", "Invoice exported:"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
