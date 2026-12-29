// Buitenzorg.Three -- a scene graph in the style of ThreeNet / three.js on top
// of Buitenzorg.Graphics3D (/disk/BZTHREE.DLL): Scene, Node (position, Euler
// rotation, scale, children, LookAt), Geometry (box, plane, sphere, cylinder,
// cone, torus, OBJ), Material (Basic / Lambert / Phong, color map, opacity,
// wireframe), Light (directional, point, ambient), Camera (perspective,
// orthographic) and a Renderer that draws a scene through the kernel's
// rasterizer.
//
// Names follow ThreeNet (C:\experiment\VibeCoding\Vibe_Graphics\ThreeNet) so
// code reads the same: scene.AddMesh(geometry, material), scene.AddLight(...),
// scene.AddCamera(Camera.Perspective(...), position), node.LookAt(target),
// renderer.Render(scene). Angles are radians, colors 0xRRGGBB, the world is
// right-handed with +Y up, and cameras and lights face -Z.

using System;
using System.Collections.Generic;
using Buitenzorg.Graphics3D;

namespace Buitenzorg.Three;

public enum Shading { Basic, Lambert, Phong, Pbr, Toon }

/// <summary>How fragment alpha is resolved (ThreeNet AlphaMode).</summary>
public enum AlphaMode { Opaque = 0, Mask = 1, Blend = 2, Additive = 3 }

/// <summary>Face culling mode (ThreeNet CullMode).</summary>
public enum CullMode { None = 0, Back = 1, Front = 2 }

/// <summary>Tone mapping curve applied in kernel post-processing (ThreeNet ToneMapping).</summary>
public enum ToneMapping { None = 0, Reinhard = 1, Aces = 2, Filmic = 3 }

/// <summary>Background sky mode (ThreeNet SkyMode).</summary>
public enum SkyMode { Solid = 0, Procedural = 1 }

/// <summary>Procedural atmospheric sky settings (zenith, horizon, ground, sun).</summary>
public struct SkyOptions
{
    public int ZenithColor;
    public int HorizonColor;
    public int GroundColor;
    public int SunColor;
    /// <summary>Angular radius control of the sun disc (typical 0.008..0.03).</summary>
    public float SunSize;
    /// <summary>Direction *towards* the sun (if zero, taken from the scene's first directional light).</summary>
    public Vector3 SunDirection;

    public static SkyOptions Default => new SkyOptions
    {
        ZenithColor = 0x16384C,
        HorizonColor = 0x6AA398,
        GroundColor = 0x14261E,
        SunColor = 0xFFE6A8,
        SunSize = 0.015f,
        SunDirection = Vector3.Zero,
    };

    /// <summary>Warm golden-hour Bogor botanical garden sunset sky.</summary>
    public static SkyOptions Sunset => new SkyOptions
    {
        ZenithColor = 0x1E2D4C,
        HorizonColor = 0xD98B5F,
        GroundColor = 0x1C231D,
        SunColor = 0xFFD984,
        SunSize = 0.022f,
        SunDirection = Vector3.Zero,
    };
}

/// <summary>Renderer quality, shadow, reflection, sky, and post-processing settings (ThreeNet 0.15–0.16 RendererOptions).</summary>
public struct RendererOptions
{
    public bool FrustumCulling;
    public bool Shadows;
    public int ShadowMapSize;
    public float ShadowDistance;
    /// <summary>PCF radius: 0 = hard 1-tap, 1 = 3x3 soft PCF.</summary>
    public int ShadowSoftness;
    /// <summary>Depth bias in 1e-4 units to prevent shadow acne (default 28).</summary>
    public int ShadowBias;
    public bool PlanarReflections;
    public SkyMode SkyMode;
    public SkyOptions Sky;

    // Kernel Post-Processing stack
    public bool Ssao;
    public float SsaoRadius;
    public float SsaoIntensity;
    public bool Bloom;
    public float BloomThreshold;
    public float BloomIntensity;
    public ToneMapping ToneMapping;
    public float Exposure;
    public bool Fxaa;
    public float Vignette;
    public float VignetteSoftness;
    public float Saturation;
    public float Contrast;
    public float ChromaticAberration;

    public static RendererOptions Default => new RendererOptions
    {
        FrustumCulling = true,
        Shadows = false,
        ShadowMapSize = 256,
        ShadowDistance = 14f,
        ShadowSoftness = 1,
        ShadowBias = 28,
        PlanarReflections = true,
        SkyMode = SkyMode.Solid,
        Sky = SkyOptions.Default,
        Ssao = false,
        SsaoRadius = 4f,
        SsaoIntensity = 0.55f,
        Bloom = false,
        BloomThreshold = 0.78f,
        BloomIntensity = 0.35f,
        ToneMapping = ToneMapping.None,
        Exposure = 1f,
        Fxaa = false,
        Vignette = 0f,
        VignetteSoftness = 0.5f,
        Saturation = 1f,
        Contrast = 1f,
        ChromaticAberration = 0f,
    };

    /// <summary>Lightweight preset for fast frame rates (no planar reflection, no SSAO/bloom, basic PCF).</summary>
    public static RendererOptions Mobile => Default;

    /// <summary>Balanced game preset: PCF soft shadows, planar reflections, procedural sky, bloom, ACES tone mapping, FXAA.</summary>
    public static RendererOptions High => new RendererOptions
    {
        FrustumCulling = true,
        Shadows = true,
        ShadowMapSize = 256,
        ShadowDistance = 14f,
        ShadowSoftness = 1,
        ShadowBias = 30,
        PlanarReflections = true,
        SkyMode = SkyMode.Procedural,
        Sky = SkyOptions.Default,
        Ssao = false,
        SsaoRadius = 4f,
        SsaoIntensity = 0.55f,
        Bloom = true,
        BloomThreshold = 0.78f,
        BloomIntensity = 0.32f,
        ToneMapping = ToneMapping.Aces,
        Exposure = 1.08f,
        Fxaa = true,
        Vignette = 0.22f,
        VignetteSoftness = 0.5f,
        Saturation = 1.06f,
        Contrast = 1.04f,
        ChromaticAberration = 0f,
    };

    /// <summary>Maximum fidelity preset: 384px PCF shadows, planar reflections, SSAO, bloom, ACES, FXAA, subtle lens vignette.</summary>
    public static RendererOptions Ultra => new RendererOptions
    {
        FrustumCulling = true,
        Shadows = true,
        ShadowMapSize = 384,
        ShadowDistance = 16f,
        ShadowSoftness = 1,
        ShadowBias = 26,
        PlanarReflections = true,
        SkyMode = SkyMode.Procedural,
        Sky = SkyOptions.Default,
        Ssao = true,
        SsaoRadius = 4f,
        SsaoIntensity = 0.65f,
        Bloom = true,
        BloomThreshold = 0.72f,
        BloomIntensity = 0.42f,
        ToneMapping = ToneMapping.Aces,
        Exposure = 1.12f,
        Fxaa = true,
        Vignette = 0.28f,
        VignetteSoftness = 0.5f,
        Saturation = 1.10f,
        Contrast = 1.06f,
        ChromaticAberration = 0.25f,
    };
}

/// <summary>An image for Material.Map (0xAARRGGBB pixels; alpha 0 = cut out).</summary>
public sealed class Texture : IDisposable
{
    public int Width { get; }
    public int Height { get; }
    public int[] Pixels { get; }
    Texture3D? _gpu;

    public Texture(int width, int height, int[] pixels)
    {
        Width = width; Height = height; Pixels = pixels;
    }

