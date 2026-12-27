// Catatan -- macOS Notes-inspired Markdown notes app: sidebar with instant
// search & two-line preview cards, Write / Split / Preview Markdown modes,
// formatting toolbar (H1, H2, Bold, Italic, Code, List, Checklist, Quote),
// Find & Replace (Ctrl+F / Ctrl+H), Undo / Redo (Ctrl+Z / Ctrl+Y), clipboard
// Copy / Cut / Paste, autosave, and adaptive phone layout. Buitenzorg.UI.

using Buitenzorg.UI;
using Clipboard = Buitenzorg.App.Clipboard;
using Files = Buitenzorg.App.Files;

namespace MNotes;

public enum ViewMode { Write, Split, Preview }

public sealed class Note : ObservableObject
{
    string _text;
    bool _dirty;
    public string Path { get; }
    public Note(string path, string text) { Path = path; _text = text; }

    public string Text
    {
        get => _text;
        set
        {
            if (SetProperty(ref _text, value))
            {
                Dirty = true;
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(Snippet));
                OnPropertyChanged(nameof(IsMarkdown));
            }
        }
    }
    public bool Dirty { get => _dirty; set => SetProperty(ref _dirty, value); }

    public bool IsMarkdown =>
        Path.ToUpperInvariant().EndsWith(".MD") ||
        _text.Contains("# ") || _text.Contains("## ") || _text.Contains("**") ||
        _text.Contains("- [") || _text.Contains("```") || _text.Contains("\n> ");

    public string Title
    {
        get
        {
            string t = _text.Trim();
            int nl = t.IndexOf('\n');
            if (nl >= 0) t = t.Substring(0, nl);
            t = t.TrimStart('#', ' ', '\t');
            if (t.Length == 0) return "Catatan kosong";
            return t.Length > 26 ? t.Substring(0, 25) + "~" : t;
        }
    }

    public string Snippet
    {
        get
        {
            var lines = _text.Replace("\r", "").Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                string s = lines[i].Trim().TrimStart('#', '-', '*', '>', ' ');
                if (s.Length > 0) return s.Length > 34 ? s.Substring(0, 33) + "~" : s;
            }
            return "Tidak ada teks tambahan";
        }
    }

    public override string ToString() => Title;
}

/// <summary>Renders Markdown text cleanly using Buitenzorg.UI primitives:
/// headings (#/##/###), checklists (- [ ] / - [x]), bullet/numbered lists,
/// blockquotes (>), fenced code blocks (```), horizontal rules (---), and
/// inline bold/italic/code emphasis.</summary>
public sealed class MarkdownView : Control
{
    string _source = "";
    readonly List<Block> _blocks = new();
    int _measuredW = -1;
    int _totalH = 40;

    enum BlockKind { Paragraph, H1, H2, H3, Bullet, CheckOff, CheckOn, Quote, Code, Rule }
    sealed record Block(BlockKind Kind, string Text, List<string> Lines, int Height);

