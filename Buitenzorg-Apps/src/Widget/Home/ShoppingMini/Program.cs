using DesktopTiles;

sealed class ShoppingMini : Tile
{
    protected override string Title => "ShoppingMini";
    static int Main(string[] args) => new ShoppingMini().Run(args);
    record Item(string Name,int Price,bool Done);
    readonly List<Item> cart = new();
    int page;
    long Total => cart.Sum(i => (long)i.Price);
    long Left => cart.Where(i => !i.Done).Sum(i => (long)i.Price);

    static Item Parse(string text)
    {
        int split = text.LastIndexOf(' ');
        if (split < 1 || split > 11 || !int.TryParse(text[(split+1)..],out int price) || price is < 0 or > 99999999)
            throw new FormatException();
        return new(text[..split].Trim(),price,false);
    }
    void Save() => Store("LIST.TXT",cart.Select(i => (i.Done ? "1" : "0")+i.Name+" "+i.Price).ToArray());
    protected override void Load(string[] args)
    {
        foreach (var line in Read("LIST.TXT").Where(s => s.Length > 1))
            cart.Add(Parse(line[1..]) with { Done = line[0] == '1' });
    }
    void Add(string text)
    {
        if (cart.Count >= 60) throw new FormatException();
        cart.Add(Parse(text)); page = (cart.Count-1)/4; Save();
    }
    void Toggle(int i) { cart[i] = cart[i] with { Done = !cart[i].Done }; Save(); }
    protected override void Draw()
    {
        Text(9,41,"Total Rp "+Total,P.Ink,14,true);
        Text(9,62,T("Sisa Rp ","Left Rp ")+Left,P.Gold,12);
        if (cart.Count == 0) Text(12,117,T("Tekan + lalu ketik: apel 5000","Press + and type: apple 5000"),P.Ink2,11);
        for (int i = page*4; i < Math.Min(cart.Count,page*4+4); i++)
        {
            int id = i, y = 84+(i%4)*28;
            var v = cart[i];
            Button(8,y,25,v.Done ? "x" : "o",() => Toggle(id),v.Done);
            Text(37,y+5,v.Name,v.Done ? P.Ink3 : P.Ink,11);
            Txt.DrawRight(D,205,y+5,v.Price.ToString(),P.Ink2,11,Txt.Mono);
        }
        Button(8,205,30,"<",() => page = Math.Max(0,page-1));
        Button(43,205,30,">",() => page = Math.Min(Math.Max(0,(cart.Count-1)/4),page+1));
        Button(78,205,78,T("Hapus x","Clear x"),() => { cart.RemoveAll(i => i.Done); page = 0; Save(); });
        Button(161,205,44,"+",() => Edit(T("Contoh: apel 5000","Example: apple 5000"),Add),true);
    }
    protected override void Verify()
    {
        Add("Apel 7500"); Add("Es teh 2500"); Check(Total == 10000,"sum");
        Toggle(0); Check(Left == 2500,"remaining");
        cart.Clear(); Load(Array.Empty<string>()); Check(Left == 2500 && cart.Count == 2,"restore");
        bool bad = false;
        try { Add("x -1"); } catch (FormatException) { bad = true; }
        Check(bad,"negative");
    }
}
