// CodeEditor -- the text area of Buitenzorg Studio: line numbers, syntax
// colors, the current line, a caret, undo/redo, auto-indent, find/replace and
// go-to-line, a selection (Shift + arrows / Home / End / PgUp / PgDn, a mouse
// drag, Ctrl+A) and the system clipboard (Ctrl+C / X / V; with nothing
// selected Ctrl+C / X take the whole line). Code completion (Completion.cs)
// opens while typing a name or after a '.', or with Ctrl+Space: Up / Down
// choose, Enter / Tab insert, Esc closes; inside a call the signature shows
// with the current argument marked. It draws only the visible lines, each as
// a few colored text runs (kernel draw ops), never per pixel.

using Buitenzorg.UI;

namespace MStudio;

public sealed class CodeEditor : Control
{
    /// <summary>Typed text: the on-screen keyboard shows while this has the focus.</summary>
    public override InputScope TextInputScope => InputScope.Text;

    readonly List<string> _lines = new List<string> { "" };
    int _line, _col;      // caret
    int _top, _left;      // first visible line / column
    int _wantCol = -1;    // column kept while moving up/down
    string _lang = "text";
    bool _caretOn = true;
    long _lastKey;
    DispatcherTimer? _blink;
    // find: the current match
    int _matchLine = -1, _matchCol, _matchLen;
    // the other end of the selection (line -1 = none); a mouse drag in progress
    int _aLine = -1, _aCol;
    bool _dragging;

    // undo: snapshots (text, line, col); typing is grouped until a word break
    readonly List<(string, int, int)> _undo = new List<(string, int, int)>();
    readonly List<(string, int, int)> _redo = new List<(string, int, int)>();
    int _lastEdit; // 0 none, 1 insert, 2 delete

    // completion: the open list, the chosen row, the first row shown, whether
    // Ctrl+Space opened it (then it also works inside strings / with no prefix)
    CompletionResult? _comp;
    int _compSel, _compTop;
    bool _compExplicit;
    SignatureHelp? _sig;
    bool _sigPicked; // the shown overload was chosen with Up/Down
    const int CompRows = 8;

    /// <summary>Open the list while typing (Ctrl+Space works either way).</summary>
    public bool AutoComplete { get; set; } = true;
    public bool CompletionOpen => _comp != null;
    public IReadOnlyList<CompletionItem> CompletionItems => _comp?.Items ?? (IReadOnlyList<CompletionItem>)new List<CompletionItem>();
    public int CompletionIndex => _compSel;
    public CompletionItem? SelectedCompletion => _comp != null && _compSel < _comp.Items.Count ? _comp.Items[_compSel] : null;
    /// <summary>The call the caret is in, with its current argument; null = none.</summary>
    public SignatureHelp? CurrentSignature => _sig;

    public event Action<CodeEditor>? TextChanged;
    public event Action<CodeEditor>? CaretMoved;

    /// <summary>Lines (1-based) to mark with an error in the gutter.</summary>
    public HashSet<int> ErrorLines { get; } = new HashSet<int>();

    /// <summary>Breakpoint lines (1-based): the open document's own set.</summary>
    public HashSet<int> Breakpoints { get => _bps; set { _bps = value ?? new HashSet<int>(); InvalidateVisual(); } }
    HashSet<int> _bps = new HashSet<int>();

    /// <summary>The line (1-based) the debugger is showing, 0 = none.</summary>
    public int ExecLine { get => _exec; set { _exec = value; InvalidateVisual(); } }
    int _exec;

    public event Action<CodeEditor>? BreakpointsChanged;

    /// <summary>Set or clear the breakpoint on `line` (1-based).</summary>
    public void ToggleBreakpoint(int line)
    {
        if (line < 1 || line > _lines.Count) return;
        if (!_bps.Remove(line)) _bps.Add(line);
        InvalidateVisual();
        BreakpointsChanged?.Invoke(this);
    }
    public int TabSize { get; set; } = 4;

    public CodeEditor()
    {
        Focusable = true;
        AcceptsTab = true;
        ClipToBounds = true;
        MinWidth = 120;
        Cursor = PointerCursor.Text;
    }

    // ---- content --------------------------------------------------------------

    public string Text
    {
        get => string.Join("\n", _lines);
        set
        {
            SetText(value ?? "");
            _line = _col = _top = _left = 0;
            _undo.Clear();
            _redo.Clear();
            _lastEdit = 0;
            _matchLine = -1;
            InvalidateVisual();
            CaretMoved?.Invoke(this);
        }
    }

    void SetText(string t)
    {
        _lines.Clear();
        foreach (var l in t.Replace("\r\n", "\n").Split('\n')) _lines.Add(l.Replace("\t", new string(' ', TabSize)));
        if (_lines.Count == 0) _lines.Add("");
    }

    public string Language { get => _lang; set { _lang = value; InvalidateVisual(); } }
    public int LineCount => _lines.Count;
    public string LineAt(int i) => _lines[i];
    /// <summary>Caret line, 1-based.</summary>
    public int CaretLine => _line + 1;
    /// <summary>Caret column, 1-based.</summary>
    public int CaretColumn => _col + 1;
    public int FirstVisibleLine => _top;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    // ---- geometry -------------------------------------------------------------

