using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Buitenzorg.Avalonia;

public static class AppBuilderExtensions
{
    /// <summary>
    /// The Buitenzorg platform: Skia rendering into a headless framebuffer that
    /// <see cref="BuitenzorgHost"/> shows in a Buitenzorg window.
    /// <code>
    /// AppBuilder.Configure&lt;App&gt;().UseBuitenzorg().SetupWithoutStarting();
    /// BuitenzorgHost.Run(new MainWindow());
    /// </code>
    /// </summary>
    public static AppBuilder UseBuitenzorg(this AppBuilder builder) =>
        builder.UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            // Popups (ComboBox drop-downs, menus, flyouts, tooltips) are drawn
            // in the window's overlay layer: the headless platform would give
            // each one a window of its own, which a Buitenzorg window does not show.
            .AfterSetup(_ => OverlayPopups());

    /// <summary>An application style that puts every Popup in the overlay layer.</summary>
    static void OverlayPopups()
    {
        var app = global::Avalonia.Application.Current;
        if (app == null) return;
        var style = new global::Avalonia.Styling.Style(x => global::Avalonia.Styling.Selectors.OfType<global::Avalonia.Controls.Primitives.Popup>(x));
        style.Setters.Add(new global::Avalonia.Styling.Setter(global::Avalonia.Controls.Primitives.Popup.ShouldUseOverlayLayerProperty, true));
        app.Styles.Add(style);
    }
}

/// <summary>
/// Hosts one Avalonia <see cref="Window"/> in a Buitenzorg window: events in,
/// frames out. On the device <see cref="Run"/> is the app's main loop; off it
/// (or in a self-test) <see cref="Attach"/> gives a host whose input methods
/// drive the window like the OS would.
/// </summary>
public sealed class BuitenzorgHost
{
    readonly Window _window;
    readonly int _os;           // Buitenzorg window id, 0 = none (headless)
    int _width, _height;
    int[] _pixels = Array.Empty<int>();
    bool _closed;
    bool _leftDown;
    Point _pointer;

    /// <summary>Frames presented so far.</summary>
    public int Frames { get; private set; }
    /// <summary>Events taken from the Buitenzorg window so far.</summary>
    public int Events { get; private set; }
    public Window Window => _window;
    public bool IsClosed => _closed;

    BuitenzorgHost(Window window, bool osWindow)
    {
        _window = window;
        _width = Math.Max(1, (int)Math.Round(double.IsNaN(window.Width) ? 640 : window.Width));
        _height = Math.Max(1, (int)Math.Round(double.IsNaN(window.Height) ? 480 : window.Height));
        window.Width = _width;
        window.Height = _height;
        window.Closed += (_, _) => _closed = true;
        window.Show();
        if (osWindow && Native.Present)
        {
            // Client-size window (flags bit 0), resizable, close events opted in.
            _os = Native.WinCreateEx(window.Title ?? "Avalonia", _width, _height, 1);
            if (_os != 0)
            {
                try { Native.WinCtl(6 | ((long)_os << 8), 1); } catch (Exception) { }  // RESIZABLE
                try { Native.WinCtl(8 | ((long)_os << 8), 1); } catch (Exception) { }  // CLOSE_EVENTS
                try { Native.WinCtl(11 | ((long)_os << 8), 1); } catch (Exception) { } // BUTTONS
            }
        }
        Render();
    }

    /// <summary>A host without a Buitenzorg window: for tests, on or off the device.</summary>
    public static BuitenzorgHost Attach(Window window) => new BuitenzorgHost(window, osWindow: false);

