namespace MagicAppGen.Ai;

/// <summary>Reference text for the managed (RustCLR), script and deploy paths,
/// returned by <c>GetApiReference</c>. Kept in step with
/// userland/clr-apps/Buitenzorg.App, Buitenzorg.UI and kernel script.rs.</summary>
internal static class ManagedApiReference
{
    public const string App =
        "MANAGED C# (RustCLR) - a normal net10.0 `dotnet build` assembly, interpreted on the device with a real GC.\n" +
        "Everything zerolib forbids is fine here: static reference fields, object[], string interpolation/concat,\n" +
        "interfaces, generics, LINQ, lambdas, delegates/events, exceptions, Dictionary/List, Regex, decimal.\n" +
        "Project rules: OutputType Exe, TargetFramework net10.0, <AssemblyName> = 8.3 UPPER-CASE name (MYAPP ->\n" +
        "/disk/MYAPP.DLL, launched with `run myapp`), ProjectReference to\n" +
        "$(BuitenzorgRoot)/userland/clr-apps/Buitenzorg.App/Buitenzorg.App.csproj (or Buitenzorg.UI for windows).\n" +
        "Use the managed-console / managed-ui / managed-gpio templates as the starting point.\n" +
        "Off the device (dotnet X.dll on the PC) the library falls back to an in-memory VFS, sample processes and a\n" +
        "simulated Pi board, so give every app a `--selftest` argument that exercises it and returns 0/1.\n" +
        "Interpreter gaps: on arrays use Array.IndexOf(args, x) instead of args.Contains(x); keep per-frame work small.\n" +
        "namespace Buitenzorg.App (BZAPP.DLL):\n" +
        "  Window(string title, int w, int h): Clear(int rgb), FillRect/DrawRect(x,y,w,h,rgb), DrawLine(x0,y0,x1,y1,rgb),\n" +
        "    DrawEllipse/FillEllipse(x,y,w,h,rgb), DrawText(x,y,string,rgb), Blit(x,y,w,h,int[] pixels), Present(); Id/Width/Height\n" +
        "    (a raw canvas window; for real UIs use Buitenzorg.UI). Colors.Black/White/Red/Green/Blue/Yellow/Gray/Leaf/Forest, Colors.Rgb(r,g,b)\n" +
        "  Keyboard.Read() -> char (0 = none; Keyboard.Escape)   Screen.Width/Height   Session.IsInteractive\n" +
        "  Programs.Start(string pathOrName, string args = \"\") -> long pid; Programs.WaitForExit(pid) -> exit code\n" +
        "  Files.List(path) -> List<FileEntry{Name,Path,IsDirectory}> (\"\" lists mounts), ReadAllText(path), ReadAllBytes(path) -> byte[]?,\n" +
        "    Size(path), WriteAllText(path, text) -> bool, ScratchDirectory (\"/ram\" on PCs, \"/disk\" where there is no /ram).\n" +
        "    Names on /disk are 8.3 upper case, root folder only. There is no delete (write an empty file).\n" +
        "  Processes.List() -> List<ProcessInfo{Pid,Name,State,StateText,CpuTicks,IsApp}>, Processes.Kill(pid)\n" +
        "  SystemInfo.UptimeSeconds/KernelHeapUsed/KernelHeapTotal/TaskCount/MemoryMiB\n" +
        "  Settings.Theme/Wallpaper/Screensaver/ScreensaverDelaySeconds/Animations/LargeCursor (get/set), Settings.Choices(key)\n" +
        "  Audio.IsPresent/SampleRate/Volume (get/set)/IsMuted, Audio.Beep(int hz = 880, int ms = 200)\n" +
        "Console.WriteLine output goes to the device console (visible in MagicAppGen's device log).";