    /// <summary>A checkerboard of `cells` x `cells` squares.</summary>
    public static Texture Checker(int size, int colorA, int colorB, int cells = 8)
    {
        var p = new int[size * size];
        int cell = Math.Max(1, size / cells);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                p[y * size + x] = unchecked((int)0xFF000000) | ((((x / cell) + (y / cell)) & 1) == 0 ? colorA : colorB);
        return new Texture(size, size, p);
    }

    /// <summary>Fine grid lines over a fill (for floors).</summary>
    public static Texture Grid(int size, int fill, int line, int cells = 8)
    {
        var p = new int[size * size];
        int cell = Math.Max(2, size / cells);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                p[y * size + x] = unchecked((int)0xFF000000) | (x % cell == 0 || y % cell == 0 ? line : fill);
        return new Texture(size, size, p);
    }

    /// <summary>Decode an uncompressed 24- or 32-bit BMP (null otherwise).</summary>
    public static Texture? FromBmp(byte[] b)
    {
        if (b.Length < 54 || b[0] != (byte)'B' || b[1] != (byte)'M') return null;
        int I32(int o) => b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
        int offset = I32(10), w = I32(18), h = I32(22), bpp = b[28] | (b[29] << 8);
        if (w <= 0 || w > 1024 || h == 0 || (bpp != 24 && bpp != 32)) return null;
        bool topDown = h < 0;
        if (topDown) h = -h;
        if (h > 1024) return null;
        int bytes = bpp / 8, stride = (w * bytes + 3) & ~3;
        if (offset + stride * (h - 1) + w * bytes > b.Length) return null;
        var p = new int[w * h];
        for (int y = 0; y < h; y++)
        {
            int row = offset + (topDown ? y : h - 1 - y) * stride;
            for (int x = 0; x < w; x++)
            {
                int s = row + x * bytes;
                p[y * w + x] = unchecked((int)0xFF000000) | (b[s + 2] << 16) | (b[s + 1] << 8) | b[s];
            }
        }
        return new Texture(w, h, p);
    }

    /// <summary>The kernel-side copy, made on first use.</summary>
    public Texture3D Gpu() => _gpu ??= new Texture3D(Width, Height, Pixels);

    public void Dispose() { _gpu?.Dispose(); _gpu = null; }
}

/// <summary>Vertices (8 floats each: position, normal, uv) and triangles.</summary>
public sealed class Geometry : IDisposable
{
    public float[] Vertices { get; private set; }
    public int[] Indices { get; private set; }
    /// <summary>Per-vertex colors (0xRRGGBB), or null for white.</summary>
    public int[]? Colors { get; private set; }
    public int VertexCount => Vertices.Length / 8;
    public int TriangleCount => Indices.Length / 3;
    /// <summary>Radius of a sphere around the origin that holds every vertex.</summary>
    public float BoundingRadius { get; private set; }
    Mesh3D? _gpu;

    public Geometry(float[] vertices, int[] indices, int[]? colors = null)
    {
        Vertices = vertices; Indices = indices; Colors = colors;
        Measure();
    }

    void Measure()
    {
        float r2 = 0;
        for (int i = 0; i + 2 < Vertices.Length; i += 8)
        {
            float d = Vertices[i] * Vertices[i] + Vertices[i + 1] * Vertices[i + 1] + Vertices[i + 2] * Vertices[i + 2];
            if (d > r2) r2 = d;
        }
        BoundingRadius = MathF.Sqrt(r2);
    }

    /// <summary>Replace the data (the kernel copy is remade on the next draw).</summary>
    public void Update(float[] vertices, int[] indices, int[]? colors = null)
    {
        Vertices = vertices; Indices = indices; Colors = colors;
        Measure();
        _gpu?.Dispose(); _gpu = null;
    }

    /// <summary>Give every vertex one color (multiplied with the material color).</summary>
    public Geometry WithColor(int color)
    {
        var c = new int[VertexCount];
        for (int i = 0; i < c.Length; i++) c[i] = unchecked((int)0xFF000000) | color;
        Update(Vertices, Indices, c);
        return this;
    }

    public Mesh3D Gpu()
    {
        if (_gpu == null)
        {
            int[]? argb = null;
            if (Colors != null)
            {
                argb = new int[Colors.Length];
                for (int i = 0; i < argb.Length; i++) argb[i] = unchecked((int)0xFF000000) | Colors[i];
            }
            _gpu = new Mesh3D(Vertices, Indices, argb);
        }
        return _gpu;
    }

    public void Dispose() { _gpu?.Dispose(); _gpu = null; }

    /// <summary>Smooth normals: each vertex gets the average of its triangles' normals.</summary>
    public void ComputeNormals()
    {
        int n = VertexCount;
        var acc = new float[n * 3];
        for (int t = 0; t + 2 < Indices.Length; t += 3)
        {
            int a = Indices[t], b = Indices[t + 1], c = Indices[t + 2];
            var pa = P(a); var pb = P(b); var pc = P(c);
            var fn = Vector3.Cross(pb - pa, pc - pa);
            foreach (int k in new[] { a, b, c }) { acc[k * 3] += fn.X; acc[k * 3 + 1] += fn.Y; acc[k * 3 + 2] += fn.Z; }
        }
        for (int i = 0; i < n; i++)
        {
            var v = Vector3.Normalize(new Vector3(acc[i * 3], acc[i * 3 + 1], acc[i * 3 + 2]));
            Vertices[i * 8 + 3] = v.X; Vertices[i * 8 + 4] = v.Y; Vertices[i * 8 + 5] = v.Z;
        }
        _gpu?.Dispose(); _gpu = null;
    }

    Vector3 P(int i) => new Vector3(Vertices[i * 8], Vertices[i * 8 + 1], Vertices[i * 8 + 2]);

    // ---- builders ----------------------------------------------------------

    sealed class Builder
    {
        readonly List<float> _v = new List<float>();
        readonly List<int> _i = new List<int>();
        public int Count => _v.Count / 8;
        public int Add(float x, float y, float z, float nx, float ny, float nz, float u, float v)
        {
            _v.Add(x); _v.Add(y); _v.Add(z); _v.Add(nx); _v.Add(ny); _v.Add(nz); _v.Add(u); _v.Add(v);
            return Count - 1;
        }
        public void Tri(int a, int b, int c) { _i.Add(a); _i.Add(b); _i.Add(c); }
        public Geometry Build() => new Geometry(_v.ToArray(), _i.ToArray());
    }

    /// <summary>A box centred on the origin.</summary>
    public static Geometry Box(float width = 1, float height = 1, float depth = 1)
    {
        float x = width / 2, y = height / 2, z = depth / 2;
        var b = new Builder();
        void Face(Vector3 n, Vector3 u, Vector3 v, float hu, float hv, float d)
        {
            // corners: centre n*d -/+ u*hu -/+ v*hv, counter-clockwise seen from outside
            var c = n * d;
            int s = b.Count;
            var p0 = c - u * hu - v * hv; var p1 = c + u * hu - v * hv; var p2 = c + u * hu + v * hv; var p3 = c - u * hu + v * hv;
            b.Add(p0.X, p0.Y, p0.Z, n.X, n.Y, n.Z, 0, 1);
            b.Add(p1.X, p1.Y, p1.Z, n.X, n.Y, n.Z, 1, 1);
            b.Add(p2.X, p2.Y, p2.Z, n.X, n.Y, n.Z, 1, 0);
            b.Add(p3.X, p3.Y, p3.Z, n.X, n.Y, n.Z, 0, 0);
            b.Tri(s, s + 1, s + 2); b.Tri(s, s + 2, s + 3);
        }
        Face(Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, x, y, z);
        Face(-Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY, x, y, z);
        Face(Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, z, y, x);
        Face(-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, z, y, x);
        Face(Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ, x, z, y);
        Face(-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, x, z, y);
        return b.Build();
    }

