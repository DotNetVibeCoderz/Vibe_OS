using DesktopTiles;
using Buitenzorg.UI;
using Buitenzorg.AI;

namespace Assist;

internal abstract class Desk : Control
{
    protected readonly Models AI = new();
    protected abstract string Title { get; }
    protected bool English, Settings, Dark;
    protected string Notice = "";
    protected DrawingContext D = null!;
    protected Palette P => Dark ? DesktopTiles.Theme.Dark : DesktopTiles.Theme.Light;
    protected string T(string id,string en) => English ? en : id;
    protected Window W = null!;
    readonly List<(Rect Area,Action Click)> buttons = new();
    string edit = "", label = "";
    bool hidden;
    int capacity;
    Action<string>? commit;
    int checks;
    protected abstract void Draw();
    protected abstract void Verify();
    protected virtual void Init() { }
    protected virtual void Finish() { }
    protected virtual void ExtraSettings() { }
    protected void Check(bool condition,string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
        checks++;
    }

    protected int Start(string[] args)
    {
        var app = new Application();
        bool test = args.Contains("--selftest");
        English = args.Contains("en");
        Dark = !args.Contains("light");
        try
        {
            Focusable = true;
            W = new Window(Title,920,574,test) { Content = this };
            Init();
            Focus(); W.UpdateLayout(); W.RenderFrame();
            if (test)
            {
                Check(W.LastFrameOps > 20,"render");
                Check(!Models.IsHttps("http://example.org") && !Models.IsHttps("https://bad\r\n"),"endpoint");
                Check(AI.Local,"offline default");
                Verify();
                Settings = true; English = true; Dark = false;
                InvalidateVisual(); W.RenderFrame();
                Check(W.LastFrameOps > 20,"settings");
                Edit("Key","",_ => { },true);
                InvalidateVisual(); W.RenderFrame();
                Check(W.LastFrameOps > 15,"masked field");
                Console.WriteLine($"{Title}: {checks} checks, 0 failed");
                Console.WriteLine("MILESTONE: "+Title.ToUpperInvariant()+" OK");
                return 0;
            }
            Console.WriteLine(Title.ToUpperInvariant()+": FRAME READY");
            app.Run(W);
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(Title+" failed: "+ex.GetType().Name);
            if (test) Console.WriteLine(ex.StackTrace);
            return 1;
        }
        finally { Finish(); }
    }

