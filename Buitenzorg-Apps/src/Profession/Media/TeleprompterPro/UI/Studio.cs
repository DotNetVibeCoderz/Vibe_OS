using Buitenzorg.UI;
using TeleprompterPro.Core;
using static TeleprompterPro.Core.I18n;
using G = System.Drawing;

namespace TeleprompterPro.UI;

public sealed partial class DeskView
{
    readonly DispatcherTimer timer = new(16);
    readonly Dictionary<int,G.Bitmap> cache = new();
    Script script = Script.Example(IsEn);
    List<(int Id,string Text)> lines = new();
    long[] elapsed = new long[3];
    int size = 34, speed = 36, lastWidth, first, previousRow = 53;
    int Row => size+19;
    int Current => lines.Count == 0 ? 0 : lines[Math.Min(lines.Count-1,(int)(position/Row))].Id;
    bool mirror, custom, oldDark, reading;
    double position;
    long last;
    string path = "/disk/DOKUMEN/SHOW.TXT";

    void Init(string? dir)
    {
        timer.Tick += () => Advance(Clock.Now);
    }

    string[] Tabs() => new[] { T("Studio","Studio"),T("Segmen","Rundown"),T("Naskah","Script") };
    int initialFrame;
    long started;

    void Pause()
    {
        if (!timer.IsEnabled) return;
        timer.Stop();
        long duration = Clock.Now-started;
        if (duration >= 1000)
            Console.WriteLine($"PROMPTER: {W.Frames-initialFrame} frames in {duration} ms");
    }

    void ToggleLanguage()
    {
        IsEn = !IsEn;
        if (!custom) Replace(Script.Example(IsEn),false);
    }

    void Replace(Script next,bool fromDisk)
    {
        Pause();
        script = next;
        custom = fromDisk;
        position = first = 0;
        elapsed = new long[next.Parts.Count];
        lastWidth = 0;
        lines.Clear();
        Clear();
    }

    void Clear()
    {
        foreach (var image in cache.Values) image.Dispose();
        cache.Clear();
    }

    void Play()
    {
        if (timer.IsEnabled) { Pause(); return; }
        if (position >= lines.Count*Row) position = 0;
        initialFrame = W.Frames; started = last = Clock.Now;
        timer.Start();
    }

    void Advance(long now)
    {
        long delta = Math.Max(0,now-last);
        last = now;
        elapsed[Current] += delta;
        position = Math.Min(lines.Count*Row,position+speed*delta/1000.0);
        if (position >= lines.Count*Row) Pause();
        InvalidateVisual();
    }

    void Jump(int i)
    {
        Pause();
        tab = 0;
        position = Math.Max(0,lines.FindIndex(l => l.Id == i))*Row;
    }

    void Command(KeyEventArgs e)
    {
        if (tab != 0) return;
        if (e.Key is 'f' or 'F' || e.Key == Keys.Escape)
        {
            reading = e.Key != Keys.Escape && !reading;
            Clear();
        }
        else if (e.Key == Keys.Space) Play();
        else if (e.Key == Keys.Up) position = Math.Max(0,position-Row);
        else if (e.Key == Keys.Down) position = Math.Min((lines.Count-1)*Row,position+Row);
        else if (e.Key == Keys.Home) Jump(0);
        else if (e.Key is 'm' or 'M') { mirror = !mirror; Clear(); }
        else return;
        e.Handled = true;
        InvalidateVisual();
    }

    static string Time(long ms) => $"{ms/60000:D2}:{ms/1000%60:D2}";

    G.Bitmap RenderLine(int i,int width)
    {
        if (cache.TryGetValue(i,out var image)) return image;
        image = new G.Bitmap(width,Row);
        using var g = G.Graphics.FromImage(image);
        g.Clear(G.Color.FromArgb(255,P.Panel >> 16,(P.Panel >> 8)&255,P.Panel&255));
        if (mirror) { g.TranslateTransform(width,0); g.ScaleTransform(-1,1); }
        using var font = new G.Font("Consolas",size,G.FontStyle.Bold,G.GraphicsUnit.Pixel);
        using var brush = new G.SolidBrush(dark ? G.Color.White : G.Color.Black);
        g.DrawString(lines[i].Text,font,brush,5,2);
        cache[i] = image;
        return image;
    }

