// Lab GPU (`run mgpu`): the Buitenzorg.GPU sample. Every frame is recorded
// into one command buffer -- a render pass (a lit, textured cube and its
// orbiting copies, all from the same vertex/index buffers with their own bind
// groups, plus a wireframe ring) and a compute pass (matrix x vector: a wave
// pattern shown as bars) -- and submitted once. The status line names the
// backends that ran it.

using System;
using Buitenzorg.GPU;
using Buitenzorg.Graphics3D;
using Buitenzorg.UI;

namespace MGpu;

/// <summary>Geometry helpers (8 floats per vertex: position, normal, uv).</summary>
public static class Shapes
{
    public static (float[] v, int[] i) Cube(float s)
    {
        var v = new System.Collections.Generic.List<float>();
        var idx = new System.Collections.Generic.List<int>();
        // (normal, u axis, v axis) per face; corners counter-clockwise seen from outside
        int[,] faces = { { 0, 0, 1, 1, 0, 0, 0, 1, 0 }, { 0, 0, -1, -1, 0, 0, 0, 1, 0 }, { 1, 0, 0, 0, 0, -1, 0, 1, 0 },
                         { -1, 0, 0, 0, 0, 1, 0, 1, 0 }, { 0, 1, 0, 1, 0, 0, 0, 0, -1 }, { 0, -1, 0, 1, 0, 0, 0, 0, 1 } };
        for (int f = 0; f < 6; f++)
        {
            float nx = faces[f, 0], ny = faces[f, 1], nz = faces[f, 2];
            float ux = faces[f, 3], uy = faces[f, 4], uz = faces[f, 5];
            float vx = faces[f, 6], vy = faces[f, 7], vz = faces[f, 8];
            int b = v.Count / 8;
            for (int k = 0; k < 4; k++)
            {
                float a = k == 0 || k == 3 ? -1 : 1, c = k < 2 ? -1 : 1;
                v.Add((nx + ux * a + vx * c) * s); v.Add((ny + uy * a + vy * c) * s); v.Add((nz + uz * a + vz * c) * s);
                v.Add(nx); v.Add(ny); v.Add(nz);
                v.Add(a < 0 ? 0 : 1); v.Add(c < 0 ? 1 : 0);
            }
            idx.Add(b); idx.Add(b + 1); idx.Add(b + 2); idx.Add(b); idx.Add(b + 2); idx.Add(b + 3);
        }
        return (v.ToArray(), idx.ToArray());
    }

    /// <summary>A flat ring of quads in the XZ plane.</summary>
    public static (float[] v, int[] i) Ring(float r0, float r1, int n)
    {
        var v = new float[(n + 1) * 2 * 8];
        var idx = new int[n * 6];
        for (int k = 0; k <= n; k++)
        {
            float a = k * 2 * MathF.PI / n, c = MathF.Cos(a), s = MathF.Sin(a);
            for (int j = 0; j < 2; j++)
            {
                float r = j == 0 ? r0 : r1;
                int o = (k * 2 + j) * 8;
                v[o] = c * r; v[o + 1] = 0; v[o + 2] = s * r; v[o + 4] = 1; v[o + 6] = k / (float)n; v[o + 7] = j;
            }
            if (k < n)
            {
                int b = k * 2, o = k * 6;
                idx[o] = b; idx[o + 1] = b + 2; idx[o + 2] = b + 1; idx[o + 3] = b + 1; idx[o + 4] = b + 2; idx[o + 5] = b + 3;
            }
        }
        return (v, idx);
    }

    public static int[] Checker(int n, int a, int b)
    {
        var p = new int[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                p[y * n + x] = unchecked((int)0xFF000000) | ((((x * 4 / n) + (y * 4 / n)) & 1) == 0 ? a : b);
        return p;
    }
}

/// <summary>The scene and the compute job, recorded into one command buffer per frame.</summary>
public sealed class GpuScene : IDisposable
{
    public const int Bars = 32;
    public readonly GpuAdapter Adapter;
    public readonly GpuDevice Device;
    readonly GpuBuffer _cubeV, _cubeI, _ringV, _ringI, _wave, _phase, _bars;
    readonly GpuTexture _checker;
    readonly GpuRenderPipeline _lit, _wire;
    readonly GpuComputePipeline _matvec;
    readonly Lighting _light = new Lighting();
    GpuTexture? _target;
    public float Time;
    public GpuStats Stats;
    public float[] BarValues = new float[Bars];

