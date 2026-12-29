// Buitenzorg.Graphics3D -- the low-level 3D API (G3): render contexts with a
// depth buffer, vertex/index buffers (Mesh3D), textures, matrices, lights.
// Every draw goes to the kernel's rasterizer through the GFX3D syscall (56):
// transform, lighting, clipping, rasterization and texturing run as native
// code there, so a managed app in the interpreter only builds the data and
// issues one call per mesh. The scene graph `Buitenzorg.Three` (BZTHREE.DLL)
// sits on top of this.
//
// Off the device (`dotnet App.dll`) the natives do not bind and a small
// managed rasterizer stands in (unlit, untextured, depth-tested), so apps and
// their self-tests run anywhere; Device3D.IsSimulated says which one draws.
//
// Conventions: right-handed, +Y up, the camera looks down -Z; matrices are
// row-major and multiply column vectors (translation in M03, M13, M23); clip
// space is OpenGL's; counter-clockwise triangles face the viewer.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Buitenzorg.Graphics3D;

internal static class G3dNative
{
    [DllImport("buitenzorg")] internal static extern int G3dCreate(int width, int height);
    [DllImport("buitenzorg")] internal static extern int G3dFree(int id);
    [DllImport("buitenzorg")] internal static extern int G3dClear(int context, int color, int bits);
    [DllImport("buitenzorg")] internal static extern int G3dMesh(float[] vertices, int[]? colors, int[] indices);
    [DllImport("buitenzorg")] internal static extern int G3dTexture(int width, int height, int[] pixels);
    [DllImport("buitenzorg")] internal static extern int G3dLights(int context, float[] block);
    [DllImport("buitenzorg")] internal static extern long G3dDraw(int context, int mesh, int texture, int flags, int color, float[] matrices);
    [DllImport("buitenzorg")] internal static extern int G3dPresent(int context, int window, int x, int y);
    [DllImport("buitenzorg")] internal static extern int G3dReadPixel(int context, int x, int y);
    [DllImport("buitenzorg")] internal static extern int G3dRead(int context, int[] pixels);
    [DllImport("buitenzorg")] internal static extern int G3dInfo(int context);
    [DllImport("buitenzorg")] internal static extern int G3dClearSky(int context, int bits, float[] skyParams);
    [DllImport("buitenzorg")] internal static extern int G3dClipPlane(int context, int enabled, float[] plane4);
    [DllImport("buitenzorg")] internal static extern int G3dShadow(int context, int mode, int size, int softness, int bias, float[] lightVp);
    [DllImport("buitenzorg")] internal static extern int G3dCopyToTex(int context, int existingTex, int rippleAmp, int ripplePhase);
    [DllImport("buitenzorg")] internal static extern int G3dPostProcess(int context, float[] postParams);
    [DllImport("buitenzorg")] internal static extern long G3dDrawInstanced(int context, int mesh, int texture, int flags, int color, float[] viewProj16, float[] instanceMatrices, int[]? instanceColors);

    static int _mode; // 0 unknown, 1 kernel, 2 simulated

    /// <summary>True when the natives are missing (off the device).</summary>
    internal static bool Simulated
    {
        get
        {
            if (_mode == 0)
            {
                try { G3dFree(0); _mode = 1; }
                catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _mode = 2; }
            }
            return _mode == 2;
        }
    }
}

/// <summary>A 3-component vector.</summary>
public struct Vector3
{
    public float X, Y, Z;
    public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }

    public static Vector3 Zero => new Vector3(0, 0, 0);
    public static Vector3 One => new Vector3(1, 1, 1);
    public static Vector3 UnitX => new Vector3(1, 0, 0);
    public static Vector3 UnitY => new Vector3(0, 1, 0);
    public static Vector3 UnitZ => new Vector3(0, 0, 1);

    public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vector3 operator -(Vector3 a) => new Vector3(-a.X, -a.Y, -a.Z);
    public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.X * s, a.Y * s, a.Z * s);
    public static Vector3 operator *(float s, Vector3 a) => new Vector3(a.X * s, a.Y * s, a.Z * s);

    public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public float Length() => MathF.Sqrt(X * X + Y * Y + Z * Z);
    public static float Distance(Vector3 a, Vector3 b) => (a - b).Length();
    public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * t;

    public static Vector3 Normalize(Vector3 v)
    {
        float l = v.Length();
        return l > 1e-12f ? v * (1f / l) : Zero;
    }

    public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
}

/// <summary>A row-major 4x4 matrix for column vectors (translation in M03, M13, M23).</summary>
public struct Matrix4
{
    public float M00, M01, M02, M03;
    public float M10, M11, M12, M13;
    public float M20, M21, M22, M23;
    public float M30, M31, M32, M33;

    public static Matrix4 Identity => new Matrix4 { M00 = 1, M11 = 1, M22 = 1, M33 = 1 };

    public static Matrix4 Translation(Vector3 t)
    {
        var m = Identity;
        m.M03 = t.X; m.M13 = t.Y; m.M23 = t.Z;
        return m;
    }

