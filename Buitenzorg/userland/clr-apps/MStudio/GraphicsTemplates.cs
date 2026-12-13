// Templates for managed C# apps that draw with System.Drawing or SkiaSharp.
// Both libraries are RustBCL on the device (rustclr-canvas, Skia's raster
// pipeline in Rust); the build server compiles against the NuGet packages.
// F5 builds and runs, F6 debugs (breakpoints with F9).

namespace MStudio;

public static class GraphicsTemplates
{
    const string Build = """
Build lewat build server (F5 di Studio = bz build <folder ini> --run, F6 = debug):
  1. Di PC, dari folder repositori Buitenzorg: bz build-server
  2. Di Terminal perangkat: bz buildsrv http://<IP PC>:8090   (QEMU: http://10.0.2.2:8090)
  3. F5: berkas .CS dikirim ke PC, dotnet build di sana (paket NuGet System.Drawing.Common /
     SkiaSharp ditambahkan otomatis), <FOLDER>.DLL kembali dan dijalankan.
  4. F6: sama, tetapi aplikasi menunggu debugger; Studio tersambung, berhenti di
     breakpoint (F9), F10 langkah, F11 masuk, F5 lanjut.
Di perangkat System.Drawing dan SkiaSharp disediakan RustBCL; DLL paket tidak dikirim.
Panduan: docs/graphics-2d.md.
""";

