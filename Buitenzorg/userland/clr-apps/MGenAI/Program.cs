// Galeri GenAI -- generative AI from this machine and from cloud APIs, side by
// side, through one programming model (Buitenzorg.AI: IChatClient,
// IImageGenerator, IAudioGenerator, IDecisionClient -- the shape of
// Microsoft.Extensions.AI).
//
// Sections: Gambar (text to image: the local genart generator, Azure
// MAI-Image, FLUX on Replicate), Obrolan (one question to several language
// models), Suara (speech, sound effects, music: local melody, ElevenLabs,
// MusicGen), Keputusan (Microsoft Decision: yes/no, choice, score with
// probabilities), Baca gambar (image to text, BLIP on Replicate).
//
// Providers and their keys are set in Pengaturan > AI; keys live in the OS
// secret vault and are never shown or logged here. A provider without a key
// is shown greyed out.
//
// Args: --bagian N (0-4), --prompt TEXT, --jalankan (run once at start, every
// provider with a key), --selftest [--cloud] (--cloud also calls every cloud
// provider that has a key: costs money, never part of the boot).

using System.Diagnostics;
using Buitenzorg.AI;
using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace MGenAI;

public sealed class GalleryApp
{
    public Window W { get; }
    public readonly Rail Rail = new Rail();
    public readonly TextBox Prompt = new TextBox();
    public readonly ChipRow Chips = new ChipRow();
    public readonly SheetBoard Board = new SheetBoard();
    public readonly ComboBox SoundKind = new ComboBox(new object[] { "Ucapan (teks ke suara)", "Efek suara", "Musik" }, 2) { Width = 210 };
    public readonly ComboBox Scenario = new ComboBox(new object[] { "Tiket layanan pelanggan", "Ulasan aplikasi", "Pesan di grup" }, 0) { Width = 230 };
    readonly TextBlock _title = new TextBlock("");
    readonly TextBlock _hint = new TextBlock("");
    readonly TextBlock _status = new TextBlock("");
    readonly Button _go;
    readonly ScrollViewer _scroll;
    readonly StackPanel _extra = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
    readonly DispatcherTimer _timer = new DispatcherTimer(350);
    readonly MediaPlayer _player = new MediaPlayer();
    readonly List<Specimen>[] _boards = { new(), new(), new(), new(), new() };
    readonly string[] _prompts = new string[5];
    readonly bool _headless;
    int _phase, _number;
    public bool Sync;            // run generations on the calling thread (self-test)
    public int Section => Rail.Selected;
    public string Status => _status.Text;

    static readonly string[] Titles = { "Tumbuhkan gambar dari kata", "Satu pertanyaan, banyak jawaban", "Suara, efek, dan musik", "Timbang sebuah keputusan", "Baca isi gambar" };
    static readonly string[] Hints =
    {
        "Tulis sebuah adegan, pilih penyedia, lalu tumbuhkan. Generator lokal bekerja tanpa internet.",
        "Pertanyaan yang sama dikirim ke setiap model yang dipilih. Bandingkan jawaban, waktu, dan token.",
        "Ucapan dari teks, efek suara dari deskripsi, atau musik dari suasana. Klik lembaran untuk memutar.",
        "Microsoft Decision memberi jawaban terukur, bukan karangan: peluang ya/tidak, pilihan, dan skor.",
        "Pilih gambar di bagian Gambar (klik lembarannya), lalu minta model menuliskan isinya.",
    };
    static readonly string[] Buttons = { "Tumbuhkan", "Tanya semua", "Buat suara", "Timbang", "Baca gambar" };
    static readonly string[] Defaults =
    {
        "rumah kaca tropis di Kebun Raya Bogor saat pagi berkabut, anggrek ungu, cahaya lembut",
        "Dalam dua kalimat: mengapa Kebun Raya Bogor penting bagi ilmu botani?",
        "Musik gamelan dan piano yang tenang, pagi berembun di kebun raya, hujan rintik",
        "Aplikasi kasir kami error 500 sejak pagi, semua transaksi gagal! Tolong segera!",
        "",
    };
    static readonly string[] SoundDefaults =
    {
        "Selamat pagi dari Kebun Raya Bogor. Embun masih menempel di daun anggrek.",
        "hujan lembut di atap kaca rumah kaca, kicau burung di kejauhan",
        "Musik gamelan dan piano yang tenang, pagi berembun di kebun raya, hujan rintik",
    };
    static readonly string[] ScenarioStates =
    {
        "Aplikasi kasir kami error 500 sejak pagi, semua transaksi gagal! Tolong segera!",
        "Aplikasinya bagus, tapi sejak pembaruan kemarin baterai cepat habis. Bintang tiga dulu.",
        "Besok rapat jam 9 dipindah ke ruang Anggrek ya, jangan lupa bawa laptop.",
    };

