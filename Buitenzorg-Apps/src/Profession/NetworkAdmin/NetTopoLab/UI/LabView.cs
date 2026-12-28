using NetTopoLab.Core;
using static NetTopoLab.Core.I18n;
using Buitenzorg.UI;

namespace NetTopoLab.UI;

public sealed partial class DeskView
{
    readonly Lab lab = new();
    void Init(string? dir) { }
    string[] Tabs() => new[] { "CIDR",T("Topologi","Topology"),T("Rute","Routes") };

    void Draw(int x,int y,int w,int h)
    {
        var root = Subnet.Parse(lab.Cidr);
        Subnet[] ranges;
        try { ranges = root.Allocate(lab.Demand); }
        catch (FormatException) { ranges = Array.Empty<Subnet>(); }
        string[] zones = { T("Kantor","Office"),T("Studio","Studio"),T("Tamu","Guest") };
        void Label(int a,int b,string s) => Txt.Draw(dc,a,b,s,P.Ink2,12,Txt.Bold);
        Txt.Draw(dc,x,y+6,T("LAB LURING","OFFLINE LAB"),P.Gold,13,Txt.Bold);
        Button(x+w-192,y,90,"IPv4",() => { lab.Demand = new[] { 62,28,12 }; lab.Configure("192.0.2.0/24"); },root.Bits == 32);
        Button(x+w-96,y,90,"IPv6",() => { lab.Demand = new[] { 62,28,12 }; lab.Configure("2001:db8::/48"); },root.Bits == 128);
        if (tab == 0)
        {
            Field(x,y+45,w-8,"cidr",lab.Cidr,s => lab.Configure(s.Trim()));
            Label(x,y+92,T("Awal","First")+"    "+root.Network+"   /"+root.Prefix);
            Label(x,y+117,T("Akhir","Last")+"    "+root.End);
            Label(x,y+160,T("Zona","Zone"));
            Label(x+120,y+160,T("Host","Hosts"));
            Label(x+232,y+160,"VLSM");
            for (int i = 0; i < 3; i++)
            {
                int id = i, b = y+185+i*46;
                Label(x,b+7,zones[i]);
                Field(x+120,b,92,"count"+i,lab.Demand[i],s => lab.Configure(lab.Cidr,id,Number(s,1,1000000)));
                Txt.Draw(dc,x+232,b+6,ranges.Length == 0 ? T("Ruang kurang","No space") : ranges[i].Network+"/"+ranges[i].Prefix,P.Accent,14,Txt.Mono);
            }
            return;
        }

        if (tab == 1)
        {
            int mid = x+w/2;
            for (int i = 0; i < 3; i++)
            {
                int id = i, a = x+i*(w/3)+10, width = w/3-20;
                int color = lab.Link[i] && lab.Router ? P.Accent : P.Red;
                dc.Line(mid,y+108,a+width/2,y+169,color);
                dc.FillRoundRect(new Rect(a,y+169,width,140),9,P.Surface);
                Txt.DrawCenter(dc,new Rect(a,y+173,width,32),zones[i],P.Ink,14,Txt.Bold);
                Label(a+12,y+220,"VLAN");
                Field(a+70,y+212,width-84,"vlan"+i,lab.Vlan[i],s =>
                {
                    int number = Number(s,1,4094);
                    if (lab.Vlan.Where((_,k) => k != id).Contains(number)) throw new FormatException();
                    lab.Vlan[id] = number;
                });
                Button(a+12,y+259,width-24,lab.Link[i] ? "UP" : "DOWN",() => lab.Link[id] = !lab.Link[id],lab.Link[i]);
            }
            Button(mid-104,y+68,208,lab.Router ? "ROUTER   ON" : "ROUTER   OFF",() => lab.Router = !lab.Router,lab.Router,40);
            Button(x,y+70,198,T("Isolasi tamu","Guest isolation")+(lab.Isolate ? "  ON" : "  OFF"),() => lab.Isolate = !lab.Isolate,lab.Isolate);
            return;
        }
        Label(x,y+55,T("Sumber","Source"));
        Label(x,y+96,T("Tujuan","Destination"));
        for (int i = 0; i < 3; i++)
        {
            int id = i;
            Button(x+120+i*148,y+47,140,zones[i],() => lab.From = id,lab.From == i);
            Button(x+120+i*148,y+88,140,zones[i],() => lab.To = id,lab.To == i);
        }
        bool ok = ranges.Length != 0 && lab.Route(lab.From,lab.To);
        Txt.Draw(dc,x,y+140,ok ? T("Simulasi: terhubung","Simulation: connected") : T("Simulasi: terputus","Simulation: blocked"),ok ? P.Accent : P.Gold,16,Txt.Bold);
        for (int i = 0; i < 3; i++)
        {
            int top = y+184+i*44;
            Label(x,top,"VLAN "+lab.Vlan[i]);
            Txt.Draw(dc,x+105,top,ranges.Length == 0 ? T("Ruang kurang","No space") : ranges[i].Network+"/"+ranges[i].Prefix,P.Ink,12,Txt.Mono);
            Txt.DrawRight(dc,x+w-10,top,ranges.Length == 0 ? "-" : !lab.Link[i] ? "DOWN" : lab.Route(lab.From,i) ? lab.From == i ? "LOCAL" : "ROUTER" : "BLOCK",P.Accent,12,Txt.Bold);
        }
    }
}
