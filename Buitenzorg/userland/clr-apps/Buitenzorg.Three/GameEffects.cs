// Buitenzorg.Three -- Game rendering effects adopted from ThreeNet 0.14–0.15:
// Projected Decals, Animated Water/Ocean Gerstner Waves, Billboard Particle
// Systems (fireflies, sparks, mist), and TextureTools (MakeSeamless, Delight,
// HeightToNormal, procedural glow/foliage/decal maps).

using System;
using System.Collections.Generic;
using Buitenzorg.Graphics3D;

namespace Buitenzorg.Three;

// ---- Projected Decals (ThreeNet 0.15.0) ------------------------------------

/// <summary>A surface-projected decal (road marking, scorch, emblem, puddle) rendered with depth bias to avoid z-fighting.</summary>
public struct Decal
{
    public int BaseColor;
    public Texture? BaseColorMap;
    public float Opacity;
    public Vector3 Size;
    public bool Enabled;

    public static Decal Default => new Decal
    {
        BaseColor = 0xFFFFFF,
        Opacity = 1f,
        Size = new Vector3(1.5f, 1.5f, 0.2f),
        Enabled = true,
    };
}

public sealed partial class Node
{
    /// <summary>Optional projected decal attached to this node (ThreeNet 0.15.0).</summary>
    public Decal? Decal;
}

public sealed partial class Scene
{
    /// <summary>Add a projected decal node lying flat on a horizontal floor (or orient via EulerAngles).</summary>
    public Node AddDecal(Decal decal, Vector3 position, Node? parent = null, string name = "decal")
    {
        var mat = Material.Lambert(decal.BaseColor);
        mat.Map = decal.BaseColorMap;
        mat.Opacity = decal.Opacity;
        mat.Transparent = true;
        mat.DepthWrite = false;
        mat.DepthBias = true;
        mat.LinearFilter = true;
        mat.DoubleSided = true;
        mat.CastShadow = false;
        mat.ReceiveShadow = true;
        var n = AddMesh(Geometry.Plane(decal.Size.X, decal.Size.Y, 2, 1), mat, parent, name);
        n.Position = new Vector3(position.X, position.Y + 0.01f, position.Z);
        n.EulerAngles = new Vector3(-MathF.PI / 2f, 0, 0);
        n.Decal = decal;
        n.Pickable = false;
        return n;
    }
}

// ---- Animated Water & Gerstner Ocean Waves (ThreeNet 0.14.0) ---------------

/// <summary>One directional wave component for <see cref="WaterSurface"/>.</summary>
public struct OceanWave
{
    public float DirX, DirZ;
    public float Amplitude;
    public float Wavelength;
    public float Speed;

    public OceanWave(float dirX, float dirZ, float amplitude, float wavelength, float speed)
    {
        float l = MathF.Sqrt(dirX * dirX + dirZ * dirZ);
        DirX = l > 1e-5f ? dirX / l : 1f;
        DirZ = l > 1e-5f ? dirZ / l : 0f;
        Amplitude = amplitude;
        Wavelength = MathF.Max(0.2f, wavelength);
        Speed = speed;
    }
}

/// <summary>Animated water mesh with multi-wave Gerstner/sine displacement, analytical normals, and optional foam crest coloring.</summary>
public sealed class WaterSurface
{
    public readonly Node Node;
    public readonly Geometry Geometry;
    public readonly OceanWave[] Waves;
    public readonly int DeepColor;
    public readonly int CrestColor;
    readonly float[] _basePos;
    readonly float[] _verts;
    readonly int[] _colors;

