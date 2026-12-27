// The picture behind everything: the garden while one answers, the eight posters
// while the system is copied -- each drifts slowly and fades into the next -- and
// the stem along the bottom.

using System.Threading;
using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;

namespace MTanam;

public sealed class Scene : Control
{
    /// <summary>A picture made ready for this screen: a little larger than it, so it can drift.</summary>
    sealed class Shot { public int[] Px = Array.Empty<int>(); public int W, H; }

    const int DriftPercent = 7, SlideMs = 9000, FadeMs = 1100;

    public readonly Stem Stem = new();
    double _stemFrom, _stemTo;
    long _stemAt;

    int[] _frame = Array.Empty<int>();
    int _w, _h;
    Shot? _garden, _now, _next;
    bool _posters, _dirty = true;
    int _slide = -1;
    long _slideAt;
    Thread? _maker;
    volatile Shot? _made;
    public event Action<int>? SlideShown;
    /// <summary>Pictures shown one after the other so far.</summary>
    public int SlidesShown { get; private set; }
    /// <summary>Zero-based index of the currently displayed poster slide, or -1 before the first.</summary>
    public int CurrentSlide => _slide;
    /// <summary>Pause automatic slide cycling during installation (user can still browse manually).</summary>
    public bool Paused { get; set; }

    public static string Folder = "/disk/INSTALL/";

    public Scene() { IsHitTestVisible = false; }

    static long Now => Environment.TickCount64;

    // ---- making pictures ---------------------------------------------------

    static Shot Make(string name, int w, int h, bool poster)
    {
        int pw = poster ? w + w * DriftPercent / 100 : w, ph = poster ? h + h * DriftPercent / 100 : h;
        var shot = new Shot { W = pw, H = ph };
        var p = Picture.Load(Folder + name + ".JPG");
        if (p == null)
        {
            // no picture: a plain sky, dark at the foot
            shot.Px = new int[pw * ph];
            for (int y = 0; y < ph; y++) Array.Fill(shot.Px, unchecked((int)0xFF000000) | Color.Mix(0x1D4A44, Look.Night, y * 256 / ph), y * pw, pw);
            return shot;
        }
        shot.Px = Pixels.Cover(p.Pixels(), p.Width, p.Height, pw, ph);
        Shadow(shot.Px, pw, ph, poster);
        return shot;
    }

    /// <summary>Darken where text stands: the left half for the questions, the foot
    /// for a poster's title.</summary>
    static void Shadow(int[] px, int w, int h, bool poster)
    {
        var across = new int[w];
        for (int x = 0; x < w; x++)
        {
            double t = 1 - x / (w * (poster ? 0.85 : 0.70));
            across[x] = t <= 0 ? 0 : (int)(256 * Math.Min(1, t * 1.15));
        }
        for (int y = 0; y < h; y++)
        {
            // a poster is dark only below its middle
            double t = poster ? Math.Clamp((y / (double)h - 0.38) / 0.45, 0, 1) : 0.86;
            int k = (int)(t * (poster ? 215 : 190)), foot = (int)(Math.Clamp((y / (double)h - 0.80) / 0.2, 0, 1) * 150), row = y * w;
            if (k + foot == 0) continue;
            for (int x = 0; x < w; x++)
            {
                int a = Math.Min(236, (k * across[x] >> 8) + foot), p = px[row + x];
                px[row + x] = unchecked((int)0xFF000000) | (((p & 0xFF00FF) * (256 - a) + (Look.Night & 0xFF00FF) * a >> 8) & 0xFF00FF)
                    | (((p >> 8 & 255) * (256 - a) + (Look.Night >> 8 & 255) * a) & 0xFF00);
            }
        }
    }

    /// <summary>The size changed: every picture is made again.</summary>
    void Fit(int w, int h)
    {
        _w = w; _h = h;
        _frame = new int[w * h];
        _garden = Make("KEBUN", w, h, false);
        _now = _next = _made = null;
        if (_posters && _slide >= 0) _now = Make(Words.Slides[_slide].Picture, w, h, true);
        _dirty = true;
    }

    // ---- time ----------------------------------------------------------------

    /// <summary>Let the stem grow to `to` (0..1).</summary>
    public void GrowTo(double to, bool atOnce = false)
    {
        if (atOnce) { Stem.Grown = _stemFrom = _stemTo = to; _dirty = true; return; }
        if (Math.Abs(to - _stemTo) < 1e-6) return;
        _stemFrom = Stem.Grown; _stemTo = to; _stemAt = Now;
    }

    public void ShowPosters(bool on)
    {
        if (_posters == on) return;
        _posters = on;
        _slide = -1;
        Paused = false;
        _now = _next = _made = null;
        _dirty = true;
    }