    public Specimen? Chosen;     // the picture for "Baca gambar"

    public GalleryApp(bool headless)
    {
        _headless = headless;
        W = new Window("Galeri GenAI", 1100, 650, headless);
        Array.Copy(Defaults, _prompts, 5);
        Prompt.Watermark = "Tulis di sini";
        _go = new Button(Buttons[0], _ => Run()).WithClass("accent");
        Prompt.KeyDown += (_, e) => { if (e.Key == '\r' || e.Key == '\n') { Run(); e.Handled = true; } };
        SoundKind.SelectionChanged += _ => { Prompt.Text = SoundDefaults[SoundKind.SelectedIndex]; RefreshChips(); };
        Scenario.SelectionChanged += _ => Prompt.Text = ScenarioStates[Math.Max(0, Scenario.SelectedIndex)];
        Board.Phase = () => _phase;
        Board.Clicked += Clicked;
        Rail.SectionChanged += Show;
        Rail.Providers = AiProviders.All();

        _title.Classes.Add("h1");
        _hint.Classes.Add("faint");
        _hint.TextWrapping = TextWrapping.Wrap;
        _status.Classes.Add("faint");
        var promptRow = new Grid { ColumnDefinitions = "*,Auto,Auto", ColumnSpacing = 10 };
        promptRow.Children.Add(Prompt.Col(0));
        promptRow.Children.Add(_extra.Col(1));
        promptRow.Children.Add(_go.Col(2));
        _scroll = new ScrollViewer { Content = Board, Margin = new Thickness(0, 12, 0, 0) };
        var main = new DockPanel { Margin = new Thickness(24, 20, 24, 12) };
        var head = new StackPanel { Spacing = 6 };
        head.Children.Add(_title);
        head.Children.Add(_hint);
        head.Children.Add(new Border { Height = 6 });
        head.Children.Add(promptRow);
        head.Children.Add(new Border { Height = 2 });
        head.Children.Add(Chips);
        main.Children.Add(head.DockTo(Dock.Top));
        main.Children.Add(_status.DockTo(Dock.Bottom));
        main.Children.Add(_scroll);
        var root = new Grid { ColumnDefinitions = "210,*", Background = Ink.Table };
        root.Children.Add(Rail.Col(0));
        root.Children.Add(main.Col(1));
        W.Content = root;
        _timer.Tick += Tick;
        Show(0);
        Application.Current?.Apply(W);
        W.UpdateLayout();
    }

    void Show(int section)
    {
        _prompts[Math.Clamp(Board == null ? 0 : _shown, 0, 4)] = Prompt.Text;
        _shown = section;
        _title.Text = Titles[section];
        _hint.Text = Hints[section];
        _go.Content = Buttons[section];
        Prompt.Text = _prompts[section];
        Prompt.IsEnabled = section != 4;
        Prompt.Watermark = section == 4 ? "Pertanyaan tentang gambar (boleh kosong)" : "Tulis di sini";
        if (section == 4) Prompt.IsEnabled = true;
        _extra.Children.Clear();
        if (section == 2) _extra.Children.Add(SoundKind);
        if (section == 3) _extra.Children.Add(Scenario);
        Board.Items.Clear();
        Board.Items.AddRange(_boards[section]);
        Board.Columns = section == 3 ? 2 : 3;
        Board.SheetHeight = section switch { 0 => 360, 1 => 300, 2 => 290, 3 => 360, _ => 380 };
        Board.Empty = section switch
        {
            0 => "Belum ada spesimen. Tulis sebuah adegan lalu tekan Tumbuhkan.",
            1 => "Belum ada jawaban. Ajukan satu pertanyaan ke beberapa model sekaligus.",
            2 => "Belum ada suara. Pilih jenisnya, tulis deskripsi, lalu tekan Buat suara.",
            3 => "Tulis sebuah keadaan (pesan, ulasan, tiket) lalu tekan Timbang.",
            _ => Chosen == null ? "Belum ada gambar terpilih. Tumbuhkan gambar dulu, lalu klik lembarannya." : "Gambar No. " + Chosen.Number.ToString("D4") + " terpilih. Tekan Baca gambar.",
        };
        RefreshChips();
        Board.InvalidateMeasure();
        W.UpdateLayout();
        W.InvalidateVisual();
    }
    int _shown;