    /// <summary>A flat rectangle in the XY plane facing +Z (rotate it -90 degrees about X
    /// for a floor); the texture repeats `repeat` times across it.</summary>
    public static Geometry Plane(float width = 1, float height = 1, int segments = 1, float repeat = 1)
    {
        var b = new Builder();
        int n = Math.Max(1, segments);
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n, v = (float)j / n;
                b.Add((u - 0.5f) * width, (0.5f - v) * height, 0, 0, 0, 1, u * repeat, v * repeat);
            }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, c = a + n + 1;
                b.Tri(c, c + 1, a + 1); b.Tri(c, a + 1, a);
            }
        return b.Build();
    }

    /// <summary>A UV sphere.</summary>
    public static Geometry Sphere(float radius = 0.5f, int widthSegments = 24, int heightSegments = 16)
    {
        int ws = Math.Max(3, widthSegments), hs = Math.Max(2, heightSegments);
        var b = new Builder();
        for (int y = 0; y <= hs; y++)
        {
            float v = (float)y / hs;
            double th = v * Math.PI;
            for (int x = 0; x <= ws; x++)
            {
                float u = (float)x / ws;
                double ph = u * 2 * Math.PI;
                float nx = (float)(-Math.Cos(ph) * Math.Sin(th)), ny = (float)Math.Cos(th), nz = (float)(Math.Sin(ph) * Math.Sin(th));
                b.Add(nx * radius, ny * radius, nz * radius, nx, ny, nz, u, v);
            }
        }
        for (int y = 0; y < hs; y++)
            for (int x = 0; x < ws; x++)
            {
                int a = y * (ws + 1) + x + 1, bb = y * (ws + 1) + x, c = (y + 1) * (ws + 1) + x, d = (y + 1) * (ws + 1) + x + 1;
                if (y != 0) b.Tri(a, bb, d);
                if (y != hs - 1) b.Tri(bb, c, d);
            }
        return b.Build();
    }

    /// <summary>A cylinder along Y (radiusTop 0 makes a cone).</summary>
    public static Geometry Cylinder(float radiusTop = 0.5f, float radiusBottom = 0.5f, float height = 1, int segments = 24, bool capped = true)
    {
        int n = Math.Max(3, segments);
        var b = new Builder();
        float h2 = height / 2, slope = (radiusBottom - radiusTop) / height;
        for (int i = 0; i <= n; i++)
        {
            double a = (double)i / n * 2 * Math.PI;
            float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
            var nrm = Vector3.Normalize(new Vector3(s, slope, c));
            b.Add(radiusTop * s, h2, radiusTop * c, nrm.X, nrm.Y, nrm.Z, (float)i / n, 0);
            b.Add(radiusBottom * s, -h2, radiusBottom * c, nrm.X, nrm.Y, nrm.Z, (float)i / n, 1);
        }
        for (int i = 0; i < n; i++)
        {
            int top = i * 2, bot = top + 1, top2 = top + 2, bot2 = top + 3;
            b.Tri(top, bot, top2); b.Tri(bot, bot2, top2);
        }
        if (capped)
        {
            void Cap(float y, float r, float ny)
            {
                if (r <= 0) return;
                int centre = b.Add(0, y, 0, 0, ny, 0, 0.5f, 0.5f);
                int first = b.Count;
                for (int i = 0; i <= n; i++)
                {
                    double a = (double)i / n * 2 * Math.PI;
                    float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
                    b.Add(r * s, y, r * c, 0, ny, 0, 0.5f + 0.5f * s, 0.5f - 0.5f * c);
                }
                for (int i = 0; i < n; i++)
                    if (ny > 0) b.Tri(centre, first + i, first + i + 1);
                    else b.Tri(centre, first + i + 1, first + i);
            }
            Cap(h2, radiusTop, 1);
            Cap(-h2, radiusBottom, -1);
        }
        return b.Build();
    }

    public static Geometry Cone(float radius = 0.5f, float height = 1, int segments = 24) => Cylinder(0, radius, height, segments);

    /// <summary>A torus around the Z axis (rotate it to lay it flat).</summary>
    public static Geometry Torus(float radius = 0.5f, float tube = 0.2f, int radialSegments = 12, int tubularSegments = 32)
    {
        int rs = Math.Max(3, radialSegments), ts = Math.Max(3, tubularSegments);
        var b = new Builder();
        for (int j = 0; j <= rs; j++)
            for (int i = 0; i <= ts; i++)
            {
                double u = (double)i / ts * 2 * Math.PI, v = (double)j / rs * 2 * Math.PI;
                float cx = (float)(radius * Math.Cos(u)), cy = (float)(radius * Math.Sin(u));
                float x = (float)((radius + tube * Math.Cos(v)) * Math.Cos(u));
                float y = (float)((radius + tube * Math.Cos(v)) * Math.Sin(u));
                float z = (float)(tube * Math.Sin(v));
                var nrm = Vector3.Normalize(new Vector3(x - cx, y - cy, z));
                b.Add(x, y, z, nrm.X, nrm.Y, nrm.Z, (float)i / ts, (float)j / rs);
            }
        for (int j = 1; j <= rs; j++)
            for (int i = 1; i <= ts; i++)
            {
                int a = (ts + 1) * j + i - 1, bb = (ts + 1) * (j - 1) + i - 1, c = (ts + 1) * (j - 1) + i, d = (ts + 1) * j + i;
                b.Tri(a, bb, d); b.Tri(bb, c, d);
            }
        return b.Build();
    }

    /// <summary>A Wavefront OBJ model (v / vt / vn / f, polygons as fans, negative
    /// indices). Without normals in the file they are computed.</summary>
    public static Geometry FromObj(string text)
    {
        var pos = new List<Vector3>();
        var uv = new List<float>();
        var nrm = new List<Vector3>();
        var b = new Builder();
        var seen = new Dictionary<long, int>();
        bool hasNormals = false;
        var face = new List<int>();
        int i = 0, len = text.Length;
        var tok = new List<string>();
        while (i < len)
        {
            // one line into tokens
            tok.Clear();
            while (i < len && text[i] != '\n')
            {
                while (i < len && (text[i] == ' ' || text[i] == '\t' || text[i] == '\r')) i++;
                int s = i;
                while (i < len && text[i] != ' ' && text[i] != '\t' && text[i] != '\r' && text[i] != '\n') i++;
                if (i > s) tok.Add(text.Substring(s, i - s));
            }
            i++;
            if (tok.Count == 0) continue;
            string k = tok[0];
            if (k == "v" && tok.Count >= 4) pos.Add(new Vector3(Num(tok[1]), Num(tok[2]), Num(tok[3])));
            else if (k == "vt" && tok.Count >= 3) { uv.Add(Num(tok[1])); uv.Add(1 - Num(tok[2])); }
            else if (k == "vn" && tok.Count >= 4) nrm.Add(new Vector3(Num(tok[1]), Num(tok[2]), Num(tok[3])));
            else if (k == "f" && tok.Count >= 4)
            {
                face.Clear();
                for (int t = 1; t < tok.Count; t++)
                {
                    string f = tok[t];
                    int s1 = f.IndexOf('/');
                    int vi = Idx(s1 < 0 ? f : f.Substring(0, s1), pos.Count), ti = -1, ni = -1;
                    if (s1 >= 0)
                    {
                        int s2 = f.IndexOf('/', s1 + 1);
                        string tPart = s2 < 0 ? f.Substring(s1 + 1) : f.Substring(s1 + 1, s2 - s1 - 1);
                        if (tPart.Length > 0) ti = Idx(tPart, uv.Count / 2);
                        if (s2 >= 0 && s2 + 1 < f.Length) ni = Idx(f.Substring(s2 + 1), nrm.Count);
                    }
                    if (vi < 0) { face.Clear(); break; }
                    long key = ((long)vi << 40) | ((long)(ti + 1) << 20) | (long)(ni + 1);
                    if (!seen.TryGetValue(key, out int id))
                    {
                        var p = pos[vi];
                        var n = ni >= 0 ? nrm[ni] : Vector3.Zero;
                        if (ni >= 0) hasNormals = true;
                        id = b.Add(p.X, p.Y, p.Z, n.X, n.Y, n.Z, ti >= 0 ? uv[ti * 2] : 0, ti >= 0 ? uv[ti * 2 + 1] : 0);
                        seen[key] = id;
                    }
                    face.Add(id);
                }
                for (int t = 1; t + 1 < face.Count; t++) b.Tri(face[0], face[t], face[t + 1]);
            }
        }
        var g = b.Build();
        if (!hasNormals) g.ComputeNormals();
        return g;
    }

    static int Idx(string s, int count)
    {
        int n = 0, sign = 1, k = 0;
        if (s.Length > 0 && s[0] == '-') { sign = -1; k = 1; }
        for (; k < s.Length; k++) { char c = s[k]; if (c < '0' || c > '9') return -1; n = n * 10 + (c - '0'); }
        if (n == 0) return -1;
        int r = sign > 0 ? n - 1 : count - n;
        return r >= 0 && r < count ? r : -1;
    }

    /// <summary>A decimal number ("-1.5", "2e-3") without culture rules.</summary>
    internal static float Num(string s)
    {
        double v = 0, frac = 0.1; int k = 0; bool neg = false, dot = false;
        if (k < s.Length && (s[k] == '-' || s[k] == '+')) { neg = s[k] == '-'; k++; }
        for (; k < s.Length; k++)
        {
            char c = s[k];
            if (c >= '0' && c <= '9') { if (dot) { v += (c - '0') * frac; frac *= 0.1; } else v = v * 10 + (c - '0'); }
            else if (c == '.') dot = true;
            else if (c == 'e' || c == 'E')
            {
                int e = 0, es = 1; k++;
                if (k < s.Length && (s[k] == '-' || s[k] == '+')) { es = s[k] == '-' ? -1 : 1; k++; }
                for (; k < s.Length && s[k] >= '0' && s[k] <= '9'; k++) e = e * 10 + (s[k] - '0');
                v *= Math.Pow(10, es * e);
                break;
            }
            else break;
        }
        return (float)(neg ? -v : v);
    }
}

