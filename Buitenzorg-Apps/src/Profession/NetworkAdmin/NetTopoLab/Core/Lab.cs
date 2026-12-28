using System.Net;

namespace NetTopoLab.Core;

public record Subnet(string Network,string End,int Prefix,int Bits)
{
    public static Subnet Parse(string text)
    {
        var parts = text.Split('/');
        if (parts.Length != 2 || !int.TryParse(parts[1],out int prefix) || prefix < 0 ||
            !IPAddress.TryParse(parts[0],out var ip) || parts[0].Contains('%')) throw new FormatException();
        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 4 && (parts[0].Split('.').Length != 4 || ip.ToString() != parts[0])) throw new FormatException();
        if (prefix > bytes.Length*8) throw new FormatException();
        byte[] high = new byte[bytes.Length];
        for (int i = 0; i < bytes.Length; i++)
        {
            int host = 255 >> Math.Clamp(prefix-i*8,0,8);
            high[i] = (byte)(bytes[i] | host);
            bytes[i] = (byte)(bytes[i] & ~host);
        }
        return new Subnet(new IPAddress(bytes).ToString(),new IPAddress(high).ToString(),prefix,bytes.Length*8);
    }

    public Subnet[] Allocate(int[] demand)
    {
        var result = new Subnet[demand.Length];
        var cursor = IPAddress.Parse(Network).GetAddressBytes();
        long available = 1L << Math.Min(60,Bits-Prefix);
        foreach (int i in Enumerable.Range(0,demand.Length).OrderByDescending(i => demand[i]))
        {
            if (demand[i] < 1 || demand[i] > 1000000) throw new FormatException();
            int exponent = 0;
            while ((1L << exponent) < demand[i]+(Bits == 32 ? 2 : 0)) exponent++;
            available -= 1L << exponent;
            if (available < 0) throw new FormatException();
            result[i] = Parse(new IPAddress(cursor)+"/"+(Bits-exponent));
            cursor = IPAddress.Parse(result[i].End).GetAddressBytes();
            for (int k = cursor.Length-1; k >= 0; k--)
            {
                if (cursor[k] < 255) { cursor[k]++; break; }
                cursor[k] = 0;
            }
        }
        return result;
    }
}

public sealed class Lab
{
    public string Cidr = "192.0.2.0/24";
    public int[] Demand = { 62,28,12 };
    public int[] Vlan = { 10,20,30 };
    public bool[] Link = { true,true,true };
    public bool Router = true, Isolate = true;
    public int From, To = 1;

    public bool Route(int from,int to) => Link[from] && Link[to] &&
        (from == to || (Router && (!Isolate || from != 2 && to != 2)));

    public void Configure(string cidr,int index = -1,int count = 0)
    {
        var next = (int[])Demand.Clone();
        if (index >= 0) next[index] = count;
        Subnet.Parse(cidr);
        Cidr = cidr;
        Demand = next;
    }
}
