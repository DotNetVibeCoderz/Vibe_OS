// Buitenzorg.GPU -- a WebGPU-style API: an adapter, a device with a queue,
// buffers and textures, pipelines, and command encoders whose render and
// compute passes are recorded first and run when the queue submits them.
//
// What runs it:
//   * render passes -> the kernel's 3D path (GFX3D, the same one
//     Buitenzorg.Graphics3D uses): the native GPU backend where there is one
//     (Intel render engine, V3D on the Pi 4, virgl in QEMU), else the
//     kernel's rasterizer. A buffer is uploaded once per change, not per draw.
//   * compute passes -> COMPUTE_OP (72): the GPU's compute backend (V3D QPUs
//     on the Pi 4) when there is one, else the program's own CPU (the kernel's
//     CPU reference is slower than that; GpuDeviceOptions.ForceDeviceCompute
//     uses it anyway, to test the path).
//
// Honest limits: pipelines are fixed-function (unlit / Lambert / Phong
// shading, texture, blend, wireframe, culling, depth) -- there are no shader
// programs, so no SPIR-V or WGSL; the compute kernels are a fixed set
// (matrix x vector, matrix x matrix, SAXPY, scale). Off the device the same
// API runs on the managed stand-ins (Graphics3D's software rasterizer, CPU
// loops), so apps and their self-tests run anywhere.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Buitenzorg.Graphics3D;

namespace Buitenzorg.GPU;

internal static class GpuNative
{
    [DllImport("buitenzorg")] internal static extern long GpuComputeInfo(byte[] name);
    [DllImport("buitenzorg")] internal static extern long GpuComputeAlloc(int bytes);
    [DllImport("buitenzorg")] internal static extern int GpuComputeFree(long handle);
    [DllImport("buitenzorg")] internal static extern int GpuComputeWrite(long handle, float[] data, int start, int count, int offsetBytes);
    [DllImport("buitenzorg")] internal static extern int GpuComputeRead(long handle, float[] data, int start, int count, int offsetBytes);
    [DllImport("buitenzorg")] internal static extern long GpuComputeGemv(long w, long x, long y, int rows, int cols);

    static int _mode; // 0 unknown, 1 device, 2 off the device / no syscall
    static long _info;
    static string _name = "";

    static void Probe()
    {
        if (_mode != 0) return;
        try
        {
            var b = new byte[64];
            _info = GpuComputeInfo(b);
            int n = Array.IndexOf(b, (byte)0);
            _name = System.Text.Encoding.UTF8.GetString(b, 0, n < 0 ? b.Length : n);
            _mode = _info < 0 ? 2 : 1;
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _mode = 2; }
    }

    internal static bool Present { get { Probe(); return _mode == 1; } }
    /// <summary>bz_abi::compute_kind (0 = the kernel's CPU reference).</summary>
    internal static int Kind { get { Probe(); return _mode == 1 ? (int)(_info & 0xFFFF) : -1; } }
    internal static int RowAlign { get { Probe(); return Math.Max(1, (int)((_info >> 16) & 0xFFFF)); } }
    internal static int ColAlign { get { Probe(); return Math.Max(1, (int)((_info >> 32) & 0xFFFF)); } }
    internal static string Name { get { Probe(); return _name; } }
}

/// <summary>What a buffer may be used for (flags, as WebGPU's GPUBufferUsage).</summary>
[Flags]
public enum GpuBufferUsage
{
    None = 0,
    /// <summary>Vertices: 8 floats each (x, y, z, nx, ny, nz, u, v).</summary>
    Vertex = 1,
    /// <summary>Triangle indices (ints).</summary>
    Index = 2,
    /// <summary>Input/output of compute passes (floats).</summary>
    Storage = 4,
    CopySrc = 8,
    CopyDst = 16,
    /// <summary>The CPU may read it back (<see cref="GpuBuffer.Read"/>).</summary>
    MapRead = 32,
}

[Flags]
public enum GpuTextureUsage
{
    None = 0,
    /// <summary>A render pass may draw into it (it gets a color + depth buffer).</summary>
    RenderAttachment = 1,
    /// <summary>A draw may sample it (<see cref="GpuBindGroup.Texture"/>).</summary>
    TextureBinding = 2,
    /// <summary>The CPU may read its pixels.</summary>
    CopySrc = 4,
}