/// <summary>How a surface looks (Basic, Lambert, Phong, Metallic-Roughness PBR, or Toon).</summary>
public sealed class Material
{
    public int Color = 0xFFFFFF;
    public float Opacity = 1;
    public Shading Shading = Shading.Lambert;
    public int Shininess = 32;
    /// <summary>Strength of the Phong highlight, 0..1.</summary>
    public float Specular = 0.5f;
    /// <summary>PBR metallic factor (0 dielectric .. 1 metal).</summary>
    public float Metallic = 0f;
    /// <summary>PBR surface roughness (0.05 mirror .. 1 matte).</summary>
    public float Roughness = 0.5f;
    /// <summary>Toon shading quantization band count (2..8).</summary>
    public int ToonBands = 4;
    public AlphaMode AlphaMode = AlphaMode.Opaque;
    public CullMode CullMode = CullMode.Back;
    public Texture? Map;
    public bool Wireframe, DoubleSided, Transparent;
    public bool DepthTest = true, DepthWrite = true;
    /// <summary>Enable perspective-correct 2x2 bilinear texture filtering.</summary>
    public bool LinearFilter = false;
    /// <summary>Whether this material casts directional shadows when RendererOptions.Shadows is on.</summary>
    public bool CastShadow = true;
    /// <summary>Whether this material receives directional shadows when RendererOptions.Shadows is on.</summary>
    public bool ReceiveShadow = true;
    /// <summary>Small depth offset toward camera (used by decals to prevent z-fighting).</summary>
    public bool DepthBias = false;
    public string Name = "";

    public static Material Basic(int color) => new Material { Color = color, Shading = Shading.Basic };
    public static Material Lambert(int color) => new Material { Color = color, Shading = Shading.Lambert };
    public static Material Phong(int color, int shininess = 32, float specular = 0.5f) => new Material { Color = color, Shading = Shading.Phong, Shininess = shininess, Specular = specular };
    public static Material Pbr(int color, float metallic = 0.1f, float roughness = 0.4f) =>
        new Material { Color = color, Shading = Shading.Pbr, Metallic = Math.Clamp(metallic, 0f, 1f), Roughness = Math.Clamp(roughness, 0.05f, 1f) };
    public static Material Toon(int color, int bands = 4) =>
        new Material { Color = color, Shading = Shading.Toon, ToonBands = Math.Clamp(bands, 2, 8) };

    internal bool IsBlended => Transparent || AlphaMode == AlphaMode.Blend || AlphaMode == AlphaMode.Additive;

    internal int Param1 => Shading switch
    {
        Shading.Pbr => Math.Clamp((int)(Roughness * 255f), 12, 255),
        Shading.Toon => Math.Clamp(ToonBands, 2, 8),
        _ => Math.Clamp(Shininess, 1, 255),
    };

    internal float Param2 => Shading == Shading.Pbr ? Math.Clamp(Metallic, 0f, 1f) : Math.Clamp(Specular, 0f, 1f);

    internal DrawFlags BuildFlags(bool receiveShadow, bool frontCw = false)
    {
        var f = Shading switch
        {
            Shading.Basic => DrawFlags.Unlit,
            Shading.Lambert => DrawFlags.Lambert,
            Shading.Phong => DrawFlags.Phong,
            Shading.Pbr => DrawFlags.Pbr,
            Shading.Toon => DrawFlags.Lambert | DrawFlags.Toon,
            _ => DrawFlags.Lambert,
        };
        if (DoubleSided || CullMode == CullMode.None) f |= DrawFlags.DoubleSided;
        if (Wireframe) f |= DrawFlags.Wireframe;
        if (!DepthTest) f |= DrawFlags.NoDepthTest;
        if (!DepthWrite || IsBlended) f |= DrawFlags.NoDepthWrite;
        if (AlphaMode == AlphaMode.Additive) f |= DrawFlags.Additive;
        else if (IsBlended) f |= DrawFlags.Blend;
        if (LinearFilter) f |= DrawFlags.FilterLinear;
        if (frontCw || CullMode == CullMode.Front) f |= DrawFlags.FrontCw;
        if (receiveShadow && ReceiveShadow && Shading != Shading.Basic) f |= DrawFlags.ReceiveShadow;
        if (DepthBias) f |= DrawFlags.DepthBias;
        return f;
    }

    internal DrawFlags Flags => BuildFlags(false, false);
}

public enum LightType { Directional, Point, Spot, Ambient, Hemisphere }

