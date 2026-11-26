using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// <see cref="ICollisionField"/> over a <see cref="CollisionTriangleMesh"/> (ADR-0165). The mesh is
/// shared and immutable; the field holds the per-world state.
/// </summary>
/// <remarks>
/// Sampling finds the triangle under the position (lowest index on a shared edge or vertex), and
/// reports the height of its plane, its normal and its surface tag. With delta = height of the
/// position along <see cref="Up"/> - ground height, ground is reported when
/// -<see cref="CollisionTriangleMesh.Tolerance"/> &lt;= delta &lt;= maxDropDistance. The ground is
/// reported whatever its state; <see cref="GroundSample.IsWalkable"/> is false when the triangle is
/// steeper than <see cref="MaxWalkableSlope"/>, when it or its group is inactive, and, for the mask
/// overload, when the triangle is blocked by the mask. Not thread-safe.
/// </remarks>
public sealed partial class TriangleMeshCollisionField : ICollisionField
{
    /// <summary>Default steepest walkable slope, in degrees, matching the default of the character controller.</summary>
    public const float DefaultMaxWalkableSlope = 45f;

    private float _maxWalkableSlope;
    private float _minWalkableCosine;
    private readonly bool[] _triangleInactive;
    private readonly bool[] _groupInactive;

    public TriangleMeshCollisionField(CollisionTriangleMesh mesh, float maxWalkableSlope = DefaultMaxWalkableSlope)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        Mesh = mesh;
        MaxWalkableSlope = maxWalkableSlope;
        _triangleInactive = new bool[mesh.TriangleCount];
        _groupInactive = new bool[mesh.GroupCount];
    }

    /// <summary>Shared geometry of the field.</summary>
    public CollisionTriangleMesh Mesh { get; }

    /// <summary>Up axis of the field: the one of its mesh.</summary>
    public Vector3 Up => Mesh.Up;

    /// <summary>Steepest walkable slope, in degrees, in [0, 90]; a steeper triangle is reported as not walkable.</summary>
    public float MaxWalkableSlope
    {
        get => _maxWalkableSlope;
        set
        {
            if (!(value >= 0f && value <= 90f))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The steepest walkable slope of a triangle field is in [0, 90] degrees.");
            }

            _maxWalkableSlope = value;
            // A small margin keeps a slope of exactly the limit walkable despite rounding.
            _minWalkableCosine = MathF.Cos(MathHelper.ToRadians(value)) - 1e-6f;
        }
    }

    public bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, out GroundSample sample)
        => Sample(worldPosition, maxDropDistance, 0, out sample);

    public bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, uint walkabilityMask, out GroundSample sample)
        => Sample(worldPosition, maxDropDistance, (byte)walkabilityMask, out sample);

    /// <summary>Whether a triangle is steep enough to be not walkable.</summary>
    public bool IsTooSteep(int triangle) => Mesh.GetSlopeCosine(triangle) < _minWalkableCosine;

    /// <summary>Whether a triangle is active in this field; every triangle starts active.</summary>
    public bool IsTriangleActive(int triangle)
    {
        CheckTriangle(triangle);
        return !_triangleInactive[triangle];
    }

    /// <summary>
    /// Activates or deactivates a triangle of this field. An inactive triangle still reports its
    /// ground, as not walkable, and may not be entered. Other fields sharing the mesh are unaffected.
    /// </summary>
    public void SetTriangleActive(int triangle, bool active)
    {
        CheckTriangle(triangle);
        _triangleInactive[triangle] = !active;
    }

    /// <summary>Whether a group is active in this field; every group starts active.</summary>
    public bool IsGroupActive(int group)
    {
        CheckGroup(group);
        return !_groupInactive[group];
    }

    /// <summary>
    /// Activates or deactivates every triangle of a group at once, on top of the state of each
    /// triangle: a triangle is enabled when both it and its group are active.
    /// </summary>
    public void SetGroupActive(int group, bool active)
    {
        CheckGroup(group);
        _groupInactive[group] = !active;
    }

    /// <summary>Whether a triangle and its group are both active.</summary>
    public bool IsTriangleEnabled(int triangle)
        => !_triangleInactive[triangle] && !_groupInactive[Mesh.GetTriangle(triangle).Group];

    /// <summary>Whether an actor whose blocking mask is <paramref name="actorMask"/> may stand on a triangle.</summary>
    public bool IsWalkableTriangle(int triangle, byte actorMask)
        => !IsTooSteep(triangle) && IsTriangleEnabled(triangle) && (Mesh.GetTriangle(triangle).Mask & actorMask) == 0;

    private void CheckTriangle(int triangle)
    {
        if ((uint)triangle >= (uint)_triangleInactive.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(triangle), triangle, "No such triangle in the field.");
        }
    }

    private void CheckGroup(int group)
    {
        if ((uint)group >= (uint)_groupInactive.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(group), group, "No such group in the field.");
        }
    }

    private bool Sample(in Vector3 worldPosition, float maxDropDistance, byte actorMask, out GroundSample sample)
    {
        sample = default;
        var a = CollisionTriangleMesh.Component(worldPosition, Mesh.AxisA);
        var b = CollisionTriangleMesh.Component(worldPosition, Mesh.AxisB);
        var triangle = Mesh.FindTriangle(a, b);

        if (triangle < 0)
        {
            return false;
        }

        var groundHeight = Mesh.GetHeight(triangle, a, b);
        var delta = Mesh.HeightOf(worldPosition) - groundHeight;

        if (delta < -Mesh.Tolerance || delta > maxDropDistance)
        {
            return false;
        }

        sample = new GroundSample(
            groundHeight,
            Mesh.GetNormal(triangle),
            IsWalkableTriangle(triangle, actorMask),
            Mesh.GetTriangle(triangle).SurfaceTag);
        return true;
    }
}