    public GpuScene(GpuDeviceOptions? options = null)
    {
        Adapter = GpuAdapter.Request();
        Device = Adapter.RequestDevice(options);
        var (cv, ci) = Shapes.Cube(1f);
        _cubeV = Device.CreateBuffer(cv, GpuBufferUsage.Vertex, "kubus");
        _cubeI = Device.CreateIndexBuffer(ci, "kubus");
        var (rv, ri) = Shapes.Ring(2.2f, 2.5f, 48);
        _ringV = Device.CreateBuffer(rv, GpuBufferUsage.Vertex, "cincin");
        _ringI = Device.CreateIndexBuffer(ri, "cincin");
        _checker = Device.CreateTexture(16, 16, GpuTextureUsage.TextureBinding);
        Device.Queue.WriteTexture(_checker, Shapes.Checker(16, 0x7CC4A4, 0x1E4D3A));
        _lit = Device.CreateRenderPipeline(new GpuRenderPipelineDescriptor { Shading = GpuShading.Lambert, Label = "terang" });
        _wire = Device.CreateRenderPipeline(new GpuRenderPipelineDescriptor { Shading = GpuShading.Unlit, Topology = GpuTopology.Wireframe, Cull = GpuCullMode.None, Label = "rangka" });
        _matvec = Device.CreateComputePipeline(GpuComputeKernel.MatVec);
        // the wave matrix: row r = a cosine of frequency (r + 1) over 16 phase samples
        var w = new float[Bars * 16];
        for (int r = 0; r < Bars; r++)
            for (int c = 0; c < 16; c++)
                w[r * 16 + c] = MathF.Cos((r + 1) * c * 0.19f) / 16f;
        _wave = Device.CreateBuffer(w, GpuBufferUsage.Storage, "gelombang");
        _phase = Device.CreateBuffer(16 * 4, GpuBufferUsage.Storage | GpuBufferUsage.CopyDst, "fase");
        _bars = Device.CreateBuffer(Bars * 4, GpuBufferUsage.Storage | GpuBufferUsage.MapRead, "batang");
        _light.Lights.Add(LightSource.Directional(new Vector3(-0.4f, -1f, -0.6f), 0xFFFFFF, 0.9f));
        _light.AmbientIntensity = 0.35f;
        _light.Eye = new Vector3(0, 2.5f, 7);
    }

    public GpuTexture Target => _target!;