/// <summary>A light: Directional (-Z), Point, Spot (-Z cone), Ambient, or Hemisphere (sky/ground gradient).</summary>
public sealed class Light
{
    public LightType Type;
    public int Color = 0xFFFFFF;
    /// <summary>Hemisphere light: lower hemisphere ground bounce color (0xRRGGBB).</summary>
    public int GroundColor = 0x203024;
    public float Intensity = 1;
    /// <summary>Point / Spot lights: distance where the light has faded out (0 = never).</summary>
    public float Range;
    /// <summary>Spot lights: inner and outer cone half angles in radians.</summary>
    public float InnerConeAngle = 0.35f;
    public float OuterConeAngle = 0.60f;
    /// <summary>Directional lights: whether this light casts shadows when RendererOptions.Shadows is enabled.</summary>
    public bool CastShadow = true;
    public bool Enabled = true;

    public static Light Directional(int color = 0xFFFFFF, float intensity = 1, bool castShadow = true) =>
        new Light { Type = LightType.Directional, Color = color, Intensity = intensity, CastShadow = castShadow };
    public static Light Point(int color = 0xFFFFFF, float intensity = 1, float range = 0) =>
        new Light { Type = LightType.Point, Color = color, Intensity = intensity, Range = range, CastShadow = false };
    public static Light Spot(int color = 0xFFFFFF, float intensity = 1.5f, float range = 12f, float innerAngle = 0.35f, float outerAngle = 0.6f) =>
        new Light { Type = LightType.Spot, Color = color, Intensity = intensity, Range = range, InnerConeAngle = innerAngle, OuterConeAngle = outerAngle, CastShadow = false };
    public static Light Ambient(int color = 0xFFFFFF, float intensity = 0.3f) =>
        new Light { Type = LightType.Ambient, Color = color, Intensity = intensity, CastShadow = false };
    public static Light Hemisphere(int skyColor = 0x88C8E8, int groundColor = 0x223B2A, float intensity = 0.45f) =>
        new Light { Type = LightType.Hemisphere, Color = skyColor, GroundColor = groundColor, Intensity = intensity, CastShadow = false };
}

/// <summary>A camera; it looks along its node's -Z.</summary>
public sealed class Camera
{
    public bool IsOrthographic;
    /// <summary>Vertical field of view in radians (perspective).</summary>
    public float FieldOfView = 1f;
    /// <summary>Visible height in world units (orthographic).</summary>
    public float Height = 5;
    public float Near = 0.1f, Far = 100f;
    /// <summary>Width / height; 0 = the renderer's.</summary>
    public float AspectRatio;

    public static Camera Perspective(float fieldOfView, float near = 0.1f, float far = 100f) => new Camera { FieldOfView = fieldOfView, Near = near, Far = far };
    public static Camera Orthographic(float height, float near = 0.1f, float far = 100f) => new Camera { IsOrthographic = true, Height = height, Near = near, Far = far };

    public Matrix4 Projection(float aspect)
    {
        float a = AspectRatio > 0 ? AspectRatio : aspect;
        return IsOrthographic ? Matrix4.Orthographic(Height, a, Near, Far) : Matrix4.Perspective(FieldOfView, a, Near, Far);
    }
}

/// <summary>An object in the scene graph.</summary>
public sealed partial class Node
{
    public string Name;
    public Vector3 Position = Vector3.Zero;
    /// <summary>Rotation as Euler angles (radians), applied Y, then X, then Z.</summary>
    public Vector3 EulerAngles = Vector3.Zero;
    public Vector3 Scale = Vector3.One;
    public bool Visible = true;
    public Geometry? Geometry;
    public Material? Material;
    public Light? Light;
    public Camera? Camera;
    public object? Tag;
    public Node? Parent { get; private set; }
    public List<Node> Children { get; } = new List<Node>();
    /// <summary>Set by Scene.UpdateWorldTransforms (every render).</summary>
    public Matrix4 WorldMatrix = Matrix4.Identity;

    public Node(string name = "") { Name = name; }

    public Matrix4 LocalMatrix => Matrix4.Compose(Position, EulerAngles, Scale);
    public Vector3 WorldPosition => WorldMatrix.Translation3;
    /// <summary>The direction the node faces (its -Z) in world space.</summary>
    public Vector3 WorldForward => Vector3.Normalize(WorldMatrix.TransformDirection(new Vector3(0, 0, -1)));

    public Node Add(Node child)
    {
        child.Parent?.Children.Remove(child);
        child.Parent = this;
        Children.Add(child);
        return child;
    }

    public Node CreateChild(string name = "") => Add(new Node(name));

    public void Remove() { Parent?.Children.Remove(this); Parent = null; }

    public void Translate(Vector3 d) => Position = Position + d;

    /// <summary>Turn so -Z points at `target` (a point in the parent's space).</summary>
    public void LookAt(Vector3 target)
    {
        var f = Vector3.Normalize(target - Position);
        if (f.Length() < 0.5f) return;
        float pitch = MathF.Asin(f.Y < -1 ? -1 : f.Y > 1 ? 1 : f.Y);
        float yaw = MathF.Atan2(-f.X, -f.Z);
        EulerAngles = new Vector3(pitch, yaw, 0);
    }

    public void Traverse(Action<Node> visit)
    {
        visit(this);
        for (int i = 0; i < Children.Count; i++) Children[i].Traverse(visit);
    }

    internal void UpdateWorld(Matrix4 parent)
    {
        WorldMatrix = parent * LocalMatrix;
        for (int i = 0; i < Children.Count; i++) Children[i].UpdateWorld(WorldMatrix);
    }

    public override string ToString() => Name.Length > 0 ? Name : "Node";
}

/// <summary>A scene: the node tree plus background, ambient light and fog.</summary>
public sealed partial class Scene
{
    public Node Root { get; } = new Node("root");
    public int Background = 0x101820;
    public int AmbientColor = 0xFFFFFF;
    public float AmbientIntensity = 0.25f;
    public int FogColor = 0x101820;
    /// <summary>Linear fog between these distances from the camera (off unless FogEnd &gt; FogStart).</summary>
    public float FogStart, FogEnd;
    public Node? ActiveCamera;

    public Node CreateNode(Node? parent = null, string name = "") => (parent ?? Root).Add(new Node(name));

    public Node AddMesh(Geometry geometry, Material material, Node? parent = null, string name = "")
    {
        var n = CreateNode(parent, name);
        n.Geometry = geometry; n.Material = material;
        return n;
    }

    public Node AddLight(Light light, Node? parent = null, string name = "")
    {
        var n = CreateNode(parent, name);
        n.Light = light;
        return n;
    }

    public Node AddCamera(Camera camera, Vector3 position, Node? parent = null, bool makeActive = true)
    {
        var n = CreateNode(parent, "camera");
        n.Camera = camera; n.Position = position;
        if (makeActive) ActiveCamera = n;
        return n;
    }

    public Node? FindByName(string name)
    {
        Node? hit = null;
        Root.Traverse(n => { if (hit == null && n.Name == name) hit = n; });
        return hit;
    }

    public int NodeCount { get { int c = 0; Root.Traverse(_ => c++); return c; } }

    public void UpdateWorldTransforms() => Root.UpdateWorld(Matrix4.Identity);
}

/// <summary>What the last frame cost.</summary>
public struct RenderStats
{
    public int DrawCalls, Triangles, Pixels, Lights;
    public int Culled, Instances, ShadowDrawCalls, ReflectionDrawCalls;
    public long Milliseconds;
    public override string ToString() =>
        DrawCalls + " objek" + (Instances > 0 ? " (+" + Instances + " inst)" : "") + ", " + Triangles + " segitiga, " + Pixels + " piksel, " + Milliseconds + " ms";
}

