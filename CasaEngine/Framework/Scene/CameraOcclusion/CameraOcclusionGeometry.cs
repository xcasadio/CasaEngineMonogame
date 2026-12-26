using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Scene.CameraOcclusion;

/// <summary>What touched a camera occluder (ADR-0394 D5 to D7).</summary>
[Flags]
public enum CameraOcclusionHit
{
    None = 0,

    /// <summary>The segment from the eye to the aimed point crosses the geometry.</summary>
    Segment = 1,

    /// <summary>The volume of the camera (the eye and its near plane) touches the geometry: the answer is immediate.</summary>
    CameraVolume = 2,
}

/// <summary>
/// The camera side of a camera occlusion test, in world space: the segment from the eye to the aimed point, shortened at the
/// point, and the sphere of the camera volume (ADR-0394 D5, D6).
/// </summary>
public readonly struct CameraOcclusionProbe
{
    public CameraOcclusionProbe(bool hasSegment, Vector3 segmentStart, Vector3 segmentEnd, bool hasSphere, Vector3 sphereCenter, float sphereRadius)
    {
        HasSegment = hasSegment;
        SegmentStart = segmentStart;
        SegmentEnd = segmentEnd;
        HasSphere = hasSphere;
        SphereCenter = sphereCenter;
        SphereRadius = sphereRadius;
    }

    public bool HasSegment { get; }

    public Vector3 SegmentStart { get; }

    public Vector3 SegmentEnd { get; }

    public bool HasSphere { get; }

    public Vector3 SphereCenter { get; }

    public float SphereRadius { get; }

    public bool IsEmpty => !HasSegment && !HasSphere;
}

/// <summary>
/// Pure geometry of the camera occluders (ADR-0394): camera volume, segment and sphere against boxes and triangles. Nothing
/// is allocated.
/// </summary>
public static class CameraOcclusionGeometry
{
    private const float ParallelEpsilon = 1e-9f;

    // Three rays from the eye for the inside test of a closed mesh, skewed off the axes and the diagonals so that a ray from the
    // centre of a box or a symmetric mesh does not run along an edge shared by two triangles; the vote of the three keeps the answer
    // when one of them still does (IsInsideClosedMesh).
    private static readonly Vector3 InsideRayA = Vector3.Normalize(new Vector3(1f, 0.31f, 0.17f));
    private static readonly Vector3 InsideRayB = Vector3.Normalize(new Vector3(-0.23f, 1f, 0.41f));
    private static readonly Vector3 InsideRayC = Vector3.Normalize(new Vector3(0.37f, -0.19f, 1f));

    /// <summary>
    /// The distance from the eye to the farthest of the four corners of the near plane, read from the inverse of
    /// <paramref name="projection"/> (near plane at clip depth 0, as built by <see cref="Matrix.CreatePerspectiveFieldOfView"/>),
    /// so right for an off-centre or stretched picture. 0 when the projection cannot be inverted.
    /// </summary>
    public static float NearPlaneCornerDistance(in Matrix projection)
    {
        Matrix inverse = Matrix.Invert(projection);
        if (!IsFinite(inverse))
        {
            return 0f;
        }

        float farthest = 0f;
        farthest = MathF.Max(farthest, CornerDistance(in inverse, -1f, -1f));
        farthest = MathF.Max(farthest, CornerDistance(in inverse, 1f, -1f));
        farthest = MathF.Max(farthest, CornerDistance(in inverse, -1f, 1f));
        farthest = MathF.Max(farthest, CornerDistance(in inverse, 1f, 1f));
        return farthest;
    }

    /// <summary>
    /// The segment from <paramref name="eye"/> to <paramref name="target"/> without its last <paramref name="clearance"/> world
    /// units (ADR-0394 D5). False when the target is not farther than the clearance: there is no segment.
    /// </summary>
    public static bool TryShortenSegment(Vector3 eye, Vector3 target, float clearance, out Vector3 end)
    {
        Vector3 delta = target - eye;
        float length = delta.Length();
        if (!(length > clearance) || length <= 0f)
        {
            end = eye;
            return false;
        }

        end = target - delta * (clearance / length);
        return true;
    }