public enum GpuShading { Unlit, Lambert, Phong }
public enum GpuCullMode { None, Back }
public enum GpuTopology { TriangleList, Wireframe }
public enum GpuLoadOp { Clear, Load }

/// <summary>The fixed set of compute kernels (there are no shader programs).</summary>
public enum GpuComputeKernel
{
    /// <summary>y = W x; bindings: W (rows x cols, row-major), x (cols), y (rows).</summary>
    MatVec,
    /// <summary>C = A B; bindings: A (rows x inner), B (inner x cols), C (rows x cols).</summary>
    MatMul,
    /// <summary>y = a x + y; bindings: x, y; parameter a.</summary>
    Saxpy,
    /// <summary>y = a x; bindings: x, y; parameter a.</summary>
    Scale,
}

/// <summary>A GPU buffer. Its contents live on the CPU side too, so it can be
/// copied and read back; the GPU copy is refreshed when the data changed.</summary>
public sealed class GpuBuffer : IDisposable
{
    public int Size { get; }
    public GpuBufferUsage Usage { get; }
    public string Label { get; }
    internal readonly float[]? Floats;
    internal readonly int[]? Ints;
    /// <summary>Bumped by every write; GPU-side copies compare it.</summary>
    internal int Version;
    internal bool Disposed;
    internal GpuDevice Device;

    internal GpuBuffer(GpuDevice device, int size, GpuBufferUsage usage, string label)
    {
        if (size <= 0 || size % 4 != 0) throw new ArgumentException("a buffer is a whole number of 4-byte elements", nameof(size));
        Device = device; Size = size; Usage = usage; Label = label;
        if ((usage & GpuBufferUsage.Index) != 0) Ints = new int[size / 4];
        else Floats = new float[size / 4];
    }

    /// <summary>The number of 4-byte elements.</summary>
    public int Length => Size / 4;

    /// <summary>Read the contents back (needs <see cref="GpuBufferUsage.MapRead"/>).
    /// Submitted work is complete when Submit returns, so this never waits.</summary>
    public float[] Read()
    {
        if ((Usage & GpuBufferUsage.MapRead) == 0) throw new InvalidOperationException("buffer '" + Label + "' was not created with MapRead");
        if (Floats == null) throw new InvalidOperationException("an index buffer holds ints: use ReadInts");
        return (float[])Floats.Clone();
    }

    public int[] ReadInts()
    {
        if ((Usage & GpuBufferUsage.MapRead) == 0) throw new InvalidOperationException("buffer '" + Label + "' was not created with MapRead");
        if (Ints == null) throw new InvalidOperationException("a float buffer: use Read");
        return (int[])Ints.Clone();
    }

    public void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
        Device.Forget(this);
    }
}

/// <summary>A picture: a render target (color + depth) and/or a sampled texture.</summary>
public sealed class GpuTexture : IDisposable
{
    public int Width { get; }
    public int Height { get; }
    public GpuTextureUsage Usage { get; }
    internal Device3D? Target;
    internal Texture3D? Sampled;
    internal int[]? Pixels;
    internal bool Dirty;

    internal GpuTexture(int width, int height, GpuTextureUsage usage)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("texture size");
        Width = width; Height = height; Usage = usage;
        if ((usage & GpuTextureUsage.RenderAttachment) != 0) Target = new Device3D(width, height);
        if ((usage & GpuTextureUsage.TextureBinding) != 0) Pixels = new int[width * height];
    }

    /// <summary>The render context behind a RenderAttachment texture (for
    /// Buitenzorg.UI's DrawingContext.Present3D); null otherwise.</summary>
    public Device3D? RenderTarget => Target;

    /// <summary>"GPU (virgl)", "kernel rasterizer", "simulated" -- what draws a render target.</summary>
    public string Backend => Target?.Backend ?? "-";

    /// <summary>The rendered picture, 0x00RRGGBB row by row (needs CopySrc).</summary>
    public int[] ReadPixels()
    {
        if ((Usage & GpuTextureUsage.CopySrc) == 0) throw new InvalidOperationException("texture was not created with CopySrc");
        if (Target != null) return Target.ReadPixels();
        return (int[])Pixels!.Clone();
    }

    public int ReadPixel(int x, int y)
    {
        if ((Usage & GpuTextureUsage.CopySrc) == 0) throw new InvalidOperationException("texture was not created with CopySrc");
        if (Target != null) return Target.ReadPixel(x, y);
        return Pixels![y * Width + x] & 0xFFFFFF;
    }

    /// <summary>Copy a render target into a window (client coordinates); the window's Present shows it.</summary>
    public bool PresentTo(int windowId, int x, int y) => Target != null && Target.PresentTo(windowId, x, y);

    internal Texture3D? ForSampling()
    {
        if (Pixels == null) return null;
        if (Sampled == null || Dirty)
        {
            Sampled?.Dispose();
            Sampled = new Texture3D(Width, Height, Pixels);
            Dirty = false;
        }
        return Sampled;
    }

    public void Dispose()
    {
        Target?.Dispose(); Target = null;
        Sampled?.Dispose(); Sampled = null;
    }
}