    public const string Ui =
        "namespace Buitenzorg.UI (BZUI.DLL) - an Avalonia-style retained toolkit for managed apps. It draws with kernel\n" +
        "draw ops (never per pixel), so it is fast under the interpreter. Name clash: Buitenzorg.App also has Window -\n" +
        "use `using Buitenzorg.UI;` plus aliases like `using Files = Buitenzorg.App.Files;`.\n" +
        "Skeleton:\n" +
        "  var app = new Application();                         // first; ThemeVariant.Dark default\n" +
        "  var w = new Window(\"Title\", 520, 360, headless);     // headless=true for --selftest\n" +
        "  w.Content = rootControl; Application.Current?.Apply(w); w.UpdateLayout(); app.Run(w);\n" +
        "Self-test: w.SimulateClick(control), w.SimulateKeys(\"text\"), w.SimulateClickAt(x,y), w.RenderFrame(), w.LastFrameOps;\n" +
        "  var c = new Checks(\"App\"); c.That(bool, what); c.Equal(expected, actual, what); Console.WriteLine(c); return c.Ok ? 0 : 1;\n" +
        "Panels: StackPanel{Orientation, Spacing}, Grid{ColumnDefinitions=\"180,*,Auto\", RowDefinitions, RowSpacing, ColumnSpacing}\n" +
        "  + Grid.SetRow/SetColumn(child, i), DockPanel (child.DockTo(Dock.Top/Bottom/Left/Right), last child fills),\n" +
        "  WrapPanel, UniformGrid, Canvas, Border (.card/.inset classes), ScrollViewer, SplitView{Pane, Content, IsPaneOpen}.\n" +
        "  panel.Children.Add(c). Every Control: Margin/Padding = new Thickness(all | h,v | l,t,r,b), Width/Height,\n" +
        "  HorizontalAlignment/VerticalAlignment, Background/Foreground (int 0xRRGGBB), CornerRadius, IsVisible, IsEnabled,\n" +
        "  Focusable (set true on a custom control that takes keys), .WithClass(\"...\"), .Bind(Prop, source, () => value, nameof(Prop)).\n" +
        "Controls: TextBlock(string){Text, TextWrapping, TextTrimming} classes h1/h2/strong/muted/faint/accent/sun/eyebrow;\n" +
        "  Button(object content, Action<Button>? click) + event Click, classes accent/sun/danger/subtle; ToggleButton;\n" +
        "  CheckBox(string, bool) + IsChecked/IsCheckedChanged; RadioButton; ToggleSwitch; Slider{Minimum,Maximum,Value}+ValueChanged;\n" +
        "  ProgressBar{Value,Maximum}; TextBox{Text, Watermark, AcceptsReturn, CaretIndex}+TextChanged; NumericUpDown;\n" +
        "  ListBox{ItemsSource, ItemTemplate = o => control, SelectedIndex, SelectedItem}+SelectionChanged/ItemActivated;\n" +
        "  ComboBox(IEnumerable items, int selected)+SelectionChanged; TabControl with TabItem(string header, Control content);\n" +
        "  TreeView/TreeViewItem; DataGrid; Expander; Image; Calendar; Menu/MenuItem(header, Action, \"Ctrl+S\", IconKind) /\n" +
        "  ContextMenu; ToolTip; Dialog.Show(w, title, message, \"OK\", \"Batal\", ok => ...); WindowNotificationManager(w)\n" +
        "  .Show(new Notification(title, text, NotificationType.Success, ms)).\n" +
        "MVVM: class VM : ObservableObject { SetProperty(ref field, value) / OnPropertyChanged(name) }, ObservableCollection<T>, RelayCommand.\n" +
        "Timers: var t = new DispatcherTimer(1000); t.Tick += () => ...; t.Start(); keep background work quiet (every present\n" +
        "  recomposes the desktop - refresh at most every few seconds and only when something changed).\n" +
        "Keys: w.UnhandledKey += e => { if (e.Key == (char)19 /* Ctrl+S */) { ...; e.Handled = true; } };\n" +
        "Custom drawing: subclass Control, override MeasureOverride(Size) and Render(DrawingContext dc) with dc.Line/Ellipse/Rect...\n" +
        "Theme colors: Theme.Accent/Sun/Text/TextMuted/Surface/SurfaceLo/Stroke (ints).";

