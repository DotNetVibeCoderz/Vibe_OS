// The two renderers. Every scene draws through IGfx; the user picks which
// library is behind it. Each implementation is written the way that library
// is meant to be used (System.Drawing: Graphics + brushes + pens + paths;
// SkiaSharp: SKCanvas + SKPaint + shaders), so the app exercises both APIs
// for real rather than a common subset.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using SkiaSharp;

namespace MTaman;

/// <summary>A small low-resolution pixel canvas (plasma, fire), scaled up when drawn.</summary>
public interface IPixels
{
    int W { get; }
    int H { get; }
    void Set(int x, int y, uint argb);
}

public interface IGfx
{
    string Name { get; }
    int Width { get; }
    int Height { get; }
    /// <summary>The image to present: a System.Drawing.Bitmap or an SKBitmap.</summary>
    object Surface { get; }
    uint GetPixel(int x, int y);

    void Clear(uint c);
    void FillRect(float x, float y, float w, float h, uint c);
    void StrokeRect(float x, float y, float w, float h, uint c, float width);
    void FillRound(float x, float y, float w, float h, float r, uint c);
    void StrokeRound(float x, float y, float w, float h, float r, uint c, float width);
    void FillCircle(float cx, float cy, float r, uint c);
    void StrokeCircle(float cx, float cy, float r, uint c, float width);
    void FillEllipse(float cx, float cy, float rx, float ry, uint c);
    void Line(float x1, float y1, float x2, float y2, uint c, float width);
    void FillPoly(float[] xy, uint c);
    void StrokePoly(float[] xy, uint c, float width, bool closed);
    void Arc(float cx, float cy, float r, float startDeg, float sweepDeg, uint c, float width);
    void GradientRect(float x, float y, float w, float h, uint top, uint bottom);
    void GradientRound(float x, float y, float w, float h, float r, uint top, uint bottom);
    void Glow(float cx, float cy, float r, uint inner, uint outer);
    /// <summary>Text with its top at y; align 0 left, 1 centre, 2 right of x.</summary>
    void Text(string s, float x, float y, float size, uint c, bool bold = false, int align = 0);
    float TextWidth(string s, float size, bool bold = false);
    void Push();
    void Pop();
    void Translate(float x, float y);
    void Rotate(float degrees);
    void Scale(float sx, float sy);
    IPixels CreatePixels(int w, int h);
    void DrawPixels(IPixels p, float x, float y, float w, float h, bool smooth);
}

public static class Col
{
    public static uint A(uint c, int alpha) => (uint)(Math.Clamp(alpha, 0, 255) << 24) | (c & 0xFFFFFF);
    public static uint Rgb(int r, int g, int b) => 0xFF000000 | (uint)(Math.Clamp(r, 0, 255) << 16 | Math.Clamp(g, 0, 255) << 8 | Math.Clamp(b, 0, 255));
    public static uint Mix(uint a, uint b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        int L(int s) => (int)(((a >> s) & 0xFF) + ((((b >> s) & 0xFF) - (float)((a >> s) & 0xFF)) * t));
        return (uint)(L(24) << 24 | L(16) << 16 | L(8) << 8 | L(0));
    }
    public static uint Shade(uint c, float k) => Rgb((int)(((c >> 16) & 0xFF) * k), (int)(((c >> 8) & 0xFF) * k), (int)((c & 0xFF) * k)) & 0x00FFFFFF | (c & 0xFF000000);
    /// <summary>Hue 0..360 to an opaque colour (full saturation and value).</summary>
    public static uint Hue(float h, float v = 1f)
    {
        h = ((h % 360) + 360) % 360 / 60f;
        float x = 1 - Math.Abs(h % 2 - 1);
        float r, g, b;
        if (h < 1) { r = 1; g = x; b = 0; }
        else if (h < 2) { r = x; g = 1; b = 0; }
        else if (h < 3) { r = 0; g = 1; b = x; }
        else if (h < 4) { r = 0; g = x; b = 1; }
        else if (h < 5) { r = x; g = 0; b = 1; }
        else { r = 1; g = 0; b = x; }
        return Rgb((int)(r * 255 * v), (int)(g * 255 * v), (int)(b * 255 * v));
    }
}

// ---------------------------------------------------------------- System.Drawing

public sealed class DrawingGfx : IGfx, IDisposable
{
    readonly Bitmap _bmp;
    readonly Graphics _g;
    readonly Stack<GraphicsState> _states = new();
    readonly Dictionary<int, Font> _fonts = new();
    readonly StringFormat _fmt = StringFormat.GenericTypographic;

    public DrawingGfx(int w, int h)
    {
        _bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        _g = Graphics.FromImage(_bmp);
        _g.SmoothingMode = SmoothingMode.AntiAlias;
        _g.TextRenderingHint = TextRenderingHint.AntiAlias;
        _g.InterpolationMode = InterpolationMode.NearestNeighbor;
        _g.PixelOffsetMode = PixelOffsetMode.Half;
    }

