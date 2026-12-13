// The app's frame: a scene stack, the chosen renderer, the Stage control
// that presents the renderer's surface in a Buitenzorg.UI window, and the
// handful of drawn widgets (buttons, header, cards) every scene shares.

using Buitenzorg.App;
using Buitenzorg.UI;

namespace MTaman;

/// <summary>Palette: an evening garden -- deep teal ground, lantern amber, leaf green.</summary>
public static class Pal
{
    public const uint Night = 0xFF0E2A2E, NightTop = 0xFF143C40, Deep = 0xFF0A1F22;
    public const uint Panel = 0xFF173F44, PanelHi = 0xFF1F5157, Line = 0xFF2C6A70;
    public const uint Text = 0xFFF3F1E7, Dim = 0xFFA9C4BF, Faint = 0xFF6F918C;
    public const uint Lantern = 0xFFF2B544, Leaf = 0xFF7CC4A4, Berry = 0xFFE5735F, Sky = 0xFF7FB8E6, Lilac = 0xFFB79CE8;
}

public enum Renderer { Skia, Drawing }

public abstract class Scene
{
    public TamanApp App;
    public virtual string Title => "";
    public virtual uint Accent => Pal.Lantern;
    public float Time;
    protected readonly List<Btn> Buttons = new();

    public virtual void Enter() { }
    public virtual void Leave() { }
    public virtual void Update(float dt) { }
    public abstract void Render(IGfx g);
    public virtual void Down(float x, float y) { }
    public virtual void Move(float x, float y) { }
    public virtual void Up(float x, float y) { }
    public virtual void Key(char k) { }

    /// <summary>Buttons first; a press that lands on one is consumed.</summary>
    internal bool PressButtons(float x, float y)
    {
        for (int i = Buttons.Count - 1; i >= 0; i--)
            if (Buttons[i].Enabled && Buttons[i].Hit(x, y)) { Buttons[i].Action(); return true; }
        return false;
    }

    protected void DrawButtons(IGfx g)
    {
        foreach (var b in Buttons) b.Draw(g);
    }

    /// <summary>The common header: back arrow, title, and the renderer chip.</summary>
    protected void Header(IGfx g, string subtitle = null)
    {
        g.GradientRect(0, 0, g.Width, 44, Pal.NightTop, Pal.Night);
        g.Line(0, 44, g.Width, 44, Col.A(Accent, 120), 2);
        if (this is not MenuScene)
        {
            g.FillRound(8, 8, 28, 28, 8, Pal.Panel);
            g.FillPoly(new float[] { 26, 14, 26, 30, 15, 22 }, Pal.Text);
        }
        float tx = this is MenuScene ? 14 : 46;
        g.Text(Title, tx, 9, 18, Pal.Text, true);
        if (subtitle != null) g.Text(subtitle, tx + g.TextWidth(Title, 18, true) + 10, 14, 13, Pal.Dim);
        Ui.RendererChip(g, App);
    }

    protected bool BackHit(float x, float y) => this is not MenuScene && x < 44 && y < 44;
}

public sealed class Btn
{
    public float X, Y, W, H;
    public string Label;
    public uint Color;
    public Action Action;
    public bool Enabled = true;
    public bool Primary;

    public Btn(float x, float y, float w, float h, string label, uint color, Action action, bool primary = false)
    {
        X = x; Y = y; W = w; H = h; Label = label; Color = color; Action = action; Primary = primary;
    }

    public bool Hit(float x, float y) => x >= X && x < X + W && y >= Y && y < Y + H;

    public void Draw(IGfx g)
    {
        uint top = Enabled ? Col.Mix(Color, 0xFFFFFFFF, 0.15f) : Pal.Panel;
        uint bottom = Enabled ? Col.Shade(Color, 0.8f) : Pal.Panel;
        if (!Primary) { top = Pal.PanelHi; bottom = Pal.Panel; }
        g.GradientRound(X, Y, W, H, 9, top, bottom);
        if (!Primary) g.StrokeRound(X + 0.5f, Y + 0.5f, W - 1, H - 1, 9, Col.A(Color, 200), 1.5f);
        g.Text(Label, X + W / 2, Y + (H - 14) / 2 - 1, 14, Enabled ? (Primary ? 0xFF10282B : Pal.Text) : Pal.Faint, true, 1);
    }
}

public static class Ui
{
    public static float ChipX(IGfx g) => g.Width - 150;

    /// <summary>The renderer chip at the top right: a two-segment switch.</summary>
    public static void RendererChip(IGfx g, TamanApp app)
    {
        float x = ChipX(g), y = 9, w = 140, h = 26;
        g.FillRound(x, y, w, h, 13, Pal.Deep);
        bool skia = app.Renderer == Renderer.Skia;
        g.FillRound(skia ? x + 2 : x + 66, y + 2, skia ? 62 : 72, h - 4, 11, skia ? Pal.Lilac : Pal.Sky);
        g.Text("Skia", x + 33, y + 5, 12, skia ? 0xFF10282B : Pal.Dim, true, 1);
        g.Text("Drawing", x + 102, y + 5, 12, !skia ? 0xFF10282B : Pal.Dim, true, 1);
    }

