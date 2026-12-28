using Buitenzorg.UI;

namespace DesktopTiles;

public abstract class Tile : Control
{
    public Window W { get; private set; } = null!;
    protected bool En, Dark;
    protected string Dir = "";
    protected Palette P => Dark ? Theme.Dark : Theme.Light;
    protected DrawingContext D = null!;
    protected string T(string id,string en) => En ? en : id;
    protected string Message = "";
    readonly DispatcherTimer timer = new(1000);
    readonly List<(Rect R, Action Click)> hits = new();
    string edit = "", prompt = "";
    Action<string>? accept;
    protected abstract string Title { get; }
    protected abstract void Draw();
    protected abstract void Verify();
    protected virtual void Load(string[] args) { }
    protected virtual bool Tick() => false;
    int checks;

    protected void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        checks++;
    }

    protected int Run(string[] args)
    {
        var app = new Application();
        bool test = args.Contains("--selftest");
        Dark = !args.Contains("light");
        En = args.Contains("en");
        Dir = test ? Path.Combine(Path.GetTempPath(),"w_"+Guid.NewGuid().ToString("N")[..8]) :
            Directory.Exists("/disk") ? "/disk/APPDATA/"+Title.ToUpperInvariant() :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Buitenzorg",Title);
        try
        {
            Directory.CreateDirectory(Dir);
            Focusable = true;
            W = new Window("widget:"+Title,216,264,test) { Content = this };
            Load(args);
            Focus();
            W.UpdateLayout();
            W.RenderFrame();
            if (test)
            {
                Check(W.GetValue(Window.TitleProperty).StartsWith("widget:"),"desktop");
                Check(W.LastFrameOps > 4,"render");
                Verify();
                En = Dark = true;
                InvalidateVisual();
                W.RenderFrame();
                En = Dark = false;
                InvalidateVisual();
                W.RenderFrame();
                Check(W.LastFrameOps > 4,"light render");
                Console.WriteLine($"{Title}: {checks} checks, 0 failed");
                Console.WriteLine("MILESTONE: "+Title.ToUpperInvariant()+" OK");
                return 0;
            }
            timer.Tick += () => { if (Tick()) InvalidateVisual(); };
            timer.Start();
            Console.WriteLine(Title.ToUpperInvariant()+": FRAME READY");
            app.Run(W);
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(Title+": "+ex); return 1; }
        finally { if (test && Directory.Exists(Dir)) Directory.Delete(Dir,true); }
    }

    protected void Store(string file,params string[] lines)
    {
        string temp = Path.Combine(Dir,"DATA.TMP");
        File.WriteAllLines(temp,lines);
        File.Move(temp,Path.Combine(Dir,file),true);
    }

    protected string[] Read(string file)
    {
        string path = Path.Combine(Dir,file);
        return File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>();
    }

    protected void Text(int x,int y,string label,int color,int size = 12,bool bold = false)
        => Txt.Draw(D,x,y,label,color,size,bold ? Txt.Bold : Txt.Reg);
    protected void Button(int x,int y,int w,string label,Action click,bool on = false)
    {
        var r = new Rect(x,y,w,25);
        D.FillRoundRect(r,6,on ? P.Accent : P.Surface);
        Txt.DrawCenter(D,r,label,on ? P.OnAccent : P.Ink,11,Txt.Bold);
        hits.Add((r,click));
    }

    protected void Edit(string title,Action<string> apply)
    {
        prompt = title;
        edit = "";
        accept = apply;
    }

    void Submit()
    {
        if (edit.Trim().Length > 0) accept?.Invoke(edit.Trim());
        accept = null;
    }

    void Invoke(Action action)
    {
        Message = "";
        try { action(); }
        catch (Exception) { Message = T("Periksa isian atau berkas","Check input or file"); }
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var h in hits)
            if (h.R.Contains(e.X,e.Y)) { Invoke(h.Click); return; }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (accept == null) return;
        if (e.Key == Keys.Escape) accept = null;
        else if (e.Key == Keys.Enter) Invoke(Submit);
        else if (e.Key == Keys.Backspace && edit.Length > 0) edit = edit[..^1];
        else if (e.Key >= ' ' && e.Key <= '~' && edit.Length < 160) edit += e.Key;
        else return;
        e.Handled = true;
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        D = dc;
        hits.Clear();
        D.FillRect(Bounds,P.Panel);
        Text(9,10,Title,P.Accent,13,true);
        Button(142,6,32,En ? "EN" : "ID",() => En = !En);
        Button(178,6,29,Dark ? "+" : "-",() => Dark = !Dark);
        if (accept == null) Draw();
        else
        {
            Text(10,67,prompt,P.Ink,12,true);
            Text(10,105,(edit.Length > 23 ? edit[^23..] : edit)+"_",P.Accent);
            Button(10,149,88,T("Batal","Cancel"),() => accept = null);
            Button(104,149,99,"OK",Submit,true);
        }
        if (Message.Length > 0) Text(9,238,Message,P.Gold,11);
    }
}