/// <summary>How a render pipeline draws (fixed-function: no shader programs).</summary>
public sealed class GpuRenderPipelineDescriptor
{
    public GpuShading Shading = GpuShading.Lambert;
    public GpuCullMode Cull = GpuCullMode.Back;
    public GpuTopology Topology = GpuTopology.TriangleList;
    public bool DepthTest = true;
    public bool DepthWrite = true;
    /// <summary>Alpha blending with <see cref="GpuBindGroup.Opacity"/>.</summary>
    public bool Blend;
    public int Shininess = 32;
    public float Specular = 0.5f;
    public string Label = "";
}

public sealed class GpuRenderPipeline
{
    public GpuRenderPipelineDescriptor Descriptor { get; }
    internal readonly DrawFlags Flags;

    internal GpuRenderPipeline(GpuRenderPipelineDescriptor d)
    {
        Descriptor = d;
        var f = d.Shading == GpuShading.Phong ? DrawFlags.Phong : d.Shading == GpuShading.Lambert ? DrawFlags.Lambert : DrawFlags.Unlit;
        if (d.Cull == GpuCullMode.None) f |= DrawFlags.DoubleSided;
        if (d.Topology == GpuTopology.Wireframe) f |= DrawFlags.Wireframe;
        if (!d.DepthTest) f |= DrawFlags.NoDepthTest;
        if (!d.DepthWrite) f |= DrawFlags.NoDepthWrite;
        if (d.Blend) f |= DrawFlags.Blend;
        Flags = f;
    }
}

public sealed class GpuComputePipeline
{
    public GpuComputeKernel Kernel { get; }
    internal GpuComputePipeline(GpuComputeKernel k) { Kernel = k; }
}

/// <summary>What a draw reads: transforms, colour, texture, lights.</summary>
public sealed class GpuBindGroup
{
    public Matrix4 Model = Matrix4.Identity;
    public Matrix4 ViewProjection = Matrix4.Identity;
    /// <summary>0xRRGGBB, multiplied with the vertices / texture.</summary>
    public int Color = 0xFFFFFF;
    public float Opacity = 1f;
    public GpuTexture? Texture;
    public Lighting? Lighting;
}

/// <summary>What a compute dispatch reads and writes.</summary>
public sealed class GpuComputeBindGroup
{
    public GpuBuffer? A, B, Output;
    /// <summary>Matrix sizes (MatVec: rows x cols; MatMul: A is Rows x Inner, B Inner x Cols).</summary>
    public int Rows, Cols, Inner;
    /// <summary>The scalar of Saxpy / Scale.</summary>
    public float Alpha = 1f;
}

public sealed class GpuRenderPassDescriptor
{
    public GpuTexture? ColorAttachment;
    public GpuLoadOp LoadOp = GpuLoadOp.Clear;
    /// <summary>0xRRGGBB.</summary>
    public int ClearColor;
    public bool ClearDepth = true;
}

/// <summary>Recorded work; run by <see cref="GpuQueue.Submit"/>, once.</summary>
public sealed class GpuCommandBuffer
{
    internal readonly List<Action> Commands;
    internal bool Submitted;
    public string Label { get; }
    internal GpuCommandBuffer(List<Action> c, string label) { Commands = c; Label = label; }
    public int CommandCount => Commands.Count;
}