    int Gw => Fonts.GlyphWidth(0);
    int Lh => Fonts.LineHeight(0) + 2;
    int GutterWidth => (Math.Max(3, _lines.Count.ToString().Length) + 2) * Gw;
    int VisibleLines => Math.Max(1, (Bounds.Height - 8) / Lh);
    int VisibleCols => Math.Max(1, (Bounds.Width - GutterWidth - 12) / Gw);

    protected override Size MeasureOverride(Size a) => new Size(Math.Min(a.Width, 480), Math.Min(a.Height, 320));

    void FollowCaret()
    {
        int vis = VisibleLines;
        if (_line < _top) _top = _line;
        if (_line >= _top + vis) _top = _line - vis + 1;
        int cols = VisibleCols;
        if (_col < _left) _left = Math.Max(0, _col - 4);
        if (_col >= _left + cols) _left = _col - cols + 4;
        _top = Math.Max(0, Math.Min(_top, Math.Max(0, _lines.Count - 1)));
    }

    // ---- editing ----------------------------------------------------------------

    void Snapshot(int kind, bool force = false)
    {
        if (force || kind != _lastEdit)
        {
            _undo.Add((Text, _line, _col));
            if (_undo.Count > 200) _undo.RemoveAt(0);
            _redo.Clear();
        }
        _lastEdit = kind;
    }

    void Changed()
    {
        _matchLine = -1;
        if (ErrorLines.Count > 0) ErrorLines.Clear();
        _caretOn = true;
        FollowCaret();
        InvalidateVisual();
        TextChanged?.Invoke(this);
        CaretMoved?.Invoke(this);
    }

    /// <summary>Insert text at the caret (newlines allowed).</summary>
    public void Insert(string s)
    {
        bool wordBreak = s.Length != 1 || s == " " || s == "\n";
        Snapshot(1, wordBreak);
        string cur = _lines[_line];
        string before = cur.Substring(0, _col), after = cur.Substring(_col);
        var parts = s.Replace("\t", new string(' ', TabSize)).Split('\n');
        if (parts.Length == 1)
        {
            _lines[_line] = before + parts[0] + after;
            _col += parts[0].Length;
        }
        else
        {
            _lines[_line] = before + parts[0];
            for (int i = 1; i < parts.Length; i++) _lines.Insert(_line + i, parts[i]);
            _line += parts.Length - 1;
            _col = parts[parts.Length - 1].Length;
            _lines[_line] += after;
        }
        _wantCol = -1;
        Changed();
    }

    string Indent(string line)
    {
        int n = 0;
        while (n < line.Length && line[n] == ' ') n++;
        return line.Substring(0, n);
    }

    /// <summary>Enter: a new line with the current indentation, one level more after
    /// an opening brace (or a ':' in Python), and a closing brace moved down.</summary>
    public void NewLine()
    {
        string cur = _lines[_line];
        string before = cur.Substring(0, _col);
        string after = cur.Substring(_col);
        string ind = Indent(cur);
        string trimmed = before.TrimEnd();
        bool opens = trimmed.EndsWith("{") || trimmed.EndsWith("(") || trimmed.EndsWith("[")
                     || (_lang == "py" && trimmed.EndsWith(":"))
                     || (_lang == "sh" && (trimmed.EndsWith("then") || trimmed.EndsWith("do")));
        string inner = opens ? ind + new string(' ', TabSize) : ind;
        if (opens && after.TrimStart().StartsWith("}"))
            Insert("\n" + inner + "\n" + ind);
        else
            Insert("\n" + inner);
        if (opens && after.TrimStart().StartsWith("}")) { _line--; _col = inner.Length; FollowCaret(); CaretMoved?.Invoke(this); }
    }

    public void Backspace()
    {
        if (_col == 0 && _line == 0) return;
        Snapshot(2);
        if (_col > 0)
        {
            string cur = _lines[_line];
            // inside the indentation: back to the previous tab stop
            int remove = 1;
            if (cur.Substring(0, _col).Trim().Length == 0)
            {
                int stop = (_col - 1) / TabSize * TabSize;
                remove = _col - stop;
            }
            _lines[_line] = cur.Remove(_col - remove, remove);
            _col -= remove;
        }
        else
        {
            _col = _lines[_line - 1].Length;
            _lines[_line - 1] += _lines[_line];
            _lines.RemoveAt(_line);
            _line--;
        }
        _wantCol = -1;
        Changed();
    }

    public void DeleteForward()
    {
        string cur = _lines[_line];
        if (_col < cur.Length) { Snapshot(2); _lines[_line] = cur.Remove(_col, 1); }
        else if (_line + 1 < _lines.Count) { Snapshot(2); _lines[_line] = cur + _lines[_line + 1]; _lines.RemoveAt(_line + 1); }
        else return;
        Changed();
    }

    public void DuplicateLine()
    {
        Snapshot(1, true);
        _lines.Insert(_line + 1, _lines[_line]);
        _line++;
        Changed();
    }

    public void DeleteLine()
    {
        Snapshot(2, true);
        if (_lines.Count == 1) _lines[0] = "";
        else _lines.RemoveAt(_line);
        _line = Math.Min(_line, _lines.Count - 1);
        _col = Math.Min(_col, _lines[_line].Length);
        Changed();
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        _redo.Add((Text, _line, _col));
        var (t, l, c) = _undo[_undo.Count - 1];
        _undo.RemoveAt(_undo.Count - 1);
        Restore(t, l, c);
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        _undo.Add((Text, _line, _col));
        var (t, l, c) = _redo[_redo.Count - 1];
        _redo.RemoveAt(_redo.Count - 1);
        Restore(t, l, c);
        return true;
    }

