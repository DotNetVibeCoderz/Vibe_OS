using DesktopTiles;

sealed class StickyNotes : Tile
{
    protected override string Title => "StickyNotes";
    static int Main(string[] args) => new StickyNotes().Run(args);
    readonly List<string> items = new();
    int page;
    bool pastel;
    protected override void Load(string[] args)
    {
        var saved = Read("NOTES.TXT");
        if (saved.Length > 0) { pastel = saved[0] == "1"; items.AddRange(saved.Skip(1)); }
    }
    void Save() => Store("NOTES.TXT",new[] { pastel ? "1" : "0" }.Concat(items).ToArray());
    void Add(string text)
    {
        if (items.Count >= 60 || text.Length > 24) throw new FormatException();
        items.Add("0"+text);
        page = (items.Count-1)/5;
        Save();
    }
    void Mark(int i)
    {
        items[i] = (items[i][0] == '0' ? "1" : "0")+items[i][1..];
        Save();
    }
    protected override void Draw()
    {
        int bg = pastel ? 0xffe6b7 : P.Surface, ink = pastel ? 0x302414 : P.Ink;
        D.FillRoundRect(new Buitenzorg.UI.Rect(8,40,200,154),9,bg);
        if (items.Count == 0) Text(20,96,T("Tambah catatan","Add a note"),ink,14,true);
        for (int i = page*5; i < Math.Min(page*5+5,items.Count); i++)
        {
            int id = i, y = 44+i%5*29;
            bool done = items[i][0] == '1';
            Button(12,y,26,done ? "x" : "o",() => Mark(id),done);
            Text(44,y+4,items[i][1..],ink,11);
        }
        Button(8,201,28,"<",() => page = Math.Max(0,page-1));
        Button(40,201,28,">",() => page = Math.Min(Math.Max(0,(items.Count-1)/5),page+1));
        Button(72,201,38,T("Warna","Tint"),() => { pastel = !pastel; Save(); });
        Button(114,201,46,T("Bersih","Clear"),() => { items.RemoveAll(s => s[0] == '1'); page = 0; Save(); });
        Button(164,201,42,"+",() => Edit(T("Catatan (24 karakter)","Note (24 characters)"),Add),true);
        if (Message == "") Text(9,238,T("Bersih = hapus centang","Clear removes checked"),P.Ink2,11);
    }
    protected override void Verify()
    {
        Add("Test"); Mark(0);
        Check(Read("NOTES.TXT")[1] == "1Test","checked");
        Mark(0); Check(items[0] == "0Test","unchecked");
        for (int i = 0; i < 5; i++) Add("Item "+i);
        Check(page == 1,"paging");
    }
}
