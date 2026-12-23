using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// <see cref="ICollisionField"/> over a <see cref="CollisionTriangleMesh"/> (ADR-0165, ADR-0282). The mesh is
/// shared and immutable; the field holds the per-world state.
/// </summary>
/// <remarks>
/// Sampling looks, among the triangles that hold the position horizontally, for the ones whose plane is below it: with
/// delta = height of the position along <see cref="Up"/> - ground height, a triangle qualifies when
/// -<see cref="CollisionTriangleMesh.Tolerance"/> &lt;= delta &lt;= maxDropDistance. The ground is the qualifying triangle
/// with the smallest delta, the lowest index on a tie (floors may be stacked, ADR-0282), and the sample reports the height
/// of its plane, its normal, its surface tag and its index as <see cref="GroundSample.TriangleId"/>. The ground is
/// reported whatever its state; <see cref="GroundSample.IsWalkable"/> is false when the triangle is
/// steeper than <see cref="MaxWalkableSlope"/>, when it or its group is inactive, and, for the mask
/// overload, when the triangle is blocked by the mask. A triangle whose group has its collision disabled
/// (<see cref="SetGroupCollisionEnabled"/>, ADR-0327) is not reported at all: every ground query skips it, as if absent, and
/// it may not be entered. Not thread-safe.
/// <para>The field also serves the walk of a character that follows its heading, see <see cref="Locator"/> and
/// <see cref="GetHeadingDirection"/>.</para>
/// </remarks>
public sealed partial class TriangleMeshCollisionField : ICollisionField
{
    /// <summary>Default steepest walkable slope, in degrees, matching the default of the character controller.</summary>
    public const float DefaultMaxWalkableSlope = 45f;

    private float _maxWalkableSlope;
    private float _minWalkableCosine;
    private readonly bool[] _triangleInactive;
    private readonly bool[] _groupInactive;
    private readonly bool[] _groupCollisionDisabled;
    private readonly bool[] _triangleFallback;
    private readonly byte[] _fallbackEdges;
    private readonly byte[] _masks;
    private NearestGroundTieBreak _nearestGroundTieBreak;

    public TriangleMeshCollisionField(CollisionTriangleMesh mesh, float maxWalkableSlope = DefaultMaxWalkableSlope)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        Mesh = mesh;
        MaxWalkableSlope = maxWalkableSlope;
        _triangleInactive = new bool[mesh.TriangleCount];
        _groupInactive = new bool[mesh.GroupCount];
        _groupCollisionDisabled = new bool[mesh.GroupCount];
        _triangleFallback = new bool[mesh.TriangleCount];
        _fallbackEdges = new byte[mesh.TriangleCount];
        _masks = new byte[mesh.TriangleCount];
        Locator = new TriangleMeshLocator(this);