    void Restore(string t, int l, int c)
    {
        SetText(t);
        _line = Math.Min(l, _lines.Count - 1);
        _col = Math.Min(c, _lines[_line].Length);
        _lastEdit = 0;
        _matchLine = -1;
        FollowCaret();
        InvalidateVisual();
        TextChanged?.Invoke(this);
        CaretMoved?.Invoke(this);
    }

    // ---- navigation -----------------------------------------------------------------

    public void MoveTo(int line, int col)
    {
        _line = Math.Max(0, Math.Min(line, _lines.Count - 1));
        _col = Math.Max(0, Math.Min(col, _lines[_line].Length));
        _lastEdit = 0;
        _caretOn = true;
        FollowCaret();
        InvalidateVisual();
        CaretMoved?.Invoke(this);
    }

    /// <summary>Go to a 1-based line (its first non-blank character), shown in the middle.</summary>
    public void GoToLine(int line1)
    {
        int l = Math.Max(0, Math.Min(line1 - 1, _lines.Count - 1));
        _top = Math.Max(0, l - VisibleLines / 2);
        MoveTo(l, Indent(_lines[l]).Length);
    }

    /// <summary>Find the next occurrence (case-insensitive) after the caret, wrapping. True if found.</summary>
    public bool FindNext(string needle)
    {
        if (string.IsNullOrEmpty(needle)) return false;
        string n = needle.ToLowerInvariant();
        int startLine = _line, startCol = _matchLine == _line ? _col + 1 : _col;
        for (int k = 0; k <= _lines.Count; k++)
        {
            int li = (startLine + k) % _lines.Count;
            string l = _lines[li].ToLowerInvariant();
            int from = k == 0 ? Math.Min(startCol, l.Length) : 0;
            int at = l.IndexOf(n, from, StringComparison.Ordinal);
            if (at >= 0)
            {
                _matchLine = li; _matchCol = at; _matchLen = needle.Length;
                _top = li < _top || li >= _top + VisibleLines ? Math.Max(0, li - VisibleLines / 2) : _top;
                MoveTo(li, at);
                _matchLine = li;
                return true;
            }
        }
        _matchLine = -1;
        InvalidateVisual();
        return false;
    }

    /// <summary>Replace the current match (found by <see cref="FindNext"/>) and find the next.</summary>
    public bool ReplaceCurrent(string needle, string replacement)
    {
        if (_matchLine != _line || _matchCol != _col || _matchLen != needle.Length) return FindNext(needle);
        Snapshot(1, true);
        string l = _lines[_line];
        _lines[_line] = l.Substring(0, _col) + replacement + l.Substring(_col + _matchLen);
        _col += replacement.Length;
        Changed();
        return FindNext(needle);
    }

    /// <summary>Replace every occurrence (case-insensitive); the count.</summary>
    public int ReplaceAll(string needle, string replacement)
    {
        if (string.IsNullOrEmpty(needle)) return 0;
        Snapshot(1, true);
        int count = 0;
        string n = needle.ToLowerInvariant();
        for (int i = 0; i < _lines.Count; i++)
        {
            string l = _lines[i];
            int at = l.ToLowerInvariant().IndexOf(n, StringComparison.Ordinal);
            while (at >= 0)
            {
                l = l.Substring(0, at) + replacement + l.Substring(at + needle.Length);
                count++;
                int from = at + replacement.Length;
                at = from <= l.Length ? l.ToLowerInvariant().IndexOf(n, from, StringComparison.Ordinal) : -1;
            }
            _lines[i] = l;
        }
        _col = Math.Min(_col, _lines[_line].Length);
        if (count > 0) Changed(); else _undo.RemoveAt(_undo.Count - 1);
        return count;
    }

    void Vertical(int delta)
    {
        if (_wantCol < 0) _wantCol = _col;
        int l = Math.Max(0, Math.Min(_lines.Count - 1, _line + delta));
        int keep = _wantCol;
        MoveTo(l, _wantCol);
        _wantCol = keep;
    }

    // ---- selection + clipboard ----------------------------------------------------------

    public bool HasSelection => _aLine >= 0 && (_aLine != _line || _aCol != _col);

    /// <summary>The selection as (first line, first col, last line, end col).</summary>
    (int, int, int, int) SelRange()
    {
        bool anchorFirst = _aLine < _line || (_aLine == _line && _aCol < _col);
        return anchorFirst ? (_aLine, _aCol, _line, _col) : (_line, _col, _aLine, _aCol);
    }

    public string SelectedText
    {
        get
        {
            if (!HasSelection) return "";
            var (l1, c1, l2, c2) = SelRange();
            if (l1 == l2) return _lines[l1].Substring(c1, c2 - c1);
            var parts = new List<string> { _lines[l1].Substring(c1) };
            for (int i = l1 + 1; i < l2; i++) parts.Add(_lines[i]);
            parts.Add(_lines[l2].Substring(0, c2));
            return string.Join("\n", parts);
        }
    }

    public void SelectAll()
    {
        _aLine = 0;
        _aCol = 0;
        MoveTo(_lines.Count - 1, _lines[_lines.Count - 1].Length);
    }

    public void ClearSelection() { _aLine = -1; InvalidateVisual(); }

