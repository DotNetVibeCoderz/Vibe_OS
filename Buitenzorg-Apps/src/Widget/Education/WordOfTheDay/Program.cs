using DesktopTiles;

sealed class WordOfTheDay : Tile
{
    protected override string Title => "WordOfTheDay";
    static int Main(string[] args) => new WordOfTheDay().Run(args);
    record Entry(string Id,string En,string Meaning,string Definition,string Example,string Usage);
    readonly Entry[] words =
    {
        new("cermat","meticulous","teliti saat bekerja","very careful about details","Ia cermat menulis angka.","She keeps meticulous notes."),
        new("andal","reliable","dapat dipercaya","able to be trusted","Tim kami sangat andal.","We need reliable data."),
        new("lugas","direct","jelas dan terus terang","plain and to the point","Jawabannya singkat dan lugas.","He gave a direct answer."),
        new("dugaan","hypothesis","perkiraan sementara","an idea to be tested","Ujilah dugaan itu.","Test your hypothesis."),
        new("ringkas","concise","singkat dan padat","brief but clear","Buat laporan ringkas.","Write a concise report."),
        new("kendala","constraint","hal yang membatasi","a limit or restriction","Waktu menjadi kendala.","Time was a constraint."),
        new("selaras","consistent","sesuai satu sama lain","in agreement","Dua hasil itu selaras.","The results are consistent."),
        new("menilai","assess","menentukan mutu","to evaluate quality","Guru menilai esai.","We assess each essay."),
        new("bukti","evidence","hal yang mendukung","support for a claim","Tunjukkan buktinya.","Give clear evidence."),
        new("tangguh","resilient","kuat menghadapi masalah","able to recover quickly","Ia pelari yang tangguh.","The team is resilient."),
        new("beragam","diverse","terdiri dari banyak jenis","of many different kinds","Bahasa kita beragam.","Our skills are diverse."),
        new("peralihan","transition","perubahan tahap","a change of stage","Masa peralihan dimulai.","The transition began.")
    };
    DateTime day = DateTime.Today;
    int shift;
    int Index => (day.DayOfYear-1+shift)%words.Length;
    protected override bool Tick()
    {
        if (DateTime.Today == day) return false;
        day = DateTime.Today; shift = 0; return true;
    }
    protected override void Draw()
    {
        var w = words[Index];
        Text(11,45,day.ToString("dd MMM")+"   /   "+(Index+1)+" of "+words.Length,P.Ink2,11);
        Text(10,70,T(w.Id,w.En),P.Ink,21,true);
        Text(11,103,T(w.En,w.Id),P.Accent,14,true);
        Text(11,138,T(w.Meaning,w.Definition),P.Ink2,12);
        Text(11,168,T(w.Example,w.Usage),P.Gold,11);
        Button(9,212,90,T("Hari ini","Today"),() => shift = 0);
        Button(104,212,102,T("Ganti","Next"),() => shift = (shift+1)%words.Length,true);
    }
    protected override void Verify()
    {
        int start = Index;
        shift++; Check(Index != start,"next");
        shift = words.Length; Check(Index == start,"wrap");
        Check(words.All(w => w.Example.Length > 0 && w.Usage.Length > 0),"examples");
    }
}
