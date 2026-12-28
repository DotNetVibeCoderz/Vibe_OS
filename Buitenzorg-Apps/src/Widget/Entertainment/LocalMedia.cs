using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;

internal static class LocalMedia
{
    internal static string[] Scan(string folder,Func<string,bool> accept)
    {
        if (!folder.StartsWith("/disk/") || folder.Contains("..")) throw new FormatException();
        return Files.List(folder.TrimEnd('/')).Where(e => !e.IsDirectory && accept(e.Name))
            .Select(e => e.Path).Order().Take(100).ToArray();
    }

    internal static Bitmap? Fit(Picture? photo,int width,int height)
    {
        if (photo == null || photo.Width <= 0 || photo.Height <= 0) return null;
        var size = photo.FitSize(width,height,true);
        var image = new Bitmap(size.W,size.H);
        return photo.Render(0,image.Pixels,size.W,size.H,0,0,photo.Width,photo.Height) < 0 ? null : image;
    }

    internal static Bitmap? Open(string file,int width,int height)
    {
        if (Files.Size(file) is <= 0 or > 8*1024*1024) return null;
        return Fit(Picture.Load(file),width,height);
    }
}
