using System.Runtime.InteropServices;

namespace Buitenzorg.Avalonia;

/// <summary>The window natives clrhost serves (userland/clrhost/src/bzapi.rs).
/// Off the device they are missing and <see cref="Present"/> is false.</summary>
static class Native
{
    [DllImport("buitenzorg")] internal static extern int WinCreateEx(string title, int width, int height, int flags);
    [DllImport("buitenzorg")] internal static extern int WinPresent(int window);
    [DllImport("buitenzorg")] internal static extern int WinBlitRgba(int window, int x, int y, int w, int h, int[] pixels, int stride);
    [DllImport("buitenzorg")] internal static extern long WinEvent(int window);
    [DllImport("buitenzorg")] internal static extern long WinCtl(long opAndWindow, long arg);
    [DllImport("buitenzorg")] internal static extern int KeyRead();
    [DllImport("buitenzorg")] internal static extern int IsInteractive();
    [DllImport("buitenzorg")] internal static extern int SleepUntil(long deadlineMs);

    static int _present = -1;

    /// <summary>True on Buitenzorg (clrhost answers the natives).</summary>
    internal static bool Present
    {
        get
        {
            if (_present < 0)
            {
                try { IsInteractive(); _present = 1; }
                catch (DllNotFoundException) { _present = 0; }
                catch (EntryPointNotFoundException) { _present = 0; }
            }
            return _present == 1;
        }
    }
}
