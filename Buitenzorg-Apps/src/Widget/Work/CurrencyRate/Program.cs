using DesktopTiles;
using System.Globalization;

sealed class CurrencyRate : Tile
{
    protected override string Title => "CurrencyRate";
    static int Main(string[] args) => new CurrencyRate().Run(args);
    readonly string[] codes = { "USD","EUR","SGD","JPY","MYR","SAR","XAU" };
    readonly decimal[] rates = new decimal[7];
    int index;
    bool reverse;
    decimal amount = 1;
    decimal Converted => reverse ? amount/rates[index] : amount*rates[index];

    static decimal Parse(string s)
    {
        if (!decimal.TryParse(s.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal value)
            || value <= 0 || value > 1000000000000m) throw new FormatException();
        return value;
    }

    void SetRate(string text)
    {
        rates[index] = Parse(text);
        Store("RATES.TXT",rates.Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray());
    }

    protected override void Load(string[] args)
    {
        var saved = Read("RATES.TXT");
        for (int i = 0; i < Math.Min(saved.Length,7); i++)
            if (saved[i] != "0") rates[i] = Parse(saved[i]);
    }

    protected override void Draw()
    {
        for (int i = 0; i < 7; i++)
        {
            int id = i;
            Button(8+(i%4)*50,40+i/4*30,46,codes[i],() => index = id,i == index);
        }
        Button(158,70,46,"<>",() => reverse = !reverse);
        Button(8,108,198,"1 "+codes[index]+" = "+(rates[index] == 0 ? "?" : rates[index].ToString("G8"))+" IDR",
               () => Edit("IDR / "+codes[index],SetRate));
        Button(8,143,198,amount.ToString("G8")+" "+(reverse ? "IDR" : codes[index]),
               () => Edit(T("Jumlah","Amount"),s => amount = Parse(s)),true);
        Text(11,182,rates[index] == 0 ? T("Klik kurs untuk mengisi","Click rate to enter") :
            Converted.ToString("G9")+" "+(reverse ? codes[index] : "IDR"),P.Ink,14,true);
        Text(10,211,T("Kurs manual","Manual rate")+(index == 6 ? " / troy oz" : ""),P.Gold,11);
    }
    protected override void Verify()
    {
        SetRate("100,25"); amount = 4; Check(Converted == 401,"forward");
        reverse = true; amount = 401; Check(Converted == 4,"reverse");
        Check(Read("RATES.TXT")[0] == "100.25","stored");
        bool rejected = false;
        try { Parse("0"); } catch (FormatException) { rejected = true; }
        Check(rejected,"zero");
    }
}
