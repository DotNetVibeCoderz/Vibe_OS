using Buitenzorg.UI;
using ContainerLoad3D.Core;
using static ContainerLoad3D.Core.I18n;

namespace ContainerLoad3D.UI;

public sealed partial class LoadView : Control
{
    public Window W { get; }
    readonly List<(Rect Area, Action Click)> hits = new();
    readonly Cargo[] cargo = Planner.Example();
    List<Box> plan = new();
    Bay Vehicle => Planner.Vehicles[vehicle];
    bool dark;
    int vehicle, step, selected, field = -1;
    string input = "";
    System.Drawing.Bitmap? picture;

    public LoadView(int width, int height, bool dark, int tab, bool test = false)
    {
        this.dark = dark;
        Focusable = true;
        W = new Window("ContainerLoad3D", width, height, test) { Content = this };
        W.Adaptive(_ => { InvalidateMeasure(); InvalidateVisual(); });
        Repack();
        if (tab == 1) step = Math.Min(8, plan.Count);
        Focus();
    }

    void Repack()
    {
        plan = Planner.Solve(Vehicle, cargo);
        SetStep(plan.Count);
    }

    void SetStep(int value)
    {
        step = Math.Clamp(value, 0, plan.Count);
        picture?.Dispose();
        picture = null;
        field = -1;
    }