    public const string Devices =
        "namespace Buitenzorg.Devices (inside BZAPP.DLL) - Raspberry Pi 4 I/O; simulated off the Pi, so apps also run on PCs.\n" +
        "  Board.IsAvailable, IsSimulated, Model, Temperature (C, double), MaxTemperature, ArmClockHz, CoreClockHz, Voltage(),\n" +
        "    Throttled, Revision, Serial, MemoryBytes, GpioCount\n" +
        "  Led.Activity(bool on), Led.Power(bool on)\n" +
        "  var gpio = new GpioController(); gpio.OpenPin(pin, PinMode.Output|Input), Write(pin, PinValue.High|Low or bool),\n" +
        "    Read(pin) -> PinValue, SetPull(pin, PullMode.Up|Down|None), GetPinMode(pin); GpioController.IsUsable(pin):\n" +
        "    apps may use GPIO 0-27 except 14/15 (the serial console).\n" +
        "  new I2cDevice(bus, address){SpeedHz}: Write(byte[]), Read(byte[]), WriteRead(w, r), WriteByte, ReadByte,\n" +
        "    ReadRegister(reg, count) -> byte[]?, LastStatus (BusStatus); I2cDevice.Scan(bus) -> List<int>\n" +
        "  new SpiDevice(bus, chipSelect, clockHz = 1_000_000, mode = 0): TransferFullDuplex(w, r), Write(byte[])\n" +
        "  new SerialPort(port 2..5, baud = 115200): Open(), Write(byte[] | string), Read(byte[]) -> count, Close()\n" +
        "Native C# equivalent: bzhw.cs (namespace Buitenzorg.Devices) with fixed byte buffers.";

    public const string Game =
        "namespace Buitenzorg.Game (BZGAME.DLL; csproj references Buitenzorg.Game) - 2D games on Buitenzorg.UI.\n" +
        "  abstract class GameView : Control  ctor(int fieldWidth, int fieldHeight, int rate = 60)\n" +
        "    protected abstract void Update();  protected abstract void Draw(DrawingContext dc, Rect field);\n" +
        "    Input Input; double Dt; bool Paused (P toggles); long Frames; Start()/Stop() (real-time loop, keeps the screen awake); Step(int n) for tests\n" +
        "    Sx(x)/Sy(y)/Sl(len)/SRect(x, y, w, h): playfield units -> pixels; Banner(dc, field, title, subtitle)\n" +
        "  Input: IsDown(key), WasPressed(key), WasReleased(key), AnyDown(params), AnyPressed(params), Axis(neg, pos, neg2, pos2) -> -1/0/1\n" +
        "  key codes: RawKey.Left/Right/Up/Down/Space/Enter/Escape/A..Z/D0..D9/F1..F12/PadA/PadB/PadUp... (Buitenzorg.UI)\n" +
        "  GameHost.Build(string title, GameView view, int width, int height, Control? top = null, bool headless = false) -> Window (RawKeys on)\n" +
        "  Rng(ulong seed): Next(n), Range(lo, hiInclusive), NextU64(); Collide.Rects(ax, ay, aw, ah, bx, by, bw, bh), Collide.Circles(Vec2 a, ra, Vec2 b, rb)\n" +
        "  Particles: Burst(rng, x, y, count, color, speed, life), Update(dt), Draw(dc, ox, oy); Sfx.Tone(hz, ms), Sfx.Score(), Sfx.Lose()\n" +
        "  HighScores(string name, bool load): Add(score, save), Best, Scores; GameEnv.Interactive (never Session.IsInteractive directly)\n" +
        "  Engine.cs: Canvas2D (int[] pixels drawn by natives), Sprite.FromStrings(rows, palette), SpriteSheet, Animation, TileMap (Hits, Move, IsSolid),\n" +
        "    Body, Camera2D, Scene/SceneGame, PixelFont, SaveData (NAME.SAV), GameMusic.\n" +
        "  Tests: window.DispatchKeyEvent(RawKey.X, pressed), window.SimulateKeyEvents(\"p\"), view.Step(n), window.RenderFrame(), window.LastFrameOps.\n" +
        "UI scripts (JS/TS/Python/C# script): keydown(name), sprite(x, y, rows, scale, color[, color2]), hit(...8 ints), near(x1, y1, x2, y2, r),\n" +
        "  sound(hz, ms), random(n), vsync(), fullscreen(on). Guide: docs/games.md.\n";