    void RefreshChips()
    {
        var cap = _shown switch { 0 => AiCapability.Image, 1 => AiCapability.Chat, 2 => AiCapability.Audio, 3 => AiCapability.Decision, _ => AiCapability.Caption };
        var list = AiProviders.With(cap);
        if (_shown == 2)
        {
            var kind = (AudioKind)Math.Max(0, SoundKind.SelectedIndex);
            list = list.Where(p => p.AudioKind == kind).ToList();
        }
        Chips.Set(list, _shown == 1 ? 4 : 3);
        int keyless = list.Count(p => !p.HasKey);
        _status.Text = list.Count == 0 ? "Belum ada penyedia untuk bagian ini. Tambahkan di Pengaturan > AI."
            : keyless > 0 ? keyless + " penyedia belum punya kunci API (Pengaturan > AI)." : "";
    }

    void Clicked(Specimen s)
    {
        if (s.Pending || s.Failed) return;
        if (s.Audio != null) { Play(s); return; }
        if (s.Pixels != null && _shown == 0)
        {
            Chosen = s;
            _status.Text = "Gambar No. " + s.Number.ToString("D4") + " dipilih untuk Baca gambar.";
        }
    }

    public bool Play(Specimen s)
    {
        if (s.Audio == null) return false;
        _player.Stop();
        if (!_player.Load(s.Audio, "No. " + s.Number)) { _status.Text = "Suara ini tidak bisa diputar di sini."; return false; }
        if (GameEnvLive) _player.Play();
        _status.Text = "Memutar No. " + s.Number.ToString("D4") + " (" + _player.Duration.ToString("0.0") + " dtk)";
        _timer.Start();
        return true;
    }

    bool GameEnvLive
    {
        get
        {
            if (_headless) return false;
            try { return Session.IsInteractive; } catch (Exception) { return false; }
        }
    }

    // ---- running ---------------------------------------------------------------

    /// <summary>Start one generation per selected provider; returns the new specimens.</summary>
    public List<Specimen> Run()
    {
        var made = new List<Specimen>();
        string prompt = Prompt.Text.Trim();
        if (prompt.Length == 0 && _shown != 4) prompt = _prompts[_shown] = Defaults[_shown];
        if (_shown == 4 && Chosen == null) { _status.Text = "Pilih dulu sebuah gambar di bagian Gambar."; return made; }
        var providers = Chips.Selected;
        if (providers.Count == 0) { _status.Text = "Pilih setidaknya satu penyedia."; return made; }
        int section = _shown;
        var kind = (AudioKind)Math.Max(0, SoundKind.SelectedIndex);
        int sheetW = Board.SheetWidth(Math.Max(600, Board.Bounds.Width > 0 ? Board.Bounds.Width : 830));
        foreach (var p in providers)
        {
            var s = new Specimen
            {
                Number = ++_number, Provider = p, Prompt = prompt,
                Kind = section switch { 0 => "gambar", 1 => "jawaban", 2 => kind == AudioKind.Speech ? "suara" : kind == AudioKind.SoundEffect ? "efek" : "musik", 3 => "keputusan", _ => "keterangan" },
            };
            _boards[section].Insert(0, s);
            made.Add(s);
            var job = Job(section, s, sheetW, kind, Scenario.SelectedIndex);
            if (Sync) job();
            else new Thread(() => { job(); Dispatcher.Post(Refresh); }).Start();
        }
        Rail.Counts[section] = _boards[section].Count;
        _status.Text = Sync ? "" : "Menumbuhkan " + providers.Count + " spesimen ...";
        _timer.Start();
        Refresh();
        return made;
    }

