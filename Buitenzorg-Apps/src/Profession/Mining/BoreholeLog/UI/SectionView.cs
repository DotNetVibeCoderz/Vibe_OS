using BoreholeLog.Core;
using static BoreholeLog.Core.I18n;
using Buitenzorg.UI;

namespace BoreholeLog.UI;

public sealed partial class DeskView
{
    Section data = null!;
    int hole, first;
    readonly int[] colors = { 0xB07C51, 0xBEB7A2, 0xF4B438, 0x25B7A0, 0x647997, 0x9E91CE };
    string[] Tabs() => new[] { T("Log bor","Log"),T("Penampang","Section"),T("Estimasi","Estimate") };

    void Init(string? dir)
    {
        data = new Section(dir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/BOREHOLELOG" :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Buitenzorg","BoreholeLog")));
    }

    void Draw(int x,int y,int w,int h)
    {
        void Label(int a,int b,string text) => Txt.Draw(dc,a,b,text,P.Ink2,12,Txt.Bold);
        var names = data.Holes.SelectMany(h => h).Select(l => l.Rock).Distinct().ToList();
        int Color(Layer l) => colors[names.IndexOf(l.Rock)%colors.Length];
        var list = data.Holes[hole];
        var all = data.Calculate(data.Holes);
        for (int i = 0; i < 3; i++)
        {
            int id = i;
            Button(x+i*88,y,80,"BH-0"+(i+1),() => { hole = id; first = 0; },hole == i);
        }
        Button(x+w-230,y,108,T("Simpan","Save"),() => { data.Save(); status = "BORE.DB   OK"; },true);
        Button(x+w-112,y,112,T("Ekspor CSV","Export CSV"),() => status = data.Export());
        y += 56;
        h -= 56;
        if (tab == 0)
        {
            int unit = w/6;
            Label(x,y,T("Dari (m)","From (m)"));
            Label(x+unit,y,T("Hingga (m)","To (m)"));
            Label(x+2*unit,y,T("Litologi","Lithology"));
            Label(x+4*unit,y,T("Tebal (m)","Thickness (m)"));
            Label(x+5*unit,y,T("Kadar (%)","Grade (%)"));
            double z = list.Take(first).Sum(l => l.Thickness);
            for (int j = first; j < list.Count && 25+(j-first)*42+32 < h-48; j++)
            {
                int id = j, b = y+25+(j-first)*42;
                var l = list[j];
                dc.FillRect(new Rect(x,b,8,32),Color(l));
                Label(x+15,b+8,$"{z:F2}");
                z += l.Thickness;
                Label(x+unit,b+8,$"{z:F2}");
                Field(x+unit*2,b,unit*2-12,"r"+id,l.Rock,s =>
                {
                    if (!char.IsAsciiLetter(s[0]) || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-')) throw new FormatException();
                    list[id] = list[id] with { Rock = NameOf(s) };
                });
                Field(x+4*unit,b,unit-10,"m"+id,l.Thickness,s => list[id] = list[id] with { Thickness = Section.Value(s,0.01,10000) });
                Field(x+5*unit,b,unit-10,"g"+id,l.Grade,s => list[id] = list[id] with { Grade = Section.Value(s,0,100) });
            }
            Button(x,y+h-36,44,"<",() => first = Math.Max(0,first-1));
            Button(x+50,y+h-36,44,">",() => first = Math.Min(list.Count-1,first+1));
            Button(x+104,y+h-36,130,T("+ Lapisan","+ Layer"),() =>
            {
                if (list.Count < 24) { list.Add(new Layer("Rock",1,0)); first = Math.Max(0,list.Count-5); }
            });
            Button(x+242,y+h-36,142,T("Hapus terakhir","Remove last"),() =>
            {
                if (list.Count > 1) { list.RemoveAt(list.Count-1); first = Math.Min(first,list.Count-1); }
            });
            Txt.DrawRight(dc,x+w,y+h-29,$"{list.Count}/24    {list.Sum(l => l.Thickness):F2} m",P.Accent,13,Txt.Bold);
            return;
        }
        if (tab == 1)
        {
            double depth = data.Holes.Max(a => a.Sum(l => l.Thickness));
            int height = h-55;
            for (int j = 0; j <= 5; j++)
            {
                int line = y+30+height*j/5;
                Label(x,line-6,$"{depth*j/5:F1} m");
                dc.Line(x+80,line,x+w,line,P.Line);
            }
            int width = (w-90)/3;
            for (int i = 0; i < 3; i++)
            {
                int a = x+96+i*width;
                Txt.Draw(dc,a,y,"BH-0"+(i+1),i == hole ? P.Accent : P.Ink,14,Txt.Bold);
                double z = 0;
                foreach (var l in data.Holes[i])
                {
                    int top = y+30+(int)(z/depth*height);
                    z += l.Thickness;
                    int size = y+30+(int)(z/depth*height)-top;
                    dc.FillRect(new Rect(a,top,width-23,Math.Max(1,size-1)),Color(l));
                    if (size > 20) Txt.Draw(dc,a+6,top+(size-16)/2,$"{l.Rock[..Math.Min(10,l.Rock.Length)]}  {l.Grade:F2}%",0x08161D,12,Txt.Bold);
                }
            }
            return;
        }
        Label(x,y,T("Luas model (m2)","Model area (m2)"));
        Label(x+222,y,T("Kadar batas (%)","Cutoff (%)"));
        Field(x,y+23,210,"area",data.Area,s => data.Area = Section.Value(s,1,100000000));
        Field(x+222,y+23,170,"cut",data.Cutoff,s => data.Cutoff = Section.Value(s,0,100));
        Label(x,y+85,T("Lubang","Hole"));
        Label(x+w/3,y+85,T("Tebal lolos (m)","Included (m)"));
        Label(x+2*w/3,y+85,T("Kadar tertimbang (%)","Weighted grade (%)"));
        for (int i = 0; i < 4; i++)
        {
            var estimate = i == 3 ? all : data.Calculate(new[] { data.Holes[i] });
            int b = y+113+i*32;
            Label(x,b,i == 3 ? T("Gabungan","Combined") : "BH-0"+(i+1));
            Label(x+w/3,b,$"{estimate.Depth:F2}");
            Label(x+2*w/3,b,estimate.Depth == 0 ? "-" : $"{estimate.Grade:F2}");
        }
        Txt.Draw(dc,x,y+h-45,T("Volume simulasi   ","Simulated volume   ")+$"{all.Volume:F2} m3",P.Accent,20,Txt.Bold);
    }
}