    /// <summary>Jump forward (+1) or backward (-1) in the feature showcase slideshow.</summary>
    public void GoSlide(int delta)
    {
        if (!_posters || _w == 0 || Words.Slides.Length == 0) return;
        int len = Words.Slides.Length;
        int target = ((_slide < 0 ? 0 : _slide) + delta % len + len) % len;
        Shot shot = delta == 1 && _next != null
            ? _next
            : Make(Words.Slides[target].Picture, _w, _h, true);
        _old = _now;
        _now = shot;
        _next = null;
        _made = null;
        _slide = target;
        _slideAt = Now;
        SlidesShown++;
        _dirty = true;
        SlideShown?.Invoke(_slide);
    }

    /// <summary>One moment later. True when there is something new to draw.</summary>
    public bool Step()
    {
        if (_w == 0) return false;
        long now = Now;
        if (Stem.Grown != _stemTo)
        {
            double t = Math.Min(1, (now - _stemAt) / 900.0);
            Stem.Grown = t >= 1 ? _stemTo : _stemFrom + (_stemTo - _stemFrom) * Stem.Ease(t);
            _dirty = true;
        }
        if (_posters)
        {
            if (_made is { } made)
            {
                _made = null;
                _next = made;
                if (_now == null) Turn(now);
            }
            if (_next == null && _maker == null)
            {
                string name = Words.Slides[(_slide + 1) % Words.Slides.Length].Picture;
                int w = _w, h = _h;
                _maker = new Thread(() =>
                {
                    var shot = Make(name, w, h, true);
                    if (w == _w) _made = shot;
                    _maker = null;
                }) { IsBackground = true };
                _maker.Start();
            }
            if (_now != null && _next != null && !Paused && now - _slideAt >= SlideMs) Turn(now);
            if (_now != null) _dirty = true;
        }
        return _dirty;
    }

    Shot? _old;

    void Turn(long now)
    {
        _old = _now;
        _now = _next;
        _next = null;
        _slide = (_slide + 1) % Words.Slides.Length;
        _slideAt = now;
        SlidesShown++;
        SlideShown?.Invoke(_slide);
    }

    // ---- drawing ----------------------------------------------------------------

    void Compose()
    {
        _dirty = false;
        long now = Now;
        if (_posters && _now != null)
        {
            double t = Math.Min(1.0, (now - _slideAt) / (double)FadeMs);
            var under = _old ?? _garden!;
            if (t >= 1) Drift(_frame, _now, now - _slideAt, _slide);
            else
            {
                _under ??= new int[_w * _h];
                if (_under.Length != _w * _h) _under = new int[_w * _h];
                if (under == _garden) Array.Copy(under.Px, _under, _under.Length);
                else Drift(_under, under, now - _slideAt + SlideMs, _slide + Words.Slides.Length - 1);
                Drift(_frame, _now, now - _slideAt, _slide);
                Pixels.Mix(_frame, _w, _h, _under, _w, 0, 0, _frame, _w, 0, 0, (int)(256 * (t * t * (3 - 2 * t))));
            }
        }
        else Array.Copy(_garden!.Px, _frame, _frame.Length);
        int margin = Margins(_w);
        Stem.Draw(new Ink(_frame, _w, _h), _h - Stem.Height, margin, _w - margin);
    }

    int[]? _under;

    /// <summary>The part of a picture seen `ms` after it came: it moves by its spare
    /// width in the time it is there, between whole pixels too.</summary>
    void Drift(int[] to, Shot s, long ms, int which)
    {
        double t = Math.Min(1, ms / (double)(SlideMs + FadeMs)), room = s.W - _w - 1;
        double x = which % 2 == 0 ? t * room : (1 - t) * room;
        int whole = (int)x, y = (s.H - _h) / 2;
        Pixels.Mix(to, _w, _h, s.Px, s.W, whole, y, s.Px, s.W, whole + 1, y, (int)((x - whole) * 256));
    }

    public static int Margins(int width) => width >= 1000 ? 64 : width >= 700 ? 36 : 20;

    protected override Size MeasureOverride(Size available) => available;

    public override void Render(DrawingContext dc)
    {
        if (Bounds.Width != _w || Bounds.Height != _h) Fit(Bounds.Width, Bounds.Height);
        if (_dirty) Compose();
        dc.Blit(Bounds.X, Bounds.Y, _w, _h, _frame);
        int margin = Margins(_w), len = _w - 2 * margin, y = _h - 30;
        var names = Words.Steps;
        bool narrow = len * Stem.KnotAt(1) < 74;
        for (int i = 0; i < 5; i++)
        {
            bool here = Stem.Grown >= Stem.KnotAt(i) - 0.001, last = here && (i == 4 || Stem.Grown < Stem.KnotAt(i + 1) - 0.02);
            if (narrow && !last) continue;
            int x = margin + (int)(Stem.KnotAt(i) * len);
            dc.Text(i == 0 ? x - 4 : x - Fonts.Measure(names[i], last ? 1 : 0) / 2, y, names[i], last ? Look.Turmeric : here ? Look.Cream : Look.Faint, last ? 1 : 0);
        }
    }
}