    public static Matrix4 Scaling(Vector3 s) => new Matrix4 { M00 = s.X, M11 = s.Y, M22 = s.Z, M33 = 1 };

    public static Matrix4 RotationX(float a)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new Matrix4 { M00 = 1, M11 = c, M12 = -s, M21 = s, M22 = c, M33 = 1 };
    }

    public static Matrix4 RotationY(float a)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new Matrix4 { M00 = c, M02 = s, M11 = 1, M20 = -s, M22 = c, M33 = 1 };
    }

    public static Matrix4 RotationZ(float a)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new Matrix4 { M00 = c, M01 = -s, M10 = s, M11 = c, M22 = 1, M33 = 1 };
    }

    /// <summary>Euler angles applied in the order Y, X, Z (three.js / ThreeNet "YXZ").</summary>
    public static Matrix4 RotationYXZ(Vector3 euler) => RotationY(euler.Y) * RotationX(euler.X) * RotationZ(euler.Z);

    /// <summary>Translation * rotation (YXZ Euler) * scale.</summary>
    public static Matrix4 Compose(Vector3 position, Vector3 euler, Vector3 scale) =>
        Translation(position) * RotationYXZ(euler) * Scaling(scale);

    /// <summary>OpenGL-style perspective projection; fovY in radians.</summary>
    public static Matrix4 Perspective(float fovY, float aspect, float near, float far)
    {
        float f = 1f / MathF.Tan(fovY / 2);
        return new Matrix4
        {
            M00 = f / aspect,
            M11 = f,
            M22 = (far + near) / (near - far),
            M23 = 2 * far * near / (near - far),
            M32 = -1,
        };
    }

    /// <summary>Orthographic projection showing `height` units vertically.</summary>
    public static Matrix4 Orthographic(float height, float aspect, float near, float far)
    {
        float h = height / 2, w = h * aspect;
        return new Matrix4 { M00 = 1 / w, M11 = 1 / h, M22 = -2 / (far - near), M23 = -(far + near) / (far - near), M33 = 1 };
    }

    /// <summary>A view matrix: the camera at `eye` looking at `target`.</summary>
    public static Matrix4 LookAt(Vector3 eye, Vector3 target, Vector3 up)
    {
        var z = Vector3.Normalize(eye - target);
        var x = Vector3.Normalize(Vector3.Cross(up, z));
        if (x.Length() < 0.5f) x = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, z));
        var y = Vector3.Cross(z, x);
        return new Matrix4
        {
            M00 = x.X, M01 = x.Y, M02 = x.Z, M03 = -Vector3.Dot(x, eye),
            M10 = y.X, M11 = y.Y, M12 = y.Z, M13 = -Vector3.Dot(y, eye),
            M20 = z.X, M21 = z.Y, M22 = z.Z, M23 = -Vector3.Dot(z, eye),
            M33 = 1,
        };
    }

    public static Matrix4 operator *(Matrix4 a, Matrix4 b)
    {
        Matrix4 r;
        r.M00 = a.M00 * b.M00 + a.M01 * b.M10 + a.M02 * b.M20 + a.M03 * b.M30;
        r.M01 = a.M00 * b.M01 + a.M01 * b.M11 + a.M02 * b.M21 + a.M03 * b.M31;
        r.M02 = a.M00 * b.M02 + a.M01 * b.M12 + a.M02 * b.M22 + a.M03 * b.M32;
        r.M03 = a.M00 * b.M03 + a.M01 * b.M13 + a.M02 * b.M23 + a.M03 * b.M33;
        r.M10 = a.M10 * b.M00 + a.M11 * b.M10 + a.M12 * b.M20 + a.M13 * b.M30;
        r.M11 = a.M10 * b.M01 + a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31;
        r.M12 = a.M10 * b.M02 + a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32;
        r.M13 = a.M10 * b.M03 + a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33;
        r.M20 = a.M20 * b.M00 + a.M21 * b.M10 + a.M22 * b.M20 + a.M23 * b.M30;
        r.M21 = a.M20 * b.M01 + a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31;
        r.M22 = a.M20 * b.M02 + a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32;
        r.M23 = a.M20 * b.M03 + a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33;
        r.M30 = a.M30 * b.M00 + a.M31 * b.M10 + a.M32 * b.M20 + a.M33 * b.M30;
        r.M31 = a.M30 * b.M01 + a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31;
        r.M32 = a.M30 * b.M02 + a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32;
        r.M33 = a.M30 * b.M03 + a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33;
        return r;
    }

    /// <summary>The point p transformed (with the perspective divide).</summary>
    public Vector3 TransformPoint(Vector3 p)
    {
        float x = M00 * p.X + M01 * p.Y + M02 * p.Z + M03;
        float y = M10 * p.X + M11 * p.Y + M12 * p.Z + M13;
        float z = M20 * p.X + M21 * p.Y + M22 * p.Z + M23;
        float w = M30 * p.X + M31 * p.Y + M32 * p.Z + M33;
        return w != 0 && w != 1 ? new Vector3(x / w, y / w, z / w) : new Vector3(x, y, z);
    }

    /// <summary>The direction d transformed (no translation).</summary>
    public Vector3 TransformDirection(Vector3 d) =>
        new Vector3(M00 * d.X + M01 * d.Y + M02 * d.Z, M10 * d.X + M11 * d.Y + M12 * d.Z, M20 * d.X + M21 * d.Y + M22 * d.Z);

    public Vector3 Translation3 => new Vector3(M03, M13, M23);

    /// <summary>The inverse of an affine matrix (rotation, uniform or not scale, translation).</summary>
    public Matrix4 InvertAffine()
    {
        float a = M00, b = M01, c = M02, d = M10, e = M11, f = M12, g = M20, h = M21, i = M22;
        float A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g;
        float det = a * A + b * B + c * C;
        if (MathF.Abs(det) < 1e-20f) return Identity;
        float k = 1 / det;
        var r = new Matrix4
        {
            M00 = A * k, M01 = -(b * i - c * h) * k, M02 = (b * f - c * e) * k,
            M10 = B * k, M11 = (a * i - c * g) * k, M12 = -(a * f - c * d) * k,
            M20 = C * k, M21 = -(a * h - b * g) * k, M22 = (a * e - b * d) * k,
            M33 = 1,
        };
        r.M03 = -(r.M00 * M03 + r.M01 * M13 + r.M02 * M23);
        r.M13 = -(r.M10 * M03 + r.M11 * M13 + r.M12 * M23);
        r.M23 = -(r.M20 * M03 + r.M21 * M13 + r.M22 * M23);
        return r;
    }

    /// <summary>Householder reflection matrix across plane `dot(normal, p) + d = 0` (unit normal).</summary>
    public static Matrix4 Reflection(Vector3 normal, float d)
    {
        var n = Vector3.Normalize(normal);
        float a = n.X, b = n.Y, c = n.Z;
        return new Matrix4
        {
            M00 = 1 - 2 * a * a, M01 = -2 * a * b, M02 = -2 * a * c, M03 = -2 * a * d,
            M10 = -2 * b * a, M11 = 1 - 2 * b * b, M12 = -2 * b * c, M13 = -2 * b * d,
            M20 = -2 * c * a, M21 = -2 * c * b, M22 = 1 - 2 * c * c, M23 = -2 * c * d,
            M33 = 1,
        };
    }

    internal void CopyTo(float[] d, int o)
    {
        d[o] = M00; d[o + 1] = M01; d[o + 2] = M02; d[o + 3] = M03;
        d[o + 4] = M10; d[o + 5] = M11; d[o + 6] = M12; d[o + 7] = M13;
        d[o + 8] = M20; d[o + 9] = M21; d[o + 10] = M22; d[o + 11] = M23;
        d[o + 12] = M30; d[o + 13] = M31; d[o + 14] = M32; d[o + 15] = M33;
    }
}