/// <summary>Draws a scene into a Device3D (the kernel rasterizer), supporting
/// ThreeNet 0.14–0.16 game rendering passes: Frustum Culling, Directional PCF
/// Shadow Maps, Real-Time Planar Reflections, Procedural Sky Dome, Procedural
/// Instancing, Decals, Particles, and Kernel Post-Processing.</summary>
public sealed partial class Renderer : IDisposable
{
    public Device3D Device { get; private set; }
    public RendererOptions Options = RendererOptions.Default;
    public int Width => Device.Width;
    public int Height => Device.Height;
    public RenderStats Stats;
    readonly Lighting _light = new Lighting();
    readonly List<Node> _draw = new List<Node>();
    readonly List<Node> _blend = new List<Node>();
    readonly List<Node> _instanced = new List<Node>();
    readonly List<Node> _reflectors = new List<Node>();
    readonly List<float> _depth = new List<float>();
    Device3D? _reflDevice;
    Texture3D? _reflTex;
    float[]? _reflUvScratch;

    public Renderer(int width, int height) { Device = new Device3D(width, height); }
    public Renderer(int width, int height, RendererOptions options) { Device = new Device3D(width, height); Options = options; }

    /// <summary>Recreate the render target at another size.</summary>
    public void Resize(int width, int height)
    {
        if (width == Width && height == Height) return;
        Device.Dispose();
        Device = new Device3D(width, height);
    }

    static (float r, float g, float b) Rgb(int c, float k) => (((c >> 16) & 0xFF) / 255f * k, ((c >> 8) & 0xFF) / 255f * k, (c & 0xFF) / 255f * k);

    // 6 frustum planes extracted from ViewProjection (Gribb-Hartmann) for fast sphere culling
    readonly float[] _fp = new float[24];
    void ExtractFrustum(Matrix4 m)
    {
        void Set(int i, float a, float b, float c, float d)
        {
            float inv = 1f / MathF.Max(1e-6f, MathF.Sqrt(a * a + b * b + c * c));
            _fp[i * 4] = a * inv; _fp[i * 4 + 1] = b * inv; _fp[i * 4 + 2] = c * inv; _fp[i * 4 + 3] = d * inv;
        }
        Set(0, m.M30 + m.M00, m.M31 + m.M01, m.M32 + m.M02, m.M33 + m.M03); // left
        Set(1, m.M30 - m.M00, m.M31 - m.M01, m.M32 - m.M02, m.M33 - m.M03); // right
        Set(2, m.M30 + m.M10, m.M31 + m.M11, m.M32 + m.M12, m.M33 + m.M13); // bottom
        Set(3, m.M30 - m.M10, m.M31 - m.M11, m.M32 - m.M12, m.M33 - m.M13); // top
        Set(4, m.M30 + m.M20, m.M31 + m.M21, m.M32 + m.M22, m.M33 + m.M23); // near
        Set(5, m.M30 - m.M20, m.M31 - m.M21, m.M32 - m.M22, m.M33 - m.M23); // far
    }

    bool InFrustum(Vector3 center, float radius)
    {
        if (!Options.FrustumCulling || radius <= 0) return true;
        for (int i = 0; i < 6; i++)
        {
            float d = _fp[i * 4] * center.X + _fp[i * 4 + 1] * center.Y + _fp[i * 4 + 2] * center.Z + _fp[i * 4 + 3];
            if (d < -radius) return false;
        }
        return true;
    }

    static float WorldRadius(Node n)
    {
        if (n.Geometry == null) return 0;
        var m = n.WorldMatrix;
        float sx = MathF.Sqrt(m.M00 * m.M00 + m.M10 * m.M10 + m.M20 * m.M20);
        float sy = MathF.Sqrt(m.M01 * m.M01 + m.M11 * m.M11 + m.M21 * m.M21);
        float sz = MathF.Sqrt(m.M02 * m.M02 + m.M12 * m.M12 + m.M22 * m.M22);
        return n.Geometry.BoundingRadius * MathF.Max(sx, MathF.Max(sy, sz));
    }