    public static bool ChipHit(IGfx g, float px, float py) => px >= ChipX(g) && px < ChipX(g) + 140 && py >= 9 && py < 35;

    public static void Bar(IGfx g, float x, float y, float w, float h, float v, uint c, string label)
    {
        g.FillRound(x, y, w, h, h / 2, Pal.Deep);
        float f = Math.Clamp(v / 100f, 0, 1);
        if (f > 0.02f) g.FillRound(x, y, Math.Max(h, w * f), h, h / 2, v < 25 ? Pal.Berry : c);
        if (label != null) g.Text(label, x, y - 15, 11, Pal.Dim);
    }

    /// <summary>A small set of icons drawn from shapes (no font glyphs needed).</summary>
    public static void Icon(IGfx g, string kind, float cx, float cy, float s, uint c)
    {
        switch (kind)
        {
            case "star":
                {
                    var p = new float[20];
                    for (int i = 0; i < 10; i++)
                    {
                        double a = -Math.PI / 2 + i * Math.PI / 5;
                        float r = i % 2 == 0 ? s : s * 0.45f;
                        p[i * 2] = cx + r * (float)Math.Cos(a); p[i * 2 + 1] = cy + r * (float)Math.Sin(a);
                    }
                    g.FillPoly(p, c);
                    break;
                }
            case "heart":
                g.FillCircle(cx - s * 0.45f, cy - s * 0.2f, s * 0.5f, c);
                g.FillCircle(cx + s * 0.45f, cy - s * 0.2f, s * 0.5f, c);
                g.FillPoly(new[] { cx - s * 0.93f, cy, cx + s * 0.93f, cy, cx, cy + s }, c);
                break;
            case "leaf":
                g.FillPoly(new[] { cx, cy - s, cx + s * 0.75f, cy - s * 0.1f, cx, cy + s, cx - s * 0.75f, cy - s * 0.1f }, c);
                g.Line(cx, cy - s * 0.7f, cx, cy + s * 0.9f, Col.Shade(c, 0.6f), Math.Max(1, s / 8));
                break;
            case "sun":
                g.FillCircle(cx, cy, s * 0.55f, c);
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    g.Line(cx + (float)Math.Cos(a) * s * 0.72f, cy + (float)Math.Sin(a) * s * 0.72f, cx + (float)Math.Cos(a) * s, cy + (float)Math.Sin(a) * s, c, Math.Max(1.5f, s / 7));
                }
                break;
            case "moon":
                g.FillCircle(cx, cy, s * 0.8f, c);
                g.FillCircle(cx + s * 0.35f, cy - s * 0.25f, s * 0.65f, Pal.Panel);
                break;
            case "drop":
                g.FillCircle(cx, cy + s * 0.25f, s * 0.6f, c);
                g.FillPoly(new[] { cx - s * 0.52f, cy, cx, cy - s, cx + s * 0.52f, cy }, c);
                break;
            case "flower":
                for (int i = 0; i < 5; i++)
                {
                    double a = i * Math.PI * 2 / 5;
                    g.FillCircle(cx + (float)Math.Cos(a) * s * 0.5f, cy + (float)Math.Sin(a) * s * 0.5f, s * 0.38f, c);
                }
                g.FillCircle(cx, cy, s * 0.3f, Pal.Lantern);
                break;
            case "fish":
                g.FillEllipse(cx - s * 0.15f, cy, s * 0.65f, s * 0.4f, c);
                g.FillPoly(new[] { cx + s * 0.4f, cy, cx + s, cy - s * 0.45f, cx + s, cy + s * 0.45f }, c);
                g.FillCircle(cx - s * 0.45f, cy - s * 0.08f, s * 0.08f, Pal.Deep);
                break;
            default:
                g.FillCircle(cx, cy, s * 0.6f, c);
                break;
        }
    }
}

/// <summary>The app: settings, the scene stack, the renderer and its surface.</summary>
public sealed class TamanApp
{
    public const string Dir = "/disk/APPDATA/MTAMAN";
    public Renderer Renderer { get; private set; }
    public IGfx Gfx { get; private set; }
    public readonly Stack<Scene> Stack = new();
    public Scene Current => Stack.Count > 0 ? Stack.Peek() : null;
    public readonly Random Rng = new(20261213);
    public int Frames;
    public double LastFrameMs;

    int _w = 640, _h = 420;

    public TamanApp(Renderer renderer = Renderer.Skia, bool loadSettings = true)
    {
        Renderer = renderer;
        if (loadSettings)
        {
            string s = Store.Read("SET.TXT");
            if (s != null && s.Trim() == "drawing") Renderer = Renderer.Drawing;
        }
        Gfx = Make(Renderer, _w, _h);
    }