/// <summary>How a draw is shaded and blended (bz-abi gfx3d_flags).</summary>
[Flags]
public enum DrawFlags
{
    Unlit = 0,
    Lambert = 1,
    Phong = 2,
    /// <summary>Metallic-roughness PBR (roughness in bits 8..15, metallic in bits 16..23).</summary>
    Pbr = 3,
    DoubleSided = 4,
    Wireframe = 8,
    NoDepthTest = 16,
    NoDepthWrite = 32,
    Blend = 64,
    /// <summary>Additive glow blending (fire, sparks, particles).</summary>
    Additive = 128,
    /// <summary>Cel-shaded quantized diffuse bands + subtle grazing rim.</summary>
    Toon = 1 << 24,
    /// <summary>Perspective-correct 2x2 bilinear texture sampling.</summary>
    FilterLinear = 1 << 25,
    /// <summary>Clockwise front-face winding (mirrored planar reflection pass).</summary>
    FrontCw = 1 << 26,
    /// <summary>Sample the context's directional shadow map (PCF soft shadows).</summary>
    ReceiveShadow = 1 << 27,
    /// <summary>Polygon depth bias toward the camera (decals).</summary>
    DepthBias = 1 << 28,
}

/// <summary>One light for <see cref="Lighting"/>.</summary>
public struct LightSource
{
    /// <summary>0 directional, 1 point, 2 spot, 3 hemisphere.</summary>
    public int Kind;
    public bool IsPoint { get => Kind == 1; set => Kind = value ? 1 : 0; }
    /// <summary>Directional: travel direction. Point/Spot: position. Hemisphere: sky RGB (0..1).</summary>
    public Vector3 Vector;
    /// <summary>Spot: unit direction the cone points.</summary>
    public Vector3 SpotDirection;
    /// <summary>0xRRGGBB (Hemisphere: sky color).</summary>
    public int Color;
    /// <summary>Hemisphere: ground color 0xRRGGBB.</summary>
    public int GroundColor;
    public float Intensity;
    /// <summary>Point/Spot lights: distance where the light fades out (0 = never).</summary>
    public float Range;
    /// <summary>Spot light inner/outer cone half angles in radians.</summary>
    public float InnerAngle, OuterAngle;

