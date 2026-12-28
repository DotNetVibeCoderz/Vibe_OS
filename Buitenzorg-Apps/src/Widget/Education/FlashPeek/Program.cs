using DesktopTiles;

sealed class FlashPeek : Tile
{
    protected override string Title => "FlashPeek";
    static int Main(string[] args) => new FlashPeek().Run(args);
    readonly (string Id,string En,string A,string B)[] deck =
    {
        ("7 x 8","7 x 8","56","56"),
        ("Ibu kota Jepang","Capital of Japan","Tokyo","Tokyo"),
        ("Simbol emas","Gold symbol","Au","Au"),
        ("Akar kuadrat 144","Square root of 144","12","12"),
        ("Planet merah","The red planet","Mars","Mars"),
        ("9 x 12","9 x 12","108","108"),
        ("Satuan gaya SI","SI force unit","Newton","Newton"),
        ("Lawan utara","Opposite of north","Selatan","South"),
        ("2 pangkat 10","2 to the power 10","1024","1024"),
        ("Rumus air","Formula for water","H2O","H2O"),
        ("Bulan keempat","Fourth month","April","April"),
        ("15% dari 200","15% of 200","30","30")
    };
    int index, correct;
    bool shown;
    void Grade(bool known)
    {
        if (!shown || index == deck.Length) return;
        if (known) correct++;
        index++;
        shown = false;
    }
    protected override void Draw()
    {
        if (index == deck.Length)
        {
            Text(11,68,T("Selesai","Finished"),P.Accent,20,true);
            Text(11,112,$"{correct} / {index}",P.Ink,20,true);
            Button(10,208,194,T("Ulang","Restart"),() => index = correct = 0,true);
            return;
        }
        var c = deck[index];
        Text(11,46,$"{index+1:D2} / {deck.Length}     "+T("Ingat ","Known ")+correct,P.Ink2);
        Text(11,84,T(c.Id,c.En),P.Ink,16,true);
        Text(11,131,shown ? T(c.A,c.B) : "?",P.Accent,23,true);
        if (!shown) Button(10,207,194,T("Lihat jawaban","Reveal answer"),() => shown = true,true);
        else
        {
            Button(10,207,89,T("Belum","Missed"),() => Grade(false));
            Button(104,207,100,T("Ingat","Known"),() => Grade(true),true);
        }
    }
    protected override void Verify()
    {
        Grade(true); Check(index == 0,"hidden");
        shown = true; Grade(true); Check(index == 1 && correct == 1,"known");
        shown = true; Grade(false); Check(index == 2 && correct == 1,"missed");
        while (index < deck.Length) { shown = true; Grade(false); }
        shown = true; Grade(true); Check(index == deck.Length && correct == 1,"end");
    }
}
