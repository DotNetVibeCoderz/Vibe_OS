// Al-Qur'an -- a Qur'an reader for Buitenzorg OS.
//
// Buitenzorg.UI draws the window (index, reader, player bar, settings sheet);
// System.Drawing draws what the kernel's text cannot: the Arabic script
// (joining, ligatures, marks -- shaped by RustBCL's rustybuzz on the device),
// the illuminated surah headers, the number medallions and the icons.
// Recitation is streamed per ayah from the internet and kept for offline use.

using System.Text;
using System.Threading;
using Buitenzorg.App;
using Buitenzorg.Net;
using Buitenzorg.UI;
using HttpClient = Buitenzorg.Net.HttpClient;
using Window = Buitenzorg.UI.Window;

namespace MQuran;

public sealed class QuranApp
{
    public readonly Quran Q;
    public readonly Store Store;
    public readonly Recitation Rec;
    public readonly Tafsir Tafsir;
    public readonly Window W;
    public readonly Sidebar Sidebar;
    public readonly Reader Reader;
    public readonly PlayerBar Bar;
    public readonly Sheet Sheet;
    public readonly QuranView Root;
    public Palette P;
    public int SurahNo = 1;
    public bool ListShown;
    public readonly string AppDir;
    readonly DispatcherTimer _pump = new DispatcherTimer(100);
    DispatcherTimer _searchDelay;
    long _lastSave;

    /// <summary>Where translations come from (tests point it at a local server).</summary>
    public static string TranslationBase = "https://tanzil.net/trans/?type=txt-2&transID=";
    public bool Downloading;
    public string DownloadNote = "";

    public bool Compact => W.ClientWidth < 640;