    Action Job(int section, Specimen s, int sheetW, AudioKind kind, int scenario) => () =>
    {
        var sw = Stopwatch.StartNew();
        try
        {
            switch (section)
            {
                case 0: GrowImage(s, sheetW); break;
                case 1: Ask(s); break;
                case 2: MakeSound(s, kind); break;
                case 3: Decide(s, scenario); break;
                default: Caption(s, sheetW); break;
            }
        }
        catch (Exception e)
        {
            s.Failed = true;
            s.Text = e is AiException ? e.Message : e.GetType().Name + ": " + e.Message;
        }
        if (s.Seconds == 0) s.Seconds = sw.Elapsed.TotalSeconds;
        s.Pending = false;
    };

    void GrowImage(Specimen s, int sheetW)
    {
        int side = Math.Min(SheetBoard.MountW(sheetW) - 4, 360 - 32 - 92 - 6);
        var g = (ImageGeneratorBase)AiProviders.CreateImageGenerator(s.Provider);
        var r = g.Generate(new ImageGenerationRequest(s.Prompt), new ImageGenerationOptions { Width = s.Provider.IsLocal ? side : 1024, Height = s.Provider.IsLocal ? side : 1024, Variant = s.Number });
        s.Seconds = r.Duration.TotalSeconds;
        if (r.Pixels != null)
        {
            s.Pixels = r.Pixels; s.PixW = r.PixelWidth; s.PixH = r.PixelHeight;
            for (int i = 0; i < s.Pixels.Length; i++) s.Pixels[i] &= 0xFFFFFF;
            s.Detail = ImageGenerator.Describe(s.Prompt);
            s.Png = Png.Encode(s.Pixels, s.PixW, s.PixH);
            return;
        }
        var data = r.Contents.OfType<DataContent>().First();
        s.Png = data.Data;
        Mount(s, data.Data, side);
        s.Detail = (r.ModelId ?? "") + "  " + (data.Data.Length / 1024) + " KB  " + s.SourceSize;
    }

    /// <summary>Fit a picture file into a square mount (pixels for one blit).</summary>
    static void Mount(Specimen s, byte[] file, int side)
    {
        var pic = Picture.FromBytes(file);
        if (pic == null) { s.Text = "gambar diterima (" + file.Length / 1024 + " KB), tapi tidak bisa ditampilkan di sini"; s.Failed = true; return; }
        s.SourceSize = pic.Width + "x" + pic.Height;
        var (w, h) = pic.FitSize(side, side);
        var px = new int[w * h];
        pic.Render(0, px, w, h, 0, 0, pic.Width, pic.Height);
        for (int i = 0; i < px.Length; i++) px[i] &= 0xFFFFFF;
        s.Pixels = px; s.PixW = w; s.PixH = h;
    }

    void Ask(Specimen s)
    {
        var c = (ChatClientBase)AiProviders.CreateChatClient(s.Provider);
        var r = c.GetResponse(new[] { new ChatMessage(ChatRole.User, s.Prompt) },
            new ChatOptions { MaxOutputTokens = s.Provider.IsLocal ? 48 : 600, Instructions = s.Provider.IsLocal ? null : "Jawab dalam bahasa Indonesia, singkat dan jelas." });
        s.Text = r.Text.Trim();
        s.Seconds = r.Duration.TotalSeconds;
        s.Detail = (r.ModelId ?? s.Provider.Model) + (r.Usage?.OutputTokenCount > 0 ? "  " + r.Usage.InputTokenCount + "+" + r.Usage.OutputTokenCount + " token" : "");
    }

    /// <summary>Length of a generated music clip; the boot self-test asks for less.</summary>
    internal static int MusicSeconds = 10;

    void MakeSound(Specimen s, AudioKind kind)
    {
        var g = (AudioGeneratorBase)AiProviders.CreateAudioGenerator(s.Provider);
        var r = g.Generate(s.Prompt, new AudioGenerationOptions { Kind = kind, DurationSeconds = kind == AudioKind.Music ? MusicSeconds : kind == AudioKind.SoundEffect ? 5 : null, Variant = s.Number });
        s.Seconds = r.Duration.TotalSeconds;
        s.Audio = r.Audio.Data;
        s.AudioType = r.Audio.MediaType;
        s.Detail = (r.ModelId ?? "") + "  " + (r.Audio.MediaType.Contains("wav") ? "WAV" : "MP3") + " " + r.Audio.Data.Length / 1024 + " KB" + (r.Description != null ? "  " + r.Description : "");
        Waveform(s);
    }

