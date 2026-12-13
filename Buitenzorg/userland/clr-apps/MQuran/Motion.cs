// Motion: one timer (30 fps) drives every animation and stops when nothing
// moves -- a background app must stay quiet (each frame recomposes the desktop).

using Buitenzorg.UI;

namespace MQuran;

public static class Motion
{
    static readonly List<Func<bool>> _steps = new List<Func<bool>>();
    static DispatcherTimer _timer;
    public static Window Window;
    public static int Frames;

    /// <summary>Run `step` every frame until it returns false.</summary>
    public static void Kick(Func<bool> step)
    {
        if (!_steps.Contains(step)) _steps.Add(step);
        if (_timer == null)
        {
            _timer = new DispatcherTimer(33);
            _timer.Tick += Tick;
        }
        _timer.Start();
        Window?.InvalidateVisual();
    }

    public static bool Busy => _steps.Count > 0;

    /// <summary>Tests (no event loop): run the animations to their end.</summary>
    public static void Settle(int max = 200)
    {
        for (int i = 0; i < max && _steps.Count > 0; i++) Tick();
    }

    static void Tick()
    {
        Frames++;
        var now = _steps.ToArray();
        foreach (var s in now) if (!s()) _steps.Remove(s);
        if (_steps.Count == 0) _timer?.Stop();
        Window?.InvalidateVisual();
    }

    /// <summary>Ease-out cubic.</summary>
    public static double Ease(double t) { t = Math.Clamp(t, 0, 1); double u = 1 - t; return 1 - u * u * u; }

    /// <summary>Move `value` a fraction of the way to `target` (true while not there).</summary>
    public static bool Approach(ref double value, double target, double rate = 0.3, double snap = 0.5)
    {
        double d = target - value;
        if (Math.Abs(d) <= snap) { value = target; return false; }
        value += d * rate;
        return true;
    }
}