    /// <summary>True when the segment from <paramref name="start"/> to <paramref name="end"/> meets the box (slab test).</summary>
    public static bool SegmentIntersectsBox(Vector3 start, Vector3 end, Vector3 min, Vector3 max)
    {
        Vector3 direction = end - start;
        float enter = 0f;
        float exit = 1f;
        return Slab(start.X, direction.X, min.X, max.X, ref enter, ref exit)
            && Slab(start.Y, direction.Y, min.Y, max.Y, ref enter, ref exit)
            && Slab(start.Z, direction.Z, min.Z, max.Z, ref enter, ref exit);
    }

    /// <summary>The squared distance from <paramref name="point"/> to the box; 0 inside.</summary>
    public static float DistanceSquaredToBox(Vector3 point, Vector3 min, Vector3 max)
    {
        Vector3 closest = Vector3.Clamp(point, min, max);
        return Vector3.DistanceSquared(point, closest);
    }

    /// <summary>True when the segment meets the triangle, from either side (Möller–Trumbore).</summary>
    public static bool SegmentIntersectsTriangle(Vector3 start, Vector3 end, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 direction = end - start;
        Vector3 edge1 = b - a;
        Vector3 edge2 = c - a;
        Vector3 p = Vector3.Cross(direction, edge2);
        float determinant = Vector3.Dot(edge1, p);
        if (MathF.Abs(determinant) < ParallelEpsilon)
        {
            return false;
        }

        float inverse = 1f / determinant;
        Vector3 s = start - a;
        float u = Vector3.Dot(s, p) * inverse;
        if (u < 0f || u > 1f)
        {
            return false;
        }

        Vector3 q = Vector3.Cross(s, edge1);
        float v = Vector3.Dot(direction, q) * inverse;
        if (v < 0f || u + v > 1f)
        {
            return false;
        }

        float t = Vector3.Dot(edge2, q) * inverse;
        return t >= 0f && t <= 1f;
    }

    /// <summary>
    /// True when the ray from <paramref name="origin"/> along <paramref name="direction"/> crosses the triangle at a distance
    /// greater than 0, from either side (Möller–Trumbore).
    /// </summary>
    public static bool RayIntersectsTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 edge1 = b - a;
        Vector3 edge2 = c - a;
        Vector3 p = Vector3.Cross(direction, edge2);
        float determinant = Vector3.Dot(edge1, p);
        if (MathF.Abs(determinant) < ParallelEpsilon)
        {
            return false;
        }

        float inverse = 1f / determinant;
        Vector3 s = origin - a;
        float u = Vector3.Dot(s, p) * inverse;
        if (u < 0f || u > 1f)
        {
            return false;
        }

        Vector3 q = Vector3.Cross(s, edge1);
        float v = Vector3.Dot(direction, q) * inverse;
        if (v < 0f || u + v > 1f)
        {
            return false;
        }