    /// <summary>Remove the selected text (one undo step); the caret goes to its start.</summary>
    public void DeleteSelection()
    {
        if (!HasSelection) { _aLine = -1; return; }
        Snapshot(2, true);
        var (l1, c1, l2, c2) = SelRange();
        string head = _lines[l1].Substring(0, c1), tail = _lines[l2].Substring(c2);
        _lines.RemoveRange(l1 + 1, l2 - l1);
        _lines[l1] = head + tail;
        _line = l1;
        _col = c1;
        _aLine = -1;
        _wantCol = -1;
        Changed();
    }

    /// <summary>Ctrl+C: the selection (or the whole line) to the system clipboard.</summary>
    public void Copy()
    {
        Buitenzorg.App.Clipboard.SetText(HasSelection ? SelectedText : _lines[_line] + "\n");
    }

    /// <summary>Ctrl+X: copy, then remove the selection (or the whole line).</summary>
    public void Cut()
    {
        Copy();
        if (HasSelection) DeleteSelection();
        else DeleteLine();
    }

    /// <summary>Ctrl+V: the clipboard replaces the selection.</summary>
    public void Paste()
    {
        string clip = Buitenzorg.App.Clipboard.GetText().Replace("\r\n", "\n");
        if (clip.Length == 0) return;
        if (HasSelection) DeleteSelection();
        _aLine = -1;
        Insert(clip);
    }

    // ---- completion -------------------------------------------------------------------

    /// <summary>Look for suggestions at the caret; the list closes when there are none.</summary>
    public void ShowCompletion(bool explicitly)
    {
        if (HasSelection) { CloseCompletion(); return; }
        _compExplicit = explicitly || _compExplicit && _comp != null;
        var r = Completion.At(_lang, _lines, _line, _col, _compExplicit);
        string keep = SelectedCompletion?.Label ?? "";
        if (r.Items.Count == 0 || !_compExplicit && r.Items.Count == 1 && r.Items[0].Label == r.Prefix) { CloseCompletion(); return; }
        _comp = r;
        // keep the chosen entry while filtering if it still matches as well
        _compSel = 0;
        for (int i = 0; i < r.Items.Count && keep.Length > 0; i++) if (r.Items[i].Label == keep && r.Items[i].Score == r.Items[0].Score) { _compSel = i; break; }
        if (_compSel >= _compTop + CompRows) _compTop = _compSel - CompRows + 1;
        if (_compSel < _compTop) _compTop = _compSel;
        _compTop = Math.Max(0, Math.Min(_compTop, Math.Max(0, r.Items.Count - CompRows)));
        InvalidateVisual();
    }

    public void CloseCompletion()
    {
        if (_comp == null) return;
        _comp = null;
        _compSel = _compTop = 0;
        _compExplicit = false;
        InvalidateVisual();
    }

    /// <summary>Move the choice in the open list by `d` rows (wrapping).</summary>
    public void MoveCompletion(int d)
    {
        if (_comp == null || _comp.Items.Count == 0) return;
        int n = _comp.Items.Count;
        _compSel = ((_compSel + d) % n + n) % n;
        if (_compSel < _compTop) _compTop = _compSel;
        if (_compSel >= _compTop + CompRows) _compTop = _compSel - CompRows + 1;
        InvalidateVisual();
    }

    /// <summary>Put the chosen suggestion in place of the word at the caret.</summary>
    public bool AcceptCompletion()
    {
        var it = SelectedCompletion;
        if (it == null || _comp == null) { CloseCompletion(); return false; }
        int start = _comp.Start;
        CloseCompletion();
        Snapshot(1, true);
        string cur = _lines[_line];
        string ins = it.InsertText;
        // the rest of the word is replaced; a '(' already there is not doubled
        string rest = cur.Substring(_col);
        while (rest.Length > 0 && IsWordChar(rest[0])) rest = rest.Substring(1);
        if (ins.EndsWith("()") && rest.StartsWith("(")) ins = ins.Substring(0, ins.Length - 2);
        else if (ins.EndsWith("(") && rest.StartsWith("(")) ins = ins.Substring(0, ins.Length - 1);
        _lines[_line] = cur.Substring(0, start) + ins + rest;
        _col = start + ins.Length;
        _lastEdit = 0;
        Changed();
        UpdateSignature();
        return true;
    }

    /// <summary>Recompute the signature shown for the call at the caret.</summary>
    public void UpdateSignature()
    {
        var s = _lang == "text" || _lang == "json" ? null : Completion.Signature(_lang, _lines, _line, _col);
        // an overload picked with Up/Down stays while the caret is in the same call
        if (s != null && _sig != null && _sigPicked && s.Name == _sig.Name && s.Count == _sig.Count && s.Index != _sig.Index)
            Completion.Choose(s, _sig.Index, s.Active);
        else if (s == null || _sig == null || s.Name != _sig.Name) _sigPicked = false;
        bool changed = (s == null) != (_sig == null) || s != null && _sig != null && (s.Name != _sig.Name || s.Active != _sig.Active || s.Index != _sig.Index);
        _sig = s;
        if (changed) InvalidateVisual();
    }

    static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    // after a key was handled: open / filter / close the list, follow the call
    void AfterKey(char k)
    {
        if (_lang == "text" || _lang == "json") return;
        if (k == Keys.Backspace || k == Keys.Delete)
        {
            if (_comp != null) ShowCompletion(_compExplicit);
        }
        else if (k == '.' && _lang != "sh") { if (AutoComplete || _comp != null) ShowCompletion(false); }
        else if (k < (char)0xF700 && IsWordChar(k))
        {
            if (_comp != null) ShowCompletion(_compExplicit);
            else if (AutoComplete) ShowCompletion(false);
        }
        else CloseCompletion();
        UpdateSignature();
    }

