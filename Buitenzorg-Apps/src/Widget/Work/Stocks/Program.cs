using DesktopTiles;
using System.Globalization;

sealed class Stocks : Tile
{
    protected override string Title => "Stocks";
    static int Main(string[] args) => new Stocks().Run(args);
    record Quote(string Symbol,double Previous,double[] Prices)
    {
        public double Change => (Prices[^1]/Previous-1)*100;
    }
    string[] watch = { "IHSG","BBCA","MSFT","BTC" };
    string url = "", stamp = "";
    Dictionary<string,Quote> quotes = Parse("IHSG,100,99,101,97,102,104,103\nBBCA,100,101,103,101,99,96,98\nMSFT,100,102,100,101,104,106,107\nBTC,100,101,95,98,105,102,99");
    static string Symbol(string s)
    {
        s = s.Trim().ToUpperInvariant();
        if (s.Length is 0 or > 8 || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.')) throw new FormatException();
        return s;
    }

    static Dictionary<string,Quote> Parse(string csv)
    {
        var result = new Dictionary<string,Quote>();
        foreach (string row in csv.Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            var cells = row.Trim().Split(',');
            var values = cells.Skip(1).Select(x => double.Parse(x,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture)).ToArray();
            if (values.Length is < 3 or > 65 || values.Any(v => !double.IsFinite(v) || v <= 0 || v > 1e12)) throw new FormatException();
            var code = Symbol(cells[0]);
            result.Add(code,new Quote(code,values[0],values[1..]));
        }
        if (result.Count == 0) throw new FormatException();
        return result;
    }

    protected override void Load(string[] args)
    {
        var saved = Read("WATCH.TXT");
        if (saved.Length == 5) { watch = saved[..4]; url = saved[4]; }
        int i = Array.IndexOf(args,"--feed");
        if (i >= 0 && i+1 < args.Length) url = args[i+1];
        var cache = Read("QUOTES.TXT");
        if (cache.Length > 1) { quotes = Parse(string.Join("\n",cache[1..])); stamp = cache[0]; }
    }

    void Save() => Store("WATCH.TXT",watch.Append(url).ToArray());

    void Update()
    {
        if (url == "") { Configure(); return; }
        if (!url.StartsWith("https://") && !url.StartsWith("http://")) throw new FormatException();
        var client = new Buitenzorg.Net.HttpClient { TimeoutMs = 4500, MaxBody = 65536, MaxRedirects = 0 };
        var response = client.Get(url);
        if (!response.Ok) throw new IOException();
        var next = Parse(response.Text);
        string now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm");
        Store("QUOTES.TXT",now,response.Text.Trim());
        quotes = next;
        stamp = now;
        Save();
    }

    void Configure() => Edit("URL CSV",s => { url = s; Save(); });

    protected override void Draw()
    {
        int y = 42;
        for (int i = 0; i < 4; i++,y += 38)
        {
            int id = i;
            Button(7,y,63,watch[i],() => Edit(T("Kode ticker","Ticker symbol"),s => { watch[id] = Symbol(s); Save(); }));
            if (!quotes.TryGetValue(watch[i],out var q)) { Text(90,y+4,"--",P.Ink); continue; }
            int ink = q.Change >= 0 ? P.Accent : P.Red;
            double min = q.Prices.Min(), max = q.Prices.Max();
            int X(int k) => 76+k*50/(q.Prices.Length-1);
            int Y(int k) => y+22-(int)(19*(q.Prices[k]-min)/Math.Max(1e-12,max-min));
            for (int k = 1; k < q.Prices.Length; k++) D.Line(X(k-1),Y(k-1),X(k),Y(k),ink);
            Txt.DrawRight(D,207,y-1,$"{q.Prices[^1]:G6}",P.Ink,11,Txt.Bold);
            Txt.DrawRight(D,207,y+13,$"{q.Change:+0.00;-0.00;0.00}%",ink,11,Txt.Bold);
        }
        Button(8,202,76,"URL CSV",Configure);
        Button(89,202,118,T("Perbarui","Refresh"),Update,true);
        if (Message == "") Text(10,238,stamp == "" ? T("SIMULASI  /  dasar 100","DEMO  /  base 100") : stamp+" UTC",P.Gold,11);
    }

    protected override void Verify()
    {
        Check(quotes.Count == 4,"fixture");
        Check(Math.Abs(quotes["IHSG"].Change-3)<0.001,"change");
        Check(quotes["BBCA"].Change < 0,"negative");
        bool bad = false;
        try { Parse("A,0,1,2"); } catch (FormatException) { bad = true; }
        Check(bad,"zero base");
        Save();
        Check(Read("WATCH.TXT").Length == 5,"watchlist");
    }
}