    public QuranApp(bool headless, string dataDir = null, string appDir = null, int width = 1060, int height = 660)
    {
        dataDir ??= FindData();
        AppDir = appDir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/MQURAN" : Path.Combine(Path.GetTempPath(), "MQURAN-HOST"));
        Q = new Quran(dataDir);
        Store = new Store(AppDir);
        P = Store.Dark ? Palette.Isya : Palette.Subuh;
        Art.Init(dataDir);
        LoadTranslations();
        Rec = new Recitation(Q, AppDir + "/AUDIO") { Reciter = Reciters.Find(Store.Reciter), AutoNext = Store.AutoNext, Repeat = Store.Repeat };
        Tafsir = new Tafsir(Q, AppDir + "/TAFSIR");
        // a surah download reports from its worker thread: redraw on the UI thread
        Rec.DownloadChanged += () => Dispatcher.Post(() =>
        {
            Sheet?.InvalidateVisual();
            var d = Rec.Download;
            if (d != null && !d.Running)
            {
                Sidebar?.InvalidateVisual();
                string name = Q.SurahOf(d.Surah).Latin;
                if (d.Cancel) Toast("Unduhan " + name + " dibatalkan (" + d.Done + "/" + d.Total + ")");
                else if (d.Done == d.Total) Toast(name + " tersimpan untuk didengar offline");
                else Toast("Unduhan " + name + " gagal: " + d.Error);
            }
        });
        Rec.Started += a =>
        {
            if (a.Surah != SurahNo) Open(a, false);
            if (!Reader.OnPage(a.Ayah)) Reader.Reveal(a.Ayah, true, false);
            Store.LastRead = a;
            Reader.InvalidateVisual();
        };
        Rec.Finished += () => { Reader.InvalidateVisual(); Bar.InvalidateVisual(); };

        W = new Window("Al-Qur'an", width, height, headless);
        Motion.Window = W;
        Sidebar = new Sidebar(this);
        Reader = new Reader(this);
        Bar = new PlayerBar(this);
        Sheet = new Sheet(this);
        Root = new QuranView(this);
        W.Content = Root;
        Application.Current?.SetTheme(Store.Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Sidebar.Recolor();
        _pump.Tick += () =>
        {
            Rec.Pump();
            if (Rec.Active || Rec.Loading) { Reader.InvalidateVisual(); Bar.InvalidateVisual(); }
            else _pump.Stop();
        };
        W.Closing += () => { Rec.Stop(); Store.LastRead = Reader.TopAyah; Store.Save(); };
        W.UnhandledKey += e =>
        {
            if (e.Key == '/' || e.Key == (char)6) { SearchBox().Focus(); e.Handled = true; }
            else if (e.Key == Keys.Escape && Sheet.IsOpen) { Sheet.Close(); e.Handled = true; }
        };
        W.Adaptive(sc => { Reader.Relayout(); Root.InvalidateMeasure(); });
        Application.Current?.Apply(W);
        var last = Store.LastRead;
        Open(last.IsValid ? last : new AyahRef(1, 1), false);
        W.UpdateLayout();
        Sidebar.Show(ListMode.Surah);
    }

    TextBox SearchBox() => Sidebar.SearchBox;

    /// <summary>The data folder: /disk/QURAN on the device, assets/quran in a checkout.</summary>
    static string FindData()
    {
        if (File.Exists("/disk/QURAN/META.TXT")) return "/disk/QURAN";
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string p = Path.Combine(dir.FullName, "assets", "quran");
            if (File.Exists(Path.Combine(p, "META.TXT"))) return p;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Qur'an data not found (/disk/QURAN or assets/quran)");
    }

    /// <summary>Start-up options: --open S:A, --theme light|dark, --search TEXT, --sheet, --reciters, --play, --size W H.</summary>
    public void Apply(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--open" && Store.TryRef(v, out var r)) { Open(r, true); i++; }
            else if (a == "--theme") { SetDark(v != "light"); i++; }
            else if (a == "--search") { SearchBox().Text = v; RunSearch(v); i++; }
            else if (a == "--sheet") Sheet.Open(Sheet.Section.Top);
            else if (a == "--reciters") Sheet.Open(Sheet.Section.Reciter);
            else if (a == "--tafsir" && Store.TryRef(v, out var tr)) { Open(tr, false); ShowTafsir(tr); i++; }
            else if (a == "--play") PlayFrom(Reader.TopAyah);
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h)) { W.Resize(w, h); i += 2; }
        }
    }

    // ---- navigation ------------------------------------------------------------------

    /// <summary>Show surah `r.Surah` with ayah `r.Ayah` at the top (`flash` = it glows).</summary>
    public void Open(AyahRef r, bool flash)
    {
        r = new AyahRef(Math.Clamp(r.Surah, 1, 114), Math.Max(1, r.Ayah));
        r.Ayah = Math.Min(r.Ayah, Q.SurahOf(r.Surah).Ayahs);
        bool same = r.Surah == SurahNo && Reader.Bounds.Width > 0;
        SurahNo = r.Surah;
        if (!same) { Reader.Relayout(); Reader.Top = 0; Reader.TopOff = 0; }
        if (!same && Store.Tajweed) LoadTajweed();
        W?.UpdateLayout();
        // ayah 1 opens with the surah's header in view
        if (r.Ayah > 1) Reader.Reveal(r.Ayah, same, flash);
        else { Reader.Reveal(0, same, false); if (flash) Reader.Flash(1); }
        Store.LastRead = r;
        if (Clock.Now - _lastSave > 2000) { Store.Save(); _lastSave = Clock.Now; }
        if (Compact) ListShown = false;
        Sidebar.ScrollToSelection();
        Root?.InvalidateMeasure();
        W?.InvalidateVisual();
        Reader.Focus();
    }

    public void ShowList(bool on) { ListShown = on; Root.InvalidateMeasure(); W.InvalidateVisual(); }

    // ---- actions ---------------------------------------------------------------------

    public bool ToggleMark(AyahRef r)
    {
        bool on = Store.ToggleMark(r);
        Toast(on ? "Ditandai · " + Q.SurahOf(r.Surah).Latin + " " + r : "Tanda dihapus · " + r);
        Sidebar.InvalidateVisual();
        Reader.InvalidateVisual();
        return on;
    }

    public string CopyText(AyahRef r)
    {
        var sb = new StringBuilder();
        sb.Append(Q.ArabicOf(r)).Append('\n');
        string id = Q.Translation(r, false), en = Q.Translation(r, true);
        if (id.Length > 0) sb.Append('\n').Append(id).Append('\n');
        if (en.Length > 0) sb.Append('\n').Append(en).Append('\n');
        sb.Append("\n(QS ").Append(Q.SurahOf(r.Surah).Latin).Append(' ').Append(r).Append(')');
        return sb.ToString();
    }

    public void Copy(AyahRef r)
    {
        Clipboard.SetText(CopyText(r));
        Toast("Disalin · QS " + Q.SurahOf(r.Surah).Latin + " " + r);
    }

    public void PlayFrom(AyahRef r)
    {
        Rec.Reciter = Reciters.Find(Store.Reciter);
        Rec.AutoNext = Store.AutoNext;
        Rec.Repeat = Store.Repeat;
        _pump.Start();
        Rec.Play(r, new AyahRef(r.Surah, Q.SurahOf(r.Surah).Ayahs));
        if (Rec.Status.Length > 0) Toast(Rec.Status);
        Bar.InvalidateVisual();
    }

    public void SetReciter(Reciter r)
    {
        Store.Reciter = r.Id;
        Store.Save();
        bool was = Rec.Active;
        var at = Rec.Current;
        Rec.Reciter = r;
        Toast("Qari: " + r.Name);
        if (was) PlayFrom(at);
        Bar.InvalidateVisual();
    }

    public void SetDark(bool dark)
    {
        Store.Dark = dark;
        Store.Save();
        P = dark ? Palette.Isya : Palette.Subuh;
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Sidebar.Recolor();
        Reader.Relayout();
        W.InvalidateVisual();
    }

    public void SettingsChanged()
    {
        Store.Save();
        Reader.Relayout();
        Sidebar.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void Toast(string s) => Root?.Toast(s);

    // ---- tajwid ---------------------------------------------------------------------------

    TajweedText[] _tajweed;
    int _tajweedSurah, _tajweedGen;
    public bool TajweedLoading;
    public string TajweedError = "";

    /// <summary>The coloured text of `r`, or null (tajwid off, or the surah not here yet).</summary>
    public TajweedText TajweedOf(AyahRef r) =>
        Store.Tajweed && _tajweed != null && _tajweedSurah == r.Surah && r.Ayah >= 1 && r.Ayah <= _tajweed.Length ? _tajweed[r.Ayah - 1] : null;

    /// <summary>True when the reader shows the open surah in colour.</summary>
    public bool TajweedShown => Store.Tajweed && _tajweed != null && _tajweedSurah == SurahNo;

    public void SetTajweed(bool on)
    {
        Store.Tajweed = on;
        if (on) LoadTajweed(); else TajweedLoading = false;
        SettingsChanged();
    }

    /// <summary>The open surah's tajwid text: the copy on disk, else fetched on a worker.</summary>
    public void LoadTajweed(bool wait = false)
    {
        int surah = SurahNo, gen = ++_tajweedGen;
        var have = Tafsir.Cached(Tajweed.Edition, surah);
        if (have != null) { _tajweed = Tajweed.ParseSurah(have, surah); _tajweedSurah = surah; TajweedLoading = false; TajweedError = ""; return; }
        TajweedLoading = true;
        TajweedError = "";
        void Work()
        {
            TajweedText[] t = null;
            string err = "";
            try { t = Tajweed.ParseSurah(Tafsir.Get(Tajweed.Edition, surah), surah); } catch (Exception x) { err = x.Message; }
            void Done()
            {
                if (gen != _tajweedGen) return;
                TajweedLoading = false;
                TajweedError = err;
                if (t != null) { _tajweed = t; _tajweedSurah = surah; Reader.Relayout(); }
                Sheet?.InvalidateVisual();
                W?.InvalidateVisual();
            }
            if (wait) Done(); else Dispatcher.Post(Done);
        }
        if (wait) Work(); else new Thread(Work).Start();
    }

    // ---- tafsir -------------------------------------------------------------------------

    public AyahRef TafsirAyah = new AyahRef(1, 1);
    string[] _tafsirText;
    int _tafsirSurah, _tafsirGen;
    public bool TafsirLoading;
    public string TafsirError = "";

    /// <summary>Open the tafsir of `r` in the sheet (fetching the surah's commentary if needed).</summary>
    public void ShowTafsir(AyahRef r, bool wait = false)
    {
        TafsirAyah = r;
        Sheet.Open(Sheet.Section.Tafsir);
        LoadTafsir(wait);
    }

    public TafsirEdition TafsirEdition => Tafsir.Find(Store.Tafsir);

    /// <summary>The commentary on the ayah in view, null while it loads or after a failure.</summary>
    public string TafsirText => _tafsirText != null && _tafsirSurah == TafsirAyah.Surah && TafsirAyah.Ayah <= _tafsirText.Length ? _tafsirText[TafsirAyah.Ayah - 1] : null;

    public void LoadTafsir(bool wait = false)
    {
        var e = TafsirEdition;
        int surah = TafsirAyah.Surah;
        int gen = ++_tafsirGen;
        var have = Tafsir.Cached(e, surah);
        if (have != null) { _tafsirText = have; _tafsirSurah = surah; TafsirLoading = false; TafsirError = ""; Sheet.Reset(); return; }
        _tafsirText = null;
        TafsirLoading = true;
        TafsirError = "";
        void Work()
        {
            string[] a = null;
            string err = "";
            try { a = Tafsir.Get(e, surah); } catch (Exception x) { err = x.Message; }
            void Done()
            {
                if (gen != _tafsirGen) return; // the reader moved on meanwhile
                _tafsirText = a;
                _tafsirSurah = surah;
                TafsirError = err;
                TafsirLoading = false;
                Sheet.Reset();
            }
            if (wait) Done(); else Dispatcher.Post(Done);
        }
        if (wait) Work(); else new Thread(Work).Start();
        Sheet.Reset();
    }

    public void SetTafsirEdition(TafsirEdition e)
    {
        if (Store.Tafsir == e.Id) return;
        Store.Tafsir = e.Id;
        Store.Save();
        LoadTafsir();
    }

    /// <summary>The tafsir of the ayah before / after the one in view (across surahs).</summary>
    public void TafsirStep(int delta)
    {
        var a = TafsirAyah;
        if (delta > 0) a = a.Ayah < Q.SurahOf(a.Surah).Ayahs ? new AyahRef(a.Surah, a.Ayah + 1) : a.Surah < 114 ? new AyahRef(a.Surah + 1, 1) : a;
        else a = a.Ayah > 1 ? new AyahRef(a.Surah, a.Ayah - 1) : a.Surah > 1 ? new AyahRef(a.Surah - 1, Q.SurahOf(a.Surah - 1).Ayahs) : a;
        if (a.Surah == TafsirAyah.Surah && a.Ayah == TafsirAyah.Ayah) return;
        bool reload = a.Surah != TafsirAyah.Surah;
        TafsirAyah = a;
        if (a.Surah != SurahNo) Open(a, false);
        else if (!Reader.OnPage(a.Ayah)) Reader.Reveal(a.Ayah, true, false);
        if (reload) LoadTafsir(); else Sheet.Reset();
    }

    // ---- search ------------------------------------------------------------------------

    public void SearchChanged(string text)
    {
        _searchDelay?.Stop();
        _searchDelay = DispatcherTimer.RunOnce(text.Length == 0 ? 1 : 300, () => RunSearch(text));
    }

    public List<Hit> RunSearch(string text)
    {
        var hits = Search.Run(Q, text);
        Sidebar.ShowResults(text.Trim(), hits);
        return hits;
    }

    /// <summary>Enter in the search box: open the first hit.</summary>
    public void SearchEnter()
    {
        var hits = RunSearch(SearchBox().Text);
        if (hits.Count > 0) { Open(hits[0].Ref, !hits[0].IsSurah); }
    }

    // ---- translations ------------------------------------------------------------------

    string TranslationFile(bool english) => AppDir + (english ? "/EN.TXT" : "/ID.TXT");

    void LoadTranslations()
    {
        foreach (bool en in new[] { false, true })
        {
            string f = TranslationFile(en);
            if (!File.Exists(f)) continue;
            try
            {
                var t = AyahText.Parse(Encoding.UTF8.GetString(File.ReadAllBytes(f)), Q.SurahStart);
                if (t.Count > 0) { if (en) Q.English = t; else Q.Indonesian = t; }
            }
            catch (Exception) { }
        }
    }

    /// <summary>Fetch the missing translations (Tanzil txt-2) and keep them; on a worker thread
    /// unless `wait`.</summary>
    public void DownloadTranslations(bool wait = false)
    {
        if (Downloading) return;
        Downloading = true;
        DownloadNote = "";
        void Work()
        {
            string error = "";
            foreach (var (en, id) in new[] { (false, "id.indonesian"), (true, "en.sahih") })
            {
                if ((en ? Q.English : Q.Indonesian) != null) continue;
                DownloadNote = en ? "English" : "Indonesia";
                try
                {
                    var r = new HttpClient { TimeoutMs = 30000 }.Get(TranslationBase + id);
                    if (!r.Ok || r.Body == null) { error = "server " + r.Status + " " + r.Reason; continue; }
                    var t = AyahText.Parse(Encoding.UTF8.GetString(r.Body), Q.SurahStart);
                    if (t.Count == 0) { error = "isi tidak dikenali"; continue; }
                    Directory.CreateDirectory(AppDir);
                    File.WriteAllBytes(TranslationFile(en), r.Body);
                    if (en) Q.English = t; else Q.Indonesian = t;
                }
                catch (Exception e) { error = e.Message; }
            }
            Downloading = false;
            DownloadNote = error;
            void Done()
            {
                Reader.Relayout();
                Sheet.InvalidateVisual();
                if (Sidebar.Query.Length > 0) RunSearch(Sidebar.Query);
                Toast(error.Length > 0 ? "Unduhan gagal: " + error : "Terjemahan siap");
            }
            if (wait) Done(); else Dispatcher.Post(Done);
        }
        if (wait) Work(); else new Thread(Work).Start();
        Sheet.InvalidateVisual();
    }

    // ---- the self-test: local server for translations + recitation, then the real UI ----

    const int TestPort = 8097;

    static byte[] ToneWav(int ms, int hz)
    {
        var s = new short[16000 * ms / 1000];
        for (int i = 0; i < s.Length; i++) s[i] = (short)(Math.Sin(i * 2 * Math.PI * hz / 16000) * 5000);
        return Buitenzorg.Media.Wav.Build(s, 16000, "Uji");
    }

    /// <summary>What api.alquran.cloud answers for /v1/surah/N/EDITION (a test copy).</summary>
    static string TafsirJson(int surah, int ayahs, string edition)
    {
        var sb = new StringBuilder("{\"code\":200,\"status\":\"OK\",\"data\":{\"number\":" + surah + ",\"ayahs\":[");
        for (int k = 1; k <= ayahs; k++)
        {
            // tajwid: "dhalika l-kitab" with a madd, a hamzat wasl and a nested silent letter
            string t = edition == "quran-tajweed" ? "\u0630\u064e[n[\u0670]\u0644\u0650\u0643\u064e [h:" + k + "[\u0671]\u0644\u0652\u0643\u0650\u062a\u064e[o[\u0640\u0670[s[\u0628]]\u064f"
                : edition == "ar.muyassar" ? "\u0627\u0644\u0644\u0647 \u0647\u0648 \u0627\u0644\u062d\u064a " + k
                : edition == "id.muntakhab" ? "Muntakhab " + surah + ":" + k + " \\u2014 \\\"kutipan\\\"\\nparagraf kedua"
                : surah == 2 && k == 255 ? "(Allah, tak ada Tuhan) melainkan Dia (Yang Maha Hidup) lagi kekal."
                : "Tafsir " + surah + ":" + k;
            if (k > 1) sb.Append(',');
            sb.Append("{\"number\":").Append(k).Append(",\"text\":\"").Append(t).Append("\",\"numberInSurah\":").Append(k).Append(",\"juz\":1,\"sajda\":false}");
        }
        return sb.Append("]}}").ToString();
    }

    static void Serve(TcpServer server, Func<bool> stop, string id, string en)
    {
        var wav = ToneWav(300, 440);
        while (!stop())
        {
            var c = server.Accept(50);
            if (c == null) continue;
            try
            {
                c.TimeoutMs = 2000;
                var buf = new byte[4096];
                var req = new StringBuilder();
                while (!req.ToString().Contains("\r\n\r\n"))
                {
                    int n = c.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    req.Append(Encoding.ASCII.GetString(buf, 0, n));
                }
                string line = req.ToString();
                byte[] body = Array.Empty<byte>();
                if (line.Contains("transID=id.indonesian")) body = Encoding.UTF8.GetBytes(id);
                else if (line.Contains("transID=en.sahih")) body = Encoding.UTF8.GetBytes(en);
                else if (line.Contains("/audio/")) body = wav;
                else if (line.Contains("/v1/surah/"))
                {
                    // GET /v1/surah/N/EDITION
                    int at = line.IndexOf("/v1/surah/") + 10;
                    int sp = line.IndexOf(' ', at);
                    var parts = line.Substring(at, sp - at).Split('/');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int sn) && sn >= 1 && sn <= 3)
                        body = Encoding.UTF8.GetBytes(TafsirJson(sn, sn == 1 ? 7 : sn == 2 ? 286 : 200, parts[1]));
                }
                var h = Encoding.ASCII.GetBytes((body.Length > 0 ? "HTTP/1.1 200 OK" : "HTTP/1.1 404 Not Found") + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                c.Write(h, 0, h.Length);
                for (int o = 0; o < body.Length; o += 16384) c.Write(body, o, Math.Min(16384, body.Length - o));
            }
            catch (Exception) { }
            c.Close();
        }
        server.Close();
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Al-Qur'an");
        string dir = Path.Combine(Directory.Exists("/disk") ? (Directory.Exists("/ram") ? "/ram" : "/disk") : Path.GetTempPath(), "QURTEST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { }
        Directory.CreateDirectory(dir);

        // the data on its own
        var q = new Quran(FindData());
        c.That(q.Surahs.Count == 114 && q.Juzs.Count == 30 && q.Arabic.Count == Quran.Total, "data: 114 surahs, 30 juz, " + q.Arabic.Count + " ayahs");
        c.That(Quran.NormalizeArabic(q.Arabic.Get(q.Global(2, 255))).StartsWith("الله لا اله الا هو الحي القيوم"), "2:255 is Ayat al-Kursi");
        c.That(Quran.NormalizeArabic(q.ArabicOf(new AyahRef(2, 1))) == "الم" && q.ArabicOf(new AyahRef(1, 1)) == Quran.Basmala
            && Quran.NormalizeArabic(q.ArabicOf(new AyahRef(9, 1))).StartsWith("براءه"), "the basmala opens 1:1, is shown apart from 2:1, and 9:1 has none");
        // tajwid marks: plain text + spans, nesting, ids, stray brackets
        var tj = Tajweed.Parse("ab[n[cd]e[h:12[f][o[g[s[h]i]j");
        c.That(tj.Plain == "abcdefghij" && tj.Spans.Length == 4
            && tj.Spans[0].Code == 'n' && tj.Spans[0].Start == 2 && tj.Spans[0].Length == 2
            && tj.Spans[1].Code == 'h' && tj.Spans[1].Start == 5 && tj.Spans[1].Length == 1
            && tj.Spans[2].Code == 'o' && tj.Spans[2].Start == 6 && tj.Spans[2].Length == 3 && tj.Spans[2].Depth == 0
            && tj.Spans[3].Code == 's' && tj.Spans[3].Start == 7 && tj.Spans[3].Length == 1 && tj.Spans[3].Depth == 1,
            "tajwid marks parse into text and spans (nested inner drawn last)");
        c.That(Tajweed.Parse("x]y[z").Plain == "x]y[z" && Tajweed.Parse("").Spans.Length == 0, "stray brackets stay text");
        var zw = Tajweed.Parse("\u0628[n[\u064e\u200c]\u06db \u0641");
        c.That(zw.Plain == "\u0628\u064e\u06db \u0641" && zw.Spans.Length == 1 && zw.Spans[0].Start == 1 && zw.Spans[0].Length == 1,
            "a joiner-breaker before a pause mark is dropped, the spans move with it");
        var tb = Tajweed.ParseSurah(new[] { Quran.Basmala + " \u0627\u0644[m[\u0645\u0653]" }, 2);
        c.That(tb[0].Plain == "\u0627\u0644\u0645\u0653" && tb[0].Spans.Length == 1 && tb[0].Spans[0].Start == 2, "a basmala before 2:1 is dropped, the spans follow");
        c.That(q.RefOf(q.Global(114, 6)).ToString() == "114:6" && q.JuzOf(new AyahRef(2, 142)) == 2 && q.JuzOf(new AyahRef(78, 1)) == 30, "addresses and juz");

        // translations from a local "Tanzil", and recitation from a local "CDN"
        string idText = "# test\n1|1|Dengan nama Allah Yang Maha Pengasih lagi Maha Penyayang.\n1|2|Segala puji bagi Allah, Tuhan seluruh alam.\n2|255|Allah, tidak ada tuhan selain Dia. Yang Mahahidup, yang terus menerus mengurus makhluk-Nya.\n";
        string enText = "1|1|In the name of Allah, the Entirely Merciful, the Especially Merciful.\n1|2|All praise is due to Allah, Lord of the worlds.\n2|255|Allah - there is no deity except Him, the Ever-Living, the Sustainer of existence.\n";
        bool stop = false;
        TcpServer server = null;
        try { server = new TcpServer(TestPort); } catch (Exception e) { c.That(false, "listen on " + TestPort + ": " + e.Message); }
        Thread th = null;
        if (server != null) { th = new Thread(() => Serve(server, () => stop, idText, enText)); th.Start(); }
        string oldT = TranslationBase, oldA = Reciters.AudioBase, oldF = Tafsir.ApiBase;
        TranslationBase = "http://localhost:" + TestPort + "/trans/?type=txt-2&transID=";
        Reciters.AudioBase = "http://localhost:" + TestPort + "/audio";
        Tafsir.ApiBase = "http://localhost:" + TestPort + "/v1";
        try
        {
            var app = new QuranApp(true, null, dir);
            c.That(app.Q.Indonesian == null && app.Store.ArabicFont == "Scheherazade New", "first start: no translations yet, Scheherazade New");
            app.DownloadTranslations(wait: true);
            c.That(app.Q.Indonesian != null && app.Q.English != null && app.Q.Translation(new AyahRef(2, 255), true).Contains("Ever-Living"),
                "translations downloaded and kept (" + app.DownloadNote + ")");
            c.That(File.Exists(dir + "/ID.TXT") && File.Exists(dir + "/EN.TXT"), "the translations are on disk");

            // search
            var h = Search.Run(app.Q, "2:255");
            c.That(h.Count == 1 && h[0].Ref.ToString() == "2:255", "an address finds its ayah");
            h = Search.Run(app.Q, "baqarah");
            c.That(h.Count >= 1 && h[0].IsSurah && h[0].Ref.Surah == 2, "a surah by name (without al-)");
            h = Search.Run(app.Q, "الحي القيوم");
            bool kursi = false, imran = false;
            foreach (var x in h) { kursi |= x.Ref.ToString() == "2:255"; imran |= x.Ref.ToString() == "3:2"; }
            c.That(kursi && imran, "Arabic search ignores marks (" + h.Count + " hits)");
            h = Search.Run(app.Q, "ٱلْحَىُّ ٱلْقَيُّومُ");
            c.That(h.Count >= 2, "a query typed with harakat finds the same");
            h = Search.Run(app.Q, "mahahidup");
            c.That(h.Count == 1 && h[0].Source == "ID", "translation search");

            // the window
            app.W.UpdateLayout();
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, "the window drew " + app.W.LastFrameOps + " ops");
            app.Open(new AyahRef(2, 255), true);
            app.W.UpdateLayout();
            Motion.Settle();
            app.W.RenderFrame();
            c.That(app.SurahNo == 2 && app.Reader.TopAyah.Ayah >= 254 && app.Reader.TopAyah.Ayah <= 256, "opening 2:255 shows it (top " + app.Reader.TopAyah + ")");
            app.Reader.ScrollBy(5000);
            app.W.RenderFrame();
            var after = app.Reader.TopAyah;
            app.Reader.ScrollBy(-100000);
            c.That(after.Ayah > 255 && app.Reader.Top == 0 && app.Reader.TopOff == 0, "scrolling down and back to the header");
            app.Sidebar.Show(ListMode.Surah);
            app.Sidebar.Choose(35);    // Ya-Sin
            Motion.Settle();
            c.That(app.SurahNo == 36, "the index opens a surah");
            app.Sidebar.Show(ListMode.Juz);
            app.Sidebar.Choose(29);
            c.That(app.SurahNo == 78, "juz 30 begins at An-Naba");

            // bookmarks, copy, settings survive a restart
            var k = new AyahRef(2, 255);
            c.That(app.ToggleMark(k) && app.Store.IsMarked(k) && app.Root.LastToast.Contains("2:255"), "bookmark set, toast shown");
            string copied = app.CopyText(k);
            c.That(copied.Contains("Ever-Living") && copied.Contains("QS Al-Baqarah 2:255"), "copy carries the Arabic, translations and address");
            app.Sheet.Open(Sheet.Section.Top);
            Motion.Settle();
            app.W.RenderFrame();
            app.Sheet.Press(22);       // Noto Naskh Arabic
            app.Sheet.Press(31);       // Arabic +2
            app.Sheet.Press(11);       // Subuh
            c.That(app.Store.ArabicFont == "Noto Naskh Arabic" && app.Store.ArabicSize == 36 && !app.Store.Dark && !app.P.Dark, "settings: face, size, theme");
            app.Sheet.Close();
            Motion.Settle();
            c.That(!app.Sheet.IsVisible, "the sheet slides away");
            var again = new QuranApp(true, null, dir);
            c.That(again.Store.IsMarked(k) && again.Store.ArabicFont == "Noto Naskh Arabic" && again.Q.English != null, "bookmark, settings and translations survive a restart");

            // pictures
            if (Art.Available)
            {
                var pic = Art.Ayah(app.Q.ArabicOf(k), 255, 600, "Scheherazade New", 34, 0x101010, 0xFFFFFF);
                c.That(pic != null && pic.Width == 600 && pic.Height > 60 && Art.InkPixels(pic, 0xFFFFFF) > 300,
                    "Ayat al-Kursi drawn: " + (pic == null ? "none" : pic.Width + "x" + pic.Height + ", " + Art.InkPixels(pic, 0xFFFFFF) + " ink"));
                var hdr = Art.Header(app.Q.SurahOf(36), 700, Palette.Isya, "Scheherazade New", false);
                c.That(hdr != null && Art.InkPixels(hdr, Palette.Isya.Bg) > 500, "the illuminated header is drawn");
            }
            else Console.WriteLine("Al-Qur'an: pictures skipped -- " + Art.Problem);

            // recitation: plays 1:1, then follows to 1:2 by itself
            app.Store.Repeat = 0;
            app.Rec.Synchronous = true;
            app.PlayFrom(new AyahRef(1, 1));
            c.That(app.Rec.Active && app.Rec.Current.ToString() == "1:1" && app.SurahNo == 1, "recitation starts (" + app.Rec.Status + ")");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (app.Rec.Active && app.Rec.Current.Ayah == 1 && clock.ElapsedMilliseconds < 8000) { app.Rec.Pump(); Thread.Sleep(20); }
            c.That(app.Rec.Current.ToString() == "1:2", "the next ayah follows (" + app.Rec.Current + ", " + clock.ElapsedMilliseconds + " ms)");
            c.That(app.Rec.IsCached(new AyahRef(1, 1)) && app.Rec.Fetched >= 2, "recitations are kept for offline listening");
            app.Rec.Stop();

            // a whole surah for offline listening, cancelling another, deleting
            c.That(!app.Rec.IsOffline(1) && app.Rec.DownloadSurah(1, wait: true) && app.Rec.Download.Done == 7 && app.Rec.IsOffline(1),
                "Al-Fatihah downloaded whole (" + app.Rec.Download.Done + "/" + app.Rec.Download.Total + ", " + app.Rec.Download.Error + ")");
            c.That(new Recitation(app.Q, dir + "/AUDIO") { Reciter = app.Rec.Reciter }.IsOffline(1), "the index knows it after a restart");
            app.Rec.DownloadSurah(2);
            app.Rec.CancelDownload();
            var dl = System.Diagnostics.Stopwatch.StartNew();
            while (app.Rec.Download.Running && dl.ElapsedMilliseconds < 10000) Thread.Sleep(10);
            c.That(!app.Rec.Download.Running && app.Rec.Download.Done < 286 && !app.Rec.IsOffline(2), "a surah download can be cancelled (" + app.Rec.Download.Done + "/286)");
            c.That(app.Rec.DeleteSurah(1) == 7 && !app.Rec.IsOffline(1) && !app.Rec.IsCached(new AyahRef(1, 3)), "a surah's recordings can be removed");

            // tafsir: fetched per surah, kept, read offline, three editions
            app.W.Resize(1060, 660);
            app.ShowTafsir(new AyahRef(2, 255), wait: true);
            Motion.Settle();
            app.W.UpdateLayout();
            app.W.RenderFrame();
            c.That(app.Sheet.Mode == Sheet.Section.Tafsir && (app.TafsirText ?? "").Contains("Maha Hidup") && app.Tafsir.Fetched == 1,
                "the tafsir of 2:255 (Jalalayn) is shown (" + (app.TafsirError.Length > 0 ? app.TafsirError : app.W.LastFrameOps + " ops") + ")");
            c.That(File.Exists(dir + "/TAFSIR/JALALAYN/002.TXT"), "the surah's tafsir is kept on disk");
            app.TafsirStep(1);
            c.That(app.TafsirAyah.ToString() == "2:256" && app.TafsirText == "Tafsir 2:256" && app.Tafsir.Fetched == 1, "the next ayah's tafsir needs no download");
            app.Store.Tafsir = "id.muntakhab";
            app.TafsirAyah = new AyahRef(1, 2);
            app.LoadTafsir(wait: true);
            app.W.RenderFrame();
            c.That((app.TafsirText ?? "").Contains("— \"kutipan\"\nparagraf"), "al-Muntakhab, JSON escapes decoded");
            app.Store.Tafsir = "ar.muyassar";
            app.LoadTafsir(wait: true);
            app.W.RenderFrame();
            c.That((app.TafsirText ?? "").StartsWith("الله هو الحي"), "al-Muyassar in Arabic");
            Tafsir.ApiBase = "http://localhost:1/v1";
            var offline = new Tafsir(app.Q, dir + "/TAFSIR");
            var kept = offline.Get(Tafsir.Find("id.jalalayn"), 2);
            c.That(kept[254].Contains("Maha Hidup") && offline.FromCache == 1 && offline.Fetched == 0, "read again with no network");
            app.TafsirAyah = new AyahRef(3, 1);
            app.LoadTafsir(wait: true);
            app.W.RenderFrame();
            c.That(app.TafsirText == null && app.TafsirError.Length > 0, "no network and no copy: the error is shown (" + app.TafsirError + ")");
            // tajwid: turned on, the open surah's coloured text arrives and is kept
            Tafsir.ApiBase = "http://localhost:" + TestPort + "/v1";
            app.Open(new AyahRef(2, 2), false);
            app.Store.Tajweed = true;
            app.LoadTajweed(wait: true);
            var t22 = app.TajweedOf(new AyahRef(2, 2));
            c.That(app.TajweedShown && t22 != null && t22.Spans.Length == 4 && File.Exists(dir + "/TAFSIR/TAJWID/002.TXT"),
                "tajwid text of the surah fetched and kept (" + (app.TajweedError.Length > 0 ? app.TajweedError : (t22?.Spans.Length ?? 0) + " spans") + ")");
            if (Art.Available && t22 != null)
            {
                int madd = Tajweed.ColorOf('o', false), wasl = Tajweed.ColorOf('h', false);
                var plain = Art.Ayah(t22.Plain, 2, 600, "Scheherazade New", 40, 0x101010, 0xFFFFFF);
                var coloured = Art.Ayah(t22.Plain, 2, 600, "Scheherazade New", 40, 0x101010, 0xFFFFFF, t22.Spans, false);
                int m0 = Art.PixelsNear(plain, madd), m1 = Art.PixelsNear(coloured, madd), w1 = Art.PixelsNear(coloured, wasl, 40);
                c.That(m0 == 0 && m1 > 3 && w1 > 3, "the rules' letters are drawn in their colours (madd " + m1 + ", wasl " + w1 + " px; plain " + m0 + ")");
                c.That(Math.Abs(Art.InkPixels(plain, 0xFFFFFF) - Art.InkPixels(coloured, 0xFFFFFF)) * 10 < Art.InkPixels(plain, 0xFFFFFF) + 10,
                    "colouring changes colours, not shapes");
            }
            app.SetTajweed(false);
            c.That(app.TajweedOf(new AyahRef(2, 2)) == null, "tajwid off: plain text again");
            app.Sheet.Close();
            Motion.Settle();
            app.W.Resize(480, 640);
            app.W.UpdateLayout();
            app.W.RenderFrame();
            c.That(app.Compact && !app.Sidebar.IsVisible && app.Reader.IsVisible, "a narrow window shows only the reader");
            app.Reader.BarAction(0);
            app.W.UpdateLayout();
            c.That(app.Sidebar.IsVisible && !app.Reader.IsVisible, "the menu button brings the index");
        }
        catch (Exception e) { c.That(false, "app: " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace); }
        finally
        {
            TranslationBase = oldT;
            Reciters.AudioBase = oldA;
            Tafsir.ApiBase = oldF;
            stop = true;
            th?.Join();
        }
        try { Directory.Delete(dir, true); } catch (Exception) { }
        return c;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = QuranApp.SelfTest();
            Console.WriteLine(c.ToString());
            if (c.Ok) Console.WriteLine("MILESTONE: QURAN OK");
            return c.Ok ? 0 : 1;
        }
        var app = new QuranApp(headless: false);
        if (app.Q.Indonesian == null && Session.IsInteractive) app.DownloadTranslations();
        app.Apply(args);
        application.Run(app.W);
        return 0;
    }
}
