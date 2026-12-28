using Buitenzorg.UI;
using Buitenzorg.Media;
using TaniSmart.Core;
using static TaniSmart.Core.I18n;

namespace TaniSmart.UI;

public sealed partial class FarmView : Control
{
    public Window W { get; }
    readonly Journal journal;
    readonly List<(Rect R, Action Click)> buttons = new();
    readonly string[] data = new string[12];
    int index, tab, focus = -1;
    bool dark, replace;
    string status = "", summary = "";
    Leaf? leaf;
    int[]? preview;
    const int Photo = 8, Provider = 9, Model = 10, Key = 11;

    public FarmView(int width, int height, bool dark, int startTab, string? testDir = null)
    {
        this.dark = dark;
        tab = startTab;
        journal = new Journal(testDir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/TANISMART" :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Buitenzorg","TaniSmart")));
        data[Photo] = "/disk/DOKUMEN/DAUN.JPG";
        data[Provider] = "";
        data[Model] = "gpt-4o-mini";
        data[Key] = "";
        SelectPlot(0);
        Focusable = true;
        W = new Window("TaniSmart",width,height,testDir != null) { Content = this };
        W.Adaptive(_ => { InvalidateMeasure(); InvalidateVisual(); });
        Focus();
    }

    void SelectPlot(int i)
    {
        index = i;
        var p = i < journal.Plots.Count ? journal.Plots[i] :
            new Plot("P"+(i+1),2500,100,25,1,12,2026,7,0,0);
        p.Fields().CopyTo(data,0);
        focus = -1;
        status = "";
    }

    void Save()
    {
        try
        {
            journal.Save(index,Plot.Parse(data));
            status = T("Petak tersimpan","Plot saved");
        }
        catch (FormatException) { status = T("Periksa angka dan tanggal","Check numbers and date"); }
        catch (Exception) { status = T("Gagal menyimpan","Could not save"); }
    }

    void Scan()
    {
        leaf = null;
        preview = null;
        summary = "";
        try
        {
            if (!Picture.IsPictureName(data[Photo])) throw new FormatException();
            var photo = Picture.Load(data[Photo]) ?? throw new FormatException();
            int[] result = new int[240*150];
            photo.Render(0,result,240,150,0,0,photo.Width,photo.Height);
            leaf = Leaf.Analyze(result);
            preview = result;
            status = T("Analisis lokal","Local analysis");
        }
        catch (Exception) { status = T("Periksa foto dan warna daun","Check photo and leaf colors"); }
    }

    void Cloud()
    {
        if (leaf == null || (data[Provider].Length == 0 && (data[Model].Length == 0 || data[Key].Length == 0)))
        {
            status = T("Periksa foto dan konfigurasi","Check photo and settings");
            return;
        }
        try
        {
            summary = leaf.Summary(IsEn,data[Provider],data[Model],data[Key]);
            status = T("Ringkasan diterima","Summary received");
        }
        catch (Exception) { status = T("Layanan tidak tersedia","Service unavailable"); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var b in buttons)
        {
            if (!b.R.Contains(e.X,e.Y)) continue;
            focus = -1;
            status = "";
            b.Click();
            InvalidateVisual();
            return;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (focus < 0) return;
        if (e.Key == Keys.Enter || e.Key == Keys.Escape) focus = -1;
        else
        {
            if (e.Key == Keys.Backspace)
            {
                if (data[focus].Length > 0) data[focus] = data[focus][..^1];
            }
            else if (e.Key >= ' ' && e.Key <= '~')
            {
                if (replace) data[focus] = "";
                int limit = focus == Key ? 256 : focus == Photo ? 160 : focus == 0 ? 24 : 48;
                if (data[focus].Length < limit) data[focus] += e.Key;
            }
            else return;
            replace = false;
            if (focus == Photo) { leaf = null; preview = null; summary = ""; }
        }
        e.Handled = true;
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        var p = dark ? Theme.Dark : Theme.Light;
        int x = Bounds.X+18, y = Bounds.Y+13, right = Bounds.Right-18, width = right-x;
        buttons.Clear();
        dc.FillRect(Bounds,p.Bg);
        void Button(int a,int b,int w,string text,Action click,bool active = false)
        {
            var r = new Rect(a,b,w,31);
            dc.FillRoundRect(r,7,active ? p.Accent : p.Surface);
            Txt.DrawCenter(dc,r,text,active ? p.OnAccent : p.Ink,12,Txt.Bold);
            buttons.Add((r,click));
        }
        void Field(int id,int a,int b,int w,string title)
        {
            Txt.Draw(dc,a,b,title,p.Ink2,12,Txt.Reg);
            var area = new Rect(a,b+20,w,32);
            dc.FillRoundRect(area,6,p.Surface);
            if (id == focus) dc.StrokeRoundRect(area,6,p.Accent,1);
            string value = id == Key ? new string('*',Math.Min(16,data[id].Length)) : data[id];
            int chars = (w-20)/9;
            if (value.Length > chars) value = value[^chars..];
            Txt.Draw(dc,a+9,b+27,value+(focus == id ? "_" : ""),p.Ink,13,Txt.Mono);
            buttons.Add((area,() => { focus = id; replace = true; }));
        }
        Txt.Draw(dc,x,y+2,"TaniSmart",p.Accent,21,Txt.Bold);
        Button(x+140,y,105,T("Petak","Plots"),() => tab = 0,tab == 0);
        Button(x+252,y,105,T("Kalender","Calendar"),() => tab = 1,tab == 1);
        Button(x+364,y,105,T("Daun","Leaf"),() => tab = 2,tab == 2);
        Button(right-142,y,54,IsEn ? "EN" : "ID",() => { IsEn = !IsEn; summary = ""; });
        Button(right-82,y,82,dark ? T("Terang","Light") : T("Gelap","Dark"),() => dark = !dark);
        y += 55;
        int split = x+width/2+8, col = width/2-8;
        dc.FillRoundRect(new Rect(x,y,width,Bounds.Bottom-y-46),12,p.Panel);
        x += 16;
        col -= 25;
        y += 14;
        if (tab != 2)
        {
            Button(x,y,40,"<",() => SelectPlot(Math.Max(0,index-1)));
            Button(x+48,y,40,">",() => SelectPlot(Math.Min(index+1,Math.Max(0,journal.Plots.Count-1))));
            Button(x+96,y,98,T("+ Baru","+ New"),() => { if (journal.Plots.Count < 64) SelectPlot(journal.Plots.Count); });
            string tag = index == journal.Plots.Count ? T("Draf contoh","Sample draft") : $"{index+1} / {journal.Plots.Count}";
            Txt.Draw(dc,x+208,y+6,tag,p.Gold,12,Txt.Bold);
            Button(right-156,y,138,T("Simpan petak","Save plot"),Save,true);
            y += 54;
            Plot? plot = null;
            try { plot = Plot.Parse(data); } catch (FormatException) { }
            if (tab == 0)
            {
                string[] names = { T("Petak / fase","Plot / phase"),T("Luas (m2)","Area (m2)"),
                    "NPK kg/ha",T("Porsi fase (%)","Phase share (%)"),T("Tanam YYYY-MM-DD","Start YYYY-MM-DD"),
                    T("Irigasi tiap (hari)","Water every (days)"),T("Panen (kg)","Yield (kg)"),T("Biaya (Rp)","Cost (IDR)") };
                for (int i = 0; i < 8; i++) Field(i,x+(i%2)*(col/2+2),y+(i/2)*66,col/2-8,names[i]);
                if (plot != null)
                {
                    string[] labels = { T("ALOKASI NPK FASE","PHASE NPK ALLOCATION"),T("IRIGASI BERIKUT","NEXT IRRIGATION"),T("HPP PER KG","COST PER KG") };
                    string[] values = { $"{plot.Npk:F2} kg",plot.Next(DateTime.Today).ToString("yyyy-MM-dd"),
                        plot.UnitCost == null ? T("Belum panen","No harvest") : $"Rp {plot.UnitCost:F0}" };
                    for (int i = 0; i < 3; i++)
                    {
                        int top = y+i*86;
                        dc.FillRoundRect(new Rect(split,top,col,76),8,p.Surface);
                        Txt.Draw(dc,split+14,top+9,labels[i],p.Ink2,11,Txt.Bold);
                        Txt.Draw(dc,split+14,top+30,values[i],i == 1 ? p.Gold : p.Accent,22,Txt.Bold);
                    }
                }
                else Txt.Draw(dc,split,y,T("Periksa data petak","Check plot data"),p.Gold,14,Txt.Bold);
            }
            else if (plot != null)
            {
                Txt.Draw(dc,x,y,plot.Name+"  /  "+T("Tanam ","Planted ")+plot.Start.ToString("yyyy-MM-dd"),p.Accent,18,Txt.Bold);
                var next = plot.Next(DateTime.Today);
                for (int i = 0; i < 8; i++)
                {
                    int a = x+i%2*(col+16), b = y+45+i/2*54;
                    dc.FillRoundRect(new Rect(a,b,col,46),8,p.Surface);
                    Txt.Draw(dc,a+12,b+12,T("Irigasi ","Irrigation ")+(i+1),p.Ink2,13,Txt.Reg);
                    Txt.DrawRight(dc,a+col-12,b+12,next.AddDays(i*plot.Irrigation).ToString("yyyy-MM-dd"),p.Ink,14,Txt.Mono);
                }
            }
            else Txt.Draw(dc,x,y,T("Periksa data petak","Check plot data"),p.Gold,14,Txt.Bold);
        }
        else
        {
            Field(Photo,x,y,col,T("Foto daun di disk","Leaf image on disk"));
            Button(x,y+62,col,T("Analisis lokal","Analyze locally"),Scan,true);
            if (preview != null && leaf != null)
            {
                dc.Blit(x,y+106,240,150,preview);
                Txt.Draw(dc,x,y+268,$"{T("Hijau","Green")} {leaf.Green}%   {T("Kuning","Yellow")} {leaf.Yellow}%   {T("Cokelat","Brown")} {leaf.Brown}%",p.Accent,13,Txt.Bold);
            }
            Txt.Draw(dc,x,y+300,T("Indikator warna saja, tanpa diagnosis","Color indicators only, no diagnosis"),p.Gold,12,Txt.Reg);
            Field(Provider,split,y,col,T("Penyedia OS dari brankas (opsional)","OS vault provider name (optional)"));
            Field(Model,split,y+62,col,T("Model OpenAI manual","Manual OpenAI model"));
            Field(Key,split,y+124,col,T("Kunci manual untuk sesi ini","Manual key for this session"));
            Button(split,y+188,col,T("Kirim persentase ke AI","Send percentages to AI"),Cloud);
            int length = col/9;
            for (int i = 0; i < 4 && i*length < summary.Length; i++)
                Txt.Draw(dc,split,y+230+i*19,summary.Substring(i*length,Math.Min(length,summary.Length-i*length)),p.Ink,12,Txt.Reg);
        }
        Txt.Draw(dc,x,Bounds.Bottom-33,status.Length > 0 ? status : T("Klik nilai untuk mengganti  /  Enter selesai","Click a value to replace it  /  Enter to finish"),p.Ink2,12,Txt.Reg);
    }
}