    public static readonly Template[] All =
    {
        new Template("cs-drawing", "C#", "Grafik 2D", "System.Drawing: kebun berayun",
            "Graphics, Pen, Brush, LinearGradientBrush, GraphicsPath dan DrawString di atas Bitmap; ditampilkan di jendela Buitenzorg.UI.", "PROGRAM.CS",
            ("PROGRAM.CS", """
// System.Drawing di Buitenzorg: menggambar ke Bitmap dengan Graphics,
// lalu menampilkannya di jendela Buitenzorg.UI (DrawingContext.DrawImage).
using System.Drawing;
using System.Drawing.Drawing2D;
using Buitenzorg.UI;
using SD = System.Drawing;

public sealed class Kebun : Control
{
    readonly SD.Bitmap _bmp = new SD.Bitmap(420, 280);
    float _t;

    public Kebun()
    {
        var timer = new DispatcherTimer(40);
        timer.Tick += () => { _t += 0.04f; InvalidateVisual(); };
        timer.Start();
    }

    protected override Buitenzorg.UI.Size MeasureOverride(Buitenzorg.UI.Size a) => new Buitenzorg.UI.Size(420, 280);

    public override void Render(DrawingContext dc)
    {
        using (var g = Graphics.FromImage(_bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var langit = new LinearGradientBrush(new SD.Rectangle(0, 0, 420, 280), SD.Color.FromArgb(255, 18, 52, 60), SD.Color.FromArgb(255, 8, 22, 26), LinearGradientMode.Vertical))
                g.FillRectangle(langit, 0, 0, 420, 280);
            g.FillEllipse(new SolidBrush(SD.Color.FromArgb(255, 242, 181, 68)), 320, 30, 50, 50);
            // rumput berayun: tiap helai satu kurva Bezier
            for (int i = 0; i < 40; i++)
            {
                float x = 10 + i * 10.3f, ayun = (float)Math.Sin(_t * 2 + i * 0.5) * 12;
                using var pen = new Pen(SD.Color.FromArgb(255, 60 + i * 3, 170, 100), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawBezier(pen, x, 280, x, 240, x + ayun / 2, 215, x + ayun, 190 + (i % 3) * 12);
            }
            // bunga dari GraphicsPath
            using (var bunga = new GraphicsPath())
            {
                for (int k = 0; k < 5; k++)
                {
                    double a = k * Math.PI * 2 / 5 + _t;
                    bunga.AddEllipse(210 + (float)Math.Cos(a) * 18 - 12, 150 + (float)Math.Sin(a) * 18 - 12, 24, 24);
                }
                g.FillPath(new SolidBrush(SD.Color.FromArgb(220, 183, 156, 232)), bunga);
            }
            g.FillEllipse(Brushes.Gold, 200, 140, 20, 20);
            using var huruf = new SD.Font("Segoe UI", 16, FontStyle.Bold);
            g.DrawString("System.Drawing", huruf, Brushes.White, 12, 10);
        }
        dc.DrawImage(_bmp, Bounds.X, Bounds.Y);
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        var w = new Window("Kebun Berayun", 420, 280);
        w.Content = new Kebun();
        app.Run(w);
        return 0;
    }
}
"""),
            ("BUILD.TXT", Build)),

        new Template("cs-skia", "C#", "Grafik 2D", "SkiaSharp: jam bunga",
            "SKCanvas, SKPaint, SKPath, gradien, blur dan teks di atas SKBitmap; ditampilkan di jendela Buitenzorg.UI.", "PROGRAM.CS",
            ("PROGRAM.CS", """
// SkiaSharp di Buitenzorg: menggambar ke SKBitmap dengan SKCanvas,
// lalu menampilkannya di jendela Buitenzorg.UI (DrawingContext.DrawImage).
using SkiaSharp;
using Buitenzorg.UI;

public sealed class JamBunga : Control
{
    readonly SKBitmap _bmp = new SKBitmap(320, 320);
    readonly SKPaint _isi = new SKPaint { IsAntialias = true };
    readonly SKPaint _garis = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round };

    public JamBunga()
    {
        var timer = new DispatcherTimer(200);
        timer.Tick += InvalidateVisual;
        timer.Start();
    }

    protected override Size MeasureOverride(Size a) => new Size(320, 320);

    public override void Render(DrawingContext dc)
    {
        var c = new SKCanvas(_bmp);
        c.Clear(new SKColor(0x0E, 0x2A, 0x2E));
        // muka jam: gradien radial dan bayangan lembut (blur)
        _isi.Shader = SKShader.CreateRadialGradient(new SKPoint(160, 150), 140, new[] { new SKColor(0x2C, 0x6A, 0x70), new SKColor(0x14, 0x3C, 0x40) }, SKShaderTileMode.Clamp);
        _isi.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6);
        c.DrawCircle(160, 166, 130, new SKPaint { Color = new SKColor(0, 0, 0, 120), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 8), IsAntialias = true });
        _isi.MaskFilter = null;
        c.DrawCircle(160, 160, 130, _isi);
        _isi.Shader = null;
        // dua belas kelopak
        for (int i = 0; i < 12; i++)
        {
            c.Save();
            c.RotateDegrees(i * 30, 160, 160);
            _isi.Color = i % 3 == 0 ? new SKColor(0xF2, 0xB5, 0x44) : new SKColor(0x7C, 0xC4, 0xA4);
            c.DrawOval(new SKRect(154, 38, 166, 58), _isi);
            c.Restore();
        }
        // jarum dari waktu sekarang
        var now = DateTime.Now;
        Jarum(c, (now.Hour % 12 + now.Minute / 60f) * 30, 62, 7, new SKColor(0xF3, 0xF1, 0xE7));
        Jarum(c, (now.Minute + now.Second / 60f) * 6, 92, 5, new SKColor(0xF3, 0xF1, 0xE7));
        Jarum(c, now.Second * 6, 104, 2, new SKColor(0xE5, 0x73, 0x5F));
        _isi.Color = new SKColor(0xF2, 0xB5, 0x44);
        c.DrawCircle(160, 160, 8, _isi);
        using var font = new SKFont(SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold), 18);
        _isi.Color = SKColors.White;
        c.DrawText(now.ToString("HH:mm:ss"), 160, 230, SKTextAlign.Center, font, _isi);
        c.Dispose();
        dc.DrawImage(_bmp, Bounds.X, Bounds.Y);
    }

    void Jarum(SKCanvas c, float derajat, float panjang, float tebal, SKColor warna)
    {
        double a = (derajat - 90) * Math.PI / 180;
        _garis.Color = warna;
        _garis.StrokeWidth = tebal;
        c.DrawLine(160, 160, 160 + (float)Math.Cos(a) * panjang, 160 + (float)Math.Sin(a) * panjang, _garis);
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        var w = new Window("Jam Bunga", 320, 320);
        w.Content = new JamBunga();
        app.Run(w);
        return 0;
    }
}
"""),
            ("BUILD.TXT", Build)),

        new Template("cs-avalonia", "C#", "Avalonia", "Avalonia: daftar belanja",
            "Aplikasi Avalonia 11 asli (FluentTheme): TextBox, Button, ListBox dan penghitung, dijalankan lewat Buitenzorg.Avalonia.", "PROGRAM.CS",
            ("PROGRAM.CS", """
// Avalonia 11 di Buitenzorg: paket NuGet Avalonia yang asli, dirender
// SkiaSharp (RustBCL) di jendela headless yang ditampilkan Buitenzorg.Avalonia.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Buitenzorg.Avalonia;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }
}

public sealed class Belanja : Window
{
    readonly TextBox _barang = new TextBox { Watermark = "Barang", Width = 220 };
    readonly ListBox _daftar = new ListBox { Height = 160 };
    readonly TextBlock _jumlah = new TextBlock { Text = "0 barang" };

    public Belanja()
    {
        Title = "Daftar belanja";
        Width = 420;
        Height = 330;
        var tambah = new Button { Content = "Tambah" };
        tambah.Click += (_, _) => Tambah();
        _barang.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Tambah(); };
        var hapus = new Button { Content = "Hapus terpilih" };
        hapus.Click += (_, _) =>
        {
            if (_daftar.SelectedItem != null) _daftar.Items.Remove(_daftar.SelectedItem);
            _jumlah.Text = _daftar.ItemCount + " barang";
        };
        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Daftar belanja", FontSize = 20, FontWeight = FontWeight.Bold },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _barang, tambah } },
                _daftar,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { _jumlah, hapus } },
            }
        };
    }

    void Tambah()
    {
        string teks = (_barang.Text ?? "").Trim();
        if (teks.Length == 0) return;
        _daftar.Items.Add(teks);
        _barang.Text = "";
        _jumlah.Text = _daftar.ItemCount + " barang";
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        AppBuilder.Configure<App>().UseBuitenzorg().SetupWithoutStarting();
        return BuitenzorgHost.Run(new Belanja());
    }
}
"""),
            ("BUILD.TXT", Build.Replace("System.Drawing.Common /\n     SkiaSharp", "Avalonia 11.3.2 /\n     SkiaSharp").Replace("Panduan: docs/graphics-2d.md.", "Panduan: docs/avalonia.md."))),
    };
}
