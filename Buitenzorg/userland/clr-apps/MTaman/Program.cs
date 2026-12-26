// Taman Main -- mini games (2D, 3D, board), an animation gallery (2D, 3D)
// and a virtual pet, drawn by a renderer the user picks: SkiaSharp or
// System.Drawing. On Buitenzorg OS both are RustBCL (rustclr-canvas, a port
// of Skia's raster pipeline); on a PC the same DLL runs on the real
// libSkiaSharp and GDI+.

using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace MTaman;

public static class Taman
{
    public static (Window, TamanApp, Stage) Build(bool headless = false, Renderer? renderer = null)
    {
        var app = renderer.HasValue ? new TamanApp(renderer.Value, false) : new TamanApp();
        app.Push(new MenuScene());
        var w = new Window("Taman Main", 680, 460, headless);
        var stage = new Stage(app);
        w.Content = stage;
        Application.Current?.Apply(w);
        w.UpdateLayout();
        return (w, app, stage);
    }

    static int Distinct(IGfx g)
    {
        var seen = new HashSet<uint>();
        for (int y = 8; y < g.Height; y += g.Height / 9)
            for (int x = 8; x < g.Width; x += g.Width / 11)
                seen.Add(g.GetPixel(x, y));
        return seen.Count;
    }

    public static Checks SelfTest(Renderer r)
    {
        var c = new Checks("Taman Main (" + (r == Renderer.Skia ? "SkiaSharp" : "System.Drawing") + ")");
        var (w, app, stage) = Build(true, r);
        var g = app.Gfx;
        c.That(g.Name == (r == Renderer.Skia ? "SkiaSharp" : "System.Drawing"), "renderer is " + g.Name);
        w.RenderFrame();
        c.That(w.LastFrameOps > 0 && app.Frames > 0, "the window presents the surface (" + w.LastFrameOps + " ops)");
        g = app.Gfx;
        c.That(Distinct(g) > 6, "menu drawn (" + Distinct(g) + " colours sampled)");
        uint menuBg = g.GetPixel(4, g.Height - 6);

        // every scene: enter, a few updates, a frame
        foreach (var list in new[] { Catalog.Games, Catalog.Gallery })
            foreach (var e in list)
            {
                var s = e.Make();
                app.Push(s);
                for (int k = 0; k < 4; k++) app.Tick(0.05f);
                bool ok = true;
                try { app.Render(); } catch (Exception ex) { ok = false; Console.WriteLine("  " + e.Name + ": " + ex.GetType().Name + " " + ex.Message); }
                int d = Distinct(app.Gfx);
                c.That(ok && d > 2, e.Name + " renders (" + d + " colours)");
                app.Pop();
            }

        // a game played through its rules
        var meteor = new MeteorScene();
        app.Push(meteor);
        meteor.Rocks.Clear();
        meteor.SpawnRock(app.Gfx.Width / 2f, 10);
        meteor.Rocks[0].X = app.Gfx.Width / 2f; meteor.Rocks[0].Y = 150; meteor.Rocks[0].VX = meteor.Rocks[0].VY = 0; meteor.Rocks[0].Hp = 1;
        meteor.Aim(app.Gfx.Width / 2f, 150);
        meteor.Fire();
        for (int k = 0; k < 30; k++) meteor.Update(0.02f);
        c.That(meteor.Score == 10 && meteor.Rocks.Count <= 1, "Penjaga Meteor: a shot destroys a meteor (score " + meteor.Score + ")");
        app.Pop();

        var hop = new HopperScene();
        app.Push(hop);
        float y0 = hop.BirdY;
        hop.Jump();
        hop.Update(0.1f);
        c.That(hop.BirdY < y0, "Burung Lompat: flapping rises");
        for (int k = 0; k < 200 && !hop.Over; k++) hop.Update(0.05f);
        c.That(hop.Over, "Burung Lompat: without flapping the bird falls");
        app.Pop();

        var mem = new MemoryScene();
        app.Push(mem);
        int a = 0, b = Array.IndexOf(mem.Cards, mem.Cards[0], 1);
        mem.Pick(a); mem.Pick(b);
        c.That(mem.Done[a] && mem.Done[b] && mem.Score == 20, "Kartu Kembar: a pair stays open");
        int other = Array.FindIndex(mem.Cards, v => v != mem.Cards[0]);
        int otherMate = Array.FindIndex(mem.Cards, v => v != mem.Cards[0] && v != mem.Cards[other]);
        mem.Pick(other); mem.Pick(otherMate);
        mem.Update(1f);
        c.That(!mem.Open[other] && !mem.Open[otherMate] && mem.Moves == 2, "Kartu Kembar: a mismatch turns back");
        app.Pop();

        var tun = new TunnelScene();
        app.Push(tun);
        tun.Gates.Clear();
        tun.AddGate(2f, TunnelScene.Quadrant(0.5f, 0.5f));
        tun.PX = tun.TX = 0.5f; tun.PY = tun.TY = 0.5f;
        for (int k = 0; k < 20 && !tun.Over; k++) tun.Update(0.05f);
        c.That(tun.Over, "Terowongan Bintang: a wall in your quadrant ends the flight");
        tun.GetType();
        var tun2 = new TunnelScene();
        app.Pop();
        app.Push(tun2);
        tun2.Gates.Clear();
        tun2.AddGate(2f, 0, 1, 2);
        tun2.PX = tun2.TX = 0.5f; tun2.PY = tun2.TY = -0.5f; // quadrant 3 is open
        for (int k = 0; k < 20; k++) tun2.Update(0.05f);
        c.That(!tun2.Over && tun2.Distance > 5, "Terowongan Bintang: the open quadrant passes (" + (int)tun2.Distance + " m)");
        app.Pop();

        var st = new StackScene();
        app.Push(st);
        st.Moving.X = st.Tower[0].X; st.Moving.Z = st.Tower[0].Z;
        st.Drop();
        c.That(st.Tower.Count == 2 && Math.Abs(st.Tower[1].W - st.Tower[0].W) < 0.001f, "Menara Balok: a perfect drop keeps the size");
        float before = st.Tower[^1].AlongWidth(st.AlongX);
        var topBlock = st.Tower[^1];
        if (st.AlongX) st.Moving.X = topBlock.X + 0.5f; else st.Moving.Z = topBlock.Z + 0.5f;
        bool along = st.AlongX;
        st.Drop();
        c.That(st.Tower.Count == 3 && Math.Abs(st.Tower[^1].AlongWidth(along) - (before - 0.5f)) < 0.01f, "Menara Balok: the overhang is cut off");
        if (st.AlongX) st.Moving.X = st.Tower[^1].X + 10; else st.Moving.Z = st.Tower[^1].Z + 10;
        st.Drop();
        c.That(st.Over, "Menara Balok: a miss ends the game");
        app.Pop();

        var rv = new ReversiScene();
        app.Push(rv);
        c.That(ReversiScene.Moves(rv.B, 1).Count == 4, "Reversi: four opening moves");
        c.That(rv.PlayerMove(2, 3) && rv.Count(1) == 4 && rv.Count(2) == 1, "Reversi: a move flips a piece");
        rv.AiMove();
        c.That(rv.Count(1) + rv.Count(2) == 6 && rv.PlayerTurn, "Reversi: the computer answers with a legal move");
        app.Pop();

        var four = new FourScene();
        app.Push(four);
        var fb = new int[7, 6];
        for (int k = 0; k < 4; k++) FourScene.Drop(fb, k, 1);
        c.That(FourScene.Winner(fb) == 1, "Empat Sejajar: four in a row wins");
        var block = new int[7, 6];
        for (int k = 0; k < 3; k++) FourScene.Drop(block, k, 1);
        c.That(FourScene.BestColumn(block, 4) == 3, "Empat Sejajar: the computer blocks three in a row");
        app.Pop();

        var three = new ThreeScene();
        app.Push(three);
        int losses = 0;
        var rng = new Random(1);
        for (int game = 0; game < 4; game++)
        {
            three.Reset();
            three.Over = false;
            while (!three.Over)
            {
                var free = Enumerable.Range(0, 9).Where(i => three.B[i] == 0).ToList();
                three.PlayerMove(free[rng.Next(free.Count)]);
                if (!three.Over) three.AiMove();
            }
            if (ThreeScene.Winner(three.B) == 1) losses++;
        }
        c.That(losses == 0, "Tiga Sejajar: the computer never loses (" + losses + " losses in 4 games)");
        app.Pop();

        // the pet
        Store.Delete(PetScene.File);
        var ps = new PetScene();
        app.Push(ps);
        c.That(ps.Choosing, "Peliharaan: no pet yet, the egg choice shows");
        ps.Adopt(Species.Kucing);
        c.That(ps.Pet != null && ps.Pet.Stage == LifeStage.Telur, "Peliharaan: an egg");
        ps.Pet.Advance(61);
        c.That(ps.Pet.Stage == LifeStage.Bayi, "Peliharaan: the egg hatches after a minute");
        ps.Pet.Hunger = 40;
        ps.Pet.Feed();
        c.That(ps.Pet.Hunger == 70, "Peliharaan: feeding fills the belly");
        ps.Pet.Advance(2 * 3600);
        c.That(ps.Pet.Hunger < 50 && ps.Pet.Stage == LifeStage.Anak, "Peliharaan: two hours later hungrier and grown (" + ps.Pet.Stage + ")");
        ps.Save();
        var back = Pet.Deserialize(Store.Read(PetScene.File));
        c.That(back != null && back.Name == ps.Pet.Name && Math.Abs(back.AgeSec - ps.Pet.AgeSec) < 1 && back.Kind == Species.Kucing, "Peliharaan: saved and read back");
        var neglected = new Pet(Species.Naga, "Uji") { AgeSec = 3600 };
        neglected.Advance(30 * 3600);
        c.That(neglected.Dead && neglected.DeathCause.Length > 0, "Peliharaan: neglect ends a life (" + neglected.DeathCause + ")");
        app.Render();
        c.That(Distinct(app.Gfx) > 5, "Peliharaan: the room and the pet drawn");
        app.Pop();
        Store.Delete(PetScene.File);

        // switching the renderer from the chip (a Linux PC has no GDI+ for System.Drawing)
        var otherR = r == Renderer.Skia ? Renderer.Drawing : Renderer.Skia;
        var other2 = r == Renderer.Skia ? "System.Drawing" : "SkiaSharp";
        if (TamanApp.CanUse(otherR))
        {
            app.Down(Ui.ChipX(app.Gfx) + 70, 20);
            c.That(app.Gfx.Name == other2, "the chip switches the renderer to " + app.Gfx.Name);
            app.Render();
            uint otherBg = app.Gfx.GetPixel(4, app.Gfx.Height - 6);
            c.That(Near(menuBg, otherBg), "both renderers paint the same menu background (" + menuBg.ToString("X8") + " / " + otherBg.ToString("X8") + ")");
            app.SetRenderer(r, false);
        }
        else
        {
            app.Down(Ui.ChipX(app.Gfx) + 70, 20);
            c.That(app.Gfx.Name != other2, "without " + other2 + " on this host the chip keeps " + app.Gfx.Name);
            Console.WriteLine("Taman Main: renderer switch skipped -- no " + other2 + " on this host");
        }
        Store.Delete("SET.TXT");
        return c;
    }

