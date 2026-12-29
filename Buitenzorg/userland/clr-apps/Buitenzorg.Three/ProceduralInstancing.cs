// Buitenzorg.Three -- Procedural Instancing adopted from ThreeNet 0.16.0:
// UniformRandom, StratifiedJitter, Bridson PoissonDisk and FBM Clustered
// scatter with terrain height/normal/density callbacks, non-uniform scale &
// tilt variation, and spatial frustum-culled chunking rendered through the
// kernel's single-call DRAW_INSTANCED path.

using System;
using System.Collections.Generic;
using Buitenzorg.Graphics3D;

namespace Buitenzorg.Three;

/// <summary>Spatial distribution strategy for <see cref="ProceduralInstancer"/> (ThreeNet 0.16.0).</summary>
public enum ScatterDistribution
{
    UniformRandom = 0,
    StratifiedJitter = 1,
    PoissonDisk = 2,
    Clustered = 3,
}

/// <summary>Surface height, normal and spawn density sampled at world XZ coordinates.</summary>
public struct ScatterSurface
{
    public float Height;
    public Vector3 Normal;
    public float Density;

    public ScatterSurface(float height, Vector3 normal, float density = 1f)
    {
        Height = height;
        Normal = normal;
        Density = density;
    }
}

/// <summary>Parameters controlling algorithmic placement, variation, filtering and spatial chunking.</summary>
public struct ProceduralScatterOptions
{
    public int Seed;
    public int Count;
    public float AreaMinX, AreaMinZ;
    public float AreaMaxX, AreaMaxZ;
    public ScatterDistribution Distribution;
    public float MinSpacing;
    public float ScaleMin;
    public float ScaleMax;
    public float VerticalScaleVariance;
    public float YawMin;
    public float YawMax;
    public float TiltMax;
    public float AlignToNormal;
    public float MaxSlopeAngle;
    public float MinHeight;
    public float MaxHeight;
    public float VerticalOffset;
    public float ClusterScale;
    public float ClusterThreshold;
    public int ChunkGridX;
    public int ChunkGridZ;

    public static ProceduralScatterOptions Default => new ProceduralScatterOptions
    {
        Seed = 1337,
        Count = 200,
        AreaMinX = -10f,
        AreaMinZ = -10f,
        AreaMaxX = 10f,
        AreaMaxZ = 10f,
        Distribution = ScatterDistribution.Clustered,
        MinSpacing = 0.5f,
        ScaleMin = 0.75f,
        ScaleMax = 1.35f,
        VerticalScaleVariance = 0.2f,
        YawMin = 0f,
        YawMax = MathF.PI * 2f,
        TiltMax = 0.14f,
        AlignToNormal = 0.35f,
        MaxSlopeAngle = 0.78f,
        MinHeight = float.NegativeInfinity,
        MaxHeight = float.PositiveInfinity,
        VerticalOffset = -0.02f,
        ClusterScale = 0.25f,
        ClusterThreshold = 0.30f,
        ChunkGridX = 3,
        ChunkGridZ = 3,
    };
}

/// <summary>A batch of many transforms sharing one Geometry + Material, drawn in one kernel DRAW_INSTANCED call.</summary>
public sealed class InstancedMesh
{
    public Geometry Geometry { get; }
    public Material Material { get; }
    public Matrix4[] Transforms { get; private set; }
    public int[]? Colors { get; private set; }
    public int Count => Transforms.Length;
    public Vector3 BoundsCenter { get; private set; }
    public float BoundsRadius { get; private set; }

    public InstancedMesh(Geometry geometry, Material material, Matrix4[] transforms, int[]? colors = null)
    {
        Geometry = geometry;
        Material = material;
        Transforms = transforms;
        Colors = colors;
        RecomputeBounds();
    }

    public void UpdateTransforms(Matrix4[] transforms, int[]? colors = null)
    {
        Transforms = transforms;
        Colors = colors;
        RecomputeBounds();
    }