/// <summary>What the last submit did.</summary>
public struct GpuStats
{
    public int Draws, Triangles, Pixels, Dispatches, Copies, Uploads;
    /// <summary>Compute microseconds the backend reported (0 on the CPU).</summary>
    public long ComputeMicros;
    /// <summary>Dispatches that ran on the device's compute backend (else on the CPU).</summary>
    public int DeviceDispatches;
    public override string ToString() =>
        Draws + " gambar (" + Triangles + " segitiga), " + Dispatches + " komputasi (" + DeviceDispatches + " di perangkat), " + Copies + " salin, " + Uploads + " unggah";
}

public sealed class GpuDeviceOptions
{
    /// <summary>Run compute passes through COMPUTE_OP even when its backend is the
    /// kernel's CPU reference (normally they then run in the program).</summary>
    public bool ForceDeviceCompute;
}

/// <summary>The entry point: what the machine offers.</summary>
public sealed class GpuAdapter
{
    GpuAdapter() { }

    public static GpuAdapter Request() => new GpuAdapter();

    /// <summary>The 3D backend a render target gets ("GPU (virgl)", "kernel rasterizer", "simulated").</summary>
    public string RenderBackend
    {
        get { using var t = new GpuTexture(4, 4, GpuTextureUsage.RenderAttachment); return t.Backend; }
    }

    /// <summary>The compute backend's name ("V3D 4.2 QPU", "CPU reference", "simulasi").</summary>
    public string ComputeBackend => GpuNative.Present ? GpuNative.Name : "simulasi";

    /// <summary>True when compute passes run on real GPU hardware.</summary>
    public bool ComputeOnGpu => GpuNative.Present && GpuNative.Kind > 0;

    public GpuDevice RequestDevice(GpuDeviceOptions? options = null) => new GpuDevice(options ?? new GpuDeviceOptions());
}

public sealed class GpuDevice : IDisposable
{
    public GpuQueue Queue { get; }
    internal readonly GpuDeviceOptions Options;
    // GPU-side copies: meshes per (vertex buffer, index buffer), compute buffers per buffer
    readonly Dictionary<(GpuBuffer, GpuBuffer?), (Mesh3D mesh, int vv, int iv)> _meshes = new();
    readonly Dictionary<(GpuBuffer, int, int), (long handle, int version)> _compute = new();
    internal readonly List<long> Scratch = new();

    internal GpuDevice(GpuDeviceOptions o) { Options = o; Queue = new GpuQueue(this); }

    /// <summary>Whether compute passes of this device go to COMPUTE_OP.</summary>
    public bool ComputeOnDevice => GpuNative.Present && (GpuNative.Kind > 0 || Options.ForceDeviceCompute);

    public GpuBuffer CreateBuffer(int size, GpuBufferUsage usage, string label = "") => new GpuBuffer(this, size, usage, label);

    /// <summary>A buffer with its contents (floats).</summary>
    public GpuBuffer CreateBuffer(float[] data, GpuBufferUsage usage, string label = "")
    {
        var b = new GpuBuffer(this, data.Length * 4, usage, label);
        Array.Copy(data, b.Floats!, data.Length);
        return b;
    }

    /// <summary>An index buffer with its contents.</summary>
    public GpuBuffer CreateIndexBuffer(int[] indices, string label = "")
    {
        var b = new GpuBuffer(this, indices.Length * 4, GpuBufferUsage.Index | GpuBufferUsage.CopyDst, label);
        Array.Copy(indices, b.Ints!, indices.Length);
        return b;
    }

    public GpuTexture CreateTexture(int width, int height, GpuTextureUsage usage) => new GpuTexture(width, height, usage);

    public GpuRenderPipeline CreateRenderPipeline(GpuRenderPipelineDescriptor d) => new GpuRenderPipeline(d);
    public GpuComputePipeline CreateComputePipeline(GpuComputeKernel kernel) => new GpuComputePipeline(kernel);
    public GpuCommandEncoder CreateCommandEncoder(string label = "") => new GpuCommandEncoder(this, label);