    public const string Ai =
        "namespace Buitenzorg.AI (inside BZAPP.DLL) - the OS's built-in AI, all on the machine (no network). Off the device a\n" +
        "simulated model answers, so --selftest runs on a PC.\n" +
        "  LanguageModel.Load(string? path = null, Accelerator accel = Accelerator.Auto) -> LanguageModel? (null: LanguageModel.LastError)\n" +
        "    default path LanguageModel.DefaultPath = /disk/STORIES.GGU (stories260K: short English children's stories);\n" +
        "    any llama-architecture GGUF (F32/F16/Q8_0/Q4_0) works. Accelerator.Gpu = the COMPUTE_OP GPU backend, Cpu = never.\n" +
        "  m.Generate(string prompt, int maxTokens = 48, double temperature = 0, int seed = 0) -> string (continuation only;\n" +
        "    temperature 0 = greedy = always the same text)\n" +
        "  var g = m.Begin(prompt, maxTokens, temperature); string? piece = g.Next() (null = done); g.IsDone; g.Text\n" +
        "    -> call Next() from a DispatcherTimer tick so the answer appears while it is written\n" +
        "  foreach (string piece in m.Stream(prompt, maxTokens)) ...; m.CountTokens(text)\n" +
        "  m.Path, Layers, Dimension, Heads, Vocabulary, ContextLength (512), Parameters, Backend (\"CPU\"/GPU name), OnGpu,\n" +
        "    IsSimulated, LastTokens, LastPromptTokens, LastMilliseconds, LastTokensPerSecond; m.Dispose()\n" +
        "  Vision.Edges(int[] argb, w, h) / Grayscale(argb, w, h) -> int[]; Vision.Histogram(argb, bins) -> int[];\n" +
        "    Vision.Sharpness(argb, w, h) -> 0..255.  ComputeDevice.Name (\"\" = CPU only).\n" +
        "SCRIPTS: UI scripts (they call window(...), started with `run /disk/X.JS`) have aiload([path]),\n" +
        "  aistart(prompt, tokens[, temperature*1000]) + ainext() (\"\" = done, call once per frame), aigenerate(prompt, tokens[, t]),\n" +
        "  aibackend(), aiinfo(6 = parameters, 0 layers, 5 context), aispeed() (tokens/s). C# script: Ai.Load(), Ai.Start(..),\n" +
        "  Ai.Next(), Ai.Generate(..), Ai.Backend(), Ai.Speed(). Console scripts (`script js`) do NOT have these.\n" +
        "Template: managed-ai (C#), js-ai (UI script). Guide docs/ai-compute.md.";

    public const string Scripts =
        "SCRIPTS (Python / JavaScript / TypeScript) run on the in-kernel interpreter (kernel script.rs). On the device:\n" +
        "  script py /disk/NAME.PY   |   script js /disk/NAME.JS   |   script ts /disk/NAME.TS  (aliases py/js/ts)\n" +
        "SUPPORTED: integer numbers, strings, booleans (true/True, false/False), nil/null/None; + - * / % on ints,\n" +
        "  string + string (use str(n) to convert), comparisons, and/or/not (&& || ! in JS); variables (let/var/const in\n" +
        "  JS/TS); if/else (elif in Python); while; for (C-style in JS/TS, `for i in range(a, b)` in Python); functions\n" +
        "  with parameters, return and recursion; print(...) / console.log(...) (several args are joined by spaces);\n" +
        "  str(x); len(s). TypeScript: interface/type declarations and `: Type` annotations are stripped first.\n" +
        "NOT SUPPORTED (the script fails): lists/arrays, dicts/objects, classes, imports/modules, floats, lambdas/arrow\n" +
        "  functions, template strings / f-strings, methods (\"a\".upper(), arr.push) and any library. There is a step\n" +
        "  budget, so avoid very deep loops. Keep scripts small and print results.";