    void Draw(int x,int y,int w,int h)
    {
        if (w != lastWidth || oldDark != dark)
        {
            int prior = Math.Max(0,Math.Min(lines.Count-1,(int)(position/previousRow)));
            int part = lines.Count == 0 ? 0 : lines[prior].Id;
            int offset = lines.Take(prior).Where(l => l.Id == part).Sum(l => l.Text.Length+1);
            double fraction = position/previousRow - Math.Floor(position/previousRow);
            Clear();
            lines = script.Wrap(Math.Max(8,(int)((w-70)/(size*.68))));
            if (lastWidth != w)
            {
                int row = Math.Max(0,lines.FindIndex(l => l.Id == part));
                while (row+1 < lines.Count && lines[row+1].Id == part && offset > lines[row].Text.Length)
                    offset -= lines[row++].Text.Length+1;
                position = (row+fraction)*Row;
                previousRow = Row;
            }
            lastWidth = w;
            oldDark = dark;
        }
        if (tab == 2)
        {
            Txt.Draw(dc,x,y,T("Naskah UTF-8","UTF-8 script"),P.Accent,18,Txt.Bold);
            Field(x,y+40,w-156,"path",path,s => path = s.Trim());
            Button(x+w-142,y+40,142,T("Muat TXT","Load TXT"),() =>
            {
                if (!path.EndsWith(".txt",StringComparison.OrdinalIgnoreCase) || new FileInfo(path).Length > 65536) throw new FormatException();
                Replace(new Script(File.ReadAllText(path)),true);
                tab = 0;
            },true);
            Button(x,y+93,160,T("Contoh","Sample"),() => { Replace(Script.Example(IsEn),false); tab = 0; });
            Txt.Draw(dc,x,y+156,T("Awali setiap segmen dengan # dan spasi.","Start each segment with # and a space."),P.Ink,15,Txt.Bold);
            Txt.Draw(dc,x,y+202,"# "+script.Parts[0].Name,P.Gold,14,Txt.Mono);
            Txt.Draw(dc,x,y+232,script.Parts[0].Text[..Math.Min(64,script.Parts[0].Text.Length)],P.Ink2,13,Txt.Mono);
            return;
        }
        if (tab == 1)
        {
            Txt.Draw(dc,x,y+5,T("Waktu siaran","On-air time")+"   "+Time(elapsed.Sum()),P.Accent,17,Txt.Bold);
            Button(x+w-100,y,44,"<",() => first = Math.Max(0,first-1));
            Button(x+w-50,y,44,">",() => first = Math.Min(elapsed.Length-1,first+1));
            for (int i = first; i < elapsed.Length && (i-first)*58+98 <= h; i++)
            {
                int id = i, b = y+52+(i-first)*58;
                Button(x,b,w-142,$"{i+1:D2}   {script.Parts[i].Name}",() => Jump(id),Current == i,44);
                Txt.DrawRight(dc,x+w-12,b+11,Time(elapsed[i]),P.Gold,17,Txt.Mono);
            }
            return;
        }

        if (!reading) Txt.Draw(dc,x,y+3,$"{Current+1:D2} / {script.Parts.Count:D2}   "+script.Parts[Current].Name,P.Accent,15,Txt.Bold);
        if (!reading) Txt.DrawRight(dc,x+w,y+3,Time(elapsed.Sum()),P.Gold,19,Txt.Mono);
        var area = reading ? new Rect(x+20,y,w-40,h) : new Rect(x+20,y+42,w-40,h-98);
        int cue = area.Y+area.Height/3;
        dc.PushClip(area);
        int start = Math.Max(0,(int)((position+area.Y-cue)/Row)-1);
        int end = Math.Min(lines.Count,start+area.Height/Row+4);
        foreach (int i in cache.Keys.Where(i => i < start || i >= end).ToArray())
        {
            cache[i].Dispose();
            cache.Remove(i);
        }
        for (int i = start; i < end; i++)
            dc.DrawImage(RenderLine(i,area.Width),area.X,cue+i*Row-(int)position);
        dc.PopClip();
        Txt.Draw(dc,x,cue+5,">",P.Gold,20,Txt.Bold);
        Txt.DrawRight(dc,x+w,cue+5,"<",P.Gold,20,Txt.Bold);
        if (reading) return;
        int by = y+h-36;
        Button(x,by,90,timer.IsEnabled ? T("Jeda","Pause") : T("Putar","Play"),Play,true);
        Button(x+97,by,76,"Reset",() => { Jump(0); Array.Clear(elapsed); });
        Button(x+183,by,42,"-",() => speed = Math.Max(6,speed-6));
        Txt.DrawCenter(dc,new Rect(x+226,by,88,32),speed+" px/s",P.Ink,12,Txt.Bold);
        Button(x+315,by,42,"+",() => speed = Math.Min(180,speed+6));
        Button(x+369,by,54,"A-",() => { size = Math.Max(18,size-4); lastWidth = 0; });
        Button(x+428,by,54,"A+",() => { size = Math.Min(58,size+4); lastWidth = 0; });
        Button(x+w-128,by,128,T("Cermin","Mirror"),() => { mirror = !mirror; Clear(); },mirror);
    }
}