    /// <summary>The renderer's native library is missing on this host.</summary>
    public static bool Unavailable(Exception e)
    {
        for (Exception x = e; x != null; x = x.InnerException)
            if (x is PlatformNotSupportedException || x is DllNotFoundException) return true;
        return false;
    }

    public static bool CanUse(Renderer r)
    {
        try { (Make(r, 8, 8) as IDisposable)?.Dispose(); return true; }
        catch (Exception e) when (Unavailable(e)) { return false; }
    }

    static IGfx Make(Renderer r, int w, int h) => r == Renderer.Skia ? new SkiaGfx(w, h) : new DrawingGfx(w, h);

    public void Resize(int w, int h)
    {
        w = Math.Max(320, w); h = Math.Max(240, h);
        if (w == _w && h == _h) return;
        _w = w; _h = h;
        (Gfx as IDisposable)?.Dispose();
        Gfx = Make(Renderer, w, h);
        Current?.Enter();
    }

    public void SetRenderer(Renderer r, bool save = true)
    {
        if (r == Renderer) return;
        IGfx next;
        // a PC without the library (System.Drawing is GDI+, Windows only): keep what works
        try { next = Make(r, _w, _h); }
        catch (Exception e) when (Unavailable(e)) { return; }
        Renderer = r;
        (Gfx as IDisposable)?.Dispose();
        Gfx = next;
        if (save) Store.Write("SET.TXT", r == Renderer.Skia ? "skia" : "drawing");
        foreach (var s in Stack) s.Enter();
    }

    public void Toggle() => SetRenderer(Renderer == Renderer.Skia ? Renderer.Drawing : Renderer.Skia);

    public void Push(Scene s)
    {
        s.App = this;
        Stack.Push(s);
        s.Enter();
        Awake();
    }

    public void Pop()
    {
        if (Stack.Count <= 1) return;
        Stack.Pop().Leave();
        Current?.Enter();
        Awake();
    }

    /// <summary>No screensaver while a game or an animation is on screen.</summary>
    public bool Live;
    void Awake()
    {
        if (!Live) return;
        Session.KeepAwake(Current is GameScene || Current is ShowScene);
    }

    public void Tick(float dt)
    {
        var s = Current;
        if (s == null) return;
        s.Time += dt;
        s.Update(dt);
    }

    public void Render()
    {
        long t0 = Environment.TickCount64;
        Current?.Render(Gfx);
        Frames++;
        LastFrameMs = Environment.TickCount64 - t0;
    }

    public void Down(float x, float y)
    {
        var s = Current;
        if (s == null) return;
        if (Ui.ChipHit(Gfx, x, y)) { Toggle(); return; }
        if (s is not MenuScene && x < 44 && y < 44) { Pop(); return; }
        if (s.PressButtons(x, y)) return;
        s.Down(x, y);
    }

    public void Move(float x, float y) => Current?.Move(x, y);
    public void Up(float x, float y) => Current?.Up(x, y);

    public void Key(char k)
    {
        if (k == Keys.Escape || k == Keys.Backspace) { Pop(); return; }
        if (k == Keys.F2) { Toggle(); return; }
        Current?.Key(k);
    }
}

/// <summary>Small text files under /disk/APPDATA/MTAMAN (in memory off the device).</summary>
public static class Store
{
    public static string Read(string name)
    {
        try
        {
            string p = TamanApp.Dir + "/" + name;
            return Files.GetInfo(p) != null ? Files.ReadAllText(p) : null;
        }
        catch { return null; }
    }

    public static void Write(string name, string text)
    {
        try
        {
            if (Files.GetInfo("/disk/APPDATA") == null) Files.CreateDirectory("/disk/APPDATA");
            if (Files.GetInfo(TamanApp.Dir) == null) Files.CreateDirectory(TamanApp.Dir);
            Files.WriteAllText(TamanApp.Dir + "/" + name, text);
        }
        catch { }
    }

    public static void Delete(string name)
    {
        try { Files.Delete(TamanApp.Dir + "/" + name); } catch { }
    }
}

/// <summary>The Buitenzorg.UI control that shows the renderer's surface and
/// feeds it input. The scene draws into the surface; the control presents it
/// with one image copy (DrawingContext.DrawImage).</summary>
public sealed class Stage : Control
{
    public readonly TamanApp App;
    public Stage(TamanApp app) { App = app; Focusable = true; }

    protected override Size MeasureOverride(Size available) => new Size(Math.Max(320, available.Width), Math.Max(240, available.Height));

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        App.Resize(b.Width, b.Height);
        App.Render();
        dc.DrawImage(App.Gfx.Surface, b.X, b.Y);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        App.Down(e.X - Bounds.X, e.Y - Bounds.Y);
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        App.Move(e.X - Bounds.X, e.Y - Bounds.Y);
        base.OnPointerMoved(e);
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        App.Up(e.X - Bounds.X, e.Y - Bounds.Y);
        base.OnPointerReleased(e);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        App.Key(e.Key);
        e.Handled = true;
        InvalidateVisual();
    }
}