    public void RecomputeBounds()
    {
        if (Transforms.Length == 0) { BoundsCenter = Vector3.Zero; BoundsRadius = 0; return; }
        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
        float rPad = Geometry.BoundingRadius;
        for (int i = 0; i < Transforms.Length; i++)
        {
            var m = Transforms[i];
            float sx = MathF.Sqrt(m.M00 * m.M00 + m.M10 * m.M10 + m.M20 * m.M20);
            float sy = MathF.Sqrt(m.M01 * m.M01 + m.M11 * m.M11 + m.M21 * m.M21);
            float sz = MathF.Sqrt(m.M02 * m.M02 + m.M12 * m.M12 + m.M22 * m.M22);
            float rad = rPad * MathF.Max(sx, MathF.Max(sy, sz));
            if (m.M03 - rad < minX) minX = m.M03 - rad;
            if (m.M13 - rad < minY) minY = m.M13 - rad;
            if (m.M23 - rad < minZ) minZ = m.M23 - rad;
            if (m.M03 + rad > maxX) maxX = m.M03 + rad;
            if (m.M13 + rad > maxY) maxY = m.M13 + rad;
            if (m.M23 + rad > maxZ) maxZ = m.M23 + rad;
        }
        BoundsCenter = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
        float dx = maxX - BoundsCenter.X, dy = maxY - BoundsCenter.Y, dz = maxZ - BoundsCenter.Z;
        BoundsRadius = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}

public sealed partial class Node
{
    /// <summary>Optional instanced batch rendered via kernel DRAW_INSTANCED (ThreeNet 0.16.0).</summary>
    public InstancedMesh? InstancedMesh;
}

/// <summary>Deterministic procedural instancing generator (ThreeNet 0.16.0):
/// UniformRandom, StratifiedJitter, Bridson PoissonDisk and FBM Clustered scatter.</summary>
public static class ProceduralInstancer
{
    struct Rng
    {
        uint _s;
        public Rng(int seed) { _s = (uint)(seed == 0 ? 0x6C078965 : seed); }
        public uint NextU32() { uint x = _s; x ^= x << 13; x ^= x >> 17; x ^= x << 5; _s = x; return x; }
        public float Next01() => (NextU32() & 0xFFFFFF) / 16777216f;
        public float Range(float a, float b) => a + (b - a) * Next01();
    }

