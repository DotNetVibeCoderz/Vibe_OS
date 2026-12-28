using DesktopTiles;
using Buitenzorg.UI;
using System.Globalization;
using System.Text;

sealed class SmartHomeTile : Tile
{
    protected override string Title => "SmartHomeTile";
    static int Main(string[] args) => new SmartHomeTile().Run(args);
    record State(bool Light, double Temp, bool Open);
    State? state = new(false,26.5,false);
    string url = "";
    static State Parse(string line)
    {
        var a = line.Trim().Split(',');
        if (a.Length != 3 || a[0] is not ("0" or "1") || a[2] is not ("0" or "1"))
            throw new FormatException();
        var t = double.Parse(a[1],CultureInfo.InvariantCulture);
        if (!double.IsFinite(t) || t is < -80 or > 100) throw new FormatException();
        return new(a[0] == "1",t,a[2] == "1");
    }
    void Configure(string endpoint)
    {
        if (!endpoint.StartsWith("https://") && !endpoint.StartsWith("http://")) throw new FormatException();
        url = endpoint;
        state = null;
    }
    protected override void Load(string[] args)
    {
        int i = Array.IndexOf(args,"--device");
        if (i >= 0 && i+1 < args.Length) Configure(args[i+1]);
    }
    void Request(bool change)
    {
        if (url == "")
        {
            if (change) state = state! with { Light = !state.Light };
            return;
        }
        if (change && state == null) return;
        var previous = state;
        state = null;
        var client = new Buitenzorg.Net.HttpClient { TimeoutMs = 4000, MaxRedirects = 0, MaxBody = 256 };
        var result = change ? client.Post(url,"text/plain",Encoding.ASCII.GetBytes(previous!.Light ? "0" : "1")) : client.Get(url);
        if (!result.Ok) throw new IOException();
        state = Parse(result.Text);
    }
    protected override void Draw()
    {
        Text(10,44,url == "" ? T("SIMULASI","DEMO") : "REST",P.Gold,11,true);
        D.Ellipse(new Rect(12,76,46,46),state?.Light == true ? P.Gold : P.Line,true);
        Text(69,76,state == null ? "--" : $"{state.Temp:F1} C",P.Ink,20,true);
        Text(69,105,state == null ? T("Baca status","Read status") :
            state.Open ? T("Pintu terbuka","Door open") : T("Pintu tertutup","Door closed"),P.Ink2);
        if (state != null) Button(10,143,195,state.Light ? T("Matikan lampu","Turn light off") :
            T("Nyalakan lampu","Turn light on"),() => Request(true),true);
        Button(10,198,70,"URL",() => Edit("URL REST",Configure));
        Button(86,198,119,T("Baca status","Read status"),() => Request(false));
    }
    protected override void Verify()
    {
        Check(Parse("1,24.5,0") == new State(true,24.5,false),"status");
        bool rejected = false;
        try { Parse("2,27,0"); } catch (FormatException) { rejected = true; }
        Check(rejected,"malformed");
        Request(true); Check(state!.Light,"demo on");
        Request(true); Check(!state!.Light,"demo off");
        Configure("http://localhost"); Check(state == null,"require read");
    }
}