    public static LightSource Directional(Vector3 direction, int color = 0xFFFFFF, float intensity = 1f) =>
        new LightSource { Kind = 0, Vector = direction, Color = color, Intensity = intensity };

    public static LightSource Point(Vector3 position, int color = 0xFFFFFF, float intensity = 1f, float range = 0) =>
        new LightSource { Kind = 1, Vector = position, Color = color, Intensity = intensity, Range = range };

    public static LightSource Spot(Vector3 position, Vector3 direction, int color = 0xFFFFFF, float intensity = 1f, float range = 0, float innerAngle = 0.35f, float outerAngle = 0.6f) =>
        new LightSource { Kind = 2, Vector = position, SpotDirection = Vector3.Normalize(direction), Color = color, Intensity = intensity, Range = range, InnerAngle = innerAngle, OuterAngle = outerAngle };

    public static LightSource Hemisphere(int skyColor, int groundColor, float intensity = 0.5f) =>
        new LightSource { Kind = 3, Color = skyColor, GroundColor = groundColor, Intensity = intensity };
}

/// <summary>Ambient light, up to 16 light slots (directional/point/spot/hemisphere), fog and eye.</summary>
public sealed class Lighting
{
    public const int MaxLights = 12;
    public int AmbientColor = 0xFFFFFF;
    public float AmbientIntensity = 0.3f;
    public Vector3 Eye = new Vector3(0, 0, 10);
    public int FogColor;
    /// <summary>Fog is off unless FogEnd &gt; FogStart (distances from the eye).</summary>
    public float FogStart, FogEnd;
    public readonly List<LightSource> Lights = new List<LightSource>();

    static float Ch(int c, int shift) => ((c >> shift) & 0xFF) / 255f;

    internal float[] ToBlock()
    {
        var slots = new List<float>();
        int slotCount = 0;
        for (int i = 0; i < Lights.Count && slotCount < 16; i++)
        {
            var l = Lights[i];
            if (l.Kind == 2 && slotCount + 2 > 16) break;
            if (l.Kind == 3)
            {
                // Hemisphere: kind=3, sky rgb, ground rgb, intensity
                slots.Add(3f);
                slots.Add(Ch(l.Color, 16)); slots.Add(Ch(l.Color, 8)); slots.Add(Ch(l.Color, 0));
                slots.Add(Ch(l.GroundColor, 16)); slots.Add(Ch(l.GroundColor, 8)); slots.Add(Ch(l.GroundColor, 0));
                slots.Add(l.Intensity);
                slotCount++;
            }
            else
            {
                slots.Add(l.Kind);
                slots.Add(l.Vector.X); slots.Add(l.Vector.Y); slots.Add(l.Vector.Z);
                slots.Add(Ch(l.Color, 16) * l.Intensity); slots.Add(Ch(l.Color, 8) * l.Intensity); slots.Add(Ch(l.Color, 0) * l.Intensity);
                slots.Add(l.Range);
                slotCount++;
                if (l.Kind == 2)
                {
                    var d = Vector3.Normalize(l.SpotDirection);
                    slots.Add(4f);
                    slots.Add(d.X); slots.Add(d.Y); slots.Add(d.Z);
                    slots.Add(MathF.Cos(l.InnerAngle));
                    slots.Add(MathF.Cos(l.OuterAngle));
                    slots.Add(0f); slots.Add(0f);
                    slotCount++;
                }
            }
        }
        var b = new float[12 + slots.Count];
        b[0] = Ch(AmbientColor, 16) * AmbientIntensity; b[1] = Ch(AmbientColor, 8) * AmbientIntensity; b[2] = Ch(AmbientColor, 0) * AmbientIntensity;
        b[3] = Eye.X; b[4] = Eye.Y; b[5] = Eye.Z;
        b[6] = Ch(FogColor, 16); b[7] = Ch(FogColor, 8); b[8] = Ch(FogColor, 0);
        b[9] = FogStart; b[10] = FogEnd; b[11] = slotCount;
        slots.CopyTo(b, 12);
        return b;
    }
}

/// <summary>What one draw produced.</summary>
public struct DrawStats
{
    public int Triangles, Pixels;
    public override string ToString() => Triangles + " segitiga, " + Pixels + " piksel";
}

/// <summary>A vertex + index buffer. Vertices: 8 floats each (x, y, z, nx, ny, nz, u, v).</summary>
public sealed class Mesh3D : IDisposable
{
    internal int Id;
    public int VertexCount { get; }
    public int TriangleCount { get; }
    // kept for the simulated rasterizer
    internal readonly float[] Vertices;
    internal readonly int[]? Colors;
    internal readonly int[] Indices;