    public string Name => "System.Drawing";
    public int Width => _bmp.Width;
    public int Height => _bmp.Height;
    public object Surface => _bmp;
    public uint GetPixel(int x, int y) => (uint)_bmp.GetPixel(x, y).ToArgb();

    static Color C(uint c) => Color.FromArgb(unchecked((int)c));
    static SolidBrush B(uint c) => new SolidBrush(C(c));
    static Pen P(uint c, float w) => new Pen(C(c), w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        r = Math.Max(0.5f, Math.Min(r, Math.Min(w, h) / 2));
        float d = 2 * r;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static PointF[] Points(float[] xy)
    {
        var p = new PointF[xy.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
        return p;
    }

    Font F(float size, bool bold)
    {
        int key = (int)(size * 10) * 2 + (bold ? 1 : 0);
        if (!_fonts.TryGetValue(key, out var f))
            _fonts[key] = f = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        return f;
    }

    public void Clear(uint c) => _g.Clear(C(c));
    public void FillRect(float x, float y, float w, float h, uint c) { using var b = B(c); _g.FillRectangle(b, x, y, w, h); }
    public void StrokeRect(float x, float y, float w, float h, uint c, float width) { using var p = P(c, width); _g.DrawRectangle(p, x, y, w, h); }
    public void FillRound(float x, float y, float w, float h, float r, uint c) { using var b = B(c); using var path = Round(x, y, w, h, r); _g.FillPath(b, path); }
    public void StrokeRound(float x, float y, float w, float h, float r, uint c, float width) { using var p = P(c, width); using var path = Round(x, y, w, h, r); _g.DrawPath(p, path); }
    public void FillCircle(float cx, float cy, float r, uint c) { using var b = B(c); _g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r); }
    public void StrokeCircle(float cx, float cy, float r, uint c, float width) { using var p = P(c, width); _g.DrawEllipse(p, cx - r, cy - r, 2 * r, 2 * r); }
    public void FillEllipse(float cx, float cy, float rx, float ry, uint c) { using var b = B(c); _g.FillEllipse(b, cx - rx, cy - ry, 2 * rx, 2 * ry); }
    public void Line(float x1, float y1, float x2, float y2, uint c, float width) { using var p = P(c, width); _g.DrawLine(p, x1, y1, x2, y2); }
    public void FillPoly(float[] xy, uint c) { if (xy.Length < 6) return; using var b = B(c); _g.FillPolygon(b, Points(xy)); }
    public void StrokePoly(float[] xy, uint c, float width, bool closed)
    {
        if (xy.Length < 4) return;
        using var p = P(c, width);
        if (closed) _g.DrawPolygon(p, Points(xy)); else _g.DrawLines(p, Points(xy));
    }
    public void Arc(float cx, float cy, float r, float startDeg, float sweepDeg, uint c, float width) { using var p = P(c, width); _g.DrawArc(p, cx - r, cy - r, 2 * r, 2 * r, startDeg, sweepDeg); }
    public void GradientRect(float x, float y, float w, float h, uint top, uint bottom)
    {
        if (w <= 0 || h <= 0) return;
        using var b = new LinearGradientBrush(new RectangleF(x, y, w, h + 1), C(top), C(bottom), LinearGradientMode.Vertical) { WrapMode = WrapMode.TileFlipXY };
        _g.FillRectangle(b, x, y, w, h);
    }
    public void GradientRound(float x, float y, float w, float h, float r, uint top, uint bottom)
    {
        if (w <= 0 || h <= 0) return;
        using var b = new LinearGradientBrush(new RectangleF(x, y, w, h + 1), C(top), C(bottom), LinearGradientMode.Vertical) { WrapMode = WrapMode.TileFlipXY };
        using var path = Round(x, y, w, h, r);
        _g.FillPath(b, path);
    }
    public void Glow(float cx, float cy, float r, uint inner, uint outer)
    {
        if (r <= 0) return;
        using var path = new GraphicsPath();
        path.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
        using var b = new PathGradientBrush(path) { CenterColor = C(inner), SurroundColors = new[] { C(outer) }, CenterPoint = new PointF(cx, cy) };
        _g.FillPath(b, path);
    }
    public void Text(string s, float x, float y, float size, uint c, bool bold = false, int align = 0)
    {
        if (string.IsNullOrEmpty(s)) return;
        var f = F(size, bold);
        if (align != 0)
        {
            float w = _g.MeasureString(s, f, PointF.Empty, _fmt).Width;
            x -= align == 1 ? w / 2 : w;
        }
        using var b = B(c);
        _g.DrawString(s, f, b, x, y, _fmt);
    }
    public float TextWidth(string s, float size, bool bold = false) => string.IsNullOrEmpty(s) ? 0 : _g.MeasureString(s, F(size, bold), PointF.Empty, _fmt).Width;
    public void Push() => _states.Push(_g.Save());
    public void Pop() { if (_states.Count > 0) _g.Restore(_states.Pop()); }
    public void Translate(float x, float y) => _g.TranslateTransform(x, y);
    public void Rotate(float degrees) => _g.RotateTransform(degrees);
    public void Scale(float sx, float sy) => _g.ScaleTransform(sx, sy);

    sealed class Px : IPixels
    {
        public readonly Bitmap Bmp;
        public Px(int w, int h) { Bmp = new Bitmap(w, h); }
        public int W => Bmp.Width;
        public int H => Bmp.Height;
        public void Set(int x, int y, uint argb) => Bmp.SetPixel(x, y, Color.FromArgb(unchecked((int)argb)));
    }
    public IPixels CreatePixels(int w, int h) => new Px(w, h);
    public void DrawPixels(IPixels p, float x, float y, float w, float h, bool smooth)
    {
        var keep = _g.InterpolationMode;
        _g.InterpolationMode = smooth ? InterpolationMode.Bilinear : InterpolationMode.NearestNeighbor;
        _g.DrawImage(((Px)p).Bmp, new RectangleF(x, y, w, h));
        _g.InterpolationMode = keep;
    }

    public void Dispose() { _g.Dispose(); _bmp.Dispose(); }
}

// ---------------------------------------------------------------- SkiaSharp

public sealed class SkiaGfx : IGfx, IDisposable
{
    /// <summary>Draw with the GPU where Skia finds one (GRContext).</summary>
    public static bool AllowGpu = true;