    static float Hash2(int x, int z, int seed)
    {
        uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    static float ValueNoise(float x, float z, int seed)
    {
        int ix = (int)MathF.Floor(x), iz = (int)MathF.Floor(z);
        float fx = x - ix, fz = z - iz;
        float ux = fx * fx * (3 - 2 * fx), uz = fz * fz * (3 - 2 * fz);
        float a = Hash2(ix, iz, seed), b = Hash2(ix + 1, iz, seed);
        float c = Hash2(ix, iz + 1, seed), d = Hash2(ix + 1, iz + 1, seed);
        return (a + (b - a) * ux) * (1 - uz) + (c + (d - c) * ux) * uz;
    }

    static float Fbm(float x, float z, int seed)
    {
        float v = 0, amp = 0.5f, freq = 1f, norm = 0;
        for (int o = 0; o < 3; o++)
        {
            v += ValueNoise(x * freq, z * freq, seed + o * 97) * amp;
            norm += amp; amp *= 0.5f; freq *= 2.03f;
        }
        return v / norm;
    }

    /// <summary>Generate deterministic world transform matrices using the selected distribution & surface callback.</summary>
    public static Matrix4[] GenerateTransforms(ProceduralScatterOptions opt, Func<float, float, ScatterSurface>? sampleSurface = null)
    {
        var pts = GeneratePoints(opt);
        var rng = new Rng(opt.Seed ^ 0x517CC1B7);
        var outMats = new List<Matrix4>(pts.Count);
        float minCos = MathF.Cos(opt.MaxSlopeAngle);

        for (int i = 0; i < pts.Count; i++)
        {
            var (x, z) = pts[i];
            var surf = sampleSurface != null ? sampleSurface(x, z) : new ScatterSurface(0, Vector3.UnitY, 1f);
            if (surf.Density <= 0f || (surf.Density < 1f && rng.Next01() > surf.Density)) continue;
            if (surf.Height < opt.MinHeight || surf.Height > opt.MaxHeight) continue;
            var nrm = surf.Normal.Length() > 0.1f ? Vector3.Normalize(surf.Normal) : Vector3.UnitY;
            if (nrm.Y < minCos) continue;

            float baseScale = rng.Range(opt.ScaleMin, opt.ScaleMax);
            float vy = baseScale * (1f + rng.Range(-opt.VerticalScaleVariance, opt.VerticalScaleVariance));
            if (vy < 0.05f) vy = 0.05f;
            float yaw = rng.Range(opt.YawMin, opt.YawMax);
            float leanX = rng.Range(-opt.TiltMax, opt.TiltMax) + (-nrm.Z * opt.AlignToNormal);
            float leanZ = rng.Range(-opt.TiltMax, opt.TiltMax) + (nrm.X * opt.AlignToNormal);
            var pos = new Vector3(x, surf.Height + opt.VerticalOffset, z);
            outMats.Add(Matrix4.Compose(pos, new Vector3(leanX, yaw, leanZ), new Vector3(baseScale, vy, baseScale)));
            if (outMats.Count >= opt.Count) break;
        }
        return outMats.ToArray();
    }

    static List<(float X, float Z)> GeneratePoints(ProceduralScatterOptions opt)
    {
        var rng = new Rng(opt.Seed);
        float w = MathF.Max(0.01f, opt.AreaMaxX - opt.AreaMinX);
        float d = MathF.Max(0.01f, opt.AreaMaxZ - opt.AreaMinZ);
        int target = Math.Max(0, opt.Count);
        var res = new List<(float, float)>(Math.Min(target, 2048));
        if (target == 0) return res;

        switch (opt.Distribution)
        {
            case ScatterDistribution.UniformRandom:
            {
                float min2 = opt.MinSpacing * opt.MinSpacing;
                int attempts = Math.Max(target * 4, 64);
                for (int a = 0; a < attempts && res.Count < target; a++)
                {
                    float x = opt.AreaMinX + rng.Next01() * w;
                    float z = opt.AreaMinZ + rng.Next01() * d;
                    if (min2 > 0 && TooClose(res, x, z, min2)) continue;
                    res.Add((x, z));
                }
                break;
            }
            case ScatterDistribution.StratifiedJitter:
            {
                int cols = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(target * (w / d))));
                int rows = Math.Max(1, (int)MathF.Ceiling((float)target / cols));
                float cw = w / cols, cd = d / rows;
                for (int rz = 0; rz < rows && res.Count < target; rz++)
                    for (int cx = 0; cx < cols && res.Count < target; cx++)
                        res.Add((opt.AreaMinX + (cx + rng.Range(0.15f, 0.85f)) * cw, opt.AreaMinZ + (rz + rng.Range(0.15f, 0.85f)) * cd));
                break;
            }
            case ScatterDistribution.PoissonDisk:
            {
                // Bridson fast Poisson-disk sampling guaranteeing MinSpacing between every pair
                float r = MathF.Max(0.1f, opt.MinSpacing > 0 ? opt.MinSpacing : MathF.Sqrt(w * d / Math.Max(1, target)) * 0.72f);
                float cell = r / 1.41421356f;
                int gw = Math.Max(1, (int)MathF.Ceiling(w / cell));
                int gh = Math.Max(1, (int)MathF.Ceiling(d / cell));
                var grid = new int[gw * gh];
                for (int i = 0; i < grid.Length; i++) grid[i] = -1;
                var active = new List<int>();
                void AddPt(float px, float pz)
                {
                    int idx = res.Count;
                    res.Add((px, pz));
                    active.Add(idx);
                    int gx = Math.Clamp((int)((px - opt.AreaMinX) / cell), 0, gw - 1);
                    int gz = Math.Clamp((int)((pz - opt.AreaMinZ) / cell), 0, gh - 1);
                    grid[gz * gw + gx] = idx;
                }
                AddPt(opt.AreaMinX + rng.Next01() * w, opt.AreaMinZ + rng.Next01() * d);
                float r2 = r * r;
                while (active.Count > 0 && res.Count < target)
                {
                    int ai = (int)(rng.NextU32() % (uint)active.Count);
                    var (bx, bz) = res[active[ai]];
                    bool placed = false;
                    for (int k = 0; k < 20; k++)
                    {
                        float ang = rng.Range(0f, MathF.PI * 2f);
                        float dist = rng.Range(r, 2f * r);
                        float nx = bx + MathF.Cos(ang) * dist;
                        float nz = bz + MathF.Sin(ang) * dist;
                        if (nx < opt.AreaMinX || nx > opt.AreaMaxX || nz < opt.AreaMinZ || nz > opt.AreaMaxZ) continue;
                        int gx = Math.Clamp((int)((nx - opt.AreaMinX) / cell), 0, gw - 1);
                        int gz = Math.Clamp((int)((nz - opt.AreaMinZ) / cell), 0, gh - 1);
                        bool ok = true;
                        for (int dz = -2; dz <= 2 && ok; dz++)
                        {
                            int nzCell = gz + dz;
                            if (nzCell < 0 || nzCell >= gh) continue;
                            for (int dx = -2; dx <= 2; dx++)
                            {
                                int nxCell = gx + dx;
                                if (nxCell < 0 || nxCell >= gw) continue;
                                int other = grid[nzCell * gw + nxCell];
                                if (other >= 0)
                                {
                                    float ex = res[other].Item1 - nx, ez = res[other].Item2 - nz;
                                    if (ex * ex + ez * ez < r2) { ok = false; break; }
                                }
                            }
                        }
                        if (ok) { AddPt(nx, nz); placed = true; break; }
                    }
                    if (!placed) active.RemoveAt(ai);
                }
                break;
            }
            default: // Clustered (FBM noise modulated)
            {
                float min2 = opt.MinSpacing * opt.MinSpacing;
                int attempts = Math.Max(target * 8, 128);
                for (int a = 0; a < attempts && res.Count < target; a++)
                {
                    float x = opt.AreaMinX + rng.Next01() * w;
                    float z = opt.AreaMinZ + rng.Next01() * d;
                    float n = Fbm(x * opt.ClusterScale, z * opt.ClusterScale, opt.Seed);
                    if (n < opt.ClusterThreshold || rng.Next01() > n) continue;
                    if (min2 > 0 && TooClose(res, x, z, min2)) continue;
                    res.Add((x, z));
                }
                break;
            }
        }
        return res;
    }

