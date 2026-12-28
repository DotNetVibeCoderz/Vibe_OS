using DesktopTiles;
using System.Globalization;
using Buitenzorg.UI;

sealed class WeatherMini : Tile
{
    protected override string Title => "WeatherMini";
    static int Main(string[] args) => new WeatherMini().Run(args);
    record Forecast(string City, double Temp, double Uv, int Aqi, int[] Rain);
    const string Example = "Bogor,25.5,3,42,10,15,35,80,65,40";
    Forecast forecast = Parse(Example);
    string url = "", stamp = "";
    static Forecast Parse(string line)
    {
        var a = line.Trim().Split(',');
        if (a.Length != 10 || a[0].Length is 0 or > 18 || a[0].Any(char.IsControl)) throw new FormatException();
        double Value(int i,double min,double max)
        {
            double d = double.Parse(a[i],CultureInfo.InvariantCulture);
            return double.IsFinite(d) && d >= min && d <= max ? d : throw new FormatException();
        }
        var rain = a.Skip(4).Select(int.Parse).ToArray();
        if (rain.Any(r => r is < 0 or > 100)) throw new FormatException();
        return new(a[0],Value(1,-100,80),Value(2,0,100),(int)Value(3,0,1000),rain);
    }

    protected override void Load(string[] args)
    {
        var saved = Read("SKY.TXT");
        if (saved.Length == 3)
        {
            forecast = Parse(saved[0]); stamp = saved[1]; url = saved[2];
        }
        int i = Array.IndexOf(args,"--feed");
        if (i >= 0 && i+1 < args.Length) url = args[i+1];
    }
    void Configure() => Edit("URL CSV",s => url = s);
    void Refresh()
    {
        if (url == "") { Configure(); return; }
        if (!url.StartsWith("https://") && !url.StartsWith("http://")) throw new FormatException();
        var client = new Buitenzorg.Net.HttpClient { TimeoutMs = 5000, MaxBody = 2048, MaxRedirects = 0 };
        var response = client.Get(url);
        if (!response.Ok) throw new IOException();
        string line = response.Text.Trim();
        var latest = Parse(line);
        var time = DateTime.UtcNow.ToString("MM-dd HH:mm");
        Store("SKY.TXT",line,time,url);
        forecast = latest; stamp = time;
    }
    protected override void Draw()
    {
        Text(10,42,forecast.City,P.Ink,16,true);
        Text(10,69,$"{forecast.Temp:F1} C",P.Cyan,22,true);
        Text(129,68,$"UV {forecast.Uv:F1}",P.Gold,12,true);
        Text(129,85,"AQI "+forecast.Aqi,P.Ink2);
        Text(10,108,T("Peluang hujan / 6 jam","Rain chance / 6 hours"),P.Ink2,11);
        for (int i = 0; i < 6; i++)
        {
            int x = 10+i*33, value = forecast.Rain[i];
            D.FillRoundRect(new Rect(x,130,28,40),4,P.Surface);
            if (value > 0) D.FillRoundRect(new Rect(x,170-Math.Max(1,value*4/10),28,Math.Max(1,value*4/10)),3,P.Cyan);
            Text(x,174,value+"%",P.Ink,10);
        }
        Button(9,204,66,"URL",Configure);
        Button(80,204,126,T("Perbarui","Refresh"),Refresh,true);
        if (Message == "") Text(10,237,stamp == "" ? T("Data contoh","Sample data") : T("Diambil ","Fetched ")+stamp+" UTC",P.Gold,11);
    }
    protected override void Verify()
    {
        Check(forecast.Rain.Length == 6 && forecast.Rain[3] == 80,"hours");
        Check(Parse(Example.Replace("25.5","-3.5")).Temp == -3.5,"negative temperature");
        foreach (var invalid in new[] { "Bogor,23",Example.Replace("80","101"),Example.Replace("25.5","NaN") })
        {
            bool failed = false;
            try { Parse(invalid); } catch (FormatException) { failed = true; }
            Check(failed,"invalid data");
        }
    }
}