    /// <summary>48 peaks of the sound (decoded here; MP3 through the host decoder on the device).</summary>
    static void Waveform(Specimen s)
    {
        byte[] pcm; WavInfo? info = Wav.Parse(s.Audio!);
        int offset = 0, length;
        if (info != null) { pcm = s.Audio!; offset = info.DataOffset; length = info.DataLength; }
        else
        {
            info = Compressed.Decode(s.Audio!, out pcm);
            if (info == null) { s.Peaks = new int[0]; return; }
            length = pcm.Length;
        }
        s.AudioSeconds = info.Seconds;
        int frame = info.FrameBytes, frames = length / Math.Max(1, frame);
        const int bars = 48;
        var peaks = new int[bars];
        int max = 1;
        for (int b = 0; b < bars; b++)
        {
            int from = b * frames / bars, to = (b + 1) * frames / bars, peak = 0;
            for (int f = from; f < to; f += 7)
            {
                int at = offset + f * frame;
                if (at + 1 >= pcm.Length) break;
                int v = Math.Abs((short)(pcm[at] | pcm[at + 1] << 8));
                if (v > peak) peak = v;
            }
            peaks[b] = peak;
            max = Math.Max(max, peak);
        }
        for (int b = 0; b < bars; b++) peaks[b] = peaks[b] * 100 / max;
        s.Peaks = peaks;
    }

    void Decide(Specimen s, int scenario)
    {
        var qs = Questions(Math.Max(0, scenario));
        s.Questions = qs;
        var c = AiProviders.CreateDecisionClient(s.Provider);
        var r = c.Decide(s.Prompt, qs);
        s.Decision = r;
        s.Seconds = r.Duration.TotalSeconds;
        s.Detail = (r.ModelId ?? "") + "  " + r.InputTokens + " token masuk";
    }

    public static List<DecisionQuestion> Questions(int scenario)
    {
        var list = new List<DecisionQuestion>();
        DecisionQuestion Q(string name, DecisionKind k, string ins, params string[] crit)
        {
            var q = new DecisionQuestion { Name = name, Kind = k, Instructions = ins };
            for (int i = 0; i + 1 < crit.Length; i += 2) q.Criteria.Add(new KeyValuePair<string, string>(crit[i], crit[i + 1]));
            if (k == DecisionKind.Score) foreach (var c in crit) q.Criteria.Add(new KeyValuePair<string, string>(c, ""));
            if (k == DecisionKind.Score) q.Criteria.RemoveRange(0, crit.Length / 2);
            list.Add(q);
            return q;
        }
        switch (scenario)
        {
            case 1:
                Q("sentimen", DecisionKind.Choice, "Bagaimana sikap pengulas?", "positif", "Puas, memuji", "campuran", "Ada pujian dan keluhan", "negatif", "Kecewa, mengeluh");
                Q("bug", DecisionKind.YesNo, "Apakah ulasan melaporkan masalah teknis?");
                Q("bintang", DecisionKind.Score, "Berapa bintang yang pantas menurut isinya?");
                var sc = list[2]; sc.Criteria.Clear();
                foreach (var l in new[] { "1", "2", "3", "4", "5" }) sc.Criteria.Add(new KeyValuePair<string, string>(l, ""));
                break;
            case 2:
                Q("jenis", DecisionKind.Choice, "Pesan ini termasuk apa?", "jadwal", "Perubahan waktu atau tempat", "tugas", "Permintaan pekerjaan", "obrolan", "Basa-basi");
                Q("tindakan", DecisionKind.YesNo, "Apakah penerima perlu melakukan sesuatu?");
                break;
            default:
                Q("tim", DecisionKind.Choice, "Tim mana yang menangani tiket ini?", "tagihan", "Tagihan, faktur, pengembalian dana", "teknik", "Bug, galat, gangguan", "dukungan", "Cara pakai dan akun");
                Q("mendesak", DecisionKind.YesNo, "Apakah tiket ini mendesak?");
                var marah = Q("marah", DecisionKind.Score, "Seberapa kesal pelanggan ini?");
                marah.Criteria.Clear();
                foreach (var l in new[] { "tenang", "agak kesal", "kesal", "sangat marah" }) marah.Criteria.Add(new KeyValuePair<string, string>(l, ""));
                break;
        }
        return list;
    }