    /// <summary>Draw `scene` as seen by `camera` (default: scene.ActiveCamera, else one at (0, 0, 5)).</summary>
    public RenderStats Render(Scene scene, Node? camera = null)
    {
        long t0 = Environment.TickCount64;
        scene.UpdateWorldTransforms();
        scene.ApplySkins();
        var cam = camera ?? scene.ActiveCamera;
        Matrix4 view, proj, camWorld;
        Vector3 eye;
        float aspect = (float)Width / Height;
        float tanHalfFov = MathF.Tan(0.5f);
        if (cam != null && cam.Camera != null)
        {
            camWorld = cam.WorldMatrix;
            view = camWorld.InvertAffine();
            proj = cam.Camera.Projection(aspect);
            eye = cam.WorldPosition;
            tanHalfFov = MathF.Tan(cam.Camera.FieldOfView * 0.5f);
        }
        else
        {
            eye = new Vector3(0, 0, 5);
            view = Matrix4.LookAt(eye, Vector3.Zero, Vector3.UnitY);
            camWorld = view.InvertAffine();
            proj = Matrix4.Perspective(1f, aspect, 0.1f, 100f);
        }
        var vp = proj * view;
        ExtractFrustum(vp);

        // lights + scene object collection
        var amb = Rgb(scene.AmbientColor, scene.AmbientIntensity);
        _light.Lights.Clear();
        _draw.Clear(); _blend.Clear(); _instanced.Clear(); _reflectors.Clear(); _depth.Clear();
        Node? shadowSun = null;
        Collect(scene.Root, ref amb, ref shadowSun);
        float m = MathF.Max(amb.r, MathF.Max(amb.g, amb.b));
        if (m > 0)
        {
            _light.AmbientIntensity = m;
            _light.AmbientColor = ((int)(amb.r / m * 255) << 16) | ((int)(amb.g / m * 255) << 8) | (int)(amb.b / m * 255);
        }
        else _light.AmbientIntensity = 0;
        _light.Eye = eye;
        _light.FogColor = scene.FogColor; _light.FogStart = scene.FogStart; _light.FogEnd = scene.FogEnd;

        var st = new RenderStats { Lights = _light.Lights.Count };

        // ---- Pass 1: Directional Shadow Map Depth Pass (ThreeNet 0.15 PCF)
        bool shadowsActive = false;
        if (Options.Shadows && shadowSun != null)
        {
            var sunDir = shadowSun.WorldForward;
            float dist = Math.Clamp(Options.ShadowDistance, 4f, 60f);
            var target = Vector3.Zero;
            var lightPos = target - sunDir * (dist * 1.1f);
            var up = MathF.Abs(sunDir.Y) > 0.95f ? Vector3.UnitZ : Vector3.UnitY;
            var lView = Matrix4.LookAt(lightPos, target, up);
            var lProj = Matrix4.Orthographic(dist, 1f, 0.5f, dist * 3f);
            var lVp = lProj * lView;
            if (Device.BeginShadowPass(Math.Clamp(Options.ShadowMapSize, 64, 512), Options.ShadowSoftness, Options.ShadowBias, lVp))
            {
                foreach (var n in _draw)
                {
                    if (!n.Material!.CastShadow) continue;
                    Device.Draw(n.Geometry!.Gpu(), null, n.WorldMatrix, lVp, n.Material.BuildFlags(false));
                    st.ShadowDrawCalls++;
                }
                foreach (var n in _instanced)
                {
                    var im = n.InstancedMesh!;
                    if (!im.Material.CastShadow || im.Count == 0) continue;
                    Device.DrawInstanced(im.Geometry.Gpu(), null, im.Transforms, lVp, im.Material.BuildFlags(false));
                    st.ShadowDrawCalls++;
                }
                Device.EndShadowPass();
                shadowsActive = true;
            }
        }
        else
        {
            Device.DisableShadows();
        }

        // ---- Pass 2: Real-Time Planar Reflections (ThreeNet 0.16 Householder + Mirror Clip Plane)
        Texture3D? activeReflTex = null;
        Node? activeReflector = null;
        if (Options.PlanarReflections && _reflectors.Count > 0)
        {
            var reflNode = _reflectors[0];
            var refl = reflNode.PlanarReflection!.Value;
            if (refl.Enabled)
            {
                activeReflector = reflNode;
                int rw = Math.Clamp((int)(Width * Math.Clamp(refl.ResolutionScale, 0.25f, 1f)), 64, 512);
                int rh = Math.Clamp((int)(Height * Math.Clamp(refl.ResolutionScale, 0.25f, 1f)), 64, 512);
                if (_reflDevice == null || _reflDevice.Width != rw || _reflDevice.Height != rh)
                {
                    _reflDevice?.Dispose();
                    _reflDevice = new Device3D(rw, rh);
                }
                var (planeN, planeD) = refl.WorldPlane(reflNode);
                var reflMat = Matrix4.Reflection(planeN, planeD);
                var reflView = view * reflMat;
                var reflVp = proj * reflView;
                var reflEye = reflMat.TransformPoint(eye);

                // Clear reflection sky (with mirrored camera basis so sky & sun reflect accurately!)
                ClearBackground(_reflDevice, scene, camWorld, tanHalfFov, aspect, shadowSun, reflMat);
                _reflDevice.SetClipPlane(true, planeN, planeD - refl.ClipBias);
                var savedEye = _light.Eye;
                _light.Eye = reflEye;
                _reflDevice.SetLighting(_light);
                _light.Eye = savedEye;

                foreach (var n in _draw)
                {
                    if (n == reflNode) continue;
                    var mat = n.Material!;
                    _reflDevice.Draw(n.Geometry!.Gpu(), mat.Map?.Gpu(), n.WorldMatrix, reflVp, mat.BuildFlags(false, frontCw: true), mat.Color, mat.Opacity, mat.Param1, mat.Param2);
                    st.ReflectionDrawCalls++;
                }
                foreach (var n in _instanced)
                {
                    var im = n.InstancedMesh!;
                    if (im.Count == 0) continue;
                    _reflDevice.DrawInstanced(im.Geometry.Gpu(), im.Material.Map?.Gpu(), im.Transforms, reflVp, im.Material.BuildFlags(false, frontCw: true), im.Material.Color, im.Material.Opacity, im.Material.Param1, im.Material.Param2, im.Colors);
                    st.ReflectionDrawCalls++;
                }
                foreach (var n in _blend)
                {
                    if (n == reflNode || n.Material!.DepthBias) continue;
                    var mat = n.Material!;
                    _reflDevice.Draw(n.Geometry!.Gpu(), mat.Map?.Gpu(), n.WorldMatrix, reflVp, mat.BuildFlags(false, frontCw: true), mat.Color, mat.Opacity, mat.Param1, mat.Param2);
                    st.ReflectionDrawCalls++;
                }
                _reflDevice.SetClipPlane(false);
                _reflTex = _reflDevice.CopyToTexture(_reflTex, refl.Distortion, scene.Time * 2.2f);
                activeReflTex = _reflTex;
            }
        }

        // ---- Pass 3: Main Scene Clear (Solid or Procedural Sky Dome)
        ClearBackground(Device, scene, camWorld, tanHalfFov, aspect, shadowSun, null);
        Device.SetLighting(_light);

        // ---- Pass 4: Opaque Meshes (with Frustum Culling + Shadow Receive)
        foreach (var n in _draw)
        {
            if (n == activeReflector) continue;
            if (!InFrustum(n.WorldPosition, WorldRadius(n))) { st.Culled++; continue; }
            Draw(n, vp, shadowsActive, ref st);
        }

        // ---- Pass 5: Procedurally Instanced Chunks (Frustum Culled per chunk, single syscall each!)
        foreach (var n in _instanced)
        {
            var im = n.InstancedMesh!;
            if (im.Count == 0) continue;
            if (!InFrustum(im.BoundsCenter, im.BoundsRadius)) { st.Culled++; continue; }
            var mat = im.Material;
            var s = Device.DrawInstanced(im.Geometry.Gpu(), mat.Map?.Gpu(), im.Transforms, vp, mat.BuildFlags(shadowsActive), mat.Color, mat.Opacity, mat.Param1, mat.Param2, im.Colors);
            st.DrawCalls++;
            st.Instances += im.Count;
            st.Triangles += s.Triangles;
            st.Pixels += s.Pixels;
        }

        // ---- Pass 6: Planar Reflector Surface (projective screen-space UVs matching mirrored view!)
        if (activeReflector != null && activeReflTex != null)
        {
            DrawPlanarReflector(activeReflector, vp, activeReflTex, shadowsActive, ref st);
        }
        else if (activeReflector != null)
        {
            Draw(activeReflector, vp, shadowsActive, ref st);
        }

        // ---- Pass 7: Transparent, Decals & Additive Objects (back to front)
        for (int i = 0; i < _blend.Count; i++) _depth.Add(Vector3.Distance(_blend[i].WorldPosition, eye));
        for (int i = 1; i < _blend.Count; i++)
            for (int j = i; j > 0 && _depth[j] > _depth[j - 1]; j--)
            {
                (_blend[j], _blend[j - 1]) = (_blend[j - 1], _blend[j]);
                (_depth[j], _depth[j - 1]) = (_depth[j - 1], _depth[j]);
            }
        foreach (var n in _blend)
        {
            if (n == activeReflector) continue;
            if (!InFrustum(n.WorldPosition, WorldRadius(n))) { st.Culled++; continue; }
            Draw(n, vp, shadowsActive, ref st);
        }

        // ---- Pass 8: Native Kernel Post-Processing (SSAO, Bloom, ToneMap, ColorGrade, Vignette, Chromatic, FXAA)
        ApplyPostProcess();

        st.Milliseconds = Environment.TickCount64 - t0;
        Stats = st;
        return st;
    }

    void ClearBackground(Device3D dev, Scene scene, Matrix4 camWorld, float tanHalfFov, float aspect, Node? sunNode, Matrix4? reflMat)
    {
        if (Options.SkyMode != SkyMode.Procedural)
        {
            dev.Clear(scene.Background);
            return;
        }
        var sky = Options.Sky;
        var sunDir = sky.SunDirection.Length() > 0.1f ? Vector3.Normalize(sky.SunDirection)
            : sunNode != null ? -sunNode.WorldForward : Vector3.Normalize(new Vector3(0.5f, 0.65f, 0.55f));
        var right = Vector3.Normalize(camWorld.TransformDirection(Vector3.UnitX));
        var up = Vector3.Normalize(camWorld.TransformDirection(Vector3.UnitY));
        var fwd = Vector3.Normalize(camWorld.TransformDirection(new Vector3(0, 0, -1)));
        if (reflMat.HasValue)
        {
            var r = reflMat.Value;
            right = Vector3.Normalize(r.TransformDirection(right));
            up = Vector3.Normalize(r.TransformDirection(up));
            fwd = Vector3.Normalize(r.TransformDirection(fwd));
        }
        dev.ClearSky(sky.ZenithColor, sky.HorizonColor, sky.GroundColor, sunDir, sky.SunColor, sky.SunSize, right, up, fwd, tanHalfFov, aspect);
    }

