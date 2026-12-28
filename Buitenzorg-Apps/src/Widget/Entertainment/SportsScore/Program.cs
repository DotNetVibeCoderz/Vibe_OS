using DesktopTiles;
using Buitenzorg.UI;
using Buitenzorg.Media;

sealed class SportsScore : Tile
{
    protected override string Title => "SportsScore";
    static int Main(string[] args) => new SportsScore().Run(args);
    record Match(string Sport,string Home,string Away,string Score,string Start);
    const string Demo = "FB,Bogor,Bandung,2-1,18:00\nBD,Utara,Timur,21-18,20:00\nGP,Merah,Biru,-,09:30";
    Match[] matches = Parse(Demo);
    string url = "", stamp = "";
    int index;
    static Match[] Parse(string csv)
    {
        var lines = csv.Trim().Split('\n');
        if (lines.Length > 40) throw new FormatException();
        return lines.Select(line =>
        {
            var a = line.Trim().Split(',');
            if (a.Length != 5 || a[0] is not ("FB" or "BD" or "GP") ||
                a.Any(s => s.Length is 0 or > 18 || s.Any(char.IsControl)) || a[3].Length > 10 ||
                a[4].Length < 5 || a[4][^3] != ':' ||
                !int.TryParse(a[4][^5..^3],out int h) || h is < 0 or > 23 ||
                !int.TryParse(a[4][^2..],out int m) || m is < 0 or > 59) throw new FormatException();
            return new Match(a[0],a[1],a[2],a[3],a[4]);
        }).ToArray();
    }
    protected override void Load(string[] args)
    {
        var lines = Read("SPORT.TXT");
        if (lines.Length > 1)
        {
            stamp = lines[0];
            matches = Parse(string.Join("\n",lines.Skip(1)));
        }
        int i = Array.IndexOf(args,"--feed");
        if (i >= 0 && i+1 < args.Length) url = args[i+1];
    }
    void Update(string csv)
    {
        var result = Parse(csv);
        string time = DateTime.UtcNow.ToString("MM-dd HH:mm");
        Store("SPORT.TXT",time,csv.Trim());
        matches = result; stamp = time; index = 0;
    }
    void Fetch()
    {
        if (!url.StartsWith("https://") && !url.StartsWith("http://")) throw new FormatException();
        var response = new Buitenzorg.Net.HttpClient { TimeoutMs = 5000, MaxRedirects = 0, MaxBody = 4096 }.Get(url);
        if (!response.Ok) throw new IOException();
        Update(response.Text);
    }
    protected override void Draw()
    {
        var game = matches[index];
        string sport = game.Sport switch { "FB" => T("Sepak bola","Football"), "BD" => T("Bulu tangkis","Badminton"), _ => T("Balap","Racing") };
        Text(10,42,sport,P.Accent,14,true);
        Text(158,44,$"{index+1}/{matches.Length}",P.Ink2,11);
        Text(11,69,game.Home,P.Ink,15,true);
        Text(11,92,game.Score == "-" ? T("Terjadwal","Upcoming") : game.Score,P.Gold,21,true);
        Text(11,124,game.Away,P.Ink,15,true);
        Text(11,148,game.Start,P.Ink2);
        Text(11,173,stamp == "" ? T("Data contoh","Sample data") : "Cache "+stamp+" UTC",P.Ink3,11);
        Button(9,201,45,"URL",() => Edit("URL CSV",s => url = s));
        Button(59,201,80,T("Perbarui","Refresh"),Fetch);
        Button(144,201,61,T("Lanjut","Next"),() => index = (index+1)%matches.Length,true);
    }
    protected override void Verify()
    {
        Check(matches.Length == 3 && matches[2].Score == "-","schedule");
        Update("FB,A,B,3-0,12-30 14:00");
        Check(matches.Single().Score == "3-0","refresh");
        foreach (var input in new[]{ "bad", "FB,A,B,3-0,25:00", "XX,A,B,-,09:15" })
        {
            bool bad = false;
            try { Update(input); } catch (FormatException) { bad = true; }
            Check(bad,"invalid");
        }
        matches = Parse(Demo); Load(Array.Empty<string>());
        Check(matches.Single().Start == "12-30 14:00","preserve cache");
    }
}