    static bool Near(uint a, uint b)
    {
        for (int s = 0; s < 32; s += 8) if (Math.Abs((int)((a >> s) & 0xFF) - (int)((b >> s) & 0xFF)) > 6) return false;
        return true;
    }

    /// <summary>Saves a PNG of every scene with the given renderer (docs, eyeballing).</summary>
    public static void Snap(string dir, Renderer r, int w = 680, int h = 430)
    {
        var app = new TamanApp(r, false);
        app.Resize(w, h);
        app.Push(new MenuScene());
        var scenes = new List<(string, Func<Scene>)> { ("menu", () => new MenuScene()), ("games", () => new ListScene("Mini Games", Catalog.Games, Pal.Berry)), ("gallery", () => new ListScene("Galeri Animasi", Catalog.Gallery, Pal.Lilac)) };
        int n = 0;
        foreach (var e in Catalog.Games.Concat(Catalog.Gallery)) scenes.Add(((++n).ToString("00") + "-" + new string(e.Name.Where(char.IsLetter).ToArray()).ToLowerInvariant(), e.Make));
        scenes.Add(("pet", () => { var p = new PetScene(); return p; }));
        string tag = r == Renderer.Skia ? "skia" : "drawing";
        foreach (var (name, make) in scenes)
        {
            var s = make();
            app.Push(s);
            if (s is PetScene ps && ps.Pet == null) { ps.Adopt(Species.Kucing); ps.Pet.Advance(3 * 3600); ps.Pet.Poop = 1; }
            if (s is ReversiScene rv)
                for (int k = 0; k < 4; k++)
                {
                    var mv = ReversiScene.Moves(rv.B, 1);
                    if (mv.Count == 0 || !rv.PlayerMove(mv[0].x, mv[0].y)) break;
                    rv.AiMove();
                }
            if (s is FourScene fs) { fs.PlayerMove(3); fs.AiMove(); fs.PlayerMove(2); fs.AiMove(); }
            if (s is ThreeScene ts) { ts.PlayerMove(4); ts.AiMove(); ts.PlayerMove(0); ts.AiMove(); }
            if (s is MemoryScene ms) { ms.Pick(0); ms.Pick(Array.IndexOf(ms.Cards, ms.Cards[0], 1)); ms.Pick(5); }
            if (s is HopperScene hs) { hs.Jump(); }
            if (s is StackScene ss) { for (int k = 0; k < 6; k++) { ss.Moving.X = ss.Tower[^1].X + 0.15f; ss.Moving.Z = ss.Tower[^1].Z + 0.1f; ss.Drop(); } }
            for (int k = 0; k < 40; k++) app.Tick(0.05f);
            if (s is MeteorScene mt) { mt.Aim(w / 2f + 60, 150); mt.Fire(); app.Tick(0.1f); }
            app.Render();
            byte[] png;
            if (app.Gfx.Surface is System.Drawing.Bitmap bmp)
            {
                var ms2 = new System.IO.MemoryStream();
                bmp.Save(ms2, System.Drawing.Imaging.ImageFormat.Png);
                png = ms2.ToArray();
            }
            else
            {
                using var img = SkiaSharp.SKImage.FromBitmap(((SkiaGfx)app.Gfx).Bitmap);
                png = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();
            }
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, tag + "-" + name + ".png"), png);
            app.Pop();
        }
        Store.Delete(PetScene.File);
    }

    /// <summary>Measures the renderer: every game and show, moving, drawn into
    /// a window `frames` times. Milliseconds a frame, after a few to warm up, and
    /// how much of the GPU's last picture differs from the CPU's: a wrong picture
    /// is not a fast one.</summary>
    public static void Measure(int frames)
    {
        // (off the device there is no window: the picture is read instead)
        Buitenzorg.App.Window win = null;
        try { win = new Buitenzorg.App.Window("Taman Main: ukur", 680, 430); } catch (DllNotFoundException) { }
        var total = new long[2];
        int wrong = 0, compared = 0;
        foreach (var e in new[] { new Entry("", "Menu", "", "", 0, null) }.Concat(Catalog.Games).Concat(Catalog.Gallery))
        {
            var ms = new string[2];
            uint[] cpuPicture = null;
            string same = "";
            for (int gpu = 0; gpu < 2; gpu++)
            {
                SkiaGfx.AllowGpu = gpu == 1;
                var app = new TamanApp(Renderer.Skia, false);
                app.Resize(680, 430);
                app.Push(new MenuScene());
                if (e.Make != null) app.Push(e.Make());
                if (gpu == 1 && !((SkiaGfx)app.Gfx).OnGpu) { ms[1] = "-"; continue; }
                long t0 = 0;
                for (int k = -5; k < frames; k++)
                {
                    if (k == 0) t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    app.Tick(0.033f);
                    app.Render();
                    if (win != null) win.DrawImage(app.Gfx.Surface, 0, 0); else app.Gfx.GetPixel(0, 0);
                }
                long us = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1_000_000 / System.Diagnostics.Stopwatch.Frequency / frames;
                total[gpu] += us;
                ms[gpu] = (us / 1000) + "." + (us / 100 % 10);
                var picture = Sample(app.Gfx);
                if (gpu == 0) cpuPicture = picture;
                else
                {
                    int tenths = Different(cpuPicture, picture);
                    compared++;
                    if (tenths > WrongAt) wrong++;
                    same = "   beda " + (tenths / 10) + "." + (tenths % 10) + "%" + (tenths > WrongAt ? "  GAMBAR SALAH" : "");
                }
                (app.Gfx as IDisposable)?.Dispose();
            }
            Console.WriteLine("ukur " + e.Name.PadRight(18) + " CPU " + ms[0].PadLeft(6) + " ms   GPU " + ms[1].PadLeft(6) + " ms" + same);
        }
        Console.WriteLine("ukur jumlah: CPU " + total[0] / 1000 + " ms, GPU " + total[1] / 1000 + " ms");
        Console.WriteLine(compared == 0 ? "ukur gambar: tidak ada GPU untuk SkiaSharp di mesin ini"
            : "ukur gambar: " + (compared - wrong) + " dari " + compared + " sama dengan CPU");
        SkiaGfx.AllowGpu = true;
        // a surface the 3D device refuses goes on with the CPU and says nothing
        if (compared > 0 && Buitenzorg.App.Shell.IsAvailable)
            foreach (var line in Buitenzorg.App.Shell.Run("gfx3d").Lines)
                if (line.Contains("draw,") || line.Contains("ditolak") || line.Contains("waktu:")) Console.WriteLine("ukur GPU: " + line.Trim());
    }

    /// <summary>More than this many pixels in a thousand differ: the picture is wrong
    /// (the edges of shapes are smoothed a little differently, that is all that may).</summary>
    const int WrongAt = 30;

    static uint[] Sample(IGfx g)
    {
        const int step = 5;
        var px = new uint[(g.Width / step) * (g.Height / step)];
        int n = 0;
        for (int y = 0; y < g.Height / step; y++)
            for (int x = 0; x < g.Width / step; x++) px[n++] = g.GetPixel(x * step + 2, y * step + 2);
        return px;
    }

    /// <summary>Pixels in a thousand with a channel more than 24 apart.</summary>
    static int Different(uint[] a, uint[] b)
    {
        int n = 0;
        for (int i = 0; i < a.Length; i++)
            for (int s = 0; s < 24; s += 8)
                if (Math.Abs((int)(a[i] >> s & 255) - (int)(b[i] >> s & 255)) > 24) { n++; break; }
        return n * 1000 / a.Length;
    }

    public static (Checks skia, Checks drawing) SelfTestBoth() => (SelfTest(Renderer.Skia), SelfTest(Renderer.Drawing));
}