    public Mesh3D(float[] vertices, int[] indices, int[]? colors = null)
    {
        if (vertices.Length < 8 || vertices.Length % 8 != 0) throw new ArgumentException("8 floats per vertex", nameof(vertices));
        if (indices.Length % 3 != 0) throw new ArgumentException("whole triangles only", nameof(indices));
        VertexCount = vertices.Length / 8;
        TriangleCount = indices.Length / 3;
        Vertices = vertices; Colors = colors; Indices = indices;
        if (!G3dNative.Simulated)
        {
            Id = G3dNative.G3dMesh(vertices, colors, indices);
            if (Id <= 0) throw new InvalidOperationException("Buitenzorg.Graphics3D: the mesh was refused (too big, or the 3D memory budget is used up)");
        }
    }

    public void Dispose()
    {
        if (Id > 0) G3dNative.G3dFree(Id);
        Id = 0;
    }
}

/// <summary>A texture of 0xAARRGGBB pixels (alpha 0 = cut out).</summary>
public sealed class Texture3D : IDisposable
{
    internal int Id;
    public int Width { get; }
    public int Height { get; }

    internal Texture3D(int id, int width, int height)
    {
        Id = id; Width = width; Height = height;
    }

    public Texture3D(int width, int height, int[] pixels)
    {
        if (width <= 0 || height <= 0 || width > 1024 || height > 1024 || pixels.Length < width * height)
            throw new ArgumentException("texture size 1..1024 and w*h pixels");
        Width = width; Height = height;
        if (!G3dNative.Simulated)
        {
            Id = G3dNative.G3dTexture(width, height, pixels);
            if (Id <= 0) throw new InvalidOperationException("Buitenzorg.Graphics3D: the texture was refused (3D memory budget)");
        }
    }

    public void Dispose()
    {
        if (Id > 0) G3dNative.G3dFree(Id);
        Id = 0;
    }
}

/// <summary>A render context: a color buffer and a depth buffer the kernel draws into.</summary>
public sealed class Device3D : IDisposable
{
    int _id;
    readonly float[] _mats = new float[32];
    readonly SimRaster? _sim;

    public int Width { get; }
    public int Height { get; }
    /// <summary>True off the device: a managed stand-in rasterizer draws (unlit, untextured).</summary>
    public bool IsSimulated => _sim != null;

    /// <summary>True when the host GPU draws (virtio-gpu 3D / virgl), false for the kernel's software rasterizer.</summary>
    public bool IsGpu => _sim == null && G3dNative.G3dInfo(_id) == 1;

    /// <summary>Who draws: "GPU (virgl)", "kernel rasterizer" or "simulated".</summary>
    public string Backend => _sim != null ? "simulated" : IsGpu ? "GPU (virgl)" : "kernel rasterizer";
    public DrawStats LastFrame;

    public Device3D(int width, int height)
    {
        if (width <= 0 || height <= 0 || width > 1024 || height > 1024) throw new ArgumentException("size 1..1024");
        Width = width; Height = height;
        if (G3dNative.Simulated) _sim = new SimRaster(width, height);
        else
        {
            _id = G3dNative.G3dCreate(width, height);
            if (_id <= 0) throw new InvalidOperationException("Buitenzorg.Graphics3D: no render context (3D memory budget used up?)");
        }
    }

    /// <summary>Fill the color buffer with 0xRRGGBB and reset the depth buffer.</summary>
    public void Clear(int color, bool depth = true)
    {
        LastFrame = default;
        if (_sim != null) { _sim.Clear(color, depth); return; }
        G3dNative.G3dClear(_id, color, 1 | (depth ? 2 : 0));
    }

    /// <summary>Fill the background with a procedural atmospheric sky dome (zenith -> horizon -> ground + sun).</summary>
    public void ClearSky(int zenithColor, int horizonColor, int groundColor, Vector3 sunDir, int sunColor, float sunSize,
        Vector3 camRight, Vector3 camUp, Vector3 camForward, float tanHalfFov, float aspect, bool depth = true)
    {
        LastFrame = default;
        if (_sim != null)
        {
            _sim.ClearSky(zenithColor, horizonColor, groundColor, depth);
            return;
        }
        static float C(int rgb, int sh) => ((rgb >> sh) & 0xFF) / 255f;
        var sd = Vector3.Normalize(sunDir);
        var p = new float[27];
        p[0] = C(zenithColor, 16); p[1] = C(zenithColor, 8); p[2] = C(zenithColor, 0);
        p[3] = C(horizonColor, 16); p[4] = C(horizonColor, 8); p[5] = C(horizonColor, 0);
        p[6] = C(groundColor, 16); p[7] = C(groundColor, 8); p[8] = C(groundColor, 0);
        p[9] = sd.X; p[10] = sd.Y; p[11] = sd.Z;
        p[12] = C(sunColor, 16); p[13] = C(sunColor, 8); p[14] = C(sunColor, 0);
        p[15] = sunSize;
        p[16] = camRight.X; p[17] = camRight.Y; p[18] = camRight.Z;
        p[19] = camUp.X; p[20] = camUp.Y; p[21] = camUp.Z;
        p[22] = camForward.X; p[23] = camForward.Y; p[24] = camForward.Z;
        p[25] = tanHalfFov; p[26] = aspect;
        try { G3dNative.G3dClearSky(_id, 1 | (depth ? 2 : 0), p); }
        catch (EntryPointNotFoundException) { G3dNative.G3dClear(_id, zenithColor, 1 | (depth ? 2 : 0)); }
    }