    public const string SystemDrawing =
        "System.Drawing (managed C#; NuGet System.Drawing.Common in the csproj, NoWarn CA1416). On Buitenzorg it is RustBCL's\n" +
        "own implementation over rustclr-canvas (tiny-skia); on a PC the same DLL uses GDI+. Draw into a Bitmap, then show it:\n" +
        "  Buitenzorg.UI: a Control whose Render(DrawingContext dc) draws and calls dc.DrawImage(bitmap, Bounds.X, Bounds.Y)\n" +
        "  Buitenzorg.App: window.DrawImage(bitmap, x, y); window.Present()\n" +
        "Name clashes: Buitenzorg.UI also has Color/Size/Point/Bitmap - write `using SD = System.Drawing;` and SD.Color, SD.Bitmap.\n" +
        "  new Bitmap(w, h[, PixelFormat]) / new Bitmap(path|stream) / Image.FromFile; GetPixel/SetPixel; Clone(Rectangle, PixelFormat);\n" +
        "    RotateFlip; MakeTransparent; Save(path|stream, ImageFormat.Png|Jpeg|Bmp)   (LockBits is NOT supported: no raw memory)\n" +
        "  using var g = Graphics.FromImage(bmp); g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(color)\n" +
        "  FillRectangle/DrawRectangle, FillEllipse/DrawEllipse, DrawLine(s), FillPolygon/DrawPolygon, DrawArc/DrawPie/FillPie,\n" +
        "    DrawBezier(s), DrawCurve/DrawClosedCurve/FillClosedCurve, FillPath/DrawPath, FillRegion, FillRoundedRectangle\n" +
        "  DrawString(s, font, brush, x, y | RectangleF[, StringFormat]); MeasureString; new Font(\"Segoe UI\", 12[, FontStyle.Bold][, GraphicsUnit.Pixel])\n" +
        "    (the device maps sans fonts to Plus Jakarta Sans and monospace ones to JetBrains Mono)\n" +
        "  DrawImage(img, x, y | Rectangle | dest, src, GraphicsUnit.Pixel | PointF[3] parallelogram[, ImageAttributes ColorMatrix/ColorKey])\n" +
        "  Transforms: TranslateTransform/ScaleTransform/RotateTransform/MultiplyTransform, Save()/Restore(); Matrix\n" +
        "  Clipping: SetClip(Rectangle|GraphicsPath|Region[, CombineMode]), IntersectClip, ResetClip\n" +
        "  Brushes: SolidBrush, LinearGradientBrush (+Blend, InterpolationColors), PathGradientBrush (radial), HatchBrush, TextureBrush;\n" +
        "    Pens: new Pen(color, width) { DashStyle, StartCap/EndCap, LineJoin }; Brushes.X / Pens.X / Color.X named colours\n" +
        "  GraphicsPath: AddLine(s)/AddRectangle/AddEllipse/AddArc/AddPie/AddPolygon/AddBezier/AddCurve/AddString, CloseFigure,\n" +
        "    Transform(Matrix), GetBounds, IsVisible, Widen, Flatten; Region Union/Intersect/Exclude/Xor\n" +
        "Speed: the app is interpreted - draw with few large calls, avoid per-pixel loops over big bitmaps (SetPixel on a small\n" +
        "  bitmap scaled up with DrawImage is fine).";

    public const string Avalonia = """
    Avalonia 11 on Buitenzorg (template managed-avalonia; guide docs/avalonia.md).
    The REAL Avalonia NuGet packages (11.3.2: Avalonia, Avalonia.Headless, Avalonia.Skia,
    Avalonia.Themes.Fluent) run unmodified on RustCLR; Buitenzorg.Avalonia (BZAVALON.DLL)
    is the platform glue. Project: <ProjectReference> to userland/clr-apps/Buitenzorg.Avalonia
    (brings the packages). Code-only UI (no XAML files: the device has no XAML compiler step).

      using Avalonia; using Avalonia.Controls; using Avalonia.Layout; using Avalonia.Media;
      using Avalonia.Styling; using Avalonia.Themes.Fluent; using Buitenzorg.Avalonia;
      public sealed class App : Application {
          public override void Initialize() { Styles.Add(new FluentTheme()); RequestedThemeVariant = ThemeVariant.Dark; } }
      // Main:
      AppBuilder.Configure<App>().UseBuitenzorg().SetupWithoutStarting();
      return BuitenzorgHost.Run(new MainWindow());   // opens a Buitenzorg window, loops until closed

    BuitenzorgHost:
      static int Run(Window window, bool escapeCloses = false)   // non-interactive boot: one frame, returns
      static BuitenzorgHost Attach(Window window)                // tests: no OS window
      Step(); Render(); Click(Control); Click(x, y); PointerDown/Move/Up(x, y); Wheel(x, y, notches);
      Key(char); Type(string); Resize(w, h); PixelAt(x, y) -> 0xAARRGGBB; Frames; LastFrame
    Self-test pattern: var host = BuitenzorgHost.Attach(w); host.Click(w.MyButton); host.Type("abc");
    Input: pointer, wheel, keys (Enter/Tab/Backspace/arrows/F-keys/Ctrl+letter), text; resize and close.
    Window size = Window.Width/Height (set them). Limits: one top-level window per host, and
    popups (ComboBox drop-downs, menus, tooltips) are separate headless windows that are not
    shown yet -- prefer ListBox / RadioButton over ComboBox; no IME, clipboard, drag-and-drop or
    file dialogs; interpreted, so keep visual trees modest; setup takes seconds on the device.
    """;