    /// <summary>Record and submit one frame at w x h.</summary>
    public GpuStats Frame(int w, int h)
    {
        if (_target == null || _target.Width != w || _target.Height != h)
        {
            _target?.Dispose();
            _target = Device.CreateTexture(w, h, GpuTextureUsage.RenderAttachment | GpuTextureUsage.CopySrc);
        }
        var phase = new float[16];
        for (int c = 0; c < 16; c++) phase[c] = MathF.Sin(Time * 1.7f + c * 0.6f);
        Device.Queue.WriteBuffer(_phase, 0, phase);

        var vp = Matrix4.Perspective(0.9f, w / (float)Math.Max(1, h), 0.1f, 50f) * Matrix4.LookAt(_light.Eye, Vector3.Zero, Vector3.UnitY);
        var enc = Device.CreateCommandEncoder("bingkai");
        var pass = enc.BeginRenderPass(new GpuRenderPassDescriptor { ColorAttachment = _target, ClearColor = 0x0E1F18 });
        pass.SetPipeline(_lit);
        pass.SetVertexBuffer(_cubeV);
        pass.SetIndexBuffer(_cubeI);
        pass.SetBindGroup(new GpuBindGroup
        {
            Model = Matrix4.RotationY(Time * 0.8f) * Matrix4.RotationX(Time * 0.5f),
            ViewProjection = vp, Texture = _checker, Lighting = _light,
        });
        pass.Draw();
        for (int k = 0; k < 4; k++)
        {
            float a = Time * 0.6f + k * MathF.PI / 2;
            pass.SetBindGroup(new GpuBindGroup
            {
                Model = Matrix4.Translation(new Vector3(MathF.Cos(a) * 2.35f, 0.15f * MathF.Sin(Time * 2 + k), MathF.Sin(a) * 2.35f))
                        * Matrix4.RotationY(-a) * Matrix4.Scaling(new Vector3(0.25f, 0.25f, 0.25f)),
                ViewProjection = vp, Color = k % 2 == 0 ? 0xF2C14E : 0xE07A5F, Lighting = _light,
            });
            pass.Draw();
        }
        pass.SetPipeline(_wire);
        pass.SetVertexBuffer(_ringV);
        pass.SetIndexBuffer(_ringI);
        pass.SetBindGroup(new GpuBindGroup { Model = Matrix4.RotationY(-Time * 0.3f), ViewProjection = vp, Color = 0x7CC4A4 });
        pass.Draw();
        pass.End();

        var cp = enc.BeginComputePass();
        cp.SetPipeline(_matvec);
        cp.SetBindGroup(new GpuComputeBindGroup { A = _wave, B = _phase, Output = _bars, Rows = Bars, Cols = 16 });
        cp.Dispatch();
        cp.End();

        Stats = Device.Queue.Submit(enc.Finish());
        BarValues = _bars.Read();
        return Stats;
    }

    public void Dispose()
    {
        _target?.Dispose();
        _checker.Dispose();
        Device.Dispose();
    }
}

public sealed class GpuView : Control
{
    public readonly GpuScene Scene;
    public int Frames;

    public GpuView(GpuScene s) { Scene = s; }

    protected override Size MeasureOverride(Size a) => new Size(Math.Max(240, a.Width), Math.Max(200, a.Height));

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        int barH = 56;
        int w = Math.Max(16, Math.Min(1024, b.Width)), h = Math.Max(16, Math.Min(1024, b.Height - barH - 6));
        Scene.Frame(w, h);
        Frames++;
        if (Scene.Target.RenderTarget != null) dc.Present3D(Scene.Target.RenderTarget, b.X, b.Y);
        // the compute result: one bar per row of the matrix x vector
        int y0 = b.Y + h + 6, bw = Math.Max(2, w / GpuScene.Bars);
        dc.FillRoundRect(new Rect(b.X, y0, w, barH), 6, 0x13281F);
        for (int i = 0; i < GpuScene.Bars; i++)
        {
            float v = Math.Clamp(Scene.BarValues[i], -1f, 1f);
            int bh = (int)(MathF.Abs(v) * (barH / 2 - 4));
            int mid = y0 + barH / 2;
            var r = v >= 0 ? new Rect(b.X + i * bw + 1, mid - bh, bw - 2, Math.Max(1, bh)) : new Rect(b.X + i * bw + 1, mid, bw - 2, Math.Max(1, bh));
            dc.FillRect(r, v >= 0 ? 0x7CC4A4 : 0xE07A5F);
        }
    }
}