    protected void Block(int x,int y,int w,int h,int color) => D.FillRoundRect(new Rect(x,y,w,h),12,color);
    protected void Text(int x,int y,string s,int ink,int px = 14,bool bold = false)
        => Txt.Draw(D,x,y,s,ink,px,bold ? Txt.Bold : Txt.Reg);
    protected void Button(int x,int y,int w,string text,Action action,bool active = false,int h = 34)
    {
        var r = new Rect(x,y,w,h);
        D.FillRoundRect(r,8,active ? P.Accent : P.Surface);
        Txt.DrawCenter(D,r,text,active ? P.OnAccent : P.Ink,13,Txt.Bold);
        buttons.Add((r,action));
    }
    protected void Lines(int x,int y,string text,int chars,int count,int ink,int px = 14)
    {
        text = text.Replace("\r","").Trim();
        for (int n = 0; n < count && text.Length > 0; n++)
        {
            int size = Math.Min(chars,text.Length);
            int end = text[..size].IndexOf('\n');
            if (end >= 0) size = end;
            else if (size < text.Length)
            {
                int space = text[..size].LastIndexOf(' ');
                if (space > 0) size = space;
            }
            Text(x,y,text[..size]+(n == count-1 && size < text.Length ? "..." : ""),ink,px);
            y += px+6;
            text = text[size..].TrimStart();
        }
    }
    protected void Edit(string title,string initial,Action<string> action,bool secret = false,int limit = 256)
    {
        edit = secret ? "" : initial;
        label = title;
        hidden = secret;
        capacity = limit;
        commit = action;
    }
    void EndEdit(bool ok)
    {
        if (ok) commit?.Invoke(edit.Trim());
        edit = ""; commit = null; hidden = false;
    }
    protected void Attempt(Action action)
    {
        Notice = "";
        try { action(); }
        catch (Exception) { Notice = T("Gagal. Cek masukan, penyedia, izin dan koneksi.","Failed. Check input, provider, permissions and connection."); }
        InvalidateVisual();
    }
    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var b in buttons) if (b.Area.Contains(e.X,e.Y)) { Attempt(b.Click); return; }
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (commit == null) return;
        if (e.Key == Keys.Escape) EndEdit(false);
        else if (e.Key == Keys.Enter) Attempt(() => EndEdit(true));
        else if (e.Key == Keys.CtrlA) edit = "";
        else if (e.Key == Keys.CtrlV)
        {
            string clip = Buitenzorg.App.Clipboard.GetText().Trim();
            if (clip.Length+edit.Length <= capacity) edit += clip;
            else Notice = T("Teks terlalu panjang","Text is too long");
        }
        else if (e.Key == Keys.Backspace && edit.Length > 0) edit = edit[..^1];
        else if (e.Key >= ' ' && e.Key <= '~' && edit.Length < capacity) edit += e.Key;
        else return;
        e.Handled = true;
        InvalidateVisual();
    }

    string document = "", heading = "";
    readonly List<string> rows = new();
    int page;
    protected void ReadAll(string title,string text)
    {
        if (text.Trim().Length == 0) return;
        heading = title;
        document = text;
        page = 0;
        rows.Clear();
        foreach (string paragraph in text.Replace("\r","").Split('\n'))
        {
            string s = paragraph;
            while (s.Length > 72)
            {
                int end = s[..72].LastIndexOf(' ');
                if (end < 1) end = 72;
                rows.Add(s[..end]);
                s = s[end..].TrimStart();
            }
            rows.Add(s);
        }
    }
    void Document()
    {
        Block(20,76,880,451,P.Panel);
        Text(48,100,heading,P.Accent,20,true);
        int pages = (rows.Count+13)/14;
        for (int i = 0; i < 14 && page*14+i < rows.Count; i++)
            Text(48,147+22*i,rows[page*14+i],P.Ink,15);
        Button(48,473,113,T("Kembali","Back"),() => document = "");
        Button(173,473,153,T("Salin","Copy"),() =>
        {
            if (Buitenzorg.App.Clipboard.SetText(document)) Notice = T("Tersalin","Copied");
        },true);
        Button(680,473,50,"<",() => page = Math.Max(0,page-1));
        Text(744,481,$"{page+1} / {pages}",P.Ink2);
        Button(818,473,50,">",() => page = Math.Min(pages-1,page+1));
    }

    void Providers()
    {
        Block(20,82,880,214,P.Panel);
        Text(42,98,T("Penyedia teks","Text provider"),P.Ink,19,true);
        Button(42,137,145,"Local GGUF",() => AI.Source = Mode.Local,AI.Local);
        Button(195,137,140,T("Brankas OS","OS vault"),() => AI.Source = Mode.Vault,AI.Source == Mode.Vault);
        Button(343,137,126,"Manual",() => AI.Source = Mode.Manual,AI.Source == Mode.Manual);
        if (AI.Local)
        {
            Text(42,194,"/disk/STORIES.GGU",P.Accent,15,true);
            Text(42,230,T("Model kecil untuk eksperimen. Jawaban bisa melenceng.","Small experimental model. Replies may be off topic."),P.Ink2);
        }
        else if (AI.Source == Mode.Vault)
        {
            Button(42,192,206,T("Nama penyedia","Provider name"),() => Edit("AIPROV.CFG",AI.Provider,s => AI.Provider = s,false,32));
            Text(262,199,AI.Provider,P.Ink,15,true);
            Text(42,246,T("Pakai nama dari Pengaturan > AI. Kunci tetap di brankas.","Use a name from Settings > AI. No local key file is written."),P.Ink2);
        }
        else
        {
            Button(42,192,174,"HTTPS /v1",() => Edit("Endpoint",AI.Endpoint,s => { if (!Models.IsHttps(s)) throw new FormatException(); AI.Key = ""; AI.Endpoint = s; }));
            Button(224,192,145,"Model",() => Edit("Model",AI.Model,s => AI.Model = s,false,60));
            Button(377,192,154,AI.Key == "" ? "API key" : "API key  ****",() => Edit("API key","",s => AI.Key = s,true,512));
            Text(42,244,(AI.Endpoint+"  /  "+AI.Model).PadRight(78)[..78],P.Ink2);
        }
        ExtraSettings();
        Text(31,502,T("Pengaturan hanya untuk sesi ini. Gunakan layanan tepercaya.","Settings last for this session. Use trusted services."),P.Ink2);
    }

    public override void Render(DrawingContext dc)
    {
        D = dc;
        buttons.Clear();
        D.FillRect(Bounds,P.Bg);
        Text(25,21,Title,P.Ink,23,true);
        Text(263,28,AI.Local ? "LOCAL" : AI.Source == Mode.Vault ? "CLOUD  /  VAULT" : "CLOUD  /  MANUAL",P.Accent,13,true);
        Button(592,18,160,Settings ? T("Kembali","Back") : T("Pengaturan","Settings"),() => Settings = !Settings,Settings);
        Button(761,18,57,English ? "EN" : "ID",() => English = !English);
        Button(826,18,74,Dark ? T("Terang","Light") : T("Gelap","Dark"),() => Dark = !Dark);
        if (Settings) Providers(); else if (document.Length > 0) Document(); else Draw();
        if (commit != null)
        {
            buttons.Clear();
            D.BlendRoundRect(new Rect(0,0,920,574),0,0x010C10,185);
            Block(104,132,712,300,P.Panel);
            Text(132,158,label,P.Ink,19,true);
            Block(130,200,658,128,P.Bg);
            string shown = hidden ? new string('*',Math.Min(edit.Length,40)) : edit;
            Lines(144,213,(shown.Length > 276 ? shown[^276..] : shown)+"_",72,5,P.Ink);
            Text(132,348,"Ctrl+V   /   "+edit.Length+" / "+capacity,P.Ink2,12);
            Button(539,368,114,T("Batal","Cancel"),() => EndEdit(false));
            Button(663,368,124,"OK",() => EndEdit(true),true);
        }
        Text(26,542,Notice,P.Gold,13,true);
    }
}