    void Caption(Specimen s, int sheetW)
    {
        var src = Chosen!;
        var cap = AiProviders.CreateCaptioner(s.Provider);
        var (text, dur) = cap.Describe(src.Png!, s.Prompt.Length > 0 ? s.Prompt : null);
        s.Text = text;
        s.Seconds = dur.TotalSeconds;
        s.Pixels = src.Pixels; s.PixW = src.PixW; s.PixH = src.PixH;
        s.Detail = cap.Model + "  dari No. " + src.Number.ToString("D4");
    }

    void Refresh()
    {
        if (_shown >= 0)
        {
            Board.Items.Clear();
            Board.Items.AddRange(_boards[_shown]);
        }
        Board.InvalidateMeasure();
        Rail.InvalidateVisual();
        bool pending = _boards.Any(b => b.Any(x => x.Pending));
        if (!pending && _status.Text.StartsWith("Menumbuhkan"))
        {
            int failed = _boards[_shown].Count(x => x.Failed);
            _status.Text = failed > 0 ? failed + " spesimen gagal tumbuh; lihat lembarannya." : "Selesai.";
        }
        W.InvalidateVisual();
    }

    void Tick()
    {
        _phase++;
        _player.Pump();
        bool pending = _boards.Any(b => b.Any(x => x.Pending));
        if (pending) Board.InvalidateVisual();
        else if (_player.State != PlayState.Playing) _timer.Stop();
    }

    // ---- self-test -------------------------------------------------------------------

