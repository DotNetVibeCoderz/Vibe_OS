// Formulir XAML -- a Buitenzorg.UI window written in XAML (Xaml.Load at run
// time) with a code-behind and a view model, and a viewer: `run mxaml
// FILE.XAML` opens any XAML file as a window (Studio's F5 on a .XAML file).

using Buitenzorg.UI;
using Files = Buitenzorg.App.Files;

namespace MXaml;

/// <summary>The form's view model: what the bindings read and write.</summary>
public sealed class Pendaftar : ObservableObject
{
    string _nama = "";
    int _umur = 25;
    bool _kabar = true;
    int _kota;
    public string Nama { get => _nama; set { if (SetProperty(ref _nama, value)) OnPropertyChanged(nameof(Sapaan)); } }
    public int Umur { get => _umur; set { if (SetProperty(ref _umur, value)) OnPropertyChanged(nameof(Sapaan)); } }
    public double UmurSlider { get => _umur; set => Umur = (int)Math.Round(value); }
    public bool Kabar { get => _kabar; set => SetProperty(ref _kabar, value); }
    public int Kota { get => _kota; set => SetProperty(ref _kota, value); }
    public string Sapaan => _nama.Length == 0 ? "Isi nama untuk mendaftar." : "Halo, " + _nama + " (" + _umur + " tahun)!";
}

public sealed record Pohon(string Nama);
public sealed record Burung(string Nama, string Suara);

public sealed class XamlApp
{
    public const string MainXaml = """
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Formulir XAML" Width="560" Height="420">
  <Window.Styles>
    <Style Selector="Button.simpan">
      <Setter Property="Background" Value="#2F7D5B"/>
      <Setter Property="CornerRadius" Value="8"/>
    </Style>
    <Style Selector="TextBlock.label">
      <Setter Property="Foreground" Value="{x:Static Theme.TextMuted}"/>
    </Style>
  </Window.Styles>
  <DockPanel Margin="16">
    <!-- header -->
    <StackPanel DockPanel.Dock="Top" Spacing="2" Margin="0,0,0,12">
      <TextBlock Classes="h1" Text="Pendaftaran Kebun Raya"/>
      <TextBlock x:Name="sapaan" Classes="muted" Text="{Binding Sapaan}"/>
    </StackPanel>
    <!-- buttons -->
    <StackPanel DockPanel.Dock="Bottom" Orientation="Horizontal" Spacing="8" Margin="0,12,0,0">
      <Button x:Name="simpan" Classes="simpan" Click="OnSimpan">Simpan</Button>
      <Button Click="OnBersihkan">Bersihkan</Button>
      <TextBlock x:Name="status" VerticalAlignment="Center" Text="Belum disimpan."/>
    </StackPanel>
    <!-- the form: a two-column grid -->
    <Grid ColumnSpacing="12" RowSpacing="10">
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="120"/>
        <ColumnDefinition Width="*"/>
      </Grid.ColumnDefinitions>
      <Grid.RowDefinitions>
        <RowDefinition Height="Auto"/>
        <RowDefinition Height="Auto"/>
        <RowDefinition Height="Auto"/>
        <RowDefinition Height="Auto"/>
        <RowDefinition Height="*"/>
      </Grid.RowDefinitions>
      <TextBlock Classes="label" Grid.Row="0" VerticalAlignment="Center">Nama</TextBlock>
      <TextBox x:Name="nama" Grid.Row="0" Grid.Column="1" Text="{Binding Nama}"/>
      <TextBlock Classes="label" Grid.Row="1" VerticalAlignment="Center">Umur</TextBlock>
      <Slider x:Name="umur" Grid.Row="1" Grid.Column="1" Minimum="10" Maximum="90" Value="{Binding UmurSlider}"/>
      <TextBlock Classes="label" Grid.Row="2" VerticalAlignment="Center">Kota</TextBlock>
      <ComboBox x:Name="kota" Grid.Row="2" Grid.Column="1" SelectedIndex="{Binding Kota}">
        <x:String>Bogor</x:String>
        <x:String>Bandung</x:String>
        <x:String>Jakarta</x:String>
      </ComboBox>
      <CheckBox x:Name="kabar" Grid.Row="3" Grid.Column="1" IsChecked="{Binding Kabar}">Kirimi saya kabar kebun</CheckBox>
      <Border Grid.Row="4" Grid.ColumnSpan="2" Background="{x:Static Theme.SurfaceLo}" CornerRadius="8" Padding="10">
        <TextBlock TextWrapping="Wrap" Classes="faint">Formulir ini ditulis dalam XAML dan dimuat saat program berjalan (Xaml.Load).</TextBlock>
      </Border>
    </Grid>
  </DockPanel>
</Window>
""";