    // the list's rows and the detail strip under them, in pixels
    (Rect List, Rect Detail) CompletionRects()
    {
        var r = Bounds;
        int gw = Gw, lh = Lh;
        int n = Math.Min(CompRows, _comp!.Items.Count);
        // wide enough for the names and the detail line of the rows shown (at most 64 columns)
        int chars = 22;
        for (int i = _compTop; i < _comp.Items.Count && i < _compTop + CompRows; i++)
        {
            var it = _comp.Items[i];
            chars = Math.Max(chars, Math.Max(it.Label.Length + (it.Callable ? 2 : 0) + 6, Math.Min(64, it.Detail.Length + 2)));
        }
        int w = Math.Min(r.Width - 12, chars * gw);
        int h = n * lh + 4;
        int dh = lh + 6;
        int x = r.X + GutterWidth + 6 + (_comp.Start - _left) * gw - 3 * gw;
        x = Math.Max(r.X + 2, Math.Min(x, r.X + r.Width - w - 4));
        int caretY = r.Y + 4 + (_line - _top) * lh;
        int y = caretY + lh + 2;
        if (y + h + dh > r.Y + r.Height - 2) y = caretY - h - dh - 2;
        if (y < r.Y + 2) y = r.Y + 2;
        return (new Rect(x, y, w, h), new Rect(x, y + h, w, dh));
    }

    // ---- input ------------------------------------------------------------------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        _lastKey = Clock.Now;
        _blink?.Start();
        char k = e.Key;
        if (k == Keys.CtrlSpace) { ShowCompletion(true); UpdateSignature(); e.Handled = true; return; }
        if (_comp != null)
        {
            if (k == Keys.Up) { MoveCompletion(-1); e.Handled = true; return; }
            if (k == Keys.Down) { MoveCompletion(1); e.Handled = true; return; }
            if (k == Keys.PageUp) { MoveCompletion(-CompRows); e.Handled = true; return; }
            if (k == Keys.PageDown) { MoveCompletion(CompRows); e.Handled = true; return; }
            if (k == Keys.Enter || k == Keys.Tab) { AcceptCompletion(); e.Handled = true; return; }
            if (k == Keys.Escape) { CloseCompletion(); e.Handled = true; return; }
        }
        if (_sig != null && k == Keys.Escape) { _sig = null; InvalidateVisual(); e.Handled = true; return; }
        if (_sig != null && _sig.Count > 1 && (k == Keys.Up || k == Keys.Down))
        {
            // Up / Down walk through the call's overloads
            Completion.Choose(_sig, _sig.Index + (k == Keys.Down ? 1 : -1), _sig.Active);
            _sigPicked = true;
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (k == Keys.CtrlA) { SelectAll(); e.Handled = true; return; }
        if (k == Keys.CtrlC) { Copy(); e.Handled = true; return; }
        if (k == Keys.CtrlX) { Cut(); e.Handled = true; return; }
        if (k == Keys.CtrlV) { Paste(); e.Handled = true; return; }
        // the older keys for the same
        if (k == Keys.ShiftDelete && HasSelection) { Cut(); e.Handled = true; return; }
        if (k == Keys.Insert)
        {
            if ((e.Modifiers & KeyModifiers.Ctrl) != 0) Copy();
            else if ((e.Modifiers & KeyModifiers.Shift) != 0) Paste();
            e.Handled = true;
            return;
        }
        // Shift + a navigation key extends the selection; a plain one drops it
        if (Keys.IsNavigation(k) && k != Keys.Delete && Keys.Unshift(k) != Keys.Delete)
        {
            if (Keys.IsShifted(k)) { if (_aLine < 0) { _aLine = _line; _aCol = _col; } }
            else if (_aLine >= 0) { _aLine = -1; InvalidateVisual(); }
            k = Keys.Unshift(k);
        }
        else if (HasSelection && (k == Keys.Backspace || k == Keys.Delete || k == Keys.Enter || k == Keys.Tab || Keys.IsPrintable(k)))
        {
            // typing over a selection replaces it; Backspace / Delete just remove it
            DeleteSelection();
            if (k == Keys.Backspace || k == Keys.Delete) { e.Handled = true; return; }
        }
        else _aLine = -1;
        if (k == Keys.Left) { if (_col > 0) MoveTo(_line, _col - 1); else if (_line > 0) MoveTo(_line - 1, _lines[_line - 1].Length); }
        else if (k == Keys.Right) { if (_col < _lines[_line].Length) MoveTo(_line, _col + 1); else if (_line + 1 < _lines.Count) MoveTo(_line + 1, 0); }
        else if (k == Keys.Up) Vertical(-1);
        else if (k == Keys.Down) Vertical(1);
        else if (k == Keys.PageUp) { _top = Math.Max(0, _top - VisibleLines); Vertical(-VisibleLines); }
        else if (k == Keys.PageDown) { _top = Math.Min(Math.Max(0, _lines.Count - 1), _top + VisibleLines); Vertical(VisibleLines); }
        else if (k == Keys.Home)
        {
            // first non-blank, then column 0
            int ind = Indent(_lines[_line]).Length;
            MoveTo(_line, _col == ind ? 0 : ind);
        }
        else if (k == Keys.End || k == (char)5) MoveTo(_line, _lines[_line].Length);
        else if (k == Keys.Backspace) Backspace();
        else if (k == Keys.Delete) DeleteForward();
        else if (k == Keys.Enter) NewLine();
        else if (k == Keys.Tab) Insert(new string(' ', TabSize - _col % TabSize));
        else if (k == (char)26) Undo();            // Ctrl+Z
        else if (k == (char)25) Redo();            // Ctrl+Y
        else if (k == (char)4) DuplicateLine();    // Ctrl+D
        else if (k == (char)11) DeleteLine();      // Ctrl+K
        else if (Keys.IsPrintable(k))
        {
            Insert(k.ToString());
            // a closing brace on an otherwise blank line goes one level back
            string cur = _lines[_line];
            if ((k == '}' || k == ']' || k == ')') && cur.Trim() == k.ToString() && _line > 0)
            {
                string open = Indent(_lines[_line - 1]);
                string want = Indent(cur).Length >= TabSize && !_lines[_line - 1].TrimEnd().EndsWith("{") ? Indent(cur).Substring(TabSize) : open;
                if (_lines[_line - 1].TrimEnd().EndsWith("{")) want = open;
                _lines[_line] = want + k;
                _col = _lines[_line].Length;
                Changed();
            }
        }
        else { base.OnKeyDown(e); return; }
        e.Handled = true;
        AfterKey(k);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        var r = Bounds;
        if (_comp != null)
        {
            var (list, _) = CompletionRects();
            if (list.Contains(e.X, e.Y))
            {
                int row = _compTop + (e.Y - list.Y - 2) / Lh;
                if (row >= 0 && row < _comp.Items.Count) { _compSel = row; AcceptCompletion(); }
                e.Handled = true;
                return;
            }
            CloseCompletion();
        }
        _sig = null;
        int line = _top + Math.Max(0, (e.Y - r.Y - 4) / Lh);
        int col = _left + Math.Max(0, (e.X - r.X - GutterWidth - 6 + Gw / 2) / Gw);
        if (line >= _lines.Count) line = _lines.Count - 1;
        if (e.X < r.X + GutterWidth)
        {
            ToggleBreakpoint(line + 1); // a click in the gutter: breakpoint
            e.Handled = true;
            return;
        }
        MoveTo(line, col);
        _aLine = _line;
        _aCol = _col;
        _dragging = true;
        if ((e.ClickCount - 1) % 3 != 0)
        {
            // twice: the word; three times: the line
            _dragging = false;
            string text = _lines[_line];
            int from = 0, to = text.Length;
            if (e.ClickCount % 3 == 2)
            {
                bool Part(char ch) => char.IsLetterOrDigit(ch) || ch == '_';
                from = to = Math.Min(_col, text.Length);
                while (from > 0 && Part(text[from - 1])) from--;
                while (to < text.Length && Part(text[to])) to++;
            }
            _aCol = from;
            MoveTo(_line, to);
        }
        e.Handled = true;
        base.OnPointerPressed(e);
    }

