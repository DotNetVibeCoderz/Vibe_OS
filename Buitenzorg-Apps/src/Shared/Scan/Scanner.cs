using Assist;
using Buitenzorg.UI;
using Buitenzorg.App;
using Buitenzorg.Maps;

namespace Scan;

internal abstract class Scanner : Desk
{
    protected abstract string[] Example { get; }
    protected virtual string? SamplePhoto => null;
    protected abstract void Parse(string[] lines);
    protected abstract void Form();
    protected abstract void Tests();
    protected virtual void LoadStore() { }
    protected virtual void Footer() { }
    protected string Raw = "";
    Bitmap image = null!, preview = null!;
    int[]? photoRgb;
    int photoW, photoH;
    bool demo, showOcrMask;

    protected override void Init()
    {
        LoadStore();
        LoadSamplePhoto();
        SetImage(ScanImage.Example(Example),true);
        Transcribe(ScanImage.Read(image));
    }

    void LoadSamplePhoto()
    {
        if (string.IsNullOrEmpty(SamplePhoto)) return;
        photoW = 356; photoH = 216;
        photoRgb = MapBackdrop.LoadRgb(GetType().Assembly, SamplePhoto, photoW, photoH);
    }

    void SetImage(Bitmap bitmap,bool sample)
    {
        double ratio = Math.Min(365.0/bitmap.Width,217.0/bitmap.Height);
        preview = bitmap.Scale(Math.Max(1,(int)(bitmap.Width*ratio)),Math.Max(1,(int)(bitmap.Height*ratio)));
        image = bitmap;
        Raw = "";
        demo = sample;
        if (!sample) showOcrMask = true;
        Parse(Array.Empty<string>());
    }
    void Transcribe(string text)
    {
        if (text.Trim().Length == 0 || text.Length > 4000) throw new FormatException();
        var lines = text.Replace("\r","").Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        Parse(lines);
        Raw = text;
        Notice = T("Cek setiap kolom sebelum menyimpan.","Review each field before saving.");
    }
    protected static string Quote(string value)
    {
        string v = value.Trim();
        if (v.Length > 0 && "=+-@".Contains(v[0])) v = "'"+v;
        return "\""+v.Replace("\"","\"\"")+"\"";
    }
    protected void Export(string extension,string data)
    {
        string path = "/disk/DOCS/SCN"+Guid.NewGuid().ToString("N")[..5]+"."+extension;
        if (Files.Size(path) >= 0 || !Files.WriteAllText(path,data)) throw new IOException();
        ReadAll(extension,data);
        Notice = path;
    }
    protected void Field(int row,string caption,string value,Action<string> apply,int length = 100)
    {
        int y = 100+row*49;
        Button(463,y,118,caption,() => Edit(caption,value,s =>
        {
            if (s.Any(char.IsControl)) throw new FormatException();
            apply(s);
        },false,length));
        Lines(596,y+8,value == "" ? "--" : value,34,1,P.Ink);
    }
    protected override void Draw()
    {
        Block(20,78,405,450,P.Panel);
        Block(440,78,460,450,P.Panel);
        Button(40,96,113,T("Foto","Photo"),() => Edit("/disk/DOCS/...","",s => SetImage(ScanImage.Open(s),false)));
        Button(161,96,113,T("Kamera","Camera"),() => SetImage(ScanImage.Capture(),false));
        Button(282,96,120,T("Teks","Text"),() => Edit("OCR",Raw,Transcribe,false,4000));
        Block(38,144,369,225,P.Surface);
        bool showingRealPhoto = demo && photoRgb != null && !showOcrMask;
        if (showingRealPhoto)
        {
            int px = 222 - photoW / 2, py = 256 - photoH / 2;
            D.Blit(px, py, photoW, photoH, photoRgb!);
            // Subtle emerald CV corner scan reticle over realistic sample
            int c = 18, pad = 8, rx = px + pad, ry = py + pad, rw = photoW - pad * 2, rh = photoH - pad * 2;
            int ret = 0x10B981;
            D.FillRect(new Rect(rx, ry, c, 3), ret); D.FillRect(new Rect(rx, ry, 3, c), ret);
            D.FillRect(new Rect(rx + rw - c, ry, c, 3), ret); D.FillRect(new Rect(rx + rw - 3, ry, 3, c), ret);
            D.FillRect(new Rect(rx, ry + rh - 3, c, 3), ret); D.FillRect(new Rect(rx, ry + rh - c, 3, c), ret);
            D.FillRect(new Rect(rx + rw - c, ry + rh - 3, c, 3), ret); D.FillRect(new Rect(rx + rw - 3, ry + rh - c, 3, c), ret);
            D.BlendRoundRect(new Rect(px + 10, py + photoH - 26, 152, 20), 6, 0x051412, 205);
            Text(px + 17, py + photoH - 23, T("SAMPEL FOTO HD · CV", "HD PHOTO SAMPLE · CV"), 0x34D399, 11, true);
        }
        else
        {
            D.Blit(222-preview.Width/2,256-preview.Height/2,preview.Width,preview.Height,preview.Pixels);
        }
        Button(40,387,108,"OCR",() => Transcribe(ScanImage.Read(image)),true);
        if (demo && photoRgb != null)
            Button(154,387,104,showOcrMask ? T("Foto HD","HD Photo") : T("Lapisan OCR","OCR Layer"),() => showOcrMask = !showOcrMask);
        int aiX = (demo && photoRgb != null) ? 264 : 183;
        int aiW = (demo && photoRgb != null) ? 142 : 219;
        Button(aiX,387,aiW,AI.Local ? T("Lihat teks","View text") : T("Kirim ke AI","Send to AI"),() =>
        {
            if (AI.Local) ReadAll("OCR",Raw);
            else Transcribe(ScanImage.Remote(AI,image));
        });
        Text(40,440,demo ? T("GAMBAR CONTOH REALISTIS","REALISTIC SAMPLE PHOTO") : $"{image.Width} x {image.Height}",P.Accent,12,true);
        Lines(40,466,T("OCR lokal mengekstrak teks & menyinkronkan kolom otomatis. Periksa sebelum ekspor.",
            "Local OCR extracts text and syncs fields automatically. Review before exporting."),47,2,P.Ink2,13);
        Form();
        Footer();
    }
    protected override void Verify()
    {
        if (!string.IsNullOrEmpty(SamplePhoto)) Check(photoRgb != null && photoRgb.Length == photoW * photoH,"sample photo");
        var text = ScanImage.Read(image);
        Check(text == string.Join("\n",Example),"read sample");
        Transcribe(text);
        Check(ScanImage.Read(Bitmap.Create(40,20,(x,y) => 0xFFFFFF)) == "","empty");
        Check(Quote("=1").StartsWith("\"'"),"csv");
        Check(MImage.ImageEncoder.EncodePng(image.Pixels,image.Width,image.Height)[0] == 137,"png");
        Tests();
    }
}