    readonly SKBitmap _bmp;            // drawn by the CPU, or
    readonly GRContext _gpu;           // by the GPU: a surface of its context
    readonly SKSurface _surface;
    readonly SKCanvas _canvas;
    SKBitmap _shot;                    // the GPU's picture brought back, for GetPixel
    readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    readonly SKPaint _stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
    readonly Dictionary<int, SKFont> _fonts = new();
    readonly SKTypeface _regular = SKTypeface.FromFamilyName("Segoe UI");
    readonly SKTypeface _bold = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);

    public SkiaGfx(int w, int h)
    {
        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        Width = w; Height = h;
        // null without a GPU, and on a PC, where it needs an OpenGL window
        if (AllowGpu) _gpu = GRContext.CreateGl();
        if (_gpu != null) _surface = SKSurface.Create(_gpu, true, info);
        if (_surface != null) { _canvas = _surface.Canvas; return; }
        _bmp = new SKBitmap(info);
        _canvas = new SKCanvas(_bmp);
    }

    SKCanvas _c
    {
        get
        {
            if (_shot != null) { _shot.Dispose(); _shot = null; }
            return _canvas;
        }
    }
    public bool OnGpu => _surface != null;
    /// <summary>What is drawn, as a bitmap.</summary>
    public SKBitmap Bitmap
    {
        get
        {
            if (_bmp != null) return _bmp;
            if (_shot != null) return _shot;
            using var img = _surface.Snapshot();
            return _shot = SKBitmap.FromImage(img);
        }
    }

    public string Name => "SkiaSharp";
    public int Width { get; }
    public int Height { get; }
    public object Surface => (object)_surface ?? _bmp;
    public uint GetPixel(int x, int y) => (uint)Bitmap.GetPixel(x, y);

    SKPaint Fill(uint c) { _fill.Shader = null; _fill.Color = new SKColor(c); return _fill; }
    SKPaint Stroke(uint c, float w) { _stroke.Color = new SKColor(c); _stroke.StrokeWidth = w; return _stroke; }

    SKFont F(float size, bool bold)
    {
        int key = (int)(size * 10) * 2 + (bold ? 1 : 0);
        if (!_fonts.TryGetValue(key, out var f)) _fonts[key] = f = new SKFont(bold ? _bold : _regular, size) { Edging = SKFontEdging.Antialias };
        return f;
    }

    static SKPath Poly(float[] xy, bool close)
    {
        var p = new SKPath();
        p.MoveTo(xy[0], xy[1]);
        for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(xy[i], xy[i + 1]);
        if (close) p.Close();
        return p;
    }

