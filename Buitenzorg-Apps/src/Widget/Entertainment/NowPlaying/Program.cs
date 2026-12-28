using DesktopTiles;
using Buitenzorg.UI;
using Buitenzorg.Media;

sealed class NowPlaying : Tile
{
    protected override string Title => "NowPlaying";
    static int Main(string[] args) => new NowPlaying().Run(args);
    readonly MediaPlayer player = new();
    readonly DispatcherTimer pump = new(100);
    readonly short[] samples = new short[128];
    readonly int[] bars = new int[12];
    string[] tracks = Array.Empty<string>();
    int index;
    Bitmap? cover;
    bool Playing => player.State == PlayState.Playing;
    static bool AudioFile(string path)
    {
        var name = path.ToUpperInvariant();
        return name.EndsWith(".WAV") || name.EndsWith(".MP3") || name.EndsWith(".FLAC") || name.EndsWith(".OGG");
    }
    protected override void Load(string[] args)
    {
        if (args.Contains("--selftest")) return;
        pump.Tick += () =>
        {
            if (!Playing) return;
            player.Pump();
            Spectrum(player.CopyRecentSamples(samples));
            InvalidateVisual();
        };
        pump.Start();
        int i = Array.IndexOf(args,"--folder");
        try { Folder(i >= 0 && i+1 < args.Length ? args[i+1] : "/disk/MUSIC"); }
        catch (Exception) { Message = T("Pilih folder audio","Choose an audio folder"); }
    }
    void Folder(string path)
    {
        var files = LocalMedia.Scan(path,AudioFile);
        if (files.Length == 0) throw new IOException();
        Select(files,0);
    }
    void Select(string[] files,int n)
    {
        string file = files[n];
        if (Buitenzorg.App.Files.Size(file) is <= 0 or > 16*1024*1024 || !player.Load(file)) throw new IOException();
        tracks = files; index = n;
        Array.Clear(bars);
        cover = LocalMedia.Open(file[..file.LastIndexOf('.')]+".PNG",88,88);
    }
    void Next()
    {
        bool resume = Playing;
        if (tracks.Length == 0) return;
        Select(tracks,(index+1)%tracks.Length);
        if (resume) player.Play();
    }
    void Toggle()
    {
        if (Playing) player.Pause();
        else player.Play();
    }
    void Spectrum(int length)
    {
        // Each bin uses a Goertzel recurrence over the latest mono PCM window.
        for (int i = 0; i < bars.Length; i++)
        {
            double k = 2*Math.Cos(2*Math.PI*(i+1)/samples.Length);
            double a = 0, b = 0;
            for (int n = 0; n < length; n++)
            {
                double v = samples[n]+k*a-b;
                b = a; a = v;
            }
            bars[i] = Math.Clamp((int)Math.Round(Math.Sqrt(Math.Max(0,a*a+b*b-k*a*b))/6000),0,56);
        }
    }
    protected override void Draw()
    {
        D.FillRoundRect(new Rect(9,44,90,90),8,P.Surface);
        if (cover != null) D.Blit(54-cover.Width/2,89-cover.Height/2,cover.Width,cover.Height,cover.Pixels);
        else
        {
            D.Ellipse(new Rect(18,53,72,72),P.Line,true);
            D.Ellipse(new Rect(40,75,28,28),P.Gold,true);
            D.Ellipse(new Rect(50,85,8,8),P.Panel,true);
        }
        for (int i = 0; i < bars.Length; i++)
        {
            int h = 3+bars[i];
            D.FillRoundRect(new Rect(110+i*8,116-h,5,h),2,i < 8 ? P.Accent : P.Gold);
        }
        string title = player.Info == null ? T("Pilih folder audio","Pick an audio folder") : player.Title;
        Text(10,144,title.Length > 22 ? title[..20]+".." : title,P.Ink,13,true);
        Text(10,170,$"{(int)player.Position} / {(int)player.Duration} s",P.Ink2,12);
        if (!Buitenzorg.App.Audio.CanStream) Text(124,170,T("Simulasi","Simulated"),P.Gold,11);
        Button(9,202,57,"Folder",() => Edit("/disk/MUSIC",Folder));
        Button(70,202,66,Playing ? T("Jeda","Pause") : T("Putar","Play"),Toggle,true);
        Button(140,202,66,T("Lanjut","Next"),Next);
    }
    protected override void Verify()
    {
        Check(AudioFile("test.ogg") && !AudioFile("file.png"),"filter");
        Check(player.Load(Wav.Build(new short[16000],8000),"Silence"),"wav");
        Check(player.Duration == 2,"duration");
        Toggle(); Check(Playing,"play");
        Toggle(); Check(player.State == PlayState.Paused,"pause");
        player.Stop();
        Spectrum(128); Check(bars.Sum() == 0,"silence");
        samples[0] = 24000;
        Spectrum(128); Check(bars.All(h => h == 4),"impulse");
        cover = new Bitmap(88,88); // Exercise artwork rendering in both themes.
    }
}
