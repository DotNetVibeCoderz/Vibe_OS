// The pointer's shape. A control says which one suits it (Cursor); the window
// tells the kernel whenever the shape under the pointer changes (WIN_CTL
// CURSOR), and the kernel draws it.
namespace Buitenzorg.UI;

/// <summary>Shapes of the pointer (bz-abi cursor).</summary>
public enum PointerCursor
{
    Arrow = 0, Hand = 1, Text = 2, SizeWE = 3, SizeNS = 4, SizeNWSE = 5, SizeNESW = 6,
    Move = 7, Wait = 8, Cross = 9, No = 10, None = 11,
}

public partial class Control
{
    /// <summary>The pointer's shape over this control and what is in it
    /// (null = the one of the control around it, in the end the arrow).</summary>
    public PointerCursor? Cursor { get; set; }

    /// <summary>The shape at a point of the window, for a control whose parts differ
    /// (a link in a terminal). Answers <see cref="Cursor"/> unless overridden.</summary>
    protected internal virtual PointerCursor? CursorAt(int x, int y) => Cursor;
}

public sealed partial class Window
{
    PointerCursor _cursorSent;

    /// <summary>The shape last asked for (off the device nothing is sent, tests read it).</summary>
    public PointerCursor CursorRequested => _cursorSent;

    /// <summary>Tell the kernel when the shape under the pointer changed.</summary>
    internal void SyncCursor()
    {
        var want = PointerCursor.Arrow;
        for (var c = _captured ?? _hover; c != null; c = c.Parent)
            if (c.CursorAt(_pointer.X, _pointer.Y) is PointerCursor p) { want = p; break; }
        if (want == _cursorSent) return;
        _cursorSent = want;
        if (_id != 0) { try { Native.WinCtl(13 | ((long)_id << 8), (long)want); } catch (Exception) { } }
    }
}