    void DrawPlanarReflector(Node n, Matrix4 vp, Texture3D reflTex, bool shadowsActive, ref RenderStats st)
    {
        var g = n.Geometry!;
        var mat = n.Material!;
        var refl = n.PlanarReflection!.Value;
        // Project each reflector vertex through VP so projective UVs line up 1:1 with the mirrored render buffer!
        var mvp = vp * n.WorldMatrix;
        var v = g.Vertices;
        if (_reflUvScratch == null || _reflUvScratch.Length != v.Length) _reflUvScratch = new float[v.Length];
        Array.Copy(v, _reflUvScratch, v.Length);
        int count = g.VertexCount;
        for (int i = 0; i < count; i++)
        {
            int o = i * 8;
            float x = v[o], y = v[o + 1], z = v[o + 2];
            float cx = mvp.M00 * x + mvp.M01 * y + mvp.M02 * z + mvp.M03;
            float cy = mvp.M10 * x + mvp.M11 * y + mvp.M12 * z + mvp.M13;
            float cw = mvp.M30 * x + mvp.M31 * y + mvp.M32 * z + mvp.M33;
            float iw = cw > 0.01f ? 1f / cw : 1f;
            float sx = Math.Clamp(cx * iw * 0.5f + 0.5f, 0.002f, 0.998f);
            float sy = Math.Clamp(0.5f - cy * iw * 0.5f, 0.002f, 0.998f);
            _reflUvScratch[o + 6] = sx;
            _reflUvScratch[o + 7] = sy;
        }
        // Draw tinted water/mirror base first if semi-transparent, then overlay crisp reflected image
        var baseFlags = mat.BuildFlags(shadowsActive);
        if (mat.Color != 0xFFFFFF && refl.Intensity < 0.99f)
        {
            var sb = Device.Draw(g.Gpu(), mat.Map?.Gpu(), n.WorldMatrix, vp, baseFlags, mat.Color, mat.Opacity, mat.Param1, mat.Param2);
            st.Triangles += sb.Triangles; st.Pixels += sb.Pixels;
        }
        using var reflMesh = new Mesh3D(_reflUvScratch, g.Indices, null);
        var rf = DrawFlags.Unlit | DrawFlags.FilterLinear | DrawFlags.Blend | DrawFlags.NoDepthWrite | DrawFlags.DepthBias;
        if (mat.DoubleSided) rf |= DrawFlags.DoubleSided;
        var s = Device.Draw(reflMesh, reflTex, n.WorldMatrix, vp, rf, refl.TintColor, Math.Clamp(refl.Intensity, 0.1f, 1f), 1, 0);
        st.DrawCalls++;
        st.Triangles += s.Triangles;
        st.Pixels += s.Pixels;
    }

    void ApplyPostProcess()
    {
        int flags = 0;
        if (Options.Ssao) flags |= 1;
        if (Options.Bloom) flags |= 2;
        if (Options.ToneMapping != ToneMapping.None || MathF.Abs(Options.Exposure - 1f) > 0.005f) flags |= 4;
        if (Options.Vignette > 0.005f) flags |= 8;
        if (Options.Fxaa) flags |= 16;
        if (Options.ChromaticAberration > 0.005f) flags |= 32;
        if (MathF.Abs(Options.Saturation - 1f) > 0.005f || MathF.Abs(Options.Contrast - 1f) > 0.005f) flags |= 64;
        if (flags == 0) return;
        Device.PostProcess(flags, Options.Exposure, (int)Options.ToneMapping, Options.BloomThreshold, Options.BloomIntensity,
            Options.SsaoRadius, Options.SsaoIntensity, Options.Vignette, Options.VignetteSoftness,
            Options.Saturation, Options.Contrast, Options.ChromaticAberration);
    }

    void Collect(Node n, ref (float r, float g, float b) amb, ref Node? shadowSun)
    {
        if (!n.Visible) return;
        var l = n.Light;
        if (l != null && l.Enabled)
        {
            if (l.Type == LightType.Ambient)
            {
                var a = Rgb(l.Color, l.Intensity);
                amb = (amb.r + a.r, amb.g + a.g, amb.b + a.b);
            }
            else if (_light.Lights.Count < Lighting.MaxLights)
            {
                switch (l.Type)
                {
                    case LightType.Directional:
                        _light.Lights.Add(LightSource.Directional(n.WorldForward, l.Color, l.Intensity));
                        if (shadowSun == null && l.CastShadow) shadowSun = n;
                        break;
                    case LightType.Point:
                        _light.Lights.Add(LightSource.Point(n.WorldPosition, l.Color, l.Intensity, l.Range));
                        break;
                    case LightType.Spot:
                        _light.Lights.Add(LightSource.Spot(n.WorldPosition, n.WorldForward, l.Color, l.Intensity, l.Range, l.InnerConeAngle, l.OuterConeAngle));
                        break;
                    case LightType.Hemisphere:
                        _light.Lights.Add(LightSource.Hemisphere(l.Color, l.GroundColor, l.Intensity));
                        break;
                }
            }
        }
        if (n.InstancedMesh != null && n.InstancedMesh.Count > 0)
        {
            _instanced.Add(n);
        }
        else if (n.Geometry != null && n.Material != null && n.Geometry.TriangleCount > 0)
        {
            if (n.PlanarReflection is { Enabled: true }) _reflectors.Add(n);
            else if (n.Material.IsBlended) _blend.Add(n);
            else _draw.Add(n);
        }
        for (int i = 0; i < n.Children.Count; i++) Collect(n.Children[i], ref amb, ref shadowSun);
    }

    void Draw(Node n, Matrix4 vp, bool shadowsActive, ref RenderStats st)
    {
        var mat = n.Material!;
        var s = Device.Draw(n.Geometry!.Gpu(), mat.Map?.Gpu(), n.WorldMatrix, vp, mat.BuildFlags(shadowsActive), mat.Color, mat.Opacity, mat.Param1, mat.Param2);
        st.DrawCalls++;
        st.Triangles += s.Triangles;
        st.Pixels += s.Pixels;
    }

    /// <summary>Copy the picture into a window at (x, y); Window.Present shows it.</summary>
    public bool PresentTo(int windowId, int x, int y) => Device.PresentTo(windowId, x, y);

    public int ReadPixel(int x, int y) => Device.ReadPixel(x, y);

    /// <summary>Where a world point lands on the picture (pixels), and whether it is in front of the camera.</summary>
    public (int x, int y, bool visible) Project(Scene scene, Vector3 world, Node? camera = null)
    {
        scene.UpdateWorldTransforms();
        var cam = camera ?? scene.ActiveCamera;
        if (cam?.Camera == null) return (0, 0, false);
        var vp = cam.Camera.Projection((float)Width / Height) * cam.WorldMatrix.InvertAffine();
        float x = vp.M00 * world.X + vp.M01 * world.Y + vp.M02 * world.Z + vp.M03;
        float y = vp.M10 * world.X + vp.M11 * world.Y + vp.M12 * world.Z + vp.M13;
        float w = vp.M30 * world.X + vp.M31 * world.Y + vp.M32 * world.Z + vp.M33;
        if (w <= 0) return (0, 0, false);
        return ((int)((x / w + 1) * 0.5f * Width), (int)((1 - y / w) * 0.5f * Height), true);
    }

    public void Dispose()
    {
        _reflTex?.Dispose(); _reflTex = null;
        _reflDevice?.Dispose(); _reflDevice = null;
        Device.Dispose();
    }
}