    public WaterSurface(Node node, float width, float depth, int segments = 12, int deepColor = 0x1E5F58, int crestColor = 0xB8EAE0, OceanWave[]? waves = null)
    {
        Node = node;
        DeepColor = deepColor;
        CrestColor = crestColor;
        Waves = waves ?? new[]
        {
            new OceanWave(1.0f, 0.35f, 0.045f, 2.6f, 1.4f),
            new OceanWave(-0.4f, 0.9f, 0.030f, 1.7f, 1.9f),
            new OceanWave(0.6f, -0.8f, 0.018f, 1.1f, 2.4f),
        };
        int n = Math.Max(2, segments);
        int vc = (n + 1) * (n + 1);
        _basePos = new float[vc * 2];
        _verts = new float[vc * 8];
        _colors = new int[vc];
        var idx = new int[n * n * 6];
        int vi = 0;
        for (int j = 0; j <= n; j++)
        {
            float v = (float)j / n;
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n;
                float x = (u - 0.5f) * width;
                float z = (v - 0.5f) * depth;
                _basePos[vi * 2] = x;
                _basePos[vi * 2 + 1] = z;
                _verts[vi * 8] = x;
                _verts[vi * 8 + 1] = 0;
                _verts[vi * 8 + 2] = z;
                _verts[vi * 8 + 3] = 0; _verts[vi * 8 + 4] = 1; _verts[vi * 8 + 5] = 0;
                _verts[vi * 8 + 6] = u; _verts[vi * 8 + 7] = v;
                _colors[vi] = unchecked((int)0xFF000000) | deepColor;
                vi++;
            }
        }
        int ii = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, c = a + n + 1;
                idx[ii++] = a; idx[ii++] = c; idx[ii++] = c + 1;
                idx[ii++] = a; idx[ii++] = c + 1; idx[ii++] = a + 1;
            }
        Geometry = new Geometry(_verts, idx, _colors);
        node.Geometry = Geometry;
        Update(0);
    }

    /// <summary>Evaluate wave displacement and analytical normals at scene time `time` (seconds).</summary>
    public void Update(float time)
    {
        int vc = _basePos.Length / 2;
        float maxAmp = 0.001f;
        for (int w = 0; w < Waves.Length; w++) maxAmp += Waves[w].Amplitude;
        int dr = (DeepColor >> 16) & 255, dg = (DeepColor >> 8) & 255, db = DeepColor & 255;
        int cr = (CrestColor >> 16) & 255, cg = (CrestColor >> 8) & 255, cb = CrestColor & 255;

        for (int i = 0; i < vc; i++)
        {
            float x = _basePos[i * 2], z = _basePos[i * 2 + 1];
            float y = 0, dhdx = 0, dhdz = 0;
            for (int w = 0; w < Waves.Length; w++)
            {
                var wv = Waves[w];
                float k = MathF.PI * 2f / wv.Wavelength;
                float ph = (x * wv.DirX + z * wv.DirZ) * k + time * wv.Speed;
                float s = MathF.Sin(ph), c = MathF.Cos(ph);
                y += wv.Amplitude * s;
                float slope = wv.Amplitude * k * c;
                dhdx += slope * wv.DirX;
                dhdz += slope * wv.DirZ;
            }
            var n = Vector3.Normalize(new Vector3(-dhdx, 1f, -dhdz));
            int o = i * 8;
            _verts[o] = x; _verts[o + 1] = y; _verts[o + 2] = z;
            _verts[o + 3] = n.X; _verts[o + 4] = n.Y; _verts[o + 5] = n.Z;
            float foam = Math.Clamp((y / maxAmp) * 0.5f + 0.5f, 0f, 1f);
            foam = foam * foam * 0.55f;
            int r = (int)(dr + (cr - dr) * foam);
            int g = (int)(dg + (cg - dg) * foam);
            int b = (int)(db + (cb - db) * foam);
            _colors[i] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
        }
        Geometry.Update(_verts, Geometry.Indices, _colors);
    }
}

// ---- Billboard Particle System (ThreeNet Effects) --------------------------

/// <summary>Camera-facing billboard particle emitter (fireflies, embers, sparks, mist, petals).</summary>
public sealed class ParticleSystem
{
    struct Particle
    {
        public Vector3 Pos, Vel;
        public float Age, Life, Size;
        public int Color;
    }

    public readonly Node Node;
    public Vector3 Origin;
    public Vector3 Spread = new Vector3(4f, 1.5f, 4f);
    public Vector3 Gravity = new Vector3(0, 0.15f, 0);
    public float MinLife = 2.0f, MaxLife = 5.0f;
    public float MinSize = 0.08f, MaxSize = 0.18f;
    public int[] Palette = { 0xFFE98A, 0xA8F5C8, 0xFFD06A };
    public float Drift = 0.55f;