    /// <summary>Set or disable a world-space user clip plane: keeps points where dot(normal, p) + d >= 0.</summary>
    public void SetClipPlane(bool enabled, Vector3 normal = default, float d = 0)
    {
        if (_sim != null) return;
        var n = enabled ? Vector3.Normalize(normal) : Vector3.UnitY;
        try { G3dNative.G3dClipPlane(_id, enabled ? 1 : 0, new float[] { n.X, n.Y, n.Z, d }); }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>Begin a directional shadow map depth pass on this context.</summary>
    public bool BeginShadowPass(int mapSize, int softness, int bias1e4, Matrix4 lightViewProj)
    {
        if (_sim != null) return false;
        var vp = new float[16];
        lightViewProj.CopyTo(vp, 0);
        try { return G3dNative.G3dShadow(_id, 1, mapSize, softness, bias1e4, vp) == 0; }
        catch (EntryPointNotFoundException) { return false; }
    }

    /// <summary>Finish the shadow depth pass and keep the shadow map bound for subsequent ReceiveShadow draws.</summary>
    public void EndShadowPass()
    {
        if (_sim != null) return;
        try { G3dNative.G3dShadow(_id, 2, 0, 0, 0, Array.Empty<float>()); }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>Disable shadow sampling on this context.</summary>
    public void DisableShadows()
    {
        if (_sim != null) return;
        try { G3dNative.G3dShadow(_id, 0, 0, 0, 0, Array.Empty<float>()); }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>Copy this context's color buffer directly into a kernel Texture3D (reusing `existing` if non-null),
    /// with optional water ripple distortion for real-time planar reflections.</summary>
    public Texture3D? CopyToTexture(Texture3D? existing = null, float rippleAmplitude = 0f, float ripplePhaseRad = 0f)
    {
        if (_sim != null) return existing ?? new Texture3D(0, Width, Height);
        int amp = Math.Clamp((int)(rippleAmplitude * 1000f), 0, 80);
        int phase = (int)(ripplePhaseRad * 1000f);
        try
        {
            int tid = G3dNative.G3dCopyToTex(_id, existing?.Id ?? 0, amp, phase);
            if (tid <= 0) return existing;
            if (existing != null && existing.Id == tid) return existing;
            return new Texture3D(tid, Width, Height);
        }
        catch (EntryPointNotFoundException) { return existing; }
    }

    /// <summary>Run the native post-processing stack (SSAO, Bloom, ToneMap, ColorGrade, ChromaticAberration, Vignette, FXAA).</summary>
    public void PostProcess(int flags, float exposure = 1f, int toneMap = 2, float bloomThreshold = 0.78f, float bloomIntensity = 0.35f,
        float ssaoRadius = 4f, float ssaoIntensity = 0.55f, float vignette = 0.2f, float vignetteSoftness = 0.5f,
        float saturation = 1f, float contrast = 1f, float chromaticAberration = 0f)
    {
        if (flags == 0 || _sim != null) return;
        var p = new float[16];
        p[0] = flags;
        p[1] = exposure;
        p[2] = toneMap;
        p[3] = bloomThreshold;
        p[4] = bloomIntensity;
        p[5] = ssaoRadius;
        p[6] = ssaoIntensity;
        p[7] = vignette;
        p[8] = vignetteSoftness;
        p[9] = saturation;
        p[10] = contrast;
        p[11] = chromaticAberration;
        try { G3dNative.G3dPostProcess(_id, p); }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>Draw many instances of `mesh` in a single kernel call (procedural instancing).</summary>
    public DrawStats DrawInstanced(Mesh3D mesh, Texture3D? texture, Matrix4[] models, Matrix4 viewProjection,
        DrawFlags flags = DrawFlags.Lambert, int color = 0xFFFFFF, float opacity = 1f, int param1 = 32, float param2 = 0.5f, int[]? instanceColors = null)
    {
        if (models.Length == 0) return default;
        int a = (int)(Math.Clamp(opacity, 0f, 1f) * 255);
        int argb = (a << 24) | (color & 0xFFFFFF);
        int f = (int)flags | (Math.Clamp(param1, 0, 255) << 8) | (Math.Clamp((int)(param2 * 255), 0, 255) << 16);
        if (_sim != null)
        {
            DrawStats total = default;
            for (int i = 0; i < models.Length; i++)
            {
                int c = instanceColors != null && i < instanceColors.Length ? instanceColors[i] : argb;
                var s = _sim.Draw(mesh, models[i], viewProjection, flags, c);
                total.Triangles += s.Triangles; total.Pixels += s.Pixels;
            }
            LastFrame.Triangles += total.Triangles; LastFrame.Pixels += total.Pixels;
            return total;
        }
        var vp = new float[16];
        viewProjection.CopyTo(vp, 0);
        var packed = new float[models.Length * 16];
        for (int i = 0; i < models.Length; i++) models[i].CopyTo(packed, i * 16);
        long r;
        try { r = G3dNative.G3dDrawInstanced(_id, mesh.Id, texture?.Id ?? 0, f, argb, vp, packed, instanceColors); }
        catch (EntryPointNotFoundException)
        {
            DrawStats total = default;
            for (int i = 0; i < models.Length; i++)
            {
                var s = Draw(mesh, texture, models[i], viewProjection, flags, instanceColors != null && i < instanceColors.Length ? instanceColors[i] & 0xFFFFFF : color, opacity, param1, param2);
                total.Triangles += s.Triangles; total.Pixels += s.Pixels;
            }
            return total;
        }
        var st = r < 0 ? default : new DrawStats { Triangles = (int)(r & 0xFFFFFFFF), Pixels = (int)(r >> 32) };
        LastFrame.Triangles += st.Triangles;
        LastFrame.Pixels += st.Pixels;
        return st;
    }

    public void SetLighting(Lighting l)
    {
        if (_sim == null) G3dNative.G3dLights(_id, l.ToBlock());
    }

    /// <summary>Draw a mesh. color = 0xRRGGBB, opacity 0..1 (with DrawFlags.Blend);
    /// shininess and specular (0..1) apply to Phong.</summary>
    public DrawStats Draw(Mesh3D mesh, Texture3D? texture, Matrix4 model, Matrix4 viewProjection,
        DrawFlags flags = DrawFlags.Lambert, int color = 0xFFFFFF, float opacity = 1f, int shininess = 32, float specular = 0.5f)
    {
        int a = (int)(Math.Clamp(opacity, 0f, 1f) * 255);
        int argb = (a << 24) | (color & 0xFFFFFF);
        int f = (int)flags | (Math.Clamp(shininess, 0, 255) << 8) | (Math.Clamp((int)(specular * 255), 0, 255) << 16);
        DrawStats s;
        if (_sim != null) s = _sim.Draw(mesh, model, viewProjection, flags, argb);
        else
        {
            model.CopyTo(_mats, 0);
            viewProjection.CopyTo(_mats, 16);
            long r = G3dNative.G3dDraw(_id, mesh.Id, texture?.Id ?? 0, f, argb, _mats);
            s = r < 0 ? default : new DrawStats { Triangles = (int)(r & 0xFFFFFFFF), Pixels = (int)(r >> 32) };
        }
        LastFrame.Triangles += s.Triangles;
        LastFrame.Pixels += s.Pixels;
        return s;
    }

    /// <summary>Copy the picture into a window (client coordinates); Window.Present shows it.</summary>
    public bool PresentTo(int windowId, int x, int y)
    {
        if (_sim != null || windowId == 0) return false;
        return G3dNative.G3dPresent(_id, windowId, x, y) == 0;
    }

    public int ReadPixel(int x, int y)
    {
        if (_sim != null) return _sim.Pixel(x, y);
        return G3dNative.G3dReadPixel(_id, x, y);
    }

    /// <summary>The whole picture, 0x00RRGGBB, row by row.</summary>
    public int[] ReadPixels()
    {
        var p = new int[Width * Height];
        if (_sim != null) Array.Copy(_sim.Color, p, p.Length);
        else G3dNative.G3dRead(_id, p);
        return p;
    }

    public void Dispose()
    {
        if (_id > 0) G3dNative.G3dFree(_id);
        _id = 0;
    }
}

/// <summary>The off-device stand-in: unlit, untextured triangles with a depth buffer.</summary>
internal sealed class SimRaster
{
    readonly int _w, _h;
    internal readonly int[] Color;
    readonly float[] _depth;

    internal SimRaster(int w, int h) { _w = w; _h = h; Color = new int[w * h]; _depth = new float[w * h]; Clear(0, true); }

    internal void Clear(int color, bool depth)
    {
        for (int i = 0; i < Color.Length; i++) Color[i] = color & 0xFFFFFF;
        if (depth) for (int i = 0; i < _depth.Length; i++) _depth[i] = float.MaxValue;
    }

    internal void ClearSky(int zenith, int horizon, int ground, bool depth)
    {
        int zr = (zenith >> 16) & 255, zg = (zenith >> 8) & 255, zb = zenith & 255;
        int hr = (horizon >> 16) & 255, hg = (horizon >> 8) & 255, hb = horizon & 255;
        int gr = (ground >> 16) & 255, gg = (ground >> 8) & 255, gb = ground & 255;
        int mid = _h / 2;
        for (int y = 0; y < _h; y++)
        {
            int c;
            if (y <= mid)
            {
                float t = mid > 0 ? (float)y / mid : 0f;
                t *= t;
                c = ((int)(zr + (hr - zr) * t) << 16) | ((int)(zg + (hg - zg) * t) << 8) | (int)(zb + (hb - zb) * t);
            }
            else
            {
                float t = (_h - mid) > 0 ? Math.Min(1f, (float)(y - mid) / (_h - mid) * 2f) : 1f;
                c = ((int)(hr + (gr - hr) * t) << 16) | ((int)(hg + (gg - hg) * t) << 8) | (int)(hb + (gb - hb) * t);
            }
            int row = y * _w;
            for (int x = 0; x < _w; x++) Color[row + x] = c;
        }
        if (depth) for (int i = 0; i < _depth.Length; i++) _depth[i] = float.MaxValue;
    }

    static float Min3(float a, float b, float c) => MathF.Min(a, MathF.Min(b, c));
    static float Max3(float a, float b, float c) => MathF.Max(a, MathF.Max(b, c));

    int Line(float x0, float y0, float x1, float y1, int col)
    {
        float dx = x1 - x0, dy = y1 - y0;
        int steps = (int)MathF.Max(MathF.Abs(dx), MathF.Abs(dy)) + 1, n = 0;
        for (int k = 0; k <= steps && k < 4096; k++)
        {
            int x = (int)(x0 + dx * k / steps), y = (int)(y0 + dy * k / steps);
            if (x < 0 || y < 0 || x >= _w || y >= _h) continue;
            Color[y * _w + x] = col & 0xFFFFFF;
            n++;
        }
        return n;
    }

    internal int Pixel(int x, int y) => x < 0 || y < 0 || x >= _w || y >= _h ? -1 : Color[y * _w + x];

    internal DrawStats Draw(Mesh3D m, Matrix4 model, Matrix4 vp, DrawFlags flags, int argb)
    {
        var mvp = vp * model;
        int n = m.VertexCount;
        var sx = new float[n]; var sy = new float[n]; var sz = new float[n]; var ok = new bool[n];
        for (int i = 0; i < n; i++)
        {
            float x = m.Vertices[i * 8], y = m.Vertices[i * 8 + 1], z = m.Vertices[i * 8 + 2];
            float cx = mvp.M00 * x + mvp.M01 * y + mvp.M02 * z + mvp.M03;
            float cy = mvp.M10 * x + mvp.M11 * y + mvp.M12 * z + mvp.M13;
            float cz = mvp.M20 * x + mvp.M21 * y + mvp.M22 * z + mvp.M23;
            float cw = mvp.M30 * x + mvp.M31 * y + mvp.M32 * z + mvp.M33;
            ok[i] = cw > 1e-4f && cz >= -cw;
            if (!ok[i]) continue;
            sx[i] = (cx / cw + 1) * 0.5f * _w;
            sy[i] = (1 - cy / cw) * 0.5f * _h;
            sz[i] = cz / cw;
        }
        var st = new DrawStats();
        for (int t = 0; t + 2 < m.Indices.Length; t += 3)
        {
            int a = m.Indices[t], b = m.Indices[t + 1], c = m.Indices[t + 2];
            if (!ok[a] || !ok[b] || !ok[c]) continue; // no clipping in the stand-in
            float area = (sx[b] - sx[a]) * (sy[c] - sy[a]) - (sx[c] - sx[a]) * (sy[b] - sy[a]);
            if (area == 0 || (area > 0 && (flags & DrawFlags.DoubleSided) == 0)) continue;
            int col = argb;
            if (m.Colors != null && a < m.Colors.Length)
            {
                int vc = m.Colors[a];
                col = (((((col >> 16) & 0xFF) * ((vc >> 16) & 0xFF)) / 255) << 16) | (((((col >> 8) & 0xFF) * ((vc >> 8) & 0xFF)) / 255) << 8) | (((col & 0xFF) * (vc & 0xFF)) / 255);
            }
            if ((flags & DrawFlags.Wireframe) != 0)
            {
                int px = Line(sx[a], sy[a], sx[b], sy[b], col) + Line(sx[b], sy[b], sx[c], sy[c], col) + Line(sx[c], sy[c], sx[a], sy[a], col);
                st.Pixels += px;
                if (px > 0) st.Triangles++;
                continue;
            }
            int x0 = Math.Max(0, (int)MathF.Floor(Min3(sx[a], sx[b], sx[c]))), x1 = Math.Min(_w - 1, (int)MathF.Ceiling(Max3(sx[a], sx[b], sx[c])));
            int y0 = Math.Max(0, (int)MathF.Floor(Min3(sy[a], sy[b], sy[c]))), y1 = Math.Min(_h - 1, (int)MathF.Ceiling(Max3(sy[a], sy[b], sy[c])));
            bool any = false;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((sx[c] - sx[b]) * (py - sy[b]) - (sy[c] - sy[b]) * (px - sx[b])) / area;
                    float w1 = ((sx[a] - sx[c]) * (py - sy[c]) - (sy[a] - sy[c]) * (px - sx[c])) / area;
                    float w2 = 1 - w0 - w1;
                    if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                    float z = w0 * sz[a] + w1 * sz[b] + w2 * sz[c];
                    int i = y * _w + x;
                    if ((flags & DrawFlags.NoDepthTest) == 0 && z >= _depth[i]) continue;
                    Color[i] = col & 0xFFFFFF;
                    if ((flags & DrawFlags.NoDepthWrite) == 0) _depth[i] = z;
                    st.Pixels++;
                    any = true;
                }
            if (any) st.Triangles++;
        }
        return st;
    }
}