    // x:Name fields (set by the loader) and the handlers it wires
    public TextBlock sapaan = null!, status = null!;
    public TextBox nama = null!;
    public Slider umur = null!;
    public ComboBox kota = null!;
    public CheckBox kabar = null!;
    public Button simpan = null!;
    public Pendaftar Model { get; } = new Pendaftar();
    public int Saved { get; private set; }
    public Window Window { get; }

    public XamlApp(bool headless = false)
    {
        Window = Xaml.LoadWindow(MainXaml, this, headless);
        Window.DataContext = Model;
    }

    void OnSimpan(Button b)
    {
        if (Model.Nama.Trim().Length == 0) { status.Text = "Nama belum diisi."; return; }
        Saved++;
        status.Text = "Tersimpan: " + Model.Nama + ", " + Model.Umur + " th, " + (kota.SelectedIndex >= 0 ? kota.Items[kota.SelectedIndex] : "-");
    }

    void OnBersihkan()
    {
        Model.Nama = "";
        Model.Umur = 25;
        Model.Kabar = true;
        status.Text = "Dibersihkan.";
    }

    // ---- self-test ---------------------------------------------------------------------

    public static Checks SelfTest()
    {
        var c = new Checks("Formulir XAML");
        var app = new XamlApp(headless: true);
        var w = app.Window;
        w.RenderFrame();
        c.That(w.GetValue(Window.TitleProperty) == "Formulir XAML" && app.nama != null && app.kota != null && app.status != null, "window from XAML, x:Name fields set on the code-behind");
        c.That(app.nama.GetValue(Grid.RowProperty) == 0 && app.nama.GetValue(Grid.ColumnProperty) == 1 && app.kabar.GetValue(Grid.RowProperty) == 3, "attached properties (Grid.Row / Grid.Column)");
        c.That(app.kota.Items.Count == 3 && (string)app.kota.Items[1] == "Bandung", "ComboBox items from <x:String>");
        c.That(app.sapaan.Text == "Isi nama untuk mendaftar.", "one-way binding shows the view model");
        app.Model.Nama = "Sari";
        c.That(app.sapaan.Text == "Halo, Sari (25 tahun)!" && app.nama.Text == "Sari", "PropertyChanged updates bound controls (" + app.sapaan.Text + ")");
        app.nama.Focus();
        w.SimulateKeys(Keys.End + " Dewi");
        c.That(app.Model.Nama == "Sari Dewi", "two-way: typing in the TextBox writes the view model (" + app.Model.Nama + ")");
        app.umur.Value = 40;
        app.kota.SelectedIndex = 2;
        c.That(app.Model.Umur == 40 && app.Model.Kota == 2, "two-way: Slider.Value and ComboBox.SelectedIndex");
        w.SimulateClick(app.simpan);
        c.That(app.Saved == 1 && app.status.Text.StartsWith("Tersimpan: Sari Dewi, 40 th, Jakarta"), "Click=\"OnSimpan\" ran the handler: " + app.status.Text);
        var bersih = app.status.Parent is StackPanel sp ? sp.Children[1] as Button : null;
        if (bersih != null) w.SimulateClick(bersih);
        c.That(app.Model.Nama == "" && app.nama.Text == "" && app.status.Text == "Dibersihkan.", "a handler without arguments (OnBersihkan)");
        w.RenderFrame();
        c.That(app.simpan.Background == 0x2F7D5B && app.simpan.GetValue(Control.CornerRadiusProperty) == 8, "<Style Selector=\"Button.simpan\"> setters applied");
        var dock = (DockPanel)w.Content!;
        c.That(dock.Margin.Left == 16 && dock.Children[0].GetValue(DockPanel.DockProperty) == Dock.Top && w.LastFrameOps > 20, "Thickness, enums, a frame of " + w.LastFrameOps + " ops");

        // data templates: by type in the list, by key as an ItemTemplate
        const string templates = "<StackPanel xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:m=\"using:MXaml\">"
            + "<StackPanel.Resources><DataTemplate x:Key=\"tebal\"><TextBlock Text=\"{Binding Nama}\" Classes=\"strong\"/></DataTemplate></StackPanel.Resources>"
            + "<ListBox x:Name=\"campur\" Height=\"120\"><ListBox.DataTemplates>"
            + "<DataTemplate DataType=\"{x:Type m:Pohon}\"><StackPanel Orientation=\"Horizontal\"><TextBlock Text=\"pohon\"/><TextBlock Text=\"{Binding Nama}\"/></StackPanel></DataTemplate>"
            + "<DataTemplate DataType=\"m:Burung\"><TextBlock Text=\"{Binding Suara}\"/></DataTemplate>"
            + "</ListBox.DataTemplates></ListBox>"
            + "<ListBox x:Name=\"kunci\" Height=\"60\" ItemTemplate=\"{StaticResource tebal}\"/></StackPanel>";
        var tr = Xaml.Load(templates, app);
        var tw = new Window("templat", 300, 220, true) { Content = (Control)tr.Root };
        tr.Find<ListBox>("campur")!.ItemsSource = new List<object> { new Pohon("Beringin"), new Burung("Kutilang", "cuit"), new Pohon("Meranti") };
        tr.Find<ListBox>("kunci")!.ItemsSource = new List<object> { new Pohon("Damar") };
        tw.UpdateLayout();
        var texts = string.Join("|", tw.Descendants().OfType<TextBlock>().Select(t => t.Text));
        c.That(texts == "pohon|Beringin|cuit|pohon|Meranti|Damar", "<DataTemplate> by type and by key: " + texts);

        // errors name the line
        string? err = null;
        try { Xaml.Load("<StackPanel>\n  <TextBlock Text=\"a\">\n</StackPanel>"); } catch (XamlException e) { err = e.Message; }
        string? err2 = null;
        try { Xaml.Load("<StackPanel>\n\n  <Button Warna=\"Merah\"/>\n</StackPanel>"); } catch (XamlException e) { err2 = e.Message; }
        c.That(err != null && err.Contains("baris 3") && err2 != null && err2.Contains("baris 3") && err2.Contains("Warna"), "errors name the line: " + err + " / " + err2);
        return c;
    }

    public static int Main(string[] args)
    {
        var app = new Application();
        Xaml.ApplyPendingStyles(app);
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        // `mxaml FILE.XAML`: show any XAML file (a Window root, or a control in a window)
        string? file = args.FirstOrDefault(a => !a.StartsWith("--"));
        if (file != null)
        {
            Window w;
            try
            {
                var r = Xaml.Load(Files.ReadAllText(file));
                if (r.Root is Window rw) w = rw;
                else
                {
                    w = new Window(Path.GetFileName(file), 640, 480);
                    w.Content = r.Root as Control ?? new TextBlock(r.Root.ToString() ?? "");
                }
            }
            catch (XamlException e)
            {
                w = new Window("XAML: " + Path.GetFileName(file), 560, 160);
                w.Content = new TextBlock(e.Message) { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16) };
                Console.WriteLine(file + ": " + e.Message);
            }
            app.Run(w);
            return 0;
        }
        app.Run(new XamlApp().Window);
        return 0;
    }
}
