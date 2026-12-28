using DesktopTiles;

sealed class FormulaCard : Tile
{
    protected override string Title => "FormulaCard";
    static int Main(string[] args) => new FormulaCard().Run(args);
    readonly (string Id,string En,string Formula,string Unit)[] cards =
    {
        ("Luas lingkaran","Circle area","A = pi r^2","r = radius"),
        ("Pitagoras","Pythagoras","a^2 + b^2 = c^2","c = hypotenuse"),
        ("Energi kinetik","Kinetic energy","E = m v^2 / 2","J = kg m^2/s^2"),
        ("Hukum Ohm","Ohm's law","V = I R","V = A x ohm"),
        ("Konsentrasi molar","Molarity","c = n / V","mol/L"),
        ("Gas ideal","Ideal gas","PV = nRT","T (K)"),
        ("Pencarian biner","Binary search","O(log n)","sorted array"),
        ("Pencarian linear","Linear search","O(n)","worst case")
    };
    int index, seconds;
    bool pinned;
    void Move(int n) { if (!pinned) index = (index+n)%cards.Length; seconds = 0; }
    void Pin()
    {
        pinned = !pinned;
        Store("PIN.TXT",pinned ? index.ToString() : "-1");
    }
    protected override void Load(string[] args)
    {
        if (int.TryParse(Read("PIN.TXT").FirstOrDefault(),out int n) && n >= 0 && n < cards.Length)
        { pinned = true; index = n; }
    }
    protected override bool Tick()
    {
        if (pinned || ++seconds < 30) return false;
        Move(1); return true;
    }
    protected override void Draw()
    {
        var card = cards[index];
        Text(10,45,$"{index+1} / {cards.Length}    "+(pinned ? "PIN" : "AUTO 30s"),P.Gold,11,true);
        Text(10,76,T(card.Id,card.En),P.Ink,16,true);
        Text(10,112,card.Formula,P.Accent,19,true);
        Text(10,154,card.Unit,P.Ink2,13);
        Button(8,208,58,pinned ? T("Lepas","Unpin") : "Pin",Pin,pinned);
        Button(70,208,77,T("Acak","Shuffle"),() => Move(Random.Shared.Next(1,cards.Length)));
        Button(151,208,56,">",() => Move(1));
    }
    protected override void Verify()
    {
        Move(cards.Length); Check(index == 0,"wrap");
        Move(2); Pin(); Move(1); Check(index == 2,"pin");
        index = 0; Load(Array.Empty<string>()); Check(index == 2,"persist");
        Pin(); seconds = 29; Check(Tick() && index == 3,"rotation");
    }
}