    public static Checks SelfTest(bool cloud)
    {
        var c = new Checks("Galeri GenAI");
        var app = new GalleryApp(true) { Sync = true };
        var all = AiProviders.All();
        c.That(all.Count(p => p.IsLocal) == 3 && all.Take(3).All(p => p.HasKey), "three local providers, always usable (" + all.Count + " in all)");
        // JSON (the cloud clients' wire format)
        var j = Json.Parse("{\"a\":[1,2.5,{\"b\":\"x\\u00e9\\n\"}],\"t\":true,\"n\":null}");
        c.That(Json.Str(j, "a", 2, "b") == "x\u00e9\n" && Json.Num(j, 0, "a", 1) == 2.5 && Json.At(j, "t") is true, "JSON reads nested values and escapes");
        c.That(Json.Write(Json.Obj("k", "a\"b", "v", Json.Arr(1, true, null))) == "{\"k\":\"a\\\"b\",\"v\":[1,true,null]}", "JSON writes requests");
        var opt = new AiProvider { Name = "x", Kind = "anthropic", Options = "workspace=wrk_1; voice=abc" };
        c.That(opt.Option("workspace") == "wrk_1" && opt.Option("voice") == "abc" && opt.Option("none") == null, "provider options");
        c.That(Buitenzorg.Security.SecretVault.Get("ai/tidak-ada-" + Environment.TickCount64) == null, "a missing secret reads as null");

        // Gambar, local
        app.Rail.Select(0);
        c.That(app._title.Text == Titles[0] && app.Chips.Providers.Any(p => p.Name == "lokal-gambar"), "the image section lists the local generator");
        app.Chips.On.Clear(); app.Chips.On.Add("lokal-gambar");
        app.Prompt.Text = "danau biru di pegunungan saat senja";
        var img = app.Run();
        var s = img.FirstOrDefault();
        c.That(s != null && !s.Pending && !s.Failed && s.Pixels != null && s.PixW > 100 && s.PixW == s.PixH, "a local picture grows (" + (s == null ? "-" : s.PixW + "x" + s.PixH + ", " + s.Detail) + ")");
        c.That(s?.Png != null && s.Png.Length > 100 && s.Png[1] == (byte)'P', "the picture is also kept as PNG (" + (s?.Png?.Length ?? 0) + " bytes)");
        app.Clicked(s!);
        c.That(app.Chosen == s, "clicking a picture picks it for Baca gambar");
        app.W.UpdateLayout();
        app.W.RenderFrame();
        c.That(app.Rail.Counts[0] == 1, "the rail counts the specimen");

        // Obrolan, local
        app.Rail.Select(1);
        app.Chips.On.Clear(); app.Chips.On.Add("lokal");
        app.Prompt.Text = "Once upon a time";
        var ans = app.Run().FirstOrDefault();
        c.That(ans != null && !ans.Failed && ans.Text.Length > 5, "the local model answers: \"" + (ans?.Text.Length > 40 ? ans.Text.Substring(0, 40) : ans?.Text) + "\"");

        // Suara, local music
        app.Rail.Select(2);
        app.SoundKind.SelectedIndex = 2;
        app.Chips.On.Clear(); app.Chips.On.Add("lokal-musik");
        app.Prompt.Text = "musik sedih saat hujan malam";
        MusicSeconds = 3; // 10 s of local synthesis cost ~25 s of the boot under TCG
        var snd = app.Run().FirstOrDefault();
        MusicSeconds = 10;
        var info = snd?.Audio == null ? null : Wav.Parse(snd.Audio);
        c.That(snd != null && !snd.Failed && info != null && info.Rate == 22050 && Math.Abs(info.Seconds - 3) < 0.1, "local music: a 3 s WAV (" + snd?.Detail + ")");
        c.That(snd != null && snd.Detail.Contains("sedih") && snd.Detail.Contains("hujan"), "the local generator heard 'sedih' and 'hujan'");
        c.That(snd != null && snd.Peaks.Length == 48 && snd.Peaks.Max() == 100 && snd.Peaks.Min() < 100, "a waveform of 48 peaks");
        c.That(app.Play(snd!), "the sound loads into the player");
        app.SoundKind.SelectedIndex = 0;
        c.That(app.Chips.Providers.All(p => p.AudioKind == AudioKind.Speech), "the speech kind lists only speech providers");

        // Keputusan: the questions and the drawing (no network without --cloud)
        app.Rail.Select(3);
        var qs = Questions(0);
        c.That(qs.Count == 3 && qs[0].Criteria.Count == 3 && qs[2].Kind == DecisionKind.Score && qs[2].Criteria.Count == 4, "decision questions: choice 3, yes/no, score 4");
        var fake = new Specimen { Number = 99, Provider = new AiProvider { Name = "f", Kind = "ms-decision", Label = "uji" }, Prompt = "x", Kind = "keputusan", Pending = false, Questions = qs, Decision = new DecisionResponse() };
        var a0 = new DecisionAnswer { Name = "tim", Choice = "teknik" };
        a0.Probabilities.Add(new KeyValuePair<string, double>("teknik", 0.97));
        a0.Probabilities.Add(new KeyValuePair<string, double>("tagihan", 0.02));
        fake.Decision.Answers.Add(a0);
        fake.Decision.Answers.Add(new DecisionAnswer { Name = "mendesak", Value = 0.99 });
        fake.Decision.Answers.Add(new DecisionAnswer { Name = "marah", Value = 2.8 });
        app.Board.Items.Insert(0, fake);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        c.That(app.Board.Items.Count >= 1, "a decision sheet draws");

        // Baca gambar needs a picked picture
        app.Rail.Select(4);
        c.That(app.Board.Empty.Contains("terpilih"), "Baca gambar knows the picked picture");

        if (cloud)
        {
            foreach (var (sec, cap) in new[] { (0, AiCapability.Image), (1, AiCapability.Chat), (2, AiCapability.Audio), (3, AiCapability.Decision), (4, AiCapability.Caption) })
            {
                app.Rail.Select(sec);
                if (sec == 2) app.SoundKind.SelectedIndex = 1;
                if (sec == 0) app.Prompt.Text = "rumah kaca tropis saat pagi berkabut, anggrek ungu";
                app.Chips.On.Clear();
                foreach (var p in app.Chips.Providers.Where(p => !p.IsLocal && p.HasKey)) app.Chips.On.Add(p.Name);
                if (app.Chips.On.Count == 0) { c.That(true, "cloud " + Rail.Sections[sec] + ": no provider with a key, skipped"); continue; }
                foreach (var r in app.Run())
                    c.That(!r.Failed, "cloud " + r.Provider.Name + ": " + (r.Failed ? r.Text : r.Seconds.ToString("0.0") + " s, " + r.Detail));
            }
        }
        return c;
    }