        return Vector3.Dot(edge2, q) * inverse > 0f;
    }

    /// <summary>The squared distance from <paramref name="point"/> to the triangle (closest point, Ericson, Real-Time Collision Detection 5.1.5).</summary>
    public static float DistanceSquaredToTriangle(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 ap = point - a;
        float d1 = Vector3.Dot(ab, ap);
        float d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f)
        {
            return Vector3.DistanceSquared(point, a);
        }

        Vector3 bp = point - b;
        float d3 = Vector3.Dot(ab, bp);
        float d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3)
        {
            return Vector3.DistanceSquared(point, b);
        }

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f)
        {
            float v = d1 / (d1 - d3);
            return Vector3.DistanceSquared(point, a + ab * v);
        }

        Vector3 cp = point - c;
        float d5 = Vector3.Dot(ab, cp);
        float d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6)
        {
            return Vector3.DistanceSquared(point, c);
        }

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f)
        {
            float w = d2 / (d2 - d6);
            return Vector3.DistanceSquared(point, a + ac * w);
        }

        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
        {
            float w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return Vector3.DistanceSquared(point, b + (c - b) * w);
        }

        float denominator = 1f / (va + vb + vc);
        float vv = vb * denominator;
        float ww = vc * denominator;
        return Vector3.DistanceSquared(point, a + ab * vv + ac * ww);
    }

    /// <summary>The probe against a world box (a skinned mesh, ADR-0394 D7).</summary>
    public static CameraOcclusionHit TestWorldBox(in CameraOcclusionProbe probe, BoundingBox box)
    {
        var hit = CameraOcclusionHit.None;
        if (probe.HasSphere && DistanceSquaredToBox(probe.SphereCenter, box.Min, box.Max) <= probe.SphereRadius * probe.SphereRadius)
        {
            hit |= CameraOcclusionHit.CameraVolume;
        }

        if (probe.HasSegment && SegmentIntersectsBox(probe.SegmentStart, probe.SegmentEnd, box.Min, box.Max))
        {
            hit |= CameraOcclusionHit.Segment;
        }

        return hit;
    }

    /// <summary>
    /// The probe against a static mesh drawn with <paramref name="world"/> (ADR-0394 D7): its local box first, then, when
    /// <paramref name="triangles"/> is set and the mesh is a triangle list, each triangle. The segment and the sphere centre go into
    /// the local space of the mesh; the sphere radius is divided by the smallest scale of <paramref name="world"/>, so the local test
    /// never misses what the world sphere touches. When no triangle touches the sphere, the eye is inside the box of the mesh and
    /// the mesh is a closed surface (<see cref="StaticModelMesh.IsClosedSurface"/>, established once per mesh), the eye inside it is
    /// the camera volume as well (<see cref="IsInsideClosedMesh"/>); an open mesh never contains the eye.
    /// <paramref name="triangleTests"/> counts the triangles tested.
    /// </summary>
    public static CameraOcclusionHit TestStaticMesh(in CameraOcclusionProbe probe, StaticModelMesh mesh, in Matrix world, bool triangles, ref int triangleTests)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (probe.IsEmpty)
        {
            return CameraOcclusionHit.None;
        }

        Matrix inverse = Matrix.Invert(world);
        if (!IsFinite(inverse))
        {
            return CameraOcclusionHit.None;
        }

        Vector3 start = Vector3.Transform(probe.SegmentStart, inverse);
        Vector3 end = Vector3.Transform(probe.SegmentEnd, inverse);
        Vector3 center = Vector3.Transform(probe.SphereCenter, inverse);
        float smallestScale = SmallestScale(in world);
        float radius = smallestScale > 0f ? probe.SphereRadius / smallestScale : float.PositiveInfinity;
        float radiusSquared = radius * radius;

        Vector3 min = mesh.Min;
        Vector3 max = mesh.Max;
        bool sphereOnBox = probe.HasSphere && DistanceSquaredToBox(center, min, max) <= radiusSquared;
        bool segmentOnBox = probe.HasSegment && SegmentIntersectsBox(start, end, min, max);
        if (!sphereOnBox && !segmentOnBox)
        {
            return CameraOcclusionHit.None;
        }

        if (!triangles || mesh.PrimitiveType != PrimitiveType.TriangleList)
        {
            return (sphereOnBox ? CameraOcclusionHit.CameraVolume : CameraOcclusionHit.None)
                | (segmentOnBox ? CameraOcclusionHit.Segment : CameraOcclusionHit.None);
        }

        var vertices = mesh.GetVertices();
        var indices = mesh.GetIndices();
        var hit = CameraOcclusionHit.None;
        for (int index = 0; index + 2 < indices.Count; index += 3)
        {
            Vector3 a = vertices[(int)indices[index]].Position;
            Vector3 b = vertices[(int)indices[index + 1]].Position;
            Vector3 c = vertices[(int)indices[index + 2]].Position;
            triangleTests++;

            if (sphereOnBox && (hit & CameraOcclusionHit.CameraVolume) == 0 && DistanceSquaredToTriangle(center, a, b, c) <= radiusSquared)
            {
                hit |= CameraOcclusionHit.CameraVolume;
            }

            if (segmentOnBox && (hit & CameraOcclusionHit.Segment) == 0 && SegmentIntersectsTriangle(start, end, a, b, c))
            {
                hit |= CameraOcclusionHit.Segment;
            }

            if ((!sphereOnBox || (hit & CameraOcclusionHit.CameraVolume) != 0) && (!segmentOnBox || (hit & CameraOcclusionHit.Segment) != 0))
            {
                break;
            }
        }

        if (sphereOnBox && (hit & CameraOcclusionHit.CameraVolume) == 0 && DistanceSquaredToBox(center, min, max) <= 0f
            && mesh.IsClosedSurface && IsInsideClosedMesh(center, vertices, indices, ref triangleTests))
        {
            hit |= CameraOcclusionHit.CameraVolume;
        }

        return hit;
    }

    /// <summary>
    /// True when <paramref name="point"/> is inside the surface made by the triangle list, which must be closed (the caller checks
    /// it, <see cref="StaticModelMesh.IsClosedSurface"/>; on an open mesh the answer means nothing): at least two of three rays
    /// from the point, along skewed directions, cross the triangles an odd number of times. On a closed surface one ray would do;
    /// the vote keeps the answer when one ray runs exactly through an edge or a corner and counts it twice.
    /// <paramref name="triangleTests"/> counts the triangles tested.
    /// </summary>
    public static bool IsInsideClosedMesh(Vector3 point, IReadOnlyList<VertexPositionNormalTexture> vertices, IReadOnlyList<uint> indices, ref int triangleTests)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);
        int crossings = 0;
        for (int index = 0; index + 2 < indices.Count; index += 3)
        {
            Vector3 a = vertices[(int)indices[index]].Position;
            Vector3 b = vertices[(int)indices[index + 1]].Position;
            Vector3 c = vertices[(int)indices[index + 2]].Position;
            triangleTests++;
            crossings ^= RayBit(point, InsideRayA, a, b, c, 0) | RayBit(point, InsideRayB, a, b, c, 1) | RayBit(point, InsideRayC, a, b, c, 2);
        }

        // One bit per ray, flipped at each crossing: inside when at least two of the three are odd.
        return crossings is 0b011 or 0b101 or 0b110 or 0b111;
    }

    private static int RayBit(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, int bit)
    {
        return RayIntersectsTriangle(origin, direction, a, b, c) ? 1 << bit : 0;
    }

    private static bool Slab(float origin, float direction, float min, float max, ref float enter, ref float exit)
    {
        if (MathF.Abs(direction) < ParallelEpsilon)
        {
            return origin >= min && origin <= max;
        }

        float inverse = 1f / direction;
        float t0 = (min - origin) * inverse;
        float t1 = (max - origin) * inverse;
        if (t0 > t1)
        {
            (t0, t1) = (t1, t0);
        }

        enter = MathF.Max(enter, t0);
        exit = MathF.Min(exit, t1);
        return enter <= exit;
    }

    private static float CornerDistance(in Matrix inverseProjection, float x, float y)
    {
        Vector4 corner = Vector4.Transform(new Vector4(x, y, 0f, 1f), inverseProjection);
        if (MathF.Abs(corner.W) < ParallelEpsilon)
        {
            return 0f;
        }

        var point = new Vector3(corner.X / corner.W, corner.Y / corner.W, corner.Z / corner.W);
        float length = point.Length();
        return float.IsFinite(length) ? length : 0f;
    }

    private static float SmallestScale(in Matrix world)
    {
        float x = new Vector3(world.M11, world.M12, world.M13).Length();
        float y = new Vector3(world.M21, world.M22, world.M23).Length();
        float z = new Vector3(world.M31, world.M32, world.M33).Length();
        return MathF.Min(x, MathF.Min(y, z));
    }

    private static bool IsFinite(in Matrix matrix)
    {
        return float.IsFinite(matrix.M11) && float.IsFinite(matrix.M12) && float.IsFinite(matrix.M13) && float.IsFinite(matrix.M14)
            && float.IsFinite(matrix.M21) && float.IsFinite(matrix.M22) && float.IsFinite(matrix.M23) && float.IsFinite(matrix.M24)
            && float.IsFinite(matrix.M31) && float.IsFinite(matrix.M32) && float.IsFinite(matrix.M33) && float.IsFinite(matrix.M34)
            && float.IsFinite(matrix.M41) && float.IsFinite(matrix.M42) && float.IsFinite(matrix.M43) && float.IsFinite(matrix.M44);
    }
}
