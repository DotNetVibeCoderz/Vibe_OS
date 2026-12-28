using DesktopTiles;
using Buitenzorg.UI;
using Buitenzorg.Media;

sealed class DailyQuote : Tile
{
    protected override string Title => "DailyQuote";
    static int Main(string[] args) => new DailyQuote().Run(args);
    record Card(int Category,string Id,string En);
    readonly Card[] cards =
    {
        new(0,"Simpan satu jam untuk hal yang ingin kamu pelajari.","Save one hour for something you want to learn."),
        new(1,"Sedikit demi sedikit, lama-lama menjadi bukit.","A little at a time, a hill grows."),
        new(2,"Cahaya Matahari mencapai Bumi dalam sekitar delapan menit.","Sunlight reaches Earth in about eight minutes."),
        new(0,"Mulai dari satu baris yang bisa kamu tulis hari ini.","Start with one line you can write today."),
        new(1,"Air beriak tanda tak dalam.","Rippling water is shallow."),
        new(2,"Gurita memiliki tiga jantung.","An octopus has three hearts."),
        new(0,"Istirahat sebentar bisa memberi ruang untuk ide baru.","A short rest can make room for new ideas."),
        new(1,"Tak ada rotan, akar pun jadi.","When there is no rattan, a root will do."),
        new(2,"Suara merambat lebih cepat di air daripada di udara.","Sound travels faster in water than in air.")
    };
    DateTime day;
    int index;
    Card Current => cards[index];
    string Quote => T(Current.Id,Current.En);
    void SelectDay(DateTime date)
    {
        day = date.Date;
        index = (int)((day-new DateTime(2000,1,1)).TotalDays % cards.Length + cards.Length) % cards.Length;
    }
    protected override void Load(string[] args) => SelectDay(DateTime.Today);
    protected override bool Tick()
    {
        if (day == DateTime.Today) return false;
        SelectDay(DateTime.Today);
        return true;
    }
    void Copy()
    {
        Message = Buitenzorg.App.Clipboard.SetText(Quote) ? T("Tersalin","Copied") : T("Gagal menyalin","Copy failed");
    }
    protected override void Draw()
    {
        Text(11,46,Current.Category switch
        {
            1 => T("PERIBAHASA","PROVERB"),
            2 => T("SAINS","SCIENCE"),
            _ => T("RENUNGAN","REFLECTION")
        },P.Gold,12,true);
        D.FillRoundRect(new Rect(10,72,4,106),2,P.Accent);
        string line = "";
        int y = 77;
        foreach (var word in Quote.Split(' '))
        {
            if (line.Length+word.Length > 19)
            {
                Text(24,y,line,P.Ink,14,true);
                line = ""; y += 20;
            }
            line += word+" ";
        }
        Text(24,y,line,P.Ink,14,true);
        Button(9,202,57,T("Hari ini","Today"),() => SelectDay(DateTime.Today));
        Button(70,202,66,T("Lain","Next"),() => index = (index+1)%cards.Length);
        Button(140,202,66,T("Salin","Copy"),Copy,true);
    }
    protected override void Verify()
    {
        SelectDay(new DateTime(2026,12,31));
        int last = index;
        SelectDay(day.AddDays(1));
        Check(index == (last+1)%cards.Length,"new year");
        Check(cards.All(c => c.En.Length > 0 && c.Id.Length > 0),"languages");
        Check(cards.Select(c => c.Category).Distinct().Count() == 3,"categories");
        En = true; Check(Quote == Current.En,"english");
        En = false; Check(Quote == Current.Id,"indonesian");
    }
}
