using NetTopoLab.Core;

namespace NetTopoLab.UI;

public sealed partial class DeskView
{
    public static (bool Ok,string Report) RunSelfTest()
    {
        int count = 0;
        void Check(bool ok,string label)
        {
            if (!ok) throw new Exception(label);
            count++;
        }
        try
        {
            var lab = new Lab();
            var a = Subnet.Parse("192.0.2.129/25");
            Check(a.Network == "192.0.2.128" && a.End == "192.0.2.255","IPv4");
            Check(Subnet.Parse("192.0.2.1/32").End == "192.0.2.1","host");
            var b = Subnet.Parse("2001:db8::1/64");
            Check(b.Network == "2001:db8::" && b.End == "2001:db8::ffff:ffff:ffff:ffff","IPv6");
            Check(b.Allocate(lab.Demand)[0].Prefix == 122,"IPv6 blocks");
            var blocks = a.Allocate(new[] { 12,28,62 });
            Check(blocks[0].Network == "192.0.2.224" && blocks[2].Prefix == 26,"VLSM order");
            bool rejected = false;
            try { a.Allocate(new[] { 200 }); } catch (FormatException) { rejected = true; }
            Check(rejected,"capacity");
            Check(lab.Route(0,1) && !lab.Route(0,2),"guest rule");
            lab.Isolate = false;
            Check(lab.Route(0,2),"router");
            lab.Router = false;
            Check(!lab.Route(0,1) && lab.Route(0,0),"local");
            lab.Link[0] = false;
            Check(!lab.Route(0,0),"down");
            var view = new DeskView(1020,620,true,0,"test");
            view.W.UpdateLayout();
            for (int i = 0; i < 3; i++)
            {
                view.tab = i;
                view.InvalidateVisual();
                view.W.RenderFrame();
                Check(view.buttons.Count > 5,"layout "+i);
            }
            return (true,$"NetTopoLab: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false,ex.ToString()); }
    }
}
