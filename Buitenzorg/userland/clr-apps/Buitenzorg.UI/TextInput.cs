// On-screen keyboard requests (Sulur S2). A control that takes typed text says
// which layout suits it (TextInputScope); the window tells the kernel whenever
// the focused control's scope changes (WIN_CTL TEXT_INPUT), and the system
// keyboard shows on devices that want one. What it types arrives as ordinary
// keys, so controls need nothing else.
namespace Buitenzorg.UI;

/// <summary>Which on-screen keyboard layout a text control wants (bz-abi text_input).</summary>
public enum InputScope { None = 0, Text = 1, Number = 2, Email = 3, Password = 4, Url = 5 }

public partial class Control
{
    /// <summary>The keyboard layout this control wants while it has the focus
    /// (None = it takes no text). TextBox answers from its InputScope / PasswordChar.</summary>
    public virtual InputScope TextInputScope => InputScope.None;
}

public sealed partial class Window
{
    InputScope _textInputSent;

    /// <summary>The layout last asked of the system keyboard (tests read it; off the
    /// device nothing is sent but this still follows the focus).</summary>
    public InputScope TextInputRequested => _textInputSent;

    /// <summary>Tell the kernel when the focused control's text-input scope changed.</summary>
    internal void SyncTextInput()
    {
        var c = _focused;
        var want = c != null && c.IsAttached && c.IsEffectivelyEnabled ? c.TextInputScope : InputScope.None;
        if (want == _textInputSent) return;
        _textInputSent = want;
        if (_id != 0) { try { Native.WinCtl(10 | ((long)_id << 8), (long)want); } catch (Exception) { } }
    }
}