    internal Mesh3D MeshFor(GpuBuffer vb, GpuBuffer? ib, ref GpuStats st)
    {
        if (_meshes.TryGetValue((vb, ib), out var m) && m.vv == vb.Version && m.iv == (ib?.Version ?? 0))
            return m.mesh;
        m.mesh?.Dispose();
        int[] idx;
        if (ib != null) idx = ib.Ints!;
        else
        {
            idx = new int[vb.Length / 8 / 3 * 3];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
        }
        var verts = vb.Floats!;
        if (verts.Length % 8 != 0) throw new InvalidOperationException("vertex buffer '" + vb.Label + "': 8 floats per vertex");
        var mesh = new Mesh3D(verts, idx);
        _meshes[(vb, ib)] = (mesh, vb.Version, ib?.Version ?? 0);
        st.Uploads++;
        return mesh;
    }

    /// <summary>A COMPUTE_OP buffer holding `src` laid out as rows_p x cols_p
    /// (zero padding), refreshed when the buffer changed.</summary>
    internal long ComputeCopy(GpuBuffer src, int rows, int cols, int rowsP, int colsP, ref GpuStats st)
    {
        var key = (src, rowsP, colsP);
        if (_compute.TryGetValue(key, out var c) && c.version == src.Version) return c.handle;
        if (c.handle > 0) GpuNative.GpuComputeFree(c.handle);
        long h = GpuNative.GpuComputeAlloc(rowsP * colsP * 4);
        if (h < 0) throw new InvalidOperationException("Buitenzorg.GPU: compute memory refused");
        var s = src.Floats!;
        if (cols == colsP && rows * cols <= s.Length)
        {
            if (GpuNative.GpuComputeWrite(h, s, 0, rows * cols, 0) != 0) throw new InvalidOperationException("Buitenzorg.GPU: upload failed");
        }
        else
        {
            var row = new float[colsP];
            for (int r = 0; r < rows; r++)
            {
                Array.Clear(row);
                Array.Copy(s, r * cols, row, 0, cols);
                if (GpuNative.GpuComputeWrite(h, row, 0, colsP, r * colsP * 4) != 0) throw new InvalidOperationException("Buitenzorg.GPU: upload failed");
            }
        }
        _compute[key] = (h, src.Version);
        st.Uploads++;
        return h;
    }

    internal long ScratchBuffer(int bytes)
    {
        long h = GpuNative.GpuComputeAlloc(bytes);
        if (h < 0) throw new InvalidOperationException("Buitenzorg.GPU: compute memory refused");
        Scratch.Add(h);
        return h;
    }

    internal void Forget(GpuBuffer b)
    {
        var drop = new List<(GpuBuffer, GpuBuffer?)>();
        foreach (var k in _meshes.Keys) if (k.Item1 == b || k.Item2 == b) drop.Add(k);
        foreach (var k in drop) { _meshes[k].mesh.Dispose(); _meshes.Remove(k); }
        var cdrop = new List<(GpuBuffer, int, int)>();
        foreach (var k in _compute.Keys) if (k.Item1 == b) cdrop.Add(k);
        foreach (var k in cdrop) { GpuNative.GpuComputeFree(_compute[k].handle); _compute.Remove(k); }
    }

    public void Dispose()
    {
        foreach (var m in _meshes.Values) m.mesh.Dispose();
        _meshes.Clear();
        foreach (var c in _compute.Values) GpuNative.GpuComputeFree(c.handle);
        _compute.Clear();
        foreach (var h in Scratch) GpuNative.GpuComputeFree(h);
        Scratch.Clear();
    }
}

public sealed class GpuQueue
{
    readonly GpuDevice _device;
    public GpuStats LastSubmit;
    internal GpuQueue(GpuDevice d) { _device = d; }

    /// <summary>Copy data into a buffer, starting at element `offset`.</summary>
    public void WriteBuffer(GpuBuffer b, int offset, float[] data)
    {
        if (b.Floats == null) throw new InvalidOperationException("an index buffer: write ints");
        if (offset < 0 || offset + data.Length > b.Floats.Length) throw new ArgumentOutOfRangeException(nameof(offset));
        Array.Copy(data, 0, b.Floats, offset, data.Length);
        b.Version++;
    }

