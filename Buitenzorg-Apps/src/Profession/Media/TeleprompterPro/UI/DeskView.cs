using Buitenzorg.UI;
using TeleprompterPro.Core;
using static TeleprompterPro.Core.I18n;

namespace TeleprompterPro.UI;

public sealed partial class DeskView : Control
{
    public Window W { get; }
    readonly List<(Rect R,Action Click)> buttons = new();
    bool dark;
    int tab;
    string input = "", status = "", active = "";
    Action<string>? apply;
    Palette P => dark ? Theme.Dark : Theme.Light;
    DrawingContext dc = null!;

    public DeskView(int width, int height, bool dark, int startTab, string? testDir = null)
    {
        this.dark = dark;
        tab = startTab;
        Focusable = true;
        Init(testDir);
        W = new Window("TeleprompterPro",width,height,testDir != null) { Content = this };
        W.Adaptive(_ => { InvalidateMeasure(); InvalidateVisual(); });
        Focus();
    }

    void Button(int x,int y,int w,string text,Action click,bool on = false,int h = 32)
    {
        var r = new Rect(x,y,w,h);
        dc.FillRoundRect(r,6,on ? P.Accent : P.Surface);
        Txt.DrawCenter(dc,r,text,on ? P.OnAccent : P.Ink,12,Txt.Bold);
        buttons.Add((r,click));
    }

    void Field(int x,int y,int w,string key,object value,Action<string> change)
    {
        var r = new Rect(x,y,w,32);
        dc.FillRoundRect(r,6,P.Surface);
        string display = value.ToString() ?? "";
        if (active == key)
        {
            dc.StrokeRoundRect(r,6,P.Accent,1);
            display = input+"_";
        }
        int len = Math.Max(2,(w-14)/8);
        if (display.Length > len) display = display[^len..];
        Txt.Draw(dc,x+7,y+7,display,P.Ink,12,Txt.Mono);
        buttons.Add((r,() => { active = key; input = ""; apply = change; }));
    }

    static int Number(string s,int min,int max) => int.TryParse(s,out int n) && n >= min && n <= max ? n : throw new FormatException();
    static string NameOf(string s) => s.Trim().Length is > 0 and <= 20 ? s.Trim() : throw new FormatException();

    void CommitField()
    {
        if (input.Length > 0) apply?.Invoke(input);
        apply = null;
        active = input = "";
    }

    void Act(Action action)
    {
        status = "";
        try { action(); }
        catch (FormatException) { status = T("Nilai tidak valid. Esc untuk batal.","Invalid value. Esc to cancel."); }
        catch (IOException) { status = T("Penyimpanan gagal","Save failed"); }
        catch (UnauthorizedAccessException) { status = T("Akses ditolak","Access denied"); }
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var hit in buttons)
        {
            if (!hit.R.Contains(e.X,e.Y)) continue;
            Act(() => { CommitField(); hit.Click(); });
            return;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (apply == null) { Command(e); return; }
        if (e.Key == Keys.Enter) Act(CommitField);
        else if (e.Key == Keys.Escape) { input = ""; Act(CommitField); }
        else if (e.Key == Keys.Backspace && input.Length > 0) input = input[..^1];
        else if (e.Key >= ' ' && e.Key <= '~' && input.Length < 120) input += e.Key;
        else return;
        e.Handled = true;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        dc = context;
        buttons.Clear();
        int x = Bounds.X+14, y = Bounds.Y+12, w = Bounds.Width-28;
        if (reading)
        {
            dc.FillRect(Bounds,P.Panel);
            Draw(x,y,w,Bounds.Height-24);
            return;
        }
        dc.FillRect(Bounds,P.Bg);
        Txt.Draw(dc,x,y+3,"TeleprompterPro",P.Accent,19,Txt.Bold);
        var tabs = Tabs();
        for (int i = 0; i < tabs.Length; i++)
        {
            int id = i;
            Button(x+173+i*110,y,103,tabs[i],() => { Pause(); tab = id; },tab == id);
        }
        Button(x+w-139,y,50,IsEn ? "EN" : "ID",ToggleLanguage);
        Button(x+w-82,y,82,dark ? T("Terang","Light") : T("Gelap","Dark"),() => dark = !dark);
        int h = Bounds.Height-105;
        dc.FillRoundRect(new Rect(x,y+48,w,h),10,P.Panel);
        Draw(x+14,y+62,w-28,h-28);
        Txt.Draw(dc,x+5,Bounds.Bottom-32,status.Length > 0 ? status : T("Spasi putar atau jeda   /   Panah ubah posisi   /   M cermin   /   F fokus","Space play or pause   /   Arrows seek   /   M mirror   /   F focus"),P.Ink2,12,Txt.Reg);
    }
}