    /// <summary>
    /// Shows <paramref name="window"/> in a Buitenzorg window and runs until it
    /// is closed (its close button, <c>Window.Close()</c>, or Esc when
    /// <paramref name="escapeCloses"/>). When the session is not interactive
    /// (the boot self-tests) it renders one frame and returns.
    /// </summary>
    public static int Run(Window window, bool escapeCloses = false)
    {
        var host = new BuitenzorgHost(window, osWindow: true);
        bool interactive = Native.Present && Native.IsInteractive() != 0;
        if (!interactive) return 0;
        host._escapeCloses = escapeCloses;
        while (!host._closed)
        {
            bool busy = host.Step();
            if (!busy) Thread.Sleep(15);
        }
        return 0;
    }

    bool _escapeCloses;

    /// <summary>One turn of the loop: take the window's events, run Avalonia's
    /// jobs and render. Returns whether anything happened.</summary>
    public bool Step()
    {
        bool any = PumpOsEvents();
        Dispatcher.UIThread.RunJobs();
        Render();
        return any;
    }

    bool PumpOsEvents()
    {
        if (_os == 0) return false;
        bool any = false;
        for (int n = 0; n < 64; n++)
        {
            long ev = Native.WinEvent(_os);
            if (ev == 0) break;
            any = true;
            Events++;
            int kind = (int)((ev >> 56) & 0xFF);
            int x = (short)(ev & 0xFFFF), y = (short)((ev >> 16) & 0xFFFF);
            switch (kind)
            {
                case 1: PointerMove(x, y); break;
                case 2: PointerDown(x, y); break;
                case 3: PointerUp(x, y); break;
                case 5: Wheel(x, y, (short)((ev >> 40) & 0xFFFF)); break;
                case 6: Resize(x, y); break;
                case 8: _window.Close(); break;
                case 14: case 15: // BUTTON_DOWN / BUTTON_UP
                    OtherButton(((ev >> 32) & 0xFF) == 4 ? MouseButton.Middle : MouseButton.Right, kind == 14, x, y);
                    break;
            }
        }
        for (int n = 0; n < 64; n++)
        {
            int k = Native.KeyRead();
            if (k == 0) break;
            any = true;
            Events++;
            Key((char)k);
        }
        return any;
    }

    // -- input (also the test API) ------------------------------------------------

    RawInputModifiers Buttons => (_leftDown ? RawInputModifiers.LeftMouseButton : RawInputModifiers.None) | _otherDown;
    RawInputModifiers _otherDown;

    /// <summary>The right or the middle button (a right click opens an Avalonia ContextMenu / ContextFlyout).</summary>
    public void OtherButton(MouseButton button, bool down, double x, double y)
    {
        _pointer = new Point(x, y);
        var flag = button == MouseButton.Middle ? RawInputModifiers.MiddleMouseButton : RawInputModifiers.RightMouseButton;
        _window.MouseMove(_pointer, Buttons);
        if (down) { _window.MouseDown(_pointer, button, Buttons); _otherDown |= flag; }
        else { _otherDown &= ~flag; _window.MouseUp(_pointer, button, Buttons); }
    }