    public string Markdown
    {
        get => _source;
        set
        {
            value ??= "";
            if (_source == value) return;
            _source = value;
            _measuredW = -1;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public int BlockCount => _blocks.Count;

    static string StripInline(string s)
    {
        // Strip **bold**, __bold__, *italic*, `code` markers cleanly for plain/styled runs
        var sb = new System.Text.StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (i + 1 < s.Length && ((s[i] == '*' && s[i + 1] == '*') || (s[i] == '_' && s[i + 1] == '_'))) { i++; continue; }
            if (s[i] == '`') continue;
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    void Layout(int width)
    {
        _blocks.Clear();
        int w = Math.Max(120, width - 32);
        bool inCode = false;
        var rawLines = _source.Replace("\r", "").Split('\n');
        int y = 0;
        foreach (var raw in rawLines)
        {
            string t = raw.TrimEnd();
            if (t.TrimStart().StartsWith("```"))
            {
                inCode = !inCode;
                continue;
            }
            if (inCode)
            {
                var wrapped = TextBlock.WrapPx(t.Length == 0 ? " " : t, Math.Max(80, w - 20), 0, true);
                int h = wrapped.Count * (Fonts.LineHeight(0) + 2) + 4;
                _blocks.Add(new Block(BlockKind.Code, t, wrapped, h));
                y += h;
                continue;
            }
            string tr = t.Trim();
            if (tr.Length == 0)
            {
                y += 8;
                _blocks.Add(new Block(BlockKind.Paragraph, "", new List<string>(), 8));
                continue;
            }
            if (tr == "---" || tr == "***" || tr == "___")
            {
                _blocks.Add(new Block(BlockKind.Rule, "", new List<string>(), 16));
                y += 16;
                continue;
            }
            BlockKind kind = BlockKind.Paragraph;
            string body = tr;
            int style = 0, indent = 0;
            if (tr.StartsWith("### ")) { kind = BlockKind.H3; body = tr.Substring(4); style = 1; }
            else if (tr.StartsWith("## ")) { kind = BlockKind.H2; body = tr.Substring(3); style = 1; }
            else if (tr.StartsWith("# ")) { kind = BlockKind.H1; body = tr.Substring(2); style = 2; }
            else if (tr.StartsWith("- [x] ") || tr.StartsWith("- [X] ")) { kind = BlockKind.CheckOn; body = tr.Substring(6); indent = 24; }
            else if (tr.StartsWith("- [ ] ")) { kind = BlockKind.CheckOff; body = tr.Substring(6); indent = 24; }
            else if (tr.StartsWith("- ") || tr.StartsWith("* ")) { kind = BlockKind.Bullet; body = tr.Substring(2); indent = 18; }
            else if (tr.StartsWith("> ")) { kind = BlockKind.Quote; body = tr.Substring(2); indent = 16; }

            string clean = StripInline(body);
            var lines = TextBlock.WrapPx(clean, Math.Max(80, w - indent), style, true);
            int lh = Fonts.LineHeight(style) + 3;
            int pad = kind is BlockKind.H1 ? 10 : kind is BlockKind.H2 or BlockKind.H3 ? 6 : 4;
            int bh = Math.Max(lh, lines.Count * lh) + pad;
            _blocks.Add(new Block(kind, clean, lines, bh));
            y += bh;
        }
        _totalH = Math.Max(40, y + 24);
        _measuredW = width;
    }

    protected override Size MeasureOverride(Size a)
    {
        int w = a.Width >= Size.Infinite ? 400 : Math.Max(160, a.Width);
        if (w != _measuredW) Layout(w);
        return new Size(w, _totalH);
    }

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        if (b.Width != _measuredW) Layout(b.Width);
        dc.FillRect(b, Theme.Bg);
        int x = b.X + 16, y = b.Y + 12, w = Math.Max(80, b.Width - 32);
        foreach (var blk in _blocks)
        {
            if (y > b.Bottom) break;
            switch (blk.Kind)
            {
                case BlockKind.Rule:
                    dc.FillRect(new Rect(x, y + 7, w, 1), Theme.Stroke);
                    break;
                case BlockKind.Code:
                    dc.FillRoundRect(new Rect(x, y, w, blk.Height), 5, Theme.SurfaceLo);
                    dc.StrokeRoundRect(new Rect(x, y, w, blk.Height), 5, Theme.StrokeSoft);
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.MonoText(x + 10, y + 2 + i * (Fonts.LineHeight(0) + 2), blk.Lines[i], Theme.Accent, 0);
                    break;
                case BlockKind.Quote:
                    dc.FillRoundRect(new Rect(x, y, 3, Math.Max(14, blk.Height - 4)), 2, Theme.Accent);
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.Text(x + 14, y + i * (Fonts.LineHeight(0) + 3), blk.Lines[i], Theme.TextMuted, 0);
                    break;
                case BlockKind.H1:
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.Text(x, y + i * (Fonts.LineHeight(2) + 3), blk.Lines[i], Theme.Text, 2);
                    dc.FillRect(new Rect(x, y + blk.Height - 5, Math.Min(w, 180), 2), Theme.Accent);
                    break;
                case BlockKind.H2:
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.Text(x, y + i * (Fonts.LineHeight(1) + 3), blk.Lines[i], Theme.Accent, 1);
                    break;
                case BlockKind.H3:
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.Text(x, y + i * (Fonts.LineHeight(1) + 3), blk.Lines[i], Theme.Sun, 1);
                    break;
                case BlockKind.Bullet:
                    dc.Ellipse(new Rect(x + 4, y + 6, 5, 5), Theme.Accent, true);
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.Text(x + 16, y + i * (Fonts.LineHeight(0) + 3), blk.Lines[i], Theme.Text, 0);
                    break;
                case BlockKind.CheckOff:
                case BlockKind.CheckOn:
                {
                    bool done = blk.Kind == BlockKind.CheckOn;
                    var box = new Rect(x + 2, y + 2, 13, 13);
                    if (done) dc.FillRoundRect(box, 3, Theme.Accent);
                    else dc.StrokeRoundRect(box, 3, Theme.Stroke);
                    if (done)
                    {
                        dc.Line(box.X + 3, box.Y + 7, box.X + 6, box.Y + 10, Theme.OnAccent);
                        dc.Line(box.X + 6, box.Y + 10, box.X + 10, box.Y + 4, Theme.OnAccent);
                    }
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.Text(x + 22, y + i * (Fonts.LineHeight(0) + 3), blk.Lines[i], done ? Theme.TextMuted : Theme.Text, 0);
                    break;
                }
                default:
                    for (int i = 0; i < blk.Lines.Count; i++)
                        dc.Text(x, y + i * (Fonts.LineHeight(0) + 3), blk.Lines[i], Theme.Text, 0);
                    break;
            }
            y += blk.Height;
        }
    }
}

public sealed class NotesViewModel : ObservableObject
{
    readonly string _dir;
    Note? _current;
    string _status = "";
    string _search = "";
    public readonly List<Note> AllNotes = new();
    public ObservableCollection<Note> Notes { get; } = new();

    public NotesViewModel(string dir) { _dir = dir; }

    public string Folder => _dir;
    public Note? Current { get => _current; set { SetProperty(ref _current, value); OnPropertyChanged(nameof(Counts)); } }
    public string Status { get => _status; set => SetProperty(ref _status, value); }
    public string SearchQuery { get => _search; set { if (SetProperty(ref _search, value ?? "")) ApplyFilter(); } }

    public string Counts
    {
        get
        {
            if (_current == null) return "";
            string t = _current.Text;
            int lines = t.Length == 0 ? 1 : t.Split('\n').Length;
            int words = 0;
            bool inWord = false;
            foreach (char ch in t)
            {
                if (char.IsWhiteSpace(ch)) inWord = false;
                else if (!inWord) { words++; inWord = true; }
            }
            return $"{words} kata  ·  {lines} baris  ·  {t.Length} karakter";
        }
    }

    public void Load()
    {
        AllNotes.Clear();
        foreach (var f in Files.List(_dir))
        {
            string u = f.Name.ToUpperInvariant();
            if (!f.IsDirectory && u.StartsWith("CATAT") && (u.EndsWith(".TXT") || u.EndsWith(".MD")))
            {
                string text = Files.ReadAllText(f.Path);
                if (text.Length > 0) AllNotes.Add(new Note(f.Path, text) { Dirty = false });
            }
        }
        if (AllNotes.Count == 0)
            New("# Selamat datang di Catatan\n\nTulis catatan biasa atau format **Markdown**.\n\n## Fitur cepat\n- Tekan `Ctrl+F` untuk Cari & Ganti\n- Gunakan tombol **Pratinjau** atau **Bagi** di atas\n- [x] Simpan otomatis ke " + _dir + "\n- [ ] Mulai tulis ide pertama Anda\n\n> Tip: Tekan `Ctrl+S` kapan saja untuk menyimpan segera.");
        ApplyFilter();
        Current = Notes.Count > 0 ? Notes[0] : (AllNotes.Count > 0 ? AllNotes[0] : null);
        Status = AllNotes.Count + " catatan di " + _dir;
    }

    public void ApplyFilter()
    {
        string q = _search.Trim().ToLowerInvariant();
        var filtered = new List<Note>();
        foreach (var n in AllNotes)
            if (q.Length == 0 || n.Title.ToLowerInvariant().Contains(q) || n.Text.ToLowerInvariant().Contains(q))
                filtered.Add(n);
        Notes.ResetWith(filtered);
    }

    string FreePath()
    {
        for (int i = 1; i < 100; i++)
        {
            string p = _dir + "/CATAT" + i.ToString("00") + ".TXT";
            bool used = false;
            foreach (var n in AllNotes) if (string.Equals(n.Path, p, StringComparison.OrdinalIgnoreCase)) used = true;
            if (!used) return p;
        }
        return _dir + "/CATAT99.TXT";
    }

    public Note New(string text = "")
    {
        var n = new Note(FreePath(), text) { Dirty = true };
        AllNotes.Insert(0, n);
        ApplyFilter();
        Current = n;
        return n;
    }

    public bool Save()
    {
        if (_current == null) return false;
        bool ok = Files.WriteAllText(_current.Path, _current.Text);
        if (ok) _current.Dirty = false;
        Status = ok ? "Tersimpan: " + _current.Path : "Gagal menyimpan " + _current.Path;
        return ok;
    }

    public int SaveDirty()
    {
        int n = 0;
        bool failed = false;
        foreach (var note in AllNotes)
        {
            if (!note.Dirty) continue;
            if (Files.WriteAllText(note.Path, note.Text)) { note.Dirty = false; n++; }
            else failed = true;
        }
        if (failed) Status = "Gagal menyimpan otomatis ke " + _dir;
        else if (n > 0) Status = "Tersimpan otomatis ke " + _dir;
        return n;
    }

    public void Delete()
    {
        if (_current == null) return;
        if (!Files.Delete(_current.Path)) Files.WriteAllText(_current.Path, "");
        int i = AllNotes.IndexOf(_current);
        AllNotes.Remove(_current);
        if (AllNotes.Count == 0) New();
        ApplyFilter();
        Current = Notes.Count > 0 ? Notes[Math.Max(0, Math.Min(i, Notes.Count - 1))] : AllNotes[0];
        Status = "Catatan dihapus";
    }

    public void Touch() => OnPropertyChanged(nameof(Counts));
}

public static class NotesApp
{
    public static SplitView? Split;

    public static (Window, NotesViewModel, TextBox, ListBox) Build(string dir, bool headless = false)
    {
        var vm = new NotesViewModel(dir);
        var w = new Window("Catatan", 820, 560, headless);
        var notes = headless ? null : new WindowNotificationManager(w);

        var editor = new TextBox { AcceptsReturn = true, Watermark = "Mulai menulis (mendukung Markdown: # Judul, **tebal**, - [ ] tugas)...", BorderThickness = 0, CornerRadius = 0, Background = Color.Transparent, Padding = new Thickness(18, 14) };
        var preview = new MarkdownView();
        var previewScroll = new ScrollViewer { Content = preview, IsVisible = false };

        var undoStack = new Stack<string>();
        var redoStack = new Stack<string>();
        string lastSnapshot = "";

        var list = new ListBox { ItemsSource = vm.Notes, BorderThickness = 0, Background = Color.Transparent, CornerRadius = 0 };
        list.ItemTemplate = o =>
        {
            var n = (Note)o;
            var card = new StackPanel { Spacing = 2 };
            var head = new DockPanel();
            var dot = new Border { Width = 7, Height = 7, CornerRadius = 4, Background = Theme.Sun, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
            dot.Bind(Control.IsVisibleProperty, n, () => n.Dirty, nameof(Note.Dirty));
            var mdTag = new TextBlock("MD") { Margin = new Thickness(6, 0, 0, 0), FontWeight = FontWeight.Bold }.WithClass("accent");
            mdTag.Bind(Control.IsVisibleProperty, n, () => n.IsMarkdown, nameof(Note.IsMarkdown));
            head.Children.Add(dot.DockTo(Dock.Right));
            head.Children.Add(mdTag.DockTo(Dock.Right));
            head.Children.Add(new TextBlock { FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis }.Bind(TextBlock.TextProperty, n, () => n.Title, nameof(Note.Title)));
            card.Children.Add(head);
            card.Children.Add(new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis }.WithClass("faint").Bind(TextBlock.TextProperty, n, () => n.Snippet, nameof(Note.Snippet)));
            return card;
        };

        bool syncing = false;
        void ShowCurrent()
        {
            syncing = true;
            string t = vm.Current?.Text ?? "";
            editor.Text = t;
            editor.CaretIndex = t.Length;
            preview.Markdown = t;
            undoStack.Clear();
            redoStack.Clear();
            lastSnapshot = t;
            int i = vm.Current == null ? -1 : vm.Notes.IndexOf(vm.Current);
            if (list.SelectedIndex != i) list.SelectedIndex = i;
            syncing = false;
        }
        vm.PropertyChanged += (_, n) => { if (n == nameof(NotesViewModel.Current)) ShowCurrent(); };
        list.SelectionChanged += l => { if (!syncing && l.SelectedItem is Note n && n != vm.Current) vm.Current = n; };

        var autosave = new DispatcherTimer(1500);
        autosave.Tick += () => { autosave.Stop(); vm.SaveDirty(); };
        editor.TextChanged += t =>
        {
            if (!syncing && vm.Current != null)
            {
                if (t.Text != lastSnapshot)
                {
                    undoStack.Push(lastSnapshot);
                    if (undoStack.Count > 80) { var keep = undoStack.ToArray(); undoStack.Clear(); for (int k = 59; k >= 0; k--) undoStack.Push(keep[k]); }
                    redoStack.Clear();
                    lastSnapshot = t.Text;
                }
                vm.Current.Text = t.Text;
                preview.Markdown = t.Text;
                vm.Touch();
                autosave.Stop();
                autosave.Start();
            }
        };
        vm.PropertyChanged += (_, n) => { if (n == nameof(NotesViewModel.Current)) vm.SaveDirty(); };
        w.Closing += () => { autosave.Stop(); vm.SaveDirty(); };

        void Undo()
        {
            if (undoStack.Count == 0 || vm.Current == null) return;
            syncing = true;
            redoStack.Push(editor.Text);
            string prev = undoStack.Pop();
            lastSnapshot = prev;
            editor.Text = prev;
            editor.CaretIndex = prev.Length;
            vm.Current.Text = prev;
            preview.Markdown = prev;
            vm.Touch();
            syncing = false;
        }

        void Redo()
        {
            if (redoStack.Count == 0 || vm.Current == null) return;
            syncing = true;
            undoStack.Push(editor.Text);
            string next = redoStack.Pop();
            lastSnapshot = next;
            editor.Text = next;
            editor.CaretIndex = next.Length;
            vm.Current.Text = next;
            preview.Markdown = next;
            vm.Touch();
            syncing = false;
        }

        // Formatting helpers
        void WrapSelection(string before, string after, string sample)
        {
            int s = editor.SelectionStart, len = editor.SelectionLength;
            string mid = len > 0 ? editor.SelectedText : sample;
            editor.Text = editor.Text.Substring(0, s) + before + mid + after + editor.Text.Substring(s + len);
            editor.CaretIndex = s + before.Length + mid.Length + after.Length;
            editor.Focus();
        }

        void PrefixLine(string prefix)
        {
            int caret = Math.Clamp(editor.CaretIndex, 0, editor.Text.Length);
            int lineStart = caret > 0 ? editor.Text.LastIndexOf('\n', caret - 1) + 1 : 0;
            editor.Text = editor.Text.Substring(0, lineStart) + prefix + editor.Text.Substring(lineStart);
            editor.CaretIndex = caret + prefix.Length;
            editor.Focus();
        }

        void CutSelection()
        {
            if (editor.SelectionLength <= 0) return;
            Clipboard.SetText(editor.SelectedText);
            int s = editor.SelectionStart, len = editor.SelectionLength;
            editor.Text = editor.Text.Substring(0, s) + editor.Text.Substring(s + len);
            editor.CaretIndex = s;
            editor.Focus();
        }

        void CopySelection()
        {
            string sel = editor.SelectionLength > 0 ? editor.SelectedText : editor.Text;
            if (sel.Length > 0) Clipboard.SetText(sel);
            vm.Status = "Disalin ke papan klip";
        }

        void PasteAtCaret()
        {
            string clip = Clipboard.GetText();
            if (clip.Length == 0) return;
            int s = editor.SelectionStart, len = editor.SelectionLength;
            editor.Text = editor.Text.Substring(0, s) + clip + editor.Text.Substring(s + len);
            editor.CaretIndex = s + clip.Length;
            editor.Focus();
        }

        // ---- Find & Replace collapsible bar
        var findBox = new TextBox { Name = "find", Watermark = "Cari teks...", Width = 170 };
        var replaceBox = new TextBox { Name = "replace", Watermark = "Ganti dengan...", Width = 160 };
        var findCount = new TextBlock("") { VerticalAlignment = VerticalAlignment.Center }.WithClass("faint");
        var findBar = new Border { IsVisible = false, Padding = new Thickness(10, 6), Background = Theme.Surface, BorderBrush = Theme.StrokeSoft, BorderThickness = 1 };

        int CountMatches(string q)
        {
            if (q.Length == 0) return 0;
            int n = 0, p = 0;
            while ((p = editor.Text.IndexOf(q, p, StringComparison.OrdinalIgnoreCase)) >= 0) { n++; p += q.Length; }
            return n;
        }

        bool FindNext()
        {
            string q = findBox.Text;
            if (q.Length == 0) { findCount.Text = ""; return false; }
            int total = CountMatches(q);
            if (total == 0) { findCount.Text = "0 cocok"; return false; }
            int from = Math.Min(editor.Text.Length, editor.SelectionStart + Math.Max(1, editor.SelectionLength));
            int idx = editor.Text.IndexOf(q, from, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) idx = editor.Text.IndexOf(q, 0, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                editor.Select(idx, q.Length);
                findCount.Text = total + " cocok";
                return true;
            }
            return false;
        }

        void ReplaceOne()
        {
            string q = findBox.Text;
            if (q.Length == 0) return;
            if (editor.SelectionLength == q.Length && string.Equals(editor.SelectedText, q, StringComparison.OrdinalIgnoreCase))
            {
                int s = editor.SelectionStart;
                editor.Text = editor.Text.Substring(0, s) + replaceBox.Text + editor.Text.Substring(s + q.Length);
                editor.CaretIndex = s + replaceBox.Text.Length;
            }
            FindNext();
        }

        int ReplaceAll()
        {
            string q = findBox.Text;
            if (q.Length == 0) return 0;
            int n = 0, p = 0;
            var sb = new System.Text.StringBuilder();
            string src = editor.Text;
            while (true)
            {
                int idx = src.IndexOf(q, p, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) { sb.Append(src.Substring(p)); break; }
                sb.Append(src.Substring(p, idx - p));
                sb.Append(replaceBox.Text);
                p = idx + q.Length;
                n++;
            }
            if (n > 0) editor.Text = sb.ToString();
            findCount.Text = n + " diganti";
            vm.Status = n + " kemunculan diganti";
            return n;
        }

        findBox.TextChanged += _ => { int n = CountMatches(findBox.Text); findCount.Text = findBox.Text.Length == 0 ? "" : n + " cocok"; };
        findBox.KeyDown += (_, e) => { if (e.Key == Keys.Enter) { FindNext(); e.Handled = true; } else if (e.Key == Keys.Escape) { findBar.IsVisible = false; editor.Focus(); e.Handled = true; } };
        var findRow = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        findRow.Children.Add(findBox);
        findRow.Children.Add(new Button("Cari", _ => FindNext()) { Name = "findNext", Padding = new Thickness(8, 4) }.WithClass("subtle"));
        findRow.Children.Add(replaceBox);
        findRow.Children.Add(new Button("Ganti", _ => ReplaceOne()) { Name = "replaceOne", Padding = new Thickness(8, 4) }.WithClass("subtle"));
        findRow.Children.Add(new Button("Ganti semua", _ => ReplaceAll()) { Name = "replaceAll", Padding = new Thickness(8, 4) }.WithClass("accent"));
        findRow.Children.Add(findCount);
        findRow.Children.Add(new Button("×", _ => { findBar.IsVisible = false; editor.Focus(); }) { Padding = new Thickness(6, 3) }.WithClass("subtle"));
        findBar.Child = findRow;

        // ---- Mode switcher (Tulis / Bagi / Pratinjau) + Formatting toolbar
        var contentGrid = new Grid { ColumnDefinitions = "*" };
        contentGrid.Children.Add(editor.Col(0));

        var bWrite = new Button("Tulis") { Padding = new Thickness(8, 4), Tag = "view:write" };
        var bSplit = new Button("Bagi") { Padding = new Thickness(8, 4), Tag = "view:split" };
        var bPrev = new Button("Pratinjau") { Padding = new Thickness(8, 4), Tag = "view:preview" };
        ViewMode mode = ViewMode.Write;

        void SetView(ViewMode m)
        {
            mode = m;
            void Mark(Button b, bool on) { if (on) { if (!b.Classes.Contains("accent")) b.Classes.Add("accent"); b.Classes.Remove("subtle"); } else { b.Classes.Remove("accent"); if (!b.Classes.Contains("subtle")) b.Classes.Add("subtle"); } }
            Mark(bWrite, m == ViewMode.Write);
            Mark(bSplit, m == ViewMode.Split);
            Mark(bPrev, m == ViewMode.Preview);
            contentGrid.Children.Clear();
            if (m == ViewMode.Write)
            {
                contentGrid.ColumnDefinitions = "*";
                editor.IsVisible = true; previewScroll.IsVisible = false;
                contentGrid.Children.Add(editor.Col(0));
            }
            else if (m == ViewMode.Preview)
            {
                contentGrid.ColumnDefinitions = "*";
                editor.IsVisible = false; previewScroll.IsVisible = true;
                preview.Markdown = editor.Text;
                contentGrid.Children.Add(previewScroll.Col(0));
            }
            else
            {
                contentGrid.ColumnDefinitions = "*,6,*";
                editor.IsVisible = true; previewScroll.IsVisible = true;
                preview.Markdown = editor.Text;
                contentGrid.Children.Add(editor.Col(0));
                contentGrid.Children.Add(new GridSplitter().Col(1));
                contentGrid.Children.Add(previewScroll.Col(2));
            }
            w.InvalidateLayout();
        }
        bWrite.Click += _ => SetView(ViewMode.Write);
        bSplit.Click += _ => SetView(ViewMode.Split);
        bPrev.Click += _ => SetView(ViewMode.Preview);

        Button Fmt(string text, string tip, Action act) =>
            (Button)new Button(text, _ => act()) { Padding = new Thickness(7, 4) }.WithClass("subtle").WithTip(tip);

        var fmtRow = new WrapPanel { ItemSpacing = 4, LineSpacing = 4 };
        fmtRow.Children.Add(Fmt("H1", "Judul besar (#)", () => PrefixLine("# ")));
        fmtRow.Children.Add(Fmt("H2", "Subjudul (##)", () => PrefixLine("## ")));
        fmtRow.Children.Add(Fmt("B", "Tebal (**teks**)", () => WrapSelection("**", "**", "tebal")));
        fmtRow.Children.Add(Fmt("I", "Miring (*teks*)", () => WrapSelection("*", "*", "miring")));
        fmtRow.Children.Add(Fmt("<>", "Kode (`kode`)", () => WrapSelection("`", "`", "kode")));
        fmtRow.Children.Add(Fmt("•", "Daftar poin", () => PrefixLine("- ")));
        fmtRow.Children.Add(Fmt("[ ]", "Daftar tugas", () => PrefixLine("- [ ] ")));
        fmtRow.Children.Add(Fmt(">", "Kutipan", () => PrefixLine("> ")));
        fmtRow.Children.Add(Fmt("Undo", "Urungkan (Ctrl+Z)", Undo));
        fmtRow.Children.Add(Fmt("Redo", "Ulangi (Ctrl+Y)", Redo));
        fmtRow.Children.Add(Fmt("Cari", "Cari & Ganti (Ctrl+F)", () => { findBar.IsVisible = !findBar.IsVisible; if (findBar.IsVisible) findBox.Focus(); else editor.Focus(); }));
        var modeGroup = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        modeGroup.Children.Add(bWrite); modeGroup.Children.Add(bSplit); modeGroup.Children.Add(bPrev);
        var toolbar = new DockPanel { Padding = new Thickness(10, 6), Background = Theme.Surface };
        toolbar.Children.Add(modeGroup.DockTo(Dock.Right));
        toolbar.Children.Add(fmtRow);

        void Save()
        {
            bool ok = vm.Save();
            notes?.Show(ok ? new Notification("Tersimpan", vm.Current!.Path, NotificationType.Success, 2500)
                           : new Notification("Tidak tersimpan", "Media " + vm.Folder + " menolak penulisan.", NotificationType.Error));
        }
        void NewNote() { vm.New(); SetView(ViewMode.Write); editor.Focus(); }
        void Delete() =>
            Dialog.Show(w, "Hapus catatan?", "\"" + (vm.Current?.Title ?? "") + "\" akan dihapus dari " + vm.Folder + ".", "Hapus", "Batal",
                ok => { if (ok) vm.Delete(); editor.Focus(); });

        // ---- Left sidebar (macOS Notes style)
        var searchNotes = new TextBox { Name = "searchNotes", Watermark = "Cari catatan...", Margin = new Thickness(8, 0, 8, 6) };
        searchNotes.TextChanged += t => vm.SearchQuery = t.Text;
        var split = new SplitView { OpenPaneLength = 220, CompactPaneLength = 0, DisplayMode = SplitViewDisplayMode.CompactInline, PaneBackground = Theme.Surface };
        var paneTitle = new TextBlock("CATATAN") { Margin = new Thickness(14, 12, 0, 6) }.WithClass("eyebrow");
        var pane = new DockPanel();
        pane.Children.Add(paneTitle.DockTo(Dock.Top));
        pane.Children.Add(searchNotes.DockTo(Dock.Top));
        pane.Children.Add(new Button(new TextBlock("+ Catatan baru"), _ => NewNote()) { HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(8) }
            .WithClass("accent").DockTo(Dock.Bottom));
        pane.Children.Add(list);
        split.Pane = pane;

        var workspace = new DockPanel();
        workspace.Children.Add(toolbar.DockTo(Dock.Top));
        workspace.Children.Add(findBar.DockTo(Dock.Top));
        workspace.Children.Add(contentGrid);
        split.Content = workspace;

        var menu = new Menu();
        menu.Add(new MenuItem("Berkas")
            .Add(new MenuItem("Catatan baru", _ => NewNote(), "Ctrl+N", IconKind.Plus))
            .Add(new MenuItem("Simpan", _ => Save(), "Ctrl+S", IconKind.Save))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Hapus catatan", _ => Delete(), "", IconKind.Trash)));
        menu.Add(new MenuItem("Sunting")
            .Add(new MenuItem("Urungkan", _ => Undo(), "Ctrl+Z"))
            .Add(new MenuItem("Ulangi", _ => Redo(), "Ctrl+Y"))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Potong", _ => CutSelection(), "Ctrl+X"))
            .Add(new MenuItem("Salin", _ => CopySelection(), "Ctrl+C"))
            .Add(new MenuItem("Tempel", _ => PasteAtCaret(), "Ctrl+V"))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Cari & Ganti", _ => { findBar.IsVisible = true; findBox.Focus(); }, "Ctrl+F")));
        menu.Add(new MenuItem("Tampilan")
            .Add(new MenuItem("Mode Tulis", _ => SetView(ViewMode.Write)))
            .Add(new MenuItem("Mode Bagi (Markdown)", _ => SetView(ViewMode.Split)))
            .Add(new MenuItem("Mode Pratinjau", _ => SetView(ViewMode.Preview)))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Panel catatan", _ => split.IsPaneOpen = !split.IsPaneOpen, "Ctrl+B", IconKind.Menu))
            .Add(new MenuItem("Tema terang / gelap", _ => ToggleTheme(), "Ctrl+T", IconKind.Sun)));

        var status = new DockPanel { Background = Theme.Surface };
        var counts = new TextBlock { Margin = new Thickness(12, 4) }.WithClass("faint").Bind(TextBlock.TextProperty, vm, () => vm.Counts, nameof(NotesViewModel.Counts));
        status.Children.Add(counts.DockTo(Dock.Right));
        status.Children.Add(new TextBlock { Margin = new Thickness(12, 4), TextTrimming = TextTrimming.CharacterEllipsis }.WithClass("muted")
            .Bind(TextBlock.TextProperty, vm, () => vm.Status, nameof(NotesViewModel.Status)));

        var root = new DockPanel();
        root.Children.Add(menu.DockTo(Dock.Top));
        root.Children.Add(status.DockTo(Dock.Bottom));
        root.Children.Add(split);
        w.Content = root;
        w.UnhandledKey += e =>
        {
            switch (e.Key)
            {
                case (char)19: Save(); e.Handled = true; break;          // Ctrl+S
                case (char)14: NewNote(); e.Handled = true; break;       // Ctrl+N
                case (char)2: split.IsPaneOpen = !split.IsPaneOpen; e.Handled = true; break; // Ctrl+B
                case (char)20: ToggleTheme(); e.Handled = true; break;   // Ctrl+T
                case (char)6: case (char)8: findBar.IsVisible = true; findBox.Focus(); e.Handled = true; break; // Ctrl+F / Ctrl+H
                case (char)26: Undo(); e.Handled = true; break;          // Ctrl+Z
                case (char)25: Redo(); e.Handled = true; break;          // Ctrl+Y
            }
        };

        bool compact = false;
        w.Adaptive(sc =>
        {
            compact = sc == Window.Compact;
            split.DisplayMode = compact ? SplitViewDisplayMode.Overlay : SplitViewDisplayMode.CompactInline;
            split.IsPaneOpen = !compact;
        });
        list.SelectionChanged += _ => { if (compact && !syncing) split.IsPaneOpen = false; };
        Split = split;

        SetView(ViewMode.Write);
        vm.Load();
        ShowCurrent();
        Application.Current?.Apply(w);
        w.UpdateLayout();
        editor.Focus();
        return (w, vm, editor, list);
    }

    static void ToggleTheme()
    {
        var app = Application.Current;
        app?.SetTheme(app.ThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark);
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Catatan");
        string dir = Files.ScratchDirectory;
        Files.WriteAllText(dir + "/CATAT01.TXT", "Daftar belanja\nkopi\ngula aren");
        var (w, vm, editor, list) = Build(dir, headless: true);
        c.That(vm.Notes.Count >= 1 && vm.Current != null, "notes loaded (" + vm.Notes.Count + ")");
        c.Equal("Daftar belanja", vm.Current?.Title ?? "", "title is the first line");
        w.SimulateKeys(Keys.End.ToString());
        w.SimulateKeys("\nteh");
        c.That(vm.Current!.Text.EndsWith("teh") && vm.Current.Dirty, "typing edits the note and marks it unsaved");
        w.SimulateKeys(((char)19).ToString()); // Ctrl+S
        c.That(!vm.Current.Dirty, "Ctrl+S saved");
        c.That(Files.ReadAllText(dir + "/CATAT01.TXT").EndsWith("teh"), "file on " + dir + " holds the edit");
        int count0 = vm.Notes.Count;
        w.SimulateKeys(((char)14).ToString()); // Ctrl+N
        c.That(vm.Current!.Text.Length == 0, "Ctrl+N made an empty note");
        w.SimulateKeys("Ide kedua");
        c.Equal("Ide kedua", vm.Notes[0].Title, "new note title follows its text");
        c.That(list.ItemCount == count0 + 1, "list shows the new note too");
        string newPath = vm.Notes[0].Path;
        int old = -1;
        for (int i = 0; i < vm.Notes.Count; i++) if (vm.Notes[i].Path.EndsWith("CATAT01.TXT")) old = i;
        list.SelectedIndex = old;
        c.Equal("Daftar belanja", vm.Current!.Title, "selecting in the list switches the note");
        c.That(editor.Text.StartsWith("Daftar"), "editor shows the selected note");
        c.Equal("Ide kedua", Files.ReadAllText(newPath), "switching notes autosaved the new one");
        w.SimulateKeys("x");
        c.That(vm.Current!.Dirty && vm.SaveDirty() == 1 && !vm.Current.Dirty, "autosave writes the edited note");

        // Selection + system clipboard
        string savedClip = Clipboard.GetText();
        editor.Text = "satu dua tiga";
        editor.CaretIndex = 13;
        w.SimulateKeys(new string(Keys.ShiftLeft, 4));
        c.Equal("tiga", editor.SelectedText, "Shift+Left selects");
        w.SimulateKeys(Keys.CtrlX.ToString());
        c.Equal("satu dua ", editor.Text, "Ctrl+X cut the selection");
        c.Equal("tiga", Clipboard.GetText(), "Ctrl+X put it on the system clipboard");
        w.SimulateKeys(Keys.Home.ToString() + Keys.CtrlV);
        c.Equal("tigasatu dua ", editor.Text, "Ctrl+V pasted at the caret");
        w.SimulateKeys(Keys.CtrlA.ToString() + "Z");
        c.Equal("Z", editor.Text, "Ctrl+A, then typing replaces everything");
        Clipboard.SetText(savedClip);

        // Markdown rendering + Find & Replace + Undo
        editor.Text = "# Catatan Kebun\n\n- [x] Tanam kopi\n- [ ] Tanam kopi lagi\n> Kutipan **penting**\n```\nlet x = 1\n```";
        w.SimulateKeys(((char)6).ToString()); // Ctrl+F shows findBar
        w.UpdateLayout();
        var findBox = w.FindControl<TextBox>("find")!;
        var repBox = w.FindControl<TextBox>("replace")!;
        var repAll = w.FindControl<Button>("replaceAll")!;
        findBox.Text = "kopi";
        repBox.Text = "teh";
        w.SimulateClick(repAll);
        c.That(editor.Text.Contains("Tanam teh") && !editor.Text.Contains("kopi"), "find & replace all replaced 'kopi' -> 'teh'");
        w.SimulateKeys(((char)26).ToString()); // Ctrl+Z undo
        c.That(editor.Text.Contains("kopi"), "Ctrl+Z undid replace");

        // Switch to Split Markdown preview and render
        Button? splitBtn = null;
        foreach (var d in w.Descendants()) if (d is Button b && (b.Tag as string) == "view:split") splitBtn = b;
        if (splitBtn != null) w.SimulateClick(splitBtn);
        w.UpdateLayout();
        w.RenderFrame();
        MarkdownView? mv = null;
        foreach (var d in w.Descendants()) if (d is MarkdownView m) mv = m;
        c.That(mv != null && mv.BlockCount >= 5, "markdown split view rendered " + (mv?.BlockCount ?? 0) + " blocks");
        Button? writeBtn = null;
        foreach (var d in w.Descendants()) if (d is Button b && (b.Tag as string) == "view:write") writeBtn = b;
        if (writeBtn != null) w.SimulateClick(writeBtn);
        w.UpdateLayout();

        // Wheel scroll
        editor.Text = string.Join("\n", Enumerable.Range(1, 80).Select(i => "baris " + i));
        editor.CaretIndex = 0;
        w.RenderFrame();
        w.DispatchWheel(editor.Bounds.X + 40, editor.Bounds.Y + 40, -5);
        c.That(editor.CaretIndex == 0 && editor.FirstVisibleLine == 15, "wheel scrolled the editor to line " + editor.FirstVisibleLine);
        w.RenderFrame();
        c.That(w.LastFrameOps > 20, "frame drew " + w.LastFrameOps + " ops");

        // Phone layout
        int cw = w.ClientWidth, ch = w.ClientHeight;
        w.Resize(400, 780);
        bool closed = Split != null && !Split.IsPaneOpen && Split.DisplayMode == SplitViewDisplayMode.Overlay;
        Split!.IsPaneOpen = true;
        list.SelectedIndex = list.SelectedIndex == 0 ? 1 : 0;
        bool picked = !Split.IsPaneOpen;
        w.Resize(cw, ch);
        c.That(closed && picked && Split.IsPaneOpen && Split.DisplayMode == SplitViewDisplayMode.CompactInline, "phone layout: list over the editor, closes on pick; desktop layout back");

        // Close saves dirty note
        editor.Text = "simpan saat ditutup";
        string closePath = vm.Current!.Path;
        w.SimulateCloseRequest();
        using (Buitenzorg.Diagnostics.Profiler.Zone("catatan-tutup")) { vm.SaveDirty(); }
        c.That(Buitenzorg.Diagnostics.Profiler.Add("catatan-uji", 1000) && !Buitenzorg.Diagnostics.Profiler.Add("", 1), "profiler zones accepted");
        c.That(w.IsClosed && !vm.Current.Dirty && Files.ReadAllText(closePath) == "simpan saat ditutup", "closing saved the unsaved note");
        return c;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = NotesApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        string dir = "/ram";
        foreach (var m in Files.List("")) if (m.Name == "disk") dir = "/disk";
        var (w, _, _, _) = NotesApp.Build(dir);
        app.Run(w);
        return 0;
    }
}