    /// <summary>The right button: cut, copy, paste.</summary>
    protected override void OnContextRequested(PointerEventArgs e)
    {
        var menu = new MenuFlyout();
        void Item(string name, string key, Action act) => menu.Add(new MenuItem(name, _ => { act(); InvalidateVisual(); }, key));
        Item("Urungkan", "Ctrl+Z", () => Undo());
        Item(HasSelection ? "Potong" : "Potong baris", "Ctrl+X", Cut);
        Item(HasSelection ? "Salin" : "Salin baris", "Ctrl+C", Copy);
        if (Buitenzorg.App.Clipboard.ContainsText) Item("Tempel", "Ctrl+V", Paste);
        Item("Pilih semua", "Ctrl+A", SelectAll);
        ContextFlyout = menu;
        base.OnContextRequested(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_dragging && e.LeftButton)
        {
            var r = Bounds;
            int line = Math.Max(0, Math.Min(_lines.Count - 1, _top + Math.Max(0, (e.Y - r.Y - 4) / Lh)));
            int col = _left + Math.Max(0, (e.X - r.X - GutterWidth - 6 + Gw / 2) / Gw);
            col = Math.Min(col, _lines[line].Length);
            if (line != _line || col != _col) MoveTo(line, col);
            e.Handled = true;
        }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            if (!HasSelection) _aLine = -1;
        }
        base.OnPointerReleased(e);
    }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        int max = Math.Max(0, _lines.Count - VisibleLines);
        int next = Math.Max(0, Math.Min(max, _top - e.WheelDelta * 3));
        if (next != _top) { _top = next; e.Handled = true; InvalidateVisual(); }
        base.OnPointerWheelChanged(e);
    }

    protected override void OnGotFocus()
    {
        base.OnGotFocus();
        _blink ??= new DispatcherTimer(530);
        _blink.Tick += Blink;
        _blink.Start();
        _caretOn = true;
        _lastKey = Clock.Now;
    }

    protected override void OnLostFocus()
    {
        base.OnLostFocus();
        CloseCompletion();
        _sig = null;
        if (_blink != null) { _blink.Tick -= Blink; _blink.Stop(); }
        InvalidateVisual();
    }

    // like TextBox: an idle caret stops blinking (each blink recomposes the desktop)
    void Blink()
    {
        if (Clock.Now - _lastKey > 10000) { _caretOn = true; _blink?.Stop(); }
        else _caretOn = !_caretOn;
        InvalidateVisual();
    }

    // ---- drawing ------------------------------------------------------------------------

    public override void Render(DrawingContext dc)
    {
        var r = Bounds;
        bool dark = Application.Current == null || Application.Current.ThemeVariant == ThemeVariant.Dark;
        int bg = dark ? 0x09150E : Buitenzorg.UI.Color.Lighten(Theme.Surface, 120);
        int gutterBg = dark ? 0x0D1E15 : Theme.Surface;
        int gw = Gw, lh = Lh, gutter = GutterWidth;
        int rad = CornerRadius;
        if (rad > 0)
        {
            dc.FillRoundRect(r, rad, bg);
            dc.FillRect(new Rect(r.X + 2, r.Y + 2, Math.Max(0, gutter - 2), Math.Max(0, r.Height - 4)), gutterBg);
        }
        else
        {
            dc.FillRect(r, bg);
            dc.FillRect(new Rect(r.X, r.Y, gutter, r.Height), gutterBg);
        }
        // subtle vertical hairline between gutter and code area
        dc.FillRect(new Rect(r.X + gutter, r.Y + 4, 1, Math.Max(0, r.Height - 8)), Theme.StrokeSoft);
        int vis = VisibleLines;
        bool inBlock = Syntax.StateBefore(_lines, _top, _lang);
        int textX = r.X + gutter + 8;
        int cols = VisibleCols;
        dc.PushClip(r.Inflate(-1));
        for (int i = _top; i < _lines.Count && i < _top + vis + 1; i++)
        {
            int y = r.Y + 6 + (i - _top) * lh;
            if (i == _line && IsFocused)
                dc.FillRect(new Rect(r.X + gutter + 1, y - 1, Math.Max(0, r.Width - gutter - 3), lh), dark ? 0x12261C : Buitenzorg.UI.Color.Darken(bg, 10));
            if (i + 1 == _exec)
                dc.FillRect(new Rect(r.X + gutter + 1, y - 1, Math.Max(0, r.Width - gutter - 3), lh), dark ? 0x4A4214 : 0xFFF1A8);
            if (HasSelection)
            {
                var (l1, c1, l2, c2) = SelRange();
                if (i >= l1 && i <= l2)
                {
                    int from = i == l1 ? c1 : 0;
                    int to = i == l2 ? c2 : _lines[i].Length + 1;
                    int a = Math.Max(from, _left), b = Math.Min(to, _left + cols + 1);
                    if (b > a) dc.FillRect(new Rect(textX + (a - _left) * gw, y - 1, (b - a) * gw, lh), dark ? 0x224E3E : 0xADD6FF);
                }
            }
            if (i == _matchLine)
            {
                int mx = textX + (_matchCol - _left) * gw;
                dc.FillRect(new Rect(mx, y - 1, _matchLen * gw, lh), dark ? 0x5A4A1A : 0xF2E19A);
            }
            // line number (an error line gets a red mark)
            string num = (i + 1).ToString();
            bool err = ErrorLines.Contains(i + 1);
            if (err) dc.FillRect(new Rect(r.X + 3, y + 1, 4, lh - 4), Theme.Danger);
            if (_bps.Contains(i + 1)) dc.Ellipse(new Rect(r.X + 4, y + (lh - 10) / 2, 10, 10), Theme.Danger, true);
            if (i + 1 == _exec) dc.Text(r.X + 3, y, ">", Theme.Accent, 1);
            dc.MonoText(r.X + gutter - (num.Length + 1) * gw, y, num, err ? Theme.Danger : i == _line ? Theme.Accent : Theme.TextFaint, 0);
            // the line's colored runs, cut to the visible columns
            string line = _lines[i];
            foreach (var s in Syntax.Line(line, _lang, ref inBlock))
            {
                if (s.Kind == Tk.Plain && line.Substring(s.Start, s.Length).Trim().Length == 0) continue;
                int a = Math.Max(s.Start, _left), b = Math.Min(s.Start + s.Length, _left + cols);
                if (b <= a) continue;
                dc.MonoText(textX + (a - _left) * gw, y, line.Substring(a, b - a), Syntax.Color(s.Kind, dark, Theme.Text), 0);
            }
        }
        if (IsFocused && _caretOn)
        {
            int cx = textX + (_col - _left) * gw;
            int cy = r.Y + 6 + (_line - _top) * lh;
            if (_line >= _top && _line < _top + vis + 1) dc.FillRect(new Rect(cx, cy, 2, lh - 2), Theme.AccentHi);
        }
        if (IsFocused && _sig != null) RenderSignature(dc, dark);
        if (IsFocused && _comp != null) RenderCompletion(dc, dark);
        dc.PopClip();
        // crisp double-bezel resting border (warm amber focus ring wraps outside via Window.RenderFocusRing)
        dc.StrokeRoundRect(r, rad, IsFocused ? Theme.Stroke : Theme.StrokeSoft, 1);
    }

    static int KindColor(ItemKind k, bool dark) => k switch
    {
        ItemKind.Function or ItemKind.Method => dark ? 0x8A5CB0 : 0x7A3E9D,
        ItemKind.Variable => dark ? 0x2F7FC1 : 0x1F6FB2,
        ItemKind.Type => dark ? 0x2E9A84 : 0x16825D,
        ItemKind.Property => dark ? 0x3B8FA3 : 0x2B7A8C,
        ItemKind.Keyword => dark ? 0x9A5E98 : 0xAF00DB,
        _ => dark ? 0x6A6A6A : 0x8A8A8A,
    };

    static string KindLetter(ItemKind k) => k switch
    {
        ItemKind.Function => "f", ItemKind.Method => "m", ItemKind.Variable => "v", ItemKind.Type => "T",
        ItemKind.Property => "p", ItemKind.Keyword => "k", _ => "w",
    };

    void RenderCompletion(DrawingContext dc, bool dark)
    {
        var (list, detail) = CompletionRects();
        int gw = Gw, lh = Lh;
        int panel = dark ? Theme.SurfaceHi : 0xF3F3F3, border = dark ? Theme.Stroke : 0xC8C8C8;
        int selBg = dark ? 0x1F4F3C : 0xCCE4F7;
        var all = new Rect(list.X, list.Y, list.Width, list.Height + detail.Height);
        dc.FillRoundRect(new Rect(all.X + 3, all.Y + 3, all.Width, all.Height), 6, dark ? 0x060E0A : 0xB8B8B8);
        dc.FillRoundRect(all, 6, panel);
        dc.StrokeRoundRect(all, 6, border);
        int n = Math.Min(CompRows, _comp!.Items.Count - _compTop);
        string prefix = _comp.Prefix;
        for (int i = 0; i < n; i++)
        {
            var it = _comp.Items[_compTop + i];
            int y = list.Y + 2 + i * lh;
            if (_compTop + i == _compSel) dc.FillRect(new Rect(list.X + 1, y, list.Width - 2, lh), selBg);
            dc.FillRect(new Rect(list.X + 4, y + 2, gw + 4, lh - 5), KindColor(it.Kind, dark));
            dc.MonoText(list.X + 6, y, KindLetter(it.Kind), 0xFFFFFF, 0);
            int tx = list.X + 2 * gw + 10;
            // the typed letters at the start of the name stand out
            int bold = it.Label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? prefix.Length : 0;
            int maxChars = Math.Max(2, (list.Width - (tx - list.X) - 6) / gw);
            string label = it.Callable ? it.Label + "()" : it.Label;
            if (label.Length > maxChars) label = label.Substring(0, maxChars - 1) + "~";
            if (bold > 0 && bold <= label.Length)
            {
                dc.MonoText(tx, y, label.Substring(0, bold), dark ? 0x18A3FF : 0x0066BF, 0);
                dc.MonoText(tx + bold * gw, y, label.Substring(bold), Theme.Text, 0);
            }
            else dc.MonoText(tx, y, label, Theme.Text, 0);
        }
        if (_comp.Items.Count > CompRows)
        {
            int th = Math.Max(8, list.Height * CompRows / _comp.Items.Count);
            int ty = list.Y + (list.Height - th) * _compTop / Math.Max(1, _comp.Items.Count - CompRows);
            dc.FillRect(new Rect(list.X + list.Width - 4, ty, 3, th), border);
        }
        dc.FillRect(new Rect(detail.X + 1, detail.Y, detail.Width - 2, 1), border);
        var sel = SelectedCompletion;
        if (sel != null)
        {
            string d = sel.Detail;
            int max = Math.Max(2, (detail.Width - 8) / gw);
            if (d.Length > max) d = d.Substring(0, max - 1) + "~";
            dc.MonoText(detail.X + 4, detail.Y + 3, d, Theme.TextMuted, 0);
        }
    }

    void RenderSignature(DrawingContext dc, bool dark)
    {
        var r = Bounds;
        int gw = Gw, lh = Lh;
        var s = _sig!;
        var parts = new List<(string Text, bool Active)>();
        if (s.Count > 1) parts.Add(((s.Index + 1) + "/" + s.Count + " ", false));
        parts.Add((s.Name + "(", false));
        for (int i = 0; i < s.Parameters.Length; i++)
        {
            if (i > 0) parts.Add((", ", false));
            parts.Add((s.Parameters[i], i == s.Active));
        }
        parts.Add((")", false));
        int len = 0;
        foreach (var p in parts) len += p.Text.Length;
        int w = Math.Min(r.Width - 8, (len + 2) * gw);
        int caretY = r.Y + 4 + (_line - _top) * lh;
        int y = caretY - lh - 6;
        if (_comp != null) { var (list, _) = CompletionRects(); if (list.Y < caretY) y = caretY + lh + 2; }
        if (y < r.Y + 2) y = caretY + lh + 2;
        int x = r.X + GutterWidth + 6 + Math.Max(0, Math.Min(_col - _left, VisibleCols) - 2) * gw;
        x = Math.Max(r.X + 2, Math.Min(x, r.X + r.Width - w - 4));
        var box = new Rect(x, y, w, lh + 4);
        dc.FillRoundRect(new Rect(box.X + 2, box.Y + 2, box.Width, box.Height), 6, dark ? 0x060E0A : 0xB8B8B8);
        dc.FillRoundRect(box, 6, dark ? Theme.SurfaceHi : 0xF3F3F3);
        dc.StrokeRoundRect(box, 6, dark ? Theme.Stroke : 0xC8C8C8);
        int tx = box.X + gw;
        foreach (var p in parts)
        {
            if (p.Active) dc.FillRect(new Rect(tx, box.Y + lh + 1, p.Text.Length * gw, 2), Theme.Accent);
            dc.MonoText(tx, box.Y + 2, p.Text, p.Active ? (dark ? 0x18A3FF : 0x0066BF) : Theme.Text, 0);
            tx += p.Text.Length * gw;
        }
    }
}