    /// <summary>A right click on the centre of <paramref name="control"/>.</summary>
    public void RightClick(Control control)
    {
        var at = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), _window)
                 ?? throw new InvalidOperationException("the control is not in this window");
        OtherButton(MouseButton.Right, true, at.X, at.Y);
        OtherButton(MouseButton.Right, false, at.X, at.Y);
        Dispatcher.UIThread.RunJobs();
    }

    public void PointerMove(double x, double y)
    {
        _pointer = new Point(x, y);
        _window.MouseMove(_pointer, Buttons);
    }

    public void PointerDown(double x, double y)
    {
        _pointer = new Point(x, y);
        _window.MouseMove(_pointer, Buttons);
        _window.MouseDown(_pointer, MouseButton.Left);
        _leftDown = true;
    }

    public void PointerUp(double x, double y)
    {
        _pointer = new Point(x, y);
        _leftDown = false;
        _window.MouseUp(_pointer, MouseButton.Left);
    }

    /// <summary>A click: down and up at one point.</summary>
    public void Click(double x, double y)
    {
        PointerDown(x, y);
        PointerUp(x, y);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks the centre of <paramref name="control"/>.</summary>
    public void Click(Control control)
    {
        var at = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), _window)
                 ?? throw new InvalidOperationException("the control is not in this window");
        Click(at.X, at.Y);
    }

    /// <summary>Wheel notches over a point; positive = away from the user (up).</summary>
    public void Wheel(double x, double y, int notches)
    {
        _pointer = new Point(x, y);
        _window.MouseWheel(_pointer, new Vector(0, notches), Buttons);
    }

    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0) return;
        _width = width;
        _height = height;
        _window.Width = width;
        _window.Height = height;
    }

    /// <summary>One key as the Buitenzorg keyboard delivers it: a character,
    /// a control character, or a navigation key (U+F700..).</summary>
    public void Key(char c)
    {
        var key = KeyOf(c);
        if (key == global::Avalonia.Input.Key.Escape && _escapeCloses)
        {
            _window.Close();
            return;
        }
        if (key != global::Avalonia.Input.Key.None)
        {
            var mods = c >= (char)1 && c <= (char)26 && c != '\t' && c != '\n' && c != '\r' && c != '\b'
                ? RawInputModifiers.Control : RawInputModifiers.None;
            _window.KeyPress(key, mods, PhysicalKey.None, null);
            _window.KeyRelease(key, mods, PhysicalKey.None, null);
        }
        if (c >= ' ' && c != (char)127 && (c < (char)0xF700 || c > (char)0xF8FF))
            _window.KeyTextInput(c.ToString());
    }

    /// <summary>Types a string, character by character.</summary>
    public void Type(string text)
    {
        foreach (char c in text) Key(c);
        Dispatcher.UIThread.RunJobs();
    }

    static Key KeyOf(char c) => c switch
    {
        '\n' or '\r' => global::Avalonia.Input.Key.Enter,
        '\t' => global::Avalonia.Input.Key.Tab,
        '\b' or (char)127 => global::Avalonia.Input.Key.Back,
        (char)27 => global::Avalonia.Input.Key.Escape,
        ' ' => global::Avalonia.Input.Key.Space,
        (char)0xF700 => global::Avalonia.Input.Key.Up,
        (char)0xF701 => global::Avalonia.Input.Key.Down,
        (char)0xF702 => global::Avalonia.Input.Key.Left,
        (char)0xF703 => global::Avalonia.Input.Key.Right,
        (char)0xF704 => global::Avalonia.Input.Key.Home,
        (char)0xF705 => global::Avalonia.Input.Key.End,
        (char)0xF706 => global::Avalonia.Input.Key.Delete,
        (char)0xF707 => global::Avalonia.Input.Key.PageUp,
        (char)0xF708 => global::Avalonia.Input.Key.PageDown,
        >= (char)0xF709 and <= (char)0xF714 => global::Avalonia.Input.Key.F1 + (c - (char)0xF709),
        >= (char)1 and <= (char)26 => global::Avalonia.Input.Key.A + (c - (char)1),   // Ctrl+letter
        >= 'a' and <= 'z' => global::Avalonia.Input.Key.A + (c - 'a'),
        >= 'A' and <= 'Z' => global::Avalonia.Input.Key.A + (c - 'A'),
        >= '0' and <= '9' => global::Avalonia.Input.Key.D0 + (c - '0'),
        _ => global::Avalonia.Input.Key.None,
    };

    // -- output -------------------------------------------------------------------

    /// <summary>Renders the window and, with a Buitenzorg window, presents the
    /// frame -- only when Avalonia actually drew a new one (an idle window
    /// presents nothing, so it does not keep recomposing the desktop).</summary>
    public void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var frame = NewestFrame();
        if (frame == null || ReferenceEquals(frame, LastFrame)) return;
        LastFrame = frame;
        Frames++;
        if (_os != 0) Present(frame);
    }

    static FieldInfo? _lastFrameField;

    /// <summary>The headless window's latest framebuffer (a new bitmap each
    /// time Avalonia renders); CaptureRenderedFrame would copy it.</summary>
    WriteableBitmap? NewestFrame()
    {
        var impl = _window.PlatformImpl;
        if (impl == null) return null;
        _lastFrameField ??= impl.GetType().GetField("_lastRenderedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        if (_lastFrameField?.GetValue(impl) is WriteableBitmap wb) return wb;
        return _window.CaptureRenderedFrame();
    }

    /// <summary>The last frame Avalonia rendered.</summary>
    public WriteableBitmap? LastFrame { get; private set; }

    /// <summary>On the device the frame's SKBitmap (RustBCL.Skia) holds its
    /// pixels as premultiplied RGBA words, which WinBlitRgba takes as they
    /// are: no managed copy at all.</summary>
    static bool TryRaw(WriteableBitmap frame, out int[] px, out int w, out int h)
    {
        px = Array.Empty<int>(); w = h = 0;
        try
        {
            // Bitmap.PlatformImpl (internal) is an IRef<IBitmapImpl>; Item is the impl.
            object? reference = typeof(Bitmap).GetProperty("PlatformImpl", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(frame);
            object? impl = reference?.GetType().GetProperty("Item")?.GetValue(reference);
            var bf = impl?.GetType().GetField("_bitmap", BindingFlags.Instance | BindingFlags.NonPublic);
            object? sk = bf?.GetValue(impl);
            var pf = sk?.GetType().GetField("Px", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (pf?.GetValue(sk) is not int[] raw) return false;
            // Pixels drawn through the frame's memory (Lock) are synced back first.
            sk!.GetType().GetMethod("NotifyPixelsChanged")?.Invoke(sk, null);
            w = frame.PixelSize.Width; h = frame.PixelSize.Height;
            if (raw.Length < w * h) return false;
            px = raw;
            return true;
        }
        catch (Exception) { return false; }
    }

    bool Present(WriteableBitmap frame)
    {
        if (TryRaw(frame, out int[] raw, out int rw, out int rh))
        {
            if (Native.WinBlitRgba(_os, 0, 0, rw, rh, raw, rw) != 0) return false;
            Native.WinPresent(_os);
            return true;
        }
        using var fb = frame.Lock();
        int w = fb.Size.Width, h = fb.Size.Height;
        if (_pixels.Length != w * h) _pixels = new int[w * h];
        // Rgba8888 / Bgra8888 rows into premultiplied RGBA words (R in the
        // low byte) for WinBlitRgba; a 32-bit stride equal to the width is one copy.
        if (fb.RowBytes == w * 4)
            Marshal.Copy(fb.Address, _pixels, 0, w * h);
        else
            for (int y = 0; y < h; y++)
                Marshal.Copy(fb.Address + y * fb.RowBytes, _pixels, y * w, w);
        if (fb.Format == global::Avalonia.Platform.PixelFormat.Bgra8888)
            for (int i = 0; i < _pixels.Length; i++)
            {
                int p = _pixels[i];
                _pixels[i] = (p & unchecked((int)0xFF00FF00)) | ((p >> 16) & 0xFF) | ((p & 0xFF) << 16);
            }
        if (Native.WinBlitRgba(_os, 0, 0, w, h, _pixels, w) != 0) return false;
        Native.WinPresent(_os);
        return true;
    }

    /// <summary>The colour (0xAARRGGBB) of one pixel of the last frame.</summary>
    public uint PixelAt(int x, int y)
    {
        var frame = LastFrame ?? throw new InvalidOperationException("nothing rendered yet");
        using var fb = frame.Lock();
        int p = Marshal.ReadInt32(fb.Address, y * fb.RowBytes + x * 4);
        uint v = unchecked((uint)p);
        if (fb.Format == global::Avalonia.Platform.PixelFormat.Bgra8888) return v;
        return (v & 0xFF00FF00) | ((v >> 16) & 0xFF) | ((v & 0xFF) << 16);
    }
}