    readonly Particle[] _p;
    readonly float[] _verts;
    readonly int[] _indices;
    readonly int[] _colors;
    readonly Geometry _geo;
    uint _rng = 0xB060_1817;

    public int Count => _p.Length;

    public ParticleSystem(Scene scene, int count, Vector3 origin, bool additive = true, Texture? sprite = null, string name = "particles")
    {
        Origin = origin;
        int n = Math.Clamp(count, 1, 256);
        _p = new Particle[n];
        _verts = new float[n * 4 * 8];
        _indices = new int[n * 6];
        _colors = new int[n * 4];
        for (int i = 0; i < n; i++)
        {
            int v = i * 4, o = i * 6;
            _indices[o] = v; _indices[o + 1] = v + 1; _indices[o + 2] = v + 2;
            _indices[o + 3] = v; _indices[o + 4] = v + 2; _indices[o + 5] = v + 3;
            Respawn(i, randomAge: true);
        }
        _geo = new Geometry(_verts, _indices, _colors);
        var mat = Material.Basic(0xFFFFFF);
        mat.Map = sprite ?? TextureTools.RadialGlow(24, 0xFFFFFF);
        mat.AlphaMode = additive ? AlphaMode.Additive : AlphaMode.Blend;
        mat.Transparent = true;
        mat.DepthWrite = false;
        mat.DoubleSided = true;
        mat.CastShadow = false;
        mat.ReceiveShadow = false;
        mat.LinearFilter = true;
        Node = scene.AddMesh(_geo, mat, null, name);
        Node.Pickable = false;
    }

    float Rand01() { uint x = _rng; x ^= x << 13; x ^= x >> 17; x ^= x << 5; _rng = x; return (x & 0xFFFF) / 65535f; }
    float Rand(float a, float b) => a + (b - a) * Rand01();

    void Respawn(int i, bool randomAge)
    {
        float life = Rand(MinLife, MaxLife);
        _p[i] = new Particle
        {
            Pos = new Vector3(
                Origin.X + Rand(-Spread.X, Spread.X),
                Origin.Y + Rand(-Spread.Y * 0.5f, Spread.Y * 0.5f),
                Origin.Z + Rand(-Spread.Z, Spread.Z)),
            Vel = new Vector3(Rand(-Drift, Drift), Rand(-0.15f, 0.35f), Rand(-Drift, Drift)),
            Life = life,
            Age = randomAge ? Rand(0f, life) : 0f,
            Size = Rand(MinSize, MaxSize),
            Color = Palette[(int)(_rng % (uint)Palette.Length)],
        };
    }

    /// <summary>Advance particles by `dt` and orient billboard quads toward `camera`.</summary>
    public void Update(float dt, Node camera)
    {
        var right = Vector3.Normalize(camera.WorldMatrix.TransformDirection(Vector3.UnitX));
        var up = Vector3.Normalize(camera.WorldMatrix.TransformDirection(Vector3.UnitY));
        if (right.Length() < 0.5f) right = Vector3.UnitX;
        if (up.Length() < 0.5f) up = Vector3.UnitY;

        for (int i = 0; i < _p.Length; i++)
        {
            ref var pt = ref _p[i];
            pt.Age += dt;
            if (pt.Age >= pt.Life) Respawn(i, randomAge: false);
            pt.Vel = pt.Vel + Gravity * dt;
            pt.Pos = pt.Pos + pt.Vel * dt;
            float t = pt.Age / MathF.Max(0.01f, pt.Life);
            float pulse = MathF.Sin(t * MathF.PI); // smooth fade in & out
            float hs = pt.Size * (0.5f + 0.5f * pulse);
            var rx = right * hs;
            var uy = up * hs;
            var p0 = pt.Pos - rx - uy;
            var p1 = pt.Pos + rx - uy;
            var p2 = pt.Pos + rx + uy;
            var p3 = pt.Pos - rx + uy;
            int alpha = Math.Clamp((int)(pulse * 255f), 0, 255);
            int argb = (alpha << 24) | (pt.Color & 0xFFFFFF);

            WriteVert(i * 4 + 0, p0, 0, 1, argb);
            WriteVert(i * 4 + 1, p1, 1, 1, argb);
            WriteVert(i * 4 + 2, p2, 1, 0, argb);
            WriteVert(i * 4 + 3, p3, 0, 0, argb);
        }
        _geo.Update(_verts, _indices, _colors);
    }