    public static (Window, GalleryApp) Build(bool headless = false)
    {
        var a = new GalleryApp(headless);
        return (a.W, a);
    }

    /// <summary>Start-up arguments: --bagian N, --prompt TEXT, --jalankan.</summary>
    public void Apply(string[] args)
    {
        int i = Array.IndexOf(args, "--bagian");
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int sec)) Rail.Select(sec);
        i = Array.IndexOf(args, "--suara");
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int k)) SoundKind.SelectedIndex = Math.Clamp(k, 0, 2);
        i = Array.IndexOf(args, "--prompt");
        if (i >= 0 && i + 1 < args.Length) Prompt.Text = string.Join(" ", args.Skip(i + 1).TakeWhile(x => !x.StartsWith("--")));
        if (Array.IndexOf(args, "--semua") >= 0) { Chips.On.Clear(); foreach (var p in Chips.Providers.Where(p => p.HasKey)) Chips.On.Add(p.Name); }
        if (Array.IndexOf(args, "--jalankan") >= 0) Run();
    }
}

/// <summary>A PNG writer (stored deflate blocks): local pictures go to the captioning API as PNG.</summary>
public static class Png
{
    static uint[]? _crc;
    static uint Crc(byte[] b, int off, int len)
    {
        if (_crc == null)
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; t[n] = c; }
            _crc = t;
        }
        uint r = 0xFFFFFFFF;
        for (int i = off; i < off + len; i++) r = _crc[(r ^ b[i]) & 0xFF] ^ (r >> 8);
        return r ^ 0xFFFFFFFF;
    }

    public static byte[] Encode(int[] px, int w, int h)
    {
        int row = w * 3 + 1;
        var raw = new byte[row * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int v = px[y * w + x], o = y * row + 1 + x * 3;
                raw[o] = (byte)(v >> 16); raw[o + 1] = (byte)(v >> 8); raw[o + 2] = (byte)v;
            }
        // zlib: header, stored blocks of <= 65535 bytes, adler32
        var z = new List<byte> { 0x78, 0x01 };
        for (int off = 0; off < raw.Length || off == 0; off += 65535)
        {
            int n = Math.Min(65535, raw.Length - off);
            z.Add((byte)(off + n >= raw.Length ? 1 : 0));
            z.Add((byte)n); z.Add((byte)(n >> 8)); z.Add((byte)~n); z.Add((byte)(~n >> 8));
            for (int i = 0; i < n; i++) z.Add(raw[off + i]);
            if (n == 0) break;
        }
        uint a = 1, b2 = 0;
        foreach (var x in raw) { a = (a + x) % 65521; b2 = (b2 + a) % 65521; }
        uint ad = b2 << 16 | a;
        z.Add((byte)(ad >> 24)); z.Add((byte)(ad >> 16)); z.Add((byte)(ad >> 8)); z.Add((byte)ad);
        var o2 = new List<byte> { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 };
        void Chunk(string type, byte[] data)
        {
            int n = data.Length;
            o2.Add((byte)(n >> 24)); o2.Add((byte)(n >> 16)); o2.Add((byte)(n >> 8)); o2.Add((byte)n);
            var td = new byte[4 + n];
            for (int i = 0; i < 4; i++) td[i] = (byte)type[i];
            Array.Copy(data, 0, td, 4, n);
            o2.AddRange(td);
            uint c = Crc(td, 0, td.Length);
            o2.Add((byte)(c >> 24)); o2.Add((byte)(c >> 16)); o2.Add((byte)(c >> 8)); o2.Add((byte)c);
        }
        var ihdr = new byte[13];
        ihdr[0] = (byte)(w >> 24); ihdr[1] = (byte)(w >> 16); ihdr[2] = (byte)(w >> 8); ihdr[3] = (byte)w;
        ihdr[4] = (byte)(h >> 24); ihdr[5] = (byte)(h >> 16); ihdr[6] = (byte)(h >> 8); ihdr[7] = (byte)h;
        ihdr[8] = 8; ihdr[9] = 2;
        Chunk("IHDR", ihdr);
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", new byte[0]);
        return o2.ToArray();
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = GalleryApp.SelfTest(Array.IndexOf(args, "--cloud") >= 0);
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, g) = GalleryApp.Build();
        g.Apply(args);
        app.Run(w);
        return 0;
    }
}