        // The heading of a walk grows clockwise seen from the up direction for a mesh whose triangles are counter-clockwise
        // in the heading plane. The heading plane takes the axes that follow the up axis in the cycle X, Y, Z; the horizontal
        // axes of the mesh differ from them for an up axis Y (Z then X against X then Z), which mirrors the sign.
        var area = Mesh.UpAxis == 1 ? -mesh.SignedAreaSum : mesh.SignedAreaSum;
        HeadingSign = area >= 0.0 ? 1f : -1f;
        ResetState();
    }

    /// <summary>The follower of a walk over this field, and the entry locks of its triangles (ADR-0282).</summary>
    public TriangleMeshLocator Locator { get; }

    /// <summary>Index (0 = X, 1 = Y, 2 = Z) of the axis of <see cref="Up"/>.</summary>
    public int UpAxis => Mesh.UpAxis;

    /// <summary>
    /// Index of the first axis of the heading plane: the one after <see cref="UpAxis"/> in the cycle X, Y, Z. A walk heading is
    /// an angle, in radians, whose zero is this axis.
    /// </summary>
    public int HeadingAxisA => (Mesh.UpAxis + 1) % 3;

    /// <summary>Index of the second axis of the heading plane.</summary>
    public int HeadingAxisB => (Mesh.UpAxis + 2) % 3;

    /// <summary>
    /// Sense of a walk heading (see <see cref="GetHeadingDirection"/>): +1 when most of the surface of the mesh is
    /// counter-clockwise in the heading plane, so that a heading grows clockwise seen from the up direction, and -1 when it
    /// is clockwise, so that a heading grows counter-clockwise. A clockwise mesh is the mirror image of a counter-clockwise
    /// one, so the behaviour of a walker on it is the exact mirror image too (ADR-0282).
    /// </summary>
    public float HeadingSign { get; }

    /// <summary>
    /// Components, along <see cref="HeadingAxisA"/> and <see cref="HeadingAxisB"/>, of the unit direction of the walk heading
    /// <paramref name="heading"/> (radians, zero along the first axis): <c>a = cos h</c>, <c>b = -sin h</c> when
    /// <see cref="HeadingSign"/> is +1 and <c>b = sin h</c> when it is -1.
    /// </summary>
    public void GetHeadingDirection(float heading, out float a, out float b)
    {
        a = MathF.Cos(heading);
        b = -HeadingSign * MathF.Sin(heading);
    }

    /// <summary>The walk heading, in radians, of the horizontal direction (<paramref name="a"/>, <paramref name="b"/>); the inverse of <see cref="GetHeadingDirection"/>.</summary>
    public float GetHeadingOfDirection(float a, float b) => MathF.Atan2(-HeadingSign * b, a);

    /// <summary>
    /// Mask of the triangle masks that may block: a crossing is blocked when
    /// (mask of the triangle &amp; <see cref="MaskFilter"/> &amp; mask of the actor) != 0 (ADR-0167).
    /// Starts at 0xFF.
    /// </summary>
    public byte MaskFilter { get; set; } = 0xFF;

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

    /// <summary>
    /// The floor nearest to the height of <paramref name="worldPosition"/>, above or below it (ADR-0326). Among the triangles
    /// that hold the position horizontally, with delta = height of the position along <see cref="Up"/> - ground height, a
    /// triangle qualifies when -<paramref name="maxAbove"/> &lt;= delta &lt;= <paramref name="maxBelow"/>; the smallest |delta|
    /// wins, then on a tie the triangle below, then the lowest index, unless <see cref="NearestGroundTieBreak"/> asks for the
    /// order of the triangles (ADR-0332). A fallback triangle (<see cref="SetTriangleFallback"/>, ADR-0328) touched on one of its
    /// fallback edges (<see cref="SetTriangleFallbackEdges"/>) is returned only when no other triangle qualifies. The sample is filled like the one of
    /// <see cref="TrySampleGround(in Vector3, float, uint, out GroundSample)"/>. Unlike <see cref="ICollisionField.TrySampleGround(in Vector3, float, out GroundSample)"/>,
    /// it may return a floor above the position. Allocation-free.
    /// </summary>
    /// <param name="worldPosition">Position whose height is compared with the floors.</param>
    /// <param name="maxAbove">Highest distance of a floor above the position; at least 0 (<see cref="float.MaxValue"/> for no limit).</param>
    /// <param name="maxBelow">Highest distance of a floor below the position; at least 0 (<see cref="float.MaxValue"/> for no limit).</param>
    /// <param name="walkabilityMask">Blocking mask of the actor, as for the mask overload of <c>TrySampleGround</c>.</param>
    /// <param name="sample">The floor found, or default.</param>
    /// <returns>True when a floor qualifies.</returns>
    public bool TrySampleNearestGround(in Vector3 worldPosition, float maxAbove, float maxBelow, uint walkabilityMask, out GroundSample sample)
    {
        if (!(maxAbove >= 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(maxAbove), maxAbove, "The distance above of a nearest floor query must be at least 0.");
        }

        if (!(maxBelow >= 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(maxBelow), maxBelow, "The distance below of a nearest floor query must be at least 0.");
        }

        sample = default;
        var a = CollisionTriangleMesh.Component(worldPosition, Mesh.AxisA);
        var b = CollisionTriangleMesh.Component(worldPosition, Mesh.AxisB);
        var triangle = Mesh.FindNearestGround(a, b, Mesh.HeightOf(worldPosition), maxAbove, maxBelow, _groupCollisionDisabled, _triangleFallback, _fallbackEdges, _nearestGroundTieBreak);

        if (triangle < 0)
        {
            return false;
        }

        sample = CreateSample(triangle, a, b, (byte)walkabilityMask);
        return true;
    }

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

    /// <summary>Whether the collision of a group is enabled in this field; every group starts enabled (ADR-0327).</summary>
    public bool IsGroupCollisionEnabled(int group)
    {
        CheckGroup(group);
        return !_groupCollisionDisabled[group];
    }

    /// <summary>
    /// Enables or disables the collision of every triangle of a group (ADR-0327). Unlike <see cref="SetGroupActive"/>, which
    /// keeps an inactive triangle as ground that is not walkable, a group whose collision is disabled is ignored by every ground
    /// query of the field (<see cref="TrySampleGround(in Vector3, float, out GroundSample)"/>, <see cref="TrySampleNearestGround"/>,
    /// <see cref="Locate(in Vector3, int)"/>), may not be entered, and is a wall for <see cref="TriangleMeshLocator.TryWalk"/>: the floor
    /// below it shows through. The two states are independent. Other fields sharing the mesh are unaffected.
    /// </summary>
    public void SetGroupCollisionEnabled(int group, bool enabled)
    {
        CheckGroup(group);
        _groupCollisionDisabled[group] = !enabled;
    }

    /// <summary>Whether the collision of the group of a triangle is enabled (ADR-0327).</summary>
    public bool IsTriangleCollisionEnabled(int triangle)
    {
        CheckTriangle(triangle);
        return !_groupCollisionDisabled[Mesh.GetTriangle(triangle).Group];
    }

    internal bool[] GroupCollisionDisabled => _groupCollisionDisabled;

    /// <summary>Whether a triangle is a fallback of the nearest floor query in this field; no triangle starts as one (ADR-0328).</summary>
    public bool IsTriangleFallback(int triangle)
    {
        CheckTriangle(triangle);
        return _triangleFallback[triangle];
    }

    /// <summary>
    /// Makes a triangle a fallback of <see cref="TrySampleNearestGround"/>, or an ordinary triangle again (ADR-0328). Touched on
    /// its edge, within <see cref="CollisionTriangleMesh.Tolerance"/> of it, a fallback triangle is returned only when no other
    /// triangle qualifies; touched inside, it is an ordinary candidate. The other ground queries ignore the flag. Other fields
    /// sharing the mesh are unaffected.
    /// </summary>
    public void SetTriangleFallback(int triangle, bool fallback)
    {
        CheckTriangle(triangle);
        _triangleFallback[triangle] = fallback;
    }

    /// <summary>
    /// The edges of a triangle that count as its fallback edge in <see cref="TrySampleNearestGround"/> (ADR-0332); all three
    /// until set. A fallback triangle is touched on its edge only near one of these edges.
    /// </summary>
    public CollisionTriangleEdges GetTriangleFallbackEdges(int triangle)
    {
        CheckTriangle(triangle);
        return (CollisionTriangleEdges)_fallbackEdges[triangle];
    }

    /// <summary>
    /// Chooses the edges of a triangle that count as its fallback edge (ADR-0332): a fallback triangle (<see cref="SetTriangleFallback"/>)
    /// is touched on its edge only when the point is within <see cref="CollisionTriangleMesh.Tolerance"/> of one of them;
    /// elsewhere it is an ordinary candidate. <see cref="CollisionTriangleEdges.None"/> leaves the fallback flag without effect.
    /// The fallback flag itself does not change. Other fields sharing the mesh are unaffected.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The triangle does not exist, or <paramref name="edges"/> has bits outside <see cref="CollisionTriangleEdges.All"/>.</exception>
    public void SetTriangleFallbackEdges(int triangle, CollisionTriangleEdges edges)
    {
        CheckTriangle(triangle);
        CheckEdges(edges);
        _fallbackEdges[triangle] = (byte)edges;
    }

    /// <summary>
    /// How <see cref="TrySampleNearestGround"/> breaks a tie between floors at the same distance (ADR-0332):
    /// <see cref="NearestGroundTieBreak.BelowThenLowestIndex"/> by default. A setting of the field, not part of its dynamic
    /// state: <see cref="CaptureState"/>, <see cref="RestoreState"/> and <see cref="ResetState"/> leave it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public NearestGroundTieBreak NearestGroundTieBreak
    {
        get => _nearestGroundTieBreak;
        set
        {
            if (value != NearestGroundTieBreak.BelowThenLowestIndex && value != NearestGroundTieBreak.TriangleOrder)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown tie-break of the nearest floor query.");
            }

            _nearestGroundTieBreak = value;
        }
    }

    /// <summary>
    /// Makes a fallback (<see cref="SetTriangleFallback"/>) of every triangle whose free flags (<see cref="CollisionMeshTriangle.Flags"/>)
    /// share a bit with <paramref name="flagMask"/>, and rebuilds its fallback edges (ADR-0332) from its flags: edge 0, 1 or 2
    /// counts when the flags share a bit with <paramref name="edge0FlagMask"/>, <paramref name="edge1FlagMask"/> or
    /// <paramref name="edge2FlagMask"/>. The other triangles keep their state.
    /// </summary>
    public void MarkFallbackTrianglesFromFlags(uint flagMask, uint edge0FlagMask, uint edge1FlagMask, uint edge2FlagMask)
    {
        for (var t = 0; t < _triangleFallback.Length; t++)
        {
            var flags = Mesh.GetTriangle(t).Flags;
            if ((flags & flagMask) == 0)
            {
                continue;
            }

            var edges = CollisionTriangleEdges.None;
            if ((flags & edge0FlagMask) != 0)
            {
                edges |= CollisionTriangleEdges.Edge0;
            }

            if ((flags & edge1FlagMask) != 0)
            {
                edges |= CollisionTriangleEdges.Edge1;
            }

            if ((flags & edge2FlagMask) != 0)
            {
                edges |= CollisionTriangleEdges.Edge2;
            }

            _triangleFallback[t] = true;
            _fallbackEdges[t] = (byte)edges;
        }
    }

    /// <summary>
    /// Makes a fallback (<see cref="SetTriangleFallback"/>) of every triangle whose free flags (<see cref="CollisionMeshTriangle.Flags"/>)
    /// share a bit with <paramref name="flagMask"/>. The other triangles keep their state, and no fallback edges change.
    /// </summary>
    public void MarkFallbackTrianglesFromFlags(uint flagMask)
    {
        for (var t = 0; t < _triangleFallback.Length; t++)
        {
            if ((Mesh.GetTriangle(t).Flags & flagMask) != 0)
            {
                _triangleFallback[t] = true;
            }
        }
    }

    /// <summary>
    /// Whether an actor whose blocking mask is <paramref name="actorMask"/> may stand on a triangle: not too steep, active with
    /// its group, collision of its group enabled, and not blocked by the mask.
    /// </summary>
    public bool IsWalkableTriangle(int triangle, byte actorMask)
        => !IsTooSteep(triangle) && IsTriangleEnabled(triangle) && !_groupCollisionDisabled[Mesh.GetTriangle(triangle).Group]
            && (_masks[triangle] & MaskFilter & actorMask) == 0;

    /// <summary>Current mask of a triangle in this field; starts as the mask of the mesh.</summary>
    public byte GetTriangleMask(int triangle)
    {
        CheckTriangle(triangle);
        return _masks[triangle];
    }

    /// <summary>Changes the mask of a triangle in this field only.</summary>
    public void SetTriangleMask(int triangle, byte mask)
    {
        CheckTriangle(triangle);
        _masks[triangle] = mask;
    }

    /// <summary>
    /// Puts every triangle and group back to active, the collision of every group back to enabled, every triangle back to an
    /// ordinary one (not a fallback) with its three edges as fallback edges, every mask back to the one of the mesh, the filter
    /// back to 0xFF, and unlocks the entry of every triangle. <see cref="NearestGroundTieBreak"/> is a setting and stays.
    /// </summary>
    public void ResetState()
    {
        Array.Clear(_triangleInactive);
        Array.Clear(_groupInactive);
        Array.Clear(_groupCollisionDisabled);
        Array.Clear(_triangleFallback);
        Array.Fill(_fallbackEdges, (byte)CollisionTriangleEdges.All);
        Locator.ClearEntryLocks();

        for (var i = 0; i < _masks.Length; i++)
        {
            _masks[i] = Mesh.GetTriangle(i).Mask;
        }

        MaskFilter = 0xFF;
    }

    /// <summary>
    /// Copies the dynamic state of the field (activation, collision of the groups, fallback triangles, masks, filter, entry locks); it is never
    /// serialized with the world (ADR-0167).
    /// </summary>
    public TriangleMeshCollisionFieldState CaptureState()
        => new(Mesh, (bool[])_triangleInactive.Clone(), (bool[])_groupInactive.Clone(), (bool[])_groupCollisionDisabled.Clone(), (bool[])_triangleFallback.Clone(), (byte[])_fallbackEdges.Clone(), (byte[])_masks.Clone(), MaskFilter, Locator.CopyEntryLocks());

    /// <summary>Restores a state captured from a field over the same mesh.</summary>
    public void RestoreState(TriangleMeshCollisionFieldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (!ReferenceEquals(state.Mesh, Mesh))
        {
            throw new ArgumentException("The state was captured from a field over another mesh.", nameof(state));
        }

        state.CopyTo(_triangleInactive, _groupInactive, _groupCollisionDisabled, _triangleFallback, _fallbackEdges, _masks);
        Locator.SetEntryLocks(state.EntryLocks);
        MaskFilter = state.MaskFilter;
    }

    private static void CheckEdges(CollisionTriangleEdges edges)
    {
        if ((edges & ~CollisionTriangleEdges.All) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(edges), edges, "The fallback edges of a triangle are among its three edges.");
        }
    }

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
        var triangle = Mesh.FindGround(a, b, Mesh.HeightOf(worldPosition), maxDropDistance, _groupCollisionDisabled);

        if (triangle < 0)
        {
            return false;
        }

        sample = CreateSample(triangle, a, b, actorMask);
        return true;
    }

    private GroundSample CreateSample(int triangle, float a, float b, byte actorMask)
        => new(
            Mesh.GetHeight(triangle, a, b),
            Mesh.GetNormal(triangle),
            IsWalkableTriangle(triangle, actorMask),
            Mesh.GetTriangle(triangle).SurfaceTag,
            triangle);
}