public static class GpuApp
{
    public static (Window, GpuView, TextBlock) Build(bool headless = false)
    {
        var w = new Window("Lab GPU", 720, 560, headless);
        var scene = new GpuScene();
        var view = new GpuView(scene);
        var status = new TextBlock("") { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        var play = new ToggleButton("Jeda") { IsChecked = true };
        play.IsCheckedChanged += b => b.Content = b.IsChecked ? "Jeda" : "Putar";
        var root = new DockPanel { Margin = new Thickness(16) };
        root.Children.Add(Kit.Header("Pengembang", "Lab GPU", IconKind.Cpu, 0x7CC4A4, play).DockTo(Dock.Top));
        root.Children.Add(status.DockTo(Dock.Bottom));
        root.Children.Add(view);
        w.Content = root;
        Application.Current?.Apply(w);
        w.UpdateLayout();
        void Show() => status.Text = "gambar: " + scene.Target?.Backend + "  ·  komputasi: "
            + (scene.Device.ComputeOnDevice ? scene.Adapter.ComputeBackend : "CPU program (" + scene.Adapter.ComputeBackend + ")")
            + "  ·  " + scene.Stats;
        if (!headless)
        {
            long last = Clock.Now;
            var timer = new DispatcherTimer(50);
            timer.Tick += () =>
            {
                long now = Clock.Now;
                if (play.IsChecked) { scene.Time += Math.Min(200, now - last) / 1000f; view.InvalidateVisual(); }
                last = now;
                Show();
            };
            timer.Start();
        }
        w.Closing += () => scene.Dispose();
        return (w, view, status);
    }

    static int R(int c) => (c >> 16) & 0xFF;
    static int G(int c) => (c >> 8) & 0xFF;
    static int B(int c) => c & 0xFF;

    static float[] Rand(int n, ref uint s)
    {
        var a = new float[n];
        for (int i = 0; i < n; i++) { s = s * 1664525 + 1013904223; a[i] = ((s >> 8) & 0xFFFF) / 32768f - 1f; }
        return a;
    }

    /// <summary>One flat triangle at depth z covering the centre (identity transforms = clip space).</summary>
    static float[] Tri(float z, bool clockwise)
    {
        float[] p = clockwise ? new float[] { -0.8f, -0.8f, 0f, 0.8f, 0.8f, -0.8f } : new float[] { -0.8f, -0.8f, 0.8f, -0.8f, 0f, 0.8f };
        var v = new float[24];
        for (int k = 0; k < 3; k++) { v[k * 8] = p[k * 2]; v[k * 8 + 1] = p[k * 2 + 1]; v[k * 8 + 2] = z; v[k * 8 + 5] = 1; }
        return v;
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Lab GPU");
        var adapter = GpuAdapter.Request();
        c.That(adapter.RenderBackend.Length > 0 && adapter.ComputeBackend.Length > 0, "adapter names both backends");
        using var dev = adapter.RequestDevice();
        var tex = dev.CreateTexture(64, 64, GpuTextureUsage.RenderAttachment | GpuTextureUsage.CopySrc);
        var unlit = dev.CreateRenderPipeline(new GpuRenderPipelineDescriptor { Shading = GpuShading.Unlit });
        var noDepth = dev.CreateRenderPipeline(new GpuRenderPipelineDescriptor { Shading = GpuShading.Unlit, DepthTest = false });
        var bothSides = dev.CreateRenderPipeline(new GpuRenderPipelineDescriptor { Shading = GpuShading.Unlit, Cull = GpuCullMode.None });
        var far = dev.CreateBuffer(Tri(0.5f, false), GpuBufferUsage.Vertex | GpuBufferUsage.CopyDst, "jauh");
        var near = dev.CreateBuffer(Tri(-0.5f, false), GpuBufferUsage.Vertex, "dekat");
        var back = dev.CreateBuffer(Tri(0f, true), GpuBufferUsage.Vertex, "belakang");

        GpuStats Pass(GpuRenderPipeline p, params (GpuBuffer vb, int color)[] draws)
        {
            var e = dev.CreateCommandEncoder();
            var rp = e.BeginRenderPass(new GpuRenderPassDescriptor { ColorAttachment = tex, ClearColor = 0x102030 });
            rp.SetPipeline(p);
            foreach (var d in draws)
            {
                rp.SetVertexBuffer(d.vb);
                rp.SetBindGroup(new GpuBindGroup { Color = d.color });
                rp.Draw();
            }
            rp.End();
            return dev.Queue.Submit(e.Finish());
        }

        var st = Pass(unlit);
        c.That(tex.ReadPixel(1, 1) == 0x102030, "render pass clears to the clear colour (" + tex.ReadPixel(1, 1).ToString("X6") + ")");
        st = Pass(unlit, (far, 0xFF0000));
        int px = tex.ReadPixel(32, 32);
        c.That(R(px) > 200 && G(px) < 60 && B(px) < 60, "a triangle is drawn in its colour (" + px.ToString("X6") + ")");
        c.That(st.Draws == 1 && st.Triangles == 1 && st.Uploads == 1, "stats: 1 draw, 1 triangle, 1 upload (" + st + ")");
        st = Pass(unlit, (far, 0xFF0000));
        c.That(st.Uploads == 0, "an unchanged vertex buffer is not uploaded again");
        dev.Queue.WriteBuffer(far, 0, Tri(0.5f, false));
        st = Pass(unlit, (far, 0xFF0000));
        c.That(st.Uploads == 1, "a written buffer is uploaded once more");
        Pass(unlit, (near, 0x00FF00), (far, 0xFF0000));
        px = tex.ReadPixel(32, 32);
        c.That(G(px) > 200 && R(px) < 60, "depth test keeps the near triangle drawn first (" + px.ToString("X6") + ")");
        Pass(noDepth, (near, 0x00FF00), (far, 0xFF0000));
        px = tex.ReadPixel(32, 32);
        c.That(R(px) > 200 && G(px) < 60, "without the depth test the later triangle wins (" + px.ToString("X6") + ")");
        Pass(unlit, (back, 0xFFFF00));
        c.That(tex.ReadPixel(32, 32) == 0x102030, "a back face is culled");
        Pass(bothSides, (back, 0xFFFF00));
        px = tex.ReadPixel(32, 32);
        c.That(R(px) > 200 && G(px) > 200, "Cull None draws the back face (" + px.ToString("X6") + ")");

        // command buffer rules
        var enc = dev.CreateCommandEncoder();
        var open = enc.BeginRenderPass(new GpuRenderPassDescriptor { ColorAttachment = tex });
        bool threw = false;
        try { enc.Finish(); } catch (InvalidOperationException) { threw = true; }
        c.That(threw, "Finish with a pass still open is refused");
        open.End();
        var cb = enc.Finish();
        dev.Queue.Submit(cb);
        threw = false;
        try { dev.Queue.Submit(cb); } catch (InvalidOperationException) { threw = true; }
        c.That(threw, "a command buffer runs only once");
        threw = false;
        try { far.Read(); } catch (InvalidOperationException) { threw = true; }
        c.That(threw, "reading a buffer without MapRead is refused");

        // compute: the default device and one forced onto COMPUTE_OP
        uint seed = 12345;
        int rows = 40, cols = 24;
        var wm = Rand(rows * cols, ref seed);
        var xv = Rand(cols, ref seed);
        var want = new float[rows];
        for (int r = 0; r < rows; r++) { float s = 0; for (int k = 0; k < cols; k++) s += wm[r * cols + k] * xv[k]; want[r] = s; }
        foreach (bool force in new[] { false, true })
        {
            using var d2 = adapter.RequestDevice(new GpuDeviceOptions { ForceDeviceCompute = force });
            var bw = d2.CreateBuffer(wm, GpuBufferUsage.Storage, "W");
            var bx = d2.CreateBuffer(xv, GpuBufferUsage.Storage, "x");
            var by = d2.CreateBuffer(rows * 4, GpuBufferUsage.Storage | GpuBufferUsage.MapRead, "y");
            var e = d2.CreateCommandEncoder();
            var cp = e.BeginComputePass();
            cp.SetPipeline(d2.CreateComputePipeline(GpuComputeKernel.MatVec));
            cp.SetBindGroup(new GpuComputeBindGroup { A = bw, B = bx, Output = by, Rows = rows, Cols = cols });
            cp.Dispatch();
            cp.End();
            var s2 = d2.Queue.Submit(e.Finish());
            var got = by.Read();
            float err = 0;
            for (int r = 0; r < rows; r++) err = Math.Max(err, MathF.Abs(got[r] - want[r]));
            string where = d2.ComputeOnDevice ? "on " + adapter.ComputeBackend : "on the CPU";
            c.That(err < 1e-3f, "MatVec 40x24 " + where + " matches the reference (max error " + err + ")");
            c.That(s2.DeviceDispatches == (d2.ComputeOnDevice ? 1 : 0), "the dispatch ran where the device says (" + s2 + ")");
        }
        {
            int m = 6, inner = 10, n = 5;
            var a = Rand(m * inner, ref seed);
            var b = Rand(inner * n, ref seed);
            using var d3 = adapter.RequestDevice(new GpuDeviceOptions { ForceDeviceCompute = true });
            var ba = d3.CreateBuffer(a, GpuBufferUsage.Storage, "A");
            var bb = d3.CreateBuffer(b, GpuBufferUsage.Storage, "B");
            var bc = d3.CreateBuffer(m * n * 4, GpuBufferUsage.Storage | GpuBufferUsage.MapRead, "C");
            var bs = d3.CreateBuffer(new float[] { 1, 2, 3, 4 }, GpuBufferUsage.Storage | GpuBufferUsage.CopySrc, "s");
            var bt = d3.CreateBuffer(new float[] { 10, 20, 30, 40 }, GpuBufferUsage.Storage | GpuBufferUsage.CopyDst | GpuBufferUsage.MapRead, "t");
            var bu = d3.CreateBuffer(4 * 4, GpuBufferUsage.Storage | GpuBufferUsage.CopyDst | GpuBufferUsage.MapRead, "u");
            var e = d3.CreateCommandEncoder();
            var cp = e.BeginComputePass();
            cp.SetPipeline(d3.CreateComputePipeline(GpuComputeKernel.MatMul));
            cp.SetBindGroup(new GpuComputeBindGroup { A = ba, B = bb, Output = bc, Rows = m, Inner = inner, Cols = n });
            cp.Dispatch();
            cp.SetPipeline(d3.CreateComputePipeline(GpuComputeKernel.Saxpy));
            cp.SetBindGroup(new GpuComputeBindGroup { A = bs, Output = bt, Alpha = 2f });
            cp.Dispatch();
            cp.End();
            e.CopyBufferToBuffer(bs, 1, bu, 0, 3);
            var s3 = d3.Queue.Submit(e.Finish());
            var cm = bc.Read();
            float err = 0;
            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                {
                    float s = 0;
                    for (int k = 0; k < inner; k++) s += a[i * inner + k] * b[k * n + j];
                    err = Math.Max(err, MathF.Abs(cm[i * n + j] - s));
                }
            c.That(err < 1e-3f, "MatMul 6x10 * 10x5 matches the reference (max error " + err + ")");
            var t = bt.Read();
            c.That(t[0] == 12 && t[3] == 48, "Saxpy y = 2x + y");
            var u = bu.Read();
            c.That(u[0] == 2 && u[2] == 4 && u[3] == 0 && s3.Copies == 1, "CopyBufferToBuffer copies the range");
        }

        // the demo window, headless: one frame through both passes
        var (w, view, status) = Build(true);
        view.Scene.Time = 1.3f;
        var fs = view.Scene.Frame(200, 150);
        int centre = view.Scene.Target.ReadPixel(100, 75);
        c.That(fs.Draws == 6 && fs.Dispatches == 1, "a demo frame = 6 draws + 1 dispatch (" + fs + ")");
        c.That(centre != 0x0E1F18, "the cube covers the centre (" + centre.ToString("X6") + ")");
        float sum = 0;
        foreach (var v in view.Scene.BarValues) sum += MathF.Abs(v);
        c.That(sum > 0.1f, "the compute pass produced the bars");
        var fs2 = view.Scene.Frame(200, 150);
        c.That(fs2.Uploads == 0, "the next frame re-uploads nothing (" + fs2 + ")");
        view.Scene.Dispose();
        Console.WriteLine("Lab GPU: render " + tex.Backend + ", compute " + adapter.ComputeBackend);
        tex.Dispose();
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
            var c = GpuApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, _, _) = GpuApp.Build();
        app.Run(w);
        return 0;
    }
}