    public void WriteBuffer(GpuBuffer b, int offset, int[] data)
    {
        if (b.Ints == null) throw new InvalidOperationException("a float buffer: write floats");
        if (offset < 0 || offset + data.Length > b.Ints.Length) throw new ArgumentOutOfRangeException(nameof(offset));
        Array.Copy(data, 0, b.Ints, offset, data.Length);
        b.Version++;
    }

    /// <summary>Texels of a sampled texture (0xAARRGGBB).</summary>
    public void WriteTexture(GpuTexture t, int[] pixels)
    {
        if (t.Pixels == null) throw new InvalidOperationException("texture was not created with TextureBinding");
        if (pixels.Length < t.Pixels.Length) throw new ArgumentException("w*h pixels");
        Array.Copy(pixels, t.Pixels, t.Pixels.Length);
        t.Dirty = true;
    }

    /// <summary>Run command buffers in order. The work is complete when this returns.</summary>
    public GpuStats Submit(params GpuCommandBuffer[] buffers)
    {
        _acc = default;
        foreach (var cb in buffers)
        {
            if (cb.Submitted) throw new InvalidOperationException("command buffer '" + cb.Label + "' was already submitted");
            cb.Submitted = true;
            foreach (var c in cb.Commands) c();
        }
        var st = _acc;
        LastSubmit = st;
        foreach (var h in _device.Scratch) GpuNative.GpuComputeFree(h);
        _device.Scratch.Clear();
        return st;
    }

    internal GpuStats _acc;
}

/// <summary>Records passes and copies into a command buffer.</summary>
public sealed class GpuCommandEncoder
{
    readonly GpuDevice _device;
    readonly List<Action> _cmds = new();
    readonly string _label;
    bool _open, _finished;

    internal GpuCommandEncoder(GpuDevice d, string label) { _device = d; _label = label; }

    internal GpuDevice Device => _device;
    internal void Add(Action a) => _cmds.Add(a);
    internal void Close() => _open = false;

    void Check()
    {
        if (_finished) throw new InvalidOperationException("encoder already finished");
        if (_open) throw new InvalidOperationException("a pass is still open: End() it first");
    }

    public GpuRenderPassEncoder BeginRenderPass(GpuRenderPassDescriptor d)
    {
        Check();
        if (d.ColorAttachment?.Target == null) throw new ArgumentException("the color attachment needs RenderAttachment usage");
        _open = true;
        var target = d.ColorAttachment.Target;
        if (d.LoadOp == GpuLoadOp.Clear)
        {
            int color = d.ClearColor; bool depth = d.ClearDepth;
            Add(() => target.Clear(color, depth));
        }
        else if (d.ClearDepth)
        {
            // keep the colour, reset only the depth: read the picture back and redraw it is costly,
            // so Load + ClearDepth is refused rather than faked
            throw new NotSupportedException("LoadOp.Load with ClearDepth: depth-only clears are not supported");
        }
        return new GpuRenderPassEncoder(this, target);
    }

    public GpuComputePassEncoder BeginComputePass()
    {
        Check();
        _open = true;
        return new GpuComputePassEncoder(this);
    }

    /// <summary>Copy `count` elements between buffers of the same kind.</summary>
    public void CopyBufferToBuffer(GpuBuffer src, int srcOffset, GpuBuffer dst, int dstOffset, int count)
    {
        Check();
        if ((src.Usage & GpuBufferUsage.CopySrc) == 0) throw new InvalidOperationException("source lacks CopySrc");
        if ((dst.Usage & GpuBufferUsage.CopyDst) == 0) throw new InvalidOperationException("destination lacks CopyDst");
        if ((src.Floats == null) != (dst.Floats == null)) throw new InvalidOperationException("float and index buffers do not mix");
        if (srcOffset < 0 || dstOffset < 0 || srcOffset + count > src.Length || dstOffset + count > dst.Length) throw new ArgumentOutOfRangeException(nameof(count));
        var q = _device.Queue;
        Add(() =>
        {
            if (src.Floats != null) Array.Copy(src.Floats, srcOffset, dst.Floats!, dstOffset, count);
            else Array.Copy(src.Ints!, srcOffset, dst.Ints!, dstOffset, count);
            dst.Version++;
            q._acc.Copies++;
        });
    }

    public GpuCommandBuffer Finish()
    {
        Check();
        _finished = true;
        return new GpuCommandBuffer(_cmds, _label);
    }
}