    public const string Skia =
        "SkiaSharp (managed C#; NuGet SkiaSharp 3.119 in the csproj). On Buitenzorg it is RustBCL's own implementation over\n" +
        "tiny-skia (Skia's raster pipeline ported to Rust); on a PC the same DLL uses libSkiaSharp. Draw into an SKBitmap, show it:\n" +
        "  Buitenzorg.UI: Render(DrawingContext dc) { ...; dc.DrawImage(skbitmap, Bounds.X, Bounds.Y); }  (or SKSurface)\n" +
        "  var bmp = new SKBitmap(w, h); using var c = new SKCanvas(bmp);   or SKSurface.Create(new SKImageInfo(w, h)).Canvas\n" +
        "  c.Clear(color); DrawRect/DrawRoundRect/DrawCircle/DrawOval/DrawArc/DrawLine/DrawPoints/DrawPath/DrawPaint/DrawColor\n" +
        "  c.DrawText(text, x, yBaseline, [SKTextAlign,] new SKFont(SKTypeface.FromFamilyName(\"Segoe UI\"[, SKFontStyle.Bold]), size), paint)\n" +
        "  c.DrawBitmap/DrawImage(img, x, y | SKRect dest | src, dest[, SKSamplingOptions][, paint]); DrawTextOnPath; DrawVertices (flat)\n" +
        "  c.Save()/Restore()/SaveLayer(paint); Translate/Scale/RotateDegrees/Skew/Concat; ClipRect/ClipPath/ClipRoundRect\n" +
        "  new SKPaint { Color, IsAntialias, Style = Fill|Stroke|StrokeAndFill, StrokeWidth, StrokeCap, StrokeJoin, BlendMode,\n" +
        "    Shader = SKShader.CreateLinearGradient/CreateRadialGradient/CreateSweepGradient/CreateTwoPointConicalGradient/CreateBitmap,\n" +
        "    PathEffect = SKPathEffect.CreateDash(intervals, phase), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma),\n" +
        "    ImageFilter = SKImageFilter.CreateBlur/CreateDropShadow/CreateOffset/CreateColorFilter, ColorFilter = SKColorFilter.CreateColorMatrix }\n" +
        "    NOTE: a shader is multiplied by the paint's alpha - set paint.Color = SKColors.White before using a shader.\n" +
        "  SKPath: MoveTo/LineTo/QuadTo/CubicTo/ConicTo/ArcTo/Close, AddRect/AddOval/AddCircle/AddRoundRect/AddPoly/AddPath,\n" +
        "    SKPath.ParseSvgPathData(\"M10 10 L...\"), ToSvgPathData, Contains, Bounds, Transform(SKMatrix); Op() returns null (no boolean ops)\n" +
        "  SKBitmap.Decode(path|bytes|stream), GetPixel/SetPixel, Pixels, Resize; SKImage.FromBitmap/FromEncodedData;\n" +
        "    image.Encode(SKEncodedImageFormat.Png|Jpeg, quality).SaveTo(stream); SKMatrix.CreateRotationDegrees/Translation/Scale\n" +
        "Not there: GPU contexts (GRContext), SKRuntimeEffect, PDF/SVG documents, SKCodec frame access, Perlin noise (grey), path ops.";

    public const string Deploy =
        "DEPLOY to a device (BZDP over UDP port 7070): the device runs `deploy on` (shows a 4-digit pairing code);\n" +
        "MagicAppGen's Deploy panel / the DeployToDevice tool builds the project, uploads native -> /disk/NAME.ELF,\n" +
        "managed -> /disk/NAME.DLL (+ BZAPP.DLL/BZUI.DLL when the device's copies are older), scripts -> /disk/NAME.PY|JS|TS,\n" +
        "then runs `run name [args]` or `script py /disk/NAME.PY`, and streams the console log.\n" +
        "An INSTALLER for any device: the PackProject tool (menu Bangun > Buat paket, `bz pack DIR`) makes out/NAME.bzpkg;\n" +
        "opening it on the device installs the app into Start > Terpasang, and it can be removed there again. QEMU needs\n" +
        "`-netdev user,id=n0,hostfwd=udp::7070-:7070` to reach the guest from the PC.";
}
