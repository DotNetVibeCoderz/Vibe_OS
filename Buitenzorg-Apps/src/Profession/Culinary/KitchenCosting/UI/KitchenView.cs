using KitchenCosting.Core;
using static KitchenCosting.Core.I18n;

namespace KitchenCosting.UI;

public sealed partial class DeskView
{
    Kitchen db = null!;
    int portions = 4, offset;

    void Init(string? dir)
    {
        db = new Kitchen(dir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/KITCHENCOSTING" :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Buitenzorg","KitchenCosting")));
    }

    string[] Tabs() => new[] { T("Resep","Recipe"),T("Stok","Stock"),"KDS  "+db.Queue.Count };

    void Draw(int x,int y,int w,int h)
    {
        void Label(int a,int b,string s) => Txt.Draw(dc,a,b,s,P.Ink2,12,Txt.Bold);
        if (tab == 2)
        {
            Txt.Draw(dc,x,y+4,T("ANTREAN DAPUR","KITCHEN QUEUE"),P.Accent,16,Txt.Bold);
            Button(x+w-100,y,46,"<",() => offset = Math.Max(0,offset-1));
            Button(x+w-50,y,46,">",() => offset = Math.Min(Math.Max(db.Queue.Count-1,0),offset+1));
            if (db.Queue.Count == 0) Label(x,y+70,T("Belum ada pesanan. Buka Resep untuk membuat tiket.","No orders yet. Open Recipe to create a ticket."));
            string[] stages = { T("Menunggu","Waiting"),T("Dimasak","Cooking"),T("Siap","Ready") };
            string[] actions = { T("Masak","Start"),T("Siap","Ready"),T("Sajikan","Serve") };
            for (int i = offset; i < db.Queue.Count && (i-offset)*66+112 <= h; i++)
            {
                int id = i, top = y+54+(i-offset)*66;
                var t = db.Queue[i];
                dc.FillRoundRect(new Buitenzorg.UI.Rect(x,top,w,57),7,P.Bg);
                Txt.Draw(dc,x+12,top+14,"#"+t.Id,P.Gold,16,Txt.Bold);
                Txt.Draw(dc,x+92,top+9,$"{t.Portions} x {t.Dish}",P.Ink,14,Txt.Bold);
                Label(x+92,top+30,$"Rp {(long)t.Portions*t.Price}");
                Txt.Draw(dc,x+w-268,top+18,stages[t.Stage],P.Accent,14,Txt.Bold);
                Button(x+w-124,top+12,110,actions[t.Stage],() => { db.Advance(id); offset = Math.Min(offset,Math.Max(0,db.Queue.Count-1)); },true);
            }
            return;
        }
        Label(x,y,T("Menu","Dish"));
        Field(x,y+20,w/3,"dish",db.Name,s => db.Name = NameOf(s));
        Label(x+w/3+14,y,T("Harga per porsi (Rp)","Price per serving (IDR)"));
        Field(x+w/3+14,y+20,166,"price",db.Price,s => db.Price = Number(s,1,100000000));
        Label(x+w-234,y,T("Porsi","Portions"));
        Field(x+w-234,y+20,84,"count",portions,s => portions = Number(s,1,999));
        Button(x+w-138,y+20,138,T("Simpan","Save"),() => { db.Save(); status = T("Tersimpan","Saved"); });
        int col = w/6;
        string[] headers = { T("Bahan","Ingredient"),T("g / porsi","g / serving"),"Rp / kg",T("Perlu (g)","Need (g)"),tab == 0 ? "Rp" : T("Stok (g)","Stock (g)") };
        for (int j = 0; j < 5; j++) Label(x+(j == 0 ? 0 : j+1)*col,y+73,headers[j]);
        for (int i = 0; i < db.Items.Count; i++)
        {
            int id = i, top = y+96+i*40;
            var v = db.Items[id];
            Field(x,top,col*2-10,"n"+i,v.Name,s => db.Items[id] = db.Items[id] with { Name = NameOf(s) });
            Field(x+2*col,top,col-10,"g"+i,v.Grams,s => db.Items[id] = db.Items[id] with { Grams = Number(s,0,10000) });
            Field(x+3*col,top,col-10,"p"+i,v.PriceKg,s => db.Items[id] = db.Items[id] with { PriceKg = Number(s,0,10000000) });
            int need = portions*v.Grams;
            Txt.Draw(dc,x+4*col,top+7,need.ToString(),need > v.Stock ? P.Red : P.Accent,14,Txt.Bold);
            if (tab == 0) Label(x+5*col,top+7,$"{(long)need*v.PriceKg/1000.0:F0}");
            else Field(x+5*col,top,col-6,"s"+i,v.Stock,s => db.Items[id] = db.Items[id] with { Stock = Number(s,0,100000000) });
        }
        int by = y+h-75;
        Txt.Draw(dc,x,by,T("HPP/porsi  ","Cost/serving  ")+db.UnitCost+"   /   "+T("Total bahan  ","Total cost  ")+(long)db.UnitCost*portions,P.Ink,15,Txt.Bold);
        Txt.Draw(dc,x,by+36,$"Food cost {db.FoodCost:F1}%    /    Margin {100-db.FoodCost:F1}%",P.Gold,14,Txt.Bold);
        Label(x+w-193,by,T("Kapasitas  ","Capacity  ")+db.Capacity);
        Button(x+w-193,by+30,190,T("Pesan & kurangi stok","Order & deduct stock"),() =>
        {
            if (db.Order(portions)) { tab = 2; offset = Math.Max(0,db.Queue.Count-4); }
            else status = T("Stok kurang atau antrean penuh","Short stock or queue full");
        },true);
    }
}
