using Scan;
using System.Globalization;

internal sealed class Receipt : Scanner
{
    static int Main(string[] args) => new Receipt().Start(args);
    protected override string Title => "ReceiptScan";
    protected override string? SamplePhoto => "receipt_sample.jpg";
    protected override string[] Example => new[]{"TOKO DEMO BOGOR","2026-12-29","BUKU 20000","PENA 5000","PPN 2500","TOTAL 27500"};
    string seller = "", date = "", items = "", tax = "", total = "";
    static bool IsDate(string text) => DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,
        DateTimeStyles.None,out _);
    static long Amount(string s)
    {
        string text = s.Trim().ToUpperInvariant().Replace("RP","").Trim();
        if (text.Contains('.'))
        {
            var groups = text.Split('.');
            if (groups[0].Length is < 1 or > 3 || groups.Skip(1).Any(g => g.Length != 3)) throw new FormatException();
            text = string.Concat(groups);
        }
        if (text.Length is 0 or > 12 || !text.All(char.IsDigit)) throw new FormatException();
        return long.Parse(text);
    }
    protected override void Parse(string[] lines)
    {
        seller = lines.FirstOrDefault() ?? "";
        date = tax = total = items = "";
        var list = new List<string>();
        foreach (var line in lines.Skip(1))
        {
            string s = line.ToUpperInvariant();
            int split = line.LastIndexOf(' ');
            if (IsDate(line)) date = line;
            else if (s.StartsWith("PPN ") || s.StartsWith("VAT ") || s.StartsWith("TAX ")) tax = line[(split+1)..];
            else if (s.StartsWith("TOTAL ") || s.StartsWith("GRAND TOTAL ")) total = line[(split+1)..];
            else if (!s.StartsWith("SUBTOTAL ")) list.Add(line);
        }
        items = string.Join("; ",list);
    }

    string Csv(string id)
    {
        if (seller.Length == 0 || !IsDate(date) || Amount(total) == 0 || Amount(tax) > Amount(total)) throw new FormatException();
        string desc = seller+" / "+items+" / PPN "+Amount(tax);
        return "ID,Date,Type,Wallet,Category,Description,AmountIDR\r\n"+
            $"{id},{date},Expense,Cash,\"Belanja\",{Quote(desc)},{Amount(total)}\r\n";
    }
    protected override void Form()
    {
        Field(0,T("Toko","Merchant"),seller,s => seller = s);
        Field(1,T("Tanggal","Date"),date,s => date = IsDate(s) ? s : throw new FormatException());
        Field(2,T("Rincian","Items"),items,s => items = s,2000);
        Field(3,T("PPN","VAT"),tax,s => tax = Amount(s).ToString());
        Field(4,"Total IDR",total,s => total = Amount(s).ToString());
        Text(465,365,T("Tanggal YYYY-MM-DD. Masukkan PPN 0 bila nihil.","Date YYYY-MM-DD. Enter 0 for zero tax."),P.Ink2,13);
        Button(463,406,180,T("Lihat rincian","Review items"),() => ReadAll(seller,items.Replace("; ","\n")));
        Button(654,406,222,T("Ekspor CSV","Export CSV"),() => Export("CSV",Csv("TX-"+Guid.NewGuid().ToString("N")[..8])),true);
        Text(463,477,T("Pengeluaran tunai  /  KasHarian","Cash expense  /  KasHarian"),P.Gold,14,true);
    }
    protected override void Tests()
    {
        Check(seller == Example[0] && date == Example[1],"header");
        Check(items == "BUKU 20000; PENA 5000","lines");
        Check(tax == "2500" && total == "27500","totals");
        Check(Csv("TX-1").Contains("Expense,Cash") && Csv("TX-1").EndsWith(",27500\r\n"),"export");
        Check(Amount("Rp 1.250.000") == 1250000,"thousands");
        Check(!IsDate("2026-02-29"),"bad date");
        foreach (string invalid in new[]{"1.25","-50","100000"})
        {
            tax = invalid;
            bool bad = false;
            try { Csv("TX-2"); } catch (FormatException) { bad = true; }
            Check(bad,"bad tax");
        }
        Parse(Example);
    }
}