    public void Clear(uint c) => _c.Clear(new SKColor(c));
    public void FillRect(float x, float y, float w, float h, uint c) => _c.DrawRect(x, y, w, h, Fill(c));
    public void StrokeRect(float x, float y, float w, float h, uint c, float width) => _c.DrawRect(x, y, w, h, Stroke(c, width));
    public void FillRound(float x, float y, float w, float h, float r, uint c) => _c.DrawRoundRect(x, y, w, h, r, r, Fill(c));
    public void StrokeRound(float x, float y, float w, float h, float r, uint c, float width) => _c.DrawRoundRect(x, y, w, h, r, r, Stroke(c, width));
    public void FillCircle(float cx, float cy, float r, uint c) => _c.DrawCircle(cx, cy, r, Fill(c));
    public void StrokeCircle(float cx, float cy, float r, uint c, float width) => _c.DrawCircle(cx, cy, r, Stroke(c, width));
    public void FillEllipse(float cx, float cy, float rx, float ry, uint c) => _c.DrawOval(cx, cy, rx, ry, Fill(c));
    public void Line(float x1, float y1, float x2, float y2, uint c, float width) => _c.DrawLine(x1, y1, x2, y2, Stroke(c, width));
    public void FillPoly(float[] xy, uint c) { if (xy.Length < 6) return; using var p = Poly(xy, true); _c.DrawPath(p, Fill(c)); }
    public void StrokePoly(float[] xy, uint c, float width, bool closed) { if (xy.Length < 4) return; using var p = Poly(xy, closed); _c.DrawPath(p, Stroke(c, width)); }
    public void Arc(float cx, float cy, float r, float startDeg, float sweepDeg, uint c, float width) =>
        _c.DrawArc(new SKRect(cx - r, cy - r, cx + r, cy + r), startDeg, sweepDeg, false, Stroke(c, width));
    public void GradientRect(float x, float y, float w, float h, uint top, uint bottom)
    {
        using var shader = SKShader.CreateLinearGradient(new SKPoint(x, y), new SKPoint(x, y + h), new[] { new SKColor(top), new SKColor(bottom) }, SKShaderTileMode.Clamp);
        _fill.Shader = shader; _fill.Color = SKColors.White;
        _c.DrawRect(x, y, w, h, _fill);
        _fill.Shader = null;
    }
    public void GradientRound(float x, float y, float w, float h, float r, uint top, uint bottom)
    {
        using var shader = SKShader.CreateLinearGradient(new SKPoint(x, y), new SKPoint(x, y + h), new[] { new SKColor(top), new SKColor(bottom) }, SKShaderTileMode.Clamp);
        _fill.Shader = shader; _fill.Color = SKColors.White;
        _c.DrawRoundRect(x, y, w, h, r, r, _fill);
        _fill.Shader = null;
    }
    public void Glow(float cx, float cy, float r, uint inner, uint outer)
    {
        if (r <= 0) return;
        using var shader = SKShader.CreateRadialGradient(new SKPoint(cx, cy), r, new[] { new SKColor(inner), new SKColor(outer) }, SKShaderTileMode.Clamp);
        _fill.Shader = shader; _fill.Color = SKColors.White;
        _c.DrawCircle(cx, cy, r, _fill);
        _fill.Shader = null;
    }
    public void Text(string s, float x, float y, float size, uint c, bool bold = false, int align = 0)
    {
        if (string.IsNullOrEmpty(s)) return;
        var f = F(size, bold);
        float baseline = y - f.Metrics.Ascent;
        _c.DrawText(s, x, baseline, align == 1 ? SKTextAlign.Center : align == 2 ? SKTextAlign.Right : SKTextAlign.Left, f, Fill(c));
    }
    public float TextWidth(string s, float size, bool bold = false) => string.IsNullOrEmpty(s) ? 0 : F(size, bold).MeasureText(s);
    public void Push() => _c.Save();
    public void Pop() => _c.Restore();
    public void Translate(float x, float y) => _c.Translate(x, y);
    public void Rotate(float degrees) => _c.RotateDegrees(degrees);
    public void Scale(float sx, float sy) => _c.Scale(sx, sy);

    sealed class Px : IPixels
    {
        public readonly SKBitmap Bmp;
        public Px(int w, int h) { Bmp = new SKBitmap(w, h); }
        public int W => Bmp.Width;
        public int H => Bmp.Height;
        public void Set(int x, int y, uint argb) => Bmp.SetPixel(x, y, new SKColor(argb));
    }
    public IPixels CreatePixels(int w, int h) => new Px(w, h);
    public void DrawPixels(IPixels p, float x, float y, float w, float h, bool smooth)
    {
        using var img = SKImage.FromBitmap(((Px)p).Bmp);
        var sampling = smooth ? new SKSamplingOptions(SKFilterMode.Linear) : new SKSamplingOptions(SKFilterMode.Nearest);
        _c.DrawImage(img, new SKRect(x, y, x + w, y + h), sampling);
    }

    public void Dispose() { _shot?.Dispose(); if (_bmp != null) _canvas.Dispose(); _surface?.Dispose(); _bmp?.Dispose(); _gpu?.Dispose(); _fill.Dispose(); _stroke.Dispose(); }
}