public sealed class GpuRenderPassEncoder
{
    readonly GpuCommandEncoder _enc;
    readonly Device3D _target;
    GpuRenderPipeline? _pipe;
    GpuBuffer? _vb, _ib;
    GpuBindGroup? _bind;
    bool _ended;

    internal GpuRenderPassEncoder(GpuCommandEncoder e, Device3D target) { _enc = e; _target = target; }

    public void SetPipeline(GpuRenderPipeline p) => _pipe = p;

    public void SetVertexBuffer(GpuBuffer b)
    {
        if ((b.Usage & GpuBufferUsage.Vertex) == 0) throw new ArgumentException("buffer lacks Vertex usage");
        _vb = b;
    }

    public void SetIndexBuffer(GpuBuffer b)
    {
        if ((b.Usage & GpuBufferUsage.Index) == 0) throw new ArgumentException("buffer lacks Index usage");
        _ib = b;
    }

    /// <summary>The values the following draws use (captured now, as WebGPU does at draw time).</summary>
    public void SetBindGroup(GpuBindGroup g) => _bind = g;

    /// <summary>Draw the triangles of the index buffer (or the vertex buffer in order without one).</summary>
    public void Draw()
    {
        if (_ended) throw new InvalidOperationException("pass ended");
        if (_pipe == null || _vb == null) throw new InvalidOperationException("SetPipeline and SetVertexBuffer first");
        var pipe = _pipe; var vb = _vb; var ib = _ib; var b = _bind ?? new GpuBindGroup();
        // capture the bind group's values as they are now
        var model = b.Model; var vp = b.ViewProjection; int color = b.Color; float opacity = b.Opacity;
        var tex = b.Texture; var light = b.Lighting;
        var dev = _enc.Device; var target = _target;
        _enc.Add(() =>
        {
            ref var st = ref dev.Queue._acc;
            var mesh = dev.MeshFor(vb, ib, ref st);
            if (light != null) target.SetLighting(light);
            var d = pipe.Descriptor;
            var s = target.Draw(mesh, tex?.ForSampling(), model, vp, pipe.Flags, color, opacity, d.Shininess, d.Specular);
            st.Draws++;
            st.Triangles += s.Triangles;
            st.Pixels += s.Pixels;
        });
    }

    public void End()
    {
        _ended = true;
        _enc.Close();
    }
}

public sealed class GpuComputePassEncoder
{
    readonly GpuCommandEncoder _enc;
    GpuComputePipeline? _pipe;
    GpuComputeBindGroup? _bind;
    bool _ended;

    internal GpuComputePassEncoder(GpuCommandEncoder e) { _enc = e; }

    public void SetPipeline(GpuComputePipeline p) => _pipe = p;
    public void SetBindGroup(GpuComputeBindGroup g) => _bind = g;

    static void Need(GpuBuffer? b, int n, string what)
    {
        if (b == null) throw new InvalidOperationException("binding " + what + " is missing");
        if (b.Floats == null) throw new InvalidOperationException("binding " + what + " must be a float buffer");
        if ((b.Usage & GpuBufferUsage.Storage) == 0) throw new InvalidOperationException("binding " + what + " lacks Storage usage");
        if (b.Length < n) throw new InvalidOperationException("binding " + what + " holds " + b.Length + " elements, needs " + n);
    }

