// Buitenzorg.Three -- Real-time planar reflections adopted from ThreeNet 0.16.0:
// Householder mirrored view matrix, world-space mirror clip plane so geometry
// behind/below the reflector never leaks, CW winding inversion (FrontCw), and
// projective reflection sampling with optional water ripple distortion.

using System;
using Buitenzorg.Graphics3D;

namespace Buitenzorg.Three;

/// <summary>
/// A real-time planar reflection plane attached to a scene <see cref="Node"/>
/// (mirror, calm pond, polished floor). Re-renders the scene from the mirrored
/// camera viewpoint so objects outside the main screen frustum still reflect
/// accurately. API mirrors ThreeNet 0.16.0 <c>PlanarReflection</c>.
/// </summary>
public struct PlanarReflection
{
    /// <summary>Plane normal in local space (+Y for horizontal XZ water/floors, +Z for Geometry.Plane).</summary>
    public Vector3 Normal;
    /// <summary>Reflection target resolution relative to the main render size (0.25 to 1.0).</summary>
    public float ResolutionScale;
    /// <summary>Reflection brightness/blend multiplier (0 to 1).</summary>
    public float Intensity;
    /// <summary>Horizontal water ripple distortion amplitude (0 for crisp mirror, 0.008..0.03 for calm water).</summary>
    public float Distortion;
    /// <summary>Small normal-direction clip bias preventing shoreline reflection seams.</summary>
    public float ClipBias;
    /// <summary>Surface roughness above which reflections soften/fade.</summary>
    public float MaxRoughness;
    /// <summary>Tint color multiplied with the reflected image (0xRRGGBB, e.g. 0xC8E8E0 for water).</summary>
    public int TintColor;
    public bool Enabled;

    public static PlanarReflection Default => new PlanarReflection
    {
        Normal = Vector3.UnitY,
        ResolutionScale = 0.5f,
        Intensity = 0.78f,
        Distortion = 0.012f,
        ClipBias = 0.02f,
        MaxRoughness = 0.45f,
        TintColor = 0xD2EAE4,
        Enabled = true,
    };

    /// <summary>Horizontal calm-water or showroom-floor reflector (local +Y normal).</summary>
    public static PlanarReflection Horizontal(float intensity = 0.78f, float resolutionScale = 0.5f, float distortion = 0.012f)
    {
        var r = Default;
        r.Normal = Vector3.UnitY;
        r.Intensity = Math.Clamp(intensity, 0f, 1f);
        r.ResolutionScale = Math.Clamp(resolutionScale, 0.25f, 1f);
        r.Distortion = Math.Clamp(distortion, 0f, 0.08f);
        return r;
    }

    /// <summary>Mirror plane aligned with local +Z (matches <see cref="Geometry.Plane"/>).</summary>
    public static PlanarReflection PlaneZ(float intensity = 0.85f, float resolutionScale = 0.5f, float distortion = 0f)
    {
        var r = Default;
        r.Normal = Vector3.UnitZ;
        r.Intensity = Math.Clamp(intensity, 0f, 1f);
        r.ResolutionScale = Math.Clamp(resolutionScale, 0.25f, 1f);
        r.Distortion = Math.Clamp(distortion, 0f, 0.08f);
        r.TintColor = 0xEAF6F2;
        return r;
    }

    /// <summary>Compute world-space unit normal and plane offset d (dot(n, p) + d = 0) for `node`.</summary>
    public (Vector3 WorldNormal, float PlaneD) WorldPlane(Node node)
    {
        var wn = Vector3.Normalize(node.WorldMatrix.TransformDirection(Normal));
        if (wn.Length() < 0.5f) wn = Vector3.UnitY;
        float d = -Vector3.Dot(wn, node.WorldPosition);
        return (wn, d);
    }

    /// <summary>Householder reflection matrix across `node`'s world reflection plane.</summary>
    public Matrix4 ReflectionMatrix(Node node)
    {
        var (wn, d) = WorldPlane(node);
        return Matrix4.Reflection(wn, d);
    }
}

public sealed partial class Node
{
    /// <summary>Optional real-time planar reflector attached to this mesh node (ThreeNet 0.16.0).</summary>
    public PlanarReflection? PlanarReflection;
}

public sealed partial class Scene
{
    /// <summary>Add a mesh node configured as a real-time planar reflector (calm pond, mirror, polished floor).</summary>
    public Node AddPlanarReflector(Geometry geometry, Material material, PlanarReflection reflection, Node? parent = null, string name = "reflector")
    {
        var n = AddMesh(geometry, material, parent, name);
        n.PlanarReflection = reflection;
        return n;
    }
}