    void WriteVert(int vi, Vector3 p, float u, float v, int argb)
    {
        int o = vi * 8;
        _verts[o] = p.X; _verts[o + 1] = p.Y; _verts[o + 2] = p.Z;
        _verts[o + 3] = 0; _verts[o + 4] = 1; _verts[o + 5] = 0;
        _verts[o + 6] = u; _verts[o + 7] = v;
        _colors[vi] = argb;
    }
}

// ---- TextureTools (ThreeNet 0.15.0) ----------------------------------------

/// <summary>Texture preparation & procedural game texture utilities adopted from ThreeNet 0.15.0.</summary>
public static class TextureTools
{
    static float EdgeWeight(float coord, float margin)
    {
        float d = MathF.Min(coord, 1f - coord);
        if (d >= margin) return 1f;
        float t = d / margin;
        return t * t * (3f - 2f * t);
    }

    /// <summary>Converts an ARGB texture into a seamless, tileable texture by half-period smooth blending.</summary>
    public static Texture MakeSeamless(Texture src, float blendFraction = 0.25f)
    {
        int w = src.Width, h = src.Height;
        float margin = Math.Clamp(blendFraction, 0.05f, 0.5f);
        var dst = new int[w * h];
        int hw = w / 2, hh = h / 2;
        for (int y = 0; y < h; y++)
        {
            float wy = EdgeWeight((y + 0.5f) / h, margin);
            int sy = (y + hh) % h;
            for (int x = 0; x < w; x++)
            {
                float wx = EdgeWeight((x + 0.5f) / w, margin);
                float k = wx * wy;
                int a = src.Pixels[y * w + x];
                int b = src.Pixels[sy * w + (x + hw) % w];
                int Lerp(int sh) => Math.Clamp((int)MathF.Round(((a >> sh) & 255) * k + ((b >> sh) & 255) * (1f - k)), 0, 255);
                dst[y * w + x] = (Lerp(24) << 24) | (Lerp(16) << 16) | (Lerp(8) << 8) | Lerp(0);
            }
        }
        return new Texture(w, h, dst);
    }