    /// <summary>Run the pipeline's kernel over the whole bound data.</summary>
    public void Dispatch()
    {
        if (_ended) throw new InvalidOperationException("pass ended");
        if (_pipe == null || _bind == null) throw new InvalidOperationException("SetPipeline and SetBindGroup first");
        var k = _pipe.Kernel;
        var g = _bind;
        var a = g.A; var bb = g.B; var o = g.Output;
        int rows = g.Rows, cols = g.Cols, inner = g.Inner; float alpha = g.Alpha;
        switch (k)
        {
            case GpuComputeKernel.MatVec:
                if (rows <= 0 || cols <= 0) throw new InvalidOperationException("MatVec needs Rows and Cols");
                Need(a, rows * cols, "A (matrix)"); Need(bb, cols, "B (vector)"); Need(o, rows, "Output");
                break;
            case GpuComputeKernel.MatMul:
                if (rows <= 0 || cols <= 0 || inner <= 0) throw new InvalidOperationException("MatMul needs Rows, Inner and Cols");
                Need(a, rows * inner, "A"); Need(bb, inner * cols, "B"); Need(o, rows * cols, "Output");
                break;
            default:
                Need(a, 1, "A (x)"); Need(o, a!.Length, "Output (y)");
                break;
        }
        var dev = _enc.Device;
        _enc.Add(() =>
        {
            ref var st = ref dev.Queue._acc;
            st.Dispatches++;
            switch (k)
            {
                case GpuComputeKernel.MatVec:
                    if (dev.ComputeOnDevice) { st.ComputeMicros += DeviceMatVec(dev, a!, bb!.Floats!, 0, o!.Floats!, 0, rows, cols, ref st); st.DeviceDispatches++; }
                    else CpuMatVec(a!.Floats!, bb!.Floats!, o!.Floats!, rows, cols);
                    o!.Version++;
                    break;
                case GpuComputeKernel.MatMul:
                    // C = A B: one matrix x vector per column of B, A uploaded once
                    var col = new float[inner];
                    var res = new float[rows];
                    var bf = bb!.Floats!; var cf = o!.Floats!;
                    bool onDev = dev.ComputeOnDevice;
                    for (int c = 0; c < cols; c++)
                    {
                        for (int i = 0; i < inner; i++) col[i] = bf[i * cols + c];
                        if (onDev) st.ComputeMicros += DeviceMatVec(dev, a!, col, 0, res, 0, rows, inner, ref st);
                        else CpuMatVec(a!.Floats!, col, res, rows, inner);
                        for (int r = 0; r < rows; r++) cf[r * cols + c] = res[r];
                    }
                    if (onDev) st.DeviceDispatches++;
                    o.Version++;
                    break;
                case GpuComputeKernel.Saxpy:
                {
                    var x = a!.Floats!; var y = o!.Floats!;
                    for (int i = 0; i < x.Length; i++) y[i] = alpha * x[i] + y[i];
                    o.Version++;
                    break;
                }
                case GpuComputeKernel.Scale:
                {
                    var x = a!.Floats!; var y = o!.Floats!;
                    for (int i = 0; i < x.Length; i++) y[i] = alpha * x[i];
                    o.Version++;
                    break;
                }
            }
        });
    }

    internal static void CpuMatVec(float[] w, float[] x, float[] y, int rows, int cols)
    {
        for (int r = 0; r < rows; r++)
        {
            float s = 0;
            int o = r * cols;
            for (int c = 0; c < cols; c++) s += w[o + c] * x[c];
            y[r] = s;
        }
    }

    static long DeviceMatVec(GpuDevice dev, GpuBuffer w, float[] x, int xs, float[] y, int ys, int rows, int cols, ref GpuStats st)
    {
        int ra = GpuNative.RowAlign, ca = GpuNative.ColAlign;
        int rp = (rows + ra - 1) / ra * ra, cp = (cols + ca - 1) / ca * ca;
        long hw = dev.ComputeCopy(w, rows, cols, rp, cp, ref st);
        long hx = dev.ScratchBuffer(cp * 4), hy = dev.ScratchBuffer(rp * 4);
        float[] xp = x;
        if (cp != cols || xs != 0)
        {
            xp = new float[cp];
            Array.Copy(x, xs, xp, 0, cols);
        }
        if (GpuNative.GpuComputeWrite(hx, xp, 0, cp, 0) != 0) throw new InvalidOperationException("Buitenzorg.GPU: upload failed");
        long us = GpuNative.GpuComputeGemv(hw, hx, hy, rp, cp);
        if (us < 0) throw new InvalidOperationException("Buitenzorg.GPU: the compute backend refused the dispatch");
        if (GpuNative.GpuComputeRead(hy, y, ys, rows, 0) != 0) throw new InvalidOperationException("Buitenzorg.GPU: read-back failed");
        GpuNative.GpuComputeFree(hx); GpuNative.GpuComputeFree(hy);
        dev.Scratch.Remove(hx); dev.Scratch.Remove(hy);
        return us;
    }

    public void End()
    {
        _ended = true;
        _enc.Close();
    }
}