    static bool TooClose(List<(float X, float Z)> pts, float x, float z, float min2)
    {
        for (int i = 0; i < pts.Count; i++)
        {
            float dx = pts[i].X - x, dz = pts[i].Z - z;
            if (dx * dx + dz * dz < min2) return true;
        }
        return false;
    }

    /// <summary>Populate a single instanced node in `scene`.</summary>
    public static Node Populate(Scene scene, Geometry geometry, Material material, ProceduralScatterOptions opt,
        Func<float, float, ScatterSurface>? sampleSurface = null, Node? parent = null, string name = "instances", int[]? palette = null)
    {
        var mats = GenerateTransforms(opt, sampleSurface);
        int[]? colors = MakeColors(mats.Length, opt.Seed, palette);
        var n = scene.CreateNode(parent, name);
        n.Pickable = false;
        n.InstancedMesh = new InstancedMesh(geometry, material, mats, colors);
        return n;
    }

    /// <summary>Populate spatially chunked instanced nodes so off-screen chunks frustum-cull cleanly.</summary>
    public static List<Node> PopulateChunked(Scene scene, Geometry geometry, Material material, ProceduralScatterOptions opt,
        Func<float, float, ScatterSurface>? sampleSurface = null, Node? parent = null, string namePrefix = "chunk", int[]? palette = null)
    {
        var mats = GenerateTransforms(opt, sampleSurface);
        int gx = Math.Max(1, opt.ChunkGridX), gz = Math.Max(1, opt.ChunkGridZ);
        var buckets = new List<Matrix4>[gx * gz];
        float w = MathF.Max(0.01f, opt.AreaMaxX - opt.AreaMinX);
        float d = MathF.Max(0.01f, opt.AreaMaxZ - opt.AreaMinZ);
        for (int i = 0; i < mats.Length; i++)
        {
            int cx = Math.Clamp((int)((mats[i].M03 - opt.AreaMinX) / w * gx), 0, gx - 1);
            int cz = Math.Clamp((int)((mats[i].M23 - opt.AreaMinZ) / d * gz), 0, gz - 1);
            int b = cz * gx + cx;
            buckets[b] ??= new List<Matrix4>();
            buckets[b].Add(mats[i]);
        }
        var nodes = new List<Node>();
        for (int b = 0; b < buckets.Length; b++)
        {
            if (buckets[b] == null || buckets[b].Count == 0) continue;
            var arr = buckets[b].ToArray();
            int[]? cols = MakeColors(arr.Length, opt.Seed + b * 31, palette);
            var n = scene.CreateNode(parent, namePrefix + "_" + b);
            n.Pickable = false;
            n.InstancedMesh = new InstancedMesh(geometry, material, arr, cols);
            nodes.Add(n);
        }
        return nodes;
    }

    static int[]? MakeColors(int count, int seed, int[]? palette)
    {
        if (palette == null || palette.Length == 0 || count == 0) return null;
        var rng = new Rng(seed ^ 0x2F6E2B1);
        var cols = new int[count];
        for (int i = 0; i < count; i++) cols[i] = unchecked((int)0xFF000000) | (palette[(int)(rng.NextU32() % (uint)palette.Length)] & 0xFFFFFF);
        return cols;
    }
}

public sealed partial class Scene
{
    /// <summary>Create spatially chunked procedurally instanced props/foliage (ThreeNet 0.16.0).</summary>
    public List<Node> AddProceduralInstances(Geometry geometry, Material material, ProceduralScatterOptions options,
        Func<float, float, ScatterSurface>? sampleSurface = null, Node? parent = null, string namePrefix = "inst", int[]? palette = null) =>
        ProceduralInstancer.PopulateChunked(this, geometry, material, options, sampleSurface, parent, namePrefix, palette);
}