    /// <summary>Reduces uneven baked lighting/shadows in a photo texture (delighting) while keeping fine detail.</summary>
    public static Texture Delight(Texture src, int radius = 6, float strength = 0.85f)
    {
        int w = src.Width, h = src.Height, n = w * h;
        radius = Math.Clamp(radius, 1, Math.Max(1, Math.Min(w, h) / 2));
        strength = Math.Clamp(strength, 0f, 1f);
        var luma = new float[n];
        double mean = 0;
        for (int i = 0; i < n; i++)
        {
            int p = src.Pixels[i];
            float y = (0.2126f * ((p >> 16) & 255) + 0.7152f * ((p >> 8) & 255) + 0.0722f * (p & 255)) / 255f;
            luma[i] = y; mean += y;
        }
        float target = MathF.Max((float)(mean / Math.Max(1, n)), 0.01f);
        var tmp = new float[n];
        var low = new float[n];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0; int c = 0;
                for (int dx = -radius; dx <= radius; dx++) { s += luma[y * w + Math.Clamp(x + dx, 0, w - 1)]; c++; }
                tmp[y * w + x] = s / c;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0; int c = 0;
                for (int dy = -radius; dy <= radius; dy++) { s += tmp[Math.Clamp(y + dy, 0, h - 1) * w + x]; c++; }
                low[y * w + x] = s / c;
            }
        var dst = new int[n];
        for (int i = 0; i < n; i++)
        {
            float gain = Math.Clamp(target / MathF.Max(low[i], 0.01f), 0.25f, 4f);
            float f = 1f + (gain - 1f) * strength;
            int p = src.Pixels[i];
            int r = Math.Clamp((int)(((p >> 16) & 255) * f), 0, 255);
            int g = Math.Clamp((int)(((p >> 8) & 255) * f), 0, 255);
            int b = Math.Clamp((int)((p & 255) * f), 0, 255);
            dst[i] = (p & unchecked((int)0xFF000000)) | (r << 16) | (g << 8) | b;
        }
        return new Texture(w, h, dst);
    }

    /// <summary>Generate a tangent-space normal map from a height texture using a tileable Sobel filter.</summary>
    public static Texture HeightToNormal(Texture height, float strength = 2.0f)
    {
        int w = height.Width, h = height.Height;
        var dst = new int[w * h];
        float H(int x, int y) => ((height.Pixels[((y % h + h) % h) * w + ((x % w + w) % w)] >> 16) & 255) / 255f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float tl = H(x - 1, y - 1), t = H(x, y - 1), tr = H(x + 1, y - 1);
                float l = H(x - 1, y), r = H(x + 1, y);
                float bl = H(x - 1, y + 1), b = H(x, y + 1), br = H(x + 1, y + 1);
                float dx = (tr + 2 * r + br) - (tl + 2 * l + bl);
                float dy = (bl + 2 * b + br) - (tl + 2 * t + tr);
                var n = Vector3.Normalize(new Vector3(-dx * strength, -dy * strength, 1f));
                int nr = Math.Clamp((int)((n.X * 0.5f + 0.5f) * 255f), 0, 255);
                int ng = Math.Clamp((int)((n.Y * 0.5f + 0.5f) * 255f), 0, 255);
                int nb = Math.Clamp((int)((n.Z * 0.5f + 0.5f) * 255f), 0, 255);
                dst[y * w + x] = unchecked((int)0xFF000000) | (nr << 16) | (ng << 8) | nb;
            }
        return new Texture(w, h, dst);
    }

    /// <summary>Soft radial glow sprite for additive fireflies, embers, lens flares, and lights.</summary>
    public static Texture RadialGlow(int size = 32, int color = 0xFFFFFF)
    {
        var p = new int[size * size];
        float half = size * 0.5f;
        int cr = (color >> 16) & 255, cg = (color >> 8) & 255, cb = color & 255;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                float a = Math.Clamp(1f - d, 0f, 1f);
                a = a * a;
                p[y * size + x] = ((int)(a * 255) << 24) | (cr << 16) | (cg << 8) | cb;
            }
        return new Texture(size, size, p);
    }

    /// <summary>Crisp botanical stone-mosaic circular ring decal for garden plazas and paths.</summary>
    public static Texture GardenRingDecal(int size = 64, int ringColor = 0xD9C89A, int accentColor = 0x7CC4A4)
    {
        var p = new int[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                float ang = MathF.Atan2(dy, dx);
                bool outer = r > 0.72f && r < 0.92f;
                bool inner = r > 0.36f && r < 0.46f;
                bool spokes = r >= 0.46f && r <= 0.72f && MathF.Abs(MathF.Sin(ang * 4f)) < 0.14f;
                if (outer || spokes)
                    p[y * size + x] = unchecked((int)0xD8000000) | (ringColor & 0xFFFFFF);
                else if (inner)
                    p[y * size + x] = unchecked((int)0xC8000000) | (accentColor & 0xFFFFFF);
                else
                    p[y * size + x] = 0;
            }
        return new Texture(size, size, p);
    }

    /// <summary>Natural mossy stone/turf ground texture with subtle variation.</summary>
    public static Texture KebunTurf(int size = 64)
    {
        var p = new int[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                uint h = (uint)(x * 73856093 ^ y * 19349663 ^ 1817);
                h = (h ^ (h >> 13)) * 1274126177u;
                int n = (int)((h >> 16) & 31) - 16;
                bool line = (x % 16 == 0 || y % 16 == 0);
                int r = Math.Clamp((line ? 44 : 30) + n / 2, 10, 220);
                int g = Math.Clamp((line ? 82 : 62) + n, 20, 230);
                int b = Math.Clamp((line ? 58 : 42) + n / 2, 12, 220);
                p[y * size + x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
            }
        return MakeSeamless(new Texture(size, size, p), 0.25f);
    }
}