public static class StackExt
{
    public static float AlongWidth(this StackScene.Block b, bool alongX) => alongX ? b.W : b.D;
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            int fails = 0;
            bool onlySkia = Array.IndexOf(args, "skia") >= 0, onlyDrawing = Array.IndexOf(args, "drawing") >= 0;
            if (!onlyDrawing) { var s = Taman.SelfTest(Renderer.Skia); Console.WriteLine(s.ToString()); fails += s.Failed; }
            if (!onlySkia) { var d = Taman.SelfTest(Renderer.Drawing); Console.WriteLine(d.ToString()); fails += d.Failed; }
            return fails == 0 ? 0 : 1;
        }
        if (Array.IndexOf(args, "--ukur") >= 0) { Taman.Measure(30); return 0; }
        int snap = Array.IndexOf(args, "--snap");
        if (snap >= 0 && snap + 1 < args.Length)
        {
            Taman.Snap(args[snap + 1], Renderer.Skia);
            Taman.Snap(args[snap + 1], Renderer.Drawing);
            return 0;
        }
        var (w, game, stage) = Taman.Build();
        game.Live = true;
        var timer = new DispatcherTimer(33);
        long last = Environment.TickCount64;
        timer.Tick += () =>
        {
            long now = Environment.TickCount64;
            game.Tick(Math.Min(0.1f, (now - last) / 1000f));
            last = now;
            stage.InvalidateVisual();
        };
        timer.Start();
        app.Run(w);
        return 0;
    }
}