    void Apply()
    {
        if (field < 0 || !int.TryParse(input, out int n) || n < 0 || (n == 0 && field != 4)
            || n > (field == 4 ? 60 : field == 3 ? 25000 : 1500)) return;
        var c = cargo[selected];
        cargo[selected] = field switch
        {
            0 => c with { L = n }, 1 => c with { W = n }, 2 => c with { H = n },
            3 => c with { Kg = n }, _ => c with { Count = n }
        };
        Repack();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var hit in hits)
        {
            if (!hit.Area.Contains(e.X, e.Y)) continue;
            hit.Click();
            InvalidateVisual();
            return;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Keys.Left) SetStep(step - 1);
        else if (e.Key == Keys.Right) SetStep(step + 1);
        else if (e.Key == Keys.Escape) field = -1;
        else if (field < 0) return;
        else if (e.Key == Keys.Enter) Apply();
        else if (e.Key == Keys.Backspace && input.Length > 0) input = input[..^1];
        else if (char.IsAsciiDigit(e.Key) && input.Length < 5) input += e.Key;
        else return;
        e.Handled = true;
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        var p = dark ? Theme.Dark : Theme.Light;
        hits.Clear();
        dc.FillRect(Bounds, p.Bg);
        int x = Bounds.X + 14, y = Bounds.Y + 12, right = Bounds.Right - 14;
        int bottom = Bounds.Bottom - 12, panel = right - 226, w = panel - x - 12;
        void Button(int a, int b, int width, string label, Action click, bool active = false)
        {
            var r = new Rect(a, b, width, 30);
            dc.FillRoundRect(r, 7, active ? p.Accent : p.Surface);
            Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 12, Txt.Bold);
            hits.Add((r, click));
        }
        Txt.Draw(dc,x,y+2,"ContainerLoad3D",p.Ink,18,Txt.Bold);
        string[] labels = { "20 ft", "40 ft", T("Truk","Truck") };
        for (int i = 0; i < 3; i++)
        {
            int id = i;
            Button(x+194+i*80,y,73,labels[i],() => { vehicle = id; Repack(); },i == vehicle);
        }
        Button(right-140,y,52,IsEn ? "EN" : "ID",() => IsEn = !IsEn);
        Button(right-80,y,80,dark ? T("Terang","Light") : T("Gelap","Dark"),() => { dark = !dark; SetStep(step); });
        y += 46;
        var bay = Vehicle;
        var loaded = plan.Take(step);
        int total = cargo.Sum(c => c.Count);
        double percent = 100.0 * loaded.Sum(b => b.Volume) / (bay.L * bay.W * bay.H);
        int weight = loaded.Sum(b => b.Kg);
        var (front, rear) = Planner.Reactions(bay, loaded);
        dc.FillRoundRect(new Rect(x,y,w,bottom-y),10,p.Panel);
        Txt.Draw(dc,x+14,y+14,$"{bay.L} x {bay.W} x {bay.H} cm",p.Ink2,12,Txt.Mono);
        Txt.DrawRight(dc,x+w-14,y+14,$"{weight} / {bay.Limit} kg   |   {percent:F1}%",p.Accent,13,Txt.Bold);
        int h = Math.Max(60,bottom-y-162);
        if (picture == null || picture.Width != w-12 || picture.Height != h)
        {
            picture?.Dispose();
            picture = Scene.Draw(bay,plan,step,w-12,h,dark);
        }
        dc.DrawImage(picture,x+6,y+40);
        int by = bottom-112;
        Button(x+12,by,44,"|<",() => SetStep(0));
        Button(x+62,by,44,"<",() => SetStep(step-1));
        Button(x+w-106,by,44,">",() => SetStep(step+1));
        Button(x+w-56,by,44,">|",() => SetStep(plan.Count));
        Txt.DrawCenter(dc,new Rect(x+110,by,w-220,30),T("Langkah ","Step ")+step+" / "+plan.Count,p.Ink,14,Txt.Bold);
        if (step > 0)
        {
            var b = plan[step-1];
            Txt.DrawCenter(dc,new Rect(x,by+34,w,28),$"{(char)('A'+b.Id)}   {b.L}x{b.W}x{b.H} cm    X {b.X}   Y {b.Y}   Z {b.Z}",p.Ink2,12,Txt.Mono);
        }
        string axles = T("Simulasi sumbu F / R","Axle simulation F / R");
        Txt.DrawCenter(dc,new Rect(x,by+68,w,28),$"{axles}    {front:F0} / {rear:F0} kg",p.Gold,13,Txt.Bold);
        dc.FillRoundRect(new Rect(panel,y,226,bottom-y),10,p.Panel);
        int sx = panel+12;
        Txt.Draw(dc,sx,y+12,T("DAFTAR BOKS","BOX LIST"),p.Ink,13,Txt.Bold);
        int[] colors = { p.Accent, p.Cyan, p.Gold };
        for (int i = 0; i < 3; i++)
        {
            int id = i;
            int top = y+40+i*38;
            var c = cargo[i];
            Button(sx,top,202,$"{(char)('A'+i)}    {c.L}x{c.W}x{c.H}    {plan.Count(b => b.Id == id)}/{c.Count}",
                   () => { selected = id; field = -1; },selected == i);
            dc.FillRect(new Rect(sx+4,top+5,4,20),colors[i]);
        }
        var item = cargo[selected];
        int[] values = { item.L,item.W,item.H,item.Kg,item.Count };
        string[] fields = { T("Panjang","Length"),T("Lebar","Width"),T("Tinggi","Height"),"kg",T("Jumlah","Count") };
        for (int i = 0; i < 5; i++)
        {
            int id = i;
            int a = sx+(i%3)*69, top = y+162+(i/3)*56;
            Txt.Draw(dc,a,top,fields[i],p.Ink2,11,Txt.Reg);
            Button(a,top+17,63,i == field ? input+"_" : values[i].ToString(),() => { field = id; input = ""; },field == i);
        }
        Button(sx+138,y+235,63,"OK",Apply,true);
        string hint = field < 0 ? T("Klik nilai untuk mengubah","Select a value to edit") :
            (field == 4 ? "0 - 60" : field == 3 ? "1 - 25000 kg" : "1 - 1500 cm") + "  /  Enter";
        Txt.Draw(dc,sx,y+279,hint,p.Ink2,12,Txt.Reg);
        int missed = total-plan.Count;
        Txt.Draw(dc,sx,y+310,T("Tidak termuat  ","Unpacked  ")+missed,missed > 0 ? p.Gold : p.Accent,14,Txt.Bold);
        Txt.Draw(dc,sx,bottom-35,T("Simulasi edukasi","Educational simulation"),p.Ink3,12,Txt.Reg);
    }
}
