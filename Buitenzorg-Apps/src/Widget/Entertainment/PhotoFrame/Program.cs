using DesktopTiles;
using Buitenzorg.UI;
using Buitenzorg.Media;

sealed class PhotoFrame : Tile
{
    protected override string Title => "PhotoFrame";
    static int Main(string[] args) => new PhotoFrame().Run(args);
    string[] files = Array.Empty<string>();
    Bitmap? picture;
    int index, seconds;
    bool playing = true;

    protected override void Load(string[] args)
    {
        if (args.Contains("--selftest")) return;
        int i = Array.IndexOf(args,"--folder");
        string path = i >= 0 && i+1 < args.Length ? args[i+1] : Read("PATH.TXT").FirstOrDefault() ?? "/disk/PHOTOS";
        try { OpenFolder(path); }
        catch (Exception) { Message = T("Pilih folder foto","Choose a photo folder"); }
    }
    void OpenFolder(string folder)
    {
        var entries = LocalMedia.Scan(folder,Picture.IsPictureName);
        if (entries.Length == 0) throw new IOException();
        files = entries;
        Show(0);
        Store("PATH.TXT",folder);
    }
    void Show(int n)
    {
        seconds = 0;
        if (files.Length == 0) return;
        index = n%files.Length;
        picture = LocalMedia.Open(files[index],196,133);
    }
    protected override bool Tick()
    {
        if (!playing || files.Length < 2 || ++seconds < 10) return false;
        try { Show(index+1); } catch (Exception) { picture = null; }
        return true;
    }
    protected override void Draw()
    {
        D.FillRoundRect(new Rect(8,38,200,137),6,P.Surface);
        if (picture == null) Text(18,99,files.Length == 0 ? T("Pilih folder di /disk","Pick a folder on /disk") :
            T("Gambar tidak terbaca","Image unavailable"),P.Ink2);
        else D.Blit(108-picture.Width/2,106-picture.Height/2,picture.Width,picture.Height,picture.Pixels);
        if (files.Length > 0)
        {
            string name = files[index].Split('/').Last();
            Text(11,180,name.Length > 18 ? name[..16]+".." : name,P.Ink,11,true);
            Text(157,180,$"{index+1}/{files.Length}",P.Ink2,11);
        }
        Button(9,202,59,"Folder",() => Edit("/disk/PHOTOS",OpenFolder));
        Button(72,202,64,playing ? T("Jeda","Pause") : T("Putar","Play"),() => playing = !playing);
        Button(140,202,66,T("Lanjut","Next"),() => Show(index+1),true);
    }
    protected override void Verify()
    {
        byte[] bmp = new byte[62];
        bmp[0] = 66; bmp[1] = 77; bmp[2] = 62; bmp[10] = 54; bmp[14] = 40;
        bmp[18] = 2; bmp[22] = 1; bmp[26] = 1; bmp[28] = 24; bmp[56] = 255;
        var photo = LocalMedia.Fit(Picture.FromBytes(bmp),100,100);
        Check(photo != null && photo.Width == 100 && photo.Height == 50,"aspect");
        Check(LocalMedia.Fit(null,8,8) == null,"bad image");
        Check(Picture.IsPictureName("a.JPEG") && !Picture.IsPictureName("x.txt"),"filter");
        Check(!Tick(),"empty");
        files = new[]{"/disk/no-a.bmp","/disk/no-b.bmp"};
        playing = false; seconds = 9; Check(!Tick() && index == 0,"pause");
        playing = true; Check(Tick() && index == 1,"advance");
        Show(2); Check(index == 0,"wrap");
        picture = photo; // Exercise the image path in both theme render checks.
    }
}
