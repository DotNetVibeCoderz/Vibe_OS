using PerkaraDesk.Core;
using static PerkaraDesk.Core.I18n;

namespace PerkaraDesk.UI;

public sealed partial class DeskView
{
    Registry book = null!;
    int index, page;
    Matter draft = null!;
    string title = "Lampiran 1", source = "/disk/DOKUMEN/BUKTI.PDF";
    readonly string[] terms = { "Pihak A","Pihak B","laporan proyek","2027-01-31" };

    string[] Tabs() => new[] { T("Perkara","Cases"),T("Bukti","Evidence"),T("Draf","Draft") };

    void Init(string? dir)
    {
        book = new Registry(dir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/PERKARADESK" :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Buitenzorg","PerkaraDesk")));
        SelectCase(0);
    }

    void SelectCase(int i)
    {
        index = i;
        page = 0;
        draft = index < book.Cases.Count ? book.Cases[index] :
            new Matter("DEMO-"+(index+1),"Contoh "+(index+1),DateTime.Today.AddDays(3).ToString("yyyy-MM-dd"),"-","-");
    }

    void Export()
    {
        Matter.Parse(terms[3]);
        for (int i = 1; i <= 999; i++)
        {
            string file = $"D{i:D3}.TXT";
            string path = Path.Combine(book.DirectoryPath,file);
            if (File.Exists(path)) continue;
            File.WriteAllLines(path,Registry.Clauses(terms[0],terms[1],terms[2],terms[3]));
            status = T("Disimpan di ","Saved to ")+path;
            return;
        }
        status = T("Folder penuh","Folder full");
    }

    void Draw(int x,int y,int w,int h)
    {
        void Label(int a,int b,string s) => Txt.Draw(dc,a,b,s,P.Ink2,12,Txt.Bold);
        if (tab == 2)
        {
            string[] labels = { T("Pihak pertama","First party"),T("Pihak kedua","Second party"),
                T("Hasil pekerjaan","Deliverable"),T("Tanggal serah terima","Delivery date") };
            for (int i = 0; i < 4; i++)
            {
                int id = i;
                Label(x,y+i*64,labels[i]);
                Field(x,y+i*64+20,208,"t"+i,terms[i],s => terms[id] = NameOf(s));
            }
            Button(x,y+264,208,T("Ekspor draf TXT","Export TXT draft"),Export,true);
            int top = y;
            foreach (string line in Registry.Clauses(terms[0],terms[1],terms[2],terms[3]))
            {
                bool header = char.IsDigit(line[0]) || line.StartsWith("DRAF");
                int length = (w-242)/8;
                for (int j = 0; j < line.Length; j += length)
                {
                    Txt.Draw(dc,x+232,top,line.Substring(j,Math.Min(length,line.Length-j)),
                        header ? P.Accent : P.Ink,13,header ? Txt.Bold : Txt.Reg);
                    top += 21;
                }
                top += 10;
            }
            return;
        }

        Button(x,y,44,"<",() => SelectCase(Math.Max(0,index-1)));
        Button(x+51,y,44,">",() => SelectCase(Math.Max(0,Math.Min(index+1,book.Cases.Count-1))));
        Button(x+102,y,105,T("+ Perkara","+ Case"),() => { SelectCase(book.Cases.Count); tab = 0; });
        bool saved = index < book.Cases.Count && draft == book.Cases[index];
        Txt.Draw(dc,x+226,y+6,saved ? $"{index+1}/{book.Cases.Count}   {draft.Number}" : T("Belum disimpan","Not saved"),P.Gold,13,Txt.Bold);
        if (tab == 1)
        {
            if (!saved) { Label(x,y+60,T("Simpan perkara sebelum menambah bukti.","Save the case before adding evidence.")); return; }
            Label(x,y+55,T("Nama dokumen","Document label"));
            Label(x+214,y+55,T("Sumber PDF, JPG, PNG, TXT (maks. 4 MiB)","Source PDF, JPG, PNG, TXT (max 4 MiB)"));
            Field(x,y+76,201,"label",title,s => title = NameOf(s));
            Field(x+214,y+76,w-352,"path",source,s => source = s.Trim());
            Button(x+w-128,y+76,128,T("Salin bukti","Copy file"),() =>
            {
                try { book.Attach(index,title,source); page = 0; status = T("Bukti disalin","File copied"); }
                catch (Exception) { status = T("Gagal menyalin. Periksa sumber.","Copy failed. Check source."); }
            },true);
            var files = book.Files.Where(e => e.CaseId == index+1).Reverse().ToArray();
            Label(x,y+139,T("Salinan lokal","Local copies")+"  /  "+files.Length);
            Button(x+w-100,y+130,45,"<",() => page = Math.Max(0,page-1));
            Button(x+w-50,y+130,45,">",() => page = Math.Max(0,Math.Min(files.Length-1,page+1)));
            int top = y+178;
            foreach (var f in files.Skip(page))
            {
                if (top > y+h-52) break;
                Txt.Draw(dc,x,top,f.Title,P.Ink,14,Txt.Bold);
                Label(x+w/2,top,f.FileName);
                Txt.DrawRight(dc,x+w,top,f.Bytes+" B",P.Accent,13,Txt.Mono);
                top += 35;
            }
            Label(x,y+h-22,book.DirectoryPath);
            return;
        }
        Button(x+w-122,y,122,T("Simpan","Save"),() => { book.Save(index,draft); status = T("Tersimpan","Saved"); },true);
        Label(x,y+52,T("Nomor perkara","Case number"));
        Label(x+w/2,y+52,T("Keterangan","Description"));
        Field(x,y+73,w/2-12,"id",draft.Number,s => draft = draft with { Number = s.Trim() });
        Field(x+w/2,y+73,w/2,"subject",draft.Subject,s => draft = draft with { Subject = s.Trim() });
        string[] events = { T("Sidang","Hearing"),T("Banding","Appeal"),T("Kasasi","Cassation") };
        for (int i = 0; i < 3; i++)
        {
            int id = i, top = y+135+i*48;
            string date = draft.Dates[i];
            Label(x,top+7,events[i]);
            Field(x+145,top,165,"d"+i,date,s =>
            {
                if (s != "-") Matter.Parse(s);
                draft = id == 0 ? draft with { Hearing = s } : id == 1 ? draft with { Appeal = s } : draft with { Review = s };
            });
            if (date == "-") continue;
            int days = Matter.Days(date,DateTime.Today);
            string label = days < 0 ? T("Terlewat","Past") : days == 0 ? T("Hari ini","Today") : days+T(" hari lagi"," days left");
            Txt.Draw(dc,x+342,top+6,label,days < 0 ? P.Red : days <= 7 ? P.Gold : P.Accent,15,Txt.Bold);
        }
        Label(x,y+292,T("Isi tanggal sendiri (YYYY-MM-DD). Gunakan - jika belum ditentukan.","Enter your own dates (YYYY-MM-DD). Use - for unset dates."));
    }
}
